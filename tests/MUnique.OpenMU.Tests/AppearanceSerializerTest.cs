// <copyright file="AppearanceSerializerTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameServer.RemoteView;

/// <summary>
/// Tests the <see cref="AppearanceSerializer"/>.
/// </summary>
[TestFixture]
public class AppearanceSerializerTest
{
    /// <summary>
    /// Verifies the extended group uses a separate cache and leaves empty equipment intact.
    /// </summary>
    [Test]
    public void ExpandedGroupAppearanceUsesSeparateCache()
    {
        var oldSerializer = new AppearanceSerializerExtended();
        var newSerializer = new AppearanceSerializerExtendedGroups();
        var seasonSixSerializer = new AppearanceSerializer();
        var appearance = new Mock<IAppearanceData>();
        var equipped = new Mock<ItemAppearance>();
        equipped.Object.ItemSlot = InventoryConstants.PetSlot;
        equipped.SetupGet(item => item.Definition).Returns(new ItemDefinition { Group = 31, Number = 511 });
        equipped.SetupGet(item => item.VisibleOptions).Returns([ItemOptionTypes.GoldFenrir]);
        appearance.SetupGet(data => data.EquippedItems).Returns([equipped.Object]);

        var oldData = new byte[oldSerializer.NeededSpace];
        var newData = new byte[newSerializer.NeededSpace];
        var seasonSixData = new byte[seasonSixSerializer.NeededSpace];
        var emptySeasonSixData = new byte[seasonSixSerializer.NeededSpace];
        oldSerializer.WriteAppearanceData(oldData, appearance.Object, true);
        newSerializer.WriteAppearanceData(newData, appearance.Object, true);
        seasonSixSerializer.WriteAppearanceData(seasonSixData, appearance.Object, false);
        var emptyAppearance = new Mock<IAppearanceData>();
        emptyAppearance.SetupGet(data => data.EquippedItems).Returns([]);
        seasonSixSerializer.WriteAppearanceData(emptySeasonSixData, emptyAppearance.Object, false);
        Assert.That(seasonSixData, Is.EqualTo(emptySeasonSixData));
        Assert.That(oldData[25..], Is.EqualTo(new byte[] { 0xFF, 0xFF }));
        Assert.That(newData[25..], Is.EqualTo(new byte[] { 0xF9, 0xFF }));
        Assert.That(newData[23..25], Is.EqualTo(new byte[] { 0xFF, 0xFF }));
        oldSerializer.InvalidateCache(appearance.Object);
        newSerializer.InvalidateCache(appearance.Object);

        equipped.SetupGet(item => item.Definition).Returns(new ItemDefinition { Group = 13, Number = 37 });
        newSerializer.WriteAppearanceData(newData, appearance.Object, false);
        Assert.That(newData[25..], Is.EqualTo(new byte[] { 0xD6, 37 }));
    }

    /// <summary>
    /// Checks every identity and its compatibility with the original MuMain high nibble.
    /// </summary>
    [Test]
    public void ExpandedItemIdentityRoundTripsEveryGroupAndNumber()
    {
        Span<byte> bytes = stackalloc byte[2];
        for (byte group = 0; group < 32; group++)
        {
            for (var number = 0; number < 512; number++)
            {
                ExpandedItemIdentity.Write(bytes, group, number);
                Assert.That(ExpandedItemIdentity.Read(bytes), Is.EqualTo((group, number)));
                if (group < 16)
                {
                    Assert.That(bytes[0], Is.EqualTo((group << 4) | (number >> 8)));
                    Assert.That(bytes[1], Is.EqualTo(number & 0xFF));
                }
            }
        }
    }

    /// <summary>
    /// Tests if a new (naked) dark knight with small axe would be serialized correctly.
    /// </summary>
    [Test]
    public void NewDarkKnightWithSmallAxe()
    {
        var serializer = new AppearanceSerializer();
        var appearanceData = new Mock<IAppearanceData>();
        appearanceData.Setup(a => a.CharacterClass).Returns(new CharacterClass { Number = 0x20 >> 3 }); // Dark Knight;
        appearanceData.Setup(a => a.EquippedItems).Returns(this.GetSmallAxeEquipped());
        var data = new byte[serializer.NeededSpace];
        serializer.WriteAppearanceData(data, appearanceData.Object, false);
        var expected = new byte[] { 0x20, 0x00, 0xFF, 0xFF, 0xFF, 0xF3, 0x00, 0x00, 0x00, 0xF8, 0x00, 0x00, 0x20, 0xFF, 0xFF, 0xFF, 0x00, 0x00 };
        Assert.That(data, Is.EquivalentTo(expected));
    }

    private IEnumerable<ItemAppearance> GetSmallAxeEquipped()
    {
        yield return new ItemAppearance { Definition = new ItemDefinition { Group = 1 } };
    }
}
