"""把打好的游戏压成一个能发给朋友的包。用法：python tools/pack.py [打包所在文件夹，默认 Builds/ZhuaXiaLiuPai]
里面放游戏和“怎么一起玩.txt”，去掉调试用的 *_DoNotShip 文件夹。压完重新读一遍，确认没坏。"""
import os, sys, zipfile
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); src = os.path.join(root, sys.argv[1] if len(sys.argv) > 1 else 'Builds/ZhuaXiaLiuPai'); out = os.path.join(root, 'Builds', '发给朋友'); os.makedirs(out, exist_ok=True)
to = os.path.join(out, '爪下留牌-联机测试版.zip'); part = to + '.part'; top = '爪下留牌'; n = raw = 0
with zipfile.ZipFile(part, 'w', zipfile.ZIP_DEFLATED, compresslevel=6) as z:
    z.write(os.path.join(root, '文档', '怎么一起玩.txt'), top + '/怎么一起玩.txt')
    for at, dirs, files in os.walk(src):
        dirs[:] = [d for d in dirs if 'DoNotShip' not in d and 'BackUpThisFolder' not in d]
        for f in files:
            if f.endswith(('.pdb', '.log')): continue
            p = os.path.join(at, f); z.write(p, top + '/' + os.path.relpath(p, src).replace('\\', '/')); n += 1; raw += os.path.getsize(p)
with zipfile.ZipFile(part) as z:
    bad = z.testzip(); names = z.namelist(); assert bad is None and top + '/ZhuaXiaLiuPai.exe' in names, bad
os.replace(part, to); print(f'{n} 个文件，{raw >> 20} MB，压完 {os.path.getsize(to) >> 20} MB：{to}')
