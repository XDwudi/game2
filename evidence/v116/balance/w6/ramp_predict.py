import json,subprocess,sys,re
cfg=json.load(open('DicePrototype/Assets/Game/Data/P0Config.json',encoding='utf-8'))
cur={d['id']:[int(x) for x in d['normalTargets']] for d in cfg['difficulties']}
def r2(x):
    n=int(round(x)); s=str(n); k=len(s)-2
    if k<=0: return n+(n%2)
    q,r=divmod(n,10**k)
    if r*2>=10**k: q+=1
    return q*10**k
def ramp(t,f,start=8):
    out=list(t)
    for i in range(start,25): out[i-1]=r2(t[i-1]*f**((i-start+1)/(24-start+1)))
    return out
base={'D2':'artifacts/cache/v116/w6/out/r0_D2.json','D1':'artifacts/cache/v116/w6/out/r0_D1.json','D3':'artifacts/cache/v116/w5a/out/run300_D3.json','D4':'artifacts/cache/v116/w6/out/r0_D4.json','D5':'artifacts/cache/v116/w6/out/r0_D5.json'}
tier=sys.argv[1]; fs=[float(x) for x in sys.argv[2].split(',')]
for f in fs:
    t=ramp(cur[tier],f)
    out=subprocess.run([sys.executable,'tools/balance_sim/calibrate.py','predict','--fit',base[tier],'--base',base[tier],'--targets',','.join(map(str,t))],capture_output=True,text=True,encoding='utf-8')
    txt=out.stdout+out.stderr
    if len(sys.argv)>3: print(txt[:3000])
    m=re.findall(r'(?i)win[^\n]*',txt)
    print(tier,'f=%.2f'%f,'|',' | '.join(x.strip()[:110] for x in m[:3]))

