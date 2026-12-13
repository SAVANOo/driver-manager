# Cria atalhos idempotentes (Menu Iniciar + Desktop) para o Driver Manager (Rule 5.7).
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$launcher = Join-Path $PSScriptRoot 'launch-driver-manager.ps1'
$icon = Join-Path $root 'src\DriverManager.Desktop\Assets\app.ico'

if (-not (Test-Path $launcher)) {
    throw "Launcher não encontrado: $launcher"
}
if (-not (Test-Path $icon)) {
    throw "Ícone não encontrado: $icon"
}

$targets = @(
    [Environment]::GetFolderPath('StartMenu') + '\Programs',
    [Environment]::GetFolderPath('Desktop')
)

$shell = New-Object -ComObject WScript.Shell
foreach ($target in $targets) {
    if (-not (Test-Path $target)) {
        continue
    }

    $shortcutPath = Join-Path $target 'Driver Manager.lnk'
    $shortcut = $shell.CreateShortcut($shortcutPath)
    $shortcut.TargetPath = (Get-Command powershell.exe).Source
    $shortcut.Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$launcher`""
    $shortcut.WorkingDirectory = $root
    $shortcut.IconLocation = "$icon,0"
    $shortcut.Description = 'Driver Manager — gerenciador de drivers nativo'
    $shortcut.Save()

    Write-Host "Atalho criado: $shortcutPath"
}

Write-Host 'Concluído. Os atalhos abrem o app em modo normal (sem elevação; UAC apenas ao instalar).'
