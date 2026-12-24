"""Where the tools find each other: this folder, ../Carved (the tools of the model before this one) and .. (the first ones). Imported before anything of theirs.
Results lie in /tmp/new (the generated models and the wing) and /tmp/b (the body, the sheet, the finished bird)."""
import os, sys
HERE=os.path.dirname(os.path.abspath(__file__)); UP=os.path.dirname(HERE); REPO=os.path.abspath(os.path.join(UP,'..','..','..'))
for p in (UP,os.path.join(UP,'Carved'),HERE):
    if p in sys.path: sys.path.remove(p)
    sys.path.insert(0,p)
