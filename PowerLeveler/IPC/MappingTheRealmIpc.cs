using System;
using System.Numerics;
using System.Threading.Tasks;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Ipc.Exceptions;

namespace PowerLeveler.IPC;

/// <summary>
/// Thin wrapper around the MappingTheRealm (PunishXIV) IPC surface we need to drive movement.
/// MappingTheRealm may not be installed/loaded, so every call is defensive.
/// </summary>
public sealed class MappingTheRealmIpc : IDisposable
{
    private readonly ICallGateSubscriber<bool> navIsReady;
    private readonly ICallGateSubscriber<bool> pathIsRunning;
    private readonly ICallGateSubscriber<object> pathStop;
    private readonly ICallGateSubscriber<Vector3, bool, Task> moveTo;

    public MappingTheRealmIpc(IDalamudPluginInterface pluginInterface)
    {
        navIsReady = pluginInterface.GetIpcSubscriber<bool>("MappingTheRealm.IsReady");
        pathIsRunning = pluginInterface.GetIpcSubscriber<bool>("MappingTheRealm.IsPathing");
        pathStop = pluginInterface.GetIpcSubscriber<object>("MappingTheRealm.Stop");
        moveTo = pluginInterface.GetIpcSubscriber<Vector3, bool, Task>("MappingTheRealm.MoveTo");
    }

    /// <summary>True if MappingTheRealm is loaded and has a navmesh ready to pathfind on.</summary>
    public bool IsReady()
    {
        try
        {
            return navIsReady.InvokeFunc();
        }
        catch (IpcError)
        {
            return false;
        }
    }

    /// <summary>True if MappingTheRealm currently has an active, moving path.</summary>
    public bool IsPathRunning()
    {
        try
        {
            return pathIsRunning.InvokeFunc();
        }
        catch (IpcError)
        {
            return false;
        }
    }

    /// <summary>Asks MappingTheRealm to stop any current movement.</summary>
    public void Stop()
    {
        try
        {
            pathStop.InvokeAction();
        }
        catch (IpcError)
        {
            // MappingTheRealm not present/loaded; nothing to stop.
        }
    }

    /// <summary>
    /// Asks MappingTheRealm to pathfind to and walk/fly towards the given world position.
    /// MoveTo runs the route asynchronously and replaces whatever route is already active, so it's
    /// safe to call again every tick to steer towards a moving destination. The returned task is
    /// observed here so a failed/cancelled route doesn't surface as an unobserved task exception.
    /// </summary>
    public void PathfindAndMoveTo(Vector3 destination, bool fly)
    {
        try
        {
            _ = moveTo.InvokeFunc(destination, fly).ContinueWith(
                static _ => { },
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously);
        }
        catch (IpcError)
        {
            // MappingTheRealm not present/loaded; nothing to move.
        }
    }

    public void Dispose()
    {
    }
}
