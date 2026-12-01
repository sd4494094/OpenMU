// <copyright file="AddMuExFactoryMaterialsUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Adds the MuEx factory material definitions supported by the Season 6 item groups.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.AddMuExFactoryMaterials_Name), Description = nameof(PlugInResources.AddMuExFactoryMaterials_Description), ResourceType = typeof(PlugInResources))]
[Guid("da78cdc8-c63c-42b5-95f7-82de6f3ca7dc")]
public sealed class AddMuExFactoryMaterialsUpdatePlugIn : UpdatePlugInBase
{
    private static readonly (byte Group, short Number, string NameKey, byte Width, byte Height)[] Materials =
    [
        (13, 300, "MuExGarudaFlame", 1, 2),
        (13, 302, "MuExGoldenEmblem", 1, 1),
        (13, 303, "MuExUrielFeather", 1, 2),
        (13, 304, "MuExPureWingCoreDesign", 2, 2),
        (13, 308, "MuExFourthWingRelic", 2, 2),
        (13, 309, "MuExFifthWingRelic", 2, 2),
        (14, 301, "MuExPhantomSteedSeal", 1, 1),
        (14, 302, "MuExDragonSoulSeal", 1, 1),
        (14, 303, "MuExValiantLionSeal", 1, 1),
        (14, 304, "MuExScarletFlameEmblem", 1, 1),
        (14, 305, "MuExDivineBeastSeal", 1, 1),
    ];

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInResources.AddMuExFactoryMaterials_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.AddMuExFactoryMaterials_Description;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override bool RunsOnNewDatabase => true;

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        var existingIds = gameConfiguration.Items.Select(item => (item.Group, item.Number)).ToHashSet();
        foreach (var (group, number, nameKey, width, height) in Materials)
        {
            if (existingIds.Contains((group, number)))
            {
                continue;
            }

            var item = context.CreateNew<ItemDefinition>();
            item.Group = group;
            item.Number = number;
            item.Name = ItemNames.ResourceManager.GetLocalizedString(nameKey);
            item.Width = width;
            item.Height = height;

            // Match the single-unit convention of the existing optional material definitions.
            // Factory recipes and item acquisition rules are configured separately.
            item.Durability = 1;
            item.DropsFromMonsters = false;
            item.IsRepairable = false;
            item.SetGuid(group, number);
            gameConfiguration.Items.Add(item);
        }

        return ValueTask.CompletedTask;
    }
}
