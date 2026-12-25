# Starts the art review app detached (it outlives this terminal, not a reboot). Usage: tools/art-review/start.ps1
param([int]$Port = 8768, [int]$HttpsPort = 8448)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$pidFile = Join-Path $here '.server.pid'

if (Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue) {
    Write-Error "Port $Port is already in use (is the app running? stop.ps1 stops it)."
}
$dns = (tailscale status --json | ConvertFrom-Json).Self.DNSName.TrimEnd('.')
$python = (Get-Command python).Source
$cmd = "`"$python`" `"$here\server.py`" --port $Port --origin https://${dns}:$HttpsPort --log `"$here\.server.log`""

# Created through WMI so it isn't a child of this terminal and doesn't close with it.
$hidden = New-CimInstance -ClassName Win32_ProcessStartup -ClientOnly -Property @{ ShowWindow = [uint16]0 }
$p = Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{
    CommandLine = $cmd; CurrentDirectory = $here; ProcessStartupInformation = $hidden }
if ($p.ReturnValue -ne 0) { Write-Error "Windows could not start it (code $($p.ReturnValue))." }
Set-Content -Path $pidFile -Value $p.ProcessId -Encoding ascii

foreach ($try in 1..20) {
    Start-Sleep -Milliseconds 250
    try { Invoke-WebRequest "http://127.0.0.1:$Port/api/state" -UseBasicParsing -TimeoutSec 5 | Out-Null; $up = $true; break } catch { }
}
if (-not $up) { Write-Error "It did not answer; see $here\.server.log" }
Write-Output "Running (process $($p.ProcessId)) on http://127.0.0.1:$Port"
Write-Output "On the tailnet, once served: https://${dns}:$HttpsPort"
