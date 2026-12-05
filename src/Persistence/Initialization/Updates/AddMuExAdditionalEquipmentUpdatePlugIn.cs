// <copyright file="AddMuExAdditionalEquipmentUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Adds the MuEx item definitions for the four additional equipment slots.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.AddMuExAdditionalEquipment_Name), Description = nameof(PlugInResources.AddMuExAdditionalEquipment_Description), ResourceType = typeof(PlugInResources))]
[Guid("0d43c7ac-561a-4693-bad6-d05663e590bd")]
public sealed class AddMuExAdditionalEquipmentUpdatePlugIn : UpdatePlugInBase
{
    private const byte MountSlot = InventoryConstants.FirstAdditionalEquipmentSlot;
    private const byte FirstEarringSlot = MountSlot + 1;
    private const byte SecondEarringSlot = MountSlot + 2;
    private const byte FlagSlot = MountSlot + 3;

    private static readonly (byte Group, short Number, string NameKey, byte Size, byte Slot)[] Definitions =
    [
        (17, 200, "MuExBlackWolfHorn", 2, MountSlot),
        (17, 201, "MuExGhostWolfHorn", 2, MountSlot),
        (17, 202, "MuExIceCrystalDragonSoul", 1, MountSlot),
        (17, 203, "MuExCrimsonDragonSoul", 1, MountSlot),
        (17, 204, "MuExWarriorMoren", 1, MountSlot),
        (17, 205, "MuExLionKingAslan", 1, MountSlot),
        (17, 206, "MuExShadowFoxGuardian", 1, MountSlot),
        (17, 207, "MuExCrimsonPhantom", 1, MountSlot),
        (17, 208, "MuExBasaka", 1, MountSlot),
        (17, 209, "MuExArtio", 1, MountSlot),
        (17, 350, "MuExClassicFlag", 1, FlagSlot),
        (17, 351, "MuExEnhancedFlag", 1, FlagSlot),
        (18, 0, "MuExErinnysSorrow", 1, SecondEarringSlot),
        (18, 1, "MuExStyxSpirit", 1, SecondEarringSlot),
        (18, 2, "MuExHorusShadow", 1, SecondEarringSlot),
        (18, 3, "MuExCrimsonMoon", 1, SecondEarringSlot),
        (18, 4, "MuExFlameOfOrder", 1, SecondEarringSlot),
        (18, 5, "MuExPowerOfFate", 1, SecondEarringSlot),
        (18, 6, "MuExLeftJadeEarring", 1, SecondEarringSlot),
        (18, 20, "MuExErinnysWrath", 1, FirstEarringSlot),
        (18, 21, "MuExStyxTear", 1, FirstEarringSlot),
        (18, 22, "MuExHorusMark", 1, FirstEarringSlot),
        (18, 23, "MuExForgottenStar", 1, FirstEarringSlot),
        (18, 24, "MuExSourceOfOrder", 1, FirstEarringSlot),
        (18, 25, "MuExSpiritOfFate", 1, FirstEarringSlot),
        (18, 26, "MuExRightJadeEarring", 1, FirstEarringSlot),
    ];

    private static readonly IReadOnlyDictionary<(byte Group, short Number), int> MinimumTotalLevels =
        new Dictionary<(byte, short), int>
        {
            [(17, 200)] = 400, [(17, 201)] = 400, [(17, 202)] = 400, [(17, 203)] = 400,
            [(17, 204)] = 400, [(17, 205)] = 400, [(17, 206)] = 400, [(17, 207)] = 400,
            [(17, 208)] = 400, [(17, 209)] = 400, [(17, 350)] = 400, [(17, 351)] = 400,
            [(18, 0)] = 300, [(18, 1)] = 700, [(18, 2)] = 750, [(18, 3)] = 800,
            [(18, 4)] = 850, [(18, 5)] = 900, [(18, 6)] = 950, [(18, 20)] = 700,
            [(18, 21)] = 750, [(18, 22)] = 800, [(18, 23)] = 850, [(18, 24)] = 900,
            [(18, 25)] = 950, [(18, 26)] = 1000,
        };

    private static readonly (byte Slot, string DescriptionKey)[] Slots =
    [
        (MountSlot, "MuExMount"),
        (FirstEarringSlot, "MuExFirstEarring"),
        (SecondEarringSlot, "MuExSecondEarring"),
        (FlagSlot, "MuExFlag"),
    ];

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInResources.AddMuExAdditionalEquipment_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.AddMuExAdditionalEquipment_Description;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 5, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override bool RunsOnNewDatabase => true;

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        var slotTypes = new Dictionary<byte, ItemSlotType>();
        foreach (var (slot, descriptionKey) in Slots)
        {
            var slotType = gameConfiguration.ItemSlotTypes.FirstOrDefault(type => type.ItemSlots.Count == 1 && type.ItemSlots.Contains(slot));
            if (slotType is null)
            {
                slotType = context.CreateNew<ItemSlotType>();
                slotType.SetGuid(slot);
                slotType.Description = ItemSlotNames.ResourceManager.GetLocalizedString(descriptionKey);
                slotType.ItemSlots.Add(slot);
                gameConfiguration.ItemSlotTypes.Add(slotType);
            }

            slotTypes.Add(slot, slotType);
        }

        var existingIds = gameConfiguration.Items.Select(item => (item.Group, item.Number)).ToHashSet();
        foreach (var (group, number, nameKey, size, slot) in Definitions)
        {
            if (existingIds.Contains((group, number)))
            {
                continue;
            }

            var item = context.CreateNew<ItemDefinition>();
            item.SetGuid(group, number);
            item.Group = group;
            item.Number = number;
            item.Name = ItemNames.ResourceManager.GetLocalizedString(nameKey);
            item.Width = size;
            item.Height = size;
            item.ItemSlot = slotTypes[slot];
            item.DropsFromMonsters = false;
            item.IsRepairable = false;

            var levelRequirement = context.CreateNew<AttributeRequirement>();
            levelRequirement.Attribute = Stats.TotalLevel.GetPersistent(gameConfiguration);
            levelRequirement.MinimumValue = MinimumTotalLevels[(group, number)];
            item.Requirements.Add(levelRequirement);

            // Base durability from the original item table. Gameplay effects and distribution are separate.
            item.Durability = group == 18 ? (byte)130 : byte.MaxValue;
            foreach (var characterClass in gameConfiguration.CharacterClasses)
            {
                item.QualifiedCharacters.Add(characterClass);
            }

            gameConfiguration.Items.Add(item);
        }

        return ValueTask.CompletedTask;
    }
}
