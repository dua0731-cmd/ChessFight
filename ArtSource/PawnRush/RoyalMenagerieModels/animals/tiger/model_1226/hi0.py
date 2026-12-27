import sys,os
S=sys.argv[sys.argv.index('--')+1]; sys.argv=sys.argv[:sys.argv.index('--')]; sys.dont_write_bytecode=True
sys.path.insert(0,__import__('os').path.abspath(__file__).replace(chr(92),'/').rsplit('/',2)[0]+'/')
import rm_anim_tiger as M
M.WORK=S+'/work'; M.STILLS=S+'/work/stills'
M.shape_pictures=lambda low:None
M.stage_shape()
