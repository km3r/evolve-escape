# Starts the content review page detached (it outlives this terminal, not a reboot). Usage: tools/content-review/start.ps1
# With Tailscale installed it also accepts the tailnet address (README.md); it never changes what Tailscale serves.
param([int]$Port = 8769, [int]$HttpsPort = 8450)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$pidFile = Join-Path $here '.server.pid'

if (Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue) {
    Write-Error "Port $Port is already in use (is the page running? stop.ps1 stops it)."
}
$origin = ''
if (Get-Command tailscale -ErrorAction SilentlyContinue) {
    try {
        $dns = (tailscale status --json | ConvertFrom-Json).Self.DNSName.TrimEnd('.')
        if ($dns) { $origin = " --origin https://${dns}:$HttpsPort" }
    } catch { Write-Output "Tailscale isn't answering: only this PC can open the page." }
}
$python = (Get-Command python).Source
$cmd = "`"$python`" `"$here\review_server.py`" --port $Port$origin --log `"$here\.server.log`""

# Created through WMI so it isn't a child of this terminal and doesn't close with it.
$hidden = New-CimInstance -ClassName Win32_ProcessStartup -ClientOnly -Property @{ ShowWindow = [uint16]0 }
$p = Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{
    CommandLine = $cmd; CurrentDirectory = $here; ProcessStartupInformation = $hidden }
if ($p.ReturnValue -ne 0) { Write-Error "Windows could not start it (code $($p.ReturnValue))." }
Set-Content -Path $pidFile -Value $p.ProcessId -Encoding ascii

foreach ($try in 1..30) {
    Start-Sleep -Milliseconds 300
    try { Invoke-WebRequest "http://127.0.0.1:$Port/" -UseBasicParsing -TimeoutSec 5 | Out-Null; $up = $true; break } catch { }
}
if (-not $up) { Write-Error "It did not answer; see $here\.server.log" }
Write-Output "Running (process $($p.ProcessId)) on http://127.0.0.1:$Port"
if ($origin) { Write-Output "On the tailnet, once served: $($origin.Substring(10))" }
