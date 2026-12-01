// <copyright file="MuExFactoryMaterialsDataTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Testing;

/// <summary>
/// Verifies the optional MuEx factory material definitions.
/// </summary>
[TestFixture]
internal class MuExFactoryMaterialsDataTest
{
    private static readonly (byte Group, short Number, string En, string Zh, byte Width, byte Height)[] Expected =
    [
        (13, 300, "Garuda Flame", "加鲁达之火种", 1, 2),
        (13, 302, "Golden Emblem", "黄金文章", 1, 1),
        (13, 303, "Uriel Feather", "乌列尔之羽", 1, 2),
        (13, 304, "Pure Wing Core Design (Type 1)", "纯翼核心设计(1型)", 2, 2),
        (13, 308, "Fourth Wing Relic", "4代翅膀圣物", 2, 2),
        (13, 309, "Fifth Wing Relic", "5代翅膀圣物", 2, 2),
        (14, 301, "Phantom Steed Seal", "幽灵战马印章", 1, 1),
        (14, 302, "Dragon Soul Seal", "龙魂之印", 1, 1),
        (14, 303, "Valiant Lion Seal", "勇猛的狮子印章", 1, 1),
        (14, 304, "Scarlet Flame Emblem", "赤火徽章", 1, 1),
        (14, 305, "Divine Beast Seal", "神兽印章", 1, 1),
    ];

    /// <summary>
    /// Confirms optional selection and verifies the definitions after repeated installation in memory.
    /// </summary>
    [Test]
    public async Task InstallsFactoryMaterialsOnlyWhenSelectedAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var initializer = new VersionSeasonSix.DataInitialization(provider, NullLoggerFactory.Instance);
        await initializer.CreateInitialDataAsync(1, false).ConfigureAwait(false);
        await VerifyInstallationAsync(provider).ConfigureAwait(false);
    }

    /// <summary>
    /// Confirms that the normal configuration update service persists the materials in PostgreSQL.
    /// </summary>
    [Test]
    [Explicit("Requires OPENMU_INTEGRATION_TEST_CONNECTION pointing to a disposable local PostgreSQL cluster.")]
    [NonParallelizable]
    public async Task PersistsFactoryMaterialsInPostgreSqlAsync()
    {
        await using var database = await PostgreSqlTestDatabase.CreateAsync(initializeConfiguration: true).ConfigureAwait(false);
        var provider = new PersistenceContextProvider(NullLoggerFactory.Instance, null);
        await VerifyInstallationAsync(provider).ConfigureAwait(false);
    }

    /// <summary>
    /// Confirms that a prior definition remains authoritative when installing the optional update.
    /// </summary>
    [Test]
    public async Task PreservesAnExistingFactoryMaterialAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        using var context = provider.CreateNewContext();
        var configuration = context.CreateNew<GameConfiguration>();
        var existing = context.CreateNew<ItemDefinition>();
        existing.Group = 13;
        existing.Number = 300;
        existing.Durability = 9;
        configuration.Items.Add(existing);

        await new AddMuExFactoryMaterialsUpdatePlugIn().ApplyUpdateAsync(context, configuration).ConfigureAwait(false);

        Assert.That(configuration.Items.Count, Is.EqualTo(Expected.Length));
        Assert.That(configuration.Items.Single(item => item.Group == 13 && item.Number == 300), Is.SameAs(existing));
        Assert.That(existing.Durability, Is.EqualTo(9));
    }

    private static async Task VerifyInstallationAsync(IPersistenceContextProvider provider)
    {
        var manager = new PlugInManager(null, NullLoggerFactory.Instance, null, null);
        manager.DiscoverAndRegisterPlugIns(typeof(AddMuExFactoryMaterialsUpdatePlugIn).Assembly);
        var service = new DataUpdateService(provider, manager);
        var update = (await service.DetermineAvailableUpdatesAsync().ConfigureAwait(false))
            .OfType<AddMuExFactoryMaterialsUpdatePlugIn>().Single();

        Assert.That(update.IsMandatory, Is.False);
        Assert.That(update.RunsOnNewDatabase, Is.True);
        var mandatory = await service.DetermineMandatoryUpdatesAsync().ConfigureAwait(false);
        Assert.That(mandatory.Any(entry => entry.Key == update.Key), Is.False);
        int count;
        Guid[] recipes;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            Assert.That(configuration.Items.Any(IsMaterial), Is.False);
            Assert.That((await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false)).Any(entry => entry.Key == update.Key), Is.False);
            count = configuration.Items.Count;
            recipes = configuration.Monsters.SelectMany(monster => monster.ItemCraftings)
                .Select(recipe => recipe.GetId()).ToArray();
        }

        var progress = new Progress<(Guid CurrentUpdatingKey, bool IsCompleted)>();
        for (var attempt = 0; attempt < 2; attempt++)
        {
            await service.ApplyUpdatesAsync([update], progress).ConfigureAwait(false);
            using var context = provider.CreateNewContext();
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            VerifyMaterials(configuration, count);
            Assert.That(configuration.Monsters.SelectMany(monster => monster.ItemCraftings).Select(recipe => recipe.GetId()),
                Is.EquivalentTo(recipes));
            Assert.That((await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false)).Count(entry => entry.Key == update.Key), Is.EqualTo(1));
        }

        Assert.That((await service.DetermineAvailableUpdatesAsync().ConfigureAwait(false)).Any(entry => entry.Key == update.Key), Is.False);
    }

    private static void VerifyMaterials(GameConfiguration configuration, int count)
    {
        Assert.That(configuration.Items.Count, Is.EqualTo(count + Expected.Length));
        var chinese = CultureInfo.GetCultureInfo("zh-CN");
        foreach (var (group, number, english, localized, width, height) in Expected)
        {
            var item = configuration.Items.Single(item => item.Group == group && item.Number == number);
            Assert.That(item.Name.ValueInNeutralLanguage, Is.EqualTo(english));
            Assert.That(item.Name.GetOwnTranslation(chinese), Is.EqualTo(localized));
            Assert.That((item.Width, item.Height, item.Durability), Is.EqualTo((width, height, (byte)1)));
            Assert.That(item.DropsFromMonsters, Is.False);
            Assert.That(item.IsRepairable, Is.False);
        }
    }

    private static bool IsMaterial(ItemDefinition item) => Expected.Any(row => item.Group == row.Group && item.Number == row.Number);
}
