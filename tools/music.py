"""背景音乐《打烊以后》：古典加爵士。谱子是自己写的，乐器声也是自己算的，没有用别人的曲子和录音。要 numpy、scipy。
用法：python tools/music.py Assets/Paws/Shared/Resources/Paws/Music/AfterHours.wav
D 小调，一分钟 96 拍，64 小节，2 分 40 秒，首尾相接：
  前奏 4 小节    钢琴分解和弦，像巴赫的前奏曲
  主题 16 小节   钢琴主奏，低音一级一级往下走（巴洛克常用的“悲歌低音”），鼓刷轻轻扫
  中段 16 小节   转到 F 大调，颤音琴主奏，低音提琴一拍一步
  古典段 12 小节 鼓停下，钢琴琶音托着大提琴唱
  主题再现 16 小节，颤音琴在旁边答话，然后回到前奏
每个音写成“音名:几个八分音符”，r 是休止，~ 是前面加一个快速的上方装饰音。"""
import sys, wave
import numpy as np
from scipy.signal import butter, sosfilt

SR = 44100
# ---- 可调 ----
BPM, SWING, ROOM = 96, .625, -10.5         # 速度；摇摆的程度（.5 是平均）；回响比乐器本身轻多少 dB
LEVEL = dict(piano=1.12, comp=.74, bass=.50, vibes=.54, cello=.42, brush=.19, ride=.20, hat=.26)
BARS = 64; BEAT = 60 / BPM; N = round(BARS * 4 * BEAT * SR); rng = np.random.default_rng(1224)

STEP = dict(C=0, D=2, E=4, F=5, G=7, A=9, B=11)
def midi(s):
    n, i = STEP[s[0]], 1
    while s[i] in '#b': n += 1 if s[i] == '#' else -1; i += 1
    return n + 12 * (int(s[i:]) + 1)
def notes(s): return [midi(x) for x in s.split()]
hz = lambda m: 440 * 2 ** ((m - 69) / 12)

# ================= 谱子 =================
# 和弦：低音，左手三个音，低音提琴能走的音，旋律能用的音
C = {
 'Dm6': ('D2', 'F3 B3 E4', 'D F A', 'D E F G A B'), 'A7/C#': ('C#2', 'G3 C#4 E4', 'C# E A', 'A Bb C# D E F G'), 'Dm7/C': ('C2', 'F3 C4 E4', 'C D F A', 'D E F G A C'),
 'G7/B': ('B1', 'F3 B3 E4', 'B D G', 'G A B C D E F'), 'Bbmaj7': ('Bb1', 'F3 A3 D4', 'Bb D F', 'Bb C D E F G A'), 'Dm/A': ('A1', 'F3 A3 D4', 'A D F', 'D E F G A C'),
 'Em7b5': ('E2', 'G3 Bb3 D4', 'E G Bb', 'E F G A Bb C D'), 'A7b9': ('A1', 'G3 Bb3 C#4', 'A C# E G', 'A Bb C# D E F G'), 'Gm7': ('G1', 'F3 Bb3 D4', 'G Bb D', 'G A Bb C D E F'),
 'C7': ('C2', 'E3 Bb3 D4', 'C E G Bb', 'C D E F G A Bb'), 'C13': ('C2', 'E3 Bb3 D4', 'C E G', 'C D E G A Bb'), 'Fmaj7': ('F1', 'E3 A3 C4', 'F A C', 'F G A C D E'), 'Bb13': ('Bb1', 'Ab3 D4 G4', 'Bb D F', 'Bb C D F G Ab'),
 'Am7': ('A1', 'G3 C4 E4', 'A C E', 'A B C D E G'), 'D7b9': ('D2', 'F#3 C4 Eb4', 'D F# A', 'D Eb F# G A C'), 'A7alt': ('A1', 'G3 C#4 F4', 'A C# G', 'A Bb C# F G'), 'Bdim7': ('B1', 'F3 Ab3 D4', 'B D F', 'B D F Ab'), 'F/C': ('C2', 'F3 A3 C4', 'C F A', 'F G A C D E'),
}
A1 = 'Dm6 | A7/C# | Dm7/C | G7/B | Bbmaj7 | Dm/A | Em7b5 | A7b9'; A2 = 'Dm6 | A7/C# | Dm7/C | G7/B | Gm7 | Em7b5 A7b9 | Dm6 | '
FORM = ('Dm6 | Em7b5 | A7b9 | Dm6 | ' + A1 + ' | ' + A2 + 'Gm7 C7 | '
        'Fmaj7 | Bb13 | Am7 | D7b9 | Gm7 | C13 | Fmaj7 | A7alt | Bbmaj7 | Bdim7 | F/C | D7b9 | Gm7 | Em7b5 A7b9 | Dm6 | A7b9 | '
        'Dm6 | A7/C# | Dm7/C | G7/B | Bbmaj7 | A7b9 | Gm7 | C7 | Fmaj7 | Bbmaj7 | Em7b5 | A7b9 | ' + A1 + ' | ' + A2 + 'A7b9')
