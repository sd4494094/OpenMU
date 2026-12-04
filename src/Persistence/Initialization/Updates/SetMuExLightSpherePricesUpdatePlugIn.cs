// <copyright file="SetMuExLightSpherePricesUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.PlayerActions.Craftings;
using MUnique.OpenMU.Persistence.Initialization.Items;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Enables the MuEx client's seed sphere crafting and its material prices on a Season 6 configuration.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.SetMuExLightSpherePrices_Name), Description = nameof(PlugInResources.SetMuExLightSpherePrices_Description), ResourceType = typeof(PlugInResources))]
[Guid("e9c46911-c909-4191-9a72-dcaba420f5f7")]
public sealed class SetMuExLightSpherePricesUpdatePlugIn : UpdatePlugInBase
{
    private const byte SocketMaterialGroup = 12;
    private const short FirstLightSphere = 70;
    private const short FirstSeed = 60;
    private const short LastSeed = 65;
    private const int SeedPrice = 500_000;
    private const byte SeedSphereRecipe = 43;
    private const byte BaseSuccessRate = 80;
    private const byte MaximumSuccessRate = 90;
    private const int MaterialPriceDivisor = 200_000;
    private const int CraftingFee = 1_000_000;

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
    public override int Version => 2;

    /// <inheritdoc />
    public override DateTime UpdatedAt => new(2026, 12, 4, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override bool RunsOnNewDatabase => true;

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        var end = FirstLightSphere + TierPrices.Length;
        var socketMaterials = gameConfiguration.Items.Where(item => item.Group == SocketMaterialGroup);
        var fixedPrice = new ItemPriceDefinitions(context, gameConfiguration).GetFixedValueDefinition();
        foreach (var sphere in socketMaterials.Where(item => item.Number >= FirstLightSphere && item.Number < end))
        {
            sphere.Value = TierPrices[sphere.Number - FirstLightSphere];
            sphere.PriceDefinition = fixedPrice;
        }

        foreach (var seed in socketMaterials.Where(item => item.Number is >= FirstSeed and <= LastSeed))
        {
            seed.Value = SeedPrice;
            seed.PriceDefinition = fixedPrice;
        }

        var recipes = gameConfiguration.Monsters.Where(monster => monster.NpcWindow == NpcWindow.SeedMaster)
            .SelectMany(monster => monster.ItemCraftings)
            .Where(recipe => recipe.Number == SeedSphereRecipe && recipe.SimpleCraftingSettings is not null);
        foreach (var recipe in recipes)
        {
            recipe.ItemCraftingHandlerClassName = typeof(MuExSeedSphereCrafting).FullName!;
            var settings = recipe.SimpleCraftingSettings!;
            settings.SuccessPercent = BaseSuccessRate;
            settings.MaximumSuccessPercent = MaximumSuccessRate;
            settings.Money = CraftingFee;
            settings.MoneyPerFinalSuccessPercentage = 0;
            settings.NpcPriceDivisor = MaterialPriceDivisor;
        }

        return ValueTask.CompletedTask;
    }
}
