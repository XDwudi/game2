import json,sys,io,glob,statistics as st
sys.stdout=io.TextIOWrapper(sys.stdout.buffer,encoding='utf-8')
d=json.load(open('artifacts/cache/v116/w5a/out/run300_D3.json',encoding='utf-8'))
wins=[l for l in d['logs'] if l['won']]
RET={'C03','C20','C64','C65','C66','C67','C68','C69','C80','C92','C106','C109','C137','C143','C147'}
def fb(l): return [(c['id'],c.get('diamond',0)) for c in l['finalBuild']]
n158=sum(1 for l in wins if any(i=='C158' for i,_ in fb(l)))
both=[l for l in wins if any(i=='C158' for i,_ in fb(l)) and any(i in RET and dm for i,dm in fb(l))]
print('winners',len(wins),'with C158',n158,'with C158 + a diamond retrigger card',len(both))
def pot(l): s=l['stages'][-1]; return s['handMeanOverTarget']*s['subsBudget']
allp=[pot(l) for l in wins]; print('stage-24 power/target median all winners %.1f'%st.median(allp))
if both: print('  those with C158 + diamond retrigger: median %.1f, min %.1f, max %.1f'%(st.median([pot(l) for l in both]),min(pot(l) for l in both),max(pot(l) for l in both)))
rest=[pot(l) for l in wins if l not in both]; print('  the rest: median %.1f, p90 %.1f'%(st.median(rest),sorted(rest)[int(len(rest)*.9)]))
tot=len(d['logs']); h=sum(1 for l in d['logs'] if any(c['id']=='C158' for s in l['stages'] for c in s['build']))
print('runs that ever held C158',h,'of',tot,'; of them won',sum(1 for l in d['logs'] if l['won'] and any(c['id']=='C158' for s in l['stages'] for c in s['build'])))
