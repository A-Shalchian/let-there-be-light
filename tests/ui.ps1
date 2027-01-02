param([string]$Exe = "$PSScriptRoot\..\build\LetThereBeLight.exe", [string]$Out = "$PSScriptRoot\..\build")
$ErrorActionPreference = 'Stop'
$script:bad = 0
function Test-Value($what, $got, $want) { if ("$got" -ne "$want") { $script:bad++ }; "$(if ("$got" -eq "$want") { 'PASS' } else { 'FAIL' }) $what got $got want $want" }
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System; using System.Drawing; using System.Runtime.InteropServices; using System.Text; using System.Collections.Generic;
public static class W {
  [StructLayout(LayoutKind.Sequential)] public struct R { public int L,T,Rt,B; }
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] public struct PM { public IntPtr h; [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] public string d; }
  delegate bool E(IntPtr h, IntPtr l); delegate bool P(IntPtr h, IntPtr dc, ref R r, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(E e, IntPtr l);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr c);
  [DllImport("user32.dll")] public static extern int GetGuiResources(IntPtr p, int k);
  [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr a, IntPtr b, P p, IntPtr l);
  [DllImport("dxva2.dll")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr h, uint n, [Out] PM[] a);
  [DllImport("dxva2.dll")] static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr h, byte c, IntPtr t, out uint cur, out uint max);
  [DllImport("dxva2.dll")] static extern bool SetVCPFeature(IntPtr h, byte c, uint v);
  [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(uint n, PM[] a);
  public static IntPtr Find(int pid, string title) { IntPtr f = IntPtr.Zero; EnumWindows(delegate(IntPtr h, IntPtr l) { uint p; GetWindowThreadProcessId(h, out p); var s = new StringBuilder(99); GetWindowText(h, s, 99); if (p == pid && s.ToString() == title) f = h; return true; }, IntPtr.Zero); return f; }
  [StructLayout(LayoutKind.Sequential)] public struct PT { public int X, Y; }
  [DllImport("user32.dll")] static extern IntPtr ChildWindowFromPointEx(IntPtr h, PT p, uint f);
  [DllImport("user32.dll")] static extern int MapWindowPoints(IntPtr a, IntPtr b, ref PT p, uint n);
  [DllImport("user32.dll")] static extern void keybd_event(byte k, byte s, uint f, IntPtr x);
  public static int External() { int v = -1; foreach (int e in Externals(null)) if (e >= 0) v = e; return v; }
  public static int[] Externals(int[] set) { var all = new List<int>(); EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr h, IntPtr dc, ref R r, IntPtr l) { var a = new PM[1]; uint c, m; int v = -1, i = all.Count; if (GetPhysicalMonitorsFromHMONITOR(h, 1, a)) { if (set != null && i < set.Length && set[i] >= 0) { SetVCPFeature(a[0].h, 0x10, (uint)set[i]); System.Threading.Thread.Sleep(200); } for (int t = 0; t < 4 && v < 0; t++) { if (t > 0) System.Threading.Thread.Sleep(60); if (GetVCPFeatureAndVCPFeatureReply(a[0].h, 0x10, IntPtr.Zero, out c, out m)) v = (int)c; } DestroyPhysicalMonitors(1, a); } all.Add(v); return true; }, IntPtr.Zero); return all.ToArray(); }
  static IntPtr At(IntPtr h, ref PT p) { for (;;) { IntPtr c = ChildWindowFromPointEx(h, p, 1); if (c == IntPtr.Zero || c == h) return h; MapWindowPoints(h, c, ref p, 1); h = c; } }
  public static void Click(IntPtr top, double x, double y) { var p = new PT { X = (int)x, Y = (int)y }; IntPtr h = At(top, ref p); Send(h, 0x201, 1, p.X, p.Y); Send(h, 0x202, 0, p.X, p.Y); }
  public static void Press(IntPtr top, double x, double y) { var p = new PT { X = (int)x, Y = (int)y }; SendMessage(At(top, ref p), 0xF5, IntPtr.Zero, IntPtr.Zero); }
  public static void Keys(params byte[] keys) { foreach (byte k in keys) keybd_event(k, 0, 0, IntPtr.Zero); System.Threading.Thread.Sleep(30); Array.Reverse(keys); foreach (byte k in keys) keybd_event(k, 0, 2, IntPtr.Zero); }
  public static void Send(IntPtr h, uint m, int w, double x, double y) { SendMessage(h, m, (IntPtr)w, (IntPtr)(((int)y << 16) | ((int)x & 0xFFFF))); }
}
'@
[void][W]::SetProcessDpiAwarenessContext([IntPtr]-4)
$panel = { (Get-CimInstance -Namespace root/wmi -ClassName WmiMonitorBrightness).CurrentBrightness }
function Set-Panel([int]$level) {
    $m = Get-CimInstance -Namespace root/wmi -ClassName WmiMonitorBrightnessMethods
    [void](Invoke-CimMethod -InputObject $m -MethodName WmiSetBrightness -Arguments @{ Timeout = [uint32]0; Brightness = [byte]$level })
}
function Save-Window($window, $file) {
    [void][W]::GetWindowRect($window, [ref]$script:r)
    $shot = New-Object Drawing.Bitmap ($script:r.Rt - $script:r.L), ($script:r.B - $script:r.T)
    $g = [Drawing.Graphics]::FromImage($shot); $dc = $g.GetHdc(); [void][W]::PrintWindow($window, $dc, 2); $g.ReleaseHdc($dc); $g.Dispose()
    $shot.Save($file); $shot.Dispose()
}
function Update-Scale([double]$width) { [void][W]::GetWindowRect($h, [ref]$script:r); $state.s = ($script:r.Rt - $script:r.L) / ($width + 52) }
function Send-At([uint32]$m, [int]$w, [double]$x, [double]$y) { [W]::Send($h, $m, $w, ($x + 26) * $state.s, ($y + 26) * $state.s) }
function Open-Tab([int]$tab) { [W]::Press($settings, (84 + $tab * 112) * $state.s, 33 * $state.s); Start-Sleep -Milliseconds 300 }
function Step-Limit([double]$x, [int]$times) { for ($i = 0; $i -lt $times; $i++) { [W]::Click($settings, $x * $state.s, 138 * $state.s) }; Start-Sleep -Milliseconds 900 }
function Get-Pin([switch]$raw) {
    if (-not (Test-Path $pins)) { return }
    $key = Get-ChildItem $pins | Where-Object { $_.GetValue('ExecutablePath') -eq $full } | Select-Object -First 1
    if ($raw) { return $key }
    if ($key) { $key.GetValue('IsPromoted') }
}
function Switch-First { [W]::Press($settings, 712 * $state.s, 138 * $state.s); Start-Sleep -Milliseconds 400 }
function Send-Shortcut([byte]$key) { [W]::Keys([byte[]](0x11, 0x12, 0x10, $key)); Start-Sleep -Milliseconds 1500 }

