using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using STS2Mobile;
using STS2Mobile.Launcher;
using STS2Mobile.Steam;

namespace LauncherUiPreview;

internal static class LauncherUiInteractionTest
{
    internal static void AssertDashboardGeometry(Control root)
    {
        var home = FindUniqueVisibleNamed<Control>(root, "HomeDestination");
        var scroll = FindUniqueVisibleNamed<ScrollContainer>(root, "LauncherPrimaryScroll");
        foreach (var target in new[] { "HomeSaveDetail", "HomeVersionDetail" })
        {
            var detail = FindUniqueVisibleNamed<Label>(home, target);
            Expect(detail.Size.Y >= detail.GetLineHeight() && detail.Size.X > 0,
                $"{target} lost its text area ({detail.Size}).");
            Expect(home.GetGlobalRect().Encloses(detail.GetGlobalRect()), $"{target} escaped the dashboard.");
        }
        var play = FindUniqueVisibleNamed<Button>(home, "Play");
        Expect(scroll.GetGlobalRect().Encloses(play.GetGlobalRect()), "Play requires scrolling on Home.");
        var mark = FindUniqueVisibleNamed<TextureRect>(root, "LauncherMark");
        Expect(mark.Size.X > 0 && mark.Size.Y > 0 && mark.GetGlobalRect().End.Y <= scroll.GetGlobalRect().Position.Y,
            "The startup mark has no visible target in the header.");
        var navigation = FindUniqueVisibleNamed<Control>(root, "DestinationNavigation").GetGlobalRect();
        var wide = VisibleNamedCount<Control>(root, "HomeWorkshop") > 0;
        Expect(wide ? navigation.End.Y <= scroll.GetGlobalRect().Position.Y
            : navigation.Position.Y >= scroll.GetGlobalRect().End.Y, "Navigation overlapped the dashboard.");
        var name = Descendants<Label>(root).Single(label => IsLiveAndVisible(label) && label.Text == "StS2 Launcher");
        var nameWidth = name.GetThemeFont("font").GetStringSize(name.Text, fontSize: name.GetThemeFontSize("font_size")).X;
        Expect(name.Size.X >= nameWidth && name.Size.Y > 0, "The Steam status clipped the launcher name.");
    }

    internal static async Task AssertDownloadProgressMetricsFitAsync(LauncherView view, Control root)
    {
        view.HideActions();
        view.ShowDownloadAction(LauncherDownloadCoordinator.DownloadGameFilesButtonText);
        view.ShowDownloadProgress("Downloading selected version…");
        DepotDownloader.DownloadProgress.Chunks(new DepotChunkTransferProgress(
            TotalContentBytes: 9L * 1024 * 1024 * 1024,
            ReusedBytes: 6L * 1024 * 1024 * 1024,
            ResumedBytes: 1L * 1024 * 1024 * 1024,
            PlannedDownloadBytes: 2L * 1024 * 1024 * 1024,
            DownloadedBytes: 860L * 1024 * 1024,
            Phase: "Downloading"
        )).ApplyTo(view.SetDownloadProgress);
        view.SetDownloadPauseAvailable(true);
        for (var frame = 0; frame < 4; frame++)
            await root.ToSignal(root.GetTree(), SceneTree.SignalName.ProcessFrame);

        var progress = Descendants<Label>(root).Single(label => IsLiveAndVisible(label)
            && (label.Text.StartsWith("Download ", StringComparison.Ordinal)
                || label.Text.StartsWith("Downloading selected version\n", StringComparison.Ordinal)));
        Expect(progress.Text.Contains("860.0 MB", StringComparison.Ordinal)
            && progress.Text.Contains("2.0 GB", StringComparison.Ordinal)
            && progress.Text.Contains("Reused 6.0 GB", StringComparison.Ordinal)
            && progress.Text.Contains("resumed 1.0 GB", StringComparison.OrdinalIgnoreCase),
            $"Rendered progress must retain downloaded payload, planned payload, reused and resumed metrics: '{progress.Text}'.");
        var lines = progress.Text.Split('\n');
        Expect(lines.Length == (progress.ClipText ? 2 : 1), "Payload progress must use two compact lines or one desktop line.");
        var font = progress.GetThemeFont("font");
        var fontSize = progress.GetThemeFontSize("font_size");
        foreach (var line in lines)
            Expect(font.GetStringSize(line, fontSize: fontSize).X <= progress.Size.X + 1,
                $"Progress text exceeds its rendered width {progress.Size.X}: '{line}'.");
        Expect(font.GetHeight(fontSize) * lines.Length <= progress.Size.Y + 1,
            "Payload metrics exceed the existing progress label height.");
        GD.Print("PREVIEW_DOWNLOAD_METRICS_FIT=passed");
    }

    internal static async Task AssertModsRefreshRejectsStaleCompletionAsync(LauncherView view, Control root)
    {
        var selectionPath = AppPaths.AppPrivateModSelectionPath;
        var previous = File.Exists(selectionPath) ? File.ReadAllBytes(selectionPath) : null;
        var completions = new ConcurrentQueue<Action>();
        using var model = new LauncherModel(AppPaths.AppPrivateDataDir);
        var controller = new LauncherController(model, view, completions.Enqueue);
        var refresh = typeof(LauncherController).GetMethod("RefreshModsPresentation", BindingFlags.Instance | BindingFlags.NonPublic)!;
        try
        {
            view.SelectDestination(LauncherDestination.Mods);
            LauncherModSelectionState.SetPlayMode(LauncherModPlayMode.Vanilla);
            refresh.Invoke(controller, null);
            await WaitForCompletions(1);
            LauncherModSelectionState.SetPlayMode(LauncherModPlayMode.Modded);
            refresh.Invoke(controller, null);
            await WaitForCompletions(2);
            AssertVisibleLabelText(root, "ModsLaunchSummary", "Checking mod files...");
            var hasOlder = completions.TryDequeue(out var older);
            var hasNewer = completions.TryDequeue(out var newer);
            Expect(hasOlder && hasNewer,
                "Both observed-configuration requests must dispatch an actual UI completion.");
            newer();
            older();
            Expect(FindVisibleButton(root, "Modded").AccessibilityDescription == "Selected mode"
                && FindVisibleButton(root, "Vanilla").AccessibilityDescription == "",
                "An older background completion must not overwrite a newer mod selection's presentation.");
        }
        finally
        {
            if (previous == null) File.Delete(selectionPath);
            else File.WriteAllBytes(selectionPath, previous);
            view.SetModsPresentation(CurrentModdedPresentation());
        }

        async Task WaitForCompletions(int count)
        {
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            while (completions.Count < count && elapsed.Elapsed < TimeSpan.FromSeconds(4))
                await root.ToSignal(root.GetTree(), SceneTree.SignalName.ProcessFrame);
            Expect(completions.Count >= count,
                "Mod configuration acquisition must complete through the background model and main-thread dispatcher.");
        }
    }

