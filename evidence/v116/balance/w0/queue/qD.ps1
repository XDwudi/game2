param([int]$WaitPid = 0)
$q = Split-Path -Parent $MyInvocation.MyCommand.Path
$pf = Join-Path $q 'w0d.params.txt'
$bin = '.\binD'; $status = Join-Path $q 'qD.status.txt'
function Job([string]$tag, [hashtable]$a) {
    Add-Content $status ("{0} START {1}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag)
    $r = & (Join-Path $q 'run5.ps1') -Tag $tag -ParamsFile $pf -Bin $bin @a
    Add-Content $status ("{0} END   {1} | {2}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag, ($r -join ' '))
}
if ($WaitPid -gt 0) { while (Get-Process -Id $WaitPid -ErrorAction SilentlyContinue) { Start-Sleep -Seconds 20 }; Add-Content (Join-Path $q 'qA.status.txt') ("{0} END   T11_u4 | (finished after the runner stopped)" -f (Get-Date -Format 'MM-dd HH:mm:ss')) }
$pairs = '--pairs C158,C69;C158,C68;C158,C147'
Job 'T10_cap16' @{ Mode='diamond'; Hands=500; Ovr='c158.maxRepeats=16'; Extra=('--states ..\results\states_D3 --out ..\results\T10_cap16.jsonl ' + $pairs) }
Job 'T10_cap20' @{ Mode='diamond'; Hands=500; Ovr='c158.maxRepeats=20'; Extra=('--states ..\results\states_D3 --out ..\results\T10_cap20.jsonl ' + $pairs) }
Job 'V_rec_D3' @{ Mode='run'; First=5000; Seeds=300; Threads=8; Difficulty='D3'; Ovr='shop.ownedWeight100=100;diamond.perDie=9;c158.maxRepeats=20' }
Job 'T7_endless_D3' @{ Mode='run'; First=5000; Seeds=100; Threads=8; Difficulty='D3'; Ovr='shop.ownedWeight100=100;diamond.perDie=9;c158.maxRepeats=20;endless.on=1;endless.maxGroups=20' }
Add-Content $status 'QUEUE DONE'
