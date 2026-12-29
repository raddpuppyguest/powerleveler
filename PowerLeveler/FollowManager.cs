using System;
using System.Linq;
using System.Numerics;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using PowerLeveler.IPC;

namespace PowerLeveler;

/// <summary>
/// Every frame, if enabled, steers the player towards the configured follow target
/// via MappingTheRealm, and copies that target's current target onto our own (target assist).
/// </summary>
public sealed class FollowManager : IDisposable
{
    private const uint SprintStatusId = 50;
    private const uint SprintActionId = 3;

    private static readonly TimeSpan MoveRecalcInterval = TimeSpan.FromMilliseconds(500);

    private readonly Plugin plugin;
    private readonly MappingTheRealmIpc mappingTheRealm;

    private DateTime lastMoveCommand = DateTime.MinValue;

    public FollowManager(Plugin plugin, MappingTheRealmIpc mappingTheRealm)
    {
        this.plugin = plugin;
        this.mappingTheRealm = mappingTheRealm;

        Plugin.Framework.Update += OnFrameworkUpdate;
    }

    public void Dispose()
    {
        Plugin.Framework.Update -= OnFrameworkUpdate;
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
        var configuration = plugin.Configuration;

        if (!configuration.Enabled || configuration.FollowTargetId == 0)
        {
            StopMovement();
            return;
        }

        var localPlayer = Plugin.ObjectTable.LocalPlayer;
        if (localPlayer == null)
        {
            StopMovement();
            return;
        }

        var followTarget = Plugin.ObjectTable.SearchById(configuration.FollowTargetId);
        if (followTarget == null || !followTarget.IsValid())
        {
            // Follow target isn't in range/zone right now; don't fight MappingTheRealm with a stale destination.
            StopMovement();
            return;
        }

        if (configuration.TargetAssistEnabled)
        {
            ApplyTargetAssist(followTarget);
        }

        ApplySprintMirror(localPlayer, followTarget);

        UpdateMovement(localPlayer.Position, followTarget.Position, configuration.FollowDistance);
    }

    private static void ApplyTargetAssist(IGameObject followTarget)
    {
        var theirTarget = followTarget.TargetObject;
        if (theirTarget == null)
        {
            return;
        }

        // Only steal the target if it's actually claimed (in combat with someone already);
        // otherwise we'd yank our target onto whatever they're merely mousing over/resting on.
        if (theirTarget is not ICharacter { StatusFlags: var flags } || !flags.HasFlag(StatusFlags.InCombat))
        {
            return;
        }

        var ourTarget = Plugin.TargetManager.Target;
        if (ourTarget != null && ourTarget.GameObjectId == theirTarget.GameObjectId)
        {
            return;
        }

        Plugin.TargetManager.Target = theirTarget;
    }

    /// <summary>Sprints ourselves whenever the followed player is sprinting and we aren't already.</summary>
    private static unsafe void ApplySprintMirror(IPlayerCharacter localPlayer, IGameObject followTarget)
    {
        if (followTarget is not IBattleChara followChara)
        {
            return;
        }

        var theyAreSprinting = followChara.StatusList.Any(status => status.StatusId == SprintStatusId);
        if (!theyAreSprinting)
        {
            return;
        }

        var weAreSprinting = localPlayer.StatusList.Any(status => status.StatusId == SprintStatusId);
        if (weAreSprinting)
        {
            return;
        }

        var actionManager = ActionManager.Instance();
        if (actionManager == null || !actionManager->IsActionOffCooldown(ActionType.Action, SprintActionId))
        {
            return;
        }

        actionManager->UseAction(ActionType.Action, SprintActionId);
    }

    private void UpdateMovement(Vector3 playerPosition, Vector3 followTargetPosition, float followDistance)
    {
        var distance = Vector3.Distance(playerPosition, followTargetPosition);

        if (distance <= followDistance)
        {
            StopMovement();
            return;
        }

        var now = DateTime.UtcNow;
        if (now - lastMoveCommand < MoveRecalcInterval)
        {
            return;
        }

        if (!mappingTheRealm.IsReady())
        {
            return;
        }

        lastMoveCommand = now;
        mappingTheRealm.PathfindAndMoveTo(followTargetPosition, false);
    }

    private void StopMovement()
    {
        if (lastMoveCommand == DateTime.MinValue)
        {
            return;
        }

        lastMoveCommand = DateTime.MinValue;

        if (mappingTheRealm.IsPathRunning())
        {
            mappingTheRealm.Stop();
        }
    }
}
