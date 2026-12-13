import json,sys,io
sys.stdout=io.TextIOWrapper(sys.stdout.buffer,encoding='utf-8')
want={(5011,'C34'),(5064,'C35'),(5076,'C34'),(5123,'C39'),(5152,'C34'),(5204,'C35')}
old={(r['seed'],r['id'],r['position']):r for r in (json.loads(l) for l in open('artifacts/cache/v116/w6/out/T1_real.jsonl',encoding='utf-8') if l.strip())}
for l in open('artifacts/cache/v116/w6/out/T1_lows_3000.jsonl',encoding='utf-8'):
    r=json.loads(l)
    if (r.get('seed'),r.get('id')) in want and r.get('diamondVsThree') is not None:
        o=old[(r['seed'],r['id'],r['position'])]
        print(r['seed'],r['id'],r['name'],'hands',r['hands'],'diamond/three %.3f (300 hands: %.3f)'%(r['diamondVsThree'],o['diamondVsThree']),'up/base %.3f'%(r['upOverBase'] or 0),'countReaders',r.get('countReaders'))
