"""The water garden pilot's report (AI bot pilot, 2026-12-05): how the smart bots crossed the royal water garden.

Usage:
  python pilot_report.py <runs folder> [--out report.md] [--title text]

Reads every match log (pr_*.jsonl) under the folder (a run_bots.py run: i0/, i1/, ...) written with -botPilot garden
and prints Markdown: how many bots got through and how fast (by skill), how long each beat took, where they fell,
each obstacle's tries and failures, how long they waited, the fights (dives, knock-downs, knock-offs, dodges) and
the safety net (stuck, rescued). Standard library only.
"""
import argparse
import collections
import glob
import json
import os
import statistics
import sys

STAGES = ['Plaza', 'Canal', 'Ramp', 'WestLanding', 'Drums', 'EastLanding', 'Lock', 'Dyke', 'Quay', 'Boats', 'GateYard', 'Exit']
KOREAN = {'Plaza': '광장(회전 막대)', 'Canal': '분수 길', 'Ramp': '경사로', 'WestLanding': '드럼 앞', 'Drums': '드럼',
          'EastLanding': '수문 앞', 'Lock': '수문', 'Dyke': '로봇 둑', 'Quay': '선착장', 'Boats': '배', 'GateYard': '정문 마당',
          'Exit': '출구'}


def med(values):
    return statistics.median(values) if values else None


def q(values, p):
    if not values:
        return None
    s = sorted(values)
    i = min(len(s) - 1, max(0, int(round(p * (len(s) - 1)))))
    return s[i]


def fmt(v, unit='', nd=0):
    if v is None:
        return '-'
    return f'{v:.{nd}f}{unit}'


