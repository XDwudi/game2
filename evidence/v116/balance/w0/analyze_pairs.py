# W0 trial T10/T11: summary of the `diamond --pairs` lines (one line per state x pair x star combination).
# Usage: python analyze_pairs.py <file.jsonl> [target]
import json, sys, io, collections
sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')
rows = [json.loads(l) for l in open(sys.argv[1], encoding='utf-8') if l.strip()]
target = float(sys.argv[2]) if len(sys.argv) > 2 else 1.16e8   # D3 stage-24 normal target
pr = [r for r in rows if 'pair' in r and not r.get('error')]
print(sys.argv[1], 'pair rows', len(pr), 'errors', sum(1 for r in rows if r.get('error')), 'K', pr[0].get('diamondK') if pr else None, 'perDie', pr[0].get('diamondPerDie') if pr else None)

def q(xs, p):
    xs = sorted(xs); return xs[min(len(xs) - 1, int(len(xs) * p / 100))] if xs else float('nan')

g = collections.defaultdict(dict)
for r in pr: g[(r['pair'], r['seed'])][r['stars']] = r
pairs = sorted({k[0] for k in g})
for pair in pairs:
    seeds = [k[1] for k in g if k[0] == pair]
    stars = sorted({s for k in g if k[0] == pair for s in g[k]})
    ref = stars[0]
    print('\n' + pair, '| states', len(seeds), '| reference', ref)
    for s in stars:
        rat = [g[(pair, sd)][s]['stageMean'] / g[(pair, sd)][ref]['stageMean'] for sd in seeds if s in g[(pair, sd)] and ref in g[(pair, sd)] and g[(pair, sd)][ref]['stageMean'] > 0]
        mx = [g[(pair, sd)][s]['handMax'] / target for sd in seeds if s in g[(pair, sd)]]
        mean = [g[(pair, sd)][s]['handMean'] / target for sd in seeds if s in g[(pair, sd)]]
        print('  stars %-8s stage power vs ref: p50 %.2f p90 %.2f max %.1f | mean hand / target p50 %.2f p90 %.1f | best hand / target p50 %.1f p90 %.0f max %.0f' % (
            s, q(rat, 50), q(rat, 90), max(rat) if rat else float('nan'), q(mean, 50), q(mean, 90), q(mx, 50), q(mx, 90), max(mx) if mx else float('nan')))
