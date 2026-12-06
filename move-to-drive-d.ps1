# 把整套桌宠搬到 D:\deepseek鲸鱼娘，并让桌面/开始菜单快捷方式指向新位置。
# 用法：右键此文件 → 使用 PowerShell 运行；或在 PowerShell 里执行
#   powershell -ExecutionPolicy Bypass -File .\move-to-drive-d.ps1

param(
    [string]$Destination = 'D:\deepseek鲸鱼娘'
)

$ErrorActionPreference = 'Stop'
$source = Split-Path -Parent $MyInvocation.MyCommand.Path
$shortcutName = 'DeepSeek 鲸鱼娘用量桌宠'
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$runValue = 'DeepSeekWhaleGirlPet'
$oldHome = Join-Path $env:LOCALAPPDATA 'Programs\DeepSeekWhaleGirl'

if (-not (Test-Path (Join-Path $source 'WhaleGirlPet.exe'))) {
    throw "这个脚本要放在桌宠目录里运行（找不到 WhaleGirlPet.exe）。"
}

Get-Process WhaleGirlPet -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 800

New-Item -ItemType Directory -Force -Path $Destination | Out-Null

# 保留已有的窗口位置 / 数据库路径设置
$oldConfig = Join-Path $oldHome 'config.ini'
$keepConfig = $null
if (Test-Path $oldConfig) {
    $keepConfig = Get-Content -LiteralPath $oldConfig -Raw
}

Copy-Item -Path (Join-Path $source '*') -Destination $Destination -Recurse -Force

if ($keepConfig) {
    $targetConfig = Join-Path $Destination 'config.ini'
    if (-not (Test-Path $targetConfig)) {
        Set-Content -LiteralPath $targetConfig -Value $keepConfig -Encoding UTF8
    }
}

$exe = Join-Path $Destination 'WhaleGirlPet.exe'

# 快捷方式指向新位置
$shell = New-Object -ComObject WScript.Shell
foreach ($dir in @([Environment]::GetFolderPath('Desktop'), [Environment]::GetFolderPath('Programs'))) {
    if (-not (Test-Path $dir)) { continue }
    $link = $shell.CreateShortcut((Join-Path $dir "$shortcutName.lnk"))
    $link.TargetPath = $exe
    $link.WorkingDirectory = $Destination
    $link.IconLocation = "$exe,0"
    $link.Save()
    Write-Host "快捷方式 -> $exe"
}

# 开机自启项也指向新位置
try {
    $current = (Get-ItemProperty -Path $runKey -Name $runValue -ErrorAction SilentlyContinue).$runValue
    if ($current) { Set-ItemProperty -Path $runKey -Name $runValue -Value "`"$exe`"" }
} catch { }

# 清掉 C 盘那份，避免两份并存
if ((Test-Path $oldHome) -and ($oldHome -ne $Destination)) {
    $resolved = (Resolve-Path -LiteralPath $oldHome).Path
    if ($resolved -eq [System.IO.Path]::GetFullPath($oldHome)) {
        Remove-Item -LiteralPath $resolved -Recurse -Force
        Write-Host "已删除旧目录 $resolved"
    }
}

Write-Host "已搬到 $Destination"
Start-Process -FilePath $exe -WorkingDirectory $Destination
