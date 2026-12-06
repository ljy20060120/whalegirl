$target='D:\deepseek鲸鱼娘\tools\DbCheck.exe'
$backup='D:\deepseek鲸鱼娘\tools\DbCheck.exe.diag'
if (Test-Path $backup) { [IO.File]::Delete($backup) }
Write-Host "target=$target"
Write-Host "exists=$([IO.File]::Exists($target))"
[IO.File]::Move($target,$backup)
Write-Host 'moved'
[IO.File]::Move($backup,$target)
Write-Host 'restored'