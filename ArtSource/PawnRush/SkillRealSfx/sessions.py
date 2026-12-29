# Reads the generation results out of this chat's transcript: prompt -> its takes (session, generation), written to sessions.json.
import json,sys,re
kinds={}
for l in open(sys.argv[1],encoding='utf-8'):
    if 'mO8iSDEEuR66FKigRhfC' not in l or 'pending' not in l: continue
    try: o=json.loads(l)
    except Exception: continue
    c=o.get('message',{}).get('content')
    if not isinstance(c,list): continue
    for b in c:
        if b.get('type')!='tool_result': continue
        t=b['content'] if isinstance(b['content'],str) else ''.join(x.get('text','') for x in b['content'])
        try: r=json.loads(t)
        except Exception: continue
        if 'results' not in r or 'pending' not in r: continue
        pr={p['generation_id']:p['prompt'] for p in r['pending']+r.get('media',[])}
        for s in r['results']:
            if s.get('success'):
                g=next(iter(s['credit_costs'])); kinds.setdefault(pr[g],[])
                if [s['session_id'],g] not in kinds[pr[g]]: kinds[pr[g]].append([s['session_id'],g])
json.dump(kinds,open(sys.argv[2],'w'),indent=0)
a=[s for v in kinds.values() for s,_ in v]
print(len(kinds),len(a))
for i in range(0,len(a),20): print(json.dumps(a[i:i+20]))
