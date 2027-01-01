# Stops the content review page started by start.ps1. Ratings and verdicts are on disk already.
$pidFile = Join-Path $PSScriptRoot '.server.pid'
if (-not (Test-Path $pidFile)) { Write-Output 'Not running (no .server.pid).'; return }
$id = [int](Get-Content $pidFile)
$p = Get-CimInstance Win32_Process -Filter "ProcessId = $id"
if ($p -and $p.CommandLine -like '*content-review*review_server.py*') { Stop-Process -Id $id; Write-Output "Stopped process $id." }
else { Write-Output "Process $id is not the content review page any more; nothing stopped." }
Remove-Item $pidFile
