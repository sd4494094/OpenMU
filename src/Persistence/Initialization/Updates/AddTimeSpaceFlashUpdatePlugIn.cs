// <copyright file="AddTimeSpaceFlashUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Globalization;
using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Adds the Time-Space Flash skill and book to existing Season 6 configurations.
/// </summary>
[PlugIn]
[Display(Name = UpdateName, Description = UpdateDescription)]
[Guid("5BF723A9-925B-46A9-9B26-B69EE9C51D40")]
public sealed class AddTimeSpaceFlashUpdatePlugIn : UpdatePlugInBase
{
    private const string UpdateName = "Add Time-Space Flash Book";
    private const string UpdateDescription = "Adds the Time-Space Flash skill book for Soul Masters and Grand Masters.";

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInResources.ResourceManager.GetString("AddTimeSpaceFlashUpdate_Name", CultureInfo.CurrentUICulture)
        ?? UpdateName;

    /// <inheritdoc />
    public override string Description => PlugInResources.ResourceManager.GetString("AddTimeSpaceFlashUpdate_Description", CultureInfo.CurrentUICulture)
        ?? UpdateDescription;

    /// <inheritdoc />
    public override int Version => 3;

    /// <inheritdoc />
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override bool RunsOnNewDatabase => true;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 11, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    public override DateTime UpdatedAt => new(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        new TimeSpaceFlashInitializer(context, gameConfiguration).Initialize();
        return ValueTask.CompletedTask;
    }
}
