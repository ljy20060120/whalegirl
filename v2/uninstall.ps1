# 卸载：停掉进程、删掉快捷方式与开机自启项。
# 加 -Purge 连程序目录一起删掉。

param(
    [switch]$Purge,
    [string]$Target = (Join-Path $env:LOCALAPPDATA 'Programs\DeepSeekWhaleGirl')
)

$ErrorActionPreference = 'Stop'
$shortcutName = 'DeepSeek 鲸鱼娘用量桌宠'
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$runValue = 'DeepSeekWhaleGirlPetV2'

Get-Process WhaleGirlPet -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 600

foreach ($dir in @([Environment]::GetFolderPath('Desktop'), [Environment]::GetFolderPath('Programs'))) {
    $linkPath = Join-Path $dir "$shortcutName.lnk"
    if (Test-Path $linkPath) {
        Remove-Item -LiteralPath $linkPath -Force
        Write-Host "已删除 $linkPath"
    }
}

Remove-ItemProperty -Path $runKey -Name $runValue -ErrorAction SilentlyContinue

if ($Purge -and (Test-Path $Target)) {
    $resolved = (Resolve-Path -LiteralPath $Target).Path
    $expected = [System.IO.Path]::GetFullPath($Target)
    if ($resolved -ne $expected -or $resolved -eq [System.IO.Path]::GetPathRoot($resolved)) {
        throw "拒绝删除未确认的路径: $resolved"
    }
    Remove-Item -LiteralPath $resolved -Recurse -Force
    Write-Host "已删除 $resolved"
}

Write-Host "卸载完成"
