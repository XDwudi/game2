# W5A queue runner. Runs the jobs of q<Name>.jobs.txt one after another, each as one simulator process (BelowNormal
# priority, working directory = repo root), and writes START / END lines to q<Name>.status.txt ("QUEUE DONE" at the end).
# A job line: tag|bin folder (under this folder)|simulator arguments. Outputs: out\<tag>.json / .log / .stdout.txt / .stderr.txt.
# Start detached:  Start-Process powershell -ArgumentList '-NoProfile','-ExecutionPolicy','Bypass','-File','<this>','-Name','A' -WindowStyle Hidden
param([Parameter(Mandatory = $true)][string]$Name)
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$repo = 'E:\agent_workspace\gpt\game2'
$out = Join-Path $here 'out'
New-Item -ItemType Directory -Force $out | Out-Null
$status = Join-Path $here ("q$Name.status.txt")
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
foreach ($line in (Get-Content (Join-Path $here ("q$Name.jobs.txt")))) {
    if ($line.Trim() -eq '' -or $line.StartsWith('#')) { continue }
    $parts = $line.Split('|'); $tag = $parts[0].Trim(); $bin = $parts[1].Trim(); $rest = $parts[2].Trim()
    $dll = Join-Path (Join-Path $here $bin) 'BalanceSim.dll'
    $ext = if ($rest.StartsWith('diamond')) { '.jsonl' } else { '.json' }   # the diamond command writes JSON lines
    $argLine = "`"$dll`" $rest --out `"$(Join-Path $out ($tag + $ext))`" --log `"$(Join-Path $out ($tag + '.log'))`""
    Add-Content $status ("{0} START {1}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag)
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process -FilePath 'dotnet' -ArgumentList $argLine -WorkingDirectory $repo -PassThru -WindowStyle Hidden `
        -RedirectStandardOutput (Join-Path $out ($tag + '.stdout.txt')) -RedirectStandardError (Join-Path $out ($tag + '.stderr.txt'))
    $null = $p.Handle
    try { $p.PriorityClass = 'BelowNormal' } catch { }
    $p.WaitForExit()
    Add-Content $status ("{0} END   {1} | exit {2} | {3:F0}s | pid {4}" -f (Get-Date -Format 'MM-dd HH:mm:ss'), $tag, $p.ExitCode, $sw.Elapsed.TotalSeconds, $p.Id)
}
Add-Content $status 'QUEUE DONE'
