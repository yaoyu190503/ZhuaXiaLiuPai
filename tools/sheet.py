"""把几张截图拼成一张：python tools/sheet.py 输出.png 列数 图1 图2 ..."""
import sys,glob
from PIL import Image
out,cols=sys.argv[1],int(sys.argv[2]); fs=[f for a in sys.argv[3:] for f in (sorted(glob.glob(a)) or [a])]
W=min(1000,2000//cols); ims=[Image.open(f).convert('RGB') for f in fs]; ims=[i.resize((W,i.height*W//i.width)) for i in ims]; H=max(i.height for i in ims)
s=Image.new('RGB',(W*cols,H*((len(ims)+cols-1)//cols)),'#222')
for n,i in enumerate(ims): s.paste(i,((n%cols)*W,(n//cols)*H))
s.save(out)
