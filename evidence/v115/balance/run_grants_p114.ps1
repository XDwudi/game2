# V115-B08 baseline: the current p1.1.4 rules (the plan's simulator copy with no candidate switches, which reproduces the real
# p1.1.4 rules and the plan's control group exactly) on the p1.1.4 configuration with the final D3 targets
# (artifacts/cache/v115/w6/p114_d3.json from make_p114_d3.py), the same granted groups and seeds as the D3 run. Groups with a
# card that p1.1.4 does not have (C159, C161) are left out.
param([int]$Threads = 20)
$ErrorActionPreference = "Continue"
$root = "E:\agent_workspace\gpt\game2"
Set-Location $root
$env:CAND = ""; $env:CAND_OVR = ""; $env:CAND_FILE = ""
$dll = "$root\artifacts\cache\v115\w5b\scratch_bin\BalanceSim.dll"
$dir = "$root\artifacts\cache\v115\w6\grants_p114"
New-Item -ItemType Directory -Force $dir | Out-Null
$groups = [ordered]@{
    ctrl = "C50,C46"; st_c29x2 = "C29,C29"; straight = "C83,C29"; ch_forge2 = "C60,C122"; ch_item = "C110,C135"; tm_bow = "C68,C158";
    pl_aud = "C147,C158"; pl_solo = "C149,C147"; ch_blue = "C38,C92"; ch_red1 = "C26,C92"; ch_sell = "C112,C100"; ch_level = "C43,C61";
    ch_roll = "C05,C76"; ch_dice = "C116,C63"
}
foreach ($name in $groups.Keys) {
    $file = "$dir\$name.json"
    if ((Test-Path $file) -and (Get-Item $file).Length -gt 1000) { continue }
    & dotnet $dll run --config artifacts/cache/v115/w6/p114_d3.json --first 1000 --seeds 40 --threads $Threads --grant $groups[$name] --out $file --log "$dir\$name.log" *> "$dir\$name.stdout.txt"
    "$name exit=$LASTEXITCODE end=$((Get-Date).ToString('s'))" | Add-Content "$dir\STATUS.txt"
}
"DONE" | Add-Content "$dir\STATUS.txt"
