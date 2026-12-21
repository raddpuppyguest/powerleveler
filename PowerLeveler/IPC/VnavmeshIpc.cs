using System;
using System.Numerics;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Ipc.Exceptions;

namespace PowerLeveler.IPC;

/// <summary>
/// Thin wrapper around the vnavmesh (puni.sh) IPC surface we need to drive movement.
/// vnavmesh may not be installed/loaded, so every call is defensive.
/// </summary>
public sealed class VnavmeshIpc : IDisposable
{
    private readonly ICallGateSubscriber<bool> navIsReady;
    private readonly ICallGateSubscriber<object> pathStop;
    private readonly ICallGateSubscriber<bool> pathIsRunning;
    private readonly ICallGateSubscriber<Vector3, bool, bool> simpleMovePathfindAndMoveTo;

    public VnavmeshIpc(IDalamudPluginInterface pluginInterface)
    {
        navIsReady = pluginInterface.GetIpcSubscriber<bool>("vnavmesh.Nav.IsReady");
        pathStop = pluginInterface.GetIpcSubscriber<object>("vnavmesh.Path.Stop");
        pathIsRunning = pluginInterface.GetIpcSubscriber<bool>("vnavmesh.Path.IsRunning");
        simpleMovePathfindAndMoveTo =
            pluginInterface.GetIpcSubscriber<Vector3, bool, bool>("vnavmesh.SimpleMove.PathfindAndMoveTo");
    }

    /// <summary>True if vnavmesh is loaded and has a navmesh ready to pathfind on.</summary>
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

    /// <summary>True if vnavmesh currently has an active, moving path.</summary>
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

    /// <summary>Asks vnavmesh to stop any current movement.</summary>
    public void Stop()
    {
        try
        {
            pathStop.InvokeAction();
        }
        catch (IpcError)
        {
            // vnavmesh not present/loaded; nothing to stop.
        }
    }

    /// <summary>
    /// Asks vnavmesh to pathfind to and walk/fly towards the given world position.
    /// Returns true if vnavmesh accepted the request.
    /// </summary>
    public bool PathfindAndMoveTo(Vector3 destination, bool fly)
    {
        try
        {
            return simpleMovePathfindAndMoveTo.InvokeFunc(destination, fly);
        }
        catch (IpcError)
        {
            return false;
        }
    }

    public void Dispose()
    {
    }
}
