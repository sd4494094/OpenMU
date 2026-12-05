// <copyright file="ExpandedItemGroupsNetworkEncryptionFactoryPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Network.PlugIns;

using System.ComponentModel.DataAnnotations;
using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Uses the existing MuMain encryption for the protocol revision with expanded item groups.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.OpenSourceClientNetworkEncryptionFactoryPlugIn_Name), Description = nameof(PlugInResources.OpenSourceClientNetworkEncryptionFactoryPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("F5A998FB-79A8-469C-A53B-20FC33243894")]
public class ExpandedItemGroupsNetworkEncryptionFactoryPlugIn : OpenSourceClientNetworkEncryptionFactoryPlugIn
{
    /// <inheritdoc/>
    public override ClientVersion Key { get; } = new(106, 4, ClientLanguage.English);
}
