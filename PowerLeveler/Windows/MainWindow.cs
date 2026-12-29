using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;

namespace PowerLeveler.Windows;

public class MainWindow : Window, IDisposable
{
    private static readonly Vector4 ColorGood = new(0.4f, 1f, 0.4f, 1f);
    private static readonly Vector4 ColorWarn = new(1f, 0.6f, 0.2f, 1f);
    private static readonly Vector4 ColorBad = new(1f, 0.4f, 0.4f, 1f);

    private readonly Plugin plugin;

    public MainWindow(Plugin plugin)
        : base("PowerLeveler##MainWindow")
    {
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(340, 230),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue)
        };

        this.plugin = plugin;
    }

    public void Dispose() { }

    public override void Draw()
    {
        var configuration = plugin.Configuration;

        var enabled = configuration.Enabled;
        if (ImGui.Checkbox("Enabled", ref enabled))
        {
            configuration.Enabled = enabled;
            configuration.Save();
        }

        var targetAssist = configuration.TargetAssistEnabled;
        if (ImGui.Checkbox("Target assist", ref targetAssist))
        {
            configuration.TargetAssistEnabled = targetAssist;
            configuration.Save();
        }
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("When on, we'll switch our own target to whatever the follow target is targeting.");
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        ImGui.TextUnformatted("Follow target:");
        ImGui.SameLine();
        if (string.IsNullOrEmpty(configuration.FollowTargetName))
        {
            ImGui.TextColored(ColorBad, "<none>");
        }
        else
        {
            ImGui.TextColored(ColorGood, configuration.FollowTargetName);
        }

        if (ImGui.Button("Set Current Target as Follow Target"))
        {
            var target = Plugin.TargetManager.Target;
            if (target != null)
            {
                configuration.FollowTargetId = target.GameObjectId;
                configuration.FollowTargetName = target.Name.TextValue;
                configuration.Save();
            }
        }

        ImGui.SameLine();

        using (ImRaii.Disabled(configuration.FollowTargetId == 0))
        {
            if (ImGui.Button("Clear"))
            {
                configuration.FollowTargetId = 0;
                configuration.FollowTargetName = string.Empty;
                configuration.Save();
            }
        }

        ImGui.Spacing();

        var followDistance = configuration.FollowDistance;
        if (ImGui.SliderFloat("Follow distance (yalms)", ref followDistance, 1.0f, 30.0f, "%.1f"))
        {
            configuration.FollowDistance = followDistance;
            configuration.Save();
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        if (!Plugin.ClientState.IsLoggedIn)
        {
            ImGui.TextColored(ColorWarn, "Not logged in.");
        }
        else if (configuration.FollowTargetId != 0 && Plugin.ObjectTable.SearchById(configuration.FollowTargetId) == null)
        {
            ImGui.TextColored(ColorWarn, "Follow target is not currently in range/zone.");
        }

        ImGui.TextDisabled("Movement is handled via MappingTheRealm. Make sure it is installed and loaded.");
    }
}
