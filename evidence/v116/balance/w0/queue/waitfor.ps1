# Waits until every tag in -Tags has an END line in a queue status file, or QUEUE DONE count grows, or the cap passes.
param([string[]]$Tags, [int]$CapMinutes = 52, [switch]$Any)
$q = Split-Path -Parent $MyInvocation.MyCommand.Path
function Done([string]$t) { [bool](Select-String -Path (Join-Path $q 'q*.status.txt') -Pattern (" END   " + [regex]::Escape($t) + " ") -ErrorAction SilentlyContinue) }
$t = [System.Diagnostics.Stopwatch]::StartNew()
while ($t.Elapsed.TotalMinutes -lt $CapMinutes) {
    $n = ($Tags | Where-Object { Done $_ } | Measure-Object).Count
    if (($Any -and $n -gt 0) -or ($n -eq $Tags.Count)) { break }
    Start-Sleep -Seconds 30
}
Get-ChildItem $q -Filter 'q*.status.txt' | ForEach-Object { "== $($_.Name)"; Get-Content $_.FullName -Tail 5 }
