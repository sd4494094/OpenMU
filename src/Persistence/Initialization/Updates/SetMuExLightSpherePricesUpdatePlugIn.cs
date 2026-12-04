// <copyright file="SetMuExLightSpherePricesUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Items;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Enables the MuEx client catalog's fixed light sphere prices on a Season 6 configuration.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.SetMuExLightSpherePrices_Name), Description = nameof(PlugInResources.SetMuExLightSpherePrices_Description), ResourceType = typeof(PlugInResources))]
[Guid("e9c46911-c909-4191-9a72-dcaba420f5f7")]
public sealed class SetMuExLightSpherePricesUpdatePlugIn : UpdatePlugInBase
{
    private const byte LightSphereGroup = 12;
    private const short FirstLightSphere = 70;

    // Fixed client values from MuEx Item.bmd for unmounted light spheres.
    private static readonly int[] TierPrices = [100_000, 150_000, 200_000, 250_000, 300_000];

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInResources.SetMuExLightSpherePrices_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.SetMuExLightSpherePrices_Description;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 4, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override bool RunsOnNewDatabase => true;

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        var end = FirstLightSphere + TierPrices.Length;
        var spheres = gameConfiguration.Items.Where(item => item.Group == LightSphereGroup && item.Number >= FirstLightSphere && item.Number < end);
        var fixedPrice = new ItemPriceDefinitions(context, gameConfiguration).GetFixedValueDefinition();
        foreach (var item in spheres)
        {
            item.Value = TierPrices[item.Number - FirstLightSphere];
            item.PriceDefinition = fixedPrice;
        }

        return ValueTask.CompletedTask;
    }
}
