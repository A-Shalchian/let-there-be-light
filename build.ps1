$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Force build, dist | Out-Null

$sdk = Get-ChildItem "$env:ProgramFiles\dotnet\sdk" -Directory | Where-Object { $_.Name -match '^\d+\.\d+\.\d+$' } | Sort-Object { [version]$_.Name } | Select-Object -Last 1
$csc = Join-Path $sdk.FullName 'Roslyn\bincore\csc.dll'
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$common = @('-nologo', '-noconfig', '-nostdlib+', '-target:winexe', '-platform:anycpu', '-optimize+', '-debug-', '-langversion:latest', '-win32manifest:src\app.manifest')
$common += 'mscorlib', 'System', 'System.Core', 'System.Drawing', 'System.Windows.Forms', 'System.Management' | ForEach-Object { "-r:$fx\$_.dll" }

function Invoke-Csc($arguments) {
    & dotnet exec $csc @common @arguments
    if ($LASTEXITCODE -ne 0) { throw 'Compile failed' }
}

$draw = 'src\Draw.cs', 'src\Logos.cs'
$core = $draw + 'src\Hotkeys.cs', 'src\Designs.cs', 'src\Brightness.cs', 'src\Screens.cs', 'src\Settings.cs', 'src\CityList.cs', 'src\Sun.cs', 'src\Auto.cs', 'src\BrightnessKeys.cs', 'src\Wake.cs'
$windows = 'src\Crashes.cs', 'src\Report.cs', 'src\LevelBar.cs', 'src\Running.cs', 'src\Pin.cs', 'src\Flyout.cs', 'src\Commands.cs', 'src\SettingsWindow.cs'
$app = $core + $windows + 'src\Program.cs'
& dotnet exec $csc @($common -replace '-target:winexe', '-target:exe') '-nowarn:0649' '-out:build\dev.exe' $core $windows 'src\Silent.cs' 'tools\Dev.cs'
if ($LASTEXITCODE -ne 0) { throw 'Compile failed' }
& build\dev.exe icon build\app.ico 'Dimmer'
Invoke-Csc (@('-out:build\LetThereBeLight.exe', '-win32icon:build\app.ico') + $app)
Invoke-Csc @('-nowarn:0649', '-out:dist\LetThereBeLight-Setup.exe', '-win32icon:build\app.ico', '-resource:build\LetThereBeLight.exe,app', 'src\Setup.cs', 'src\Silent.cs', 'src\Running.cs', 'src\Pin.cs', 'src\Draw.cs')
if (Test-Path site) { Copy-Item dist\LetThereBeLight-Setup.exe site\ }
Get-Item build\LetThereBeLight.exe, dist\LetThereBeLight-Setup.exe | ForEach-Object { '{0}  {1:N0} KB' -f $_.Name, ($_.Length / 1KB) }
