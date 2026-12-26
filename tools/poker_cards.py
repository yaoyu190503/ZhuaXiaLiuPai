"""二十一点用的 52 张扑克牌，画成一整张大图：13 列（A 到 K），4 行（爪印、鱼、骨头、铃铛）。要 Pillow 和 Noto Serif SC（开源字体）。
用法：python tools/poker_cards.py Assets/Paws/Shared/Resources/Paws/Cards/Poker.png"""
import sys, math, random
from PIL import Image, ImageDraw, ImageFont
W, H, S = 312, 512, 3   # 一格多大；先画大三倍再缩小，边缘才光滑。贴到牌上会压成牌的比例
CH = 449                # 牌的真实比例是 312×449，纵向最后拉到 512
INK, CREAM, DIM, LAMP, LIGHT, NIGHT = '#17121A', '#F6EAD0', '#E9D9B6', '#F2AE38', '#FFD875', '#263B66'
SUIT = ['#17121A', '#C5321F', '#2B5F45', '#B5670F']; SOFT = ['#4A4356', '#E2634E', '#4C8A68', '#E29A33']
RANKS = ['A', '2', '3', '4', '5', '6', '7', '8', '9', '10', 'J', 'Q', 'K']
font_file = 'C:/Windows/Fonts/NotoSerifSC-VF.ttf'
def font(px, w=900):
    f = ImageFont.truetype(font_file, int(px * S)); f.set_variation_by_axes([w]); return f

class Pen:
    """在一块布上画。at、size、turn 是把 -1 到 1 的小图形放到牌上的哪里。"""
    def __init__(s, d, x, y, k, turn=0, rng=None): s.d, s.x, s.y, s.k, s.c, s.s, s.r = d, x, y, k, math.cos(math.radians(turn)), math.sin(math.radians(turn)), rng or random.Random(3)
    def p(s, a): x, y = a[0] * s.k, a[1] * s.k; return ((s.x + x * s.c - y * s.s) * S, (s.y + x * s.s + y * s.c) * S)
    def poly(s, pts, fill, line=0, ink=INK, rough=.012):
        q = []
        for i, a in enumerate(pts):   # 每条边中间断一下、偏一点，像刀刻出来的
            b = pts[(i + 1) % len(pts)]; q.append(a); n = math.hypot(b[0] - a[0], b[1] - a[1])
            if rough and n > .35: q.append(((a[0] + b[0]) / 2 + s.r.uniform(-rough, rough), (a[1] + b[1]) / 2 + s.r.uniform(-rough, rough)))
        q = [s.p(a) for a in q]
        if line:
            w = line * s.k * S
            s.d.line(q + [q[0], q[1]], fill=ink, width=int(w * 2), joint='curve')
            for a in q: s.d.ellipse([a[0] - w, a[1] - w, a[0] + w, a[1] + w], fill=ink)
        if fill: s.d.polygon(q, fill=fill)
    def oval(s, x, y, rx, ry, fill, line=0, turn=0, n=15, ink=INK):
        c, t = math.cos(math.radians(turn)), math.sin(math.radians(turn)); s.poly([(x + rx * math.cos(a) * c - ry * math.sin(a) * t, y + rx * math.cos(a) * t + ry * math.sin(a) * c) for a in (i / n * math.tau for i in range(n))], fill, line, ink, 0)

def paw(p, c, line=0):
    toes = [(-.72, -.12, .22, .30, -24), (-.28, -.58, .23, .32, -8), (.28, -.58, .23, .32, 8), (.72, -.12, .22, .30, 24)]; pad = [(0, -.10), (.42, .10), (.66, .50), (.58, .86), (.20, .78), (0, .84), (-.20, .78), (-.58, .86), (-.66, .50), (-.42, .10)]
    if line:
        for t in toes: p.oval(*t[:4], None, line, t[4])
        p.poly(pad, None, line)
    for t in toes: p.oval(*t[:4], c, 0, t[4])
    p.poly(pad, c)
