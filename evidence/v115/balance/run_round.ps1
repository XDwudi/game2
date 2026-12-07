param([string]$Round, [string[]]$Tiers, [string]$Config = "", [int]$Seeds = 300, [int]$First = 5000, [int]$Threads = 8)
# W6 calibration runner: one tier after another in this process. Usage:
#   powershell -File run_round.ps1 -Round r1 -Tiers D1,D3,D5 [-Config candidates\x.json]
$ErrorActionPreference = "Continue"
$root = "E:\agent_workspace\gpt\game2"
$bin = "$root\artifacts\cache\v115\w6\bin"
$out = "$root\artifacts\cache\v115\w6\$Round"
New-Item -ItemType Directory -Force $out | Out-Null
Set-Location $root
$Tiers = @($Tiers | ForEach-Object { $_ -split "," } | Where-Object { $_ })
foreach ($t in $Tiers) {
    $name = "run_${Round}_${t}_${First}x${Seeds}"
    $cmd = @("$bin\BalanceSim.dll", "run", "--first", "$First", "--seeds", "$Seeds", "--threads", "$Threads", "--difficulty", $t,
              "--out", "$out\$name.json", "--log", "$out\$name.log")
    if ($Config) { $cmd += @("--config", $Config) }
    $start = Get-Date
    & dotnet @cmd *> "$out\$name.stdout.txt"
    "$t exit=$LASTEXITCODE start=$($start.ToString('s')) end=$((Get-Date).ToString('s'))" | Add-Content "$out\STATUS.txt"
}
"DONE $($Tiers -join ',')" | Add-Content "$out\STATUS.txt"
