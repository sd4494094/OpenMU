// <copyright file="InventorySlotMapping.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView.Inventory;

using MUnique.OpenMU.GameLogic;
using static MUnique.OpenMU.DataModel.InventoryConstants;

/// <summary>
/// Translates inventory and personal store addresses for clients with four additional equipment slots.
/// </summary>
internal static class InventorySlotMapping
{
    public static byte ToStorageSlot(this Player player, byte slot, Storages storage = Storages.Inventory)
        => ToStorageSlot(slot, storage, player.SupportsAdditionalEquipmentSlots && player is RemotePlayer);

    public static byte ToStorageSlot(byte slot, Storages storage, bool expanded)
    {
        if (!expanded)
        {
            return slot;
        }

        var firstBackpack = EquippableSlotsCount + AdditionalEquipmentSlotCount;
        var firstShop = FirstStoreItemSlotIndex + AdditionalEquipmentSlotCount;
        return storage switch
        {
            Storages.Inventory when slot < EquippableSlotsCount => slot,
            Storages.Inventory when slot < firstBackpack => (byte)(FirstAdditionalEquipmentSlot + slot - EquippableSlotsCount),
            Storages.Inventory when slot < firstShop => (byte)(slot - AdditionalEquipmentSlotCount),
            Storages.PersonalStore when slot >= firstShop && slot < firstShop + StoreSize => (byte)(slot - AdditionalEquipmentSlotCount),
            Storages.Inventory or Storages.PersonalStore => byte.MaxValue,
            _ => slot,
        };
    }

    public static byte ToClientSlot(this RemotePlayer player, byte slot)
        => ToClientSlot(slot, player.SupportsAdditionalEquipmentSlots);

    public static byte ToClientSlot(byte slot, bool expanded)
    {
        if (!expanded || slot < EquippableSlotsCount)
        {
            return slot;
        }

        if (IsAdditionalEquipmentSlot(slot))
        {
            return (byte)(EquippableSlotsCount + slot - FirstAdditionalEquipmentSlot);
        }

        return slot < FirstStoreItemSlotIndex + StoreSize ? (byte)(slot + AdditionalEquipmentSlotCount) : byte.MaxValue;
    }
}
