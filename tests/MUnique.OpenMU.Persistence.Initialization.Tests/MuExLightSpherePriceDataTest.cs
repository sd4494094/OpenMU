// <copyright file="MuExLightSpherePriceDataTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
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
    /// Verifies that the option stays pending in a fresh configuration and only sets the target prices when applied.
    /// </summary>
    [Test]
    public async Task NewDatabaseKeepsDefaultPricesUntilSelectedAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(provider, NullLoggerFactory.Instance).CreateInitialDataAsync(0, false).ConfigureAwait(false);
        using var context = provider.CreateNewContext();
        var config = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var manager = new PlugInManager(null, NullLoggerFactory.Instance, null, null);
        manager.DiscoverAndRegisterPlugIns(typeof(SetMuExLightSpherePricesUpdatePlugIn).Assembly);
        var service = new DataUpdateService(provider, manager);
        var update = (await service.DetermineAvailableUpdatesAsync().ConfigureAwait(false))
            .OfType<SetMuExLightSpherePricesUpdatePlugIn>().Single();
        var spheres = config.Items.Where(IsSphere).OrderBy(item => item.Number).ToArray();
        var controls = config.Items.Where(item => !IsSphere(item)).Select(item => (item.Value, item.PriceDefinition)).ToArray();
        var priceDefinitions = config.ItemPriceDefinitions.ToArray();
        var availability = spheres.Select(item => (item.DropLevel, item.DropsFromMonsters)).ToArray();
        var merchantItems = config.Monsters.SelectMany(npc => npc.MerchantStore?.Items ?? []).ToArray();
        Assert.That(spheres.Select(item => item.Number), Is.EqualTo(new short[] { 70, 71, 72, 73, 74 }));

        Assert.That(update.IsMandatory, Is.False);
        Assert.That(update.RunsOnNewDatabase, Is.True);
        Assert.That(spheres.Select(item => item.Value), Is.All.Zero);
        Assert.That((await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false)).Any(entry => entry.Key == update.Key), Is.False);

        await update.ApplyUpdateAsync(context, config).ConfigureAwait(false);
        await update.ApplyUpdateAsync(context, config).ConfigureAwait(false);

        var fixedPrice = spheres.First().PriceDefinition;
        Assert.That(fixedPrice?.BasePriceFormula, Is.EqualTo("value"));
        Assert.That(spheres.Select(item => item.Value), Is.EqualTo(TierPrices));
        Assert.That(spheres.Select(item => item.PriceDefinition), Is.All.SameAs(fixedPrice));
        Assert.That(config.Items.Where(item => !IsSphere(item)).Select(item => (item.Value, item.PriceDefinition)), Is.EqualTo(controls));
        Assert.That(config.ItemPriceDefinitions, Is.EqualTo(priceDefinitions));
        Assert.That(spheres.Select(item => (item.DropLevel, item.DropsFromMonsters)), Is.EqualTo(availability));
        Assert.That(config.Monsters.SelectMany(npc => npc.MerchantStore?.Items ?? []), Is.EqualTo(merchantItems));
        Assert.That((await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false)).Count(entry => entry.Key == update.Key), Is.EqualTo(1));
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

    private static bool IsSphere(ItemDefinition item) => item is { Group: 12, Number: >= 70 and <= 74 };
}
