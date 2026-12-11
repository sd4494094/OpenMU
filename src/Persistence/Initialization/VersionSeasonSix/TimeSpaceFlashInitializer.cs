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
/// Initializes the Time-Space Flash skill and its learning book.
/// </summary>
internal sealed class TimeSpaceFlashInitializer : SkillsInitializerBase
{
    private const short SkillId = (short)SkillNumber.SpaceFlash;
    private const byte BookGroup = 15;
    private const short BookNumber = 37;
    private const byte BookDropLevel = 100;
    private const int BookEnergyFactor = 106;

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
    /// Creates the skill and learning book if needed.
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
                distance: 10,
                manaConsumption: 60,
                levelRequirement: 280,
                energyRequirement: 1200,
                skillType: SkillType.Other);
        }

        var skill = this.GameConfiguration.Skills.First(entry => entry.Number == SkillId);
        skill.Range = 10;
        var book = this.GameConfiguration.Items.FirstOrDefault(item => item.Group == BookGroup && item.Number == BookNumber);
        if (book is null)
        {
            this.CreateBook(skill);
        }
        else
        {
            book.Skill = skill;
            book.Name = ItemNames.ResourceManager.GetLocalizedString("TimeSpaceFlashBook");
        }
    }

    private void CreateBook(Skill skill)
    {
        var book = this.Context.CreateNew<ItemDefinition>();
        this.GameConfiguration.Items.Add(book);
        book.Group = BookGroup;
        book.Number = BookNumber;
        book.Skill = skill;
        book.Width = 1;
        book.Height = 2;
        book.Name = ItemNames.ResourceManager.GetLocalizedString("TimeSpaceFlashBook");
        book.DropLevel = BookDropLevel;
        book.DropsFromMonsters = true;
        book.Durability = 1;
        book.Value = 1_200_000;
        book.IsRepairable = false;
        book.SetGuid(book.Group, book.Number);

        this.CreateItemRequirementIfNeeded(book, Stats.Level, 280);
        var requiredEnergy = OrbRequirements.CalculateScrollEnergy(BookEnergyFactor, BookDropLevel, 280);
        this.CreateItemRequirementIfNeeded(book, Stats.TotalEnergyRequirementValue, requiredEnergy);

        foreach (var characterClass in this.GameConfiguration.DetermineCharacterClasses(CharacterClasses.SoulMasterAndGrandMaster))
        {
            book.QualifiedCharacters.Add(characterClass);
        }
    }
}
