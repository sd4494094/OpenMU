// <copyright file="AdditionalEquipmentNetworkEncryptionFactoryPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Network.PlugIns;

using System.ComponentModel.DataAnnotations;
using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Uses MuMain encryption for the protocol revision with additional equipment slots.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.OpenSourceClientNetworkEncryptionFactoryPlugIn_Name), Description = nameof(PlugInResources.OpenSourceClientNetworkEncryptionFactoryPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("E079BFC0-7D6F-40AF-8FB0-CB28D604E8A2")]
public class AdditionalEquipmentNetworkEncryptionFactoryPlugIn : OpenSourceClientNetworkEncryptionFactoryPlugIn
{
    /// <summary>
    /// Gets the protocol revision with the expanded inventory address layout.
    /// </summary>
    public static ClientVersion Version { get; } = new(106, 5, ClientLanguage.English);

    /// <inheritdoc />
    public override ClientVersion Key => Version;
}
