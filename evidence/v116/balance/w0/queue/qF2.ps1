param([int]$WaitPid = 0)
$q = Split-Path -Parent $MyInvocation.MyCommand.Path
$pf = Join-Path $q 'w0d.params.txt'
$bin = '.\binF'; $status = Join-Path $q 'qF.status.txt'
function Job([string]$tag, [hashtable]$a) {
    Add-Content $status ("{0} START {1}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag)
    $r = & (Join-Path $q 'run5.ps1') -Tag $tag -ParamsFile $pf -Bin $bin @a
    Add-Content $status ("{0} END   {1} | {2}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag, ($r -join ' '))
}
if ($WaitPid -gt 0) { while (Get-Process -Id $WaitPid -ErrorAction SilentlyContinue) { Start-Sleep -Seconds 20 }; Add-Content $status ("{0} END   T7_endless_poolnone_D3 | (queue restarted)" -f (Get-Date -Format 'MM-dd HH:mm:ss')) }
$c = @{ Mode='run'; First=5000; Seeds=100; Threads=8; Difficulty='D3' }
Job 'T7_endless_g2q11_all_D3' ($c + @{ Ovr='shop.ownedWeight100=100;diamond.perDie=9;c158.maxRepeats=20;endless.on=1;endless.maxGroups=25;endless.pool=all;endless.pool.exclude=B31;endless.g=2;endless.q=1.1' })
Add-Content $status 'QUEUE DONE'
