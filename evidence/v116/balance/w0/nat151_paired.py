import json
def load(p): return {l['seed']:l for l in json.load(open(p,encoding='utf-8'))['logs']}
r='artifacts/cache/v116/sim116w0/results/'
b=load(r+'V_rec_D3.json'); n=load(r+'F_nat151_150_D3.json'); seeds=sorted(set(b)&set(n))
print('paired',len(seeds),'base wins',sum(b[s]['won'] for s in seeds),'new wins',sum(n[s]['won'] for s in seeds),'identical outcome',sum(b[s]['won']==n[s]['won'] and b[s]['reached']==n[s]['reached'] for s in seeds))
def stats(x):
    off=bought=ever=0
    for s in seeds:
        l=x[s]; had=False
        for st in l['stages']:
            off+=sum(1 for o in (st.get('shelf') or []) if o.get('id')=='C151'); bought+=sum(1 for q in (st.get('bought') or []) if q=='C151')
            had = had or any(c['id']=='C151' for c in st['build'])
        ever+=had
    endw=sum(1 for s in seeds if x[s]['won'] and any(c['id']=='C151' for c in x[s]['finalBuild']))
    return off,bought,ever,endw
print('base first200 (offers, bought, ever held, winners holding at end):',stats(b)); print('new:',stats(n))
