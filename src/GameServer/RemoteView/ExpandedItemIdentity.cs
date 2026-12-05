// <copyright file="ExpandedItemIdentity.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView;

/// <summary>
/// Encodes a 5-bit group and a 9-bit item number in the first two bytes of a MuMain item record.
/// </summary>
internal static class ExpandedItemIdentity
{
    private const int GroupHighBit = 0x08;
    private const int MaximumGroup = 31;
    private const int MaximumNumber = 511;

    /// <summary>Writes an item identity into its two-byte field.</summary>
    /// <param name="target">The record starting at the item identity.</param>
    /// <param name="group">The item group.</param>
    /// <param name="number">The item number within the group.</param>
    internal static void Write(Span<byte> target, byte group, int number)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(group, (byte)MaximumGroup);
        ArgumentOutOfRangeException.ThrowIfNegative(number);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(number, MaximumNumber);

        // Bits 1 and 2 are free for the Fenrir variant in character appearance.
        target[0] = (byte)(((group & 0x0F) << 4) | ((group & 0x10) >> 1) | (number >> 8));
        target[1] = (byte)number;
    }

    /// <summary>Reads an item identity from the first two record bytes.</summary>
    /// <param name="source">The record starting at the item identity.</param>
    /// <returns>The item group and number.</returns>
    internal static (byte Group, int Number) Read(ReadOnlySpan<byte> source)
        => ((byte)((source[0] >> 4) | ((source[0] & GroupHighBit) << 1)),
            ((source[0] & 1) << 8) | source[1]);
}
