param()
$q = Split-Path -Parent $MyInvocation.MyCommand.Path
$pf = Join-Path $q 'w0c.params.txt'
$bin = '.\binC'; $status = Join-Path $q 'qC2.status.txt'
function Job([string]$tag, [hashtable]$a) {
    Add-Content $status ("{0} START {1}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag)
    $r = & (Join-Path $q 'run3.ps1') -Tag $tag -ParamsFile $pf -Bin $bin @a
    Add-Content $status ("{0} END   {1} | {2}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag, ($r -join ' '))
}
$c = @{ Mode='run'; First=5000; Seeds=200; Threads=8; Difficulty='D3' }
Job 'T5_red124_D3'  ($c + @{ Set='red'; Ovr='set.red.pips=1,2,4' })
Job 'T5_crowd7_D3'  ($c + @{ Set='crowd'; Ovr='set.slots.max=7' })
Job 'T5_elite_nocard_D3' ($c + @{ Set='elite'; Ovr='set.cards=;set.submits=1;set.rolls=1' })
Job 'T5_elite_subm1_D3'  ($c + @{ Set='elite'; Ovr='set.submits=-1' })
Add-Content $status 'QUEUE DONE'