def fish(p, c, line=0):
    body = [(-.98, .02), (-.70, -.30), (-.25, -.47), (.22, -.36), (.52, -.10), (.98, -.52), (.88, .02), (.98, .56), (.52, .16), (.22, .40), (-.25, .50), (-.70, .32)]
    p.poly(body, c, line); p.oval(-.58, -.08, .085, .085, CREAM); p.poly([(-.28, -.30), (-.20, .02), (-.28, .34), (-.34, .34), (-.27, .02), (-.34, -.30)], CREAM, 0, INK, 0)
    for x in (.02, .24): p.poly([(x, -.20), (x + .07, .03), (x, .24), (x - .045, .24), (x + .02, .03), (x - .045, -.20)], CREAM, 0, INK, 0)
def bone(p, c, line=0):
    parts = lambda f, l: ([p.oval(x, y, .27, .27, f, l) for x, y in ((-.70, -.20), (-.70, .22), (.70, -.20), (.70, .22))], p.poly([(-.68, -.19), (0, -.14), (.68, -.19), (.68, .21), (0, .16), (-.68, .21)], f, l))
    if line: parts(None, line)
    parts(c, 0)
def bell(p, c, line=0):
    body = [(-.13, -.86), (.13, -.86), (.42, -.62), (.55, -.20), (.60, .26), (.84, .52), (.84, .64), (-.84, .64), (-.84, .52), (-.60, .26), (-.55, -.20), (-.42, -.62)]
    if line: p.oval(0, .78, .19, .19, None, line); p.poly(body, None, line)
    p.oval(0, .76, .19, .19, c); p.poly(body, c); p.poly([(-.62, .33), (.62, .33), (.66, .41), (-.66, .41)], CREAM, 0, INK, 0); p.poly([(-.30, -.48), (-.18, -.58), (-.30, -.16), (-.38, .14), (-.44, .14)], CREAM, 0, INK, 0)
DRAW = [paw, fish, bone, bell]; TILT = [0, -22, -38, 0]; KEEP = [1, 1.06, 1.0, .98]
def suit(d, i, x, y, k, over=False, line=0, colour=None): DRAW[i](Pen(d, x, y, k * KEEP[i], TILT[i] + (180 if over else 0)), colour or SUIT[i], line)

PIPS = {1: [(0, 0)], 2: [(0, -1), (0, 1)], 3: [(0, -1), (0, 0), (0, 1)], 4: [(-1, -1), (1, -1), (-1, 1), (1, 1)], 5: [(-1, -1), (1, -1), (0, 0), (-1, 1), (1, 1)], 6: [(-1, -1), (1, -1), (-1, 0), (1, 0), (-1, 1), (1, 1)], 7: [(-1, -1), (1, -1), (0, -.5), (-1, 0), (1, 0), (-1, 1), (1, 1)],
        8: [(-1, -1), (1, -1), (0, -.5), (-1, 0), (1, 0), (0, .5), (-1, 1), (1, 1)], 9: [(-1, -1), (1, -1), (-1, -.33), (1, -.33), (0, 0), (-1, .33), (1, .33), (-1, 1), (1, 1)], 10: [(-1, -1), (1, -1), (0, -.67), (-1, -.33), (1, -.33), (-1, .33), (1, .33), (0, .67), (-1, 1), (1, 1)]}

def crown(p, c):
    p.poly([(-.62, -.62), (-.74, -1.24), (-.36, -.92), (0, -1.36), (.36, -.92), (.74, -1.24), (.62, -.62)], LAMP, .055); p.oval(0, -.80, .09, .09, c); p.oval(-.36, -.76, .06, .06, CREAM); p.oval(.36, -.76, .06, .06, CREAM)
def eyes(p, y, dx, r, lid=0):
    for s in (-1, 1):
        p.oval(s * dx, y, r, r * 1.08, CREAM, .035); p.oval(s * dx + .02, y + .02, r * .55, r * .68, INK); p.oval(s * dx + .05, y - .05, r * .20, r * .20, CREAM)
        if lid: p.poly([(s * dx - r * 1.2, y - r * 1.25), (s * dx + r * 1.2, y - r * 1.25), (s * dx + r * 1.2, y - r * (.55 - s * lid)), (s * dx - r * 1.2, y - r * (.55 + s * lid))], INK, 0, INK, 0)
