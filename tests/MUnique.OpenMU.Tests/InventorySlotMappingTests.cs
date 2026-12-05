// <copyright file="InventorySlotMappingTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameServer.RemoteView.Inventory;

/// <summary>
/// Verifies the expanded inventory wire addresses against the existing storage layout.
/// </summary>
[TestFixture]
public class InventorySlotMappingTests
{
    /// <summary>
    /// Checks all wire addresses in each container, including invalid values and legacy behavior.
    /// </summary>
    [Test]
    public void WireSlotsRoundTripWithinTheirContainer()
    {
        for (var value = 0; value <= byte.MaxValue; value++)
        {
            var slot = (byte)value;
            var inventorySlot = InventorySlotMapping.ToStorageSlot(slot, Storages.Inventory, expanded: true);
            var shopSlot = InventorySlotMapping.ToStorageSlot(slot, Storages.PersonalStore, expanded: true);
            var expectedInventorySlot = value switch
            {
                < 12 => value,
                < 16 => 236 + value - 12,
                < 208 => value - 4,
                _ => byte.MaxValue,
            };
            var expectedShopSlot = value is >= 208 and < 240 ? value - 4 : byte.MaxValue;

            Assert.That(inventorySlot, Is.EqualTo(expectedInventorySlot));
            Assert.That(shopSlot, Is.EqualTo(expectedShopSlot));
            Assert.That(InventorySlotMapping.ToStorageSlot(slot, Storages.Vault, expanded: true), Is.EqualTo(slot));
            Assert.That(InventorySlotMapping.ToStorageSlot(slot, Storages.Trade, expanded: true), Is.EqualTo(slot));
            Assert.That(InventorySlotMapping.ToStorageSlot(slot, Storages.Inventory, expanded: false), Is.EqualTo(slot));
            Assert.That(InventorySlotMapping.ToClientSlot(slot, expanded: false), Is.EqualTo(slot));

            var address = value < 208 ? inventorySlot : shopSlot;
            Assert.That(InventorySlotMapping.ToClientSlot(address, expanded: true),
                Is.EqualTo(value < 240 ? slot : byte.MaxValue));
        }
    }
}
