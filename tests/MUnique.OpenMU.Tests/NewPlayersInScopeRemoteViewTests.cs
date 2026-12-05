// <copyright file="NewPlayersInScopeRemoteViewTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Buffers.Binary;
using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameServer;
using MUnique.OpenMU.GameServer.RemoteView;
using MUnique.OpenMU.GameServer.RemoteView.World;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Tests the packets which are sent when players come into the scope of a player.
/// </summary>
[TestFixture]
public class NewPlayersInScopeRemoteViewTests
{
    private const ushort EliteSkeletonSkin = 372;

    /// <summary>
    /// The offset of the skin of the first character in <see cref="AddTransformedCharactersToScope"/>.
    /// </summary>
    private const int SkinOffsetOfFirstCharacter = 9;

    private static ClientVersion ExtendedClient { get; } = new(106, 3, ClientLanguage.Invariant);

    /// <summary>
    /// A transformed player is sent to a client with extended appearance data in the extended layout of 0x45:
    /// the appearance data of the extended serializer, followed by the effects.
    /// </summary>
    [Test]
    public async ValueTask TransformedPlayerIsSentWithExtendedAppearanceAsync()
    {
        var (observer, output) = CreateObserver(ExtendedClient);
        var added = await CreateTransformedPlayerAsync().ConfigureAwait(false);

        await new NewPlayersInScopeExtendedPlugIn(observer).NewPlayersInScopeAsync([added]).ConfigureAwait(false);

        var packets = SplitPackets(output.ToArray());
        Assert.That(packets, Has.Count.EqualTo(1));
        AddTransformedCharacterToScopeExtended packet = packets[0].AsMemory();
        var serializer = observer.AppearanceSerializer;
        var expectedAppearance = new byte[serializer.NeededSpace];
        serializer.WriteAppearanceData(expectedAppearance, added.AppearanceData, true);
        Assert.Multiple(() =>
        {
            Assert.That(serializer, Is.InstanceOf<AppearanceSerializerExtended>());
            Assert.That(packet.Header.Type, Is.EqualTo(0xC2));
            Assert.That(packet.Header.Code, Is.EqualTo(0x45));
            Assert.That(packet.Header.Length, Is.EqualTo(packets[0].Length));
            Assert.That(packet.CharacterCount, Is.EqualTo(1));
            Assert.That(packet.Id & 0x7FFF, Is.EqualTo(added.GetId(observer)));
            Assert.That(packet.Skin, Is.EqualTo(EliteSkeletonSkin));
            Assert.That(packet.Name, Is.EqualTo(added.SelectedCharacter!.Name));
            Assert.That(packet.AppearanceAndEffects[..serializer.NeededSpace].ToArray(), Is.EqualTo(expectedAppearance));
            Assert.That(packet.AppearanceAndEffects[serializer.NeededSpace], Is.EqualTo(0), "effect count");
            Assert.That(packet.AppearanceAndEffects.Length, Is.EqualTo(serializer.NeededSpace + 1));
        });
    }

