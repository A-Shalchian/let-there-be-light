$setup = "$PSScriptRoot\..\dist\LetThereBeLight-Setup.exe"
$folder = "$env:LOCALAPPDATA\Programs\LetThereBeLight"
$exe = "$folder\LetThereBeLight.exe"
$link = "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Let There Be Light.lnk"
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$entry = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\LetThereBeLight'
function Get-Pin { (Get-ChildItem 'HKCU:\Control Panel\NotifyIconSettings' | Get-ItemProperty | Where-Object ExecutablePath -eq $exe).IsPromoted }
function Show($when) {
    $running = @(Get-Process LetThereBeLight -ErrorAction SilentlyContinue | Where-Object Path -eq $exe).Count
    "$when | exe $(Test-Path $exe) | start menu $(Test-Path $link) | startup $([bool](Get-ItemProperty $run).LetThereBeLight) | uninstall entry $(Test-Path $entry) | by $((Get-ItemProperty $entry -ErrorAction SilentlyContinue).Publisher) | running $running | pinned $(Get-Pin)"
}
function Invoke-App($path, $arguments) { (Start-Process $path $arguments -PassThru).WaitForExit(20000) | Out-Null }
$saved = "$env:APPDATA\LetThereBeLight\settings.ini"
$keep = if (Test-Path $saved) { Get-Content $saved -Raw }
$hadStartup = [bool](Get-ItemProperty $run).LetThereBeLight
$hadPin = Get-Pin
function Set-Pin($on) { Get-ChildItem 'HKCU:\Control Panel\NotifyIconSettings' | Where-Object { $_.GetValue('ExecutablePath') -eq $exe } | ForEach-Object { Set-ItemProperty $_.PSPath IsPromoted $on -Type DWord } }
$report = @(
    Invoke-App $setup '/S'; Start-Sleep 2; Show 'installed'
    Invoke-App $exe '--uninstall /S'; Start-Sleep 4; Show 'removed'
    "folder left behind: $(Test-Path $folder)"
    if ($keep) { New-Item -ItemType Directory -Force (Split-Path $saved) | Out-Null; [IO.File]::WriteAllText($saved, $keep) }
    Invoke-App $setup '/S'; Start-Sleep 2; Show 'reinstalled'
    Invoke-App $setup '/S'; Start-Sleep 2; Show 'upgrade keeps startup off'
    Set-ItemProperty $run LetThereBeLight "`"$exe`" --tray"; Set-Pin 1
    Invoke-App $setup '/S'; Start-Sleep 2; Show 'upgrade keeps startup and pin on'
    Invoke-App $setup '/S /NOPIN'; Start-Sleep 2; Show 'pin turned off'
    Invoke-App $setup '/S'; Start-Sleep 2; Show 'upgrade keeps pin off'
    Invoke-App $exe '--uninstall /S'; Start-Sleep 4; Show 'removed again'
    if ($keep) { New-Item -ItemType Directory -Force (Split-Path $saved) | Out-Null; [IO.File]::WriteAllText($saved, $keep) }
    Invoke-App $setup '/S'; Start-Sleep 3; Show 'fresh install changes neither'
    if ($hadStartup) { Set-ItemProperty $run LetThereBeLight "`"$exe`" --tray" }
    if ($null -ne $hadPin) { Set-Pin $hadPin }
    Show 'put back as it was'
    "startup command: $((Get-ItemProperty $run).LetThereBeLight)"
)
$report | Tee-Object "$PSScriptRoot\..\build\install.txt"
