// <copyright file="MuExArcaWarMapDataTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Persistence.Initialization.Updates;

/// <summary>
/// Checks the optional Arca War map update.
/// </summary>
[TestFixture]
internal class MuExArcaWarMapDataTest
{
    /// <summary>
    /// Checks opt-in, internal passages, and replay against an edited map.
    /// </summary>
    [Test]
    public async Task AddsMapAndPassagesOnlyWhenSelectedAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(provider, NullLoggerFactory.Instance)
            .CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = provider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var update = new AddMuExArcaWarMapUpdatePlugIn();
        Assert.That(update.IsMandatory, Is.False);
        Assert.That(update.RunsOnNewDatabase, Is.True);
        Assert.That(configuration.Maps.Any(map => map.Number == 92), Is.False);
        Assert.That((await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false)).Any(entry => entry.Key == update.Key), Is.False);
        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);

        var map = configuration.Maps.Single(candidate => candidate.Number == 92);
        Assert.That(map.Name.GetOwnTranslation(CultureInfo.GetCultureInfo("zh-CN")), Is.EqualTo("阿尔卡战争"));
        Assert.That(map.SafezoneMap?.Number, Is.Zero);
        Assert.That(Convert.ToHexStringLower(SHA256.HashData(map.TerrainData!)),
            Is.EqualTo("b2a5d470ac27d5765cf06cdab67f9076d2f00494512694ada66f5387f11064ab"));
        Assert.That(map.MonsterSpawns, Is.Empty);
        Assert.That(configuration.WarpList.Any(warp => warp.Gate?.Map == map), Is.False);
        Assert.That(map.ExitGates, Has.Count.EqualTo(4));
        Assert.That(map.ExitGates.Any(gate => gate.IsSpawnGate), Is.False);

        var entrances = map.EnterGates.OrderBy(gate => gate.Number).ToArray();
        byte[][] coordinates = [
            [26, 168, 28, 172, 112, 161, 114, 166],
            [115, 168, 118, 170, 33, 167, 37, 170],
            [82, 204, 86, 205, 151, 198, 156, 200],
            [147, 202, 148, 206, 81, 197, 83, 199],
        ];
        Assert.That(entrances.Select(gate => gate.Number), Is.EqualTo(new short[] { 427, 429, 431, 433 }));
        var terrain = new GameMapTerrain(map);
        foreach (var (entrance, bounds) in entrances.Zip(coordinates))
        {
            var exit = entrance.TargetGate!;
            Assert.That(exit.Map, Is.SameAs(map));
            Assert.That(map.ExitGates, Does.Contain(exit));
            Assert.That(new[] { entrance.X1, entrance.Y1, entrance.X2, entrance.Y2, exit.X1, exit.Y1, exit.X2, exit.Y2 },
                Is.EqualTo(bounds));
            for (var y = (int)exit.Y1; y <= exit.Y2; y++)
            {
                for (var x = (int)exit.X1; x <= exit.X2; x++)
                {
                    Assert.That(terrain.WalkMap[x, y], Is.True);
                }
            }
        }

        entrances[0].LevelRequirement = 120;
        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        Assert.That(configuration.Maps.Single(candidate => candidate.Number == 92), Is.SameAs(map));
        Assert.That(map.EnterGates.Single(gate => gate.Number == 427).LevelRequirement, Is.EqualTo(120));
        Assert.That(map.EnterGates, Has.Count.EqualTo(4));
        Assert.That(map.ExitGates, Has.Count.EqualTo(4));
        Assert.That((await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false)).Count(entry => entry.Key == update.Key), Is.EqualTo(1));
    }
}
