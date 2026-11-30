// <copyright file="AddMartialEmperorEonNpcPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Adds the passive NPC Eon to Lorencia.
/// </summary>
[PlugIn]
[Guid("9c9d8548-1f4c-45a0-b6de-c1bfe9280337")]
public class AddMartialEmperorEonNpcPlugIn : UpdatePlugInBase
{
    /// <inheritdoc/>
    public override string Name => Properties.PlugInResources.ResourceManager.GetString("AddMartialEmperorEonNpc_Name")!;

    /// <inheritdoc/>
    public override string Description => Properties.PlugInResources.ResourceManager.GetString("AddMartialEmperorEonNpc_Description")!;

    /// <inheritdoc/>
    public override string DataInitializationKey => DataInitialization.Id;

    /// <inheritdoc/>
    public override bool IsMandatory => false;

    /// <inheritdoc/>
    public override DateTime CreatedAt => new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc/>
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        EonInitialization.EnsureConfiguration(context, gameConfiguration);
        return ValueTask.CompletedTask;
    }
}
