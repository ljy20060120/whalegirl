# 把桌宠安装成常规的 Windows 桌面程序：
#   - 程序本体复制到 %LOCALAPPDATA%\Programs\DeepSeekWhaleGirl
#   - 桌面 + 开始菜单 快捷方式
#   - 可选：开机自动启动
#
# 用法：
#   powershell -ExecutionPolicy Bypass -File .\install.ps1
#   powershell -ExecutionPolicy Bypass -File .\install.ps1 -AutoStart

param(
    [switch]$AutoStart,
    [switch]$NoLaunch,
    [string]$Target = (Join-Path $env:LOCALAPPDATA 'Programs\DeepSeekWhaleGirl')
)

$ErrorActionPreference = 'Stop'
$source = Split-Path -Parent $MyInvocation.MyCommand.Path
$exeName = 'WhaleGirlPet.exe'
$shortcutName = 'DeepSeek 鲸鱼娘用量桌宠'
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$runValue = 'DeepSeekWhaleGirlPetV2'

if (-not (Test-Path (Join-Path $source $exeName))) {
    throw "找不到 $exeName，请先运行 build.ps1 编译，或在完整解压的目录里运行本脚本。"
}

# 复制前先退出正在运行的实例，避免文件被占用
Get-Process WhaleGirlPet -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 600

New-Item -ItemType Directory -Force -Path $Target | Out-Null

$existingConfig = Join-Path $Target 'config.ini'
$template = Join-Path $source 'config.ini'

foreach ($item in @($exeName, 'README.md')) {
    Copy-Item -LiteralPath (Join-Path $source $item) -Destination $Target -Force
}
foreach ($folder in @('assets', 'tools')) {
    $from = Join-Path $source $folder
    if (Test-Path $from) {
        Copy-Item -LiteralPath $from -Destination $Target -Recurse -Force
    }
}

# 保留已有配置的取值，只把模板里新增的键补进去
if (-not (Test-Path $existingConfig)) {
    if (Test-Path $template) {
        Copy-Item -LiteralPath $template -Destination $existingConfig -Force
    }
} elseif (Test-Path $template) {
    $known = @{}
    foreach ($line in [System.IO.File]::ReadAllLines($existingConfig)) {
        $trimmed = $line.Trim()
        if ($trimmed.Length -eq 0 -or $trimmed.StartsWith('#') -or $trimmed.StartsWith(';')) { continue }
        $split = $trimmed.IndexOf('=')
        if ($split -gt 0) { $known[$trimmed.Substring(0, $split).Trim()] = $true }
    }
    $added = New-Object System.Collections.Generic.List[string]
    foreach ($line in [System.IO.File]::ReadAllLines($template)) {
        $trimmed = $line.Trim()
        if ($trimmed.Length -eq 0 -or $trimmed.StartsWith('#') -or $trimmed.StartsWith(';')) { continue }
        $split = $trimmed.IndexOf('=')
        if ($split -le 0) { continue }
        if (-not $known.ContainsKey($trimmed.Substring(0, $split).Trim())) { $added.Add($trimmed) }
    }
    if ($added.Count -gt 0) {
        $text = [System.IO.File]::ReadAllText($existingConfig)
        if (-not $text.EndsWith("`n")) { $text += "`r`n" }
        $text += "# 升级时自动补充的配置项`r`n" + ($added -join "`r`n") + "`r`n"
        [System.IO.File]::WriteAllText($existingConfig, $text, (New-Object System.Text.UTF8Encoding($false)))
        Write-Host "config.ini 已补充 $($added.Count) 个新配置项"
    }
}

$exe = Join-Path $Target $exeName

# 快捷方式
$shell = New-Object -ComObject WScript.Shell
$desktop = [Environment]::GetFolderPath('Desktop')
$programs = [Environment]::GetFolderPath('Programs')

foreach ($dir in @($desktop, $programs)) {
    if (-not (Test-Path $dir)) { continue }
    $linkPath = Join-Path $dir "$shortcutName.lnk"
    $link = $shell.CreateShortcut($linkPath)
    $link.TargetPath = $exe
    $link.WorkingDirectory = $Target
    $link.IconLocation = "$exe,0"
    $link.Description = 'DeepSeek 鲸鱼娘用量桌宠'
    $link.Save()
    Write-Host "快捷方式: $linkPath"
}

# 开机自启
if ($AutoStart) {
    Set-ItemProperty -Path $runKey -Name $runValue -Value "`"$exe`""
    Write-Host "已设置开机自动启动"
}

Write-Host "安装完成: $Target"

if (-not $NoLaunch) {
    Start-Process -FilePath $exe -WorkingDirectory $Target
    Write-Host "已启动，右下角托盘可以看到她。"
}
