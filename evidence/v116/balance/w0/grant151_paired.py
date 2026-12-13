import json
def load(p): return {l['seed']:l for l in json.load(open(p,encoding='utf-8'))['logs']}
r='artifacts/cache/v116/sim116w0/results/'
b=load(r+'V_rec_D3.json'); c=load(r+'F_grant151_cur_D3.json'); n=load(r+'F_grant151_150_D3.json')
seeds=sorted(set(c)&set(n)&set(b)); print('paired seeds',len(seeds))
for name,x in (('base',b),('grant cur',c),('grant 150',n)):
    w=sum(x[s]['won'] for s in seeds); print(name,'wins',w,'%.1f%%'%(100*w/len(seeds)), 'early', sum(1 for s in seeds if not x[s]['won'] and x[s]['failStage']<8))
# paired differences
import math
for name,x in (('grant cur',c),('grant 150',n)):
    up=sum(1 for s in seeds if x[s]['won'] and not b[s]['won']); dn=sum(1 for s in seeds if not x[s]['won'] and b[s]['won']); print(name,'vs base: +%d -%d'%(up,dn))
up=sum(1 for s in seeds if n[s]['won'] and not c[s]['won']); dn=sum(1 for s in seeds if not n[s]['won'] and c[s]['won']); print('150 vs cur: +%d -%d'%(up,dn))
# stage-3 and stage-6 power over target medians
import statistics as st
for name,x in (('base',b),('grant cur',c),('grant 150',n)):
    for k in (1,3,6,9):
        v=[x[s]['stages'][k-1]['handMeanOverTarget']*x[s]['stages'][k-1]['subsBudget'] for s in seeds if len(x[s]['stages'])>=k]
        print(name,'stage',k,'power/target median %.2f'%st.median(v), end=' | ')
    print()
