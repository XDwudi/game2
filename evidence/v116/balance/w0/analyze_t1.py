# W0 trial T1/T2: per-card and per-class summary of the `diamond` command output (jsonl).
# Usage: python analyze_t1.py <T1_kX.jsonl> [--cards]
import json, sys, io, collections
sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')
rows = [json.loads(l) for l in open(sys.argv[1], encoding='utf-8') if l.strip()]
err = [r for r in rows if r.get('error')]
rows = [r for r in rows if not r.get('error') and r.get('up') is not None and r.get('base')]
by_seed = collections.defaultdict(set)
for r in rows: by_seed[r['seed']].add(r['id'])
COUNTERS = {'C47', 'C152', 'C151'}

def q(xs, p):
    xs = sorted(xs); return xs[min(len(xs) - 1, int(len(xs) * p / 100))] if xs else float('nan')

print(sys.argv[1], 'rows', len(rows), 'errors', len(err), 'states', len(by_seed), 'K', rows[0].get('diamondK'), 'perDie', rows[0].get('diamondPerDie'))
print('\nclass: n | up/base p10 p50 p90 max | share with up/base < 1.02 (no visible gain)')
for cls in 'ABUX':
    xs = [r['upOverBase'] for r in rows if r['cls'] == cls]
    if xs: print('  %s: %4d | %.2f %.2f %.2f %.1f | %.0f%%' % (cls, len(xs), q(xs, 10), q(xs, 50), q(xs, 90), max(xs), 100 * sum(1 for x in xs if x < 1.02) / len(xs)))
nu = [r for r in rows if not r['unique']]; un = [r for r in rows if r['unique']]
print('  non-unique all: p50 %.2f p90 %.2f | unique all: p50 %.2f p90 %.2f' % (q([r['upOverBase'] for r in nu], 50), q([r['upOverBase'] for r in nu], 90), q([r['upOverBase'] for r in un], 50), q([r['upOverBase'] for r in un], 90)))
# scoring cards only (gain visible in a power estimate)
sc = [r['upOverBase'] for r in nu if r['upOverBase'] >= 1.02]; scu = [r['upOverBase'] for r in un if r['upOverBase'] >= 1.02]
print('  with a visible gain only: non-unique n=%d p50 %.2f p90 %.2f | unique n=%d p50 %.2f p90 %.2f' % (len(sc), q(sc, 50), q(sc, 90), len(scu), q(scu, 50), q(scu, 90)))

# diamond vs three copies
d3 = [r for r in nu if r.get('three')]
clean = [r for r in d3 if not (by_seed[r['seed']] & COUNTERS)]
print('\ndiamond vs three copies (non-unique): n=%d; ratio p10 %.3f p50 %.3f p90 %.3f; below 0.995: %d (%.1f%%)' % (
    len(d3), q([r['diamondVsThree'] for r in d3], 10), q([r['diamondVsThree'] for r in d3], 50), q([r['diamondVsThree'] for r in d3], 90),
    sum(1 for r in d3 if r['diamondVsThree'] < 0.995), 100 * sum(1 for r in d3 if r['diamondVsThree'] < 0.995) / len(d3)))
print('  builds without C47/C152/C151: n=%d; below 0.995: %d' % (len(clean), sum(1 for r in clean if r['diamondVsThree'] < 0.995)))
bad = collections.Counter(r['id'] + ' ' + r['name'] for r in clean if r['diamondVsThree'] < 0.995)
print('  cards below 0.995 in those builds:', ', '.join('%s x%d' % kv for kv in bad.most_common(20)) or 'none')
for r in sorted([r for r in clean if r['diamondVsThree'] < 0.995], key=lambda r: r['diamondVsThree'])[:8]:
    print('    seed %s %s %s ratio %.3f (base %.3g up %.3g three %.3g) others: %s' % (r['seed'], r['id'], r['name'], r['diamondVsThree'], r['base'], r['up'], r['three'], ' '.join(sorted(by_seed[r['seed']] - {r['id']}))))

# per card table
cards = collections.defaultdict(list)
for r in rows: cards[(r['id'], r['name'], r['cls'])].append(r)
tab = []
for (cid, name, cls), rs in cards.items():
    xs = [r['upOverBase'] for r in rs]
    tab.append((q(xs, 50), cid, name, cls, len(rs), q(xs, 90), max(xs)))
tab.sort(reverse=True)
print('\nper card (held in >= 5 states), sorted by median up/base: id name class n p50 p90 max')
for m, cid, name, cls, n, p90, mx in tab:
    if n >= 5 and ('--cards' in sys.argv or m >= 2.0 or p90 > 4):
        print('  %s %s %s n=%d p50 %.2f p90 %.2f max %.1f' % (cid, name, cls, n, m, p90, mx))
print('cards with p90 > 4:', ', '.join('%s %s' % (cid, name) for m, cid, name, cls, n, p90, mx in tab if n >= 5 and p90 > 4) or 'none')
print('distinct cards seen', len(tab), '| held in >= 5 states', sum(1 for t in tab if t[4] >= 5))
