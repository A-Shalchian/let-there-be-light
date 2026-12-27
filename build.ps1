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

$app = 'src\Program.cs', 'src\Flyout.cs', 'src\Designs.cs', 'src\Draw.cs', 'src\Brightness.cs'
if (-not (Test-Path build\app.ico)) {
    Invoke-Csc (@('-out:build\icon-maker.exe') + $app)
    Start-Process build\icon-maker.exe -ArgumentList '--icon', 'build\app.ico' -Wait
}
Invoke-Csc (@('-out:build\LetThereBeLight.exe', '-win32icon:build\app.ico') + $app)
Invoke-Csc @('-out:dist\LetThereBeLight-Setup.exe', '-win32icon:build\app.ico', '-resource:build\LetThereBeLight.exe,app', 'src\Setup.cs', 'src\Draw.cs')
Get-Item build\LetThereBeLight.exe, dist\LetThereBeLight-Setup.exe | ForEach-Object { '{0}  {1:N0} KB' -f $_.Name, ($_.Length / 1KB) }
