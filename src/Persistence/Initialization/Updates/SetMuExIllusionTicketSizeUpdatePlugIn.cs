// <copyright file="SetMuExIllusionTicketSizeUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Aligns the MuEx Illusion Temple Covenant inventory footprint with its client item catalog.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.SetMuExIllusionTicketSize_Name), Description = nameof(PlugInResources.SetMuExIllusionTicketSize_Description), ResourceType = typeof(PlugInResources))]
[Guid("0F5E5385-5B33-485F-B381-F9D127C85BCB")]
public sealed class SetMuExIllusionTicketSizeUpdatePlugIn : UpdatePlugInBase
{
    private const byte ItemGroup = 13;
    private const short ItemNumber = 51;
    private const byte ItemWidth = 2;
    private const byte ItemHeight = 2;

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInResources.SetMuExIllusionTicketSize_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.SetMuExIllusionTicketSize_Description;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 4, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override bool RunsOnNewDatabase => true;

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        if (gameConfiguration.Items.FirstOrDefault(item => item.Group == ItemGroup && item.Number == ItemNumber) is { } definition)
        {
            definition.Width = ItemWidth;
            definition.Height = ItemHeight;
        }

        return ValueTask.CompletedTask;
    }
}
