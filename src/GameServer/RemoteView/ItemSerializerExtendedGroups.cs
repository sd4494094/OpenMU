// <copyright file="ItemSerializerExtendedGroups.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Serializes items for the MuMain protocol revision supporting 32 item groups.
/// </summary>
[Guid("B5CCB983-0CCD-408C-BF1A-F542589D7060")]
[PlugIn]
[Display(Name = nameof(PlugInResources.ItemSerializerExtended_Name), Description = nameof(PlugInResources.ItemSerializerExtended_Description), ResourceType = typeof(PlugInResources))]
[MinimumClient(106, 4, ClientLanguage.Invariant)]
public class ItemSerializerExtendedGroups : ItemSerializerExtended
{
    /// <inheritdoc/>
    protected override bool SupportsExpandedGroups => true;
}
