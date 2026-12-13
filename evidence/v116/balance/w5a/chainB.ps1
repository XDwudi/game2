# Waits for queue A to finish, then runs queue B (so the two never run at the same time: at most 12 threads).
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
while (-not (Select-String -Path (Join-Path $here 'qA.status.txt') -Pattern '^QUEUE DONE' -Quiet)) { Start-Sleep -Seconds 20 }
& (Join-Path $here 'runq.ps1') -Name B
