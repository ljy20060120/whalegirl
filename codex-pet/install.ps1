# 把同一只鲸鱼娘装成 Codex 桌面端的原生宠物（可选）。
# 装完请完全退出并重新打开 Codex，然后在宠物设置里选择「DeepSeek鲸鱼娘」。

$ErrorActionPreference = 'Stop'
$source = Split-Path -Parent $MyInvocation.MyCommand.Path
$target = Join-Path (Join-Path $env:USERPROFILE '.codex\pets') 'deepseek-whale-girl'

New-Item -ItemType Directory -Force -Path $target | Out-Null
Copy-Item -LiteralPath (Join-Path $source 'pet.json') -Destination $target -Force
Copy-Item -LiteralPath (Join-Path $source 'spritesheet.webp') -Destination $target -Force

Write-Host "已安装到 $target"
Write-Host "重启 Codex 后即可在宠物设置里选择 DeepSeek鲸鱼娘。"