if (Get-Process LetThereBeLight -ErrorAction SilentlyContinue) { throw 'Quit the app first.' }
$pins = 'HKCU:\Control Panel\NotifyIconSettings'
$full = (Resolve-Path $Exe).Path
$folder = Join-Path $env:APPDATA 'LetThereBeLight'
$ini = Join-Path $folder 'settings.ini'
$copy = Join-Path $Out 'settings-before.ini'
if (Test-Path $copy) { throw "An earlier run did not put the settings back. They are in $copy. Copy them to $ini, or delete that file, then run this again." }
$before = @{ Externals = [W]::Externals($null); Laptop = & $panel; Settings = $null; Pin = Get-Pin }
if ($env:RESTORE_EXTERNAL) { $before.Externals = @($before.Externals | ForEach-Object { [int]$env:RESTORE_EXTERNAL }) }
if (Test-Path $ini) { $before.Settings = [IO.File]::ReadAllBytes($ini); [IO.File]::WriteAllBytes($copy, $before.Settings) }
$brighter = 0x84; $dimmer = 0x83
$r = New-Object W+R
$state = @{ s = 1.0 }
$app = $null
try {
    [void](New-Item -ItemType Directory -Force $folder)
    [IO.File]::WriteAllLines($ini, [string[]]('theme=Horizon', 'auto=0', 'shortcuts=1', "brighter=7,$brighter", "dimmer=7,$dimmer"))
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $app = Start-Process $Exe -PassThru
    do { Start-Sleep -Milliseconds 15; $h = [W]::Find($app.Id, "Let There Be Light") } until (($h -ne 0 -and [W]::IsWindowVisible($h)) -or $watch.ElapsedMilliseconds -gt 8000)
    "start to visible: $($watch.ElapsedMilliseconds) ms"
    Start-Sleep -Milliseconds 1500
    Update-Scale 340
    "scale $([math]::Round($state.s, 2)), window $($r.Rt - $r.L)x$($r.B - $r.T)"
    $row = 16 + 90 + 40
    Send-At 0x201 1 147 $row; Send-At 0x202 0 147 $row; Start-Sleep -Milliseconds 700
    Test-Value 'click second row' $([W]::External()) 50
    $drag = [Diagnostics.Stopwatch]::StartNew()
    Send-At 0x201 1 60 $row
    for ($i = 0; $i -lt 60; $i++) { Send-At 0x200 1 (60 + $i * 2) $row }
    Send-At 0x202 0 178 $row
    "drag: $([math]::Round($drag.ElapsedMilliseconds / 60, 1)) ms per frame"
    Start-Sleep -Milliseconds 700
    Test-Value 'end of drag' $([W]::External()) 64
    [void][W]::GetWindowRect($h, [ref]$r)
    [W]::Send($h, 0x20A, (120 -shl 16), $r.L + 196 * $state.s, $r.T + ($row + 26) * $state.s); Start-Sleep -Milliseconds 600
    Test-Value 'one scroll notch' $([W]::External()) 69
    for ($i = 0; $i -lt 8; $i++) { [W]::Send($h, 0x20A, (15 -shl 16), $r.L + 196 * $state.s, $r.T + ($row + 26) * $state.s) }; Start-Sleep -Milliseconds 600
    Test-Value 'eight small touchpad steps are one notch' $([W]::External()) 74
    $apart = [W]::External() - (& $panel)
    Send-At 0x201 1 147 56; Send-At 0x202 0 147 56; Start-Sleep -Milliseconds 900
    Test-Value 'all, middle of the screens' $([math]::Floor(([W]::External() + (& $panel)) / 2 + 0.5)) 50; Test-Value 'all keeps the difference' $([W]::External() - (& $panel)) $apart
    foreach ($y in $row, ($row + 90)) { Send-At 0x201 1 147 $y; Send-At 0x202 0 147 $y; Start-Sleep -Milliseconds 700 }
    Test-Value 'both at the middle, external' $([W]::External()) 50; Test-Value 'both at the middle, laptop' $(& $panel) 50
    Add-Type -AssemblyName System.Drawing
    [void][W]::GetWindowRect($h, [ref]$r)
    $shot = New-Object Drawing.Bitmap ($r.Rt - $r.L), ($r.B - $r.T)
    $g = [Drawing.Graphics]::FromImage($shot); $g.CopyFromScreen($r.L, $r.T, 0, 0, $shot.Size); $g.Dispose(); $shot.Save("$Out\live.png"); $shot.Dispose()
    Send-At 0x201 1 30 306; Send-At 0x202 0 30 306; Start-Sleep -Milliseconds 700
    Test-Value 'auto on does not jump, external' $([W]::External()) 50; Test-Value 'auto on does not jump, laptop' $(& $panel) 50
    Send-At 0x201 1 30 306; Send-At 0x202 0 30 306; Start-Sleep -Milliseconds 300
    Send-At 0x201 1 316 306; Start-Sleep -Milliseconds 1200
    $settings = [W]::Find($app.Id, 'Let There Be Light settings')
    Test-Value 'settings open' $([W]::IsWindowVisible($settings)) True; Test-Value 'panel closed' $([W]::IsWindowVisible($h)) False
    foreach ($tab in 0, 1, 2) { Open-Tab $tab; Save-Window $settings "$Out\settings-$tab.png" }
    "settings window $($r.Rt - $r.L)x$($r.B - $r.T) at $($r.L),$($r.T)"

    if (Test-Path $pins) {
        Open-Tab 0
        $was = [int](Get-Pin)
        foreach ($want in (1 - $was), $was) {
            [W]::Press($settings, 712 * $state.s, 526 * $state.s); Start-Sleep -Milliseconds 700
            Test-Value 'pin switch' $([int](Get-Pin)) $want
        }
        Open-Tab 2
    }

    Step-Limit 440 4
    Test-Value 'lowest level 20 moves the monitor at once' $([W]::External()) 60; Test-Value 'limits leave the laptop alone' $(& $panel) 50
    Step-Limit 498 2
    Test-Value 'highest level 90 moves the monitor at once' $([W]::External()) 55
    Test-Value 'limits are saved' $([bool]((Get-Content $ini) -match '^limits .*=20,90$')) True
    Step-Limit 590 2; Step-Limit 348 4
    Test-Value 'no limits puts the monitor back' $([W]::External()) 50
    Test-Value 'no limits stores nothing' $([bool]((Get-Content $ini) -match '^limits ')) False

    Switch-First
    Send-Shortcut $brighter
    Test-Value 'a hidden monitor stays' $([W]::External()) 50; Test-Value 'the laptop moves without it' $(& $panel) 55
    Switch-First
    Send-Shortcut $dimmer
    Test-Value 'a monitor shown again moves' $([W]::External()) 45; Test-Value 'the laptop moves too' $(& $panel) 50
    [void][W]::SendMessage($settings, 0x10, [IntPtr]0, [IntPtr]0); Start-Sleep -Milliseconds 400
    Test-Value 'still running after settings closed' $(-not $app.HasExited) True

    Send-Shortcut $brighter
    Test-Value 'shortcut brighter, monitor' $([W]::External()) 50; Test-Value 'shortcut brighter, laptop' $(& $panel) 55
    Send-Shortcut $dimmer
    Test-Value 'shortcut dimmer, monitor' $([W]::External()) 45; Test-Value 'shortcut dimmer, laptop' $(& $panel) 50

    Start-Sleep -Seconds 2
    Set-Panel 70; Start-Sleep -Milliseconds 1500
    Test-Value 'the monitor follows a brightness key' $([W]::External()) $(45 + (& $panel) - 50)
    foreach ($level in 65, 60, 55, 50, 45, 40) { Set-Panel $level }; Start-Sleep -Milliseconds 2000
    Test-Value 'the monitor follows a held brightness key' $([W]::External()) $(45 + (& $panel) - 50)
    $still = "$([W]::External()) $(& $panel)"; Start-Sleep -Seconds 2
    Test-Value 'nothing keeps moving afterwards' "$([W]::External()) $(& $panel)" $still
}
finally {
    $steps = @(
        { if ($app -and -not $app.HasExited) {
            $app.Refresh(); $cpu = $app.TotalProcessorTime; Start-Sleep 5; $app.Refresh()
            "idle CPU over 5s: $([math]::Round(($app.TotalProcessorTime - $cpu).TotalMilliseconds)) ms, private $([math]::Round($app.PrivateMemorySize64 / 1MB)) MB, working set $([math]::Round($app.WorkingSet64 / 1MB)) MB"
        } },
        { if ($app -and -not $app.HasExited) { Stop-Process -Id $app.Id; $app.WaitForExit(5000) | Out-Null } },
        { if ($null -ne $before.Settings) { [IO.File]::WriteAllBytes($ini, $before.Settings) } elseif (Test-Path $ini) { Remove-Item $ini }
          if (Test-Path $copy) { Remove-Item $copy }
          'settings restored' },
        { $key = Get-Pin -raw
          if ($key -and $null -ne $before.Pin) { Set-ItemProperty $key.PSPath IsPromoted ([int]$before.Pin) -Type DWord }
          elseif ($key -and $null -ne $key.GetValue('IsPromoted')) { Remove-ItemProperty $key.PSPath IsPromoted }
          "pin restored: $(Get-Pin)" },
        { Set-Panel $before.Laptop; Start-Sleep -Milliseconds 300; "laptop restored: $(& $panel)" },
        { "monitors restored: $([W]::Externals($before.Externals) -join ', ')" }
    )
    foreach ($step in $steps) { try { & $step } catch { $script:bad++; "FAIL while restoring: $_" } }
}
"failed checks: $bad"
exit $bad
