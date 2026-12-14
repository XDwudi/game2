$here = Split-Path -Parent $MyInvocation.MyCommand.Path
while (-not (Select-String -Path (Join-Path $here 'qG.status.txt') -Pattern '^QUEUE DONE' -Quiet)) { Start-Sleep -Seconds 30 }
& (Join-Path $here 'runq.ps1') -Name J
