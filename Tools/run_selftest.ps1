# Rebuilds the night-slice scene and the Windows player, then runs the game's own self-test.
#
#   powershell -File Tools\run_selftest.ps1                 # scene + player + self-test
#   powershell -File Tools\run_selftest.ps1 -SkipScene      # player + self-test only
#   powershell -File Tools\run_selftest.ps1 -TestOnly       # self-test on the existing build
#
# The test window is moved off-screen and the game ignores keyboard and mouse while it runs,
# so it does not interfere with whoever is using the PC. Results and screenshots land in
# Temp\SelfTest\ (autotest.txt lists every PASS / FAIL line).
param(
    [switch]$SkipScene,
    [switch]$TestOnly,
    [string]$Unity = "C:\Program Files\Unity 6000.5.7f1\Editor\Unity.exe",
    [int]$TimeoutSec = 1200
)

$proj = Split-Path -Parent $PSScriptRoot
$out = Join-Path $proj "Temp\SelfTest"
New-Item -ItemType Directory -Force $out | Out-Null

function Invoke-UnityMethod([string]$method, [string]$log) {
    if (Test-Path $log) { Remove-Item $log -Confirm:$false }
    # Wait for Unity itself only; Start-Process -Wait would also wait for its helper processes.
    $p = Start-Process -FilePath $Unity -ArgumentList "-batchmode", "-projectPath", "`"$proj`"", "-executeMethod", $method, "-ckOut", "`"$out`"", "-logFile", "`"$log`"", "-quit" -PassThru
    if (-not $p.WaitForExit($TimeoutSec * 1000)) { $p.Kill(); throw "$method timed out" }
    if ($p.ExitCode -ne 0) {
        Select-String -Path $log -Pattern "error CS|Exception" | Select-Object -First 20 | ForEach-Object { $_.Line }
        throw "$method failed with exit code $($p.ExitCode)"
    }
    "$method ok"
}

if (-not $TestOnly) {
    if (-not $SkipScene) { Invoke-UnityMethod "CheckoutDay6.Editor.NightSliceBuilder.BuildBatch" (Join-Path $out "scene.log") }
    Invoke-UnityMethod "CheckoutDay6.Editor.NightSliceBuilder.BuildPlayerBatch" (Join-Path $out "player_build.log")
}

Add-Type -Namespace Native -Name Win -MemberDefinition @"
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
"@

Get-ChildItem $out -Include *.png, autotest.txt -Recurse | Remove-Item -Confirm:$false
$exe = Join-Path $proj "Builds\NightSlice\CheckoutDay6.exe"
$before = [Native.Win]::GetForegroundWindow()
$p = Start-Process -FilePath $exe -ArgumentList "-screen-fullscreen", "0", "-screen-width", "1600", "-screen-height", "900", "-logFile", "`"$out\player.log`"", "-ckAutoTest", "`"$out`"" -PassThru
for ($i = 0; $i -lt 100 -and -not $p.HasExited; $i++) {
    Start-Sleep -Milliseconds 100
    $p.Refresh()
    if ($p.MainWindowHandle -ne [IntPtr]::Zero) {
        # Bottom of the z-order, off-screen, same size, not activated.
        [void][Native.Win]::SetWindowPos($p.MainWindowHandle, [IntPtr]1, -4000, -4000, 0, 0, 0x0011)
        if ($before -ne [IntPtr]::Zero) { [void][Native.Win]::SetForegroundWindow($before) }
        break
    }
}
if (-not $p.WaitForExit($TimeoutSec * 1000)) { $p.Kill(); "TIMEOUT: the self-test did not finish" }
Get-Content (Join-Path $out "autotest.txt") -Encoding utf8
exit $p.ExitCode
