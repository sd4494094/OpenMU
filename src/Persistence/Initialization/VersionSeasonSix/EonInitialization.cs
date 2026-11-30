// <copyright file="EonInitialization.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Adds Eon to the Lorencia town square.
/// </summary>
public static class EonInitialization
{
    /// <summary>The shared NPC number used by MuMain.</summary>
    public const short NpcNumber = 712;

    /// <summary>The X coordinate of Eon's placement in Lorencia.</summary>
    public const byte NpcX = 145;

    /// <summary>The Y coordinate of Eon's placement in Lorencia.</summary>
    public const byte NpcY = 139;

    /// <summary>Creates the passive NPC and its spawn when missing.</summary>
    /// <param name="context">The persistence context.</param>
    /// <param name="configuration">The game configuration.</param>
    public static void EnsureConfiguration(IContext context, GameConfiguration configuration)
    {
        var town = configuration.Maps.Single(map => map.Number == 0);
        var npc = configuration.Monsters.SingleOrDefault(monster => monster.Number == NpcNumber);
        if (npc is null)
        {
            npc = context.CreateNew<MonsterDefinition>();
            npc.SetGuid(NpcNumber);
            npc.Number = NpcNumber;
            npc.Designation = Properties.MonsterNames.ResourceManager.GetLocalizedString("MartialEmperorEon");
            npc.ObjectKind = NpcObjectKind.PassiveNpc;
            npc.NpcWindow = NpcWindow.Undefined;
            configuration.Monsters.Add(npc);
        }

        if (configuration.Maps.SelectMany(map => map.MonsterSpawns).Any(spawn => spawn.MonsterDefinition == npc))
        {
            return;
        }

        var placement = context.CreateNew<MonsterSpawnArea>();
        placement.SetGuid(NpcNumber);
        placement.MonsterDefinition = npc;
        placement.X1 = placement.X2 = NpcX;
        placement.Y1 = placement.Y2 = NpcY;
        placement.Quantity = 1;
        placement.Direction = Direction.SouthEast;
        placement.SpawnTrigger = SpawnTrigger.Automatic;
        town.MonsterSpawns.Add(placement);
    }
}
