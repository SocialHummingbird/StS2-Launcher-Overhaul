using Godot;
using System;

namespace STS2Mobile.Launcher;
internal sealed partial class LauncherView
{
    internal void UpdateViewportSize(Vector2 viewportSize)
    {
        _panel.UpdateSizeFromViewport(viewportSize, _profile.PanelHeightRatio);
        Reflow(viewportSize);
        UpdateKeyboardOffset();
        RequestAndroidCompositionRefresh();
    }

    internal void ShowConfirmation(string message, Action onConfirmed)
    {
        _parent.AddChild(BuildConfirmationDialog(message, CurrentConfirmationProfile(), onConfirmed));
    }

    internal void ShowConfirmation(string message, Action onConfirmed, string confirmText, string cancelText)
    {
        _parent.AddChild(BuildConfirmationDialog(message, CurrentConfirmationProfile(), onConfirmed, confirmText: confirmText, cancelText: cancelText));
    }

    internal void ShowSaveSyncConflict(Action useSteamSaves, Action useDeviceSaves) => ShowConfirmation("Saves changed on this device and in Steam Cloud. Choose which copy to keep. It will replace the other copy. Vanilla and modded saves remain separate.", useDeviceSaves, useSteamSaves, confirmText: "Use this device", cancelText: "Use Steam saves");
    internal void ShowGetSavesOverwriteConfirmation(Action onConfirmed, Action onCancelled) => ShowConfirmation("Steam saves differ from this device. Getting them will replace or delete vanilla and modded saves on this device. Continue?", onConfirmed, onCancelled, confirmText: "Get saves from Steam", cancelText: "Cancel");
    internal void ShowSendSavesOverwriteConfirmation(Action onConfirmed, Action onCancelled) => ShowConfirmation("This device differs from Steam. Sending these saves will replace or delete vanilla and modded saves in Steam Cloud. Continue?", onConfirmed, onCancelled, confirmText: "Send saves to Steam", cancelText: "Cancel");
    internal void ShowConfirmation(string message, Action onConfirmed, Action onCancelled)
    {
        _parent.AddChild(BuildConfirmationDialog(message, CurrentConfirmationProfile(), onConfirmed, onCancelled));
    }

    internal void ShowConfirmation(string message, Action onConfirmed, Action onCancelled, string confirmText, string cancelText)
    {
        _parent.AddChild(BuildConfirmationDialog(message, CurrentConfirmationProfile(), onConfirmed, onCancelled, confirmText, cancelText));
    }

    private LauncherLayoutProfile CurrentConfirmationProfile()
    {
        var viewportSize = _parent.GetViewport()?.GetVisibleRect().Size ?? _profile.ViewportSize;
        return _profile.WithSize(viewportSize);
    }

    internal void UpdateKeyboardOffset()
    {
        if (!DisplayServer.HasFeature(DisplayServer.Feature.VirtualKeyboard))
            return;
        var height = DisplayServer.VirtualKeyboardGetHeight();
        if (height <= 0 && _keyboardFocusScrollTarget == null)
            return;
        var windowHeight = DisplayServer.WindowGetSize().Y;
        var scale = windowHeight > 0 ? _parent.GetViewport().GetVisibleRect().Size.Y / windowHeight : 1f;
        ApplyKeyboardInset(height * scale);
    }

    internal void ApplyKeyboardInset(float height)
    {
        var viewport = _parent.GetViewport();
        var field = height > 0 ? viewport.GuiGetFocusOwner() as LineEdit : null;
        if (field != null && !PrimaryScroll.IsAncestorOf(field))
            field = null;
        var bounds = PrimaryScroll.GetGlobalRect();
        var keyboardTop = viewport.GetVisibleRect().End.Y - height;
        var overlap = field == null ? 0 : Mathf.CeilToInt(Math.Max(0, bounds.End.Y - keyboardTop));
        if (field == _keyboardFocusScrollTarget && overlap == _keyboardOverlap)
            return;

        // Give the last field room to scroll, keeping the shell and header anchored.
        _keyboardFocusScrollTarget = field;
        _keyboardOverlap = overlap;
        var frame = PrimaryScroll.GetChild<MarginContainer>(0);
        var padding = LauncherViewLayoutMetrics.ScaleInt(8, _scale);
        frame.AddThemeConstantOverride("margin_bottom", Math.Max(ScrollClearance(_scale), overlap + padding));
        if (overlap == 0)
            return;
        // ScrollContainer clamps against the old range until the next layout pass.
        _parent.GetTree().Connect(SceneTree.SignalName.ProcessFrame, Callable.From(() =>
        {
            if (!GodotObject.IsInstanceValid(field) || !field.IsInsideTree() || !field.HasFocus()
                || _keyboardFocusScrollTarget != field || _keyboardOverlap != overlap)
                return;

            var rect = field.GetGlobalRect();
            var top = PrimaryScroll.GetGlobalRect().Position.Y;
            var delta = Math.Min(rect.Position.Y - top, Math.Max(0, rect.End.Y + padding - keyboardTop));
            PrimaryScroll.ScrollVertical += Mathf.CeilToInt(delta);
        }), (uint)GodotObject.ConnectFlags.OneShot);
    }

    private void DismissKeyboard(InputEvent ev)
    {
        if (ev is InputEventMouseButton { Pressed: true } or InputEventScreenTouch { Pressed: true })
        {
            // A scrollable switch also forwards its press to this background.
            // Dropping button focus here cancels the tap before the release.
            var viewport = _parent.GetViewport();
            if (viewport?.GuiGetFocusOwner() is LineEdit or TextEdit)
                viewport.GuiReleaseFocus();
            if (OperatingSystem.IsAndroid())
            {
                try
                {
                    DisplayServer.VirtualKeyboardHide();
                }
                catch
                {
                    // Some Android backends may already have removed the IME connection.
                }

                AndroidGodotAppBridge.NotifyLauncherTextEditingRequested(false);
            }
        }
    }

    private void Reflow(Vector2 viewportSize)
    {
        var insets = _systemSafeAreaInsets;
        var usable = viewportSize - new Vector2(insets.X + insets.Z, insets.Y + insets.W);
        var profile = _profile.WithSize(usable.Max(Vector2.One));
        UpdateDashboardLayout(profile);
        Log.CustomMinimumSize = new Vector2(0, DiagnosticsLogHeight(profile));
        if (!profile.Compact)
            return;
        if (GodotObject.IsInstanceValid(_compactStickyTaskHeader))
            ApplyCompactStickyTaskHeaderLayout(_compactStickyTaskHeader, _compactCurrentTaskButton, _compactWorkflowStrip, profile);
        Code.UpdateViewportProfile(profile);
        Download.UpdateViewportProfile(profile);
    }
}
