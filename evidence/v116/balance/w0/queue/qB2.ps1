param([int]$WaitPid = 0)
$q = Split-Path -Parent $MyInvocation.MyCommand.Path
$pf = Join-Path $q 'w0.params.txt'
$bin = '.\binB'; $status = Join-Path $q 'qB.status.txt'
function Job([string]$tag, [hashtable]$a) {
    Add-Content $status ("{0} START {1}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag)
    $r = & (Join-Path $q 'run.ps1') -Tag $tag -ParamsFile $pf -Bin $bin @a
    Add-Content $status ("{0} END   {1} | {2}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag, ($r -join ' '))
}
if ($WaitPid -gt 0) { while (Get-Process -Id $WaitPid -ErrorAction SilentlyContinue) { Start-Sleep -Seconds 20 }; Add-Content $status ("{0} END   T3_w100_D3 | (queue restarted with a shorter list)" -f (Get-Date -Format 'MM-dd HH:mm:ss')) }
Job 'T4_l7off_D3' @{ Mode='run'; First=5000; Seeds=300; Threads=8; Difficulty='D3'; Ovr='loot.l7.mode=off' }
Job 'T4_mergeoff_D3' @{ Mode='run'; First=5000; Seeds=300; Threads=8; Difficulty='D3'; Ovr='merge.auto=0;shop.ownedWeight100=100' }
Job 'T4_l7x2_D3' @{ Mode='run'; First=5000; Seeds=300; Threads=8; Difficulty='D3'; Ovr='loot.l7.mode=exact;loot.l7.count=2' }
Job 'W0_D1' @{ Mode='run'; First=5000; Seeds=300; Threads=8; Difficulty='D1' }
Add-Content $status 'QUEUE DONE'
