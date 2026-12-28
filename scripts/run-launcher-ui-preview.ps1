param(
    [string]$GodotPath = "",
    [ValidateSet(
        "signed-out",
        "guard",
        "download",
        "ready",
        "saved-login",
        "modded",
        "error"
    )]
    [string]$Fixture = "ready",
    [ValidateSet("home", "saves", "versions", "mods", "help")]
    [string]$Destination = "home",
    [int]$Width = 1280,
    [int]$Height = 800,
    [bool]$TouchOptimized = $true,
    [string]$OutputPath = "",
    [switch]$SkipBuild,
    [switch]$InteractionTest,
    [switch]$LayoutTest,
    [switch]$ModRuntimeTest,
    [ValidateSet("active", "vanilla", "disabled", "stage9-chain", "representative", "contracts", "fault", "native-lifecycle")]
    [string]$ModRuntimeScenario = "active",
    [string]$BaseLibRoot = "",
    [string]$AramRoot = "",
    [string]$QuickRestartRoot = "",
    [string]$AdditionalModRoot = "",
    [string]$ImportVanillaSavesRoot = "",
    [string]$BaseGamePckPath = "",
    [string]$SteamworksNetPath = "",
    [string]$GameAssemblyPath = ""
)

$ErrorActionPreference = "Stop"

$root = Resolve-Path (Join-Path $PSScriptRoot "..")
$project = Join-Path $root "tools\LauncherUiPreview"
$defaultGodot = Join-Path $root (
    "tmp\godot-4.5.1-mono\runtime\Godot_v4.5.1-stable_mono_win64\" +
    "Godot_v4.5.1-stable_mono_win64_console.exe"
)

if (-not $GodotPath) {
    $GodotPath = $defaultGodot
}
if (-not (Test-Path -LiteralPath $GodotPath -PathType Leaf)) {
    throw "Godot 4.5.1 Mono was not found: $GodotPath"
}
if ($InteractionTest -and $OutputPath) {
    throw "OutputPath cannot be used with InteractionTest."
}
if ($ModRuntimeTest -and $InteractionTest) {
    throw "ModRuntimeTest and InteractionTest must run in separate Godot processes."
}
if ($LayoutTest -and ($InteractionTest -or $ModRuntimeTest)) {
    throw "Run LayoutTest separately from the interaction and mod tests."
}

if (-not $ModRuntimeTest -and -not [string]::IsNullOrWhiteSpace($ImportVanillaSavesRoot)) {
    throw "Explicit mod roots require ModRuntimeTest."
}
if (-not $ModRuntimeTest -and -not [string]::IsNullOrWhiteSpace($BaseLibRoot)) {
    throw "Explicit mod roots require ModRuntimeTest."
}
if (-not $ModRuntimeTest -and $SteamworksNetPath) {
    throw "SteamworksNetPath is only used by ModRuntimeTest."
}
if (-not $ModRuntimeTest -and $BaseGamePckPath) {
    throw "BaseGamePckPath is only used by ModRuntimeTest."
}

$resolvedImportVanillaSavesRoot = ""
$resolvedBaseLibRoot = ""
$resolvedBaseGamePckPath = ""
$resolvedSteamworksNetPath = ""
$resolvedManagedRuntimeDirectory = ""
$runtimeDataDir = ""
if ($ModRuntimeTest) {
    if ($ModRuntimeScenario -notin @("contracts", "fault", "native-lifecycle") -and [string]::IsNullOrWhiteSpace($ImportVanillaSavesRoot)) {
        throw "ModRuntimeTest requires an explicit ImportVanillaSavesRoot path."
    }
    if ([string]::IsNullOrWhiteSpace($SteamworksNetPath) -or
        -not (Test-Path -LiteralPath $SteamworksNetPath -PathType Leaf)) {
        throw "ModRuntimeTest requires an explicit SteamworksNetPath file."
    }
    if ([string]::IsNullOrWhiteSpace($BaseGamePckPath) -or
        -not (Test-Path -LiteralPath $BaseGamePckPath -PathType Leaf)) {
        throw "ModRuntimeTest requires an explicit BaseGamePckPath file."
    }

    if ($ImportVanillaSavesRoot -and -not (Test-Path -LiteralPath $ImportVanillaSavesRoot -PathType Container)) {
        throw "Explicit ImportVanillaSaves root was not found: $ImportVanillaSavesRoot"
    }
    if ($ModRuntimeScenario -in @("stage9-chain", "representative")) {
        if ([string]::IsNullOrWhiteSpace($BaseLibRoot) -or
            -not (Test-Path -LiteralPath $BaseLibRoot -PathType Container)) {
            throw "The stage9-chain runtime test requires an explicit BaseLibRoot directory."
        }
        $resolvedBaseLibRoot = (Resolve-Path -LiteralPath $BaseLibRoot).Path
    }
    elseif (-not [string]::IsNullOrWhiteSpace($BaseLibRoot)) {
        throw "BaseLibRoot is only used by the stage9-chain runtime scenario."
    }

    $resolvedImportVanillaSavesRoot = if ($ImportVanillaSavesRoot) { (Resolve-Path -LiteralPath $ImportVanillaSavesRoot).Path } else { "" }
    $resolvedBaseGamePckPath = (Resolve-Path -LiteralPath $BaseGamePckPath).Path
    $resolvedSteamworksNetPath = (Resolve-Path -LiteralPath $SteamworksNetPath).Path
    $managedRuntimeDirectory = Split-Path -Parent $resolvedSteamworksNetPath
    if (-not (Test-Path -LiteralPath $managedRuntimeDirectory -PathType Container)) {
        throw "The managed-runtime directory containing Steamworks.NET.dll was not found."
    }
    $resolvedManagedRuntimeDirectory = (Resolve-Path -LiteralPath $managedRuntimeDirectory).Path
    $runtimeDataDir = Join-Path (
        [System.IO.Path]::GetTempPath()
    ) ("sts2-launcher-mod-runtime-" + [Guid]::NewGuid().ToString("N"))
}
elseif ($InteractionTest -or $LayoutTest) {
    $runtimeDataDir = Join-Path (
        [System.IO.Path]::GetTempPath()
    ) ("sts2-launcher-ui-interaction-" + [Guid]::NewGuid().ToString("N"))
}

