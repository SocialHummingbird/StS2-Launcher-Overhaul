using System;
using STS2Mobile.Launcher;

namespace STS2Mobile.GameIdentityTests;

internal static partial class Program
{
    private static void RestartRequestValidation()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var json = $$"""{"version":1,"attemptId":"attempt-a","branch":"public","safe":true,"gameIdentityId":"game-a","runtimePackId":"pack-a","generation":"generation-a","createdAtUnixMs":{{now}},"state":"claimed"}""";
        var request = LauncherRestartRequest.ParseRestored(json, now);
        Equal("attempt-a", request.AttemptId, "A restored launch must keep its attempt ID.");
        True(request.Safe && !request.Legacy, "A restored Safe Start must retain its mode.");
        foreach (var invalid in new[] { "{}", json.Replace("claimed", "consumed"), json.Replace("\"version\":1", "\"version\":2"), json.Replace("game-a", "") })
            Throws<InvalidOperationException>(() => LauncherRestartRequest.ParseRestored(invalid, now));
        Throws<InvalidOperationException>(() => LauncherRestartRequest.ParseRestored(json, now + 86_400_001));
    }
}
