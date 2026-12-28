using System;
using Godot;
using STS2Mobile.Launcher.Components;

namespace STS2Mobile.Launcher;
internal sealed partial class LauncherView
{
    private event Action SystemInsetsChanged;

    private ColorRect BuildConfirmationDialog(string message, LauncherLayoutProfile profile, Action onConfirmed, Action onCancelled = null, string confirmText = null, string cancelText = null)
    {
        var scale = profile.Scale;
        var dialog = new ColorRect
        {
            Color = LauncherComponentTheme.DialogOverlay,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        dialog.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var dialogBox = BuildDialogBox(scale);
        var vbox = BuildDialogContentBox(scale);
        dialogBox.AddChild(vbox);
        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            MouseFilter = Control.MouseFilterEnum.Pass,
        };
        var label = BuildDialogMessage(message, scale);
        scroll.AddChild(label);
        vbox.AddChild(scroll);
        var buttons = BuildDialogButtons(dialog, profile, onConfirmed, onCancelled, confirmText, cancelText);
        vbox.AddChild(buttons);
        var frame = CenterInSafeArea(dialog, dialogBox);

        // Fit the whole dialog, including its padding and actions. Only the
        // message scrolls, so Cancel stays reachable after a rotation too.
        void Fit()
        {
            var size = frame.Size.X > 0 ? frame.Size : profile.ViewportSize;
            var padding = dialogBox.GetThemeStylebox("panel").GetMinimumSize();
            var space = size - padding - Vector2.One * LauncherComponentTheme.ScaleInt(scale, 24);
            var width = Math.Max(1, Math.Min(space.X, LauncherComponentTheme.DialogMessageWidth * scale));
            buttons.Vertical = width < 400 * scale;
            var available = space.Y - buttons.GetCombinedMinimumSize().Y - vbox.GetThemeConstant("separation");
            scroll.CustomMinimumSize = new Vector2(width, Math.Clamp(label.GetMinimumSize().Y, 1, Math.Max(1, available)));
        }
        frame.Resized += Fit;
        label.MinimumSizeChanged += Fit;
        buttons.MinimumSizeChanged += Fit;
        Fit();
        return dialog;
    }

    private Control CenterInSafeArea(Control shade, Control box)
    {
        // Keep the input-blocking shade edge to edge. The frame can shrink
        // independently of the box's previous minimum during a rotation.
        var frame = new Control { MouseFilter = Control.MouseFilterEnum.Pass };
        frame.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        void UpdateInsets()
        {
            frame.OffsetLeft = _systemSafeAreaInsets.X;
            frame.OffsetTop = _systemSafeAreaInsets.Y;
            frame.OffsetRight = -_systemSafeAreaInsets.Z;
            frame.OffsetBottom = -_systemSafeAreaInsets.W;
        }
        UpdateInsets();
        SystemInsetsChanged += UpdateInsets;
        frame.TreeExiting += () => SystemInsetsChanged -= UpdateInsets;
        shade.AddChild(frame);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Pass };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        frame.AddChild(center);
        center.AddChild(box);
        return frame;
    }

    private static PanelContainer BuildDialogBox(float scale)
    {
        var dialogBox = new PanelContainer();
        dialogBox.MouseFilter = Control.MouseFilterEnum.Pass;
        var boxStyle = new StyleBoxFlat();
        boxStyle.BgColor = LauncherComponentTheme.DialogPanelBackground;
        boxStyle.SetCornerRadiusAll(LauncherComponentTheme.ScaleInt(scale, LauncherComponentTheme.DialogPanelRadius));
        boxStyle.SetContentMarginAll(LauncherComponentTheme.ScaleInt(scale, LauncherComponentTheme.DialogPanelMargin));
        dialogBox.AddThemeStyleboxOverride(LauncherComponentTheme.Panel, boxStyle);
        return dialogBox;
    }

    private static VBoxContainer BuildDialogContentBox(float scale)
    {
        var vbox = new VBoxContainer();
        vbox.MouseFilter = Control.MouseFilterEnum.Pass;
        vbox.AddThemeConstantOverride(LauncherComponentTheme.ThemeSeparation, LauncherComponentTheme.ScaleInt(scale, LauncherComponentTheme.DialogContentSeparation));
        return vbox;
    }

    private static Button BuildDialogButton(string text, float scale, Action callback, Action<Button, float> applyStyle)
    {
        var button = new StyledButton(text, scale, LauncherComponentTheme.DialogButtonFontSize, LauncherComponentTheme.DialogButtonHeight);
        button.MouseFilter = Control.MouseFilterEnum.Stop;
        button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        applyStyle(button, scale);
        button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        button.ClipText = false;
        button.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        button.Pressed += callback;
        return button;
    }

    private static BoxContainer BuildDialogButtons(ColorRect dialog, LauncherLayoutProfile profile, Action onConfirmed, Action onCancelled, string confirmText, string cancelText)
    {
        var scale = profile.Scale;
        var buttonRow = new BoxContainer();
        buttonRow.Name = "ConfirmationActions";
        buttonRow.MouseFilter = Control.MouseFilterEnum.Pass;
        buttonRow.AddThemeConstantOverride(LauncherComponentTheme.ThemeSeparation, LauncherComponentTheme.ScaleInt(scale, LauncherComponentTheme.DialogButtonSeparation));
        var dismissed = false;
        void Dismiss(Action callback)
        {
            if (dismissed)
                return;
            dismissed = true;
            dialog.QueueFree();
            callback?.Invoke();
        }

        var cancel = BuildDialogButton(DialogButtonText(cancelText, "Cancel"), scale, () => Dismiss(onCancelled), LauncherButtonStyles.ApplySupportAction);
        var ok = BuildDialogButton(DialogButtonText(confirmText, "OK"), scale, () => Dismiss(onConfirmed), LauncherButtonStyles.ApplyPrimaryAction);
        buttonRow.AddChild(cancel);
        buttonRow.AddChild(ok);
        dialog.GuiInput += ev =>
        {
            if (!TryGetPressedPointerPosition(ev, out var position))
                return;
            if (ok.GetGlobalRect().HasPoint(position))
                Dismiss(onConfirmed);
            else if (cancel.GetGlobalRect().HasPoint(position))
                Dismiss(onCancelled);
        };
        return buttonRow;
    }

    private static string DialogButtonText(string text, string fallback) => string.IsNullOrWhiteSpace(text) ? fallback : text.Trim();

    private static StyledLabel BuildDialogMessage(string message, float scale)
        => new(message, scale, LauncherComponentTheme.DialogMessageFontSize, HorizontalAlignment.Left)
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

    private static bool TryGetPressedPointerPosition(InputEvent ev, out Vector2 position)
    {
        switch (ev)
        {
            case InputEventScreenTouch { Pressed: true } touch:
                position = touch.Position;
                return true;
            case InputEventMouseButton { Pressed: true } mouse:
                position = mouse.Position;
                return true;
            default:
                position = Vector2.Zero;
                return false;
        }
    }
}