def read(path):
    with open(path, encoding='utf-8') as h:
        for line in h:
            line = line.strip()
            if not line:
                continue
            try:
                yield json.loads(line)
            except json.JSONDecodeError:
                continue


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('folder')
    ap.add_argument('--out')
    ap.add_argument('--title', default='수로 정원 시범')
    ap.add_argument('--no-tells', action='store_true', help='leave out the "## 로봇 티" section (tells.py)')
    a = ap.parse_args()
    files = sorted(glob.glob(os.path.join(a.folder, '**', 'pr_*.jsonl'), recursive=True))
    matches = []
    bots = []                    # one row a bot a match
    keys = collections.defaultdict(lambda: collections.Counter())
    waits = collections.defaultdict(list)
    falls_by_stage = collections.Counter()
    downs_by_kind = collections.Counter()    # bot_down by the fallen one's social kind
    downs_by_stage = collections.Counter()   # bot_down by its stage
    fights = collections.Counter()
    fights_by_style = collections.defaultdict(collections.Counter)
    stage_time = collections.defaultdict(list)
    safety = collections.Counter()
    problems = collections.Counter()
    social_rows = []             # one row a bot a match: the person layer's counts (smart_summary s_*)
    social_matches = []          # one row a match: the totals against the Stage 1 targets
    soc_events = collections.Counter()
    for f in files:
        start = end = brain = None
        info = {}
        stage_at = {}
        spent = collections.defaultdict(lambda: collections.Counter())
        last_stage = {}
        done = {}
        summary = {}
        rescued = collections.Counter()   # the safety net's teleports a bot: a rescued bot did not cross on its own
        contacts = collections.defaultdict(list)   # (bot, victim) -> times of its hits (tackle, grab, headbutt)
        acts = collections.defaultdict(list)       # bot -> its soc_start / soc_end (t, ev, act, s, on, why)
        dunks_any = rescues_n = 0
        butt_on = {}                               # victim -> when a headbutt was last pressed on it
        rescue_on, hurts = [], []                  # (t, rescuer, captor); (t, hurt one, by) for knock-downs and grabs
        rescue_kinds = collections.Counter()       # soc_rescue kind: hold / harass
        downs = collections.defaultdict(list)      # bot -> times its body went limp (any cause)
        botdown = collections.defaultdict(list)    # bot -> bot_down times (a headbutt landed if one follows within 1.2 s)
        hits, butts = [], []                       # (t, by, on): landed tackles and grabs; headbutt presses
        for e in read(f):
            ev = e.get('ev')
            t = e.get('t', 0)
            if ev and ev.startswith('soc_'):
                soc_events[ev] += 1
            if ev == 'soc_dunk':
                dunks_any += 1
            elif ev == 'soc_rescue':
                rescues_n += 1
                rescue_on.append((t, e.get('bot'), e.get('captor')))
                rescue_kinds[e.get('kind') or '?'] += 1
            elif ev in ('soc_start', 'soc_end'):
                acts[e.get('bot')].append((t, ev, e.get('act'), e.get('s'), e.get('on'), e.get('why')))
            elif ev == 'soc_hurt' and e.get('kind') in ('down', 'grab'):
                hurts.append((t, e.get('bot'), e.get('by')))
            elif ev == 'down':
                downs[e.get('bot')].append(t)
            if ev == 'bot_tackle' or ev == 'soc_grab' or (ev == 'soc_skill' and e.get('skill') == 'headbutt'):
                contacts[(e.get('bot'), e.get('victim') or e.get('on'))].append(t)
            if ev == 'soc_skill' and e.get('skill') == 'headbutt' and e.get('on'):
                butt_on[e['on']] = t
                butts.append((t, e.get('bot'), e['on']))
            if ev in ('bot_tackle', 'soc_grab'):
                hits.append((t, e.get('bot'), e.get('victim') or e.get('on')))
            if ev == 'bot_down':
                botdown[e.get('bot')].append(t)
            if ev == 'match_start':
                start = e
            elif ev == 'brain_info':
                brain = e
                for p in e.get('garden_problems') or []:
                    problems[p] += 1
            elif ev == 'bot_info':
                info[e['bot']] = e
            elif ev == 'bot_stage':
                b = e['bot']
                if b in last_stage and last_stage[b] in STAGES:
                    spent[b][last_stage[b]] += t - stage_at[b]
                last_stage[b] = e.get('to')
                stage_at[b] = t
            elif ev == 'garden_done':
                done[e['bot']] = e
            elif ev == 'smart_summary':
                summary[e['bot']] = e
            elif ev == 'bot_go':
                keys[e.get('at')]['go'] += 1
            elif ev == 'bot_fail':
                keys[e.get('key')]['fail'] += 1
            elif ev == 'bot_land':
                keys[e.get('at')]['land_ok' if e.get('made') else 'land_miss'] += 1
            elif ev == 'bot_wait':
                waits[e.get('at')].append(e.get('s', 0))
            elif ev == 'fall':
                b = e.get('bot')
                falls_by_stage[last_stage.get(b, '?')] += 1
            elif ev in ('bot_dive', 'bot_tackle', 'bot_knockoff', 'bot_dodge', 'bot_down'):
                fights[ev] += 1
                if ev == 'bot_down' and t - butt_on.get(e.get('bot'), -99.0) <= 1.3:
                    fights['bot_down_butt'] += 1   # knocked over by a headbutt pressed on it in the last 1.3 s
                if ev == 'bot_down':
                    downs_by_kind[(info.get(e.get('bot')) or {}).get('social', '?')] += 1
                    downs_by_stage[e.get('stage') or '?'] += 1
                b = e.get('bot')
                if b in info:
                    fights_by_style[info[b].get('style', '?')][ev] += 1
            elif ev == 'bot_carried':
                safety['carried'] += 1
            elif ev in ('stuck', 'rescue'):
                safety[ev] += 1
                safety[ev + ':' + str(last_stage.get(e.get('bot'), '?'))] += 1
                if ev == 'rescue':
                    rescued[e.get('bot')] += 1
            elif ev == 'match_end':
                end = e
        if start is None:
            continue
        matches.append({'file': os.path.basename(f), 'seed': start.get('seed'), 'end': end, 'brain': brain})
        # A feud as the targets count it: 3+ hits by one bot on one bot within 30 s.
        feud_pairs = 0
        for times in contacts.values():
            times.sort()
            if any(times[k + 2] - times[k] <= 30 for k in range(len(times) - 2)):
                feud_pairs += 1
        mrow = {'seed': start.get('seed'), 'feud_pairs': feud_pairs, 'dunks_any': dunks_any, 'rescues_n': rescues_n,
                'rescues_hold': rescue_kinds['hold'], 'rescues_harass': rescue_kinds['harass']}
        # Holds: a Drag act from the grab to its end, or to the captor's own fall (a body that goes limp lets go,
        # RagdollPawn.cs:800-801, but the s2a bot logged the end only once it stood up: every s2_a_v1 "hold over 2 s" was
        # a 0.4-1.2 s hold with the captor knocked down). One over 2 s counts as rescued when a teammate of the held one
        # broke it up (the recording's measure: "broken up by a teammate"; see below).
        def team(b):
            return (info.get(b) or {}).get('team')
        holds = []   # (captor, victim, t0, t1, seconds, why it ended)
        for cap, seq in acts.items():
            for x in seq:
                if x[1] != 'soc_end' or x[2] != 'Drag' or x[3] is None:
                    continue
                t0, t1 = x[0] - x[3], x[0]
                cut = [d for d in downs.get(cap, []) if t0 + .05 < d < t1]
                t1 = min(cut) if cut else t1
                holds.append((cap, x[4], t0, t1, t1 - t0, 'knocked_down' if cut else x[5]))

        # Broken up by a teammate: a teammate of the held one (never the held one itself) touched the captor during the
        # hold - a landed tackle, a grab, a headbutt that knocked it down within 1.2 s, or a knock-down or grab the captor
        # felt from it - or up to 0.3 s after a hold that ended with the captor knocked down or losing its grip (that
        # touch broke it). By a rescuer: that touch came from a bot that had started a rescue on that captor during the
        # hold. (Pass 3 also credited a rescue start whenever the hold later ended knocked down or lost, and a touch 0.3 s
        # after a hold that ended on the captor's own terms: 12/30 in s2_a_v3, 8/30 counted this way.)
        touch = list(hits)
        touch += [(bt, bb, bo) for bt, bb, bo in butts if any(bt <= d <= bt + 1.2 for d in botdown.get(bo, []))]
        touch += [(ht, hby, hb) for ht, hb, hby in hurts if hby]
        holds2 = rescued2 = rescued2r = 0
        for cap, vic, t0, t1, sec, why in holds:
            if sec <= 2:
                continue
            holds2 += 1
            tt = [(x, a) for x, a, b in touch if b == cap and a != vic and team(a) is not None and team(a) == team(vic)
                  and (t0 <= x <= t1 + .05 or (why in ('knocked_down', 'lost_grip') and t0 <= x <= t1 + .3))]
            if tt:
                rescued2 += 1
                rescued2r += any(rb == a and rc == cap and t0 - .1 <= rt <= x for x, a in tt for rt, rb, rc in rescue_on)
        mrow['holds2'], mrow['rescued2'], mrow['rescued2r'] = holds2, rescued2, rescued2r
        hunters = [b for b, i in info.items() if i.get('social') == 'hunter']
        # A chase episode: its acts on one victim (hunt, hold, toy) with gaps under 4 s, first start to last end. Only those
        # acts extend it and any other act (a camp, an emote) closes it (a camp's end stretched chases to 39-97 s); a toy
        # that ended at once where play is not allowed ("not_here" under 0.5 s) is left out.
        chases, chases3, longer, hholds, hlens = 0, 0, 0, 0, []
        for b in hunters:
            seq = sorted(acts.get(b, []), key=lambda x: x[0])
            junk = {k for k in range(1, len(seq)) if seq[k][1] == 'soc_end' and seq[k][2] == 'Toy' and seq[k][5] == 'not_here'
                    and (seq[k][3] or 0) < .5 and seq[k - 1][1] == 'soc_start' and seq[k - 1][2] == 'Toy'}
            seq = [x for k, x in enumerate(seq) if k not in junk and k + 1 not in junk]
            ep_on, ep_t0, ep_t1 = None, 0.0, 0.0
            for x in seq + [(1e9, 'soc_start', None, None, '#end', None)]:
                if x[1] == 'soc_start' or x[4] == '#end':
                    if ep_on is not None and (x[4] != ep_on or x[2] not in ('Hunt', 'Drag', 'Toy') or x[0] - ep_t1 > 4.0):
                        hlens.append(ep_t1 - ep_t0)
                        chases += 9 <= ep_t1 - ep_t0 <= 21
                        # (the recording's chases had 3-8 contacts by the hunter: a long follow without them is not one)
                        hits = sum(1 for ct in contacts.get((b, ep_on), []) if ep_t0 <= ct <= ep_t1 + .3)
                        chases3 += 9 <= ep_t1 - ep_t0 <= 21 and hits >= 3
                        longer += ep_t1 - ep_t0 > 21
                        ep_on = None
                    if ep_on is None and x[2] in ('Hunt', 'Drag', 'Toy') and x[4] is not None:
                        ep_on, ep_t0 = x[4], x[0]
                    if ep_on is not None:
                        ep_t1 = max(ep_t1, x[0])
                elif ep_on is not None and x[4] == ep_on:
                    ep_t1 = max(ep_t1, x[0])
        mrow['n_hunters'], mrow['chases_n'], mrow['chases3_n'], mrow['long_n'], mrow['hlens'] = len(hunters), chases, chases3, longer, hlens
        mrow['hunter_chases'] = chases / max(1, len(hunters))
        mrow['hunter_chases3'] = chases3 / max(1, len(hunters))
        mrow['hunter_long'] = longer / max(1, len(hunters))
        hholds = sum(1 for cap, vic, t0, t1, sec, why in holds if cap in hunters and 1.5 <= sec <= 5)
        mrow['hholds_n'] = hholds
        mrow['hunter_holds'] = hholds / max(1, len(hunters))
        mrow['hunt_med'] = med(hlens) if hlens else None
        for b, i in info.items():
            s = summary.get(b, {})
            d = done.get(b)
            garden_s = s.get('garden_s') if s.get('garden_s', -1) not in (None, -1) else (d.get('seconds') if d else None)
            if garden_s is None and s.get('garden_in') is not None and end is not None:
                garden_s = max(0.0, end.get('clock', 0) - max(0.0, s.get('garden_in') or 0))
            row = {'seed': start.get('seed'), 'bot': b, 'social': i.get('social') or s.get('social') or '?', 'garden_s': garden_s}
            for k in ('s_hunts', 's_grabs', 's_drags', 's_throws', 's_dunks', 's_revenges', 's_attacked', 's_feuds', 's_camps',
                      's_rescues', 's_toys', 's_emotes', 's_skills', 's_hops', 'social_s', 'dives', 'tackles', 'knockoffs'):
                row[k] = s.get(k, 0) or 0
                mrow[k] = mrow.get(k, 0) + row[k]
            social_rows.append(row)
        social_matches.append(mrow)
        for b, i in info.items():
            d = done.get(b)
            s = summary.get(b, {})
            bots.append({'seed': start.get('seed'), 'bot': b, 'skill': i.get('skill'), 'style': i.get('style'),
                         'done': d is not None, 'seconds': d.get('seconds') if d else None,
                         'fails': (d or s).get('fails', 0), 'stage': s.get('stage'), 'rescues': rescued.get(b, 0)})
            for st, sec in spent[b].items():
                stage_time[st].append(sec)

    out = []
    w = out.append
    w(f'# {a.title}')
    w('')
    w(f'- 판 수: {len(matches)} (로그 {len(files)}개, 폴더 `{a.folder}`)')
    reasons = collections.Counter((m['end'] or {}).get('reason', 'unfinished') for m in matches)
    w('- 끝난 이유: ' + ', '.join(f'{k} {v}' for k, v in reasons.most_common()))
    if problems:
        w('- 정원 모델 문제: ' + ', '.join(f'{k} ({v})' for k, v in problems.items()))
    speeds = [(m['end'] or {}).get('sim_per_wall') for m in matches if (m['end'] or {}).get('sim_per_wall')]
    if speeds:
        w(f'- 시뮬레이션 속도: 실제 1초에 게임 {fmt(med(speeds), "초", 2)} (중앙값)')
    w('')
    w('## 통과')
    w('')
    # A rescue teleports a bot to the next checkpoint, so "통과" alone would count it as crossing; the columns after it
    # count only the bots that crossed with no rescue, and the time is theirs.
    w('| 실력 | 봇 | 통과(구조 포함) | 구조 없이 통과 | 그 통과 시간 중앙값 | 25~75% | 안 빠지고 구조 없이 통과 |')
    w('|---|---|---|---|---|---|---|')
    for skill in ('novice', 'average', 'good', None):
        rows = [b for b in bots if skill is None or b['skill'] == skill]
        if not rows:
            continue
        ok = [b for b in rows if b['done']]
        own = [b for b in ok if b['rescues'] == 0]
        secs = [b['seconds'] for b in own if b['seconds'] is not None]
        clean = [b for b in own if b['fails'] == 0]
        name = {'novice': '초보', 'average': '보통', 'good': '고수', None: '전체'}[skill]
        pct = lambda n: f'{n} ({100 * n / len(rows):.0f}%)'
        w(f'| {name} | {len(rows)} | {pct(len(ok))} | {pct(len(own))} | {fmt(med(secs), "초")} | '
          f'{fmt(q(secs, .25), "")}~{fmt(q(secs, .75), "초")} | {pct(len(clean))} |')
    if len(matches) > 1:
        w('')
        w('| 판(시드) | 봇 | 구조 없이 통과 | 구조 횟수 | 그 통과 시간 중앙값 | 떨어짐(정원) |')
        w('|---|---|---|---|---|---|')
        for m in sorted(matches, key=lambda m: m['seed'] or 0):
            rows = [b for b in bots if b['seed'] == m['seed']]
            own = [b for b in rows if b['done'] and b['rescues'] == 0]
            secs = [b['seconds'] for b in own if b['seconds'] is not None]
            w(f"| {m['seed']} | {len(rows)} | {len(own)} | {sum(b['rescues'] for b in rows)} | {fmt(med(secs), '초')} | "
              f"{sum(b['fails'] or 0 for b in rows)} |")
    stuck_at = collections.Counter(b['stage'] for b in bots if not b['done'])
    if stuck_at:
        w('')
        w('못 지나간 봇이 끝에 있던 곳: ' + ', '.join(f'{KOREAN.get(k, k)} {v}' for k, v in stuck_at.most_common()))
    w('')
    w('기준(1단계 경로 봇, 48판): 정원을 한 번도 안 빠지고 지나간 봇 0%, 정원 통과 중앙값 257.6초.')
    w('')
    w('## 구간별')
    w('')
    w('| 구간 | 머문 시간 중앙값 | 90% | 떨어짐 |')
    w('|---|---|---|---|')
    for st in STAGES:
        ts = stage_time.get(st, [])
        if not ts and not falls_by_stage.get(st):
            continue
        w(f'| {KOREAN[st]} | {fmt(med(ts), "초", 1)} | {fmt(q(ts, .9), "초", 1)} | {falls_by_stage.get(st, 0)} |')
    w('')
    w('## 장애물별 (시도 = 출발 결정, 실패 = 그 뒤 8초 안에 빠짐)')
    w('')
    w('| 장애물 | 시도 | 실패 | 성공률 | 착지 성공/실패 | 기다림 횟수 | 기다림 중앙값 |')
    w('|---|---|---|---|---|---|---|')
    names = sorted(set(k for k in keys if k) | set(k for k in waits if k))
    for k in names:
        c = keys.get(k, collections.Counter())
        go, fail = c['go'], c['fail']
        rate = f'{100 * (go - fail) / go:.0f}%' if go else '-'
        land = f"{c['land_ok']}/{c['land_miss']}" if c['land_ok'] or c['land_miss'] else '-'
        ws = waits.get(k, [])
        w(f'| {k} | {go} | {fail} | {rate} | {land} | {len(ws)} | {fmt(med(ws), "초", 1)} |')
    w('')
    w('## 몸싸움')
    w('')
    w(f"- 밀치기 시도 {fights['bot_dive']}, 넘어뜨림 {fights['bot_tackle']}, 물에 빠뜨림 {fights['bot_knockoff']}, "
      f"피함 {fights['bot_dodge']}, 장애물·상대에 넘어짐 {fights['bot_down']} (그중 박치기 {fights['bot_down_butt']})")
    if downs_by_kind:
        w('- 넘어짐 성격별: ' + ', '.join(f'{k} {v}' for k, v in downs_by_kind.most_common()))
        w('- 넘어짐 구간별: ' + ', '.join(f'{k} {v}' for k, v in downs_by_stage.most_common()))
    for style, c in sorted(fights_by_style.items()):
        w(f"- {style}: 밀치기 {c['bot_dive']}, 넘어뜨림 {c['bot_tackle']}, 물에 빠뜨림 {c['bot_knockoff']}, 피함 {c['bot_dodge']}")
    if social_rows:
        names_ko = {'hunter': '사냥꾼', 'answerer': '응수형', 'returner': '복귀자', 'joker': '장난꾼', 'racer': '레이서',
                    'novice': '초보형', 'bystander': '구경꾼', 'timid': '소심', None: '전체'}
        w('')
        w('## 사람 행동')
        w('')
        w('성격별 합계 (봇 한 명 한 판이 한 줄). 복수 = 넘어뜨린 상대를 10초 안에 되갚음 / 아는 상대에게 넘어진 횟수.')
        w('')
        w('| 성격 | 봇·판 | 쫓기 | 잡기 | 물로 끌기 | 던지기 | 손으로 빠뜨림 | 복수/넘어짐 | 집착 | 길목 | 구하기 | 놀리기 | 감정표현 | 스킬 | 다이빙 뛰기 | 사회 행동 시간 비율 |')
        w('|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|')
        for kind in ('hunter', 'answerer', 'returner', 'joker', 'racer', 'novice', 'bystander', 'timid', None):
            rows = [r for r in social_rows if kind is None or r['social'] == kind]
            if not rows:
                continue
            S = lambda k: sum(r[k] for r in rows)
            gs = sum((r['garden_s'] or 0) for r in rows)
            share = f"{100 * S('social_s') / gs:.0f}%" if gs > 0 else '-'
            w(f"| {names_ko.get(kind, kind)} | {len(rows)} | {S('s_hunts')} | {S('s_grabs')} | {S('s_drags')} | {S('s_throws')} | "
              f"{S('s_dunks')} | {S('s_revenges')}/{S('s_attacked')} | {S('s_feuds')} | {S('s_camps')} | {S('s_rescues')} | "
              f"{S('s_toys')} | {S('s_emotes')} | {S('s_skills')} | {S('s_hops')} | {share} |")
        w('')
        w('판별 목표 대비 (괄호 = 목표; 수정 지시로 감정표현은 판당 1~2개, 사냥꾼은 팀당 1명).')
        w('')
        w('| 판(시드) | 잡기 (10+) | 물로 끌기 (3+) | 손으로 빠뜨림 (1+) | 복수 사냥꾼+복귀자 (절반+) | 집착 쌍 (1+) | 길목 (1+) | 감정표현 (1~2) | 스킬 | 사냥꾼 시간 (20~40%) | 레이서 시간 (<10%) |')
        w('|---|---|---|---|---|---|---|---|---|---|---|')
        for m in sorted(social_matches, key=lambda m: m['seed'] or 0):
            rows = [r for r in social_rows if r['seed'] == m['seed']]
            hr = [r for r in rows if r['social'] in ('hunter', 'returner')]
            rv, at = sum(r['s_revenges'] for r in hr), sum(r['s_attacked'] for r in hr)

            def share(kind):
                rr = [r for r in rows if r['social'] == kind]
                gs = sum((r['garden_s'] or 0) for r in rr)
                return f"{100 * sum(r['social_s'] for r in rr) / gs:.0f}%" if gs > 0 else '-'
            w(f"| {m['seed']} | {m.get('s_grabs', 0)} | {m.get('s_drags', 0)} | {m.get('s_dunks', 0)} | {rv}/{at} | {m['feud_pairs']} | "
              f"{m.get('s_camps', 0)} | {m.get('s_emotes', 0)} | {m.get('s_skills', 0)} | {share('hunter')} | {share('racer')} |")
        w('')
        w('2a 목표 대비 (persona_calibration.md 4.5, 약 180초 정원 12명 기준). 되갚음 = 넘어진 것 중 10초 안에 그 상대를 친 비율(전원); '
          '추격 = 사냥꾼 한 명의 9~21초 쫓기 수 (대괄호 = 그중 사냥꾼이 3번 이상 친 것, 괄호 = 21초 넘는 것); 잡고 있기 = 사냥꾼 한 명의 1.5~5초 잡기 수; '
          '구하기 = 2초 넘게 잡힌 것 중 잡힌 동안 동료(잡힌 봇 말고)가 잡은 상대를 넘어뜨리거나 잡거나 박치기로 넘어뜨린 수 '
          '(잡은 상대가 넘어지거나 손을 놓쳐 끝난 것은 끝난 뒤 0.3초까지; broken up by a teammate) / 2초 넘게 잡힌 수; '
          '대괄호 = 그중 구하러 간 봇이 끊은 수 (by a rescuer); 괄호 = 구하러 간 수 전체 (괴롭힘 구하기 포함).')
        w('')
        w('| 판(시드) | 되갚음 (30~40%) | 사냥꾼 추격 (3~5) | 쫓기 길이 중앙값 | 사냥꾼 잡고 있기 (1~3) | 잡기 (8~15) | 손으로 물에 (1~3) | '
          '아무 접촉 빠뜨림 (4~8) | 구하기 (~40%) | 감정표현 (0~1) | 스킬 (30~70) | 사냥꾼 시간 (20~30%) | 레이서 시간 (3~8%) | '
          '응수형 시간 (10~20%) | 장난꾼 시간 (15~25%) |')
        w('|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|')
        for m in sorted(social_matches, key=lambda m: m['seed'] or 0):
            rows = [r for r in social_rows if r['seed'] == m['seed']]
            rv, at = sum(r['s_revenges'] for r in rows), sum(r['s_attacked'] for r in rows)

            def share2(kind):
                rr = [r for r in rows if r['social'] == kind]
                gs = sum((r['garden_s'] or 0) for r in rr)
                return f"{100 * sum(r['social_s'] for r in rr) / gs:.0f}%" if gs > 0 else '-'
            hm = f"{m['hunt_med']:.1f}초" if m.get('hunt_med') is not None else '-'
            ch = f"{m['hunter_chases']:.1f} [{m['hunter_chases3']:.1f}] (+{m['hunter_long']:.1f})"
            w(f"| {m['seed']} | {rv}/{at} ({100 * rv / at:.0f}%) | {ch} | {hm} | {m['hunter_holds']:.1f} | "
              f"{m.get('s_grabs', 0)} | {m.get('s_dunks', 0)} | {m['dunks_any']} | {m['rescued2']}/{m['holds2']} [{m['rescued2r']}] ({m['rescues_n']}) | "
              f"{m.get('s_emotes', 0)} | {m.get('s_skills', 0)} | {share2('hunter')} | {share2('racer')} | {share2('answerer')} | {share2('joker')} |" if at else
              f"| {m['seed']} | 0/0 | {ch} | {hm} | {m['hunter_holds']:.1f} | {m.get('s_grabs', 0)} | "
              f"{m.get('s_dunks', 0)} | {m['dunks_any']} | {m['rescued2']}/{m['holds2']} [{m['rescued2r']}] ({m['rescues_n']}) | {m.get('s_emotes', 0)} | {m.get('s_skills', 0)} | "
              f"{share2('hunter')} | {share2('racer')} | {share2('answerer')} | {share2('joker')} |")
        if len(social_matches) > 1:
            # The whole batch: rates over all of it (a hunter's counts over all hunters, shares over all of a kind's time).
            ms = social_matches
            T_ = lambda k: sum(m.get(k, 0) or 0 for m in ms)
            rv, at = sum(r['s_revenges'] for r in social_rows), sum(r['s_attacked'] for r in social_rows)
            nh = max(1, T_('n_hunters'))
            hl = [x for m in ms for x in m.get('hlens') or []]

            def share3(kind):
                rr = [r for r in social_rows if r['social'] == kind]
                gs = sum((r['garden_s'] or 0) for r in rr)
                return f"{100 * sum(r['social_s'] for r in rr) / gs:.1f}%" if gs > 0 else '-'
            w(f"| 전체 | {rv}/{at} ({100 * rv / max(1, at):.0f}%) | {T_('chases_n') / nh:.2f} [{T_('chases3_n') / nh:.2f}] "
              f"(+{T_('long_n') / nh:.2f}) | {fmt(med(hl), '초', 1)} | {T_('hholds_n') / nh:.2f} | {T_('s_grabs')} | {T_('s_dunks')} | "
              f"{T_('dunks_any')} | {T_('rescued2')}/{T_('holds2')} [{T_('rescued2r')}] ({T_('rescues_n')}) | {T_('s_emotes')} | "
              f"{T_('s_skills')} | {share3('hunter')} | {share3('racer')} | {share3('answerer')} | {share3('joker')} |")
            h2 = T_('holds2')
            w('')
            w(f"구하기 합계: 동료가 끊음(broken up by a teammate) {T_('rescued2')}/{h2} ({100 * T_('rescued2') / max(1, h2):.0f}%), "
              f"구하러 간 봇이 끊음(by a rescuer) {T_('rescued2r')}/{h2} ({100 * T_('rescued2r') / max(1, h2):.0f}%); "
              f"구하러 간 수 {T_('rescues_n')} (판당 {T_('rescues_n') / len(ms):.1f}; 잡힘 {T_('rescues_hold')}, 괴롭힘 {T_('rescues_harass')}).")
        if soc_events:
            w('')
            w('사람 행동 이벤트: ' + ', '.join(f'{k} {v}' for k, v in sorted(soc_events.items())))
    w('')
    w('## 안전망')
    w('')
    w(f"- 멈춤(20초 진전 없음) {safety['stuck']}, 구조(60초) {safety['rescue']}, 회전 막대에 끼임 {safety['carried']}")
    rest = [(k, v) for k, v in safety.items() if ':' in k]
    if rest:
        w('- 구간별: ' + ', '.join(f'{k} {v}' for k, v in sorted(rest)))
    # The robot tells (Stage 2b, tells.py in this folder): T1-T15, the guard extras and the pace rows.
    if not a.no_tells:
        w('')
        try:
            sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
            import tells
            out.extend(tells.robot_tells_section(a.folder).rstrip('\n').split('\n'))
        except Exception as e:
            w('## 로봇 티')
            w('')
            w(f'(tells.py failed: {type(e).__name__}: {e})')
    text = '\n'.join(out) + '\n'
    if a.out:
        with open(a.out, 'w', encoding='utf-8') as h:
            h.write(text)
    sys.stdout.buffer.write(text.encode('utf-8'))


if __name__ == '__main__':
    main()
