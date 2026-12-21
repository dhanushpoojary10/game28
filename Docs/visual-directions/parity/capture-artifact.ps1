# Renders the Velvet phone from the artifact page at exactly 1080 x 2340 into parity/out/artifact_trick.png
$edge = @("C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe","C:\Program Files\Microsoft\Edge\Application\msedge.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$out = Join-Path $here "out"; New-Item -ItemType Directory -Force $out | Out-Null
$page = (Resolve-Path (Join-Path $here "..\index.html")).Path.Replace('\','/')
& $edge --headless=new --disable-gpu --hide-scrollbars --force-device-scale-factor=1 --virtual-time-budget=12000 --window-size=1080,2340 --screenshot="$out\artifact_trick.png" "file:///$page#parity" 2>$null | Out-Null
Start-Sleep -Seconds 6
Get-Item "$out\artifact_trick.png" | Select-Object Name, Length
