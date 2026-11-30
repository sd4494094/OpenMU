// <copyright file="EonPlacementDataTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix;

/// <summary>
/// Verifies the NPC placement on fresh and existing configurations.
/// </summary>
[TestFixture]
internal class EonPlacementDataTest
{
    /// <summary>Checks the initialized terrain and the displayed name.</summary>
    [Test]
    public async Task FreshConfigurationPlacesEonOnSafeTileAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await new DataInitialization(provider, new NullLoggerFactory()).CreateInitialDataAsync(1, true).ConfigureAwait(false);
        using var context = provider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var town = configuration.Maps.Single(map => map.Number == 0);
        var spawn = AssertPlacement(town);
        Assert.That(town.TerrainData![3 + (139 * 256) + 145], Is.EqualTo(1));
        Assert.That(town.MonsterSpawns.Count(area => area.X1 <= 145 && area.X2 >= 145 && area.Y1 <= 139 && area.Y2 >= 139), Is.EqualTo(1));
        Assert.That(spawn.MonsterDefinition!.Designation.GetTranslation(CultureInfo.GetCultureInfo("zh-CN")), Is.EqualTo("斗帝·古元"));
    }

    /// <summary>Applies the existing configuration update twice without creating duplicates.</summary>
    [Test]
    public async Task ExistingConfigurationGetsOneNpcAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        using var context = provider.CreateNewContext();
        var configuration = context.CreateNew<GameConfiguration>();
        var town = context.CreateNew<GameMapDefinition>();
        town.Number = 0;
        configuration.Maps.Add(town);
        var update = new AddMartialEmperorEonNpcPlugIn();
        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        var first = AssertPlacement(town);
        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        Assert.That(AssertPlacement(town), Is.SameAs(first));
        Assert.That(configuration.Monsters.Single(), Is.SameAs(first.MonsterDefinition));
    }

    private static MonsterSpawnArea AssertPlacement(GameMapDefinition town)
    {
        var placement = town.MonsterSpawns.Single(spawn => spawn.MonsterDefinition?.Number == EonInitialization.NpcNumber);
        Assert.Multiple(() =>
        {
            Assert.That((placement.X1, placement.Y1), Is.EqualTo((145, 139)));
            Assert.That((placement.X2, placement.Y2), Is.EqualTo((145, 139)));
            Assert.That(placement.Direction, Is.EqualTo(Direction.SouthEast));
            Assert.That(placement.Quantity, Is.EqualTo(1));
            Assert.That(placement.MonsterDefinition!.ObjectKind, Is.EqualTo(NpcObjectKind.PassiveNpc));
        });
        return placement;
    }
}
