"""把打好的游戏压成一个能发出去的包，压完重新读一遍，确认没坏。
给朋友的：python tools/pack.py [打包所在文件夹，默认 Builds/ZhuaXiaLiuPai]，放在 Builds/发给朋友
放发布页的：python tools/pack.py Builds/Release v0.1，放在 Builds/发布，名字和文件夹都用英文，GitHub 会改乱中文文件名
里面放游戏、“怎么一起玩.txt”和字体许可（字体要求随包附上），去掉调试用的 *_DoNotShip 文件夹。"""
import hashlib, os, sys, zipfile
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); src = os.path.join(root, sys.argv[1] if len(sys.argv) > 1 else 'Builds/ZhuaXiaLiuPai'); tag = sys.argv[2] if len(sys.argv) > 2 else None
out = os.path.join(root, 'Builds', '发布' if tag else '发给朋友'); os.makedirs(out, exist_ok=True); top = 'ZhuaXiaLiuPai' if tag else '爪下留牌'
to = os.path.join(out, f'ZhuaXiaLiuPai-{tag}-windows.zip' if tag else '爪下留牌-联机测试版.zip'); part = to + '.part'; n = raw = 0
with zipfile.ZipFile(part, 'w', zipfile.ZIP_DEFLATED, compresslevel=6) as z:
    z.write(os.path.join(root, '文档', '怎么一起玩.txt'), top + '/怎么一起玩.txt')
    z.write(os.path.join(root, 'Assets/Paws/Shared/Resources/Paws/NotoSansSC-LICENSE.txt'), top + '/Font-License-NotoSansSC.txt')
    for at, dirs, files in os.walk(src):
        dirs[:] = [d for d in dirs if 'DoNotShip' not in d and 'BackUpThisFolder' not in d]
        for f in files:
            if f.endswith(('.pdb', '.log')): continue
            p = os.path.join(at, f); z.write(p, top + '/' + os.path.relpath(p, src).replace('\\', '/')); n += 1; raw += os.path.getsize(p)
with zipfile.ZipFile(part) as z:
    bad = z.testzip(); names = z.namelist(); assert bad is None and top + '/ZhuaXiaLiuPai.exe' in names, bad
os.replace(part, to); print(f'{n} 个文件，{raw >> 20} MB，压完 {os.path.getsize(to) >> 20} MB：{to}')
if tag: print('SHA-256', hashlib.sha256(open(to, 'rb').read()).hexdigest())
