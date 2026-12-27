$setup = "$PSScriptRoot\..\dist\LetThereBeLight-Setup.exe"
$folder = "$env:LOCALAPPDATA\Programs\LetThereBeLight"
$exe = "$folder\LetThereBeLight.exe"
$link = "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Let There Be Light.lnk"
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$entry = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\LetThereBeLight'
function Show($when) {
    $running = @(Get-Process LetThereBeLight -ErrorAction SilentlyContinue | Where-Object Path -eq $exe).Count
    "$when | exe $(Test-Path $exe) | start menu $(Test-Path $link) | startup $([bool](Get-ItemProperty $run).LetThereBeLight) | uninstall entry $(Test-Path $entry) | running $running"
}
function Invoke-App($path, $arguments) { (Start-Process $path $arguments -PassThru).WaitForExit(20000) | Out-Null }
$report = @(
    Invoke-App $setup '/S'; Start-Sleep 2; Show 'installed'
    Invoke-App $exe '--uninstall /S'; Start-Sleep 4; Show 'removed'
    "folder left behind: $(Test-Path $folder)"
    Invoke-App $setup '/S'; Start-Sleep 2; Show 'reinstalled'
    "startup command: $((Get-ItemProperty $run).LetThereBeLight)"
)
$report | Tee-Object "$PSScriptRoot\..\build\install.txt"