def jack(p, c, soft):   # 狐狸侍从：尖耳朵，贝雷帽压在一边
    for s in (-1, 1): p.poly([(s * .28, -.62), (s * .72, -1.22), (s * .84, -.34)], '#DD6B2F', .055); p.poly([(s * .46, -.66), (s * .68, -1.0), (s * .74, -.46)], INK, 0, INK, 0)
    p.poly([(-.84, -.42), (-.40, -.72), (.40, -.72), (.84, -.42), (.94, .10), (.40, .50), (0, .82), (-.40, .50), (-.94, .10)], '#DD6B2F', .055); p.poly([(-.94, .10), (-.42, .06), (-.14, .26), (.14, .26), (.42, .06), (.94, .10), (.40, .50), (0, .82), (-.40, .50)], CREAM, 0); eyes(p, -.14, .40, .17, .25); p.oval(0, .70, .15, .11, INK)
    p.poly([(-.10, -.66), (.16, -1.02), (.66, -1.12), (1.0, -.84), (.84, -.56), (.40, -.52)], c, .055); p.oval(.62, -1.14, .08, .08, c, .04); p.poly([(.28, -.72), (.62, -.88), (.70, -.80), (.36, -.64)], soft, 0, INK, 0)
def queen(p, c, soft):   # 兔子王后：长耳朵，戴花和小王冠
    for s, t in ((-1, -12), (1, 14)): p.oval(s * .36, -1.05, .20, .56, '#F4EEE2', .055, t); p.oval(s * .36, -1.02, .09, .38, '#E8A9A4', 0, t)
    p.oval(0, 0, .82, .74, '#F4EEE2', .055, 0, 19); eyes(p, -.08, .36, .19)
    for s in (-1, 1): p.oval(s * .54, .24, .15, .09, '#F0B7AE'); [p.poly([(s * .30, .28 + k * .07), (s * .95, .22 + k * .13), (s * .95, .24 + k * .13), (s * .30, .31 + k * .07)], INK, 0, INK, 0) for k in (0, 1)]
    p.poly([(-.10, .18), (.10, .18), (0, .30)], '#C5626A', .02); p.poly([(-.03, .30), (.03, .30), (.03, .42), (.20, .46), (.20, .50), (0, .46), (-.20, .50), (-.20, .46), (-.03, .42)], INK, 0, INK, 0); p.poly([(-.42, -.58), (-.50, -.98), (-.22, -.78), (0, -1.06), (.22, -.78), (.50, -.98), (.42, -.58)], LAMP, .05); p.oval(0, -.72, .07, .07, c)
    for a in range(5): p.oval(.70 + .13 * math.cos(a * math.tau / 5), -.50 + .13 * math.sin(a * math.tau / 5), .10, .10, c, .03)
    p.oval(.70, -.50, .08, .08, LIGHT)
def king(p, c, soft):   # 棕熊国王：圆耳朵，大王冠，两撇胡子
    for s in (-1, 1): p.oval(s * .68, -.62, .25, .25, '#8A5228', .055); p.oval(s * .68, -.60, .13, .13, '#D9A871')
    p.oval(0, 0, .90, .80, '#A2632F', .055, 0, 19); p.oval(0, .30, .46, .36, '#E5C08E', .03); eyes(p, -.12, .38, .15, -.2); p.oval(0, .12, .17, .12, INK)
    for s in (-1, 1): p.poly([(0, .28), (s * .30, .26), (s * .62, .42), (s * .78, .24), (s * .70, .52), (s * .34, .52)], '#4A2B1C', 0)
    p.poly([(-.12, .56), (.12, .56), (0, .64)], '#C5626A', 0, INK, 0); crown(p, c)
FACE = [jack, queen, king]

