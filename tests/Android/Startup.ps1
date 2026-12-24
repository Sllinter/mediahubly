# Test the installed Release build on a disposable Android emulator via adb.
param(
    [Parameter(Mandatory)][ValidatePattern('^emulator-\d+$')][string]$Serial,
    [string]$Adb = 'adb',
    [int]$TimeoutSeconds = 150
)
$ErrorActionPreference = 'Stop'
$pkg = 'com.mediahubly.nativeapp'
function Invoke-TestDevice {
    $lines = & $Adb -s $Serial shell $args
    if ($LASTEXITCODE -ne 0) { throw "adb failed on $Serial" }
    return ($lines -join [Environment]::NewLine).Trim()
}
if ((Invoke-TestDevice getprop ro.kernel.qemu) -ne '1') { throw 'Use a test emulator only.' }
$expected = ([xml](Get-Content "$PSScriptRoot/../../native/MediaHubly.csproj" -Raw)).Project.PropertyGroup[0].ApplicationDisplayVersion
$installed = Invoke-TestDevice dumpsys package $pkg
if ($installed -notmatch "(?m)versionName=$([Regex]::Escape($expected))\s*$") { throw "Install the $expected APK first." }
$activity = (Invoke-TestDevice cmd package resolve-activity --brief $pkg) -split '\r?\n' | Select-Object -Last 1
if (!$activity.StartsWith("$pkg/")) { throw 'Launcher activity not found.' }
Invoke-TestDevice am force-stop $pkg
Invoke-TestDevice am start -n $activity
$deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
$processId = ''
do {
    Start-Sleep -Seconds 3
    $running = ((& $Adb -s $Serial shell pidof $pkg) -join '').Trim()
    if (!$running -and !$processId) { continue }
    if (!$processId) { $processId = $running }
    if ($running -ne $processId) { throw 'App exited or restarted during startup.' }
    $crash = Invoke-TestDevice logcat -d -b crash "--pid=$processId"
    if ($crash -match 'FATAL EXCEPTION|Fatal signal|UnsatisfiedLinkError') { throw $crash }
    $stats = Invoke-TestDevice dumpsys gfxinfo $pkg
    if ($stats -match 'Total frames rendered:\s*([1-9]\d*)') {
        $frames = $Matches[1]
        Start-Sleep -Seconds 5
        $foreground = Invoke-TestDevice dumpsys activity activities
        if ($foreground -match "(?:mResumedActivity|topResumedActivity).*?$([Regex]::Escape($pkg))/" -and
            (Invoke-TestDevice pidof $pkg) -eq $processId) {
            Write-Output "PASS $expected on $Serial, PID $processId, $frames frames, foreground activity confirmed"
            exit 0
        }
    }
} while ([DateTime]::UtcNow -lt $deadline)
throw "No stable foreground activity with rendered frames after $TimeoutSeconds seconds."
