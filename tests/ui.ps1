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
  [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; }
  [DllImport("user32.dll")] static extern IntPtr ChildWindowFromPoint(IntPtr h, PT p);
  public static IntPtr Child(IntPtr h, int x, int y) { return ChildWindowFromPoint(h, new PT { X = x, Y = y }); }
  public static int External() { return External(-1); }
  public static int External(int set) { int v = -1; EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr h, IntPtr dc, ref R r, IntPtr l) { var a = new PM[1]; uint c, m; if (GetPhysicalMonitorsFromHMONITOR(h, 1, a)) { if (set >= 0) { SetVCPFeature(a[0].h, 0x10, (uint)set); System.Threading.Thread.Sleep(200); } if (GetVCPFeatureAndVCPFeatureReply(a[0].h, 0x10, IntPtr.Zero, out c, out m)) v = (int)c; DestroyPhysicalMonitors(1, a); } return true; }, IntPtr.Zero); return v; }
  public static void Send(IntPtr h, uint m, int w, double x, double y) { SendMessage(h, m, (IntPtr)w, (IntPtr)(((int)y << 16) | ((int)x & 0xFFFF))); }
}
'@
[void][W]::SetProcessDpiAwarenessContext([IntPtr]-4)
$panel = { (Get-CimInstance -Namespace root/wmi -ClassName WmiMonitorBrightness).CurrentBrightness }
$before = @{ External = [W]::External(); Laptop = & $panel }
if ($env:RESTORE_EXTERNAL) { $before.External = [int]$env:RESTORE_EXTERNAL }
$saved = "$env:APPDATA\LetThereBeLight\settings.ini"
$keep = if (Test-Path $saved) { [IO.File]::ReadAllText($saved) }
$watch = [Diagnostics.Stopwatch]::StartNew()
$app = Start-Process $Exe -PassThru
do { Start-Sleep -Milliseconds 15; $h = [W]::Find($app.Id, "Let There Be Light") } until (($h -ne 0 -and [W]::IsWindowVisible($h)) -or $watch.ElapsedMilliseconds -gt 8000)
"start to visible: $($watch.ElapsedMilliseconds) ms"
Start-Sleep -Milliseconds 1500
$r = New-Object W+R
$state = @{ s = 1.0 }
function Update-Scale([double]$width) { [void][W]::GetWindowRect($h, [ref]$script:r); $state.s = ($script:r.Rt - $script:r.L) / ($width + 52) }
function Send-At([uint32]$m, [int]$w, [double]$x, [double]$y) { [W]::Send($h, $m, $w, ($x + 26) * $state.s, ($y + 26) * $state.s) }
try {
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
    Send-At 0x201 1 147 56; Send-At 0x202 0 147 56; Start-Sleep -Milliseconds 900
    Test-Value 'all, external' $([W]::External()) 50; Test-Value 'all, laptop' $(& $panel) 50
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
    [void][W]::GetWindowRect($settings, [ref]$r)
    $shot = New-Object Drawing.Bitmap ($r.Rt - $r.L), ($r.B - $r.T)
    $g = [Drawing.Graphics]::FromImage($shot); $dc = $g.GetHdc(); [void][W]::PrintWindow($settings, $dc, 2); $g.ReleaseHdc($dc); $g.Dispose()
    $shot.Save("$Out\settings.png"); $shot.Dispose()
    "settings window $($r.Rt - $r.L)x$($r.B - $r.T) at $($r.L),$($r.T)"
    $full = (Resolve-Path $Exe).Path
    $pinned = { [int](Get-ChildItem 'HKCU:\Control Panel\NotifyIconSettings' | Get-ItemProperty | Where-Object ExecutablePath -eq $full | Select-Object -First 1).IsPromoted }
    $switch = [W]::Child($settings, [int](712 * $state.s), [int](674 * $state.s))
    $was = & $pinned
    foreach ($want in (1 - $was), $was) {
        [void][W]::SendMessage($switch, 0xF5, [IntPtr]0, [IntPtr]0); Start-Sleep -Milliseconds 700
        Test-Value 'pin switch' $(& $pinned) $want
    }
    [void][W]::SendMessage($settings, 0x10, [IntPtr]0, [IntPtr]0); Start-Sleep -Milliseconds 400
    Test-Value 'still running after settings closed' $(-not $app.HasExited) True
}
finally {
    $app.Refresh(); $cpu = $app.TotalProcessorTime; Start-Sleep 5; $app.Refresh()
    "idle CPU over 5s: $([math]::Round(($app.TotalProcessorTime - $cpu).TotalMilliseconds)) ms, private $([math]::Round($app.PrivateMemorySize64 / 1MB)) MB, working set $([math]::Round($app.WorkingSet64 / 1MB)) MB"
    if (-not $app.HasExited) { Stop-Process -Id $app.Id; $app.WaitForExit() }
    if ($null -ne $keep) { [IO.File]::WriteAllText($saved, $keep) } else { Remove-Item $saved -ErrorAction SilentlyContinue }
    $m = Get-CimInstance -Namespace root/wmi -ClassName WmiMonitorBrightnessMethods
    [void](Invoke-CimMethod -InputObject $m -MethodName WmiSetBrightness -Arguments @{ Timeout = [uint32]0; Brightness = [byte]$before.Laptop })
    Start-Sleep -Milliseconds 300
    "restored: external $([W]::External($before.External)), laptop $(& $panel)"
}
"failed checks: $bad"
exit $bad
