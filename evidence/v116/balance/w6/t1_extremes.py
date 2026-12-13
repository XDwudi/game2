import json,sys,io,glob,os,statistics as st
sys.stdout=io.TextIOWrapper(sys.stdout.buffer,encoding='utf-8')
rows=[json.loads(l) for l in open('artifacts/cache/v116/w6/out/T1_real.jsonl',encoding='utf-8') if l.strip()]
c=json.load(open('DicePrototype/Assets/Game/Data/P0Config.json',encoding='utf-8')); nm={x['id']:x['displayName'] for x in c['controllers']}
def build(seed):
    f=glob.glob('artifacts/cache/v116/w5a/out/states_run300_D3/*%d*.json'%seed)
    d=json.load(open(f[0],encoding='utf-8-sig')); st_=d['state'] if 'state' in d else d
    return [nm[x['definitionId']]+('*' if x.get('star')==2 else '') for x in st_['controllers'] if x.get('alive',True)]
print('--- low diamondVsThree without count readers, excluding C45/C93')
for r in rows:
    v=r.get('diamondVsThree')
    if v is not None and v<0.995 and not r.get('countReaders') and r['id'] not in ('C45','C93'): print(' ',r['seed'],r['id'],r['name'],'%.3f'%v)
print('--- lowest with count readers (min by card)')
from collections import defaultdict
m=defaultdict(list)
for r in rows:
    v=r.get('diamondVsThree')
    if v is not None and v<0.995 and r.get('countReaders'): m[(r['id'],r['name'])].append(v)
for k,v in sorted(m.items(), key=lambda kv:min(kv[1]))[:8]: print(' ',k,len(v),'min %.3f'%min(v))
print('--- extreme upgrades (upOverBase > 8)')
big=sorted([r for r in rows if (r.get('upOverBase') or 0)>8], key=lambda r:-r['upOverBase'])
for r in big[:16]: print(' ',r['seed'],r['id'],r['name'],'x%.1f'%r['upOverBase'],'|',' '.join(build(r['seed'])))
print('count >8:',len(big), 'by card:', {k:sum(1 for r in big if r['id']==k) for k in set(r['id'] for r in big)})
has158=lambda r: '回旋镖' in ' '.join(build(r['seed']))
print('of which builds with 回旋镖:', sum(1 for r in big if has158(r)))
