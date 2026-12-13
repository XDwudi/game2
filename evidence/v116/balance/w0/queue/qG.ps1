param()
$q = Split-Path -Parent $MyInvocation.MyCommand.Path
$pf = Join-Path $q 'w0d.params.txt'
$status = Join-Path $q ('qG.status.txt')
function Job([string]$tag, [hashtable]$a) {
    Add-Content $status ("{0} START {1}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag)
    $r = & (Join-Path $q 'run7.ps1') -Tag $tag -ParamsFile $pf -Bin '.\binG' @a
    Add-Content $status ("{0} END   {1} | {2}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag, ($r -join ' '))
}
$rec = 'shop.ownedWeight100=100;diamond.perDie=9;c158.maxRepeats=20'
$c = @{ Mode='run'; First=5000; Seeds=200; Threads=12; Difficulty='D3' }
Job 'F_grant151_cur_D3' ($c + @{ Ovr=$rec; Grant='C151' })
Add-Content $status 'QUEUE DONE'
