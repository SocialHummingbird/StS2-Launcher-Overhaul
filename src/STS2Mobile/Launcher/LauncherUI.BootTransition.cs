using System;
using System.Threading.Tasks;
using Godot;

namespace STS2Mobile.Launcher;

internal sealed partial class LauncherUI
{
    internal Task NotifyBootTransitionWhenVisibleAsync()
        => NotifyBootTransitionWhenVisibleAsync(this, _view);

    internal static async Task NotifyBootTransitionWhenVisibleAsync(Node root, LauncherView view = null)
    {
        if (!OperatingSystem.IsAndroid())
            return;

        try
        {
            var tree = root.GetTree();
            if (tree == null)
                return;

            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            await tree.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            AndroidGodotAppBridge.NotifyLauncherFirstFrameReady(view?.BrandBounds ?? default);
            PatchHelper.Log("Android launcher first rendered frame signalled to native boot transition");
        }
        catch (Exception ex)
        {
            PatchHelper.Log($"Android launcher first-frame signal skipped: {ex.Message}");
        }
    }
}
