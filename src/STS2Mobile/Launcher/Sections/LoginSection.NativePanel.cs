using System;
using STS2Mobile.Patches;

namespace STS2Mobile.Launcher.Sections;

internal sealed partial class LoginSection
{
    private void OnNativeLoginPressed()
    {
        if (!OperatingSystem.IsAndroid())
            return;

        OpenNativeCredentialPanel();
    }

    private void OpenNativeCredentialPanel()
    {
        try
        {
            _nativeLoginButton.Disabled = true;
            AndroidGodotAppBridge.ShowSteamLoginCredentialPanel();
            _nativeCredentialPollTimer.Start();
        }
        catch (Exception ex)
        {
            _nativeLoginButton.Disabled = false;
            PatchHelper.Log($"[Launcher] Could not open native Steam login panel: {ex.Message}");
            StatusRequested?.Invoke(
                "Steam sign-in panel could not open. Use Retry and try again.",
                LauncherStatusSeverity.Error
            );
        }
    }

    private void PollNativeCredentialResult()
    {
        try
        {
            var state = AndroidGodotAppBridge.PollSteamLoginCredentialResult(out var username, out var password);
            if (state == AndroidGodotAppBridge.LoginPoll.Waiting)
                return;
            if (state != AndroidGodotAppBridge.LoginPoll.Submitted)
            {
                StopNativeCredentialPolling(hidePanel: true);
                if (state == AndroidGodotAppBridge.LoginPoll.Expired)
                    StatusRequested?.Invoke("Sign-in expired after submission. Please try again.", LauncherStatusSeverity.Warning);
                return;
            }

            StopNativeCredentialPolling(hidePanel: true);
            _nativeLoginButton.Disabled = true;
            StatusRequested?.Invoke("Signing in to Steam...", LauncherStatusSeverity.Working);
            LoginRequested?.Invoke(username, password);
        }
        catch (Exception ex)
        {
            StopNativeCredentialPolling(hidePanel: true);
            _nativeLoginButton.Disabled = false;
            PatchHelper.Log($"[Launcher] Native Steam login panel result failed: {ex.Message}");
            StatusRequested?.Invoke(
                "Steam sign-in could not start. Try signing in again.",
                LauncherStatusSeverity.Error
            );
        }
    }

    private void StopNativeCredentialPolling(bool hidePanel)
    {
        _nativeCredentialPollTimer.Stop();
        _nativeLoginButton.Disabled = _loginButton.Disabled || !OperatingSystem.IsAndroid();
        if (hidePanel && OperatingSystem.IsAndroid())
        {
            try
            {
                AndroidGodotAppBridge.HideSteamLoginCredentialPanel();
            }
            catch (Exception ex)
            {
                PatchHelper.Log($"[Launcher] Could not hide native Steam login panel: {ex.Message}");
            }
        }
    }
}
