param()
$q = Split-Path -Parent $MyInvocation.MyCommand.Path
$pf = Join-Path $q 'w0c.params.txt'
$bin = '.\binC'; $status = Join-Path $q 'qC.status.txt'
function Job([string]$tag, [hashtable]$a) {
    Add-Content $status ("{0} START {1}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag)
    $r = & (Join-Path $q 'run3.ps1') -Tag $tag -ParamsFile $pf -Bin $bin @a
    Add-Content $status ("{0} END   {1} | {2}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag, ($r -join ' '))
}
$c = @{ Mode='run'; First=5000; Seeds=200; Threads=8; Difficulty='D3' }
Job 'T5_crowd_D3'  ($c + @{ Set='crowd' })
Job 'T5_elite_D3'  ($c + @{ Set='elite' })
Job 'T5_ladder_D3' ($c + @{ Set='ladder' })
Job 'T5_blue2_D3'  ($c + @{ Set='blue' })
Job 'T5_red146_D3' ($c + @{ Set='red' })
Job 'T5_blue1_D3'  ($c + @{ Set='blue'; Ovr='set.blue.level=1' })
Job 'T5_red124_D3' ($c + @{ Set='red'; Ovr='set.red.pips=1,2,4' })
Add-Content $status 'QUEUE DONE'
