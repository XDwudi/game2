# -*- coding: utf-8 -*-
"""Reports on the simulator's `combos` rows (ported in V1.1.5 W5B from the trial copy
artifacts/cache/v115/sim115r4/src/combos_report.py; the `compare` command is new).

Markdown report (one or two files, as in the trial copy):

    python tools/balance_sim/combos_report.py <rows.jsonl> [<rows2.jsonl>] --out report.md [--labels base,new] [--config P0Config.json] [--top 5]

One file: per archetype (entry) and phase, the number of combos, the best / median / worst stage total with the card
lists, stage total / target for the entry's targets, and the average effect of every pool card.
Two files (baseline first, candidate second): the same, side by side, plus the candidate / baseline ratio of the
combos both files have.
addOne entries: the candidates sorted by their gain over the fixed build (by the last file's gain).

Average effect of a pool card = geometric mean of the stage totals of the combos that contain it / geometric mean of
the stage totals of the combos that do not. "Median" is the lower median combo (an actual build, so it has a card list).
Card names come from --config when given, otherwise from the configuration named in the rows file when it can be opened
from the current directory, otherwise from the names the simulator copied from its configuration into the meta line.

Acceptance numbers of docs/specs/v115/UPDATE_PLAN.md section 11 (B09, B11):

    python tools/balance_sim/combos_report.py compare <current.jsonl> <new.jsonl> [--out compare.md] [--json compare.json]

<current.jsonl> = the rows under today's rules (for V1.1.5: artifacts/cache/v115/sim115r4/results/full_base.jsonl, p1.1.4),
<new.jsonl> = the same spec under the new rules (the repository simulator on the frozen configuration, --difficulty D1).
Rows are paired by their identity (entry, phase, role, chosen cards); the ratio of a pair is new stageTotal / current
stageTotal (stage totals, not target ratios: the two files may read different stage targets).

- B09 (section 11; categories of the table in section 3.6): the number of pairs whose ratio is below 0.9 (limit 90), and
  the same count without the three categories B09 names: straight early (straight/E), red late (red/L), same-pip and
  full house early (same/E, fullhouse/E) (limit 20). The other rows of the section 3.6 table (few / pool early, and
  "others") count in the second number.
- B11 (section 11): the best stage total of the same/L rows (8 dice all showing 6, the late fixed cards; "the ceiling
  of the same-pip line") in the new file / the same in the current file (limit: at least 0.95). The per-pair ratios of
  same/L are listed as well.
"""
import argparse
import io
import json
import math
import os
import sys

# ---------------------------------------------------------------------------------------------------------- shared

def load(path):
    meta, rows, errors = {}, [], 0
    with io.open(path, encoding='utf-8-sig') as f:
        for line in f:
            line = line.strip()
            if not line:
                continue
            o = json.loads(line)
            if o.get('type') == 'meta':
                meta = o
            elif 'error' in o:
                errors += 1
            else:
                rows.append(o)
    return meta, rows, errors


def config_names(path):
    with io.open(path, encoding='utf-8-sig') as f:
        cfg = json.load(f)
    return {c['id']: c['displayName'] for c in cfg['controllers']}


def num(x):
    return '{:,.0f}'.format(x)


def gmean(xs):
    xs = [x for x in xs if x > 0]
    return math.exp(sum(math.log(x) for x in xs) / len(xs)) if xs else None


def ratio(a, b, fmt='x%.3f'):
    return fmt % (a / b) if a is not None and b else '-'


def rules_label(meta):
    """The trial copy's files name their candidate switch (cand); the repository's name the configuration and tier."""
    if meta.get('cand'):
        return meta['cand']
    if meta.get('difficulty'):
        return '%s %s' % (meta.get('configVersion', '?'), meta['difficulty'])
    return meta.get('configVersion') or 'current rules'


def describe(label, path, meta, rows, errors):
    extra = []
    if meta.get('cand') or meta.get('candOvr'):
        extra.append('CAND=`%s`%s' % (meta.get('cand', ''), ' CAND_OVR=`%s`' % meta['candOvr'] if meta.get('candOvr') else ''))
    if meta.get('difficulty'):
        extra.append('difficulty %s' % meta['difficulty'])
    return '**%s**: `%s` - %d rows%s, %s hands per row, seed %s%s%s, config `%s` %s (sha256 %s), spec sha256 %s' % (
        label, path, len(rows), ' (+%d failed rows left out)' % errors if errors else '', meta.get('hands', '?'), meta.get('seed', '?'),
        ' per row' if meta.get('seedPerRow') else ' for every row', ''.join(', ' + x for x in extra), meta.get('config', '?'),
        meta.get('configVersion', '?'), (meta.get('configSha256') or '?')[:12], (meta.get('specSha256') or '?')[:12])

