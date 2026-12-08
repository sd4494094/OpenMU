// <copyright file="QuestCompletionDatabaseTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Quests;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.Quest;
using MUnique.OpenMU.GameServer.MessageHandler.Quests;
using MUnique.OpenMU.Network.Packets.ClientToServer;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Testing;

/// <summary>
/// Verifies a retryable quest completion through the request handler and PostgreSQL.
/// </summary>
[TestFixture]
[Explicit("Requires OPENMU_INTEGRATION_TEST_CONNECTION pointing to a disposable PostgreSQL cluster.")]
[NonParallelizable]
public class QuestCompletionDatabaseTests
{
    private const string Login = "questzen";

    /// <summary>
    /// The full Zen and item rewards commit together after freeing money space.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task ZenLimitPreservesQuestAcrossPlayerContextsAsync()
    {
        await using var database = await PostgreSqlTestDatabase.CreateAsync(initializeConfiguration: true).ConfigureAwait(false);
        var provider = new PersistenceContextProvider(NullLoggerFactory.Instance, null);
        using var configurationContext = provider.CreateNewConfigurationContext();
        var configuration = (await configurationContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var quest = configuration.Monsters.Single(npc => npc.Number == 257).Quests.Single(q => q is { Group: 19, Number: 12 });
        var zenReward = quest.Rewards.Single(reward => reward.RewardType == QuestRewardType.Money).Value;
        var itemReward = quest.Rewards.Single(reward => reward.RewardType == QuestRewardType.Item).ItemReward!;
        var maximumMoney = configuration.MaximumInventoryMoney;
        var initialMoney = maximumMoney - zenReward + 1;
        using (var seed = provider.CreateNewPlayerContext(configuration))
        {
            var account = seed.CreateNew<Account>();
            account.LoginName = Login;
            account.PasswordHash = "unused-fixture-password";
            var character = seed.CreateNew<Character>();
            character.Name = "QuestZen";
            character.CharacterClass = configuration.CharacterClasses.First(c => c is { CanGetCreated: true, HomeMap: not null });
            character.CurrentMap = character.CharacterClass.HomeMap;
            character.CreateDate = DateTime.UtcNow;
            character.KeyConfiguration = new byte[30];
            character.Inventory = seed.CreateNew<ItemStorage>();
            character.Inventory.Money = initialMoney;
            account.Characters.Add(character);
            var state = seed.CreateNew<CharacterQuestState>();
            state.Group = quest.Group;
            state.ActiveQuest = quest;
            character.QuestStates.Add(state);
            foreach (var requirement in quest.RequiredMonsterKills)
            {
                var progress = seed.CreateNew<QuestMonsterKillRequirementState>();
                progress.Requirement = requirement;
                progress.KillCount = requirement.MinimumNumber;
                state.RequirementStates.Add(progress);
            }

            Assert.That(await seed.SaveChangesAsync().ConfigureAwait(false), Is.True);
        }

        var maps = new MapInitializer(configuration, NullLogger<MapInitializer>.Instance, NullDropGenerator.Instance, null);
        var plugins = new PlugInManager(null, NullLoggerFactory.Instance, null, null);
        await using var game = new GameContext(configuration, provider, maps, NullLoggerFactory.Instance, plugins,
            NullDropGenerator.Instance, new ConfigurationChangeMediator());
        maps.PlugInManager = plugins;
        maps.PathFinderPool = game.PathFinderPool;
        game.StopPeriodicTasks();
        var request = new QuestCompletionRequest(new byte[QuestCompletionRequest.Length])
        {
            QuestGroup = (ushort)quest.Group,
            QuestNumber = (ushort)quest.Number,
        };
        var handler = new QuestCompletionRequestHandlerPlugIn();
        await using (var player = await EnterAsync(game).ConfigureAwait(false))
        {
            await handler.HandlePacketAsync(player, request).ConfigureAwait(false);
            Assert.That(player.Money, Is.EqualTo(initialMoney));
            Assert.That(player.Inventory!.Items, Is.Empty);
            Assert.That(player.SelectedCharacter!.QuestStates.Single().ActiveQuest?.GetId(), Is.EqualTo(quest.GetId()));
            Mock.Get(player.ViewPlugIns.GetPlugIn<IQuestCompletionResponsePlugIn>()!)
                .Verify(p => p.QuestCompletedAsync(It.IsAny<QuestDefinition>()), Times.Never);
        }

        await using (var player = await EnterAsync(game).ConfigureAwait(false))
        {
            var active = player.SelectedCharacter!.QuestStates.Single();
            Assert.That(active.ActiveQuest?.GetId(), Is.EqualTo(quest.GetId()));
            Assert.That(active.RequirementStates, Has.Count.EqualTo(quest.RequiredMonsterKills.Count));
            Assert.That(player.Money, Is.EqualTo(initialMoney));
            player.Money--;
            await handler.HandlePacketAsync(player, request).ConfigureAwait(false);
            Mock.Get(player.ViewPlugIns.GetPlugIn<IQuestCompletionResponsePlugIn>()!)
                .Verify(p => p.QuestCompletedAsync(It.Is<QuestDefinition>(q => q.Number == quest.Number && q.Group == quest.Group)), Times.Once);

            using var committed = provider.CreateNewPlayerContext(configuration);
            var account = await committed.GetAccountByLoginNameAsync(Login).ConfigureAwait(false);
            var character = account!.Characters.Single();
            Assert.That(character.Inventory!.Money, Is.EqualTo(maximumMoney));
            var item = character.Inventory.Items.Single();
            Assert.That(itemReward.Definition, Is.Not.Null);
            Assert.That(item.Definition?.GetId(), Is.EqualTo(itemReward.Definition!.GetId()));
            Assert.That(item.Level, Is.EqualTo(itemReward.Level));
            Assert.That(character.QuestStates.Single().ActiveQuest, Is.Null);
            Assert.That(character.QuestStates.Single().LastFinishedQuest?.GetId(), Is.EqualTo(quest.GetId()));
        }

        await using (var player = await EnterAsync(game).ConfigureAwait(false))
        {
            await handler.HandlePacketAsync(player, request).ConfigureAwait(false);
            Assert.That(player.Money, Is.EqualTo(maximumMoney));
            Assert.That(player.Inventory!.Items.Count(), Is.EqualTo(1));
            Mock.Get(player.ViewPlugIns.GetPlugIn<IQuestCompletionResponsePlugIn>()!)
                .Verify(p => p.QuestCompletedAsync(It.IsAny<QuestDefinition>()), Times.Never);
        }
    }

    private static async ValueTask<QuestPlayer> EnterAsync(IGameContext game)
    {
        var player = new QuestPlayer(game);
        var account = await player.PersistenceContext.GetAccountByLoginNameAsync(Login).ConfigureAwait(false);
        await player.SetAccountAsync(account!).ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.LoginScreen).ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.Authenticated).ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.CharacterSelection).ConfigureAwait(false);
        await player.SetSelectedCharacterAsync(account!.Characters.Single()).ConfigureAwait(false);
        for (var ready = 0; ready < 3 && player.PlayerState.CurrentState == PlayerState.ChangingMap; ready++)
        {
            await player.ClientReadyAfterMapChangeAsync().ConfigureAwait(false);
        }

        Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
        return player;
    }

    private sealed class QuestPlayer(IGameContext game) : Player(game)
    {
        protected override ICustomPlugInContainer<IViewPlugIn> CreateViewPlugInContainer() => new MockViewPlugInContainer();
    }
}
