import json,io,sys
src=json.load(open('artifacts/cache/v116/w6/p116_base.json',encoding='utf-8'))
def r2(x):
    n=int(round(x)); s=str(n); k=len(s)-2
    if k<=0: return n+(n%2)
    q,r=divmod(n,10**k)
    if r*2>=10**k: q+=1
    return q*10**k
def down2(x):
    n=int(x); s_=str(n); k=len(s_)-2
    return n-(n%2) if k<=0 else (n//10**k)*10**k
def ramp(t,f,start=8):
    """Stages before `start` keep their targets; from `start` on the cumulative factor grows geometrically to f at
    stage 24. A step may not exceed x2.8 (the shipped validation): a capped stage takes the largest two-digit target
    under the cap and the shortfall is not made up, so the last stage can end below f (printed)."""
    out=list(t)
    for i in range(start,25):
        want=r2(t[i-1]*f**((i-start+1)/(24-start+1)))
        cap=out[i-2]*28//10
        out[i-1]=want if want<=cap else down2(cap)
        assert out[i-1]*100>=out[i-2]*110,(i,out[i-2],out[i-1])
    return out
F=dict(a.split('=') for a in sys.argv[2].split(','))
prev=None
for d in src['difficulties']:
    t=[int(x) for x in d['normalTargets']]; f=float(F[d['id']]); n=ramp(t,f) if f!=1 else t
    assert all(b>=a for a,b in zip(n,n[1:])), (d['id'],'not rising')
    for i in (2,5,8,11,14,17,20,23): assert n[i]%20==0,(d['id'],i+1,n[i])
    assert all(x%2==0 for x in n)
    if prev: assert all(b>=a for a,b in zip(prev,n)),(d['id'],'below the tier before',[ (i+1,a,b) for i,(a,b) in enumerate(zip(prev,n)) if b<a])
    prev=n; d['normalTargets']=[str(x) for x in n]
    print(d['id'],'f',f,'stage 12/18/24:',n[11],n[17],n[23],'| reached x%.2f at stage 24'%(n[23]/t[23]),'| capped steps:',[i+1 for i in range(1,24) if n[i]*10>n[i-1]*27])
io.open(sys.argv[1],'w',encoding='utf-8',newline='\n').write(json.dumps(src,ensure_ascii=False,indent=2)+'\n')
