using Dalamud.Configuration;
using System;

namespace PowerLeveler;

[Serializable]
public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 0;

    public bool IsConfigWindowMovable { get; set; } = true;

    /// <summary>Master on/off switch for following and target-assisting.</summary>
    public bool Enabled { get; set; } = false;

    /// <summary>Whether to copy the followed player's target onto our own target.</summary>
    public bool TargetAssistEnabled { get; set; } = true;

    /// <summary>ObjectId of the character to follow. 0 means no target is set.</summary>
    public ulong FollowTargetId { get; set; } = 0;

    /// <summary>Display-only name of the follow target, so the UI survives a relog without the object being present.</summary>
    public string FollowTargetName { get; set; } = string.Empty;

    /// <summary>How close (in yalms) to get to the follow target before stopping.</summary>
    public float FollowDistance { get; set; } = 3.0f;

    // The below exists just to make saving less cumbersome
    public void Save()
    {
        Plugin.PluginInterface.SavePluginConfig(this);
    }
}
