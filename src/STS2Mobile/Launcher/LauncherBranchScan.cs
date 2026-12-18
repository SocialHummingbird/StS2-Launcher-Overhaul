#if ANDROID_NATIVE_WSS
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Branch = STS2Mobile.Launcher.LauncherBranchCatalog.BranchOption;

namespace STS2Mobile.Launcher;

internal sealed class LauncherBranchScan(Func<IReadOnlyList<Branch>> read, Action<Action> post,
    Action<IReadOnlyList<Branch>> publish)
{
    private IReadOnlyList<Branch> last;
    private long generation;

    // Called on the Godot thread. The actual identity check uses a Java
    // worker whose completion requires future frames, so never wait here.
    internal IReadOnlyList<Branch> Read(IReadOnlyList<Branch> visible)
    {
        var initial = last ?? visible;
        _ = InspectAsync(++generation, initial);
        return initial;
    }

    private async Task InspectAsync(long requested, IReadOnlyList<Branch> initial)
    {
        try
        {
            var verified = await Task.Run(read).ConfigureAwait(false);
            post(() =>
            {
                if (requested != generation) return;
                last = verified;
                // A redundant dropdown refresh would erase "Up to date".
                if (!verified.SequenceEqual(initial)) publish(verified);
            });
        }
        catch (Exception ex)
        {
            PatchHelper.Log($"[Launcher] Installed version scan failed: {ex.GetType().Name}");
        }
    }
}

internal sealed partial class LauncherVersionCoordinator
{
    private readonly LauncherBranchScan _branchScan;
    internal LauncherVersionCoordinator(LauncherModel model, LauncherView view, Action<Action> post)
        : this(model, view)
    {
        _branchScan = new LauncherBranchScan(() => LauncherBranchCatalog.ReadSelectableBranches(model.DataDir),
            post, view.SetGameBranchOptions);
    }
}
#endif
