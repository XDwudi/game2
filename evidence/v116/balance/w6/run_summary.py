import json,os,statistics as st
RET={'C03','C20','C64','C65','C66','C67','C68','C69','C80','C92','C106','C109','C137','C143','C147'}
def info(p):
    d=json.load(open(p,encoding='utf-8')); L=d['logs']; n=len(L); w=[l for l in L if l['won']]
    early=sum(1 for l in L if not l['won'] and l['failStage']<8)
    fb=lambda l:[(c['id'],c.get('diamond',0)) for c in l['finalBuild']]
    w158=[l for l in w if any(i=='C158' for i,_ in fb(l))]
    both=[l for l in w158 if any(i in RET and dm for i,dm in fb(l))]
    held=[l for l in L if any(c['id']=='C158' for s in l['stages'] for c in s['build'])]
    pot=lambda l: l['stages'][-1]['handMeanOverTarget']*l['stages'][-1]['subsBudget']
    deaths={}
    for l in L:
        if not l['won']: b=(l['failStage']-1)//4; deaths[b]=deaths.get(b,0)+1
    return dict(n=n,wins=len(w),rate=100*len(w)/n,early=100*early/n,w158=len(w158),both=len(both),held=len(held),heldwon=sum(l['won'] for l in held),
                potboth=(st.median([pot(l) for l in both]) if both else None), potrest=st.median([pot(l) for l in w if l not in both]) if w else None, deaths=[deaths.get(b,0) for b in range(6)])
for t,p in (('base cap20','artifacts/cache/v116/w5a/out/run300_D3.json'),('cap16','artifacts/cache/v116/w6/out/r0_D3_cap16.json'),('cap12','artifacts/cache/v116/w6/out/r0_D3_cap12.json'),('r1_D3','artifacts/cache/v116/w6/out/r1_D3.json'),('r1_D4','artifacts/cache/v116/w6/out/r1_D4.json')):
    if not os.path.exists(p): print(t,'not finished'); continue
    i=info(p); print(t, 'wins %d/%d = %.1f%%'%(i['wins'],i['n'],i['rate']), 'early %.1f%%'%i['early'], '| held C158 %d (won %d)'%(i['held'],i['heldwon']), '| winners with C158 %d, +diamond retrigger %d'%(i['w158'],i['both']), '| stage24 score/target median: those %s, rest %s'%(('%.1f'%i['potboth']) if i['potboth'] else '-', ('%.1f'%i['potrest']) if i['potrest'] else '-'), '| deaths by block', i['deaths'])