FORM = [b.split() for b in FORM.split('|')]; assert len(FORM) == BARS, len(FORM)
INTRO, THEME, MIDDLE, CLASSIC, AGAIN = 0, 4, 20, 36, 48

TUNE1 = '''r:1 A4:1 D5:1 E5:1 ~F5:2 E5:1 D5:1 | C#5:1 E5:1 A5:3 G5:1 F5:1 E5:1 | F5:3 D5:1 A4:3 r:1 | B4:1 D5:1 ~G5:2 F5:1 D5:1 B4:2
| A4:1 D5:1 F5:2 E5:1 D5:1 C5:2 | A4:3 D5:1 F4:3 r:1 | r:1 G4:1 Bb4:1 D5:1 ~E5:2 D5:1 Bb4:1 | C#5:2 Bb4:1 G4:1 A4:3 r:1'''
TUNE2 = '''r:1 D5:1 F5:1 A5:1 ~B5:2 A5:1 F5:1 | G5:1 E5:1 C#5:1 E5:1 G5:2 Bb5:1 A5:1 | F5:3 E5:1 D5:1 C5:1 A4:2 | D5:1 B4:1 G4:1 B4:1 D5:1 F5:1 E5:2
| D5:3 C5:1 Bb4:1 A4:1 G4:2 | Bb4:1 G4:1 E4:1 G4:1 C#5:1 E5:1 G5:1 Bb5:1 | A5:3 F5:1 D5:4 | '''
VIBES = '''A4:3 C5:1 E5:3 C5:1 | D5:3 C5:1 Ab4:3 r:1 | r:1 G4:1 C5:1 E5:1 G5:3 E5:1 | F#5:2 Eb5:1 C5:1 A4:3 r:1 | Bb4:3 D5:1 F5:3 D5:1 | E5:1 D5:1 Bb4:1 A4:1 G4:3 r:1 | A4:1 C5:1 G5:2 E5:2 C5:2 | r:2 C#5:1 F5:1 G5:1 F5:1 C#5:1 Bb4:1
| D5:3 F5:1 A5:3 F5:1 | D5:2 F5:1 Ab5:1 F5:2 D5:2 | C5:3 A4:1 F5:4 | Eb5:1 C5:1 A4:1 F#4:1 A4:4 | r:1 Bb4:1 D5:1 F5:1 A5:2 G5:2 | E5:1 D5:1 Bb4:1 G4:1 C#5:2 E5:2 | D5:3 F5:1 B4:4 | r:8'''
CELLO = '''F4:6 E4:1 D4:1 | E4:6 F4:1 G4:1 | A4:5 G4:1 F4:2 | D4:6 r:2 | D4:4 F4:4 | E4:4 C#4:4 | Bb3:4 D4:4 | G4:6 F4:1 E4:1 | A4:6 G4:1 F4:1 | F4:4 D4:4 | G4:4 Bb4:4 | A4:4 G4:4'''
# 再现时颤音琴的答话：主题停下来的地方它才出声
ANSWER = '''r:8 | r:8 | r:5 D5:1 F5:1 A5:1 | r:8 | r:8 | r:5 A4:1 D5:1 F5:1 | r:8 | r:5 C#5:1 E5:1 G5:1 | r:8 | r:8 | r:6 F5:1 A5:1 | r:8 | r:4 D5:1 F5:1 Bb5:2 | r:8 | r:4 F5:1 A5:1 D6:2 | C#6:1 Bb5:1 G5:1 E5:1 C#5:4'''
# 再现时大提琴在底下拉长音
PAD = '''A3:8 | G3:4 A3:4 | A3:8 | B3:4 G3:4 | A3:8 | A3:8 | Bb3:8 | A3:4 G3:4 | A3:8 | G3:4 A3:4 | A3:8 | B3:8 | Bb3:8 | Bb3:4 C#4:4 | D4:8 | C#4:8'''

