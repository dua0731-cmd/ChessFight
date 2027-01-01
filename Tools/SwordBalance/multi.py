# python multi.py <folder> [folder ...]
# how many one use of a skill fells: the kill log's lines of one seat and one skill within 1 s
import re,glob,sys,os,collections
for n in sys.argv[1:]:
    one=collections.defaultdict(collections.Counter)
    for f in sorted(glob.glob(os.path.join(n,'p*.log'))):
        last={}
        def close(k): one[k[1],k[2]][last[k][1]]+=1
        for l in open(f,encoding='utf-8',errors='replace'):
            if not l.startswith('[소드 파이트 처치]'): continue
            if '정리' in l:
                for k in list(last): close(k)
                last.clear();continue
            m=re.search(r'\] (\d+):(\d\d) · .*? ← (\S+?)(?:\(봇\))? (\S+) · (.+?) · \d+ : \d+',l)
            if not m: continue
            t=int(m[1])*60+int(m[2]);k=(m[3],m[4],m[5])
            if k in last and t-last[k][0]<=1: last[k]=(t,last[k][1]+1)
            else:
                if k in last: close(k)
                last[k]=(t,1)
        for k in list(last): close(k)
    print('==',n)
    for (p,w),c in sorted(one.items()):
        if w=='칼': continue
        tot=sum(c.values());print(f"  {p:4} {w:28} 떨어뜨린 사용 {tot:4}  둘 {c[2]:3} ({100*c[2]/tot:.0f}%)  셋 {c[3]:2}  넷 {c[4]}")
