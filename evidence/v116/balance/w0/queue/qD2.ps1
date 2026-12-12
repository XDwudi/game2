param()
$q = Split-Path -Parent $MyInvocation.MyCommand.Path
$pf = Join-Path $q 'w0d.params.txt'
$bin = '.\binD'; $status = Join-Path $q 'qD2.status.txt'
function Job([string]$tag, [hashtable]$a) {
    Add-Content $status ("{0} START {1}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag)
    $r = & (Join-Path $q 'run5.ps1') -Tag $tag -ParamsFile $pf -Bin $bin @a
    Add-Content $status ("{0} END   {1} | {2}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag, ($r -join ' '))
}
$c = @{ Mode='run'; First=5000; Seeds=100; Threads=8; Difficulty='D3' }
Job 'T7_endless_g3q115_D3' ($c + @{ Ovr='shop.ownedWeight100=100;diamond.perDie=9;c158.maxRepeats=20;endless.on=1;endless.maxGroups=25;endless.g=3;endless.q=1.15' })
Job 'T7_endless_g25q11_D3' ($c + @{ Ovr='shop.ownedWeight100=100;diamond.perDie=9;c158.maxRepeats=20;endless.on=1;endless.maxGroups=25;endless.g=2.5;endless.q=1.1' })
Job 'T7_endless_g4q12_D3'  ($c + @{ Ovr='shop.ownedWeight100=100;diamond.perDie=9;c158.maxRepeats=20;endless.on=1;endless.maxGroups=25;endless.g=4;endless.q=1.2' })
Add-Content $status 'QUEUE DONE'
