# T11: how strong are 1 / 2 / 3 one-star copies of C45 and C93 (stage power, same states), and the diamond candidates.
import json, sys, io, collections
sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')
R = r'E:\agent_workspace\gpt\game2\artifacts\cache\v116\sim116w0\results'
def load(name):
    out = collections.defaultdict(dict)
    for l in open(R + '\\' + name, encoding='utf-8'):
        r = json.loads(l)
        if 'pair' in r and not r.get('error'): out[(r['pair'], r['stars'])][r['seed']] = r['stageMean']
    return out
def q(xs, p):
    xs = sorted(xs); return xs[min(len(xs) - 1, int(len(xs) * p / 100))] if xs else float('nan')
def ratio(a, b):
    return [a[s] / b[s] for s in a if s in b and b[s] > 0]
p30 = load('T11_p30.jsonl')
for c in ('C45', 'C93'):
    one = p30[(c, '1')]; two = p30[(c + ',' + c, '1,1')]; three = p30[(c + ',' + c + ',' + c, '1,1,1')]
    d30 = p30[(c, '2')]
    print(c, 'states', len(one))
    for name, x in (('two one-star vs one', ratio(two, one)), ('three one-star vs one', ratio(three, one)), ('diamond x30 vs one', ratio(d30, one)), ('diamond x30 vs three one-star', ratio(d30, three))):
        print('   %-32s p10 %.2f p50 %.2f p90 %.2f max %.1f' % (name, q(x, 10), q(x, 50), q(x, 90), max(x)))
    for f, lab in (('T11_p9.jsonl', 'x9'), ('T11_p27.jsonl', 'x27'), ('T11_u4.jsonl', 'unique x4')):
        try:
            d = load(f)
            a = d[(c, '2')]; b = d[(c, '1')]
            x = ratio(a, b); y = ratio(a, three)
            print('   diamond %-9s vs one: p10 %.2f p50 %.2f p90 %.2f max %.1f | vs three one-star: p50 %.2f p90 %.2f' % (lab, q(x, 10), q(x, 50), q(x, 90), max(x), q(y, 50), q(y, 90)))
        except Exception as e:
            print('   ', lab, 'not available yet', type(e).__name__)
