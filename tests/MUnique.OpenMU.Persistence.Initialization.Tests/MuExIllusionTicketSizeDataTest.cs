// <copyright file="MuExIllusionTicketSizeDataTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Verifies the selectable MuEx Illusion Temple Covenant footprint update.
/// </summary>
[TestFixture]
internal class MuExIllusionTicketSizeDataTest
{
    /// <summary>
    /// Verifies that the update preserves the default until selection and is cumulative on initialized data.
    /// </summary>
    /// <param name="installVersionOne">Whether the older update version has already been installed.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AlignsItemFootprintWhenSelectedAsync(bool installVersionOne)
    {
        var provider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(provider, NullLoggerFactory.Instance).CreateInitialDataAsync(0, false).ConfigureAwait(false);
        using var context = provider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var definition = configuration.Items.Single(item => item.Group == 13 && item.Number == 51);
        var manager = new PlugInManager(null, NullLoggerFactory.Instance, null, null);
        manager.DiscoverAndRegisterPlugIns(typeof(SetMuExIllusionTicketSizeUpdatePlugIn).Assembly);
        var service = new DataUpdateService(provider, manager);
        var update = new SetMuExIllusionTicketSizeUpdatePlugIn();

        Assert.That((definition.Width, definition.Height), Is.EqualTo((1, 2)));
        Assert.That(update.IsMandatory, Is.False);
        Assert.That(update.RunsOnNewDatabase, Is.True);
        Assert.That((await service.DetermineAvailableUpdatesAsync().ConfigureAwait(false))
            .OfType<SetMuExIllusionTicketSizeUpdatePlugIn>().Single().Key, Is.EqualTo(update.Key));

        if (installVersionOne)
        {
            var prior = context.CreateNew<ConfigurationUpdate>();
            prior.Key = update.Key;
            prior.Version = 1;
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);

        Assert.That((definition.Width, definition.Height), Is.EqualTo((2, 2)));
        var installedUpdate = (await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false))
            .Single(entry => entry.Key == update.Key);
        Assert.That(installedUpdate.Version, Is.EqualTo(1));
        Assert.That(configuration.Items.Count(item => item.Group == 13 && item.Number == 51), Is.EqualTo(1));
    }
}
