// <copyright file="AppearanceChangedExtendedPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView.World;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.GameServer.RemoteView.Inventory;
using MUnique.OpenMU.Network;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The extended implementation of the <see cref="IAppearanceChangedPlugIn"/> which is forwarding appearance changes of other players to the game client with specific data packets.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.AppearanceChangedExtendedPlugIn_Name), Description = nameof(PlugInResources.AppearanceChangedExtendedPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("A2F298E4-9F48-402A-B30D-9BC2BA8DEB2E")]
[MinimumClient(106, 3, ClientLanguage.Invariant)]
public class AppearanceChangedExtendedPlugIn : IAppearanceChangedPlugIn
{
    private readonly RemotePlayer _player;

    /// <summary>
    /// Initializes a new instance of the <see cref="AppearanceChangedExtendedPlugIn"/> class.
    /// </summary>
    /// <param name="player">The player.</param>
    public AppearanceChangedExtendedPlugIn(RemotePlayer player) => this._player = player;

    /// <inheritdoc/>
    public ValueTask AppearanceChangedAsync(Player changedPlayer, Item item, bool isEquipped)
    {
        var connection = this._player.Connection;
        if (connection is null || changedPlayer.Inventory is null
            || (InventoryConstants.IsAdditionalEquipmentSlot(item.ItemSlot) && !this._player.SupportsAdditionalEquipmentSlots))
        {
            return ValueTask.CompletedTask;
        }

        return connection.SendAsync(() =>
        {
            WritePacket(connection.Output.GetSpan(AppearanceChangedExtendedRef.Length), this._player, changedPlayer, item, isEquipped);
            return AppearanceChangedExtendedRef.Length;
        });
    }

    /// <summary>
    /// Writes a single appearance update into the observer's output.
    /// </summary>
    /// <param name="target">The packet buffer.</param>
    /// <param name="observer">The receiving player.</param>
    /// <param name="changedPlayer">The player whose appearance is sent.</param>
    /// <param name="item">The equipped or removed item.</param>
    /// <param name="isEquipped">Whether the item is equipped.</param>
    internal static void WritePacket(Span<byte> target, RemotePlayer observer, Player changedPlayer, Item item, bool isEquipped)
    {
        var packet = new AppearanceChangedExtendedRef(target[..AppearanceChangedExtendedRef.Length]);
        var definition = item.Definition;
        var showEquippedItem = isEquipped
                               && (definition is not { Group: >= 16 } || observer.ItemSerializer is ItemSerializerExtendedGroups);
        packet.ChangedPlayerId = changedPlayer.GetId(observer);
        packet.ItemSlot = observer.ToClientSlot(item.ItemSlot);
        packet.ItemGroup = (byte)((showEquippedItem ? definition?.Group : 0xFF) ?? 0xFF);
        packet.ItemNumber = (ushort)(definition?.Number ?? 0xFFFF);
        packet.ItemLevel = item.Level;
        packet.ExcellentFlags = (byte)(ItemSerializerHelper.GetExcellentByte(item) | ItemSerializerHelper.GetFenrirByte(item));
        packet.AncientDiscriminator = (byte)(item.ItemSetGroups.FirstOrDefault(set => set.AncientSetDiscriminator != 0)?.AncientSetDiscriminator ?? 0);
        packet.IsAncientSetComplete = changedPlayer.AppearanceData.FullAncientSetEquipped;
    }
}