events = []   # (乐器, 开始秒, 时长秒, 音高, 力度, 声像)
def when(bar, eighth, straight=False): b, off = divmod(eighth, 2); return (bar * 4 + b + off * (.5 if straight else SWING)) * BEAT
def human(s): return rng.normal(0, s)
def tune(text, bar, inst, vel, pan, late=.010, straight=False, legato=.96, check=True):
    for k, line in enumerate(text.replace('\n', ' ').split('|')):
        at = 0
        for tok in line.split():
            trill = tok[0] == '~'; name, d = tok.lstrip('~').split(':'); d = int(d)
            if name != 'r':
                m = midi(name); a, b = when(bar + k, at, straight), when(bar + k, at + d, straight); names = C[FORM[bar + k][min(len(FORM[bar + k]) - 1, at // 4)]][3].split()
                if check and (d > 1 or at % 4 == 0) and (m % 12) not in [midi(x + '4') % 12 for x in names]: print('这个音不在和弦里：小节', bar + k + 1, FORM[bar + k], tok)
                v = vel * (1 + .10 * np.clip((m - 72) / 12, -1, 1) + (.07 if at % 2 and d > 1 else 0) - (.08 if at % 2 and d == 1 else 0)) * (1 + human(.05)); a += late + human(.005)
                if trill: events.append((inst, a - .012, .075, m, v * .78, pan)); events.append((inst, a + .058, .07, m + (2 if (m + 2) % 12 in [midi(x + '4') % 12 for x in names] else 1), v * .62, pan)); a += .120
                events.append((inst, a, max(.09, (b - a) * legato), m, v, pan))
            at += d
        assert at in (0, 8), (bar + k + 1, line, at)

def rub(lower, upper): return (upper - lower) % 12 == 1 and upper - lower > 0   # 小二度、小九度：上面的音压着下面的，听着刺耳
def fits(m, a, b): return not any(e[1] < b - .1 and e[1] + e[2] > a + .1 and e[2] > .16 and (rub(m, e[3]) or rub(e[3], m)) for e in events if e[0] in ('piano', 'vibes', 'cello'))
def comp(first, last, vel, busy):
    """左手垫和弦：查理斯顿之类的切分，轻，留空。"""
    shapes = [[(0, 2), (3, 1)], [(3, 3)], [(0, 1), (3, 3)], [(1, 1), (4, 2)], [(3, 1), (6, 2)], [(0, 3), (5, 1)]]; prev = -1
    for bar in range(first, last):
        pick = rng.choice([i for i in range(len(shapes)) if i != prev]); prev = pick; two = len(FORM[bar]) > 1; hits = [(0, 2), (4, 2)] if two else shapes[pick]
        if not busy and not two: hits = hits[:1] if rng.random() < .55 else hits
        for at, d in hits:
            ch = FORM[bar][min(len(FORM[bar]) - 1, at // 4)]; a = when(bar, at) + .006 + human(.004)
            for i, m in enumerate([x for x in notes(C[ch][1]) if fits(x, a, a + d * BEAT / 2)]): events.append(('comp', a + i * .004, d * BEAT / 2 * .85, m, vel * (1 + human(.07)), -.18))

def roll(bar, text, vel, last=False):
    """巴赫前奏曲那样的分解和弦，十六分音符，平均不摇摆，每两拍一句。"""
    c = notes(text); order = [0, 1, 2, 3, 4, 2, 3, 4]
    for half in range(2):
        for i, k in enumerate(order):
            a = (bar * 4 + half * 2 + i / 4) * BEAT + human(.004); events.append(('piano', a, BEAT * (1.9 - i / 4 if k < 2 else .55), c[k], vel * (1.12 if i == 0 else .80 + .05 * (k == 4)) * (1 + human(.04)), -.25 + .11 * k))

def low(name): return midi(name)
def bassline(first, last, walk, vel):
    """低音提琴：两拍一个音，或者一拍走一步，每小节最后一步靠近下一个和弦。"""
    for bar in range(first, last):
        nxt = low(C[FORM[(bar + 1) % BARS][0]][0]); chords = FORM[bar]; line = []
        for i, ch in enumerate(chords):
            root = low(C[ch][0]); tones = sorted({t for x in C[ch][2].split() for o in (1, 2, 3) for t in [midi(x + str(o))] if 28 <= t <= 50}); goal = nxt if i == len(chords) - 1 else low(C[chords[i + 1]][0]); beats = 4 // len(chords)
            near = lambda at: min((t for t in tones if t != at), key=lambda t: abs(t - at) + (2 if t % 12 == root % 12 else 0) + rng.random() * 2.5)
            if not walk: line += [(root, 2), (min((t for t in tones if t % 12 != root % 12), key=lambda t: abs(t - (root + 6)) + rng.random() * 3), 2)] if beats == 4 else [(root, 2)]
            else:
                at4 = (bar * 4 + (i + 1) * beats - 1) * BEAT; near4 = [goal + x for x in rng.permutation([-1, 1, 2, -2] if abs(goal - root) > 2 else [-1, 1])] + tones; step = next((x for x in near4 if x != root and x >= 28 and fits(x, at4, at4 + BEAT)), near4[0]); a = near(root); b = near(a); line += [(root, 1), (a, 1), (b, 1), (step, 1)] if beats == 4 else [(root, 1), (step, 1)]
        at = 0
        for m, d in line: events.append(('bass', (bar * 4 + at) * BEAT - .004 + human(.004), d * BEAT * (.92 if walk else .84), m, vel * (1.06 if at % 2 == 0 else .94) * (1 + human(.05)), .05)); at += d

ROLLS = dict(zip(['Dm6', 'Em7b5', 'A7b9', 'A7/C#', 'Dm7/C', 'G7/B', 'Bbmaj7', 'Gm7', 'C7', 'Fmaj7'], ['D3 A3 D4 F4 A4', 'D3 G3 Bb3 E4 G4', 'D3 G3 Bb3 C#4 E4', 'C#3 G3 A3 C#4 E4', 'C3 F3 A3 D4 F4', 'B2 F3 G3 D4 F4', 'Bb2 F3 A3 D4 F4', 'G2 D3 Bb3 D4 F4', 'C3 G3 Bb3 E4 G4', 'F2 C3 A3 C4 E4']))
for b in range(4): roll(b, ROLLS[FORM[b][0]], .50 + .03 * b)
ROLLS.update({'A7b9': 'C#3 G3 A3 C#4 E4', 'Em7b5': 'E3 Bb3 D4 E4 G4'})   # 前奏低音一直是 D，后面不是，换个弹法
for b in range(4): events.append(('bass', b * 4 * BEAT, 3.4 * BEAT, midi('D2') if b != 3 else midi('D2'), .55, .05))
tune(TUNE1, THEME, 'piano', .74, .06); tune(TUNE2 + 'r:2 F5:1 D5:1 E5:1 C5:1 Bb4:1 G4:1', THEME + 8, 'piano', .80, .06)
tune(VIBES, MIDDLE, 'vibes', .80, .22); tune('r:1 A3:1 C#4:1 E4:1 G4:1 Bb4:1 C#5:1 E5:1', MIDDLE + 15, 'piano', .60, .06)
for k in range(12): roll(CLASSIC + k, ROLLS[FORM[CLASSIC + k][0]], .46 + .012 * k)
tune(CELLO, CLASSIC, 'cello', .85, -.20, late=-.03, straight=True, legato=1.04)
tune(TUNE1, AGAIN, 'piano', .76, .06); tune(TUNE2 + 'r:8', AGAIN + 8, 'piano', .82, .06); tune(ANSWER, AGAIN, 'vibes', .58, .26); tune(PAD, AGAIN, 'cello', .52, -.24, straight=True, legato=1.03, late=-.03)
comp(THEME, THEME + 8, .42, False); comp(THEME + 8, MIDDLE, .46, True); comp(MIDDLE, CLASSIC, .50, True); comp(AGAIN, AGAIN + 8, .42, False); comp(AGAIN + 8, BARS, .48, True)
bassline(THEME, THEME + 8, False, .72); bassline(THEME + 8, CLASSIC, True, .74); bassline(CLASSIC, AGAIN, False, .55); bassline(AGAIN, AGAIN + 8, False, .72); bassline(AGAIN + 8, BARS, True, .76)

# ================= 检查谱子 =================
def clashes():
    """同时响的两个音互相打架，又不是短短经过的，都列出来。"""
    long = [e for e in events if e[2] > .16]; bad = []
    for i, a in enumerate(long):
        for b in long[i + 1:]:
            both = min(a[1] + a[2], b[1] + b[2]) - max(a[1], b[1])
            if both > .22 and (rub(a[3], b[3]) or rub(b[3], a[3])): bad.append((max(a[1], b[1]), both, a[0], a[3], b[0], b[3]))
    return sorted(bad)
NAMES = ['C', 'C#', 'D', 'Eb', 'E', 'F', 'F#', 'G', 'Ab', 'A', 'Bb', 'B']; name = lambda m: NAMES[m % 12] + str(m // 12 - 1)
if '--score' in sys.argv:
    for at, both, i1, m1, i2, m2 in clashes(): bar = int(at / BEAT / 4); print(f'小节 {bar + 1} {"+".join(FORM[bar])} 第 {at / BEAT % 4 + 1:.1f} 拍 {i1} {name(m1)} 和 {i2} {name(m2)} 打架 {both:.2f} 秒')
    sys.exit()

# ================= 乐器 =================
def piano(m, vel, dur):
    vel = round(vel * 14) / 14; tau = 1.7 * 2 ** (-(m - 60) / 17); n = int(min(dur + .35, 6 * tau + .5) * SR); full = STRUCK.get((m, vel))
    if full is None or full.shape[1] < n: full = STRUCK[m, vel] = strike(m, vel, max(n, int(1.2 * SR)))
    t = np.arange(n) / SR; return full[:, :n] * np.where(t > dur, np.exp(-(t - dur) / .085), 1)
STRUCK = {}
def strike(m, vel, n):
    f, tau = hz(m), 1.7 * 2 ** (-(m - 60) / 17); t = np.arange(n) / SR; out = np.zeros((2, n)); B = 2.2e-4 * 2 ** ((m - 60) / 14); bright = 900 + 3300 * vel ** 1.6
    for k in range(1, 40):
        fk = f * k * np.sqrt(1 + B * k * k)
        if fk > 11000: break
        a = abs(np.sin(np.pi * k * .123)) / k ** .72 * np.exp(-(fk - f) / bright)
        if a < 2e-4: continue
        tk = tau / (1 + .16 * (k - 1) + .010 * (k - 1) ** 1.7); env = .78 * np.exp(-t / (tk * .42)) + .22 * np.exp(-t / (tk * 2.1))
        for s, cents in enumerate((-.55, .0, .62)):   # 每个音三根弦，差一点点才有钢琴的“活”
            w = 2 * np.pi * fk * 2 ** (cents / 1200); p = rng.uniform(0, 6.28); g = a * env / 3; out[0] += g * np.sin(w * t + p) * (1.12 - .12 * s); out[1] += g * np.sin(w * t + p + .5 * (s - 1)) * (.88 + .12 * s)
    knock = sosfilt(butter(2, [90, 1500 + 1600 * vel], 'band', fs=SR, output='sos'), rng.standard_normal(min(n, 3000))) * np.exp(-np.arange(min(n, 3000)) / SR / .010); out[:, :len(knock)] += knock * .10 * vel * (1.4 if m < 60 else 1)
    out *= np.clip(t / .0025, 0, 1); return out * vel ** 1.35 * (1 if m > 55 else .92)

def bass(m, vel, dur):
    f = hz(m); n = int((dur + .22) * SR); t = np.arange(n) / SR; bend = f * (1 + .010 * np.exp(-t / .028)); ph = 2 * np.pi * np.cumsum(bend) / SR; o = np.zeros(n)
    for k in range(1, 22):
        if f * k > 3800: break
        o += (1.0 if k == 1 else .85 if k == 2 else 1.25 / k ** 1.15) * abs(np.sin(np.pi * k * .21)) ** .6 * np.exp(-t / (1.05 / (1 + .34 * (k - 1)))) * np.sin(k * ph + .3 * k)
    pluck = sosfilt(butter(2, [180, 1700], 'band', fs=SR, output='sos'), rng.standard_normal(n)) * np.exp(-t / .012); o = o + .55 * pluck; o *= np.clip(t / .004, 0, 1) * np.where(t > dur, np.exp(-(t - dur) / .06), 1); return np.stack([o, o]) * vel * .62

def vibes(m, vel, dur):
    f = hz(m); d = dur + .9; n = int((d + .3) * SR); t = np.arange(n) / SR; shake = 1 - .30 * (.5 + .5 * np.sin(2 * np.pi * 4.6 * t + rng.uniform(0, 6))); damp = np.where(t > d - .5, np.exp(-(t - d + .5) / .20), 1)
    o = np.sin(2 * np.pi * f * t) * np.exp(-t / 2.3) * shake + .20 * vel * np.sin(2 * np.pi * f * 3.98 * t) * np.exp(-t / .50) + .05 * vel * np.sin(2 * np.pi * f * 9.6 * t) * np.exp(-t / .10); o *= np.clip(t / .003, 0, 1) * damp
    side = np.roll(o, 5); return np.stack([o, side]) * vel * .75

def cello(m, vel, dur):
    f = hz(m); n = int((dur + .45) * SR); t = np.arange(n) / SR; out = np.zeros((2, n)); swell = np.clip(t / .16, 0, 1) ** 1.3 * np.where(t > dur - .05, np.exp(-(t - dur + .05) / .14), 1) * (.86 + .14 * np.sin(np.pi * np.clip(t / dur, 0, 1)))
    body = lambda x: .35 + 1.0 * np.exp(-((x - 260) / 130) ** 2) + .8 * np.exp(-((x - 480) / 170) ** 2) + .55 * np.exp(-((x - 900) / 330) ** 2) + .30 * np.exp(-((x - 2300) / 700) ** 2)
    for v, (cents, pan) in enumerate(((-6, .3), (0, .5), (5, .7))):
        vib = 2 ** ((cents + (9 + 3 * v) * np.clip((t - .22) / .4, 0, 1) * np.sin(2 * np.pi * (5.0 + .23 * v) * t + v * 2)) / 1200); ph = 2 * np.pi * np.cumsum(f * vib) / SR; o = np.zeros(n)
        for k in range(1, 26):
            if f * k > 6500: break
            o += body(f * k) / k ** 1.05 * np.exp(-f * k / 2600) * np.sin(k * ph + 1.7 * k * k)
        out[0] += o * np.cos(pan * np.pi / 2); out[1] += o * np.sin(pan * np.pi / 2)
    air = sosfilt(butter(2, [900, 4200], 'band', fs=SR, output='sos'), rng.standard_normal(n)) * .012; return (out * .5 + air) * swell * vel

def band(x, lo, hi): return sosfilt(butter(2, [lo, hi], 'band', fs=SR, output='sos'), x)
tracks = {k: np.zeros((2, N)) for k in LEVEL}
def put(track, at, x, pan=0.):
    """把一个音放上去，最后几毫秒收干净，没有“嗒”的一声。"""
    i = int(round(at * SR)) % N; g = np.array([[np.cos((pan + 1) * np.pi / 4)], [np.sin((pan + 1) * np.pi / 4)]]) * 1.414; x = x * g; n = x.shape[1]; x[:, -300:] *= np.linspace(1, 0, min(300, n)); k = min(n, N - i); tracks[track][:, i:i + k] += x[:, :k]
    if n > k: tracks[track][:, :n - k] += x[:, k:]          # 结尾的余音绕回开头，所以循环听不出接缝
make = dict(piano=piano, comp=piano, bass=bass, vibes=vibes, cello=cello)
for inst, a, d, m, v, pan in events: put(inst, a, make[inst](m, float(np.clip(v, .1, 1)), d), pan)

# 鼓：刷子在军鼓上画圈，二四拍轻轻一点，脚踩镲；中段加叮叮镲
def swish(d, peak, lo, hi): n = int(d * SR); u = np.linspace(0, 1, n); s = band(rng.standard_normal(n), lo, hi) * (u ** peak * (1 - u) ** 1.4); return np.stack([s, np.roll(s, 31)]) / np.abs(s).max()
def tap(d, tau): n = int(d * SR); t = np.arange(n) / SR; s = band(rng.standard_normal(n), 700, 7000) * np.exp(-t / tau) + .5 * np.sin(2 * np.pi * 190 * t) * np.exp(-t / .03); return np.stack([s, s]) / np.abs(s).max()
def ride():
    n = int(1.3 * SR); t = np.arange(n) / SR; s = np.zeros(n)
    for f in np.sort(np.random.default_rng(5).uniform(2600, 9800, 34)): s += np.sin(2 * np.pi * f * t + f) * np.exp(-t / (.20 + 900 / f))
    s = s / np.abs(s).max() + .5 * band(rng.standard_normal(n), 5000, 12000) * np.exp(-t / .012); return np.stack([s, np.roll(s, 17)]) * np.clip(t / .001, 0, 1)
RIDE = ride()
for bar in range(BARS):
    groove = bar >= 3 and not (CLASSIC <= bar < AGAIN - 1); swing = MIDDLE <= bar < CLASSIC or bar >= AGAIN + 8
    if not groove: continue
    for b in range(4):
        a = (bar * 4 + b) * BEAT + human(.004); put('brush', a - .05, swish(BEAT * .98, .9, 1300, 5600) * ((.42 if b % 2 else .66) + .1 * rng.random()), -.1 if b % 2 else .1)
        if b % 2: put('brush', a, tap(.14, .028) * (.55 + .08 * rng.random()), .02); put('hat', a, tap(.07, .014) * .8, -.3)
        if b % 2 and rng.random() < .8: put('brush', a + SWING * BEAT, tap(.08, .016) * .22, .02)
        if swing: put('ride', a, RIDE * (.75 if b % 2 == 0 else .95) * (1 + human(.06)), .32)
        if swing and b % 2: put('ride', a + SWING * BEAT, RIDE * .55, .32)

# ================= 混音 =================
dry = sum(tracks[k] * v for k, v in LEVEL.items()); send = sum(tracks[k] * LEVEL[k] * w for k, w in dict(piano=.9, comp=.9, bass=.22, vibes=1.2, cello=1.7, brush=.6, ride=.7, hat=.5).items())
n = int(2.2 * SR); t = np.arange(n) / SR; ir = np.zeros((2, N))
for ch in range(2):   # 打烊后的小餐馆：木头墙，回响一秒多，高音先没
    r = np.random.default_rng(40 + ch).standard_normal(n); tail = band(r, 180, 1800) * np.exp(-t / .24) + .5 * band(r, 1800, 6000) * np.exp(-t / .13); tail *= np.clip((t - .012) / .02, 0, 1); ir[ch, :n] = tail / np.sqrt((tail ** 2).sum())
    for ms, g in ((11, .5), (17, .4), (23, .33), (31, .25)): ir[ch, int((ms + ch * 1.7) * SR / 1000)] += g * .6
wet = np.fft.irfft(np.fft.rfft(send) * np.fft.rfft(ir), N)   # 绕着圈卷积，尾巴也接回开头
wet *= 10 ** (ROOM / 20) * np.sqrt((dry ** 2).mean() / (wet ** 2).mean()); mix = dry + wet; spec = np.fft.rfft(mix); f = np.fft.rfftfreq(N, 1 / SR); spec *= (f / 32) ** 2 / (1 + (f / 32) ** 2) * (1 - .30 * (1 / (1 + (4200 / np.maximum(f, 1)) ** 2))); mix = np.fft.irfft(spec, N)
mix *= .23 / np.sqrt((mix ** 2).mean()) * .5; mix = np.tanh(mix * 1.25) / 1.25; mix *= min(1, .89 / np.abs(mix).max())
if __name__ == '__main__':
    out = (mix.T * 32767 + rng.uniform(-.5, .5, (N, 2))).round().astype('<i2')
    with wave.open(sys.argv[1], 'wb') as w: w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes(out.tobytes())
    db = lambda x: 20 * np.log10(np.sqrt((x ** 2).mean()) + 1e-9)
    print(f'{N / SR:.1f} 秒，{len(events)} 个音，整体 {db(mix):.1f} dB，最响 {np.abs(mix).max():.2f}'); print('各乐器 dB：', {k: round(float(db(tracks[k] * v)), 1) for k, v in LEVEL.items()})
    print('每 8 小节 dB：', [round(float(db(mix[:, i * N // 8:(i + 1) * N // 8])), 1) for i in range(8)])