    private static async Task AssertKeyboardScrollingAsync(LauncherView view, Control root)
    {
        async Task Settle()
        {
            for (var frame = 0; frame < 5; frame++)
                await root.ToSignal(root.GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        view.HideAllSections();
        view.ShowCodePrompt(false);
        await Settle();
        var input = Descendants<LineEdit>(root).Single(IsLiveAndVisible);
        var scroll = FindUniqueVisibleNamed<ScrollContainer>(root, "LauncherPrimaryScroll");
        input.GrabFocus();
        await Settle();
        var header = view.BrandBounds.Position;
        var start = input.GetGlobalRect();
        var originalRange = scroll.GetVScrollBar().MaxValue;
        view.ApplyKeyboardInset(120);
        await Settle();
        Expect(header.IsEqualApprox(view.BrandBounds.Position), "Opening the keyboard displaced the launcher header.");
        Expect(start.Position.IsEqualApprox(input.GetGlobalRect().Position), "An already visible field jumped.");
        foreach (var height in new[] { 889f, root.Size.Y - start.End.Y + 32f })
        {
            view.ApplyKeyboardInset(height);
            await Settle();
            var field = input.GetGlobalRect();
            Expect(header.IsEqualApprox(view.BrandBounds.Position), "Keyboard moved the entire launcher.");
            Expect(field.Position.Y >= scroll.GetGlobalRect().Position.Y && field.End.Y <= root.Size.Y - height,
                $"Keyboard obscured the input at {field} with visible bottom {root.Size.Y - height}.");
        }
        view.ApplyKeyboardInset(0);
        await Settle();
        Expect(Math.Abs(originalRange - scroll.GetVScrollBar().MaxValue) < 1,
            "Closing the keyboard left excess scroll space.");
        GD.Print("KEYBOARD_SCROLL_OK");
    }

    internal static async Task AssertTabletModsScrollingAsync(Node host)
    {
        foreach (var scale in new[] { 2f, 3f })
        {
            var size = new Vector2I(2448, 1848);
            var viewport = new SubViewport { Size = size, Disable3D = true };
            host.AddChild(viewport);
            try
            {
                var root = new Control { Size = size, CustomMinimumSize = size };
                viewport.AddChild(root);
                root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
                var profile = LauncherLayoutProfile.ForViewport(size, touchOptimized: true);
                // Desktop DisplayServer has no Android DPI. Exercise the actual
                // view with the same supported DPI-derived scale instead.
                var constructor = typeof(LauncherLayoutProfile).GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance).Single();
                profile = (LauncherLayoutProfile)constructor.Invoke(new object[]
                {
                    profile.ViewportSize, scale, profile.PanelWidthRatio, profile.PanelHeightRatio,
                    profile.ContentMaxWidth, profile.Mode, profile.TouchOptimized, profile.Compact, profile.CompactStackedActionRows,
                });
                var view = new LauncherView(root, profile);
                view.ShowLaunchActions("Play", showUpdate: true);
                view.SetModsPresentation(OverflowPresentation(6));
                for (int i = 0; i < 5; i++)
                    await root.ToSignal(root.GetTree(), SceneTree.SignalName.ProcessFrame);
                AssertDashboardGeometry(root);
                Expect(Descendants<CheckButton>(FindUniqueVisibleNamed<Control>(root, "HomeWorkshopRows"))
                    .Count(IsLiveAndVisible) == 4, "Fold shortcuts must leave the full list on Mods.");
                var dependency = FindUniqueVisibleNamed<CheckButton>(root, "HomeMod1");
                Expect(dependency.Disabled && dependency.ButtonPressed && dependency.Text.Contains("Required"),
                    "Home must explain why a required mod is on and locked.");
                var firstSwitch = FindUniqueVisibleNamed<CheckButton>(root, "HomeMod0");
                foreach (var state in new[] { "checked", "unchecked", "checked_disabled", "unchecked_disabled" })
                {
                    var switchHeight = firstSwitch.GetThemeIcon(state).GetHeight();
                    Expect(switchHeight >= 20 * scale, $"Workshop {state} switch is only {switchHeight / scale:0.#} dp tall.");
                }
                await Resize(new Vector2I(1080, 2220));
                AssertDashboardGeometry(root);
                Expect(VisibleNamedCount<Control>(root, "HomeWorkshop") == 0
                    && VisibleNamedCount<Button>(root, "HomeShortcutMods") == 1,
                    "Folding should replace the Workshop column with a Mods card.");
                Expect(FindUniqueVisibleNamed<Button>(root, "HomeModded").ButtonPressed,
                    "Folding changed the selected launch mode.");
                view.SelectDestination(LauncherDestination.Saves);
                await Resize(size);
                Expect(VisibleNamedCount<Control>(root, "SavesDestination") == 1,
                    "Unfolding lost the selected destination.");
                view.SelectDestination(LauncherDestination.Home);
                await Resize(size);
                AssertDashboardGeometry(root);
                Expect(VisibleNamedCount<Control>(root, "HomeWorkshopRows") == 1
                    && FindUniqueVisibleNamed<Button>(root, "HomeModded").ButtonPressed,
                    "Unfolding did not restore the Workshop column and launch mode.");
                GD.Print($"MODS_SCROLL_TABLET_SCALE={scale}");
                await AssertModsScrollAfterListGrowthAsync(view, root);
                await AssertKeyboardScrollingAsync(view, root);

                async Task Resize(Vector2I newSize)
                {
                    viewport.Size = newSize;
                    root.CustomMinimumSize = newSize;
                    root.Size = newSize;
                    view.UpdateViewportSize(newSize);
                    for (var frame = 0; frame < 5; frame++)
                        await root.ToSignal(root.GetTree(), SceneTree.SignalName.ProcessFrame);
                }
            }
            finally
            {
                viewport.QueueFree();
                await host.ToSignal(host.GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
    }

    internal static async Task AssertModsScrollAfterListGrowthAsync(LauncherView view, Control root)
    {
        view.SelectDestination(LauncherDestination.Mods);
        view.SetModsPresentation(OverflowPresentation(4));
        await Frames(6);
        var scroll = FindUniqueVisibleNamed<ScrollContainer>(root, "LauncherPrimaryScroll");
        await AssertUpdateVisibleWithoutScrollingAsync(4);
        GD.Print("MODS_SCROLL_BEFORE_GROWTH=" + Geometry());

        view.SetModsPresentation(OverflowPresentation(6));
        await Frames(6);
        root.GetViewport().GuiReleaseFocus();
        scroll.ScrollVertical = 0;
        await AssertUpdateVisibleWithoutScrollingAsync(6);
        var bar = scroll.GetVScrollBar();
        var lastToggle = Descendants<CheckButton>(FindUniqueVisibleNamed<Control>(root, "ModsList"))
            .Where(toggle => IsLiveAndVisible(toggle) && toggle.Name == "ModEnabledToggle").Last();
        var homeSwitch = Descendants<CheckButton>(root).First(toggle => toggle.Name == "HomeMod0");
        foreach (var state in new[] { "checked", "unchecked" })
            Expect(lastToggle.GetThemeIcon(state).GetSize() == homeSwitch.GetThemeIcon(state).GetSize(),
                $"The Mods {state} switch must scale like its Home shortcut.");
        var locked = Descendants<Label>(FindUniqueVisibleNamed<Control>(root, "ModsList"))
            .Where(label => IsLiveAndVisible(label) && label.Name == "ModLockedState").ToArray();
        Expect(locked.Any(label => label.Text == "Enabled · Required"),
            "An automatically enabled dependency must explain why its switch is locked.");
        Expect(locked.Any(label => label.Text == "Unavailable"),
            "A missing package must be distinguishable from a disabled mod.");
        GD.Print("MODS_SCROLL_AFTER_GROWTH=" + Geometry());
        Expect(bar.MaxValue > bar.Page, "The overflow fixture must create an actual vertical scroll range: " + Geometry());

        bar.Value = bar.MaxValue - bar.Page;
        await Frames(4);
        Expect(scroll.ScrollVertical > 0 && scroll.GetGlobalRect().Intersects(lastToggle.GetGlobalRect()),
            "A newly appended mod must become visible through the existing scrollbar: " + Geometry());

        // Godot's ScrollContainer handles touch through emulated left-button drags.
        // Start on a mod, not on the scrollbar or the empty header.
        var emulate = Input.EmulateTouchFromMouse;
        try
        {
            Input.EmulateTouchFromMouse = true;
            var tap = lastToggle.GetGlobalRect().GetCenter();
            var tapCount = 0;
            void CountPress() => tapCount++;
            lastToggle.Pressed += CountPress;
            for (var press = 0; press < 2; press++)
            {
                foreach (var down in new[] { true, false })
                {
                    root.GetViewport().PushInput(new InputEventMouseButton
                    {
                        Position = tap, GlobalPosition = tap, ButtonIndex = MouseButton.Left, Pressed = down,
                    }, true);
                    await Frames(2);
                }
                Expect(tapCount == press + 1, "A tap on the scrolled mod switch must activate it once: " + Geometry());
            }
            lastToggle.Pressed -= CountPress;
            var lastRow = Descendants<PanelContainer>(FindUniqueVisibleNamed<Control>(root, "ModsList"))
                .Last(row => IsLiveAndVisible(row) && row.Name == "ModRow");
            foreach (var target in new Control[] { lastRow, lastToggle })
            {
                scroll.ScrollVertical = (int)(bar.MaxValue - bar.Page);
                await Frames(3);
                var start = target.GetGlobalRect().GetCenter();
                var delta = new Vector2(0, 48);
                var before = scroll.ScrollVertical;
                var viewport = root.GetViewport();
                viewport.PushInput(new InputEventMouseButton
                {
                    Position = start, GlobalPosition = start, ButtonIndex = MouseButton.Left, Pressed = true,
                }, true);
                for (var step = 1; step <= 2; step++)
                {
                    var pos = start + step * delta;
                    viewport.PushInput(new InputEventMouseMotion
                    {
                        Position = pos, GlobalPosition = pos, Relative = delta, ButtonMask = MouseButtonMask.Left,
                    }, true);
                    await Frames(2);
                }
                viewport.PushInput(new InputEventMouseButton
                {
                    Position = start + 2 * delta, GlobalPosition = start + 2 * delta, ButtonIndex = MouseButton.Left, Pressed = false,
                }, true);
                Expect(scroll.ScrollVertical < before, $"Dragging {target.Name} must scroll the list: " + Geometry());
                Expect(!lastToggle.ButtonPressed, "Scrolling over a disabled mod must leave it off.");
            }
        }
        finally { Input.EmulateTouchFromMouse = emulate; }

        scroll.ScrollVertical = 0;
        await Frames(3);
        root.GetViewport().GuiReleaseFocus();
        var point = scroll.GetGlobalRect().Position + new Vector2(25, 25);
        root.GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point,
            GlobalPosition = point,
            ButtonIndex = MouseButton.WheelDown,
            Pressed = true,
            Factor = 1,
        }, true);
        await Frames(4);
        Expect(scroll.ScrollVertical > 0, "Wheel input must scroll the grown mod list: " + Geometry());

        scroll.ScrollVertical = 0;
        await Frames(3);
        lastToggle.GrabFocus();
        await Frames(4);
        Expect(scroll.ScrollVertical > 0 && scroll.GetGlobalRect().Intersects(lastToggle.GetGlobalRect()),
            "Focusing an offscreen appended mod must reveal it: " + Geometry());
        GD.Print("MODS_SCROLL_FOCUS=" + Geometry());

        view.SetModsPresentation(OverflowPresentation(6));
        await Frames(6);
        Expect(scroll.ScrollVertical > 0, "Refreshing the same mod rows must not pin the viewport back to zero: " + Geometry());
        root.GetViewport().GuiReleaseFocus();

        // Production discovers and refreshes rows before the Mods destination is shown.
        // Check that this lifecycle also updates the native range, not just child size.
        view.SelectDestination(LauncherDestination.Home);
        view.SetModsPresentation(OverflowPresentation(4));
        await Frames(3);
        view.SetModsPresentation(OverflowPresentation(6));
        await Frames(3);
        view.SelectDestination(LauncherDestination.Mods);
        await Frames(6);
        GD.Print("MODS_SCROLL_AFTER_HIDDEN_GROWTH=" + Geometry());
        Expect(bar.MaxValue > bar.Page && bar.IsVisibleInTree(),
            "Showing a mod list that grew while hidden must refresh its native scrollbar range: " + Geometry());
        var hiddenGeometryBeforeScroll = Geometry();
        bar.Value = bar.MaxValue - bar.Page;
        await Frames(4);
        Expect(scroll.ScrollVertical > 0 && scroll.GetGlobalRect().Intersects(lastToggle.GetGlobalRect()),
            "The last mod discovered while hidden must be reachable through the native scrollbar: before=" + hiddenGeometryBeforeScroll
            + "; after=" + Geometry() + "; lastToggle=" + lastToggle.GetGlobalRect());
        root.GetViewport().GuiReleaseFocus();
        view.SetModsPresentation(CurrentModdedPresentation());

        async Task AssertUpdateVisibleWithoutScrollingAsync(int installedCount)
        {
            root.GetViewport().GuiReleaseFocus();
            scroll.ScrollVertical = 0;
            await Frames(3);
            var browse = FindVisibleButton(root, "Browse Steam Workshop");
            var hint = FindUniqueVisibleNamed<Label>(root, "WorkshopSubscriptionHint");
            var update = FindVisibleButton(root, "Update Workshop mods");
            Expect(!browse.Disabled && scroll.GetGlobalRect().Encloses(browse.GetGlobalRect()),
                "Workshop browsing must be available without scrolling.");
            Expect(browse.GetGlobalRect().End.Y <= hint.GetGlobalRect().Position.Y
                && hint.GetGlobalRect().End.Y <= update.GetGlobalRect().Position.Y,
                "The subscription hint must sit between Browse and Update.");
            Expect(scroll.GetGlobalRect().Encloses(update.GetGlobalRect()),
                $"Workshop update must be fully visible when Mods opens with {installedCount} installed mods: "
                + Geometry() + "; update=" + update.GetGlobalRect());
            Expect(!update.Disabled, "Installed mods must retain an enabled update action in the ready state.");
            var pressed = 0;
            void OnPressed() => pressed++;
            update.Pressed += OnPressed;
            try
            {
                var point = update.GetGlobalRect().GetCenter();
                root.GetViewport().PushInput(new InputEventMouseMotion { Position = point, GlobalPosition = point }, true);
                foreach (var down in new[] { true, false })
                    root.GetViewport().PushInput(new InputEventMouseButton
                    {
                        Position = point,
                        GlobalPosition = point,
                        ButtonIndex = MouseButton.Left,
                        Pressed = down,
                    }, true);
                await Frames(2);
                Expect(pressed == 1, "The visible Workshop update action must accept one pointer click.");
            }
            finally { update.Pressed -= OnPressed; }
        }

        async Task Frames(int count)
        {
            for (var frame = 0; frame < count; frame++)
                await root.ToSignal(root.GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        string Geometry()
        {
            var range = scroll.GetVScrollBar();
            var child = scroll.GetChildren().OfType<Control>().First(control => control is not ScrollBar);
            var focus = root.GetViewport().GuiGetFocusOwner();
            return $"offset={scroll.ScrollVertical}; value={range.Value}; max={range.MaxValue}; page={range.Page}; viewport={scroll.GetGlobalRect()}; child={child.Size}; minimum={child.GetCombinedMinimumSize()}; focus={focus?.Name}; focusRect={focus?.GetGlobalRect()}";
        }
    }

    private static LauncherModsPresentation OverflowPresentation(int count)
    {
        var names = new[] { "ARAM: Mayhem", "BaseLib", "Import Vanilla Saves", "Quick Restart 2", "CookieCursor", "FixtureCrypto" };
        var mods = names.Take(count).Select((name, index) => new LauncherModPresentationItem(
            "scroll-fixture:" + index, "scroll-fixture-" + index, name,
            index < 4 ? "Workshop" : "Manual", index != 4, index < 4, index is not (1 or 4),
            LauncherModLastLaunchState.NotTestedYet, false, "Scroll geometry fixture.")).ToArray();
        return new LauncherModsPresentation(LauncherModPlayMode.Modded, "scroll-fixture", LauncherModsPresentationState.PendingSaveNamespaceLabel,
            mods, mods.Count(mod => mod.Installed), mods.Count(mod => mod.Enabled), false);
    }

    private static void AssertSameFramePreparationHandoff(LauncherView view)
    {
        var tree = view.LaunchLifetimeHost.GetTree();
        var previous = tree.QuitOnGoBack;
        try
        {
            tree.QuitOnGoBack = true;
            var inspection = view.LockPreparationInteraction();
            Expect(!tree.QuitOnGoBack, "File inspection must block back navigation");
            inspection.Release();
            var launch = view.LockPreparationInteraction();
            Expect(!tree.QuitOnGoBack, "Launch preparation must block back navigation");
            launch.Release();
            Expect(tree.QuitOnGoBack, "A same-frame handoff lost the original back navigation policy");
        }
        finally
        {
            tree.QuitOnGoBack = previous;
        }
    }

    internal static async Task RunAsync(LauncherView view, Control root)
    {
        AssertSameFramePreparationHandoff(view);
        var events = new EventCounts();
        LauncherPreferences.SaveGameBranch("public");
        var model = new LauncherModel(AppPaths.AppPrivateDataDir);
        var diagnostics = new LauncherDiagnosticsCoordinator(model, view);
        var launch = new LauncherLaunchCoordinator(model, view, diagnostics);
        var versions = new LauncherVersionCoordinator(model, view);
        var downloads = new LauncherDownloadCoordinator(
            model,
            view,
            launch,
            versions.RefreshGameBranchOptions
        );
        var branchSwitch = new LauncherBranchSwitchCoordinator(
            model,
            view,
            versions,
            downloads
        );
        WireEvents(view, events, branchSwitch.GameBranchChanged);

        // A background update check keeps Home visible while Steam connects.
        var session = new LauncherSessionCoordinator(model, view, launch, downloads,
            action => action(), isUpdateCheckRunning: () => true);
        session.HandleFastPath(LauncherModel.FastPathOutcome.ShowLogin);
        AssertVisibleLabelText(root, "SteamStatus", "Steam • Offline");
        view.SetLoginFormVisible(visible: false, disabled: false);
        session.HandleFastPath(LauncherModel.FastPathOutcome.ReadyToLaunch);
        AssertVisibleLabelText(root, "SteamStatus", "Steam • Saved login");
        view.SetSaveSyncPresentation(UpToDateSavePresentation());
        AssertVisibleLabelText(root, "SteamStatus", "Steam • Saved login");
        session.UpdateUI(LauncherModel.SessionState.Connecting);
        AssertVisibleLabelText(root, "SteamStatus", "Steam • Connecting");
        session.UpdateUI(LauncherModel.SessionState.VerifyingOwnership);
        AssertVisibleLabelText(root, "SteamStatus", "Steam • Connecting");
        session.UpdateUI(LauncherModel.SessionState.Failed);
        AssertVisibleLabelText(root, "SteamStatus", "Steam • Offline");
        session.UpdateUI(LauncherModel.SessionState.Authenticating);
        AssertVisibleLabelText(root, "SteamStatus", "Steam • Connecting");
        session.UpdateUI(LauncherModel.SessionState.LoggedIn);
        AssertVisibleLabelText(root, "SteamStatus", "Steam • Online");

        AssertNavigationAndStatusShell(view, root);
        view.SelectDestination(LauncherDestination.Home);
        view.SetLaunchControlsDisabled(true);
        Expect(FindUniqueVisibleNamed<Button>(root, "HomeModded").Disabled &&
            FindUniqueVisibleNamed<Button>(root, "HomeVanilla").Disabled, "Home ignored the launch lock.");
        view.SetLaunchControlsDisabled(false);
        if (VisibleNamedCount<Control>(root, "HomeWorkshop") != 0)
        {
            view.SetWorkshopButtonsDisabled(true);
            Expect(FindUniqueVisibleNamed<Button>(root, "HomeWorkshopSync").Disabled, "Home ignored the Workshop lock.");
            view.SetWorkshopButtonsDisabled(false);
            view.SetSaveSyncControlsDisabled(true);
            Expect(FindUniqueVisibleNamed<Button>(root, "HomeSaveSync").Disabled, "Home ignored the save lock.");
            view.SetSaveSyncControlsDisabled(false);
            _ = FindUniqueVisibleNamed<Button>(root, "HomeCheckVersion");
        }
        foreach (var destination in new[] { LauncherDestination.Saves, LauncherDestination.Versions, LauncherDestination.Mods })
        {
            view.SelectDestination(LauncherDestination.Home);
            var shortcut = FindUniqueVisibleNamed<Button>(root, $"HomeShortcut{destination}");
            shortcut.EmitSignal(Button.SignalName.Pressed);
            _ = FindUniqueVisibleNamed<Control>(root, $"{destination}Destination");
            Expect(VisibleNamedCount<Control>(root, "HomeDestination") == 0,
                "Home shortcut did not leave Home.");
        }
        view.SelectDestination(LauncherDestination.Home);
        await AssertVersionsJourneyAsync(view, root);
        AssertHomeInterventionJourney(view, root);
        AssertSavesJourney(view, root);
        AssertHelpJourney(view, root, events);
        view.SelectDestination(LauncherDestination.Help);
        Press(root, "Report a bug on GitHub");
        Expect(events.ReportBug == 1, "GitHub bug report did not route exactly once.");
        Press(root, "Check for app updates");
        Expect(events.AppUpdate == 1, "App update check did not route exactly once.");
        view.HideActions();
        Press(root, "Mods");
        view.SetModsPresentation(VanillaDisabledPresentation());
        AssertModsPresentation(
            root,
            "Uses Vanilla saves",
            LauncherModPlayMode.Vanilla,
            enabled: false,
            "Not run with this setup"
        );
        Press(root, "Modded");
        AssertPersistedSelection(LauncherModPlayMode.Modded, importerEnabled: false);
        view.SetModsPresentation(DisabledModdedPresentation());
        view.ShowLaunchActions("Play", showUpdate: true);
        Press(root, "Home");
        var setup = FindUniqueVisibleNamed<Button>(root, "Play");
        Expect(RenderedButtonText(setup) == "Choose mods", "An empty Modded selection offered to start a vanilla game.");
        AssertVisibleLabelText(root, "HomeSaveDetail", "Synced · No mods enabled");
        Press(root, "Choose mods");
        Expect(events.Launch == 0, "Choosing mods launched the game with vanilla saves.");
        AssertModsPresentation(
            root,
            "Enable a mod to play Modded, or choose Vanilla for vanilla saves.",
            LauncherModPlayMode.Modded,
            enabled: false,
            "Not run with this setup"
        );
        PressImporterToggle(root);
        AssertPersistedSelection(LauncherModPlayMode.Modded, importerEnabled: true);
        view.SetModsPresentation(CurrentModdedPresentation());
        AssertModsPresentation(
            root,
            "Uses Modded saves \u00B7 1 mod enabled",
            LauncherModPlayMode.Modded,
            enabled: true,
            "Loaded last launch"
        );
        view.ShowLaunchActions("Play", showUpdate: true);
        Press(root, "Home");
        // Visibility changes retain the observed presentation until the
        // controller supplies a fresh background result.
        AssertReadyHome(root, "Public", "Synced · Modded saves", "Play Modded");
        Press(root, "Mods");
        PressImporterToggle(root);
        AssertPersistedSelection(LauncherModPlayMode.Modded, importerEnabled: false);
        view.SetModsPresentation(DisabledModdedPresentation());
        Press(root, "Home");
        Press(root, "Choose mods");
        Expect(events.Launch == 0, "Disabling the last mod left Play Modded active.");
        PressImporterToggle(root);
        AssertPersistedSelection(LauncherModPlayMode.Modded, importerEnabled: true);

        view.SetModsPresentation(LoadedWithErrorsModdedPresentation());
        AssertModsPresentation(
            root,
            "Uses Modded saves \u00B7 1 mod enabled",
            LauncherModPlayMode.Modded,
            enabled: true,
            "Loaded with errors last launch"
        );
        view.SetModsPresentation(ImporterPresentation("preview-assembly-failure", enabled: true,
            LauncherModLastLaunchState.AssemblyFailed, stale: false, nativeIsRunningModded: true));
        AssertModsPresentation(root, "Uses Modded saves \u00B7 1 mod enabled",
            LauncherModPlayMode.Modded, enabled: true, "DLL failed to initialize last launch. Check for a compatible update.");
        view.SetModsPresentation(FailedModdedPresentation());
        AssertModsPresentation(
            root,
            "Uses Modded saves \u00B7 1 mod enabled",
            LauncherModPlayMode.Modded,
            enabled: true,
            "Failed last launch"
        );
        view.SetModsPresentation(ImporterPresentation("preview-skipped", enabled: true,
            LauncherModLastLaunchState.Skipped, stale: false, nativeIsRunningModded: false));
        AssertModsPresentation(root, "Uses Vanilla saves \u00B7 1 mod enabled",
            LauncherModPlayMode.Modded, enabled: true, "Skipped last launch");
        view.SetModsPresentation(ImporterPresentation("preview-not-run", enabled: true,
            LauncherModLastLaunchState.NotRun, stale: false, nativeIsRunningModded: false));
        AssertModsPresentation(root, "Uses Vanilla saves \u00B7 1 mod enabled",
            LauncherModPlayMode.Modded, enabled: true, "Not run last launch");
        view.SetModsPresentation(StaleModdedPresentation());
        AssertModsPresentation(
            root,
            "Saves determined at launch \u00B7 1 mod enabled",
            LauncherModPlayMode.Modded,
            enabled: true,
            "Not run with this setup"
        );
        view.SetModsPresentation(MissingResultModdedPresentation());
        AssertModsPresentation(
            root,
            "Saves determined at launch \u00B7 1 mod enabled",
            LauncherModPlayMode.Modded,
            enabled: true,
            "Not run with this setup"
        );

        AssertPrimaryHierarchy(root, LauncherDestination.Mods);
        view.SetWorkshopButtonsDisabled(true);
        Expect(FindVisibleButton(root, "Browse Steam Workshop").Disabled,
            "An active Workshop transfer must keep the browser shortcut disabled.");
        view.SetWorkshopButtonsDisabled(false);
        Press(root, "Browse Steam Workshop");
        Expect(events.WorkshopLinks.SequenceEqual(new[] { "https://steamcommunity.com/workshop/browse/?appid=2868840" }),
            "Browse must open the Slay the Spire 2 Workshop exactly once.");
        Expect(events.WorkshopUpdate == 0 && events.WorkshopRemove == 0,
            "Browsing Steam must leave the installed mods alone.");
        Press(root, "Update Workshop mods");
        Expect(events.WorkshopUpdate == 1, "Updating installed Workshop mods did not route once.");
        Press(root, "Remove downloaded Workshop mods\u2026");
        AssertConfirmation(
            root,
            "Remove the launcher's local Workshop mod copies? Your selections and cached downloads remain, but these mods cannot load until Workshop mods are updated again.",
            "Cancel",
            "Remove downloaded Workshop mods"
        );
        PressConfirmation(root, "Cancel");
        Expect(events.WorkshopRemove == 0, "Cancel removed downloaded Workshop mods.");
        Press(root, "Remove downloaded Workshop mods\u2026");
        PressConfirmation(root, "Remove downloaded Workshop mods");
        Expect(events.WorkshopRemove == 1, "Confirmed Workshop removal did not route once.");

        view.SetModsPresentation(FailedModdedPresentation());
        Press(root, "Vanilla");
        AssertPersistedSelection(LauncherModPlayMode.Vanilla, importerEnabled: true);
        view.SetModsPresentation(VanillaFailedPresentation());
        AssertModsPresentation(
            root,
            "Uses Vanilla saves",
            LauncherModPlayMode.Vanilla,
            enabled: true,
            "Failed last launch"
        );

        view.ShowLaunchActions("Play", showUpdate: true);
        Press(root, "Home");
        AssertReadyHome(root, "Public", "Synced · Vanilla saves", "Play Vanilla");
        var play = FindVisibleButton(root, "Play Vanilla");
        Expect(
            !play.Disabled,
            "Vanilla Play became unavailable because mod loading failed."
        );
        play.EmitSignal(Button.SignalName.Pressed);

        Expect(events.Launch == 1, "Play callback was not invoked exactly once.");
        Expect(events.Retry == 1, "Retry callback was not invoked exactly once.");
        Expect(events.SaveSyncNow == 1, "Sync now callback was not invoked exactly once.");
        Expect(events.SaveGet == 1, "Get saves callback was not invoked exactly once.");
        Expect(events.SaveSend == 1, "Send saves callback was not invoked exactly once.");
        Expect(events.CheckForUpdates == 1, "Check for updates callback was not invoked exactly once.");
        Expect(events.RefreshVersions == 1, "Refresh list callback was not invoked exactly once.");
        Expect(events.UpdateSelectedVersion == 1, "Update selected version did not route exactly once.");
        Expect(events.SafeLaunch == 1, "Safe Start callback was not invoked exactly once.");
        Expect(events.Diagnostics == 1, "Create support report did not route exactly once.");
        Expect(events.ShowLastError == 1, "View last error did not route exactly once.");
        Expect(events.CopyRawLog == 1, "Copy launcher log did not route exactly once.");
        Expect(events.ModsSelectionChanged == 5, "Mode selectors or the importer toggle did not persist each change.");

        FindUniqueVisibleNamed<Button>(root, "HomeModded").EmitSignal(Button.SignalName.Pressed);
        AssertPersistedSelection(LauncherModPlayMode.Modded, importerEnabled: true);
        view.SetModsPresentation(CurrentModdedPresentation());
        if (VisibleNamedCount<Control>(root, "HomeWorkshop") > 0)
        {
            FindUniqueVisibleNamed<CheckButton>(root, "HomeMod0").EmitSignal(Button.SignalName.Pressed);
            AssertPersistedSelection(LauncherModPlayMode.Modded, importerEnabled: false);
            FindUniqueVisibleNamed<Button>(root, "HomeSaveSync").EmitSignal(Button.SignalName.Pressed);
            FindUniqueVisibleNamed<Button>(root, "HomeWorkshopSync").EmitSignal(Button.SignalName.Pressed);
            view.SetUpdateCheckBusy(true);
            Expect(FindUniqueVisibleNamed<Button>(root, "HomeCheckVersion").Disabled, "Home allowed a duplicate update check.");
            view.SetUpdateCheckBusy(false);
            view.SetVersionPrimaryAction(LauncherVersionPrimaryAction.CheckForUpdates);
            FindUniqueVisibleNamed<Button>(root, "HomeCheckVersion").EmitSignal(Button.SignalName.Pressed);
            Expect(events.SaveSyncNow == 2 && events.WorkshopUpdate == 2 && events.CheckForUpdates == 2,
                "Dashboard quick actions must forward exactly one request each.");
            view.SetVersionPrimaryAction(LauncherVersionPrimaryAction.UpdateSelectedVersion);
            FindUniqueVisibleNamed<Button>(root, "HomeCheckVersion").EmitSignal(Button.SignalName.Pressed);
            Expect(events.UpdateSelectedVersion == 2, "Dashboard did not follow the selected version update action.");
            FindUniqueVisibleNamed<CheckButton>(root, "HomeMod0").EmitSignal(Button.SignalName.Pressed);
        }
        FindUniqueVisibleNamed<Button>(root, "HomeVanilla").EmitSignal(Button.SignalName.Pressed);
        AssertPersistedSelection(LauncherModPlayMode.Vanilla, importerEnabled: true);
        view.SetModsPresentation(VanillaFailedPresentation());

        AssertDownloadPauseResume(view, root, events);
        DownloadViewUpdate.AutomaticRepairStarted().Apply(view, launch);
        AssertVisibleLabelText(
            root,
            "GlobalStatusMessage",
            LocalPckRepairOperation.ProgressMessage
        );
        Expect(
            FindUniqueVisibleNamed<Button>(root, "DownloadGameFilesAction").Disabled
                && Descendants<ProgressBar>(root).Any(IsLiveAndVisible),
            "Automatic repair reset the download UI instead of keeping the shared operation progress active."
        );
        Expect(
            events.Redownload == 0
                && VisibleNamedCount<Control>(root, "ConfirmationActions") == 0,
            "Automatic repair invoked or displayed the destructive redownload route."
        );
        Expect(VisibleNamedCount<Button>(root, "PauseDownloadAction") == 0,
            "Noncancellable automatic preparation must not offer Pause download.");
    }

    private static void AssertDownloadPauseResume(LauncherView view, Control root, EventCounts events)
    {
        var redownloads = events.Redownload;
        view.HideActions();
        view.ShowDownloadAction(LauncherDownloadCoordinator.DownloadGameFilesButtonText);
        view.ShowDownloadProgress("Downloading selected version…");
        view.SetDownloadPauseAvailable(true);
        var pause = FindUniqueVisibleNamed<Button>(root, "PauseDownloadAction");
        Expect(!pause.Disabled, "An active transfer must offer an enabled Pause download button.");
        pause.EmitSignal(Button.SignalName.Pressed);
        Expect(events.PauseDownload == 1, "Pause download must invoke the view event exactly once.");
        Expect(pause.Disabled, "Pausing must disable Pause until active requests have drained.");
        Expect(FindUniqueVisibleNamed<Button>(root, "DownloadGameFilesAction").Disabled,
            "Pausing must retain the disabled primary download action while requests drain.");
        Expect(Descendants<ProgressBar>(root).Any(IsLiveAndVisible),
            "Pausing must retain transfer progress until drain completes.");

        view.ResetDownload(LauncherDownloadCoordinator.ResumeDownloadButtonText);
        Expect(VisibleNamedCount<Button>(root, "PauseDownloadAction") == 0,
            "A paused download must hide Pause after the operation has drained.");
        var resume = FindUniqueVisibleNamed<Button>(root, "DownloadGameFilesAction");
        Expect(!resume.Disabled && AccessibleButtonText(resume).StartsWith(
                LauncherDownloadCoordinator.ResumeDownloadButtonText, StringComparison.Ordinal),
            "Resetting a drained download must offer an enabled Resume Download action.");
        Expect(!Descendants<ProgressBar>(root).Any(IsLiveAndVisible),
            "A paused download must not continue to display active transfer progress.");
        Expect(events.Redownload == redownloads && VisibleNamedCount<Control>(root, "ConfirmationActions") == 0,
            "Pause and Resume must not invoke or display destructive redownload confirmation.");
        GD.Print("PREVIEW_DOWNLOAD_PAUSE_RESUME=passed");
    }

    internal static void AssertSupportBeforeSignIn(LauncherView view, Node root)
    {
        view.SelectDestination(LauncherDestination.Help);
        Expect(!FindVisibleButton(root, "Create support report").Disabled,
            "A player who cannot sign in must still be able to export a support report.");
    }

    private static void AssertHelpJourney(
        LauncherView view,
        Node root,
        EventCounts events
    )
    {
        view.SelectDestination(LauncherDestination.Help);
        var help = FindUniqueVisibleNamed<Control>(root, "HelpDestination");
        var guidance = FindUniqueVisibleNamed<Label>(root, "HelpRecoveryGuidance");
        Expect(
            guidance.Text == "If preparation requires a redownload, use Redownload selected version; do not uninstall or clear app data. If the game starts but does not appear, try Safe Start. Create a support report if either problem repeats.",
            "Help did not show the exact recovery guidance."
        );

        var safeStart = FindVisibleButton(help, "Safe Start");
        Expect(!safeStart.Disabled, "Safe Start was visible but unavailable.");
        Expect(
            guidance.GetIndex() < safeStart.GetIndex(),
            "Safe Start appeared before its concise recovery guidance."
        );
        Expect(
            RenderedButtonText(safeStart) == "Safe Start",
            "Safe Start retained a vague secondary label."
        );
        Expect(
            safeStart.AccessibilityDescription
                == "Uses local saves and skips shader warmup for one run. Uses OpenGL on PowerVR; otherwise uses the game's default renderer.",
            "Safe Start did not state its one-run save, warmup, and renderer behavior truthfully."
        );
        safeStart.EmitSignal(Button.SignalName.Pressed);

        var graphics = FindUniqueVisibleNamed<Control>(root, "GraphicsSection");
        AssertVisibleLabelText(graphics, "GraphicsSectionLabel", "Graphics");
        var auto = FindUniqueVisibleNamed<Button>(graphics, "RendererAuto");
        var vulkan = FindUniqueVisibleNamed<Button>(graphics, "RendererVulkan");
        var openGl = FindUniqueVisibleNamed<Button>(graphics, "RendererOpenGL");
        Expect(
            auto.ButtonPressed && !vulkan.ButtonPressed && !openGl.ButtonPressed,
            "Auto was not the normal renderer choice."
        );
        Expect(
            !auto.Disabled && !vulkan.Disabled && !openGl.Disabled,
            "The normal fixture unexpectedly disabled a Graphics choice."
        );
        openGl.EmitSignal(Button.SignalName.Pressed);
        Expect(
            openGl.ButtonPressed && !auto.ButtonPressed && !vulkan.ButtonPressed,
            "OpenGL did not become the visibly selected renderer."
        );
        auto.EmitSignal(Button.SignalName.Pressed);
        Expect(
            events.RendererModes.SequenceEqual(
                new[] { LauncherRendererMode.OpenGl, LauncherRendererMode.Auto }
            ) && auto.ButtonPressed,
            "Graphics selection did not route OpenGL then restore Auto."
        );

        var diagnostics = FindUniqueVisibleNamed<Control>(root, "HelpDiagnosticsGroup");
        AssertVisibleLabelText(diagnostics, "HelpDiagnosticsLabel", "Diagnostics");
        foreach (var action in new[]
        {
            "Create support report",
            "View last error",
            "Copy launcher log",
        })
        {
            var button = FindVisibleButton(diagnostics, action);
            Expect(!button.Disabled, $"Diagnostic action '{action}' was unavailable.");
            button.EmitSignal(Button.SignalName.Pressed);
        }

        var helpButtonNames = Descendants<Button>(help)
            .Select(AccessibleButtonText)
            .ToArray();
        foreach (var versionsOnlyAction in new[]
        {
            "Check for updates",
            "Refresh list",
            "Redownload selected version",
            "Remove old versions",
        })
        {
            Expect(
                helpButtonNames.All(name =>
                    !name.StartsWith(versionsOnlyAction, StringComparison.OrdinalIgnoreCase)
                ),
                $"Versions action '{versionsOnlyAction}' leaked into Help."
            );
        }

        var toggle = FindUniqueVisibleNamed<Button>(root, "TechnicalDetailsToggle");
        Expect(
            AccessibleButtonText(toggle) == "Show technical details",
            "The closed technical drawer had the wrong action label."
        );
        toggle.EmitSignal(Button.SignalName.Pressed);
        var drawer = FindUniqueVisibleNamed<Control>(root, "TechnicalDetailsDrawer");
        AssertVisibleLabelText(drawer, "TechnicalDetailsTitle", "Technical details");
        Expect(
            AccessibleButtonText(toggle) == "Hide technical details",
            "The open technical drawer did not expose a direct close action."
        );

        view.SelectDestination(LauncherDestination.Home);
        view.SelectDestination(LauncherDestination.Help);
        Expect(
            VisibleNamedCount<Control>(root, "TechnicalDetailsDrawer") == 0,
            "Technical details stayed open after leaving Help."
        );
        toggle = FindUniqueVisibleNamed<Button>(root, "TechnicalDetailsToggle");
        Expect(
            AccessibleButtonText(toggle) == "Show technical details",
            "Help returned with stale Hide technical details copy."
        );
        toggle.EmitSignal(Button.SignalName.Pressed);
        FindVisibleButton(root, "Hide technical details").EmitSignal(Button.SignalName.Pressed);
        Expect(
            VisibleNamedCount<Control>(root, "TechnicalDetailsDrawer") == 0,
            "Technical details did not close."
        );

        help = FindUniqueVisibleNamed<Control>(root, "HelpDestination");
        var footer = FindUniqueVisibleNamed<Control>(root, "HelpAttributionFooter");
        var drawerNode = FindUniqueNamed<Control>(root, "TechnicalDetailsDrawer");
        toggle = FindUniqueVisibleNamed<Button>(root, "TechnicalDetailsToggle");
        var orderedHelpChildren = new Node[]
        {
            guidance,
            safeStart,
            graphics,
            diagnostics,
            toggle,
            drawerNode,
            footer,
        };
        Expect(
            orderedHelpChildren.All(node => ReferenceEquals(node.GetParent(), help)),
            "Help hierarchy order was compared across different containers."
        );
        Expect(
            guidance.GetIndex() < safeStart.GetIndex()
                && safeStart.GetIndex() < graphics.GetIndex()
                && graphics.GetIndex() < diagnostics.GetIndex()
                && diagnostics.GetIndex() < toggle.GetIndex()
                && toggle.GetIndex() < drawerNode.GetIndex()
                && drawerNode.GetIndex() < footer.GetIndex()
                && footer.GetIndex() == help.GetChildCount() - 1,
            "Help did not keep recovery first, diagnostics second, and attribution last."
        );
        var footerLabels = Descendants<Label>(footer)
            .Where(IsLiveAndVisible)
            .Select(label => label.Text)
            .ToArray();
        Expect(
            footerLabels.Contains("Made by SocialHummingbird", StringComparer.Ordinal)
                && footerLabels.Contains(
                    "Made using FMOD Studio by Firelight Technologies Pty Ltd.",
                    StringComparer.Ordinal
                )
                && Descendants<LinkButton>(footer).Any(link =>
                    IsLiveAndVisible(link)
                    && link.Text == "Open StS2 Launcher on GitHub"
                ),
            "The low-priority attribution footer lost its retained credits."
        );
        Expect(
            Descendants<BaseButton>(footer).All(button =>
                !button.HasMeta("launcher_primary_action")
            ),
            "Attribution competed with Safe Start."
        );
        AssertPrimaryHierarchy(root, LauncherDestination.Help);
    }

    private static async Task AssertVersionsJourneyAsync(LauncherView view, Node root)
    {
        view.SelectDestination(LauncherDestination.Versions);
        AssertVisibleLabelText(root, "GameVersionLabel", "Game version");
        AssertVisibleLabelText(
            root,
            "SelectedGameVersionState",
            "Selected for Play \u00B7 Installed on this device"
        );
        var selector = Descendants<OptionButton>(
                FindUniqueVisibleNamed<Control>(root, "GameVersionSelection")
            )
            .Single(IsLiveAndVisible);
        Expect(
            selector.AccessibilityName == "Game version",
            "The game-version selector was not labelled."
        );
        Expect(
            selector.AccessibilityDescription == "Select the game version Play will use.",
            "The selector did not explain its launch effect."
        );
        Expect(
            string.Equals(
                selector.GetItemText(selector.Selected),
                "Default / public (installed)",
                StringComparison.OrdinalIgnoreCase
            ),
            "The visible selector did not identify the installed public version."
        );

        AssertPrimaryHierarchy(root, LauncherDestination.Versions);
        _ = FindVisibleButton(root, "Refresh list");
        _ = FindVisibleButton(root, "Redownload selected version");
        Expect(
            Descendants<Button>(root).All(button =>
                !AccessibleButtonText(button).StartsWith(
                    "Remove old versions",
                    StringComparison.OrdinalIgnoreCase
                )
            ),
            "The removed bulk version cleanup action returned."
        );
        AssertVisibleLabelText(root, "SelectedVersionRepairLabel", "Selected version redownload");
        AssertVisibleLabelText(
            root,
            "SelectedVersionRepairGuidance",
            "Redownload removes only the selected version's downloaded files. Saves and other versions stay in place."
        );
        Expect(
            Descendants<Button>(FindUniqueVisibleNamed<Control>(root, "SelectedVersionRepairActions"))
                .Where(IsLiveAndVisible)
                .All(button => button.CustomMinimumSize.Y < FindVisibleButton(root, "Check for updates").CustomMinimumSize.Y),
            "Selected version redownload competed with the update action."
        );
        Press(root, "Check for updates");
        Press(root, "Refresh list");
        UpdateCheckViewUpdate.Completed(hasUpdate: true, "Public").Apply(view);
        AssertPrimaryHierarchy(
            root,
            LauncherDestination.Versions,
            "Update selected Steam branch"
        );
        _ = FindVisibleButton(root, "Update selected Steam branch");
        _ = FindUniqueVisibleNamed<Control>(root, "VersionsDestination");
        Press(root, "Update selected Steam branch");
        UpdateCheckViewUpdate.Completed(hasUpdate: false, "Public").Apply(view);
        _ = FindVisibleButton(root, "Check for updates");
        AssertVisibleLabelText(
            root,
            "SelectedGameVersionState",
            "Selected for Play · Installed on this device · Up to date"
        );

        var betaIndex = Enumerable.Range(0, selector.ItemCount)
            .Single(index => string.Equals(
                selector.GetItemMetadata(index).AsString(),
                "beta",
                StringComparison.OrdinalIgnoreCase
            ));
        selector.Select(betaIndex);
        selector.EmitSignal(OptionButton.SignalName.ItemSelected, betaIndex);
        Expect(
            LauncherPreferences.ReadGameBranch() == "public",
            "Changing the selector persisted before confirmation."
        );
        await ConfirmSwitchAsync();
        Expect(
            LauncherPreferences.ReadActionPreferences().GameBranch == "beta",
            "The confirmed version did not survive a fresh preference load."
        );
        Expect(VisibleNamedCount<Control>(root, "HomeDestination") == 0, "Ready-game content distracted from the required download.");
        var download = FindUniqueVisibleNamed<Button>(root, "DownloadGameFilesAction");
        Expect(
            download.HasMeta("launcher_primary_action")
                && download.GetMeta("launcher_primary_action").AsBool(),
            "The uninstalled selected version did not reach the primary download path."
        );
        Expect(
            AccessibleButtonText(download).StartsWith(
                "Download",
                StringComparison.OrdinalIgnoreCase
            ),
            "The selected-version download action was not labelled directly."
        );
        Expect(
            Descendants<Button>(root).Count(button =>
                IsLiveAndVisible(button)
                    && button.HasMeta("launcher_primary_action")
                    && button.GetMeta("launcher_primary_action").AsBool()
            ) == 1,
            "The download journey competed with another primary action."
        );

        view.SelectDestination(LauncherDestination.Versions);
        AssertVisibleLabelText(
            root,
            "SelectedGameVersionState",
            "Selected for Play \u00B7 Not installed"
        );
        Expect(
            Descendants<Button>(root).Count(button =>
                IsLiveAndVisible(button)
                    && string.Equals(
                        AccessibleButtonText(button),
                        "Redownload selected version",
                        StringComparison.Ordinal
                    )
            ) == 0,
            "Redownload was offered for a version that is not installed."
        );
        selector = Descendants<OptionButton>(
                FindUniqueVisibleNamed<Control>(root, "GameVersionSelection")
            )
            .Single(IsLiveAndVisible);
        Expect(
            string.Equals(
                selector.GetItemMetadata(selector.Selected).AsString(),
                "beta",
                StringComparison.OrdinalIgnoreCase
            ),
            "The selector did not show the freshly persisted beta version."
        );
        Expect(
            string.Equals(
                selector.GetItemText(selector.Selected),
                "beta",
                StringComparison.OrdinalIgnoreCase
            ),
            "The visible selector label did not identify the persisted beta version."
        );
        var publicIndex = Enumerable.Range(0, selector.ItemCount)
            .Single(index => string.Equals(
                selector.GetItemMetadata(index).AsString(),
                "public",
                StringComparison.OrdinalIgnoreCase
            ));
        selector.Select(publicIndex);
        selector.EmitSignal(OptionButton.SignalName.ItemSelected, publicIndex);
        await ConfirmSwitchAsync();
        Expect(
            LauncherPreferences.ReadGameBranch() == "public",
            "The test did not restore the persisted public version."
        );

        async Task ConfirmSwitchAsync()
        {
            PressConfirmation(root, "Switch Version");
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            while (Descendants<LauncherPreparationOverlay>(root).Any(overlay => overlay.Visible))
            {
                Expect(elapsed.Elapsed < TimeSpan.FromSeconds(5), "Branch inspection did not finish.");
                await root.ToSignal(root.GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
    }

    private static void AssertNavigationAndStatusShell(LauncherView view, Node root)
    {
        var navigation = FindUniqueNamed<Control>(root, "DestinationNavigation");
        var navigationButtons = Descendants<Button>(navigation).ToArray();
        Expect(
            navigationButtons.Select(AccessibleButtonText).SequenceEqual(
                new[] { "Home", "Saves", "Versions", "Mods", "Help" }
            ),
            "The five launcher destinations changed or were reordered."
        );

        view.SetStatus("Ready to play.", LauncherStatusSeverity.Ready);
        AssertReadyHome(root, "Public", "Synced · Vanilla saves", "Play Vanilla");
        view.SetGameBranch("beta");
        AssertReadyHome(root, "Beta", "Synced · Vanilla saves", "Play Vanilla");
        view.SetSaveSyncPresentation(
            new LauncherSaveSyncPresentation(
                LauncherSaveSyncState.ChangesQueued,
                "Changes queued",
                "Changes queued",
                "Changes queued",
                "Waiting to sync"
            )
        );
        AssertReadyHome(root, "Beta", "Changes queued · Vanilla saves", "Play Vanilla");
        view.SetGameBranch("public");
        view.SetSaveSyncPresentation(
            UpToDateSavePresentation()
        );
        AssertReadyHome(root, "Public", "Synced · Vanilla saves", "Play Vanilla");
        foreach (var destination in Enum.GetValues<LauncherDestination>())
        {
            navigationButtons[(int)destination].EmitSignal(Button.SignalName.Pressed);
            var expectedTitle = $"{destination}DestinationTitle";
            _ = FindUniqueVisibleNamed<Label>(root, expectedTitle);
            var header = FindUniqueVisibleNamed<Control>(
                root,
                $"{destination}DestinationHeader"
            );
            Expect(
                Descendants<Label>(header)
                    .Where(IsLiveAndVisible)
                    .Select(label => label.Text)
                    .First() == (destination == LauncherDestination.Home ? "Slay the Spire 2" : destination.ToString()),
                $"{destination} header did not identify the current page."
            );
            Expect(
                Enum.GetValues<LauncherDestination>().Count(candidate =>
                    VisibleNamedCount<Control>(root, $"{candidate}Destination") == 1
                ) == 1,
                $"Navigation did not display only {destination}."
            );

            AssertDestinationContentAnchor(root, destination);
            AssertPrimaryHierarchy(root, destination);
            var capsuleVisible = VisibleNamedCount<Control>(root, "GlobalStatusCapsule") == 1;
            var bannerVisible = VisibleNamedCount<Control>(root, "SecondaryStatusBanner") == 1;
            Expect(!capsuleVisible && !bannerVisible, $"Healthy status chrome was visible on {destination}.");
        }

        view.SelectDestination(LauncherDestination.Saves);
        view.SetStatus("Previous error is resolved.", LauncherStatusSeverity.Information);
        Expect(
            VisibleNamedCount<Control>(root, "SecondaryStatusBanner") == 0,
            "Information status was promoted because its prose contained 'error'."
        );

        AssertExceptionalBanner(
            view,
            root,
            "Background reconciliation is running.",
            LauncherStatusSeverity.Working,
            "Working"
        );
        AssertExceptionalBanner(
            view,
            root,
            "Please review this launcher state.",
            LauncherStatusSeverity.Warning,
            "Warning"
        );
        AssertExceptionalBanner(
            view,
            root,
            "This launcher state needs attention.",
            LauncherStatusSeverity.Error,
            "Error"
        );

        foreach (var destination in new[]
        {
            LauncherDestination.Saves,
            LauncherDestination.Versions,
            LauncherDestination.Mods,
            LauncherDestination.Help,
        })
        {
            view.SelectDestination(destination);
            view.SetStatus(
                $"Background work for {destination} is running.",
                LauncherStatusSeverity.Working
            );
            _ = FindUniqueVisibleNamed<Control>(root, "SecondaryStatusBanner");
            AssertVisibleLabelText(root, "SecondaryStatusSeverity", "Working");
        }

        view.SetStatus("Ready to play.", LauncherStatusSeverity.Ready);
        view.SelectDestination(LauncherDestination.Home);
        Expect(
            VisibleTextOccurrences(root, "Ready to play.") == 0,
            "Healthy ready-state prose was repeated on Home."
        );
    }

    private static void AssertSavesJourney(LauncherView view, Node root)
    {
        view.SetSaveSyncPresentation(LauncherSaveSyncPresentation.Syncing());
        view.SelectDestination(LauncherDestination.Saves);
        Expect(FindUniqueVisibleNamed<ProgressBar>(root, "SaveSyncProgress").Indeterminate,
            "Checking Steam needs a visible progress bar without a made-up file count.");
        view.SetSaveSyncPresentation(LauncherSaveSyncPresentation.Syncing(new("Downloading saves", 27, 95, 18)));
        foreach (var destination in new[] { LauncherDestination.Home, LauncherDestination.Saves })
        {
            view.SelectDestination(destination);
            var bar = FindUniqueVisibleNamed<ProgressBar>(root, "SaveSyncProgress");
            Expect(!bar.Indeterminate && bar.Value == 27 && bar.MaxValue == 95, "Show completed files on Home and Saves.");
        }
        Expect(FindUniqueVisibleNamed<Label>(root, "SaveSyncHeadline").Text.Contains("18 resumed"),
            "Resume progress should explain skipped downloads.");
        AssertSaveState(
            view,
            root,
            UpToDateSavePresentation(),
            "Up to date · Last synced 9 Aug 2026, 10:30",
            detailsVisible: false
        );
        AssertSaveState(
            view,
            root,
            LauncherSaveSyncPresentation.NotSyncedYet(),
            "Not synced yet",
            detailsVisible: false
        );
        AssertSaveState(
            view,
            root,
            LauncherSaveSyncPresentation.SyncFailed(
                new STS2Mobile.Steam.SaveSyncService.StatusSnapshot(
                    HasCredentials: true,
                    HasSuccessfulSync: true,
                    LastSuccessfulSyncUtc: null,
                    ChangesQueued: false,
                    RetryRequired: false
                )
            ),
            "Sync failed",
            detailsVisible: true
        );
        AssertSaveState(
            view,
            root,
            LauncherSaveSyncPresentation.Offline(
                new STS2Mobile.Steam.SaveSyncService.StatusSnapshot(
                    HasCredentials: true,
                    HasSuccessfulSync: true,
                    LastSuccessfulSyncUtc: null,
                    ChangesQueued: false,
                    RetryRequired: false,
                    Availability: STS2Mobile.Steam.SaveSyncService.SyncAvailability.Unavailable
                )
            ),
            "Offline",
            detailsVisible: true
        );

        Press(root, "Sync now");
        Press(root, "Get saves from Steam");
        Press(root, "Send saves to Steam");
        AssertSaveConfirmations(view, root);
        view.SetSaveSyncPresentation(UpToDateSavePresentation());
    }

    private static void AssertSaveState(
        LauncherView view,
        Node root,
        LauncherSaveSyncPresentation presentation,
        string expectedSummary,
        bool detailsVisible
    )
    {
        view.SetSaveSyncPresentation(presentation);
        AssertVisibleLabelText(
            root,
            "SaveNamespaceExplanation",
            "Vanilla and modded saves are separate. Both sync automatically."
        );
        Expect(VisibleNamedCount<ProgressBar>(root, "SaveSyncProgress") == 0, "Hide transfer progress after sync.");
        var headline = FindUniqueVisibleNamed<Label>(root, "SaveSyncHeadline");
        Expect(headline.Text == expectedSummary, $"Expected save summary '{expectedSummary}'; found '{headline.Text}'.");
        Expect(
            headline.HasMeta("save_sync_state")
                && headline.GetMeta("save_sync_state").AsString()
                    == presentation.State.ToString(),
            "The Saves page lost its typed status identity."
        );
        Expect(
            VisibleNamedCount<Control>(root, "SaveSyncDetails")
                == (detailsVisible ? 1 : 0),
            $"{presentation.State} displayed the wrong endpoint-detail visibility."
        );

        var saves = FindUniqueVisibleNamed<Control>(root, "SavesDestination");
        var presentationGroup = FindUniqueVisibleNamed<Control>(
            root,
            "SaveSyncPresentation"
        );
        var topLevelCopy = Descendants<Label>(presentationGroup)
            .Where(label =>
                IsLiveAndVisible(label)
                && !IsDescendantOf(label, FindUniqueNamed<Control>(root, "SaveSyncDetails"))
            )
            .Select(label => label.Text)
            .ToArray();
        Expect(
            topLevelCopy.SequenceEqual(
                new[]
                {
                    "Vanilla and modded saves are separate. Both sync automatically.",
                    expectedSummary,
                }
            ),
            $"{presentation.State} repeated or obscured the Saves truth."
        );
        var buttons = Descendants<Button>(saves)
            .Where(button => IsLiveAndVisible(button) && button is not OptionButton)
            .ToArray();
        Expect(buttons.Length == 3, $"{presentation.State} did not expose exactly three save actions.");
        Expect(
            buttons.Select(AccessibleButtonText).SequenceEqual(
                new[]
                {
                    "Sync now",
                    "Get saves from Steam",
                    "Send saves to Steam",
                }
            ),
            $"{presentation.State} exposed unclear save actions."
        );
        var primary = buttons.Where(button =>
            button.HasMeta("launcher_primary_action")
            && button.GetMeta("launcher_primary_action").AsBool()
        ).ToArray();
        Expect(
            primary.Length == 1 && AccessibleButtonText(primary[0]) == "Sync now",
            $"{presentation.State} changed the Saves primary action."
        );
        Expect(
            buttons.Where(button => !primary.Contains(button)).All(button =>
                button.CustomMinimumSize.Y <= primary[0].CustomMinimumSize.Y * 0.9f
            ),
            $"{presentation.State} manual save directions were not secondary controls."
        );
    }

    private static void AssertSaveConfirmations(LauncherView view, Node root)
    {
        var getConfirmed = 0;
        var getCancelled = 0;
        view.ShowGetSavesOverwriteConfirmation(
            () => getConfirmed++,
            () => getCancelled++
        );
        AssertConfirmation(
            root,
            "Steam saves differ from this device. Getting them will replace or delete vanilla and modded saves on this device. Continue?",
            "Cancel",
            "Get saves from Steam"
        );
        PressConfirmation(root, "Cancel");
        Expect(getConfirmed == 0 && getCancelled == 1, "Cancel started a Get operation.");
        view.ShowGetSavesOverwriteConfirmation(
            () => getConfirmed++,
            () => getCancelled++
        );
        PressConfirmation(root, "Get saves from Steam");
        Expect(getConfirmed == 1 && getCancelled == 1, "Get confirmation routed incorrectly.");

        var sendConfirmed = 0;
        var sendCancelled = 0;
        view.ShowSendSavesOverwriteConfirmation(
            () => sendConfirmed++,
            () => sendCancelled++
        );
        AssertConfirmation(
            root,
            "This device differs from Steam. Sending these saves will replace or delete vanilla and modded saves in Steam Cloud. Continue?",
            "Cancel",
            "Send saves to Steam"
        );
        PressConfirmation(root, "Cancel");
        Expect(sendConfirmed == 0 && sendCancelled == 1, "Cancel started a Send operation.");
        view.ShowSendSavesOverwriteConfirmation(
            () => sendConfirmed++,
            () => sendCancelled++
        );
        PressConfirmation(root, "Send saves to Steam");
        Expect(sendConfirmed == 1 && sendCancelled == 1, "Send confirmation routed incorrectly.");

        var steamChoice = 0;
        var deviceChoice = 0;
        view.ShowSaveSyncConflict(() => steamChoice++, () => deviceChoice++);
        AssertConfirmation(
            root,
            "Saves changed on this device and in Steam Cloud. Choose which copy to keep; the other copy will be replaced. Vanilla and modded saves remain separate.",
            "Use Steam saves",
            "Use this device"
        );
        PressConfirmation(root, "Use Steam saves");
        Expect(steamChoice == 1 && deviceChoice == 0, "Steam conflict choice routed incorrectly.");
        view.ShowSaveSyncConflict(() => steamChoice++, () => deviceChoice++);
        PressConfirmation(root, "Use this device");
        Expect(steamChoice == 1 && deviceChoice == 1, "Device conflict choice routed incorrectly.");
    }

    private static void AssertConfirmation(
        Node root,
        string expectedMessage,
        string expectedSecondary,
        string expectedPrimary
    )
    {
        var actions = FindUniqueVisibleNamed<Control>(root, "ConfirmationActions");
        var dialog = actions.GetParent();
        Expect(
            Descendants<Label>(dialog)
                .Where(IsLiveAndVisible)
                .Any(label => label.Text == expectedMessage),
            "Confirmation did not explain the replacement consequence."
        );
        var buttons = Descendants<Button>(actions)
            .Where(IsLiveAndVisible)
            .ToArray();
        Expect(
            buttons.Select(AccessibleButtonText).SequenceEqual(
                new[] { expectedSecondary, expectedPrimary }
            ),
            "Confirmation actions were unclear or reordered."
        );
        Expect(
            buttons.Count(button => button.HasMeta("launcher_primary_action")
                && button.GetMeta("launcher_primary_action").AsBool()) == 1,
            "Confirmation did not expose one clear committing action."
        );
    }

    private static void PressConfirmation(Node root, string text)
    {
        var actions = FindUniqueVisibleNamed<Control>(root, "ConfirmationActions");
        FindVisibleButton(actions, text).EmitSignal(Button.SignalName.Pressed);
    }

    private static LauncherSaveSyncPresentation UpToDateSavePresentation()
        => new(
            LauncherSaveSyncState.UpToDate,
            "Up to date · Last synced 9 Aug 2026, 10:30",
            "Synced",
            "Up to date",
            "Up to date"
        );

    private static void AssertHomeInterventionJourney(LauncherView view, Node root)
    {
        view.SelectDestination(LauncherDestination.Home);
        view.SetStatus("Game files need repair.", LauncherStatusSeverity.Warning);
        view.ShowRetry();
        AssertVisibleLabelText(root, "GlobalStatusSeverity", "Warning");
        AssertVisibleLabelText(root, "GlobalStatusMessage", "Game files need repair.");
        Expect(
            VisibleTextOccurrences(root, "Game files need repair.") == 1,
            "Home intervention warning was repeated."
        );
        var home = FindUniqueVisibleNamed<Control>(root, "HomeDestination");
        var buttons = Descendants<Button>(home)
            .Where(button => IsLiveAndVisible(button) && button is not OptionButton)
            .ToArray();
        Expect(buttons.Length == 4 && buttons.Count(b => b.Name.ToString().StartsWith("HomeShortcut")) == 3,
            "Retry must retain all management shortcuts without offering launch controls.");
        Expect(RenderedButtonText(buttons[0]) == "Try Again", "Home retry was not concise.");
        Expect(!buttons[0].Disabled, "Home retry was disabled.");
        Expect(
            buttons[0].HasMeta("launcher_primary_action")
                && buttons[0].GetMeta("launcher_primary_action").AsBool(),
            "Home retry was not the primary action."
        );
        buttons[0].EmitSignal(Button.SignalName.Pressed);

        view.SetStatus("Game startup failed last time.", LauncherStatusSeverity.Warning);
        view.ShowLaunchActions("Play", showUpdate: true);
        view.ShowHomeHelpAction();
        home = FindUniqueVisibleNamed<Control>(root, "HomeDestination");
        buttons = Descendants<Button>(home)
            .Where(button => IsLiveAndVisible(button) && button is not OptionButton)
            .ToArray();
        Expect(buttons.Count(b => b.Name.ToString().StartsWith("HomeShortcut")) == 3 && buttons.Any(b => b.Name == "Play"),
            "Launch failure did not retain Play and management shortcuts.");
        Expect(
            buttons.Count(button => button.HasMeta("launcher_primary_action")
                && button.GetMeta("launcher_primary_action").AsBool()) == 1,
            "Launch failure changed the single primary action hierarchy."
        );
        Expect(
            buttons.Any(button => RenderedButtonText(button) == "Open Help"),
            "Launch failure did not expose Open Help."
        );
        Expect(
            buttons.All(button => !RenderedButtonText(button).StartsWith("Safe Start", StringComparison.Ordinal)),
            "Safe Start leaked into Home."
        );
        Press(root, "Open Help");
        _ = FindUniqueVisibleNamed<Control>(root, "HelpDestination");

        view.SetStatus("Ready to play.", LauncherStatusSeverity.Ready);
        view.ShowLaunchActions("Play", showUpdate: true);
        AssertReadyHome(root, "Public", "Synced · Vanilla saves", "Play Vanilla");
    }

    private static void AssertReadyHome(
        Node root,
        string expectedVersion,
        string expectedSaveDetail,
        string expectedPlay
    )
    {
        var home = FindUniqueVisibleNamed<Control>(root, "HomeDestination");
        var version = FindUniqueVisibleNamed<Label>(root, "HomeVersionDetail");
        Expect(version.Text.StartsWith(expectedVersion, StringComparison.Ordinal), "Home did not show the selected version.");
        AssertVisibleLabelText(root, "HomeSaveDetail", expectedSaveDetail);
        var vanilla = FindUniqueVisibleNamed<Button>(root, "HomeVanilla");
        var modded = FindUniqueVisibleNamed<Button>(root, "HomeModded");
        Expect(vanilla.ButtonPressed != modded.ButtonPressed && modded.ButtonPressed == expectedPlay.StartsWith("Play Modded"),
            "Dashboard mode selection disagreed with Play.");

        var buttons = Descendants<Button>(home)
            .Where(button => IsLiveAndVisible(button) && button is not OptionButton)
            .ToArray();
        Expect(buttons.Count(b => b.Name.ToString().StartsWith("HomeShortcut")) == 3, "Missing dashboard shortcuts.");
        var play = FindUniqueVisibleNamed<Button>(home, "Play");
        Expect(buttons.Count(button => button.HasMeta("launcher_primary_action")) == 1
            && play.GetMeta("launcher_primary_action").AsBool(), "Play must be the only primary action.");
        Expect(RenderedButtonText(play) == expectedPlay, $"Ready Home action was '{RenderedButtonText(play)}'.");
        Expect(!play.Disabled, "Ready Home Play was disabled.");
    }

    private static void AssertPrimaryHierarchy(
        Node root,
        LauncherDestination destination,
        string expectedOverride = null
    )
    {
        var page = FindUniqueVisibleNamed<Control>(root, $"{destination}Destination");
        var buttons = Descendants<Button>(page)
            .Where(button => IsLiveAndVisible(button) && button is not OptionButton)
            .ToArray();
        var primary = buttons.Where(button =>
            button.HasMeta("launcher_primary_action")
            && button.GetMeta("launcher_primary_action").AsBool()
        ).ToArray();
        Expect(primary.Length == 1, $"{destination} did not have exactly one primary action.");

        var expected = expectedOverride ?? destination switch
        {
            LauncherDestination.Home => "Play Vanilla",
            LauncherDestination.Saves => "Sync now",
            LauncherDestination.Versions => "Check for updates",
            LauncherDestination.Mods => "Update Workshop mods",
            LauncherDestination.Help => "Safe Start",
            _ => throw new ArgumentOutOfRangeException(nameof(destination)),
        };
        Expect(
            string.Equals(
                AccessibleButtonText(primary[0]),
                expected,
                StringComparison.OrdinalIgnoreCase
            ),
            $"{destination} primary action was '{AccessibleButtonText(primary[0])}', expected '{expected}'."
        );

        var secondary = buttons.Where(button => !primary.Contains(button)).ToArray();
        Expect(
            secondary.All(button =>
                destination == LauncherDestination.Home && button.Name.ToString().StartsWith("HomeShortcut")
                    ? !button.HasMeta("launcher_primary_action") && button.CustomMinimumSize.Y <= primary[0].CustomMinimumSize.Y * 1.4f
                    : button.CustomMinimumSize.Y <= primary[0].CustomMinimumSize.Y * 0.9f
            ),
            $"{destination} secondary actions exceeded their size limit."
        );
    }

    private static void AssertDestinationContentAnchor(Node root, LauncherDestination destination)
    {
        switch (destination)
        {
            case LauncherDestination.Home:
                _ = FindUniqueVisibleNamed<Control>(root, "HomeJourney");
                break;
            case LauncherDestination.Saves:
                _ = FindUniqueVisibleNamed<Control>(root, "SaveSyncPresentation");
                break;
            case LauncherDestination.Versions:
                Expect(
                    Descendants<OptionButton>(root).Count(IsLiveAndVisible) == 1,
                    "Versions did not begin with its game-version control."
                );
                break;
            case LauncherDestination.Mods:
                _ = FindUniqueVisibleNamed<Control>(root, "ModsControls");
                break;
            case LauncherDestination.Help:
                Expect(
                    Descendants<Button>(FindUniqueVisibleNamed<Control>(root, "HelpDestination"))
                        .Any(button => IsLiveAndVisible(button)
                            && string.Equals(button.AccessibilityName, "Safe Start", StringComparison.Ordinal)),
                    "Help did not begin with Safe Start."
                );
                break;
        }
    }

    private static void AssertExceptionalBanner(
        LauncherView view,
        Node root,
        string message,
        LauncherStatusSeverity severity,
        string expectedSeverity
    )
    {
        view.SetStatus(message, severity);
        _ = FindUniqueVisibleNamed<Control>(root, "SecondaryStatusBanner");
        AssertVisibleLabelText(root, "SecondaryStatusSeverity", expectedSeverity);
        AssertVisibleLabelText(root, "SecondaryStatusMessage", message);
    }

    private static int VisibleTextOccurrences(Node root, string expected)
        => VisibleUiStrings(root).Count(text => string.Equals(text, expected, StringComparison.Ordinal));

    private static IEnumerable<string> VisibleUiStrings(Node root)
    {
        foreach (var label in Descendants<Label>(root).Where(IsLiveAndVisible))
            if (!string.IsNullOrWhiteSpace(label.Text))
                yield return label.Text;
        foreach (var richText in Descendants<RichTextLabel>(root).Where(IsLiveAndVisible))
            if (!string.IsNullOrWhiteSpace(richText.Text))
                yield return richText.Text;
        foreach (var button in Descendants<Button>(root).Where(IsLiveAndVisible))
        {
            if (!string.IsNullOrWhiteSpace(button.Text))
                yield return button.Text;
            if (!string.IsNullOrWhiteSpace(button.AccessibilityName))
                yield return button.AccessibilityName;
            if (!string.IsNullOrWhiteSpace(button.AccessibilityDescription))
                yield return button.AccessibilityDescription;
        }
    }

    private static string AccessibleButtonText(Button button)
        => string.IsNullOrWhiteSpace(button.AccessibilityName)
            ? button.Text
            : button.AccessibilityName;

    private static string RenderedButtonText(Button button)
    {
        if (!string.IsNullOrWhiteSpace(button.Text))
            return button.Text;

        var labels = Descendants<Label>(button)
            .Where(IsLiveAndVisible)
            .Select(label => label.Text)
            .Where(text => !string.IsNullOrWhiteSpace(text))
            .ToArray();
        if (labels.Length >= 2)
            return $"{labels[0]}: {labels[1]}";
        if (labels.Length == 1)
            return labels[0];
        return button.AccessibilityName ?? "";
    }

    private static void AssertModsPresentation(
        Node root,
        string expectedSummary,
        LauncherModPlayMode expectedMode,
        bool enabled,
        string expectedResult
    )
    {
        AssertVisibleLabelText(root, "ModsLaunchSummary", expectedSummary);
        Expect(VisibleTextOccurrences(root, expectedSummary) == 1, "The Mods page repeated its launch summary.");

        var vanilla = FindVisibleButton(root, "Vanilla");
        var modded = FindVisibleButton(root, "Modded");
        Expect(
            (expectedMode == LauncherModPlayMode.Vanilla
                ? vanilla.AccessibilityDescription
                : modded.AccessibilityDescription) == "Selected mode",
            "The selected mod mode was not stated by its selector."
        );
        Expect(
            (expectedMode == LauncherModPlayMode.Vanilla
                ? modded.AccessibilityDescription
                : vanilla.AccessibilityDescription) == "",
            "Both mod mode selectors appeared selected."
        );

        var list = FindUniqueVisibleNamed<Control>(root, "ModsList");
        var rows = Descendants<PanelContainer>(list)
            .Where(row => IsLiveAndVisible(row) && row.Name == "ModRow")
            .ToArray();
        Expect(rows.Length == 1, $"Expected one representative mod row; found {rows.Length}.");
        var row = rows[0];
        AssertVisibleLabelText(row, "ModName", "Import Vanilla Saves");
        AssertVisibleLabelText(row, "ModSource", "Workshop");
        AssertVisibleLabelText(row, "ModRuntimeResult", expectedResult);

        var toggles = Descendants<CheckButton>(row)
            .Where(toggle => IsLiveAndVisible(toggle) && toggle.Name == "ModEnabledToggle")
            .ToArray();
        Expect(toggles.Length == 1, "The representative mod did not expose one Enabled toggle.");
        Expect(toggles[0].Text == (enabled ? "Enabled" : "Disabled"), "The toggle label does not match the current selection.");
        Expect(toggles[0].ButtonPressed == enabled, "The Enabled toggle did not reflect persisted selection.");
    }

    private static void PressImporterToggle(Node root)
    {
        var list = FindUniqueVisibleNamed<Control>(root, "ModsList");
        var toggle = Descendants<CheckButton>(list)
            .Single(item => IsLiveAndVisible(item) && item.Name == "ModEnabledToggle");
        toggle.EmitSignal(Button.SignalName.Pressed);
    }

    private static void AssertPersistedSelection(
        LauncherModPlayMode expectedMode,
        bool importerEnabled
    )
    {
        var reloaded = LauncherModSelectionState.Load();
        var actualMode = LauncherModSelectionState.IsModdedModeFor(reloaded)
            ? LauncherModPlayMode.Modded
            : LauncherModPlayMode.Vanilla;
        var actualEnabled = reloaded.EnabledMods.TryGetValue(
            "workshop:3747503308",
            out var enabled
        ) && enabled;
        Expect(
            actualMode == expectedMode && actualEnabled == importerEnabled,
            $"Fresh mod_selection.json load was {actualMode}/{actualEnabled}; expected {expectedMode}/{importerEnabled}."
        );
    }

    private static LauncherModsPresentation CurrentModdedPresentation()
        => ModsPresentation(
            "preview-current",
            "Modded saves",
            new LauncherModPresentationItem(
                "workshop:3747503308",
                "ImportVanillaSaves",
                "Import Vanilla Saves",
                "Workshop",
                Installed: true,
                Enabled: true,
                CanChange: true,
                LastLaunchState: LauncherModLastLaunchState.LoadedLastLaunch,
                IsLastLaunchStale: false,
                Detail: "Game framework state: Loaded."
            )
        );

    private static LauncherModsPresentation DisabledModdedPresentation()
        => ImporterPresentation(
            "preview-disabled",
            enabled: false,
            LauncherModLastLaunchState.NotTestedYet,
            stale: false
        );

    private static LauncherModsPresentation LoadedWithErrorsModdedPresentation()
        => ImporterPresentation(
            "preview-loaded-with-errors",
            enabled: true,
            LauncherModLastLaunchState.LoadedWithErrors,
            stale: false,
            nativeIsRunningModded: true
        );

    private static LauncherModsPresentation FailedModdedPresentation()
        => ImporterPresentation(
            "preview-failed",
            enabled: true,
            LauncherModLastLaunchState.Failed,
            stale: false,
            nativeIsRunningModded: true
        );

    private static LauncherModsPresentation StaleModdedPresentation()
        => ImporterPresentation(
            "preview-stale",
            enabled: true,
            LauncherModLastLaunchState.LoadedLastLaunch,
            stale: true
        );

    private static LauncherModsPresentation MissingResultModdedPresentation()
        => ImporterPresentation(
            "preview-missing",
            enabled: true,
            LauncherModLastLaunchState.NotTestedYet,
            stale: false
        );

    private static LauncherModsPresentation VanillaFailedPresentation()
    {
        var failed = FailedModdedPresentation();
        return new LauncherModsPresentation(
            LauncherModPlayMode.Vanilla,
            "preview-vanilla-failed",
            "Vanilla saves",
            failed.Mods,
            failed.InstalledCount,
            failed.EnabledCount,
            hasStaleLastLaunchResult: false
        );
    }

    private static LauncherModsPresentation VanillaDisabledPresentation()
    {
        var disabled = DisabledModdedPresentation();
        return new LauncherModsPresentation(
            LauncherModPlayMode.Vanilla,
            "preview-vanilla-disabled",
            "Vanilla saves",
            disabled.Mods,
            disabled.InstalledCount,
            disabled.EnabledCount,
            hasStaleLastLaunchResult: false
        );
    }

    private static LauncherModsPresentation ImporterPresentation(
        string fingerprint,
        bool enabled,
        LauncherModLastLaunchState state,
        bool stale,
        bool? nativeIsRunningModded = null
    )
        => ModsPresentation(
            fingerprint,
            !enabled ? "Vanilla saves"
                : !stale && nativeIsRunningModded.HasValue
                    ? nativeIsRunningModded.Value ? "Modded saves" : "Vanilla saves"
                    : LauncherModsPresentationState.PendingSaveNamespaceLabel,
            new LauncherModPresentationItem(
                "workshop:3747503308",
                "ImportVanillaSaves",
                "Import Vanilla Saves",
                "Workshop",
                Installed: true,
                Enabled: enabled,
                CanChange: true,
                LastLaunchState: state,
                IsLastLaunchStale: stale,
                Detail: stale
                    ? "Last launch used a different mod selection."
                    : state switch
                    {
                        LauncherModLastLaunchState.LoadedWithErrors => "Game framework state: Loaded; fixture mod error.",
                        LauncherModLastLaunchState.Failed => "Game framework state: Failed.",
                        LauncherModLastLaunchState.Skipped => "Game framework state: Skipped.",
                        LauncherModLastLaunchState.NotRun => "Game framework state: None.",
                        LauncherModLastLaunchState.LoadedLastLaunch => "Game framework state: Loaded.",
                        _ => "No matching result from the last launch.",
                    }
            )
        );

    private static LauncherModsPresentation ModsPresentation(
        string fingerprint,
        string saveNamespace,
        params LauncherModPresentationItem[] mods
    )
    {
        var enabledCount = mods.Count(mod => mod.Enabled);
        return new LauncherModsPresentation(
            LauncherModPlayMode.Modded,
            fingerprint,
            saveNamespace,
            mods,
            mods.Count(mod => mod.Installed),
            enabledCount,
            mods.Any(mod => mod.IsLastLaunchStale)
        );
    }

    private static void Press(Node root, string text)
        => FindVisibleButton(root, text).EmitSignal(Button.SignalName.Pressed);

    private static Button FindVisibleButton(Node root, string text)
    {
        var matches = Descendants<Button>(root)
            .Where(button =>
                IsLiveAndVisible(button)
                && (string.Equals(RenderedButtonText(button), text, StringComparison.Ordinal)
                    || string.Equals(AccessibleButtonText(button), text, StringComparison.Ordinal))
            )
            .ToArray();
        Expect(
            matches.Length == 1,
            $"Expected one visible button labelled '{text}'; found {matches.Length}."
        );
        return matches[0];
    }

    private static T FindUniqueVisibleNamed<T>(Node root, string name)
        where T : CanvasItem
    {
        var matches = Descendants<T>(root)
            .Where(item =>
                IsLiveAndVisible(item)
                && string.Equals(item.Name.ToString(), name, StringComparison.Ordinal)
            )
            .ToArray();
        Expect(
            matches.Length == 1,
            $"Expected one visible node named {name}; found {matches.Length}."
        );
        return matches[0];
    }

    private static T FindUniqueNamed<T>(Node root, string name)
        where T : Node
    {
        var matches = Descendants<T>(root)
            .Where(item => string.Equals(item.Name.ToString(), name, StringComparison.Ordinal))
            .ToArray();
        Expect(matches.Length == 1, $"Expected one node named {name}; found {matches.Length}.");
        return matches[0];
    }

    private static int VisibleNamedCount<T>(Node root, string name)
        where T : CanvasItem
        => Descendants<T>(root).Count(item =>
            IsLiveAndVisible(item)
            && string.Equals(item.Name.ToString(), name, StringComparison.Ordinal)
        );

    private static void AssertVisibleLabelText(Node root, string name, string expected)
    {
        var label = FindUniqueVisibleNamed<Label>(root, name);
        Expect(
            string.Equals(label.Text, expected, StringComparison.Ordinal),
            $"Expected {name} to read '{expected}'; found '{label.Text}'."
        );
    }

    private static bool IsLiveAndVisible(CanvasItem item)
    {
        for (Node current = item; current is not null; current = current.GetParent())
        {
            if (current.IsQueuedForDeletion())
                return false;
        }
        return item.IsVisibleInTree();
    }

    private static bool IsDescendantOf(Node item, Node ancestor)
    {
        for (var current = item.GetParent(); current != null; current = current.GetParent())
            if (ReferenceEquals(current, ancestor))
                return true;
        return false;
    }

    private static IEnumerable<T> Descendants<T>(Node root) where T : Node
    {
        foreach (var child in root.GetChildren())
        {
            if (child is T match)
                yield return match;
            foreach (var descendant in Descendants<T>(child))
                yield return descendant;
        }
    }

    private static void Expect(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void WireEvents(
        LauncherView view,
        EventCounts events,
        Action<string> gameBranchChanged
    )
    {
        view.WireEvents(
            loginRequested: (_, _) => { },
            codeSubmitted: _ => { },
            downloadRequested: () => { },
            gameBranchChanged: gameBranchChanged,
            rendererModeChanged: mode => events.RendererModes.Add(mode),
            launchPressed: () => events.Launch++,
            retryPressed: () => events.Retry++,
            checkForUpdatesPressed: () => events.CheckForUpdates++,
            updateSelectedVersionPressed: () => events.UpdateSelectedVersion++,
            refreshGameVersionsPressed: () => events.RefreshVersions++,
            redownloadPressed: () => events.Redownload++,
            diagnosticsPressed: () => events.Diagnostics++,
            showLastErrorPressed: () => events.ShowLastError++,
            copyRawLogPressed: () => events.CopyRawLog++,
            safeLaunchPressed: () => events.SafeLaunch++,
            saveSyncNowPressed: () => events.SaveSyncNow++,
            savePullPressed: () => events.SaveGet++,
            savePushPressed: () => events.SaveSend++,
            workshopSyncPressed: () => events.WorkshopUpdate++,
            workshopClearPressed: () =>
                LauncherWorkshopCoordinator.ShowRemoveDownloadedModsConfirmation(
                    view,
                    () => events.WorkshopRemove++
                ),
            modsSelectionChanged: () => events.ModsSelectionChanged++,
            reportBugPressed: () => events.ReportBug++,
            checkAppUpdatesPressed: () => events.AppUpdate++
        );
        view.WorkshopBrowseRequested += events.WorkshopLinks.Add;
        view.PauseDownloadRequested += () =>
        {
            events.PauseDownload++;
            view.ShowDownloadPausePending();
        };
    }

    private sealed class EventCounts
    {
        internal int ReportBug;
        internal int AppUpdate;
        internal int Launch;
        internal int Retry;
        internal int SaveSyncNow;
        internal int SaveGet;
        internal int SaveSend;
        internal int CheckForUpdates;
        internal int RefreshVersions;
        internal int UpdateSelectedVersion;
        internal int Redownload;
        internal int PauseDownload;
        internal int SafeLaunch;
        internal int Diagnostics;
        internal int ShowLastError;
        internal int CopyRawLog;
        internal readonly List<string> RendererModes = new();
        internal int WorkshopRemove;
        internal readonly List<string> WorkshopLinks = new();
        internal int WorkshopUpdate;
        internal int ModsSelectionChanged;
    }
}
