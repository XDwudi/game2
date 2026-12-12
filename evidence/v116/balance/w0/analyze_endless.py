# W0 trial T7/T8: endless summary of a run JSON made with endless.on=1.
import json, sys, io, collections
sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')
d = json.load(open(sys.argv[1], encoding='utf-8'))
logs = d['logs']
def q(xs, p):
    xs = sorted(xs); return xs[min(len(xs) - 1, int(len(xs) * p / 100))] if xs else float('nan')
w = [l for l in logs if l.get('mainWon')]
print(sys.argv[1].split('\\')[-1], 'runs', len(logs), 'main wins', len(w))
keys = sorted(k for k in w[0].keys() if k.lower().startswith('endless') or k in ('mainWon',)) if w else []
print('endless keys in a log:', keys)
s = d.get('summary', {})
for k in sorted(s.keys()):
    if 'ndless' in k or k == 'w0c':
        print('summary.' + k, json.dumps(s[k], ensure_ascii=False)[:1800])
g = [l.get('endlessGroupsCleared', 0) for l in w]
print('groups cleared: p10 %s p25 %s p50 %s p75 %s p90 %s max %s' % (q(g, 10), q(g, 25), q(g, 50), q(g, 75), q(g, 90), max(g) if g else None))
print('distribution:', dict(sorted(collections.Counter(g).items())))
st = [l.get('endlessStopStage', 0) for l in w]
print('stop stage (endless stage number): p50 %s p90 %s max %s; capped runs %d' % (q(st, 50), q(st, 90), max(st) if st else None, sum(1 for l in w if l.get('endlessCapped'))))
kind = collections.Counter((x - 1) % 3 for x in st if x)
print('stopped on: normal %d pressure %d boss %d' % (kind[0], kind[1], kind[2]))
for name in ('endlessEnchantCounts', 'endlessEnchantsPerCard', 'endlessStopEnchants'):
    xs = [c for l in w for c in (l.get(name) or [])]
    if xs: print(name, 'per card distribution:', dict(sorted(collections.Counter(xs).items())), 'mean %.2f' % (sum(xs) / len(xs)))
for name in ('endlessNoEnchantPowerRatio', 'endlessPowerWithoutEnchants', 'endlessEnchantShare'):
    xs = [l[name] for l in w if l.get(name) is not None]
    if xs: print(name, 'p10 %.3f p50 %.3f p90 %.3f' % (q(xs, 10), q(xs, 50), q(xs, 90)))
gold = [l.get('endlessStopGold') for l in w if l.get('endlessStopGold') is not None]
if gold: print('gold at stop: p50 %s p90 %s' % (q(gold, 50), q(gold, 90)))
# first group clear rate among main winners
print('cleared >=1 group: %.0f%%, >=2: %.0f%%, >=3: %.0f%%, >=5: %.0f%%' % tuple(100 * sum(1 for x in g if x >= k) / max(1, len(g)) for k in (1, 2, 3, 5)))
