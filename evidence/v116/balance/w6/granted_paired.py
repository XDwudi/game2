import json,os,statistics as st
def load(p): return {l['seed']:l for l in json.load(open(p,encoding='utf-8'))['logs']}
W='artifacts/cache/v116/w6/out/'
base=load(W+'r2_D3.json') if os.path.exists(W+'r2_D3.json') else None
if base:
    L=list(base.values()); n=len(L); w=sum(l['won'] for l in L); e=sum(1 for l in L if not l['won'] and l['failStage']<8)
    print('r2_D3 wins %d/%d = %.1f%%, early %.1f%%'%(w,n,100*w/n,100*e/n))
for g in ('g_C95','g_C01','g_C97','g_C46','g_C95one','g_C20'):
    p=W+g+'.json'
    if not os.path.exists(p): print(g,'not finished'); continue
    x=load(p); seeds=sorted(set(x)&set(base)) if base else sorted(x)
    wx=sum(x[s]['won'] for s in seeds); wb=sum(base[s]['won'] for s in seeds) if base else None
    up=sum(1 for s in seeds if x[s]['won'] and not base[s]['won']) if base else None; dn=sum(1 for s in seeds if not x[s]['won'] and base[s]['won']) if base else None
    held=sum(1 for s in seeds if x[s]['won'] and any(c['id']==g[2:5] for c in x[s]['finalBuild']))
    gold=[x[s]['stages'][min(11,len(x[s]['stages'])-1)]['goldStart'] for s in seeds]
    goldb=[base[s]['stages'][min(11,len(base[s]['stages'])-1)]['goldStart'] for s in seeds] if base else []
    print(g,'paired %d: grant %.1f%% vs base %s  (+%s -%s); winners still holding it %d; gold at stage 12 median %s vs %s'%(len(seeds),100*wx/len(seeds),('%.1f%%'%(100*wb/len(seeds))) if base else '-',up,dn,held,st.median(gold),st.median(goldb) if goldb else '-'))

