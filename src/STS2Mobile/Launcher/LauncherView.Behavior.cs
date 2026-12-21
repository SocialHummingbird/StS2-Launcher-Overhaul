using Godot;
using System;

namespace STS2Mobile.Launcher;
internal sealed partial class LauncherView
{
    internal void UpdateViewportSize(Vector2 viewportSize)
    {
        _panel.UpdateSizeFromViewport(viewportSize, _profile.PanelHeightRatio);
        UpdateDashboardLayout(viewportSize);
        UpdateCompactStickyTaskHeader(viewportSize);
        UpdateCompactSectionResponsiveRows(viewportSize);
        UpdateDiagnosticsLogViewport(viewportSize);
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

    internal void ShowSaveSyncConflict(Action useSteamSaves, Action useDeviceSaves) => ShowConfirmation("Saves changed on this device and in Steam Cloud. Choose which copy to keep; the other copy will be replaced. Vanilla and modded saves remain separate.", useDeviceSaves, useSteamSaves, confirmText: "Use this device", cancelText: "Use Steam saves");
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
        return viewportSize.X > 0f && viewportSize.Y > 0f ? LauncherLayoutProfile.ForViewport(viewportSize, _profile.TouchOptimized) : _profile;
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
        if (overlap == 0)
        {
            frame.RemoveThemeConstantOverride("margin_bottom");
            return;
        }

        var padding = LauncherViewLayoutMetrics.ScaleInt(8, _scale);
        frame.AddThemeConstantOverride("margin_bottom", overlap + padding);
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

    private void UpdateCompactStickyTaskHeader(Vector2 viewportSize)
    {
        if (!_profile.Compact || !GodotObject.IsInstanceValid(_compactStickyTaskHeader) || !GodotObject.IsInstanceValid(_compactCurrentTaskButton) || !GodotObject.IsInstanceValid(_compactWorkflowStrip))
        {
            return;
        }

        var profile = viewportSize.X > 0f && viewportSize.Y > 0f ? LauncherLayoutProfile.ForViewport(viewportSize, _profile.TouchOptimized) : _profile;
        ApplyCompactStickyTaskHeaderLayout(_compactStickyTaskHeader, _compactCurrentTaskButton, _compactWorkflowStrip, profile);
    }

    private void UpdateCompactSectionResponsiveRows(Vector2 viewportSize)
    {
        if (!_profile.Compact || !GodotObject.IsInstanceValid(Code))
            return;
        var profile = viewportSize.X > 0f && viewportSize.Y > 0f ? LauncherLayoutProfile.ForViewport(viewportSize, _profile.TouchOptimized) : _profile;
        Code.UpdateViewportProfile(profile);
    }
}
