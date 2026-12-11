﻿// <copyright file="TimeSpaceFlashInitializationTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.Skills;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Covers fresh initialization and the repeatable update of the Time-Space Flash book.
/// </summary>
[TestFixture]
internal sealed class TimeSpaceFlashInitializationTests
{
    [Test]
    public async Task InitializerAndConfigurationUpdateKeepTheSkillAndBookConsistentAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var initialization = new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory());
        await initialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);

        using var context = provider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        AssertConfiguration(configuration);

        var skill = configuration.Skills.Single(entry => entry.Number == (short)SkillNumber.SpaceFlash);
        var book = configuration.Items.Single(item => item.Group == 15 && item.Number == 37);
        skill.Range = 9;
        book.Name = new MUnique.OpenMU.Interfaces.LocalizedString("Scroll of Time-Space Flash");

        var update = new AddTimeSpaceFlashUpdatePlugIn();
        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        Assert.That(skill.Range, Is.EqualTo(10));

        configuration.Skills.Remove(skill);
        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);

        AssertConfiguration(configuration);
    }

    private static void AssertConfiguration(GameConfiguration configuration)
    {
        var skills = configuration.Skills.Where(skill => skill.Number == (short)SkillNumber.SpaceFlash).ToList();
        var books = configuration.Items.Where(item => item.Group == 15 && item.Number == 37).ToList();

        Assert.That(skills, Has.Count.EqualTo(1));
        Assert.That(books, Has.Count.EqualTo(1));

        var skill = skills[0];
        Assert.That(skill.Range, Is.EqualTo(10));
        Assert.That(skill.SkillType, Is.EqualTo(SkillType.Other));
        Assert.That(skill.QualifiedCharacters.Select(characterClass => characterClass.Number),
            Is.EquivalentTo(new byte[] { 2, 3 }));
        Assert.That(skill.Requirements.Any(requirement =>
            requirement.Attribute?.Id == Stats.Level.Id && requirement.MinimumValue == 280), Is.True);
        Assert.That(skill.Requirements.Any(requirement =>
            requirement.Attribute?.Id == Stats.TotalEnergy.Id && requirement.MinimumValue == 1200), Is.True);

        var book = books[0];
        Assert.That(book.Name.ValueInNeutralLanguage, Is.EqualTo("Book of Time-Space Flash"));
        Assert.That(book.Skill, Is.SameAs(skill));
        Assert.That(book.QualifiedCharacters.Select(characterClass => characterClass.Number),
            Is.EquivalentTo(new byte[] { 2, 3 }));
        Assert.That(book.Requirements.Any(requirement =>
            requirement.Attribute?.Id == Stats.Level.Id && requirement.MinimumValue == 280), Is.True);
        Assert.That(book.Requirements.Any(requirement =>
            requirement.Attribute?.Id == Stats.TotalEnergyRequirementValue.Id && requirement.MinimumValue == 1207), Is.True);
    }
}
