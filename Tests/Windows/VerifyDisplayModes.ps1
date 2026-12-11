# Run from an interactive Windows desktop against a built copy of the game.
# Example: pwsh -File Tests/Windows/VerifyDisplayModes.ps1 -Executable "Builds/Beyond the Last Chart-Windows-x64/Beyond the Last Chart.exe"
param(
    [Parameter(Mandatory)]
    [string]$Executable,
    [string]$PreferenceKey = 'HKCU:/Software/DefaultCompany/My project B'
)

$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path -LiteralPath $Executable).ProviderPath
$root = Split-Path -Parent $exe
$processName = [IO.Path]::GetFileNameWithoutExtension($exe)
if (Get-Process -Name $processName -ErrorAction SilentlyContinue) {
    throw 'Close the existing game instance before running the display test.'
}
$evidence = Join-Path $root ("DisplayValidation-" + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Path $evidence | Out-Null

if (-not ('ChartWindow' -as [type])) {
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class ChartWindow {
 [StructLayout(LayoutKind.Sequential)] public struct Rect { public int L,T,R,B; }
 [StructLayout(LayoutKind.Sequential)] public struct Point { public int X,Y; }
 [StructLayout(LayoutKind.Sequential)] public struct Info { public int Size; public Rect Monitor,Work; public uint Flags; }
 [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h,out Rect r);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Rect r);
 [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h,ref Point p);
 [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h,int i);
 [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h,int flags);
 [DllImport("user32.dll")] public static extern bool GetMonitorInfo(IntPtr h,ref Info i);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);
 [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
 [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint id,uint target,bool attach);
 [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
 [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h,int cmd);
 [DllImport("user32.dll")] public static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
 [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] public static extern void mouse_event(uint f,uint x,uint y,uint data,UIntPtr extra);
}
'@
}
[void][ChartWindow]::SetProcessDPIAware()
Add-Type -AssemblyName System.Drawing
$prefPath = $PreferenceKey
$prefPattern = '^(Screenmanager|BeyondTheLastChart\.Options\.)'
function Prefs {
    if (!(Test-Path -LiteralPath $prefPath)) { return }
    $key = Get-Item -LiteralPath $prefPath
    $key.GetValueNames() | Where-Object { $_ -match $prefPattern } | ForEach-Object {
        [pscustomobject]@{ Name = $_; Kind = $key.GetValueKind($_).ToString(); Value = $key.GetValue($_) }
    }
}
function RestorePrefs($previous) {
    foreach ($pref in @(Prefs)) {
        if ($pref.Name -notin $previous.Name) { Remove-ItemProperty -LiteralPath $prefPath -Name $pref.Name }
    }
    foreach ($pref in $previous) {
        New-ItemProperty -LiteralPath $prefPath -Name $pref.Name -PropertyType $pref.Kind -Value $pref.Value -Force | Out-Null
    }
    if (Compare-Object @($previous | ForEach-Object { "$($_.Name)=$($_.Value)" }) @(Prefs | ForEach-Object { "$($_.Name)=$($_.Value)" })) {
        throw 'Preferences did not restore to baseline.'
    }
}
function Player {
    $script:currentPlayer.Refresh()
    if ($script:currentPlayer.HasExited) { throw 'The game exited unexpectedly.' }
    return $script:currentPlayer
}
function Launch([string]$run) {
    if (Get-Process -Name $processName -ErrorAction SilentlyContinue) { throw 'A Chart player is already running.' }
    $log = Join-Path $evidence "Player-$run.log"
    $proc = Start-Process -FilePath $exe -WorkingDirectory $root -ArgumentList ('-logFile "' + $log + '"') -PassThru
    $script:currentPlayer = $proc
    for ($i = 0; $i -lt 42; $i++) {
        Start-Sleep -Milliseconds 350
        $proc.Refresh()
        if ($proc.HasExited) { throw "Player exited early. See $log." }
        if ($proc.MainWindowHandle -ne [IntPtr]::Zero) { break }
    }
    WaitMenu
}
function Window {
    $proc = Player
    $h = $proc.MainWindowHandle
    if ($h -eq [IntPtr]::Zero) { throw 'Unity player window was not found.' }
    $r = [ChartWindow+Rect]::new()
    $f = [ChartWindow+Rect]::new()
    $p = [ChartWindow+Point]::new()
    $m = [ChartWindow+Info]::new()
    $m.Size = [Runtime.InteropServices.Marshal]::SizeOf([type][ChartWindow+Info])
    if (!([ChartWindow]::GetClientRect($h,[ref]$r) -and [ChartWindow]::GetWindowRect($h,[ref]$f) -and
        [ChartWindow]::ClientToScreen($h,[ref]$p) -and [ChartWindow]::GetMonitorInfo([ChartWindow]::MonitorFromWindow($h,2),[ref]$m))) {
        throw 'Could not read game window.'
    }
    $caption = ([ChartWindow]::GetWindowLong($h,-16) -band 0x00C00000) -eq 0x00C00000
    $mw = $m.Monitor.R - $m.Monitor.L
    $mh = $m.Monitor.B - $m.Monitor.T
    $fills = $p.X -eq $m.Monitor.L -and $p.Y -eq $m.Monitor.T -and $r.R -eq $mw -and $r.B -eq $mh
    $mode = if ($caption -and !$fills) { 'Windowed' } elseif (!$caption -and $fills) { 'Fullscreen' } else { 'Other' }
    [pscustomobject]@{ Pid=$proc.Id; Handle=$h; X=$p.X; Y=$p.Y; W=$r.R; H=$r.B; Frame=$f; Monitor=$m.Monitor;
        Caption=$caption; MonitorWidth=$mw; MonitorHeight=$mh; Mode=$mode }
}
function Focus($w) {
    if ([ChartWindow]::GetForegroundWindow() -ne $w.Handle) {
        [void][ChartWindow]::SetForegroundWindow($w.Handle)
        if ([ChartWindow]::GetForegroundWindow() -ne $w.Handle) {
            [void](New-Object -ComObject WScript.Shell).AppActivate($w.Pid)
            Start-Sleep -Milliseconds 300
        }
    }
    if ([ChartWindow]::GetForegroundWindow() -ne $w.Handle) {
        [ChartWindow]::keybd_event(18,0,0,[UIntPtr]::Zero)
        [ChartWindow]::keybd_event(18,0,2,[UIntPtr]::Zero)
        $foreground = [ChartWindow]::GetForegroundWindow()
        $focusPid = [uint32]0
        $focusThread = [ChartWindow]::GetWindowThreadProcessId($foreground,[ref]$focusPid)
        $here = [ChartWindow]::GetCurrentThreadId()
        $attached = $focusThread -ne 0 -and $focusThread -ne $here -and [ChartWindow]::AttachThreadInput($here,$focusThread,$true)
        try {
            [void][ChartWindow]::ShowWindowAsync($w.Handle,5)
            [void][ChartWindow]::BringWindowToTop($w.Handle)
            [void][ChartWindow]::SetForegroundWindow($w.Handle)
        } finally { if($attached){ [void][ChartWindow]::AttachThreadInput($here,$focusThread,$false) } }
        Start-Sleep -Milliseconds 500
    }
    $owner = [uint32]0
    [void][ChartWindow]::GetWindowThreadProcessId([ChartWindow]::GetForegroundWindow(),[ref]$owner)
    if ($owner -ne $w.Pid) { throw "Game did not have foreground focus. Foreground PID: $owner." }
}
function Click([double]$x, [double]$y) {
    $w = Window
    Focus $w
    $scale = [Math]::Min($w.W/1920.0,$w.H/1080.0)
    [void][ChartWindow]::SetCursorPos([int][Math]::Round($w.X + $w.W/2.0 + $x*$scale),[int][Math]::Round($w.Y + $w.H/2.0 - $y*$scale))
    Start-Sleep -Milliseconds 120
    [ChartWindow]::mouse_event(2,0,0,0,[UIntPtr]::Zero)
    Start-Sleep -Milliseconds 90
    [ChartWindow]::mouse_event(4,0,0,0,[UIntPtr]::Zero)
    Start-Sleep -Milliseconds 350
}
function Capture([string]$name,[switch]$Frame) {
    $w = Window
    Focus $w
    $x=$w.X; $y=$w.Y; $width=$w.W; $height=$w.H
    if ($Frame) {
        $x=[Math]::Max($w.Frame.L,$w.Monitor.L)
        $y=[Math]::Max($w.Frame.T,$w.Monitor.T)
        $width=[Math]::Min($w.Frame.R,$w.Monitor.R)-$x
        $height=[Math]::Min($w.Frame.B,$w.Monitor.B)-$y
    }
    $image=[System.Drawing.Bitmap]::new($width,$height)
    $g=[System.Drawing.Graphics]::FromImage($image)
    try {
        $g.CopyFromScreen($x,$y,0,0,$image.Size)
        $image.Save((Join-Path $evidence ($name+'.png')),[System.Drawing.Imaging.ImageFormat]::Png)
    } finally { $g.Dispose(); $image.Dispose() }
}
function Record([string]$stage,[string]$expected='') {
    $w = Window
    $pref = @(Prefs | Where-Object Name -Match '^BeyondTheLastChart\.Options\.Fullscreen')
    $value = if ($pref.Count) { $pref[0].Value } else { 'unset' }
    "$stage | PID $($w.Pid) | $($w.Mode) | client $($w.W)x$($w.H) at $($w.X),$($w.Y) | monitor $($w.MonitorWidth)x$($w.MonitorHeight) | caption $($w.Caption) | saved Fullscreen = $value" |
        Tee-Object -FilePath (Join-Path $evidence 'ModeTrace.txt') -Append
    if ($expected -and ($w.Mode -ne $expected -or $value -ne [int]($expected -eq 'Fullscreen'))) { throw "Expected applied/saved $expected at $stage." }
}
function WaitExit($proc) {
    if (!$proc.WaitForExit(9000)) { throw 'The player did not close through Exit Game.' }
    if ($null -ne $proc.ExitCode -and $proc.ExitCode -ne 0) { throw "Unexpected player exit code $($proc.ExitCode)." }
    "Exited PID $($proc.Id)" | Tee-Object -FilePath (Join-Path $evidence 'ModeTrace.txt') -Append
}

function Pixel($w,[double]$canvasX,[double]$canvasY) {
    $scale = [Math]::Min($w.W/1920.0,$w.H/1080.0)
    $x = [int][Math]::Round($w.X + $w.W/2.0 + $canvasX*$scale)
    $y = [int][Math]::Round($w.Y + $w.H/2.0 - $canvasY*$scale)
    $sample = [System.Drawing.Bitmap]::new(1,1)
    $g = [System.Drawing.Graphics]::FromImage($sample)
    try { $g.CopyFromScreen($x,$y,0,0,$sample.Size); $sample.GetPixel(0,0) }
    finally { $g.Dispose(); $sample.Dispose() }
}
function WaitMenu {
    foreach ($attempt in 1..70) {
        $w = Window
        Focus $w
        $gold = Pixel $w -800 59
        $teal = Pixel $w -800 -149
        if ($gold.R -gt 210 -and $gold.G -gt 150 -and $gold.B -lt 190 -and
            $teal.R -lt 64 -and $teal.G -gt 38 -and $teal.G -lt 94 -and $teal.B -gt 39 -and $teal.B -lt 117) {
            return
        }
        Start-Sleep -Milliseconds 400
    }
    throw 'The live Main Menu did not finish drawing before the input test.'
}
function OpenOptions([string]$screenshot) {
    WaitMenu
    Click -630 -160
    $w = Window
    $panel = Pixel $w -330 205
    if ($panel.R -gt 75 -or $panel.G -gt 65 -or $panel.B -gt 65) { throw 'The Options overlay did not open.' }
    if ($screenshot) { Capture $screenshot -Frame }
}
function CheckFit {
    $w = Window
    if ($w.Frame.L -lt $w.Monitor.L -or $w.Frame.T -lt $w.Monitor.T -or
        $w.Frame.R -gt $w.Monitor.R -or $w.Frame.B -gt $w.Monitor.B) { throw 'A portion of the window is off-screen.' }
    "Window frame $($w.Frame.R-$w.Frame.L)x$($w.Frame.B-$w.Frame.T) fits within the monitor." |
        Tee-Object -FilePath (Join-Path $evidence 'ModeTrace.txt') -Append
}

$previousPrefs = @(Prefs)
$script:currentPlayer = $null
try {
    Launch 'initial'
    Record 'Initial player startup'

    OpenOptions '01-Initial-Options'
    if ((Window).Mode -eq 'Fullscreen') { Click 105 -46 }
    Click 123 -181
    WaitMenu
    Record 'Apply Windowed' 'Windowed'
    CheckFit

    OpenOptions '02-Windowed-Options'
    Click 105 -46
    Click 123 -181
    WaitMenu
    Record 'Switch Windowed to Fullscreen with Apply' 'Fullscreen'
    $started = Player
    Click -630 -241
    WaitExit $started

    Launch 'fullscreen-restart'
    Record 'New PID remembers Fullscreen' 'Fullscreen'
    OpenOptions '03-Fullscreen-After-Relaunch'
    Click 105 -46
    Click 123 -181
    WaitMenu
    Record 'Switch Fullscreen to Windowed with Apply' 'Windowed'
    CheckFit
    $started = Player
    Click -630 -241
    WaitExit $started

    Launch 'windowed-restart'
    Record 'New PID remembers Windowed' 'Windowed'
    CheckFit
    OpenOptions '04-Windowed-After-Relaunch'
    Click -123 -181
    $started = Player
    Click -630 -241
    WaitExit $started
}
finally {
    if ($null -ne $script:currentPlayer -and !$script:currentPlayer.HasExited) {
        [void]$script:currentPlayer.CloseMainWindow()
        if (!$script:currentPlayer.WaitForExit(5000)) {
            $script:currentPlayer.Kill()
            $script:currentPlayer.WaitForExit()
        }
    }
    RestorePrefs $previousPrefs
}
'PASSED: both modes applied and persisted across a fresh process. Pre-test preferences restored.' |
    Tee-Object -FilePath (Join-Path $evidence 'ModeTrace.txt') -Append