def card(rank, i):
    im = Image.new('RGB', (W * S, CH * S), CREAM); d = ImageDraw.Draw(im); rng = random.Random(rank * 7 + i); c, soft = SUIT[i], SOFT[i]
    if rank >= 10:   # 人头牌：上半张和下半张一样，转半圈
        half = Image.new('RGB', im.size, CREAM); h = ImageDraw.Draw(half); L, T = 90, 34; h.rectangle([L * S, T * S, (W - L) * S, CH * S], fill=LAMP if rank == 12 else NIGHT if rank == 10 else soft)
        for k in range(46): x, y = rng.uniform(L + 4, W - L - 6), rng.uniform(T + 4, CH / 2); n = rng.uniform(6, 13); h.polygon([(x * S, y * S), ((x + 2.4) * S, (y + n * .4) * S), ((x + 1) * S, (y + n) * S), ((x - 1.4) * S, (y + n * .5) * S)], fill=LIGHT if rank == 12 else '#4C66A0' if rank == 10 else c)
        cx, cy = W / 2, 146; q = Pen(h, cx, cy, 52, 0, rng); q.poly([(-1.30, 1.5), (-1.12, .84), (-.46, .60), (.46, .60), (1.12, .84), (1.30, 1.5)], c, .055); q.poly([(-.44, .60), (0, 1.22), (.44, .60)], CREAM, .045); FACE[rank - 10](q, c, soft); q.poly([(-.30, .86), (0, .98), (.30, .86), (.30, 1.14), (0, 1.02), (-.30, 1.14)], LAMP, .04)
        im.paste(half.crop((0, 0, W * S, CH * S // 2)), (0, 0)); im.paste(im.crop((0, 0, W * S, CH * S // 2)).rotate(180), (0, CH * S - CH * S // 2)); d = ImageDraw.Draw(im)
        a = [(L, T), (W - L, T), (W - L, CH - T), (L, CH - T)]; d.line([(x * S, y * S) for x, y in a + [a[0], a[1]]], fill=INK, width=int(4.2 * S), joint='curve'); d.line([(L * S, CH * S / 2 + 6 * S), ((W - L) * S, CH * S / 2 - 6 * S)], fill=INK, width=int(5 * S))
        for x, y, o in ((W - L - 23, T + 25, False), (L + 23, CH - T - 25, True)): suit(d, i, x, y, 15, o, .26, None); suit(d, i, x, y, 15, o, 0, CREAM if rank != 12 else c)
    elif rank == 0:   # A：灯光底下一个大的
        q = Pen(d, W / 2, CH / 2, 100, 0, rng); q.oval(0, 0, .96, .96, DIM, 0, 0, 24); q.oval(0, 0, .80, .80, LIGHT, .028, 0, 24, LAMP); suit(d, i, W / 2, CH / 2 + (4 if i == 0 else 0), 62, False, .07)
        for k in range(12): a = k / 12 * math.tau + .13; q.poly([(1.06 * math.cos(a - .05), 1.06 * math.sin(a - .05)), (1.24 * math.cos(a), 1.24 * math.sin(a)), (1.06 * math.cos(a + .05), 1.06 * math.sin(a + .05))], LAMP, 0, INK, 0)
    else:
        n = rank + 1; k = 23 if n < 9 else 21
        for x, y in PIPS[n]: suit(d, i, W / 2 + x * 45, CH / 2 + y * 142, k, y > .01)
    f = font(66 if rank != 9 else 60); lab = RANKS[rank]
    corner = Image.new('L', (90 * S, 130 * S), 0); e = ImageDraw.Draw(corner); b = e.textbbox((0, 0), lab, font=f); wide = b[2] - b[0]; glyph = Image.new('L', (wide + 4, b[3] - b[1] + 4), 0); ImageDraw.Draw(glyph).text((2 - b[0], 2 - b[1]), lab, font=f, fill=255)
    room = int(70 * S); tall = int(80 * S); glyph = glyph.resize((min(room, int(glyph.width * tall / glyph.height)), tall), Image.LANCZOS); corner.paste(glyph, ((90 * S - glyph.width) // 2, 14 * S))
    mark = Image.new('RGB', im.size, c); mask = Image.new('L', im.size, 0); mask.paste(corner, (0, 2 * S)); m2 = mask.rotate(180); im.paste(mark, (0, 0), mask); im.paste(mark, (0, 0), m2); d = ImageDraw.Draw(im); suit(d, i, 45, 126, 24); suit(d, i, W - 45, CH - 126, 24, True)
    e = 7; a = [(e, e + 9), (e + 9, e), (W - e - 9, e), (W - e, e + 9), (W - e, CH - e - 9), (W - e - 9, CH - e), (e + 9, CH - e), (e, CH - e - 9)]; d.line([(x * S, y * S) for x, y in a + [a[0], a[1]]], fill=INK if i in (0, 2) else c, width=int(2.4 * S), joint='curve')
    return im.resize((W, H), Image.LANCZOS)

if __name__ == '__main__':
    out = Image.new('RGB', (W * 13, H * 4), CREAM)
    for i in range(4):
        for r in range(13): out.paste(card(r, i), (r * W, i * H))
    out.resize((4096, 2048), Image.LANCZOS).save(sys.argv[1], optimize=True); print(sys.argv[1])
