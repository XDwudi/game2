# W0 (V1.1.6 trial) launcher. Runs ONE simulator process at BelowNormal priority (-Priority Idle possible), at most 8 threads, working directory = repo root
# (only the config file and the overlay are read there). Outputs (<Tag>.log / .json / .stdout.txt / .stderr.txt) go into ..\results.
# -Mode: any simulator mode (run, verify, w0check, diamond, cards, ...). -W0 1 (default) switches the candidate rules on;
# -W0 0 runs today's rules (the A1 regression). -Ovr "k=v;k=v" overrides keys of the params file (-ParamsFile, default
# ..\notes\w0.params.txt). -Bin names the build folder (default ..\bin1; ..\bin_repo is the repository simulator).
# W0C: -Set std|red|blue|ladder|elite|crowd; endless via -Ovr "endless.on=1" (see ..\notes\README_W0.md, section W0C).
# Examples:
#   .\run.ps1 -Mode w0check -Tag w0check
#   .\run.ps1 -Mode verify  -Tag verify_w0 -N 100000
#   .\run.ps1 -Mode run     -Tag run_w0_D3 -First 5000 -Seeds 300 -Threads 8 -Difficulty D3
#   .\run.ps1 -Mode run     -Tag run_T3_w125 -First 5000 -Seeds 300 -Threads 8 -Difficulty D3 -Ovr "shop.ownedWeight100=125"
#   .\run.ps1 -Mode run     -Tag run_T9_D3 -First 5000 -Seeds 300 -Threads 8 -Difficulty D3 -Ovr "merge.auto=0;loot.l7.mode=off;shop.ownedWeight100=100"
#   .\run.ps1 -Mode run     -Tag run_dump -First 5000 -Seeds 300 -Threads 8 -Difficulty D3 -Extra "--dump-states ..\results\states_D3"
#   .\run.ps1 -Mode diamond -Tag diamond_k4 -Extra "--states ..\results\states_D3 --out ..\results\diamond_k4.jsonl" -Hands 300
#   .\run.ps1 -Mode run     -Tag base_D3 -W0 0 -Bin ..\bin_repo -First 5000 -Seeds 8 -Threads 8 -Difficulty D3
param(
    [Parameter(Mandatory = $true)][string]$Mode,
    [Parameter(Mandatory = $true)][string]$Tag,
    [string]$W0 = "1",
    [string]$Ovr = "",
    # W0C: -Set red is short for -Ovr "set.id=red" (put in front of -Ovr, so -Ovr can still set the knobs)
    [string]$Set = "",
    [string]$ParamsFile = "",
    [string]$Bin = "..\bin3",   # W0C: bin3 = the W0C build (bin1 = the W0A build, which rejects the W0C keys of ..\notes\w0.params.txt)
    [string]$Difficulty = "D1",
    [string]$Extra = "",
    [string]$Grant = "",
    # W0F: another configuration file (a copy of P0Config.json with candidate card numbers), relative to the repo root or absolute
    [string]$Config = "DicePrototype/Assets/Game/Data/P0Config.json",
    [int]$Hands = 300,
    [int]$N = 100000,
    [int]$First = 5000,
    [int]$Seeds = 8,
    [int]$Threads = 8,
    # Idle was measured at about 0.2 cores on this machine (2026-12-12, Windows throttles Idle processes); BelowNormal used 6-7 of 8 threads.
    [string]$Priority = "BelowNormal"
)
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$repo = 'E:\agent_workspace\gpt\game2'
$out = Join-Path $here '..\results'
if ($Threads -gt 12) { $Threads = 12 }
New-Item -ItemType Directory -Force $out | Out-Null
$binDir = if ([System.IO.Path]::IsPathRooted($Bin)) { $Bin } else { Join-Path $here $Bin }
$binDir = (Resolve-Path $binDir).Path
$binLeaf = Split-Path -Leaf $binDir
$lock = Join-Path $here ("run.$binLeaf.lock")
if (Test-Path $lock) {
    $old = 0; [void][int]::TryParse((Get-Content $lock -TotalCount 1), [ref]$old)
    if ($old -gt 0 -and (Get-Process -Id $old -ErrorAction SilentlyContinue)) { Write-Output "a simulator process of $binLeaf is still running (pid $old); not starting a second one"; exit 3 }
}
if ($Set -ne "") { $Ovr = "set.id=$Set" + $(if ($Ovr -ne "") { ";" + $Ovr } else { "" }) }
$env:W0 = $W0; $env:W0_OVR = $Ovr
$env:W0_FILE = if ($ParamsFile -ne "") { (Resolve-Path $ParamsFile).Path } else { (Resolve-Path (Join-Path $here '..\notes\w0.params.txt')).Path }
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$dll = Join-Path $binDir 'BalanceSim.dll'
$outFull = (Resolve-Path $out).Path
$argList = @("`"$dll`"", $Mode, '--config', "`"$Config`"", '--hands', "$Hands", '--n', "$N", '--first', "$First", '--seeds', "$Seeds", '--threads', "$Threads",
    '--difficulty', $Difficulty, '--log', "`"$(Join-Path $outFull ($Tag + '.log'))`"")
if ($Extra -notmatch '--out ') { $argList += @('--out', "`"$(Join-Path $outFull ($Tag + '.json'))`"") }   # diamond names its own --out
if ($Grant -ne "") { $argList += @('--grant', $Grant) }
if ($Extra -ne "") {
    # relative paths inside -Extra are taken from this folder (src); they are made absolute for the repo-root working directory
    foreach ($tok in ($Extra -split ' ' | Where-Object { $_ -ne '' })) {
        if ($tok -like '..\*' -or $tok -like '.\*') { $argList += "`"$([System.IO.Path]::GetFullPath((Join-Path $here $tok)))`"" } else { $argList += $tok }
    }
}
$sw = [System.Diagnostics.Stopwatch]::StartNew()
$p = Start-Process -FilePath 'dotnet' -ArgumentList $argList -WorkingDirectory $repo -PassThru -WindowStyle Hidden `
    -RedirectStandardOutput (Join-Path $outFull ($Tag + '.stdout.txt')) -RedirectStandardError (Join-Path $outFull ($Tag + '.stderr.txt'))
$null = $p.Handle
Set-Content -Path $lock -Value $p.Id -Encoding ascii
try { $p.PriorityClass = $Priority } catch { Write-Output "could not set priority: $_" }
$p.WaitForExit()
Remove-Item $lock -ErrorAction SilentlyContinue -Confirm:$false
Write-Output ("{0} exit={1} seconds={2:F0}" -f $Tag, $p.ExitCode, $sw.Elapsed.TotalSeconds)
