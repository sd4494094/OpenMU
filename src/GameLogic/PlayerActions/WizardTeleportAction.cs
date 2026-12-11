// <copyright file="WizardTeleportAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions;

using System.ComponentModel;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Action to warp to another place through a gate.
/// </summary>
public class WizardTeleportAction
{
    /// <summary>
    /// The skill number assigned to Time-Space Flash.
    /// </summary>
    public const ushort TimeSpaceFlashSkillId = 240;

    /// <summary>
    /// The warp request marker used by the client to identify Time-Space Flash.
    /// </summary>
    public const ushort TimeSpaceFlashRequestMarker = ushort.MaxValue;

    private const ushort TeleportSkillId = 6;
    private const ushort TeleportTargetSkillId = 15;

    private static readonly short[] PreventingMagicEffects =
    {
        0x39, // Stone
        0x3D, // Stun
        0x48, // Sleep
        0x92, // Freeze2
        0x93, // Earth Binds
    };

    /// <summary>
    /// Tries to teleport to the specified target with the teleport skill.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="target">The target.</param>
    /// <param name="skillNumber">The teleport skill number.</param>
    public async ValueTask TryTeleportWithSkillAsync(Player player, Point target, ushort skillNumber)
    {
        var timeSpaceFlash = skillNumber == TimeSpaceFlashSkillId;
        var reserved = false;

        if (skillNumber is not (TeleportSkillId or TimeSpaceFlashSkillId)
            || player.IsAtSafezone()
            || !player.IsActive()
            || player.IsTeleporting
            || player.SkillList?.GetSkill(skillNumber) is not { Skill: { } skill } skillEntry
            || !player.CurrentMap!.Terrain.WalkMap[target.X, target.Y]
            || player.CurrentMap.Terrain.SafezoneMap[target.X, target.Y]
            || !player.IsInRange(target, skill.Range)
            || !CanPlayerBeTeleported(player)
            || IsTeleportPreventedByPlugIns(player, target))
        {
            await player.InvokeViewPlugInAsync<ITeleportPlugIn>(p => p.ShowTeleportedAsync()).ConfigureAwait(false);
            return;
        }

        if (timeSpaceFlash)
        {
            reserved = player.TryReserveTimeSpaceFlashTeleport();
            if (!reserved)
            {
                await player.InvokeViewPlugInAsync<ITeleportPlugIn>(p => p.ShowTeleportedAsync()).ConfigureAwait(false);
                return;
            }
        }

        bool consumed;
        try
        {
            consumed = await player.TryConsumeForSkillAsync(skillEntry).ConfigureAwait(false);
        }
        catch
        {
            if (reserved)
            {
                player.ReleaseTimeSpaceFlashTeleport();
            }

            throw;
        }

        if (!consumed)
        {
            if (reserved)
            {
                player.ReleaseTimeSpaceFlashTeleport();
            }

            await player.InvokeViewPlugInAsync<ITeleportPlugIn>(p => p.ShowTeleportedAsync()).ConfigureAwait(false);
            return;
        }

        if (reserved)
        {
            player.CommitTimeSpaceFlashTeleport();
            _ = CompleteTimeSpaceFlashTeleportAsync(player, target, skill);
        }
        else
        {
            _ = player.TeleportAsync(target, skill);
        }
    }

    /// <summary>
    /// Tries to teleport the target with the 'Teleport Ally' skill.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="targetId">The target identifier.</param>
    /// <param name="target">The target.</param>
    public async ValueTask TryTeleportTargetWithSkillAsync(Player player, ushort targetId, Point target)
    {
        if (!player.IsAtSafezone()
            && player.IsActive()
            && player.SkillList?.GetSkill(TeleportTargetSkillId) is { } skillEntry
            && skillEntry.Skill is { } skill
            && player.Party is not null
            && player.CurrentMap!.Terrain.WalkMap[target.X, target.Y]
            && !player.CurrentMap.Terrain.SafezoneMap[target.X, target.Y]
            && await player.GetObservingPlayerWithIdAsync(targetId).ConfigureAwait(false) is { } targetPlayer
            && targetPlayer.Party == player.Party
            && targetPlayer.IsActive()
            && CanPlayerBeTeleported(targetPlayer)
            && targetPlayer.IsInRange(target, skill.Range + 1)
            && !IsTeleportPreventedByPlugIns(targetPlayer, target)
            && await player.TryConsumeForSkillAsync(skillEntry).ConfigureAwait(false))
        {
            _ = Task.Run(() => targetPlayer.TeleportAsync(target, skill));
        }
    }

    private static async Task CompleteTimeSpaceFlashTeleportAsync(Player player, Point target, Skill skill)
    {
        try
        {
            await player.TeleportAsync(target, skill).ConfigureAwait(false);
        }
        finally
        {
            player.ReleaseTimeSpaceFlashTeleport();
        }
    }

    private static bool CanPlayerBeTeleported(Player player)
    {
        return !player.MagicEffectList.ContainsAnyEffect(PreventingMagicEffects);
    }

    private static bool IsTeleportPreventedByPlugIns(Player player, Point target)
    {
        if (player.GameContext.PlugInManager.GetPlugInPoint<IPlayerTeleportRestrictionPlugIn>() is not { } plugInPoint)
        {
            return false;
        }

        var eventArgs = new CancelEventArgs();
        plugInPoint.CheckTeleport(player, target, eventArgs);
        return eventArgs.Cancel;
    }
}
