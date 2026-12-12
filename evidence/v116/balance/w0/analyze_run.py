# W0 trial: summary of one or more `run` JSONs of the trial simulator, paired by seed against a baseline run JSON.
# Usage: python analyze_run.py <baseline.json|-> <run1.json> [run2.json ...]
import json, sys, io, collections, statistics as st, os
sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')

def load(p):
    d = json.load(open(p, encoding='utf-8'))
    logs = {l['seed']: l for l in d['logs']}
    return d, logs

def won(l): return bool(l.get('won')) if 'won' in l else l.get('failStage') == 0

def q(xs, ps=(10, 50, 90)):
    xs = sorted(xs)
    if not xs: return 'n/a'
    return ' '.join('p%d=%.3g' % (p, xs[min(len(xs) - 1, int(len(xs) * p / 100))]) for p in ps)

base = None
if sys.argv[1] != '-':
    bd, base = load(sys.argv[1])
    print('baseline', os.path.basename(sys.argv[1]), 'runs', len(base), 'wins', sum(won(l) for l in base.values()))
for p in sys.argv[2:]:
    d, logs = load(p)
    n = len(logs); w = [l for l in logs.values() if won(l)]
    print('\n===', os.path.basename(p), '| difficulty', d.get('difficulty'), '| runs', n, 'errors', d.get('errors'), '| wins', len(w), '= %.1f%%' % (100 * len(w) / n))
    print('  w0:', json.dumps(d.get('w0'), ensure_ascii=False))
    if base:
        common = [s for s in logs if s in base]
        b_w = sum(won(base[s]) for s in common); t_w = sum(won(logs[s]) for s in common)
        gain = sum(1 for s in common if won(logs[s]) and not won(base[s])); loss = sum(1 for s in common if won(base[s]) and not won(logs[s]))
        print('  paired on %d seeds: baseline %d (%.1f%%) -> this %d (%.1f%%); lost->won %d, won->lost %d' % (len(common), b_w, 100 * b_w / len(common), t_w, 100 * t_w / len(common), gain, loss))
    fs = collections.Counter(l.get('failStage', 0) for l in logs.values() if not won(l))
    early = sum(v for k, v in fs.items() if 0 < k < 8)
    boss = sum(v for k, v in fs.items() if k and k % 3 == 0)
    print('  fails: before stage 8: %d (%.1f%% of runs); on boss stages %.0f%% of fails' % (early, 100 * early / n, 100 * boss / max(1, n - len(w))))
    # merges
    def merges(l): return l.get('merges') or []
    def l7(l): return l.get('l7') or []
    wm = [l for l in w if merges(l)]
    am = [l for l in logs.values() if merges(l)]
    print('  merges: won runs with >=1 merge %d/%d = %.1f%%; all runs %.1f%%; merges per won run %s; per run mean %.2f' % (
        len(wm), len(w), 100 * len(wm) / max(1, len(w)), 100 * len(am) / n, q([len(merges(l)) for l in w]), sum(len(merges(l)) for l in logs.values()) / n))
    cnt = collections.Counter(m['id'] for l in logs.values() for m in merges(l))
    stg = [m['stage'] for l in logs.values() for m in merges(l)]
    print('  merged cards top:', ', '.join('%s x%d' % kv for kv in cnt.most_common(12)), '| merge stage', q(stg))
    picks = collections.Counter(); uniq = 0; gold = 0; tot = 0
    for l in logs.values():
        for e in l7(l):
            tot += 1
            if e.get('pick') == 'GOLD': gold += 1
            else:
                picks[e.get('pick')] += 1
                if e.get('unique'): uniq += 1
    print('  L7: decisions %d (%.2f per run), gold %d, unique picks %d; top picks:' % (tot, tot / n, gold, uniq), ', '.join('%s x%d' % kv for kv in picks.most_common(10)))
    df = [len(l.get('diamondsFinal') or []) for l in w]
    if df: print('  diamonds held at the end of won runs:', dict(sorted(collections.Counter(df).items())))
    # stage-24 strength of winners
    last = [l['stages'][23] for l in w if len(l.get('stages', [])) >= 24]
    pr = [x['powerRaw'] / float(x['targetBase']) for x in last if x.get('powerRaw') and x.get('targetBase')]
    print('  winners stage-24 power/target:', q(pr), '| highest hand', q([float(l['highestHand']) for l in w if l.get('highestHand')]))
    # copies held: any 2 same-name one-star at the end of won runs (near misses)
    near = 0
    for l in w:
        c = collections.Counter(b['id'] for b in (l.get('finalBuild') or []) if not b.get('diamond'))
        if any(v >= 2 for v in c.values()): near += 1
    print('  won runs ending with a same-name one-star pair: %d (%.1f%%)' % (near, 100 * near / max(1, len(w))))
    dup = sum(1 for l in logs.values() for s in l.get('stages', []) for b in (s.get('duplicateBought') or []))
    print('  duplicate buys logged:', dup)
