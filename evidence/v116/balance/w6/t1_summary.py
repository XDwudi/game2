import json,sys,io,statistics as st
from collections import defaultdict
sys.stdout=io.TextIOWrapper(sys.stdout.buffer,encoding='utf-8')
rows=[json.loads(l) for l in open('artifacts/cache/v116/w6/out/T1_real.jsonl',encoding='utf-8') if l.strip()]
print(len(rows), 'rows; keys:', list(rows[0].keys()))
err=[r for r in rows if 'error' in r]; rows=[r for r in rows if 'error' not in r]; print('errors',len(err))
def q(a,p): a=sorted(a); return a[min(len(a)-1,int(len(a)*p))]
byc=defaultdict(list)
for r in rows:
    if r.get('upOverBase') is not None: byc[r['cls']].append(r['upOverBase'])
for c,v in sorted(byc.items()): print(c, len(v), 'p10 %.2f median %.2f p90 %.2f max %.1f'%(q(v,.1),st.median(v),q(v,.9),max(v)))
# per card medians, top 15 and those with p90>6
card=defaultdict(list)
for r in rows:
    if r.get('upOverBase') is not None: card[(r['id'],r['name'],r['cls'])].append(r['upOverBase'])
top=sorted(((st.median(v),q(v,.9),len(v),k) for k,v in card.items() if len(v)>=5),reverse=True)
print('top medians (n>=5):'); [print('  %s %s %s n=%d median %.2f p90 %.2f'%(k[0],k[1],k[2],n,m,p)) for m,p,n,k in top[:14]]
print('p90>6:', [(k[0],k[1],n,round(p,1)) for m,p,n,k in top if p>6])
# diamond vs three
d3=[r for r in rows if r.get('diamondVsThree') is not None]
print('diamond vs three: n',len(d3),'median %.2f'%st.median([r['diamondVsThree'] for r in d3]))
key=[k for k in rows[0].keys() if 'ount' in k or 'reader' in k.lower()]; print('count-reader keys',key)
low=[r for r in d3 if r['diamondVsThree']<0.995]
print('below 0.995:',len(low)); 
from collections import Counter
print(Counter((r['id'],r['name'],bool(r.get(key[0])) if key else None) for r in low).most_common(12))
