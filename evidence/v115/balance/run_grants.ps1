param([string]$Config, [string]$Tier = "D3", [string]$Out = "grants", [int]$Threads = 12)
# V115-B08: the 17 granted-start groups of UPDATE_PLAN 3.3 and 3.4, 40 runs each (seeds 1000-1039, as the plan's trial).
$ErrorActionPreference = "Continue"
$root = "E:\agent_workspace\gpt\game2"
$bin = "$root\artifacts\cache\v115\w6\bin_combos"
$dir = "$root\artifacts\cache\v115\w6\$Out"
New-Item -ItemType Directory -Force $dir | Out-Null
Set-Location $root
$groups = [ordered]@{
    ctrl = "C50,C46"; st_core = "C159,C29"; st_c29x2 = "C29,C29"; straight = "C83,C29"; st_two = "C159,C142";
    ch_forge2 = "C60,C122"; ch_tide = "C161,C55"; ch_item = "C110,C135"; tm_bow = "C68,C158"; pl_aud = "C147,C158";
    pl_solo = "C149,C147"; ch_blue = "C38,C92"; ch_red1 = "C26,C92"; ch_sell = "C112,C100"; ch_level = "C43,C61";
    ch_roll = "C05,C76"; ch_dice = "C116,C63"
}
foreach ($name in $groups.Keys) {
    $file = "$dir\$name.json"
    if ((Test-Path $file) -and (Get-Item $file).Length -gt 1000) { continue }
    & dotnet "$bin\BalanceSim.dll" run --first 1000 --seeds 40 --threads $Threads --difficulty $Tier --grant $groups[$name] --config $Config --out $file --log "$dir\$name.log" *> "$dir\$name.stdout.txt"
    "$name exit=$LASTEXITCODE end=$((Get-Date).ToString('s'))" | Add-Content "$dir\STATUS.txt"
}
"DONE" | Add-Content "$dir\STATUS.txt"
