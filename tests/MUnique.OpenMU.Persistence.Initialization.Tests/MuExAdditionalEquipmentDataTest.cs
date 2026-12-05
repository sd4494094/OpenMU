// <copyright file="MuExAdditionalEquipmentDataTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Testing;

/// <summary>
/// Verifies the optional configuration update for the additional equipment slots.
/// </summary>
[TestFixture]
internal class MuExAdditionalEquipmentDataTest
{
    /// <summary>
    /// A new database leaves the update available for an operator to install.
    /// </summary>
    [Test]
    public async Task InstallsOnlyWhenSelectedAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var initializer = new VersionSeasonSix.DataInitialization(provider, NullLoggerFactory.Instance);
        await initializer.CreateInitialDataAsync(1, false).ConfigureAwait(false);
        await VerifyInstallationAsync(provider).ConfigureAwait(false);
    }

    /// <summary>
    /// Persists the equipment definitions via the normal update service.
    /// </summary>
    [Test]
    [Explicit("Requires OPENMU_INTEGRATION_TEST_CONNECTION pointing to a disposable local PostgreSQL cluster.")]
    [NonParallelizable]
    public async Task PersistsThroughTheUpdateServiceAsync()
    {
        await using var database = await PostgreSqlTestDatabase.CreateAsync(initializeConfiguration: true).ConfigureAwait(false);
        var provider = new PersistenceContextProvider(NullLoggerFactory.Instance, null);
        await VerifyInstallationAsync(provider).ConfigureAwait(false);
    }

    /// <summary>
    /// Keeps custom definitions and reuses any existing type with the same single slot.
    /// </summary>
    [Test]
    public async Task PreservesCustomEquipmentAndSlotTypeAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var initializer = new VersionSeasonSix.DataInitialization(provider, NullLoggerFactory.Instance);
        await initializer.CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = provider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var slot = context.CreateNew<ItemSlotType>();
        slot.ItemSlots.Add(236);
        configuration.ItemSlotTypes.Add(slot);
        var custom = context.CreateNew<ItemDefinition>();
        custom.Group = 17;
        custom.Number = 200;
        custom.ItemSlot = slot;
        custom.Durability = 17;
        var customRequirement = context.CreateNew<AttributeRequirement>();
        customRequirement.Attribute = Stats.TotalStrengthRequirementValue.GetPersistent(configuration);
        customRequirement.MinimumValue = 1234;
        custom.Requirements.Add(customRequirement);
        configuration.Items.Add(custom);

        await new AddMuExAdditionalEquipmentUpdatePlugIn().ApplyUpdateAsync(context, configuration).ConfigureAwait(false);

        Assert.That(configuration.Items.Count(IsAdditionalEquipment), Is.EqualTo(26));
        Assert.That(configuration.Items.Single(item => item.Number == 200), Is.SameAs(custom));
        Assert.That(custom.Durability, Is.EqualTo(17));
        Assert.That(custom.Requirements.Single(), Is.SameAs(customRequirement));
        foreach (var slotNumber in new byte[] { 236, 237, 238, 239 })
        {
            Assert.That(configuration.ItemSlotTypes.Count(type => type.ItemSlots.Count == 1 && type.ItemSlots.Contains(slotNumber)), Is.EqualTo(1));
        }
        Assert.That(configuration.Items.Single(item => item.Number == 201).ItemSlot, Is.SameAs(slot));
    }

    private static async Task VerifyInstallationAsync(IPersistenceContextProvider provider)
    {
        var manager = new PlugInManager(null, NullLoggerFactory.Instance, null, null);
        manager.DiscoverAndRegisterPlugIns(typeof(AddMuExAdditionalEquipmentUpdatePlugIn).Assembly);
        var service = new DataUpdateService(provider, manager);
        var update = (await service.DetermineAvailableUpdatesAsync().ConfigureAwait(false))
            .OfType<AddMuExAdditionalEquipmentUpdatePlugIn>().Single();

        Assert.That(update.IsMandatory, Is.False);
        Assert.That(update.RunsOnNewDatabase, Is.True);
        Assert.That((await service.DetermineMandatoryUpdatesAsync().ConfigureAwait(false)).Any(entry => entry.Key == update.Key), Is.False);

        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            Assert.That(configuration.Items.Any(IsAdditionalEquipment), Is.False);
            Assert.That(configuration.ItemSlotTypes.Any(UsesAdditionalSlot), Is.False);
        }

        var progress = new Progress<(Guid CurrentUpdatingKey, bool IsCompleted)>();
        for (var attempt = 0; attempt < 2; attempt++)
        {
            await service.ApplyUpdatesAsync([update], progress).ConfigureAwait(false);
            using var context = provider.CreateNewContext();
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var items = configuration.Items.Where(IsAdditionalEquipment).ToArray();
            var countBySlot = new Dictionary<int, int> { [236] = 10, [237] = 7, [238] = 7, [239] = 2 };
            Assert.That(items.Length, Is.EqualTo(26));
            Assert.That(items.Select(item => item.GetId()).Distinct().Count(), Is.EqualTo(26));
            Assert.That(configuration.ItemSlotTypes.Count(UsesAdditionalSlot), Is.EqualTo(countBySlot.Count));
            foreach (var (slot, expectedCount) in countBySlot)
            {
                Assert.That(items.Count(item => item.ItemSlot!.ItemSlots.Single() == slot), Is.EqualTo(expectedCount));
            }

            Assert.That(items.All(item => item.QualifiedCharacters.Count == configuration.CharacterClasses.Count
                && !item.DropsFromMonsters && !item.IsRepairable), Is.True);
            Assert.That(items.All(item => item.Requirements.Count == 1
                && item.Requirements.Single().Attribute == Stats.TotalLevel.GetPersistent(configuration)), Is.True);
            Assert.That(items.Single(item => item is { Group: 18, Number: 20 }).Requirements.Single().MinimumValue, Is.EqualTo(700));
            Assert.That(items.Single(item => item is { Group: 18, Number: 26 }).Requirements.Single().MinimumValue, Is.EqualTo(1000));
            Assert.That(items.Count(item => item is { Width: 2, Height: 2, Group: 17, Number: 200 or 201 }), Is.EqualTo(2));
            Assert.That(items.Count(item => item is { Width: 1, Height: 1 }), Is.EqualTo(24));
            Assert.That(items.All(item => item.Durability == (item.Group == 18 ? 130 : 255)), Is.True);
            var chinese = CultureInfo.GetCultureInfo("zh-CN");
            Assert.That(items.Single(item => item is { Group: 17, Number: 202 }).Name.GetOwnTranslation(chinese), Is.EqualTo("龙魂(冰晶)"));
            Assert.That(items.Single(item => item is { Group: 18, Number: 20 }).ItemSlot!.ItemSlots.Single(), Is.EqualTo(237));
            Assert.That(items.Single(item => item is { Group: 18, Number: 0 }).ItemSlot!.ItemSlots.Single(), Is.EqualTo(238));
            Assert.That((await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false)).Count(entry => entry.Key == update.Key), Is.EqualTo(1));
        }

        Assert.That((await service.DetermineAvailableUpdatesAsync().ConfigureAwait(false)).Any(entry => entry.Key == update.Key), Is.False);
    }

    private static bool IsAdditionalEquipment(ItemDefinition item) => item
        is { Group: 17, Number: (>= 200 and <= 209) or 350 or 351 }
        or { Group: 18, Number: (>= 0 and <= 6) or (>= 20 and <= 26) };

    private static bool UsesAdditionalSlot(ItemSlotType slotType)
        => slotType.ItemSlots.Any(slot => InventoryConstants.IsAdditionalEquipmentSlot((byte)slot));
}
