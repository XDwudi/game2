param()
$q = Split-Path -Parent $MyInvocation.MyCommand.Path
$pf = Join-Path $q 'w0.params.txt'
function Job([string]$tag, [hashtable]$a) {
    Add-Content $status ("{0} START {1}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag)
    $r = & (Join-Path $q 'run.ps1') -Tag $tag -ParamsFile $pf -Bin $bin @a
    Add-Content $status ("{0} END   {1} | {2}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag, ($r -join ' '))
}
$bin = '.\binB'; $status = Join-Path $q 'qB.status.txt'
Job 'T3_w150_D3' @{ Mode='run'; First=5000; Seeds=300; Threads=8; Difficulty='D3' }
Job 'T3_w100_D3' @{ Mode='run'; First=5000; Seeds=300; Threads=8; Difficulty='D3'; Ovr='shop.ownedWeight100=100' }
Job 'T3_w125_D3' @{ Mode='run'; First=5000; Seeds=300; Threads=8; Difficulty='D3'; Ovr='shop.ownedWeight100=125' }
Job 'T3_w200_D3' @{ Mode='run'; First=5000; Seeds=300; Threads=8; Difficulty='D3'; Ovr='shop.ownedWeight100=200' }
Job 'T4_l7x1_D3' @{ Mode='run'; First=5000; Seeds=300; Threads=8; Difficulty='D3'; Ovr='loot.l7.mode=exact;loot.l7.count=1' }
Job 'T4_l7x2_D3' @{ Mode='run'; First=5000; Seeds=300; Threads=8; Difficulty='D3'; Ovr='loot.l7.mode=exact;loot.l7.count=2' }
Job 'T4_l7off_D3' @{ Mode='run'; First=5000; Seeds=300; Threads=8; Difficulty='D3'; Ovr='loot.l7.mode=off' }
Job 'W0_D1' @{ Mode='run'; First=5000; Seeds=300; Threads=8; Difficulty='D1' }
Job 'W0_D5' @{ Mode='run'; First=5000; Seeds=300; Threads=8; Difficulty='D5' }
Add-Content $status 'QUEUE DONE'
