import json,statistics as st,sys,io
sys.stdout=io.TextIOWrapper(sys.stdout.buffer,encoding='utf-8')
RET={'C03','C20','C64','C65','C66','C67','C68','C69','C80','C92','C106','C109','C137','C143','C147'}
for tag,p in (('base D3 (p1.1.5 curve)','artifacts/cache/v116/w5a/out/run300_D3.json'),('r1 D3 (f 2.8)','artifacts/cache/v116/w6/out/r1_D3.json'),('r1 D4 (f 2.8)','artifacts/cache/v116/w6/out/r1_D4.json')):
    d=json.load(open(p,encoding='utf-8')); L=d['logs']
    def cls(l):
        ids=[(c['id'],c.get('diamond',0)) for c in l['finalBuild']] if l['won'] else [(c['id'],c.get('diamond',0)) for c in l['stages'][-1]['build']]
        a=any(i=='C158' for i,_ in ids); b=any(i in RET and dm for i,dm in ids)
        return ('both' if a and b else 'C158 only' if a else 'retrigger diamond only' if b else 'neither')
    pot=lambda l: l['stages'][-1]['handMeanOverTarget']*l['stages'][-1]['subsBudget']
    print(tag)
    for k in ('both','C158 only','retrigger diamond only','neither'):
        g=[l for l in L if cls(l)==k]; w=[l for l in g if l['won']]
        print('   %-24s runs %3d  won %3d (%s)  stage-24 score/target of winners: median %s'%(k,len(g),len(w),('%.0f%%'%(100*len(w)/len(g))) if g else '-', ('%.1f'%st.median([pot(l) for l in w])) if w else '-'))