    /// <summary>
    /// The bytes of a transformed player in the extended layout of 0x45 are at the offsets where the
    /// client reads them (PCREATE_TRANSFORM_EXTENDED), independent of the generated packet accessors.
    /// </summary>
    /// <param name="isSpawned">If set to <c>true</c>, the player is sent as spawned.</param>
    [TestCase(true)]
    [TestCase(false)]
    public async ValueTask TransformedPlayerBytesMatchTheClientLayoutAsync(bool isSpawned)
    {
        var (observer, output) = CreateObserver(ExtendedClient);
        var added = await CreateTransformedPlayerAsync().ConfigureAwait(false);
        added.Id = 0x1234;
        added.Position = new Point(130, 140);
        added.Rotation = Direction.South;
        await added.MagicEffectList.AddEffectAsync(new MagicEffect(TimeSpan.FromMinutes(1), new MagicEffectDefinition { Number = 5, InformObservers = true })).ConfigureAwait(false);
        await added.MagicEffectList.AddEffectAsync(new MagicEffect(TimeSpan.FromMinutes(1), new MagicEffectDefinition { Number = 9, InformObservers = true })).ConfigureAwait(false);

        await new NewPlayersInScopeExtendedPlugIn(observer).NewPlayersInScopeAsync([added], isSpawned).ConfigureAwait(false);

        var packet = SplitPackets(output.ToArray()).Single();
        var id = added.GetId(observer);
        var effects = packet[52..].OrderBy(e => e).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(packet, Has.Length.EqualTo(52 + 2), "5 header bytes, 47 fixed entry bytes and 2 effects");
            Assert.That(packet[..5], Is.EqualTo(new byte[] { 0xC2, 0, 54, 0x45, 1 }));
            Assert.That(packet[5], Is.EqualTo((byte)((id >> 8) | (isSpawned ? 0x80 : 0))), "KeyH");
            Assert.That(packet[6], Is.EqualTo((byte)id), "KeyL");
            Assert.That(packet[7..9], Is.EqualTo(new byte[] { 130, 140 }), "position");
            Assert.That(packet[9..11], Is.EqualTo(new byte[] { EliteSkeletonSkin >> 8, EliteSkeletonSkin & 0xFF }), "TypeH, TypeL");
            Assert.That(packet[11..21], Is.EqualTo("Skeleton\0\0"u8.ToArray()), "name");
            Assert.That(packet[21..23], Is.EqualTo(new byte[] { 130, 140 }), "target");
            Assert.That(packet[23] >> 4, Is.EqualTo(Direction.South.ToPacketByte()), "rotation");
            Assert.That(packet[51], Is.EqualTo(2), "effect count");
            Assert.That(effects, Is.EqualTo(new byte[] { 5, 9 }), "effects");
        });
    }

    /// <summary>
    /// A transformed player doesn't prevent the players after it from being sent.
    /// </summary>
    [Test]
    public async ValueTask PlayersAfterTransformedPlayerAreSentAsync()
    {
        var (observer, output) = CreateObserver(ExtendedClient);
        var transformed = await CreateTransformedPlayerAsync().ConfigureAwait(false);
        var normal = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        normal.SelectedCharacter!.Name = "Normal";

        await new NewPlayersInScopeExtendedPlugIn(observer).NewPlayersInScopeAsync([transformed, normal]).ConfigureAwait(false);

        var packets = SplitPackets(output.ToArray());
        Assert.That(packets.Select(p => p[3]), Is.EqualTo(new byte[] { AddTransformedCharacterToScopeExtendedRef.Code, AddCharacterToScopeExtendedRef.Code }));
    }

    /// <summary>
    /// A transformed player is still sent to a client with the standard appearance data in the standard layout of 0x45.
    /// </summary>
    [Test]
    public async ValueTask TransformedPlayerIsSentWithStandardAppearanceAsync()
    {
        var (observer, output) = CreateObserver(new ClientVersion(6, 3, ClientLanguage.Invariant));
        var added = await CreateTransformedPlayerAsync().ConfigureAwait(false);

        await new NewPlayersInScopePlugIn(observer).NewPlayersInScopeAsync([added]).ConfigureAwait(false);

        var packets = SplitPackets(output.ToArray());
        Assert.That(packets, Has.Count.EqualTo(1));
        AddTransformedCharactersToScope packet = packets[0].AsMemory();
        Assert.Multiple(() =>
        {
            Assert.That(observer.AppearanceSerializer, Is.InstanceOf<AppearanceSerializer>());
            Assert.That(packet.Header.Code, Is.EqualTo(0x45));
            Assert.That(packet.CharacterCount, Is.EqualTo(1));
            Assert.That(BinaryPrimitives.ReadUInt16BigEndian(packets[0].AsSpan(SkinOffsetOfFirstCharacter)), Is.EqualTo(EliteSkeletonSkin));
        });
    }

    /// <summary>
    /// Verifies that an observer only receives the equipped identity when its protocol supports it.
    /// </summary>
    /// <param name="episode">The observer's MuMain protocol revision.</param>
    /// <param name="equippedGroup">The expected group after equipping the item.</param>
    /// <returns>The test task.</returns>
    [TestCase(3, 255)]
    [TestCase(4, 17)]
    public async ValueTask ExpandedEquipmentUpdatesMatchObserverProtocolAsync(byte episode, byte equippedGroup)
    {
        var (observer, output) = CreateObserver(new ClientVersion(106, episode, ClientLanguage.Invariant));
        using var ownedOutput = output;
        await using var actor = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var item = new Persistence.BasicModel.Item
        {
            Definition = new ItemDefinition { Group = 17, Number = 350 },
            ItemSlot = 0,
        };
        var view = new AppearanceChangedExtendedPlugIn(observer);
        await view.AppearanceChangedAsync(actor, item, true).ConfigureAwait(false);
        await view.AppearanceChangedAsync(actor, item, false).ConfigureAwait(false);

        var packets = SplitPackets(output.ToArray());
        Assert.That(packets, Has.Count.EqualTo(2));
        AppearanceChangedExtended equipped = packets[0].AsMemory();
        AppearanceChangedExtended removed = packets[1].AsMemory();
        Assert.Multiple(() =>
        {
            Assert.That(equipped.Header.Code, Is.EqualTo(0x25));
            Assert.That(equipped.ItemGroup, Is.EqualTo(equippedGroup));
            Assert.That(equipped.ItemNumber, Is.EqualTo(350));
            Assert.That(removed.ItemGroup, Is.EqualTo(0xFF));
        });
    }

    /// <summary>
    /// Verifies initial additional equipment and appearance updates for normal and transformed actors.
    /// </summary>
    /// <param name="transformed">Whether the actor is transformed.</param>
    /// <param name="episode">The observer's MuMain protocol revision.</param>
    [TestCase(false, 3)]
    [TestCase(false, 4)]
    [TestCase(false, 5)]
    [TestCase(true, 5)]
    public async ValueTask AdditionalEquipmentAppearsOnlyForSupportedObserversAsync(bool transformed, byte episode)
    {
        var (observer, output) = CreateObserver(new ClientVersion(106, episode, ClientLanguage.English));
        using var ownedOutput = output;
        await using var actor = transformed
            ? await CreateTransformedPlayerAsync().ConfigureAwait(false)
            : await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var identities = new (byte Group, short Number)[] { (17, 202), (18, 20), (18, 0), (17, 350) };
        var inventory = actor.Inventory!;
        var items = new List<DataModel.Entities.Item>();
        for (var index = 0; index < identities.Length; index++)
        {
            var slot = (byte)(InventoryConstants.FirstAdditionalEquipmentSlot + index);
            var type = actor.PersistenceContext.CreateNew<ItemSlotType>();
            type.ItemSlots.Add(slot);
            var identity = identities[index];
            var item = new Persistence.BasicModel.Item
            {
                Definition = new ItemDefinition { Group = identity.Group, Number = identity.Number, ItemSlot = type },
                Durability = 1,
            };
            Assert.That(await inventory.AddItemAsync(slot, item).ConfigureAwait(false), Is.True);
            items.Add(item);
        }

        await new NewPlayersInScopeExtendedPlugIn(observer).NewPlayersInScopeAsync([actor]).ConfigureAwait(false);
        var updates = new AppearanceChangedExtendedPlugIn(observer);
        foreach (var item in items)
        {
            await updates.AppearanceChangedAsync(actor, item, false).ConfigureAwait(false);
            await updates.AppearanceChangedAsync(actor, item, true).ConfigureAwait(false);
        }

        var packets = SplitPackets(output.ToArray());
        Assert.That(packets[0][3], Is.EqualTo(transformed ? 0x45 : 0x12));
        Assert.That(packets.Count, Is.EqualTo(episode == 5 ? 13 : 1));
        if (episode != 5)
        {
            return;
        }

        for (var index = 0; index < identities.Length; index++)
        {
            var slot = InventoryConstants.EquippableSlotsCount + index;
            var identity = identities[index];
            foreach (var (packetIndex, group) in new[] { (1 + index, identity.Group), (5 + index * 2, (byte)255), (6 + index * 2, identity.Group) })
            {
                AppearanceChangedExtended packet = packets[packetIndex].AsMemory();
                Assert.That(packet.Header.Code, Is.EqualTo(0x25));
                Assert.That(packet.ChangedPlayerId, Is.EqualTo(actor.GetId(observer)));
                Assert.That(packet.ItemSlot, Is.EqualTo(slot));
                Assert.That(packet.ItemGroup, Is.EqualTo(group));
                Assert.That(packet.ItemNumber, Is.EqualTo(identity.Number));
            }
        }
    }

    private static async ValueTask<Player> CreateTransformedPlayerAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.Name = "Skeleton";
        player.Attributes!.GetOrCreateAttribute(Stats.TransformationSkin);
        player.Attributes.GetComposableAttribute(Stats.TransformationSkin)!.AddElement(new SimpleElement(EliteSkeletonSkin, AggregateType.AddRaw));
        return player;
    }

    private static (RemotePlayer Player, MemoryStream Output) CreateObserver(ClientVersion clientVersion)
    {
        var manager = new PlugInManager(null, new NullLoggerFactory(), null, null);
        manager.RegisterPlugIn<IViewPlugIn, AppearanceSerializer>();
        manager.RegisterPlugIn<IViewPlugIn, AppearanceSerializerExtended>();
        manager.RegisterPlugIn<IViewPlugIn, AppearanceSerializerExtendedGroups>();
        manager.RegisterPlugIn<IViewPlugIn, ItemSerializerExtended>();
        manager.RegisterPlugIn<IViewPlugIn, ItemSerializerExtendedGroups>();
        var gameContext = new Mock<IGameServerContext>();
        gameContext.Setup(c => c.PersistenceContextProvider).Returns(new Mock<IPersistenceContextProvider>().Object);
        gameContext.Setup(c => c.Configuration).Returns(new GameConfiguration());
        gameContext.Setup(c => c.PlugInManager).Returns(manager);
        gameContext.Setup(c => c.LoggerFactory).Returns(new NullLoggerFactory());
        var (player, output) = CastleSiegeRemoteViewTestHelper.CreatePlayer(gameContext.Object);
        player.ClientVersion = clientVersion;
        return (player, output);
    }

    private static List<byte[]> SplitPackets(byte[] data)
    {
        var result = new List<byte[]>();
        var offset = 0;
        while (offset < data.Length)
        {
            var length = data[offset] is 0xC1 or 0xC3
                ? data[offset + 1]
                : (data[offset + 1] << 8) | data[offset + 2];
            result.Add(data[offset..(offset + length)]);
            offset += length;
        }

        return result;
    }
}
