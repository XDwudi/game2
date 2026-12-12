param()
$q = Split-Path -Parent $MyInvocation.MyCommand.Path
$pf = Join-Path $q 'w0.params.txt'
function Job([string]$tag, [hashtable]$a) {
    Add-Content $status ("{0} START {1}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag)
    $r = & (Join-Path $q 'run.ps1') -Tag $tag -ParamsFile $pf -Bin $bin @a
    Add-Content $status ("{0} END   {1} | {2}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag, ($r -join ' '))
}
$bin = '.\binA'; $status = Join-Path $q 'qA.status.txt'
Job 'T9_D3_600' @{ Mode='run'; First=5000; Seeds=600; Threads=8; Difficulty='D3'; Ovr='merge.auto=0;loot.l7.mode=off;shop.ownedWeight100=100'; Extra='--dump-states ..\results\states_D3' }
Job 'T1_k4' @{ Mode='diamond'; Hands=500; Extra='--states ..\results\states_D3 --out ..\results\T1_k4.jsonl' }
Job 'T1_k3' @{ Mode='diamond'; Hands=500; Ovr='diamond.k=3'; Extra='--states ..\results\states_D3 --out ..\results\T1_k3.jsonl' }
Job 'T1_k5' @{ Mode='diamond'; Hands=500; Ovr='diamond.k=5'; Extra='--states ..\results\states_D3 --out ..\results\T1_k5.jsonl' }
Job 'T10' @{ Mode='diamond'; Hands=500; Extra='--states ..\results\states_D3 --out ..\results\T10.jsonl --pairs C158,C68;C158,C64;C158,C65;C158,C147;C158,C69;C158,C66;C160,C68;C160,C64' }
Job 'T11_p30' @{ Mode='diamond'; Hands=500; Extra='--states ..\results\states_D3 --out ..\results\T11_p30.jsonl --pairs C45;C45,C45;C45,C45,C45;C93;C93,C93;C93,C93,C93' }
Job 'T11_p9' @{ Mode='diamond'; Hands=500; Ovr='diamond.perDie=9'; Extra='--states ..\results\states_D3 --out ..\results\T11_p9.jsonl --pairs C45;C93' }
Job 'T11_p27' @{ Mode='diamond'; Hands=500; Ovr='diamond.perDie=27'; Extra='--states ..\results\states_D3 --out ..\results\T11_p27.jsonl --pairs C45;C93' }
Job 'T11_u4' @{ Mode='diamond'; Hands=500; Ovr='unique.add=C74,C82,C86,C149,C45,C93;diamond.perDie=4'; Extra='--states ..\results\states_D3 --out ..\results\T11_u4.jsonl --pairs C45;C93' }
Job 'T9_D1' @{ Mode='run'; First=5000; Seeds=300; Threads=8; Difficulty='D1'; Ovr='merge.auto=0;loot.l7.mode=off;shop.ownedWeight100=100' }
Job 'T9_D5' @{ Mode='run'; First=5000; Seeds=300; Threads=8; Difficulty='D5'; Ovr='merge.auto=0;loot.l7.mode=off;shop.ownedWeight100=100' }
Add-Content $status 'QUEUE DONE'
