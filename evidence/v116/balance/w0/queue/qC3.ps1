param()
$q = Split-Path -Parent $MyInvocation.MyCommand.Path
$pf = Join-Path $q 'w0c.params.txt'
$bin = '.\binC'; $status = Join-Path $q 'qC3.status.txt'
function Job([string]$tag, [hashtable]$a) {
    Add-Content $status ("{0} START {1}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag)
    $r = & (Join-Path $q 'run3.ps1') -Tag $tag -ParamsFile $pf -Bin $bin @a
    Add-Content $status ("{0} END   {1} | {2}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag, ($r -join ' '))
}
while (-not (Select-String -Path (Join-Path $q 'qC2.status.txt') -Pattern 'QUEUE DONE' -ErrorAction SilentlyContinue)) { Start-Sleep -Seconds 30 }
$c = @{ Mode='run'; First=5000; Seeds=200; Threads=8; Difficulty='D3' }
Job 'T5_crowd57_D3' ($c + @{ Set='crowd'; Ovr='set.slots.initial=5;set.slots.max=7' })
Add-Content $status 'QUEUE DONE'
