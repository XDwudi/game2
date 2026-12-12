param()
$q = Split-Path -Parent $MyInvocation.MyCommand.Path
$pf = Join-Path $q 'w0c.params.txt'
$bin = '.\binE'; $status = Join-Path $q 'qE.status.txt'
function Job([string]$tag, [hashtable]$a) {
    Add-Content $status ("{0} START {1}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag)
    $r = & (Join-Path $q 'run3.ps1') -Tag $tag -ParamsFile $pf -Bin $bin @a
    Add-Content $status ("{0} END   {1} | {2}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag, ($r -join ' '))
}
$c = @{ Mode='run'; First=5000; Seeds=200; Threads=8; Difficulty='D3' }
Job 'T5_elite_rolls1_D3' ($c + @{ Set='elite'; Ovr='set.cards=;set.rolls=1' })
Job 'T5_elite_subs1_D3'  ($c + @{ Set='elite'; Ovr='set.cards=;set.submits=1' })
Add-Content $status 'QUEUE DONE'
