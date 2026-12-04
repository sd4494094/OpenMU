// <copyright file="AddMuExArcaWarMapUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.Persistence.Initialization.Version075.Maps;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Adds the MuEx Arca War map and its four internal gates.
/// </summary>
[PlugIn]
[Display(Name = UpdateName, Description = UpdateDescription)]
[Guid("F2AEEBB6-F03A-4A58-BC72-C1D6E6EBDFD8")]
public sealed class AddMuExArcaWarMapUpdatePlugIn : UpdatePlugInBase
{
    private const short MapNumber = 92;
    private const string UpdateName = "MuEx Arca War map 92";
    private const string UpdateDescription = "Adds the MuEx Arca War terrain and internal gates.";
    private static readonly (short Number, GateBounds Entrance, GateBounds Exit)[] InternalGates =
    [
        (427, new(26, 168, 28, 172), new(112, 161, 114, 166)),
        (429, new(115, 168, 118, 170), new(33, 167, 37, 170)),
        (431, new(82, 204, 86, 205), new(151, 198, 156, 200)),
        (433, new(147, 202, 148, 206), new(81, 197, 83, 199)),
    ];

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => UpdateName;

    /// <inheritdoc />
    public override string Description => UpdateDescription;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 4, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override bool RunsOnNewDatabase => true;

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        if (gameConfiguration.Maps.Any(map => map.Number == MapNumber))
        {
            return ValueTask.CompletedTask;
        }

        var terrain = TerrainUpdateHelper.ReadTerrainResource("Terrain92.att")
            ?? throw new InvalidOperationException("The Arca War terrain resource is missing.");
        var safezone = gameConfiguration.Maps.Single(map => map.Number == Lorencia.Number);
        var map = context.CreateNew<GameMapDefinition>();
        map.SetGuid(MapNumber, 0);
        map.Number = MapNumber;
        map.Name = MapNames.ResourceManager.GetLocalizedString("ArcaWar");
        map.TerrainData = terrain;
        map.ExpMultiplier = 1;
        map.SafezoneMap = safezone;

        foreach (var (number, entrance, exit) in InternalGates)
        {
            var target = context.CreateNew<ExitGate>();
            target.Map = map;
            exit.SetBounds(target);
            map.ExitGates.Add(target);

            var gate = context.CreateNew<EnterGate>();
            gate.Number = number;
            gate.TargetGate = target;
            entrance.SetBounds(gate);
            map.EnterGates.Add(gate);
        }

        gameConfiguration.Maps.Add(map);
        return ValueTask.CompletedTask;
    }

    private readonly record struct GateBounds(byte X1, byte Y1, byte X2, byte Y2)
    {
        public void SetBounds(Gate gate)
        {
            gate.X1 = this.X1;
            gate.Y1 = this.Y1;
            gate.X2 = this.X2;
            gate.Y2 = this.Y2;
        }
    }
}
