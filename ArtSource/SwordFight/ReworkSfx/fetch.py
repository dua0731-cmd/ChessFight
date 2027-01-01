"""Download the ElevenLabs takes named by the [tag] in each file name."""
import sys,json,re,os,urllib.request,urllib.parse
from concurrent.futures import ThreadPoolExecutor
out=sys.argv[1]; jobs=[]; seen={}
for f in sys.argv[2:]:
    D=json.load(open(f,encoding="utf-8")); P={g.get("generation_id",g.get("id")):g.get("prompt","") for g in D["generations"]}
    for l in D["generation_links"]:
        tag=re.search(r'\[(\w+?)\]',P[l["generation_id"]]).group(1)
        seen[tag]=seen.get(tag,0)+1
        jobs.append((os.path.join(out,f"{tag}{'abcdefgh'[seen[tag]-1]}.mp3"),l))
def get(j):
    p,l=j
    if os.path.exists(p): return 0
    for u in (l['download_url'],l['fallback_download_url']):
        try:
            d=urllib.request.urlopen(urllib.request.Request(u,headers={'User-Agent':'Mozilla/5.0'}),timeout=30).read()
            open(p,'wb').write(d); return 1
        except Exception as e: err=e
    print(p,err); return 0
with ThreadPoolExecutor(12) as ex: print(len(jobs),'links',sum(ex.map(get,jobs)),'new',len(seen),'tags', {k:v for k,v in seen.items() if v!=2})
