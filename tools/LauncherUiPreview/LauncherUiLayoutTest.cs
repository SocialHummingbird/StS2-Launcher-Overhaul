using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using STS2Mobile.Launcher;

namespace LauncherUiPreview;

internal static partial class LauncherUiInteractionTest
{
    internal sealed class LayoutSession(
        LauncherView view, Control root, SubViewport viewport, LauncherLayoutProfile profile, string outputDirectory,
        List<string> failures, Action<LauncherView, string> applyFixture)
    {
        private readonly Vector2I size = viewport.Size;
        private readonly float scale = profile.Scale;
        private readonly ScrollContainer scroll = FindUniqueVisibleNamed<ScrollContainer>(root, "LauncherPrimaryScroll");
        private readonly Control navigation = FindUniqueVisibleNamed<Control>(root, "DestinationNavigation");
        private VScrollBar range => scroll.GetVScrollBar();
        private string screen => $"{size.X}x{size.Y}";
        private string directory => Path.Combine(outputDirectory, screen);
        private string stage = "home";
        internal int Captures { get; private set; }

        internal async Task RunAsync()
        {
            Directory.CreateDirectory(directory);
            await CheckDashboard();
            await CheckDestination(LauncherDestination.Saves);
            await CheckDestination(LauncherDestination.Versions);
            await CheckDestination(LauncherDestination.Help);
            await CheckDestination(LauncherDestination.Mods);
            await CheckScrollRestoration();
            foreach (var fixture in new[] { "signed-out", "guard", "download", "error", "saved-login" })
            {
                view.HideAllSections();
                applyFixture(view, fixture);
                await Capture(fixture);
                switch (fixture)
                {
                    case "guard": await CheckKeyboard(); break;
                    case "download": await CheckDownload(); break;
                    case "error": await CheckErrorDetails(); break;
                }
            }
            await CheckConfirmations();
            GD.Print($"PREVIEW_LAYOUT_SCREEN={screen} captures={Captures}");
        }

        private async Task Resize(Vector2I next)
        {
            viewport.Size = next;
            root.CustomMinimumSize = next;
            root.Size = next;
            view.UpdateViewportSize(next);
            await Settle();
        }

        private async Task Settle()
        {
            for (var i = 0; i < 5; i++)
                await root.ToSignal(root.GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        private void Check(bool condition, string reason)
        {
            if (!condition)
                failures.Add($"{screen} {stage} {reason.Replace('\n', ' ')}");
        }

        private async Task Capture(string name, float excludedHeight = 0, Action checkFrame = null)
        {
            stage = name;
            for (int i = 0; i < 5; i++)
            {
                await root.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                checkFrame?.Invoke();
            }
            var bounds = root.GetGlobalRect().Grow(1);
            Check(bounds.Encloses(navigation.GetGlobalRect()), "navigation off screen");
            Check(!navigation.GetGlobalRect().Intersects(scroll.GetGlobalRect()), "navigation covers content");
            var usable = size.Y - excludedHeight;
            var share = usable < 440 * scale ? 0.72f : 0.6f;
            Check(scroll.Size.Y >= usable * share, $"only {scroll.Size.Y}px available for scrolling");
            ValidateControls();
            using var image = viewport.GetTexture().GetImage();
            if (image.SavePng(Path.Combine(directory, name + ".png")) != Error.Ok)
                throw new IOException($"Failed to save {screen} {name}.");
            Captures++;
            if (name == "home")
            {
                var play = FindUniqueVisibleNamed<Button>(root, "Play").GetGlobalRect();
                Check(scroll.GetGlobalRect().Encloses(play), "Play requires scrolling");
                if (scroll.GetGlobalRect().Encloses(play))
                {
                    // Measure the rendered icon and text together, including custom Draw callbacks.
                    var ink = PlayContentBounds(image, play);
                    Check(Math.Abs(ink.GetCenter().X - play.GetCenter().X) <= 3 * scale,
                        $"Play content off centre by {ink.GetCenter().X - play.GetCenter().X}px");
                    Check(Math.Abs(ink.GetCenter().Y - play.GetCenter().Y) <= 3 * scale,
                        "Play content vertically misaligned");
                }
            }
        }

        private void ValidateControls()
        {
            var track = scroll.GetVScrollBar().GetGlobalRect();
            var visible = Descendants<Button>(root).Where(IsLiveAndVisible).ToArray();
            foreach (var button in visible)
            {
                var rect = button.GetGlobalRect();
                var text = AccessibleButtonText(button);
                if (button.HasMeta("launcher_primary_action") && !string.IsNullOrEmpty(button.Text))
                    Check(button.GetThemeFontSize("font_size") >= Math.Floor(16 * scale),
                        $"primary label '{text}' too small");
                Check(rect.Position.X >= -1 && rect.End.X <= size.X + 1, $"'{text}' outside screen");
                if (scroll.IsAncestorOf(button) && range.Visible)
                    Check(rect.End.X <= track.Position.X - 3 * scale, $"'{text}' touches scrollbar");
                if (button is CheckButton && button.Name == "ModEnabledToggle")
                    Check(rect.Size.Y >= 42 * scale, "mod switch touch target too short");
                if (button is OptionButton)
                {
                    Check(button.GetThemeStylebox("normal").GetMargin(Side.Left) >= 9 * scale, "version name touches border");
                    var arrowWidth = button.GetThemeIcon("arrow").GetWidth();
                    Check(arrowWidth >= 12 * scale, "version arrow too small at device density");
                    if (stage == "versions")
                    {
                        var available = rect.Size.X - button.GetThemeStylebox("normal").GetMinimumSize().X
                            - arrowWidth - button.GetThemeConstant("h_separation");
                        var required = button.GetThemeFont("font").GetStringSize(button.Text,
                            fontSize: button.GetThemeFontSize("font_size")).X;
                        Check(required <= available, $"default version clipped ({required}px required, {available}px available)");
                    }
                }
                var captions = Descendants<Label>(button).Where(IsLiveAndVisible).ToArray();
                foreach (var caption in captions)
                    Check(rect.Grow(1).Encloses(caption.GetGlobalRect()), $"'{caption.Text}' escapes button");
                if (captions.Length > 0 && button.HasMeta("launcher_primary_action"))
                {
                    var center = (captions.First().GetGlobalRect().Position.Y + captions.Last().GetGlobalRect().End.Y) / 2;
                    Check(Math.Abs(center - rect.GetCenter().Y) < 3 * scale, "primary caption not vertically centred");
                    var background = (StyleBoxFlat)button.GetThemeStylebox(button.Disabled ? "disabled" : "normal");
                    foreach (var label in captions)
                        Check(Contrast(label.GetThemeColor("font_color"), background.BgColor) >= 4.5,
                            $"'{label.Text}' has insufficient contrast");
                }
                foreach (var sibling in visible.Where(b => b != button && b.GetParent() == button.GetParent()))
                    Check(!rect.Intersects(sibling.GetGlobalRect()), $"'{text}' overlaps '{AccessibleButtonText(sibling)}'");
                if (button is OptionButton or CheckButton || string.IsNullOrEmpty(button.Text))
                    continue;
                var style = button.GetThemeStylebox("normal");
                var fontSize = button.GetThemeFontSize("font_size");
                var font = button.GetThemeFont("font");
                var width = font.GetStringSize(button.Text, fontSize: fontSize).X;
                if (button.Icon != null && button.IconAlignment != HorizontalAlignment.Center)
                    width += button.Icon.GetWidth() + button.GetThemeConstant("h_separation");
                if (button.AutowrapMode == TextServer.AutowrapMode.Off)
                    Check(width <= rect.Size.X - style.GetMinimumSize().X + 1, $"'{text}' clips horizontally");
                else
                {
                    var content = rect.Size - style.GetMinimumSize();
                    var block = font.GetMultilineStringSize(button.Text, width: content.X, fontSize: fontSize);
                    Check(block.Y <= content.Y + 1, $"'{text}' clips vertically");
                }
            }
            foreach (var label in Descendants<Label>(root).Where(IsLiveAndVisible))
            {
                var rect = label.GetGlobalRect();
                Check(rect.Position.X >= -1 && rect.End.X <= size.X + 1, $"'{label.Name}' outside screen");
                if (label.Text.Length == 0 || label.AutowrapMode != TextServer.AutowrapMode.Off)
                    continue;
                var width = label.GetThemeFont("font").GetStringSize(label.Text, fontSize: label.GetThemeFontSize("font_size")).X;
                Check(width <= rect.Size.X + 1, $"'{label.Text}' clipped");
            }
        }

        private async Task CheckDashboard()
        {
            applyFixture(view, "modded");
            await Capture("home");
            AssertDashboardGeometry(root, profile);
            var playButton = FindUniqueVisibleNamed<Button>(root, "Play");
            var version = FindUniqueVisibleNamed<Button>(root, "HomeShortcutVersions");
            var cloud = FindUniqueVisibleNamed<Button>(root, "HomeShortcutSaves");
            var cloudTitle = Descendants<Label>(cloud).Single(l => l.Text == "Steam Cloud");
            var initialPlay = playButton.GetGlobalRect();
            var initialVersion = version.GetGlobalRect();
            var initialTitle = cloudTitle.GetGlobalRect();
            if (size.X / scale >= 800 && size.Y / scale >= 560)
                Check(VisibleNamedCount<Control>(root, "HomeWorkshop") == 1, "large display stuck in phone layout");
            var navPositions = Descendants<Button>(navigation).Select(b => b.GetGlobalRect()).ToArray();
            view.SetSaveSyncControlsDisabled(true);
            view.SetSaveSyncPresentation(LauncherSaveSyncPresentation.Syncing(new("Downloading saves", 27, 95, 18)));
            await Capture("home-sync", checkFrame: () =>
            {
                Check(version.GetGlobalRect() == initialVersion, "sync moved the version card");
                Check(cloudTitle.GetGlobalRect() == initialTitle, "wrapping sync text moved Steam Cloud title");
            });
            var cloudDetail = FindUniqueVisibleNamed<Label>(root, "HomeSaveDetail");
            var bar = FindUniqueVisibleNamed<ProgressBar>(cloud, "SaveSyncProgress");
            Check(cloudDetail.GetGlobalRect().End.Y + 3 * scale <= bar.GetGlobalRect().Position.Y, "sync text touches progress bar");
            view.SetSaveSyncPresentation(LauncherSaveSyncPresentation.Syncing(new("Downloading saves", 9380, 10000, 7500)));
            await Settle();
            Check(cloudDetail.GetGlobalRect().End.Y + 3 * scale <= bar.GetGlobalRect().Position.Y, "long sync count touches progress bar");
            Check(cloudTitle.GetGlobalRect() == initialTitle, "long sync count moved Steam Cloud title");
            view.SetSaveSyncControlsDisabled(false);
            view.SetSteamState(LauncherModel.SessionState.Connecting);
            await Settle();
            Check(navPositions.SequenceEqual(Descendants<Button>(navigation).Select(b => b.GetGlobalRect())),
                "Steam connection moved navigation");
            applyFixture(view, "modded");
            view.SetStatus("Checking for updates...", LauncherStatusSeverity.Working);
            await Capture("checking", checkFrame: () =>
                Check(playButton.GetGlobalRect() == initialPlay, "background checks moved Play"));
            applyFixture(view, "modded");
            view.SetModsPresentation(DisabledModdedPresentation());
            await Capture("choose-mods");
            Check(RenderedButtonText(playButton) == "Choose mods", "modded guard is missing");
            applyFixture(view, "modded");
            var side = size.X > size.Y ? Mathf.Round(32 * scale) : 0;
            var insets = new Vector4(side, Mathf.Round(24 * scale), 0, Mathf.Round(20 * scale));
            view.ApplySystemInsets(insets);
            await Capture("insets", insets.Y + insets.W);
            var safe = root.GetGlobalRect().GrowIndividual(-insets.X, -insets.Y, -insets.Z, -insets.W).Grow(1);
            Check(safe.Encloses(navigation.GetGlobalRect()), "system bars cover navigation");
            Check(safe.Encloses(scroll.GetGlobalRect()), "system bars cover scrollable content");
            Check(safe.Encloses(view.BrandBounds), "system bars cover brand");
            if (size == new Vector2I(640, 360))
            {
                // A landscape cutout can leave less than 560 logical pixels.
                await Resize(new Vector2I(620, 340));
                Check(navigation.GetGlobalRect().End.Y <= scroll.GetGlobalRect().Position.Y,
                    "a cutout forced landscape navigation below the viewport");
                Check(scroll.GetGlobalRect().Encloses(playButton.GetGlobalRect()),
                    "landscape cutout pushed Play off screen");
                await Resize(size);
            }
            view.ApplySystemInsets(Vector4.Zero);
            await Settle();
            Check(playButton.GetGlobalRect() == initialPlay, "display insets left stale padding");
        }

        private async Task CheckDestination(LauncherDestination destination)
        {
            view.SelectDestination(destination);
            var page = destination.ToString().ToLowerInvariant();
            await Capture(page);
            if (destination == LauncherDestination.Help)
                Check(scroll.GetGlobalRect().Encloses(FindVisibleButton(root, "Safe Start").GetGlobalRect()),
                    "recovery guidance pushed Safe Start below the fold");
            var title = FindUniqueVisibleNamed<Label>(root, destination + "DestinationTitle");
            var resting = title.GetGlobalRect();
            view.SetStatus("Refreshing Steam game version list...", LauncherStatusSeverity.Working);
            await Settle();
            Check(title.GetGlobalRect() == resting, "background work shifted page");
            view.SetStatus("Ready.", LauncherStatusSeverity.Ready);
            await Settle();
            if (destination == LauncherDestination.Saves)
                await CheckCloud();
            if (destination == LauncherDestination.Versions)
            {
                var update = FindVisibleButton(root, "Check for updates");
                var initial = update.GetGlobalRect();
                view.SetVersionCheckOutcome(LauncherVersionCheckOutcome.UpdateAvailable);
                view.SetVersionPrimaryAction(LauncherVersionPrimaryAction.UpdateSelectedVersion);
                await Capture("version-update", checkFrame: () =>
                    Check(update.GetGlobalRect() == initial, "update result shifted version action"));
                view.SetVersionCheckOutcome(LauncherVersionCheckOutcome.None);
                view.SetVersionPrimaryAction(LauncherVersionPrimaryAction.CheckForUpdates);
            }
            if (destination == LauncherDestination.Mods)
            {
                if (size.X == 360)
                    await CheckButtonScrolling(viewport, scroll, FindVisibleButton(root, "Update Workshop mods"), Settle, Check);
                view.SetModsPresentation(LoadedWithErrorsModdedPresentation());
                await Capture("mod-error");
                view.SetModsPresentation(OverflowPresentation(6));
            }
            await Settle();
            if (range.MaxValue > range.Page)
            {
                scroll.ScrollVertical = (int)range.MaxValue;
                await Capture(page + "-end");
                var last = FindUniqueVisibleNamed<Control>(root, destination + "Destination").GetGlobalRect();
                Check(last.End.Y <= scroll.GetGlobalRect().End.Y - 24 * scale, "insufficient clearance at end of page");
            }
            if (destination == LauncherDestination.Help)
            {
                view.AppendLog("Checking game files…");
                view.ShowDiagnosticsConsole();
                await Capture("diagnostics");
                var console = FindUniqueVisibleNamed<RichTextLabel>(root, "TechnicalDetailsLog");
                Check(console.GetGlobalRect().Intersects(scroll.GetGlobalRect()), "opened diagnostics off screen");
            }
            if (destination == LauncherDestination.Mods)
                await CheckModRefresh();
        }

        private async Task CheckCloud()
        {
            var sync = FindVisibleButton(root, "Sync now");
            var initial = sync.GetGlobalRect();
            view.SetSaveSyncControlsDisabled(true);
            view.SetSaveSyncPresentation(LauncherSaveSyncPresentation.Syncing());
            await Capture("saves-checking", checkFrame: () =>
                Check(sync.GetGlobalRect() == initial, "checking moved Sync now"));
            view.SetSaveSyncPresentation(LauncherSaveSyncPresentation.Syncing(new("Downloading saves", 27, 95, 18)));
            await Capture("saves-sync", checkFrame: () =>
                Check(sync.GetGlobalRect() == initial, "file progress moved Sync now"));
            view.SetSaveSyncPresentation(LauncherSaveSyncPresentation.Syncing(new("Downloading saves", 9380, 10000, 7500)));
            await Settle();
            Check(sync.GetGlobalRect() == initial, "long transfer count moved Sync now");
            view.SetSaveSyncControlsDisabled(false);
            view.SetSaveSyncPresentation(new(LauncherSaveSyncState.Offline, "Offline", "Offline", "Changes queued",
                "Network or authentication unavailable"));
            await Capture("offline");
            view.SetSaveSyncPresentation(new(LauncherSaveSyncState.Conflict, "Conflict · Choose which copy to keep",
                "Conflict", "Different copy", "Different copy"));
            view.ShowSaveSyncConflict(() => { }, () => { });
            await Capture("save-conflict");
            var choices = FindUniqueVisibleNamed<Control>(root, "ConfirmationActions");
            Check(root.GetGlobalRect().Encloses(choices.GetGlobalRect()), "save choices off screen");
            PressConfirmation(root, "Use Steam saves");
            await Settle();
            view.SetSaveSyncPresentation(UpToDateSavePresentation());
            if (size == new Vector2I(900, 900) || size == new Vector2I(360, 800))
            {
                var other = size.X == 900 ? new Vector2I(360, 800) : new Vector2I(900, 900);
                foreach (var next in new[] { other, size })
                {
                    await Resize(next);
                    var get = FindVisibleButton(root, "Get saves from Steam").GetGlobalRect();
                    var send = FindVisibleButton(root, "Send saves to Steam").GetGlobalRect();
                    Check((get.Position.Y == send.Position.Y) == (next.X == 900),
                        $"manual save actions failed to reflow at {next}");
                }
            }
        }

        private async Task CheckModRefresh()
        {
            var last = Descendants<CheckButton>(FindUniqueVisibleNamed<Control>(root, "ModsList")).Last(IsLiveAndVisible);
            last.GrabFocus();
            await Settle();
            var offset = scroll.ScrollVertical;
            view.SetModsPresentationChecking();
            await Settle();
            Check(scroll.ScrollVertical == offset, "checking mods lost scroll position");
            view.SetModsPresentation(OverflowPresentation(6));
            await Settle();
            Check(last.HasFocus(), "refreshing unchanged mods lost switch focus");
            Check(scroll.ScrollVertical == offset, "refreshing unchanged mods lost scroll position");
            last.ReleaseFocus();
        }

        private async Task CheckScrollRestoration()
        {
            int saved = scroll.ScrollVertical;
            Check(saved > 0 || range.MaxValue <= range.Page, "the mod list did not scroll to its last entry");
            view.SelectDestination(LauncherDestination.Home);
            await Settle();
            Check(scroll.ScrollVertical == 0, "Mods position leaked into Home");
            view.SelectDestination(LauncherDestination.Mods);
            await Settle();
            Check(scroll.ScrollVertical == saved, $"lost scroll position {saved} on return");
            view.SelectDestination(LauncherDestination.Home);
        }

        private async Task CheckKeyboard()
        {
            var input = Descendants<LineEdit>(root).Single(IsLiveAndVisible);
            Check(scroll.GetGlobalRect().Encloses(input.GetGlobalRect()), "Steam Guard field partially hidden");
            var verify = Descendants<Button>(root).Single(b => IsLiveAndVisible(b) && b.HasMeta("launcher_primary_action"));
            Check(scroll.GetGlobalRect().Encloses(verify.GetGlobalRect()), "Steam Guard submit button partially hidden");
            Check(RenderedButtonText(verify) == "Verify code", "Steam Guard action must be clearly labelled");
            input.GrabFocus();
            await Settle();
            var top = view.BrandBounds.Position;
            var initialRange = range.MaxValue;
            var height = Mathf.Round(size.Y * 0.44f);
            view.ApplyKeyboardInset(height);
            await Capture("keyboard");
            Check(top == view.BrandBounds.Position, "keyboard moved header");
            Check(scroll.GetGlobalRect().Encloses(input.GetGlobalRect()) && input.GetGlobalRect().End.Y <= size.Y - height,
                $"keyboard obscures Steam Guard input at {input.GetGlobalRect()}");
            view.ApplyKeyboardInset(0);
            await Settle();
            Check(Math.Abs(range.MaxValue - initialRange) <= 1, "keyboard left excess padding");
            input.ReleaseFocus();
            scroll.ScrollVertical = 0;
            await Settle();
            var resting = input.GetGlobalRect();
            view.ShowCodePrompt(wasIncorrect: true);
            await Capture("guard-retry");
            Check(resting == input.GetGlobalRect(), "rejected code moved the input");
            input.ReleaseFocus();
        }

        private async Task CheckDownload()
        {
            var progress = Descendants<Label>(root).Single(l => IsLiveAndVisible(l) && l.Text.Contains("860.0 MB"));
            Check(scroll.GetGlobalRect().Encloses(progress.GetGlobalRect()), "download progress below the fold");
            var bar = Descendants<ProgressBar>(root).Single(b => IsLiveAndVisible(b) && b.ShowPercentage);
            foreach (var surface in new[] { "fill", "background" })
                Check(Contrast(bar.GetThemeColor("font_color"), ((StyleBoxFlat)bar.GetThemeStylebox(surface)).BgColor) >= 4.5,
                    $"download percentage hard to read over {surface}");
            var pause = FindUniqueVisibleNamed<Button>(root, "PauseDownloadAction");
            Check(scroll.GetGlobalRect().Encloses(pause.GetGlobalRect()), "Pause download below the fold");
            if (size == new Vector2I(360, 800))
            {
                foreach (var next in new[] { new Vector2I(740, 360), size })
                {
                    await Resize(next);
                    Check(scroll.GetGlobalRect().Encloses(pause.GetGlobalRect()), $"Pause download unreachable after rotating to {next}");
                    Check(progress.Text.Contains("860.0 MB") && !pause.Disabled, "rotation changed transfer state");
                }
            }
            var initial = pause.GetGlobalRect();
            view.ShowDownloadPausePending();
            await Capture("pausing");
            Check(pause.Disabled && pause.GetGlobalRect() == initial, "pausing moved or left active pause control");
            Check(progress.Text.Contains("860.0 MB"), "pausing lost transfer metrics");
            view.ShowDownloadAction("Download Game");
            view.SetGameBranch("preview-branch-with-a-long-display-name");
            await Capture("download-branch");
            Press(root, "Change Version");
            await Settle();
            scroll.ScrollVertical = (int)range.MaxValue;
            await Capture("download-details");
            var details = Descendants<Label>(root).Single(l => IsLiveAndVisible(l) &&
                l.Text.Contains("other branches", StringComparison.OrdinalIgnoreCase));
            Check(details.GetVisibleLineCount() == details.GetLineCount(), "version details are truncated");
            Check(details.GetGlobalRect().End.Y <= scroll.GetGlobalRect().End.Y - 24 * scale,
                "version details cannot scroll clear of navigation");
            view.SetGameBranch("public");
            scroll.ScrollVertical = 0;
        }

        private async Task CheckErrorDetails()
        {
            const string message = "These game files need repair. Open Versions, choose the installed version and select Redownload selected version. Your saves will be kept.";
            view.SetStatus(message, LauncherStatusSeverity.Error);
            await Settle();
            Press(root, "Hide details");
            await Settle();
            var summary = FindUniqueVisibleNamed<Label>(root, "GlobalStatusMessage");
            Check(summary.Text != message, "details button did not collapse the message");
            view.SetStatus(message, LauncherStatusSeverity.Error);
            await Settle();
            Check(summary.Text != message, "duplicate status reset expanded state");
        }

        private async Task CheckConfirmations()
        {
            view.ShowConfirmation("Remove the launcher's local Workshop mod copies? Your selections and cached downloads remain, but these mods cannot load until Workshop mods are updated again.",
                () => { }, "Remove downloaded Workshop mods", "Cancel");
            await Capture("confirmation");
            var actions = FindUniqueVisibleNamed<Control>(root, "ConfirmationActions");
            Check(root.GetGlobalRect().Encloses(actions.GetGlobalRect()), "confirmation actions off screen");
            Check(root.GetGlobalRect().Grow(-8 * scale).Encloses(actions.GetParent<Control>().GetParent<Control>().GetGlobalRect()),
                "confirmation panel exceeds screen margins");
            if (size == new Vector2I(360, 800))
            {
                foreach (var next in new[] { new Vector2I(740, 360), size })
                {
                    await Resize(next);
                    Check(root.GetGlobalRect().Grow(-8 * scale).Encloses(actions.GetGlobalRect()),
                        $"rotation put confirmation buttons out of reach at {next}");
                }
            }
            PressConfirmation(root, "Cancel");
            await Settle();
            Check(VisibleNamedCount<Control>(root, "ConfirmationActions") == 0, "Cancel left a dialog open");
            if (!profile.ShortLandscape)
                return;

            var message = string.Join("\n", Enumerable.Repeat("Saves and other branches stay in place.", 12));
            view.ShowConfirmation(message, () => { }, "Redownload selected version", "Cancel");
            await Settle();
            var insets = new Vector4(32, 24, 0, 20) * scale;
            view.ApplySystemInsets(insets);
            await Capture("long-confirmation", insets.Y + insets.W);
            var safe = root.GetGlobalRect().GrowIndividual(-insets.X, -insets.Y, -insets.Z, -insets.W);
            var buttons = FindUniqueVisibleNamed<Control>(root, "ConfirmationActions");
            var dialog = buttons.GetParent<Control>().GetParent<Control>();
            Check(safe.Grow(-6 * scale).Encloses(dialog.GetGlobalRect()), "dialog overlaps system bars");
            var body = Descendants<ScrollContainer>(dialog).Single();
            Check(body.GetVScrollBar().MaxValue > body.GetVScrollBar().Page, "long message cannot scroll");
            var fixedBounds = buttons.GetGlobalRect();
            body.ScrollVertical = (int)body.GetVScrollBar().MaxValue;
            await Settle();
            Check(body.ScrollVertical > 0 && buttons.GetGlobalRect() == fixedBounds, "scrolling moved dialog actions");
            PressConfirmation(root, "Cancel");
            await Settle();
            view.ApplySystemInsets(Vector4.Zero);
        }

    }

    private static async Task CheckButtonScrolling(SubViewport viewport, ScrollContainer scroll, Button button,
        Func<Task> settle, Action<bool, string> check)
    {
        var emulate = Input.EmulateTouchFromMouse;
        var presses = 0;
        void Count() => presses++;
        void Push(Vector2 position, bool down) => viewport.PushInput(new InputEventMouseButton
        {
            Position = position, GlobalPosition = position, ButtonIndex = MouseButton.Left, Pressed = down,
        }, true);
        try
        {
            Input.EmulateTouchFromMouse = true;
            button.Pressed += Count;
            var start = button.GetGlobalRect().GetCenter();
            check(scroll.GetGlobalRect().HasPoint(start), "Workshop drag starts off screen");
            Push(start, true);
            await settle();
            var step = Vector2.Up * 44;
            for (var i = 1; i <= 2; i++)
            {
                var point = start + step * i;
                viewport.PushInput(new InputEventMouseMotion
                {
                    Position = point, GlobalPosition = point, Relative = step, ButtonMask = MouseButtonMask.Left,
                }, true);
                await settle();
            }
            Push(start + step * 2, false);
            check(scroll.ScrollVertical > 0 && presses == 0, "swipe on Workshop button must scroll without activation");
            scroll.ScrollVertical = 0;
            await settle();
            var tap = button.GetGlobalRect().GetCenter();
            Push(tap, true);
            Push(tap, false);
            check(presses == 1, "a tap on Workshop must fire exactly once");
        }
        finally
        {
            button.Pressed -= Count;
            Input.EmulateTouchFromMouse = emulate;
            scroll.ScrollVertical = 0;
        }
    }

    private static double Contrast(Color left, Color right)
    {
        var a = left.SrgbToLinear().Luminance + 0.05;
        var b = right.SrgbToLinear().Luminance + 0.05;
        return Math.Max(a, b) / Math.Min(a, b);
    }

    private static Rect2 PlayContentBounds(Image image, Rect2 button)
    {
        // Exclude the border and rounded corners. Play uses dark ink on gold.
        var inset = button.Grow(-button.Size.Y * 0.18f);
        var min = inset.End;
        var max = inset.Position;
        for (int y = (int)inset.Position.Y; y < inset.End.Y; y++)
        for (int x = (int)inset.Position.X; x < inset.End.X; x++)
        {
            if (image.GetPixel(x, y).R > 0.5f)
                continue;
            min = min.Min(new Vector2(x, y));
            max = max.Max(new Vector2(x + 1, y + 1));
        }
        Expect(min.X < max.X && min.Y < max.Y, "No visible Play label in the rendered dashboard.");
        return new Rect2(min, max - min);
    }
}
