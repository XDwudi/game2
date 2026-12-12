# One-paragraph endless summary per run JSON (summary.endless written by the trial simulator).
import json, sys, io, glob
sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')
for pat in sys.argv[1:]:
    for p in sorted(glob.glob(pat)):
        d = json.load(open(p, encoding='utf-8')); e = (d.get('summary') or {}).get('endless')
        if not e: continue
        w0 = d.get('w0') or {}
        print('\n%s | g=%s q=%s | runs %s main wins %s capped %s' % (p.split('\\')[-1], w0.get('endless.g'), w0.get('endless.q'), e['runs'], e['mainWins'], e['capped']))
        print('  groups cleared: median %s p90 %s max %s | histogram %s' % (e['groupsClearedMedian'], e['groupsClearedP90'], e['groupsClearedMax'], e['groupsClearedHistogram']))
        print('  by group (reached, pass%, power/target median):', ' | '.join('%d: %d, %.0f%%, %.2f' % (g['group'], g['reached'], g['passPct'], pg.get('powerOverTargetMedian') or 0) for g, pg in zip(e['byGroup'], e['powerOverTargetByGroup'])))
        print('  stop kinds %s | enchants per card at stop: mean %.2f, >=2: %.0f%%, histogram %s' % (e['stopKinds'], e['enchantsPerCardAtStopMean'], e['cardsWithTwoOrMoreEnchantsPct'], e['enchantsPerCardAtStopHistogram']))
        sm = e.get('stopsByModifier')
        if sm:
            items = sm.items() if isinstance(sm, dict) else [(x.get('id'), x) for x in sm]
            rows = sorted(((v.get('stopped', 0), v.get('faced', 0), k) for k, v in items), reverse=True)
            print('  pool %s | stops by modifier (stopped/faced):' % e.get('pool'), ', '.join('%s %d/%d' % (k, s, f) for s, f, k in rows if f))
        print('  power without enchants / power: p10 %.2f p50 %.2f p90 %.2f | gold at stop median %s | endless L7 %s merges %s' % (e['enchantPowerRatioP10'], e['enchantPowerRatioMedian'], e['enchantPowerRatioP90'], e['goldAtStopMedian'], e['l7Decisions'], e['merges']))