# ---------------------------------------------------------------------------------------------------------- report

class Report(object):
    def __init__(self, files, labels, names, top):
        self.files, self.labels, self.names, self.top = files, labels, names, top
        self.out = []

    def card(self, cid, row=None):
        g = (row or {}).get('growth', {}).get(cid)
        return '%s %s%s' % (cid, self.names.get(cid, '?'), ' (g%s)' % g if g else '')

    def cards(self, ids, row=None):
        return ' + '.join(self.card(c, row) for c in ids) if ids else '(none)'

    def mix(self, r, floor=10.0):
        parts = dict(r.get('primaryPct', {}))
        if r.get('scatterPct', 0) > 0:
            parts['scatter'] = parts.get('scatter', 0) + r['scatterPct']
        return ' '.join('%s %.0f%%' % kv for kv in sorted(parts.items(), key=lambda kv: -kv[1]) if kv[1] >= floor)

    def w(self, s=''):
        self.out.append(s)

    def table(self, head, rows):
        self.w('| ' + ' | '.join(head) + ' |')
        self.w('|' + '|'.join(['---'] * len(head)) + '|')
        for r in rows:
            self.w('| ' + ' | '.join(str(c) for c in r) + ' |')
        self.w()

    def run(self):
        self.w('# Combos report')
        self.w()
        for label, (path, meta, rows, errors) in zip(self.labels, self.files):
            self.w('- ' + describe(label, path, meta, rows, errors))
        self.w('- stage total = E[hand] x submissions per stage (3; 2 with 双刃剑 C101). Card effect = geometric mean of the stage totals of the combos with the card / of those without it. Median = the lower median combo.')
        self.w()
        groups, seen = [], set()
        for _, _, rows, _ in self.files:
            for r in rows:
                k = (r['entry'], r['phase'])
                if k not in seen:
                    seen.add(k)
                    groups.append(k)
        for k in groups:
            per = [[r for r in rows if (r['entry'], r['phase']) == k] for _, _, rows, _ in self.files]
            mode = next(g[0]['mode'] for g in per if g)
            (self.add_one if mode == 'addOne' else self.combos)(k, per)
        return '\n'.join(self.out) + '\n'

    def head(self, k, per, kind):
        first = next(g[0] for g in per if g)
        self.w('## %s%s - %s' % (k[0], ' / ' + k[1] if k[1] else '', kind))
        self.w()
        self.w('Build: %d dice, capacity %s, %d submissions per stage; fixed cards: %s' % (first['nDice'], first['capacity'], first['submissions'], self.cards(first['fixed'], first)))
        self.w()
        return first

    def combos(self, k, per):
        first = self.head(k, per, 'combos')
        targets = list(first.get('targets', {}).keys())
        summary, effects, pool = [], {}, []
        for label, g in zip(self.labels, per):
            if not g:
                summary.append([label, '(no rows)'] + [''] * (5 + len(targets)))
                continue
            s = sorted(g, key=lambda r: -r['stageTotal'])
            for which, r in (('best', s[0]), ('median', s[len(s) // 2]), ('worst', s[-1])):
                summary.append([label, which if which != 'best' else 'best of %d' % len(s), num(r['stageTotal']), num(r['mean']), '%.1f / %.1f' % (r['dice'], r['poolDice'])]
                               + ['%.2f' % r['targets'][t]['ratio'] if t in r.get('targets', {}) else '-' for t in targets] + [self.cards(r['chosen'], r), self.mix(r)])
            for r in g:
                for c in r['chosen']:
                    if c not in pool:
                        pool.append(c)
        self.table(['rules', 'combo', 'stage total', 'E[hand]', 'dice / pool dice per hand'] + ['/ %s (%s)' % (t, num(first['targets'][t]['target'])) for t in targets] + ['chosen cards', 'primary hands (>=10%)'], summary)
        # Average effect of each pool card.
        rows = []
        for c in pool:
            line, vals = [self.card(c)], []
            for g in per:
                a = [r['stageTotal'] for r in g if c in r['chosen']]
                b = [r['stageTotal'] for r in g if c not in r['chosen']]
                ga, gb = gmean(a), gmean(b)
                vals.append(ga / gb if ga and gb else None)
                line += ['%d / %d' % (len(a), len(b)), 'x%.3f' % (ga / gb) if ga and gb else '-']
            if len(per) == 2:
                line.append(ratio(vals[1], vals[0]) if vals[0] and vals[1] else '-')
            rows.append((vals[-1] if vals[-1] is not None else -1, line))
        if rows:
            head = ['pool card']
            for label in self.labels:
                head += ['%s: combos with / without' % label, '%s: average effect' % label]
            if len(per) == 2:
                head.append('%s effect / %s effect' % (self.labels[1], self.labels[0]))
            self.w('Average effect of each pool card (sorted by the last column of effects):')
            self.w()
            self.table(head, [line for _, line in sorted(rows, key=lambda x: -x[0])])
        # Matched combos of two files.
        if len(per) == 2 and per[0] and per[1]:
            a = {tuple(sorted(r['chosen'])): r for r in per[0]}
            both = [(a[tuple(sorted(r['chosen']))], r) for r in per[1] if tuple(sorted(r['chosen'])) in a]
            both = [(x, y) for x, y in both if x['stageTotal'] > 0 and y['stageTotal'] > 0]
            if both:
                q = sorted(both, key=lambda p: p[1]['stageTotal'] / p[0]['stageTotal'])
                self.w('%s / %s stage total over the %d combos both files have: geometric mean x%.3f; lowest x%.3f (%s); highest x%.3f (%s).' % (
                    self.labels[1], self.labels[0], len(both), gmean([y['stageTotal'] / x['stageTotal'] for x, y in both]),
                    q[0][1]['stageTotal'] / q[0][0]['stageTotal'], self.cards(q[0][1]['chosen']), q[-1][1]['stageTotal'] / q[-1][0]['stageTotal'], self.cards(q[-1][1]['chosen'])))
                self.w()
        # Top combos of the last file, with the other file's value for the same combo.
        last = per[-1] or per[0]
        if self.top > 0 and len(last) > 3:
            other = {tuple(sorted(r['chosen'])): r for r in per[0]} if len(per) == 2 else {}
            rows = []
            for i, r in enumerate(sorted(last, key=lambda r: -r['stageTotal'])[:self.top]):
                line = [i + 1, self.cards(r['chosen'], r), num(r['stageTotal'])]
                if len(per) == 2:
                    x = other.get(tuple(sorted(r['chosen'])))
                    line += [num(x['stageTotal']) if x else '-', ratio(r['stageTotal'], x['stageTotal']) if x else '-']
                rows.append(line + ['%.2f' % r['targets'][t]['ratio'] if t in r.get('targets', {}) else '-' for t in targets] + [self.mix(r)])
            head = ['#', 'chosen cards', '%s stage total' % self.labels[-1]] + (['%s stage total' % self.labels[0], '%s / %s' % (self.labels[1], self.labels[0])] if len(per) == 2 else []) \
                + ['/ %s' % t for t in targets] + ['primary hands (>=10%)']
            self.w('Top %d combos (%s):' % (len(rows), self.labels[-1]))
            self.w()
            self.table(head, rows)

    def add_one(self, k, per):
        first = self.head(k, per, 'addOne (each candidate added to the fixed build)')
        targets = list(first.get('targets', {}).keys())
        bases = [next((r for r in g if r['role'] == 'base'), None) for g in per]
        line = ['(fixed build alone)']
        for b in bases:
            line += [num(b['stageTotal']) if b else '-', 'x1.000' if b else '-'] + (['%.2f' % b['targets'][t]['ratio'] for t in targets] if b else ['-'] * len(targets))
        cands = []
        for g in per:
            for r in g:
                if r['role'] == 'add' and r['chosen'][0] not in cands:
                    cands.append(r['chosen'][0])
        rows = []
        for c in cands:
            row, gain = [None], None
            for g, b in zip(per, bases):
                r = next((x for x in g if x['role'] == 'add' and x['chosen'][0] == c), None)
                if r is None or b is None or b['stageTotal'] <= 0:
                    row += ['-', '-'] + ['-'] * len(targets)
                    gain = None
                    continue
                gain = r['stageTotal'] / b['stageTotal']
                row += [num(r['stageTotal']), 'x%.3f' % gain] + ['%.2f' % r['targets'][t]['ratio'] for t in targets]
                row[0] = self.card(c, r)
            row[0] = row[0] or self.card(c)
            rows.append((gain if gain is not None else -1, row))
        head = ['candidate']
        for label in self.labels:
            head += ['%s stage total' % label, '%s gain' % label] + ['%s / %s' % (label, t) for t in targets]
        self.w('Sorted by the gain under %s.' % self.labels[-1])
        self.w()
        self.table(head, [line] + [row for _, row in sorted(rows, key=lambda x: -x[0])])


def report_main(argv):
    ap = argparse.ArgumentParser(prog='combos_report.py', description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('rows', nargs='+', help='one rows.jsonl, or two: baseline then candidate')
    ap.add_argument('--out', required=True, help='Markdown file to write')
    ap.add_argument('--labels', default='', help='comma-separated labels of the files (default: the rules each file names, or base / new)')
    ap.add_argument('--config', default='', help='configuration to read the card display names from')
    ap.add_argument('--top', type=int, default=5, help='rows of the top-combos table (0 = none)')
    a = ap.parse_args(argv)
    if len(a.rows) > 2:
        ap.error('one or two rows files')
    files = [(p,) + load(p) for p in a.rows]
    labels = [x for x in a.labels.split(',') if x]
    if len(labels) != len(files):
        labels = [rules_label(m) for _, m, _, _ in files]
        if len(set(labels)) != len(labels):
            labels = ['base', 'new'][:len(files)]
    names, source = {}, 'the meta line of the rows file(s)'
    for _, m, _, _ in files:
        names.update(m.get('cardNames', {}))
    cfg = a.config or next((m.get('config') for _, m, _, _ in files if m.get('config') and os.path.isfile(m.get('config'))), '')
    if cfg:
        names.update(config_names(cfg))
        source = cfg
    text = Report(files, labels, names, a.top).run()
    text = text.replace('# Combos report\n', '# Combos report\n\nCard names from: %s\n' % source, 1)
    with io.open(a.out, 'w', encoding='utf-8', newline='\n') as f:
        f.write(text)
    sys.stdout.write('written %s (%d lines, %s)\n' % (a.out, text.count('\n'), ', '.join('%s: %d rows' % (l, len(f[2])) for l, f in zip(labels, files))))
    return 0

# ---------------------------------------------------------------------------------------------------------- compare

# B09 threshold: "低于现行 0.9 倍" (below 0.9 x the current rules), strictly below, as the trial's count of section 3.6.
B09_RATIO = 0.9
B09_LIMIT_ALL = 90
B09_LIMIT_OTHER = 20
B11_LIMIT = 0.95
# The categories of the section 3.6 table ("来源"), by (entry, phase) of full_c.spec.json. `excluded` = one of the three
# categories B09 leaves out of its second number ("除顺子前期、红组后期、同点与葫芦前期外").
CATEGORIES = [
    ('red-late', '红组后期', {('red', 'L')}, True),
    ('straight-early', '顺子前期', {('straight', 'E')}, True),
    ('few-pool-early', '少交 / 留池前期', {('few', 'E'), ('pool', 'E')}, False),
    ('same-fullhouse-early', '同点 / 葫芦前期', {('same', 'E'), ('fullhouse', 'E')}, True),
]
OTHER = ('other', '其他', None, False)
# B11: "8 骰同点情景的一关得分 ... 搭配试算的 same/L 行".
B11_GROUP = ('same', 'L')


def category(entry, phase):
    for c in CATEGORIES:
        if (entry, phase) in c[2]:
            return c
    return OTHER


def row_key(r):
    return (r['entry'], r['phase'], r.get('role', ''), tuple(sorted(r.get('chosen', []))))


def compare(cur_path, new_path, out_path=None, json_path=None):
    mc, rc, ec = load(cur_path)
    mn, rn, en = load(new_path)
    names = dict(mc.get('cardNames', {}))
    names.update(mn.get('cardNames', {}))
    nm = lambda ids: ' + '.join('%s %s' % (c, names.get(c, '?')) for c in ids) if ids else '(none)'
    lines, warnings = [], []
    w = lines.append

    cur, new = {}, {}
    for rows, d, label in ((rc, cur, 'current'), (rn, new, 'new')):
        for r in rows:
            k = row_key(r)
            if k in d:
                raise SystemExit('compare: the %s file has two rows %s' % (label, k))
            d[k] = r
    keys = [k for k in (row_key(r) for r in rc) if k in new]
    only_cur = [k for k in cur if k not in new]
    only_new = [k for k in new if k not in cur]
    index_moved = sum(1 for k in keys if cur[k].get('row') != new[k].get('row'))
    fixed_differs = sum(1 for k in keys if cur[k].get('fixed') != new[k].get('fixed'))
    for f in ('hands', 'seed', 'seedPerRow'):
        if mc.get(f) != mn.get(f):
            warnings.append('%s differs: current %s, new %s' % (f, mc.get(f), mn.get(f)))
    if mc.get('specSha256') != mn.get('specSha256'):
        warnings.append('the two files were made from different spec files (sha256 %s / %s); pairs are matched by row identity, and a pair whose builds differ in a way the identity does not show (card growth, dice) is still compared'
                        % ((mc.get('specSha256') or '?')[:12], (mn.get('specSha256') or '?')[:12]))
    if ec or en:
        warnings.append('failed rows left out: current %d, new %d' % (ec, en))
    if only_cur or only_new:
        warnings.append('unpaired rows: %d only in the current file, %d only in the new file' % (len(only_cur), len(only_new)))
    if index_moved:
        warnings.append('%d pairs have different row numbers in the two files' % index_moved)
    if fixed_differs:
        warnings.append('%d pairs have different fixed-card lists' % fixed_differs)
    if mn.get('difficulty') and mn.get('difficulty') != 'D1':
        warnings.append('B11 is defined at D1; the new file was run at %s' % mn['difficulty'])
    if len(keys) != 1733:
        warnings.append('B09 is defined on the 1,733 rows of full_c.spec.json; %d rows are paired here, so the counts are not the B09 measurement' % len(keys))

    pairs, zero = [], 0
    for k in keys:
        a, b = cur[k]['stageTotal'], new[k]['stageTotal']
        if a is None or b is None or a <= 0:
            zero += 1
            continue
        pairs.append((k, b / a))
    if zero:
        warnings.append('%d pairs left out of the ratios: the current stage total is 0 or missing' % zero)
    below = [(k, x) for k, x in pairs if x < B09_RATIO]
    below_other = [(k, x) for k, x in below if not category(k[0], k[1])[3]]

    w('# Combos comparison (B09, B11)')
    w('')
    w('- current: ' + describe(rules_label(mc), cur_path, mc, rc, ec))
    w('- new: ' + describe(rules_label(mn), new_path, mn, rn, en))
    w('- pairs: %d (rows matched by entry, phase, role and chosen cards); ratio = new stage total / current stage total' % len(keys))
    for x in warnings:
        w('- WARNING: ' + x)
    w('')
    w('## B09')
    w('')
    w('| measure | count | limit | within |')
    w('|---|---|---|---|')
    w('| pairs below %.2f x current | %d | %d | %s |' % (B09_RATIO, len(below), B09_LIMIT_ALL, 'yes' if len(below) <= B09_LIMIT_ALL else 'no'))
    w('| the same without straight/E, red/L, same/E, fullhouse/E | %d | %d | %s |' % (len(below_other), B09_LIMIT_OTHER, 'yes' if len(below_other) <= B09_LIMIT_OTHER else 'no'))
    w('')
    w('By the categories of UPDATE_PLAN section 3.6:')
    w('')
    w('| category | entry/phase | below / pairs | lowest ratio | left out of the second B09 count |')
    w('|---|---|---|---|---|')
    cat_rows = []
    for c in CATEGORIES + [OTHER]:
        in_c = [(k, x) for k, x in pairs if category(k[0], k[1])[0] == c[0]]
        b_c = [x for k, x in in_c if x < B09_RATIO]
        groups = sorted(set('%s/%s' % (k[0], k[1]) for k, _ in in_c)) if c[2] is None else sorted('%s/%s' % g for g in c[2])
        w('| %s | %s | %d / %d | %s | %s |' % (c[1], ', '.join(groups) if c[2] is not None else 'all other groups', len(b_c), len(in_c),
                                              '%.3f' % min(b_c) if b_c else '-', 'yes' if c[3] else 'no'))
        cat_rows.append({'category': c[0], 'label': c[1], 'below': len(b_c), 'pairs': len(in_c), 'lowest': min(b_c) if b_c else None, 'excludedFromSecondCount': c[3]})
    w('')
    w('Groups with pairs below %.2f:' % B09_RATIO)
    w('')
    w('| entry/phase | below / pairs | lowest ratio | lowest combo | cards most often in the rows below |')
    w('|---|---|---|---|---|')
    groups = []
    for k, _ in pairs:
        g = (k[0], k[1])
        if g not in groups:
            groups.append(g)
    group_rows = []
    for g in groups:
        in_g = [(k, x) for k, x in pairs if (k[0], k[1]) == g]
        b_g = sorted([(x, k) for k, x in in_g if x < B09_RATIO])
        if not b_g:
            continue
        count = {}
        for _, k in b_g:
            for c in k[3]:
                count[c] = count.get(c, 0) + 1
        top = sorted(count.items(), key=lambda kv: (-kv[1], kv[0]))[:5]
        w('| %s/%s | %d / %d | %.3f | %s | %s |' % (g[0], g[1], len(b_g), len(in_g), b_g[0][0], nm(list(b_g[0][1][3])), ', '.join('%s %d' % (names.get(c, c), n) for c, n in top)))
        group_rows.append({'entry': g[0], 'phase': g[1], 'below': len(b_g), 'pairs': len(in_g), 'lowest': b_g[0][0], 'lowestCombo': list(b_g[0][1][3])})
    w('')

    w('## B11 (same/L: 8 dice all showing 6)')
    w('')
    sc = [r for k, r in cur.items() if (k[0], k[1]) == B11_GROUP]
    sn = [r for k, r in new.items() if (k[0], k[1]) == B11_GROUP]
    b11 = None
    if sc and sn:
        bc, bn = max(sc, key=lambda r: r['stageTotal']), max(sn, key=lambda r: r['stageTotal'])
        same_pairs = [x for k, x in pairs if (k[0], k[1]) == B11_GROUP]
        b11 = bn['stageTotal'] / bc['stageTotal'] if bc['stageTotal'] > 0 else None
        w('| measure | value |')
        w('|---|---|')
        w('| best current stage total | %s (%s) |' % (num(bc['stageTotal']), nm(bc['chosen'])))
        w('| best new stage total | %s (%s) |' % (num(bn['stageTotal']), nm(bn['chosen'])))
        w('| **B11 ratio** = best new / best current (limit >= %.2f) | %s, within: %s |' % (B11_LIMIT, '%.3f' % b11 if b11 is not None else '-', 'yes' if b11 is not None and b11 >= B11_LIMIT else 'no'))
        if same_pairs:
            w('| per pair (%d pairs): lowest / geometric mean / highest ratio | %.3f / %.3f / %.3f |' % (len(same_pairs), min(same_pairs), gmean(same_pairs), max(same_pairs)))
            w('| pairs below %.2f | %d |' % (B11_LIMIT, sum(1 for x in same_pairs if x < B11_LIMIT)))
    else:
        w('No same/L rows in %s.' % ('either file' if not sc and not sn else 'the current file' if not sc else 'the new file'))
    w('')
    text = '\n'.join(lines) + '\n'
    sys.stdout.write(text)
    if out_path:
        with io.open(out_path, 'w', encoding='utf-8', newline='\n') as f:
            f.write(text)
    if json_path:
        data = {'current': cur_path, 'new': new_path, 'pairs': len(keys), 'warnings': warnings,
                'b09': {'ratio': B09_RATIO, 'below': len(below), 'limit': B09_LIMIT_ALL, 'belowOther': len(below_other), 'limitOther': B09_LIMIT_OTHER,
                        'categories': cat_rows, 'groups': group_rows},
                'b11': {'ratio': b11, 'limit': B11_LIMIT}}
        with io.open(json_path, 'w', encoding='utf-8', newline='\n') as f:
            json.dump(data, f, ensure_ascii=False, indent=1)
            f.write('\n')
    return 0


def compare_main(argv):
    ap = argparse.ArgumentParser(prog='combos_report.py compare', description='B09 and B11 numbers of two combos files (see the module help).')
    ap.add_argument('current', help='rows under the current rules (V1.1.5: artifacts/cache/v115/sim115r4/results/full_base.jsonl)')
    ap.add_argument('new', help='rows of the same spec under the new rules')
    ap.add_argument('--out', default='', help='also write the Markdown to this file')
    ap.add_argument('--json', default='', help='also write the numbers as JSON')
    a = ap.parse_args(argv)
    return compare(a.current, a.new, a.out or None, a.json or None)


def main():
    if hasattr(sys.stdout, 'reconfigure'):
        sys.stdout.reconfigure(encoding='utf-8')
    argv = sys.argv[1:]
    if argv and argv[0] == 'compare':
        return compare_main(argv[1:])
    return report_main(argv)


if __name__ == '__main__':
    sys.exit(main())
