using System;
using System.Numerics;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;
using PowerLeveler.IPC;

namespace PowerLeveler;

/// <summary>
/// Every frame, if enabled, steers the player towards the configured follow target
/// via vnavmesh, and copies that target's current target onto our own (target assist).
/// </summary>
public sealed class FollowManager : IDisposable
{
    private static readonly TimeSpan MoveRecalcInterval = TimeSpan.FromMilliseconds(500);

    private readonly Plugin plugin;
    private readonly VnavmeshIpc vnavmesh;

    private DateTime lastMoveCommand = DateTime.MinValue;

    public FollowManager(Plugin plugin, VnavmeshIpc vnavmesh)
    {
        this.plugin = plugin;
        this.vnavmesh = vnavmesh;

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
            // Follow target isn't in range/zone right now; don't fight vnavmesh with a stale destination.
            StopMovement();
            return;
        }

        if (configuration.TargetAssistEnabled)
        {
            ApplyTargetAssist(followTarget);
        }

        UpdateMovement(localPlayer.Position, followTarget.Position, configuration.FollowDistance);
    }

    private static void ApplyTargetAssist(IGameObject followTarget)
    {
        var theirTarget = followTarget.TargetObject;
        if (theirTarget == null)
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

        if (!vnavmesh.IsReady())
        {
            return;
        }

        lastMoveCommand = now;
        vnavmesh.PathfindAndMoveTo(followTargetPosition, false);
    }

    private void StopMovement()
    {
        if (lastMoveCommand == DateTime.MinValue)
        {
            return;
        }

        lastMoveCommand = DateTime.MinValue;

        if (vnavmesh.IsPathRunning())
        {
            vnavmesh.Stop();
        }
    }
}