$resolvedOutput = ""
if ($LayoutTest) {
    if (-not $OutputPath) { $OutputPath = Join-Path $root 'artifacts/ui-preview/layout' }
    $resolvedOutput = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
    if (Test-Path -LiteralPath $resolvedOutput -PathType Leaf) {
        throw "LayoutTest needs an output directory."
    }
}
elseif (-not $InteractionTest -and -not $ModRuntimeTest) {
    if (-not $OutputPath) {
        $OutputPath = Join-Path $root (
            "artifacts\ui-preview\$Fixture-$Destination-$($Width)x$($Height).png"
        )
    }
    $resolvedOutput = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath(
        $OutputPath
    )
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $resolvedOutput) | Out-Null
}

if (-not $SkipBuild) {
    if ($ModRuntimeTest -and $ModRuntimeScenario -in @("contracts", "fault", "native-lifecycle")) {
        dotnet build (Join-Path $root 'tools/ModFrameworkFixtures/Entry/Entry.csproj') -c Release
        if ($LASTEXITCODE) { throw 'Entry mod fixture build failed.' }
        dotnet build (Join-Path $root 'tools/ModFrameworkFixtures/Secondary/Secondary.csproj') -c Release
        if ($LASTEXITCODE) { throw 'Secondary Godot script fixture build failed.' }
    }
    dotnet build (Join-Path $project "LauncherUiPreview.csproj") -c Debug
    if ($LASTEXITCODE -ne 0) {
        throw "Launcher UI preview build failed"
    }
}

if (-not $GameAssemblyPath) {
    $GameAssemblyPath = Join-Path $root 'upstream/godot-export/.godot/mono/publish/arm64/sts2.dll'
}
$GameAssemblyPath = (Resolve-Path -LiteralPath $GameAssemblyPath).Path
$previewGameAssembly = Join-Path $project '.godot/mono/temp/bin/Debug/sts2.dll'
if (-not (Test-Path -LiteralPath $previewGameAssembly)) { throw 'Build the preview before selecting its game assembly.' }
Copy-Item -LiteralPath $GameAssemblyPath -Destination $previewGameAssembly -Force

$touch = if ($TouchOptimized) { "true" } else { "false" }
$interaction = if ($InteractionTest) { "true" } else { "false" }
$runtime = if ($ModRuntimeTest) { "true" } else { "false" }
$godotArguments = @()
if (-not $LayoutTest) {
    $godotArguments += "--quiet"
}
if ($ModRuntimeTest) {
    $godotArguments += "--headless"
}
$godotArguments += @(
    "--path",
    $project,
    "--",
    "--fixture=$Fixture",
    "--destination=$Destination",
    "--width=$Width",
    "--height=$Height",
    "--touch=$touch",
    "--interaction-test=$interaction",
    "--layout-test=$($LayoutTest.IsPresent)",
    "--mod-runtime-test=$runtime",
    "--mod-runtime-scenario=$ModRuntimeScenario",
    "--runtime-data-dir=$runtimeDataDir",
    "--base-lib-root=$resolvedBaseLibRoot",
    "--aram-root=$AramRoot",
    "--quick-restart-root=$QuickRestartRoot",
    "--additional-mod-root=$AdditionalModRoot",
    "--import-vanilla-saves-root=$resolvedImportVanillaSavesRoot",
    "--base-game-pck-path=$resolvedBaseGamePckPath",
    "--managed-runtime-directory=$resolvedManagedRuntimeDirectory",
    "--steamworks-net-path=$resolvedSteamworksNetPath",
    "--game-assembly-path=$GameAssemblyPath",
    "--output=$resolvedOutput"
)

