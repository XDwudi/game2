# Prints queue status and analyses every finished result that has no analysis file yet (condensed output).
$repo = 'E:\agent_workspace\gpt\game2'; Set-Location $repo
$q = 'artifacts\cache\v116\sim116w0\runq'; $r = 'artifacts\cache\v116\sim116w0\results'; $w = 'artifacts\cache\v116\w0'
$py = 'E:\anaconda3\python.exe'
Get-Date -Format 'MM-dd HH:mm:ss'
Get-ChildItem $q -Filter 'q*.status.txt' | ForEach-Object { "== $($_.Name): " + ((Get-Content $_.FullName -Tail 2) -join ' || ') }
function Run([string]$script, [string[]]$a, [string]$out) {
    $p = Start-Process -FilePath $py -ArgumentList (@('-X', 'utf8', "$w\$script") + $a) -NoNewWindow -PassThru -RedirectStandardOutput $out -RedirectStandardError "$w\an_err.txt"
    $p.WaitForExit(); if ((Get-Item "$w\an_err.txt").Length -gt 0) { Get-Content "$w\an_err.txt" | Select-Object -First 5 }
}
$v115 = 'artifacts\cache\v115\w6\r4\run_r4_D3_5000x1500.json'
Get-ChildItem $r -Filter '*.json' | Where-Object { $_.Name -match '^(T3_|T4_|T5_|T7_|T9_|W0_|V_)' } | ForEach-Object {
    $t = $_.BaseName; $out = "$w\an_$t.txt"
    if (-not (Test-Path $out)) {
        $end = Select-String -Path "$q\q*.status.txt" -Pattern (" END   " + [regex]::Escape($t) + " ") -ErrorAction SilentlyContinue
        if ($end) {
            $base = if ($t -match '^(T5_|V_)') { "$r\T3_w150_D3.json" } elseif ($t -match '_D3') { $v115 } else { '-' }
            Run 'analyze_run.py' @($base, $_.FullName) $out
            Get-Content $out -Encoding UTF8 | Where-Object { $_ -notmatch '^\s+w0:|^baseline' }
        }
    }
}
Get-ChildItem $r -Filter 'T1_k*.jsonl' | ForEach-Object { $out = "$w\an_$($_.BaseName).txt"; if (-not (Test-Path $out)) { Run 'analyze_t1.py' @($_.FullName) $out; Get-Content $out -Encoding UTF8 | Select-Object -First 14 } }
Get-ChildItem $r -Filter '*.jsonl' | Where-Object { $_.Name -match '^T1[01]' } | ForEach-Object {
    $out = "$w\an_pairs_$($_.BaseName).txt"
    $end = Select-String -Path "$q\q*.status.txt" -Pattern (" END   " + [regex]::Escape($_.BaseName) + " ") -ErrorAction SilentlyContinue
    if ($end -and -not (Test-Path $out)) { Run 'analyze_pairs.py' @($_.FullName) $out; Get-Content $out -Encoding UTF8 }
}
