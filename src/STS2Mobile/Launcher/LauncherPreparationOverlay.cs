using Godot;

namespace STS2Mobile.Launcher;

// Keep the bridge/frame pump alive while blocking touch, keyboard, and shortcuts.
internal sealed partial class LauncherPreparationOverlay : CanvasLayer
{
    private SceneTree _tree;
    private bool _quitOnGoBack;
    internal Label Message { get; set; }

    internal void Activate()
    {
        _tree = GetTree();
        _quitOnGoBack = _tree.QuitOnGoBack;
        _tree.QuitOnGoBack = false;
        TreeExiting += RestoreBackNavigation;
        SetProcessInput(true);
    }

    private void RestoreBackNavigation()
    {
        if (GodotObject.IsInstanceValid(_tree))
            _tree.QuitOnGoBack = _quitOnGoBack;
        _tree = null;
    }

    public override void _Input(InputEvent input)
    {
        if (Visible)
            GetViewport().SetInputAsHandled();
    }

    internal void Release()
    {
        if (!GodotObject.IsInstanceValid(this)) return;
        // The next overlay can open before QueueFree runs at the end of this frame.
        RestoreBackNavigation();
        SetProcessInput(false);
        Hide();
        QueueFree();
    }
}
