"""Unity YAML helpers for the saved-asset checks (taken from pr/2's test_obstacle_assets and
test_royal_palace_courses, which this branch no longer has since R843)."""
import re


def blocks(text):
    return {m[1]: part for part in re.split(r"(?=^--- !u!)", text, flags=re.M)
            if (m := re.match(r"--- !u!\d+ &(\d+)", part))}


def fields(block):
    return dict(re.findall(r"^  (\w+):[^\S\n]*(.*)$", block, re.M))


def number(value): return int(re.search(r'fileID: (\d+)', value)[1])
def vector(value): return tuple(float(n) for n in re.findall(r'[xyzw]: ([\d.eE+-]+)',value))


def rotate(q, v):
    x,y,z,w=q; a,b,c=v
    tx,ty,tz=2*(y*c-z*b),2*(z*a-x*c),2*(x*b-y*a)
    return (a+w*tx+y*tz-z*ty,b+w*ty+z*tx-x*tz,c+w*tz+x*ty-y*tx)


def transform(records, tid, point=(0,0,0)):
    f=fields(records[str(tid)])
    scaled=tuple(a*b for a,b in zip(point,vector(f['m_LocalScale'])))
    p=tuple(a+b for a,b in zip(rotate(vector(f['m_LocalRotation']),scaled),vector(f['m_LocalPosition'])))
    parent=number(f['m_Father'])
    return transform(records,parent,p) if parent else p