$modRuntimeOriginalAppData = [System.Environment]::GetEnvironmentVariable(
    "APPDATA",
    [System.EnvironmentVariableTarget]::Process
)
$modRuntimeAppDataOverridden = $false
$originalPreviewDataDir = [System.Environment]::GetEnvironmentVariable(
    "STS2_LAUNCHER_PREVIEW_DATA_DIR",
    [System.EnvironmentVariableTarget]::Process
)
$previewDataDirOverridden = $false
try {
    if ($runtimeDataDir) {
        New-Item -ItemType Directory -Path $runtimeDataDir | Out-Null
    }
    if ($ModRuntimeTest) {
        [System.Environment]::SetEnvironmentVariable(
            "APPDATA",
            $runtimeDataDir,
            [System.EnvironmentVariableTarget]::Process
        )
        $modRuntimeAppDataOverridden = $true
    }
    if ($InteractionTest -or $LayoutTest) {
        [System.Environment]::SetEnvironmentVariable(
            "STS2_LAUNCHER_PREVIEW_DATA_DIR",
            $runtimeDataDir,
            [System.EnvironmentVariableTarget]::Process
        )
        $previewDataDirOverridden = $true
    }
    & $GodotPath @godotArguments
    if ($LASTEXITCODE -ne 0) {
        throw "Launcher UI preview process failed"
    }
    if ($LayoutTest) {
        # Only a fresh result in this run's temporary directory proves completion.
        $layoutResultPath = Join-Path $runtimeDataDir 'layout-result.json'
        if (-not (Test-Path -LiteralPath $layoutResultPath -PathType Leaf)) {
            throw "Godot exited before the layout checks completed."
        }
        $layout = Get-Content -LiteralPath $layoutResultPath -Raw | ConvertFrom-Json
        if ($layout.profiles -lt 1 -or $layout.screenshots -lt $layout.profiles) {
            throw "The launcher layout preview returned incomplete results."
        }
    }
    if ($ModRuntimeTest) {
        $resultPath = Join-Path $runtimeDataDir 'framework-result.json'
        if (-not (Test-Path -LiteralPath $resultPath)) { throw 'The process exited before completing its native framework assertions.' }
        $result = Get-Content -LiteralPath $resultPath -Raw | ConvertFrom-Json
        if ($result.passed -ne $true -or $result.gameAssemblySha256 -ne (Get-FileHash -LiteralPath $GameAssemblyPath -Algorithm SHA256).Hash) {
            throw 'Native framework evidence does not match the selected game assembly.'
        }
        Write-Host "Native framework assertions passed: scenario=$($result.scenario), shape=$($result.shape), manifests=$($result.nativeManifestReads), mods=$($result.discovered)"
    }
}
finally {
    if ($modRuntimeAppDataOverridden) {
        [System.Environment]::SetEnvironmentVariable(
            "APPDATA",
            $modRuntimeOriginalAppData,
            [System.EnvironmentVariableTarget]::Process
        )
    }
    if ($previewDataDirOverridden) {
        [System.Environment]::SetEnvironmentVariable(
            "STS2_LAUNCHER_PREVIEW_DATA_DIR",
            $originalPreviewDataDir,
            [System.EnvironmentVariableTarget]::Process
        )
    }
    if ($runtimeDataDir) {
        $resolvedRuntimeDataDir = [System.IO.Path]::GetFullPath($runtimeDataDir)
        $resolvedTempRoot = [System.IO.Path]::GetFullPath(
            [System.IO.Path]::GetTempPath()
        ).TrimEnd([System.IO.Path]::DirectorySeparatorChar) + [System.IO.Path]::DirectorySeparatorChar
        $isModRuntimeDir = $resolvedRuntimeDataDir.StartsWith(
            $resolvedTempRoot + "sts2-launcher-mod-runtime-",
            [System.StringComparison]::OrdinalIgnoreCase
        )
        $isInteractionDir = $resolvedRuntimeDataDir.StartsWith(
            $resolvedTempRoot + "sts2-launcher-ui-interaction-",
            [System.StringComparison]::OrdinalIgnoreCase
        )
        if (-not $isModRuntimeDir -and -not $isInteractionDir) {
            throw "Refusing to remove unexpected runtime data directory: $resolvedRuntimeDataDir"
        }

        if (Test-Path -LiteralPath $resolvedRuntimeDataDir -PathType Container) {
            Remove-Item -LiteralPath $resolvedRuntimeDataDir -Recurse -Force
        }
    }

}

if ($LayoutTest) {
    Write-Host "Launcher layout checks passed on $($layout.profiles) profiles. Saved $($layout.screenshots) screenshots in $resolvedOutput"
    return
}

if ($InteractionTest) {
    Write-Host "Launcher UI interaction test passed."
    return
}

if ($ModRuntimeTest) {
    Write-Host "Desktop mod runtime fixture passed ($ModRuntimeScenario); Android activation and in-game effects remain unproven."
    return
}

if (-not (Test-Path -LiteralPath $resolvedOutput -PathType Leaf)) {
    throw "Launcher UI preview did not create a screenshot: $resolvedOutput"
}

Write-Host "Launcher UI preview: $resolvedOutput"
