$here = Split-Path -Parent $MyInvocation.MyCommand.Path
while (-not ((Test-Path (Join-Path $here 'qC.status.txt')) -and (Select-String -Path (Join-Path $here 'qC.status.txt') -Pattern '^QUEUE DONE' -Quiet))) { Start-Sleep -Seconds 30 }
& (Join-Path $here 'runq.ps1') -Name E
