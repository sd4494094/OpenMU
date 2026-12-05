// <copyright file="AppearanceSerializerExtendedGroups.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Serializes character appearance for the MuMain protocol revision supporting 32 item groups.
/// </summary>
[Guid("2AADFEB2-21B4-4307-B5EE-5E6794726E8F")]
[PlugIn]
[Display(Name = nameof(PlugInResources.AppearanceSerializerExtended_Name), Description = nameof(PlugInResources.AppearanceSerializerExtended_Description), ResourceType = typeof(PlugInResources))]
[MinimumClient(106, 4, ClientLanguage.Invariant)]
public class AppearanceSerializerExtendedGroups : AppearanceSerializerExtended
{
    /// <inheritdoc/>
    protected override bool SupportsExpandedGroups => true;
}
