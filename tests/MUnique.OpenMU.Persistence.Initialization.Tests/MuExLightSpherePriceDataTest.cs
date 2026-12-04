// <copyright file="MuExLightSpherePriceDataTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.PlayerActions.Craftings;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Verifies the optional MuEx light sphere price data.
/// </summary>
[TestFixture]
internal class MuExLightSpherePriceDataTest
{
    private static readonly int[] TierPrices = [100_000, 150_000, 200_000, 250_000, 300_000];

    /// <summary>
    /// Verifies selection on a fresh configuration and upgrading the first version without duplicating it.
    /// </summary>
    /// <param name="installVersionOne">Whether to seed the update's version-one prices and history.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AppliesPricesAndRecipeWhenSelectedAsync(bool installVersionOne)
    {
        var provider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(provider, NullLoggerFactory.Instance).CreateInitialDataAsync(0, false).ConfigureAwait(false);
        using var context = provider.CreateNewContext();
        var config = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var manager = new PlugInManager(null, NullLoggerFactory.Instance, null, null);
        manager.DiscoverAndRegisterPlugIns(typeof(SetMuExLightSpherePricesUpdatePlugIn).Assembly);
        var service = new DataUpdateService(provider, manager);
        var spheres = config.Items.Where(IsSphere).OrderBy(item => item.Number).ToArray();
        var seeds = config.Items.Where(IsSeed).OrderBy(item => item.Number).ToArray();
        var controls = config.Items.Where(item => !IsSphere(item) && !IsSeed(item))
            .Select(item => (item.Value, item.PriceDefinition)).ToArray();
        var recipe = config.Monsters.Where(npc => npc.NpcWindow == NpcWindow.SeedMaster)
            .SelectMany(npc => npc.ItemCraftings).Single(crafting => crafting.Number == 43);
        var settings = recipe.SimpleCraftingSettings!;
        var requiredItems = settings.RequiredItems.ToArray();
        Assert.That(recipe.ItemCraftingHandlerClassName, Is.EqualTo(typeof(SeedSphereCrafting).FullName));
        Assert.That(settings.NpcPriceDivisor, Is.Zero);
        var priceDefinitions = config.ItemPriceDefinitions.ToArray();
        var availability = spheres.Select(item => (item.DropLevel, item.DropsFromMonsters)).ToArray();
        var merchantItems = config.Monsters.SelectMany(npc => npc.MerchantStore?.Items ?? []).ToArray();
        Assert.That(spheres.Select(item => item.Number), Is.EqualTo(new short[] { 70, 71, 72, 73, 74 }));

        var installedBefore = new SetMuExLightSpherePricesUpdatePlugIn().Key;
        if (installVersionOne)
        {
            var v1Price = priceDefinitions.Single(price => price.BasePriceFormula == "value");
            for (var index = 0; index < spheres.Length; index++)
            {
                spheres[index].Value = TierPrices[index];
                spheres[index].PriceDefinition = v1Price;
            }

            var v1 = context.CreateNew<ConfigurationUpdate>();
            v1.Key = installedBefore;
            v1.Version = 1;
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var update = (await service.DetermineAvailableUpdatesAsync().ConfigureAwait(false))
            .OfType<SetMuExLightSpherePricesUpdatePlugIn>().Single();
        Assert.That(update.IsMandatory, Is.False);
        Assert.That(update.RunsOnNewDatabase, Is.True);
        Assert.That(seeds.Select(item => item.Value), Is.All.Zero);
        Assert.That((await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false)).Any(entry => entry.Key == update.Key),
            Is.EqualTo(installVersionOne));

        await update.ApplyUpdateAsync(context, config).ConfigureAwait(false);
        await update.ApplyUpdateAsync(context, config).ConfigureAwait(false);

        var fixedPrice = spheres.First().PriceDefinition;
        Assert.That(fixedPrice?.BasePriceFormula, Is.EqualTo("value"));
        Assert.That(spheres.Select(item => item.Value), Is.EqualTo(TierPrices));
        Assert.That(spheres.Select(item => item.PriceDefinition), Is.All.SameAs(fixedPrice));
        Assert.That(seeds.Length, Is.EqualTo(6));
        Assert.That(seeds.Select(item => item.Value), Is.All.EqualTo(500_000));
        Assert.That(seeds.Select(item => item.PriceDefinition), Is.All.SameAs(fixedPrice));
        Assert.That(config.Items.Where(item => !IsSphere(item) && !IsSeed(item)).Select(item => (item.Value, item.PriceDefinition)), Is.EqualTo(controls));
        Assert.That(recipe.ItemCraftingHandlerClassName, Is.EqualTo(typeof(MuExSeedSphereCrafting).FullName));
        Assert.That(settings.RequiredItems, Is.EquivalentTo(requiredItems));
        Assert.That((settings.SuccessPercent, settings.MaximumSuccessPercent, settings.NpcPriceDivisor, settings.Money),
            Is.EqualTo(((byte)80, (byte)90, 200_000, 1_000_000)));
        Assert.That(config.ItemPriceDefinitions, Is.EqualTo(priceDefinitions));
        Assert.That(spheres.Select(item => (item.DropLevel, item.DropsFromMonsters)), Is.EqualTo(availability));
        Assert.That(config.Monsters.SelectMany(npc => npc.MerchantStore?.Items ?? []), Is.EqualTo(merchantItems));
        var installed = (await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false)).Single(entry => entry.Key == update.Key);
        Assert.That(installed.Version, Is.EqualTo(2));
    }

    /// <summary>
    /// Verifies that a configuration without the shared fixed price can apply the update repeatedly.
    /// </summary>
    [Test]
    public async Task CreatesMissingFixedPriceOnExistingDatabaseAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        using var context = provider.CreateNewContext();
        var config = context.CreateNew<GameConfiguration>();
        var sphere = context.CreateNew<ItemDefinition>();
        sphere.Group = 12;
        sphere.Number = 74;
        config.Items.Add(sphere);
        var update = new SetMuExLightSpherePricesUpdatePlugIn();

        await update.ApplyUpdateAsync(context, config).ConfigureAwait(false);
        await update.ApplyUpdateAsync(context, config).ConfigureAwait(false);

        Assert.That(config.ItemPriceDefinitions.Single(), Is.SameAs(sphere.PriceDefinition));
        Assert.That(sphere.Value, Is.EqualTo(300_000));
        Assert.That(sphere.PriceDefinition!.BasePriceFormula, Is.EqualTo("value"));
    }

    private static bool IsSeed(ItemDefinition item) => item is { Group: 12, Number: >= 60 and <= 65 };

    private static bool IsSphere(ItemDefinition item) => item is { Group: 12, Number: >= 70 and <= 74 };
}
