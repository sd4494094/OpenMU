// <copyright file="TimeSpaceFlashInitializer.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.Items;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.Persistence.Initialization.Skills;

/// <summary>
/// Initializes the Time-Space Flash skill and its learning scroll.
/// </summary>
internal sealed class TimeSpaceFlashInitializer : SkillsInitializerBase
{
    private const short SkillId = (short)SkillNumber.SpaceFlash;
    private const byte ScrollGroup = 15;
    private const short ScrollNumber = 37;
    private const byte ScrollDropLevel = 100;
    private const int ScrollEnergyFactor = 106;

    /// <summary>
    /// Initializes a new instance of the <see cref="TimeSpaceFlashInitializer"/> class.
    /// </summary>
    /// <param name="context">The persistence context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public TimeSpaceFlashInitializer(IContext context, GameConfiguration gameConfiguration)
        : base(context, gameConfiguration)
    {
    }

    /// <summary>
    /// Creates the skill and learning scroll if needed.
    /// </summary>
    public override void Initialize()
    {
        if (this.GameConfiguration.Skills.All(skill => skill.Number != SkillId))
        {
            this.CreateSkill(
                SkillNumber.SpaceFlash,
                SkillNames.ResourceManager.GetLocalizedString("TimeSpaceFlash"),
                CharacterClasses.SoulMasterAndGrandMaster,
                DamageType.Wizardry,
                distance: 9,
                manaConsumption: 60,
                levelRequirement: 280,
                energyRequirement: 1200,
                skillType: SkillType.Other);
        }

        var skill = this.GameConfiguration.Skills.First(entry => entry.Number == SkillId);
        var scroll = this.GameConfiguration.Items.FirstOrDefault(item => item.Group == ScrollGroup && item.Number == ScrollNumber);
        if (scroll is null)
        {
            this.CreateScroll(skill);
        }
        else
        {
            scroll.Skill = skill;
        }
    }

    private void CreateScroll(Skill skill)
    {
        var scroll = this.Context.CreateNew<ItemDefinition>();
        this.GameConfiguration.Items.Add(scroll);
        scroll.Group = ScrollGroup;
        scroll.Number = ScrollNumber;
        scroll.Skill = skill;
        scroll.Width = 1;
        scroll.Height = 2;
        scroll.Name = ItemNames.ResourceManager.GetLocalizedString("TimeSpaceFlashScroll");
        scroll.DropLevel = ScrollDropLevel;
        scroll.DropsFromMonsters = true;
        scroll.Durability = 1;
        scroll.Value = 1_200_000;
        scroll.IsRepairable = false;
        scroll.SetGuid(scroll.Group, scroll.Number);

        this.CreateItemRequirementIfNeeded(scroll, Stats.Level, 280);
        var requiredEnergy = OrbRequirements.CalculateScrollEnergy(ScrollEnergyFactor, ScrollDropLevel, 280);
        this.CreateItemRequirementIfNeeded(scroll, Stats.TotalEnergyRequirementValue, requiredEnergy);

        foreach (var characterClass in this.GameConfiguration.DetermineCharacterClasses(CharacterClasses.SoulMasterAndGrandMaster))
        {
            scroll.QualifiedCharacters.Add(characterClass);
        }
    }
}
