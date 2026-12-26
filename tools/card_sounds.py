"""牌落桌、摸牌、桌铃、爪子拍桌的声音，自己合成的。要 numpy、scipy。用法：python tools/card_sounds.py Assets/Paws/Shared/Resources/Paws"""
import sys, wave
import numpy as np
from scipy.signal import butter, sosfilt
SR = 44100
def band(x, lo, hi): return sosfilt(butter(2, [lo, hi], 'band', fs=SR, output='sos'), x)
def save(name, x, peak):
    x = x * peak / np.abs(x).max(); n = int(.004 * SR); x[-n:] *= np.linspace(1, 0, n)
    with wave.open(f'{sys.argv[1]}/{name}.wav', 'wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32767).astype('<i2').tobytes())
rng = np.random.default_rng(11)
# 落桌：纸片“啪”的一下，加一点木桌的闷响
n = int(.16 * SR); t = np.arange(n) / SR; nz = rng.standard_normal(n)
snap = band(nz, 1400, 6500) * np.exp(-t / .010); body = band(nz, 350, 1300) * np.exp(-t / .022); thud = np.sin(2 * np.pi * (150 * t - 160 * t * t)) * np.exp(-t / .030)
norm = lambda x: x / np.abs(x).max()
save('CardDown', (.60 * norm(snap) + .45 * norm(body) + .50 * norm(thud)) * np.clip(t / .0008, 0, 1), .75)
# 摸牌：纸面滑过去的“唰”
n = int(.20 * SR); t = np.arange(n) / SR; nz = rng.standard_normal(n); u = t / t[-1]
save('CardSlide', (.7 * norm(band(nz, 2200, 7500)) + .4 * norm(band(nz, 900, 2600))) * np.sin(np.pi * u ** .6) ** 2, .32)
# 桌铃：“叮——”一声，铜碗的几个泛音各自衰减，敲下去那一下带一点金属碰撞
n = int(1.5 * SR); t = np.arange(n) / SR; ring = np.zeros(n); f0 = 2093.0
for k, a, d in [(1, 1, .62), (1.004, .55, .55), (2.74, .42, .26), (2.76, .20, .22), (5.12, .20, .11), (8.1, .08, .05), (.5, .12, .30)]: ring += a * np.sin(2 * np.pi * f0 * k * t + k) * np.exp(-t / d)
clack = band(rng.standard_normal(n), 2500, 9000) * np.exp(-t / .004)
save('TableBell', (norm(ring) + .35 * norm(clack)) * np.clip(t / .0006, 0, 1) * np.clip((1.5 - t) / .25, 0, 1), .80)
# 爪子拍桌：肉垫闷闷的一下，木桌跟着“咚”
n = int(.26 * SR); t = np.arange(n) / SR; nz = rng.standard_normal(n)
pat = band(nz, 250, 1500) * np.exp(-t / .016); skin = band(nz, 1500, 4200) * np.exp(-t / .007); wood = np.sin(2 * np.pi * (118 * t - 90 * t * t)) * np.exp(-t / .055) + .4 * np.sin(2 * np.pi * 236 * t) * np.exp(-t / .030)
save('PawSlap', (.55 * norm(pat) + .22 * norm(skin) + .80 * norm(wood)) * np.clip(t / .0008, 0, 1), .80)
# 鼠标滑过按钮：“啵”，像小泡泡破掉。音高很快往上一翘，前面带一点嘴唇分开的气声
n = int(.11 * SR); t = np.arange(n) / SR; rise = 400 * 2 ** (1.35 * np.clip(t / .042, 0, 1)); ph = 2 * np.pi * np.cumsum(rise) / SR
pop = (np.sin(ph) + .16 * np.sin(2 * ph)) * np.exp(-t / .021); lips = band(rng.standard_normal(n), 500, 2400) * np.exp(-t / .0035)
save('ButtonPop', (norm(pop) + .22 * norm(lips)) * np.clip(t / .0015, 0, 1), .60)
# 揍一拳：胳膊甩过去的一点风声，“嘭”地打在软乎乎的脸上，低音往下一沉
n = int(.34 * SR); t = np.arange(n) / SR; nz = rng.standard_normal(n); hit = .030; s = np.clip(t - hit, 0, None); after = (t >= hit)
wind = band(nz, 500, 2200) * np.sin(np.pi * np.clip(t / hit, 0, 1)); low = np.sin(2 * np.pi * (165 * s - 210 * s * s)) * np.exp(-s / .060) * after; fat = band(rng.standard_normal(n), 180, 900) * np.exp(-s / .026) * after; snap = band(rng.standard_normal(n), 1200, 3800) * np.exp(-s / .006) * after
save('PawPunch', .10 * norm(wind) + .85 * norm(low) + .55 * norm(fat) + .22 * norm(snap), .85)
# 别上警徽：别针“咔”地扣上，跟着一小声清亮的“叮”
n = int(.55 * SR); t = np.arange(n) / SR; nz = rng.standard_normal(n); snap = band(nz, 2600, 9000) * np.exp(-t / .0045); body = band(nz, 500, 1500) * np.exp(-t / .012); s = np.clip(t - .035, 0, None); on = (t >= .035)
ting = sum(a * np.sin(2 * np.pi * f * s) * np.exp(-s / d) for f, a, d in [(2637, 1, .13), (3951, .45, .09), (5274, .22, .06)]) * on
save('BadgeOn', (.60 * norm(snap) + .35 * norm(body) + .55 * norm(ting)) * np.clip(t / .0006, 0, 1), .62)
# 脚步：肉垫踩在石头地面上，闷闷的一下，带一点点爪尖碰地。四种，走起来不会一模一样
for k in range(4):
    n = int(.17 * SR); t = np.arange(n) / SR; nz = rng.standard_normal(n); f = 96 + 9 * k; late = .012 + .003 * k; s = np.clip(t - late, 0, None); on = t >= late
    pad = np.sin(2 * np.pi * (f * t - 70 * t * t)) * np.exp(-t / .034); skin = band(nz, 220, 1100) * np.exp(-t / .017); claw = band(rng.standard_normal(n), 2600, 6200) * np.exp(-s / .0035) * on
    save(f'Step{k + 1}', (.80 * norm(pad) + .50 * norm(skin) + (.10 + .02 * k) * norm(claw)) * np.clip(t / .0015, 0, 1), .55)
# 筹码：两片陶土筹码“嗒、嗒”碰一下；一摞推过桌面“哗啦啦”；赢了钱往上走的三个小音；轮到你了轻轻一声“叮”
def clay(n, at, f, d=.011): t = np.arange(n) / SR; s = np.clip(t - at, 0, None); on = t >= at; return on * (np.sin(2 * np.pi * f * s) * np.exp(-s / d) + .55 * np.sin(2 * np.pi * f * 1.71 * s + 1) * np.exp(-s / (d * .6)) + .30 * np.sin(2 * np.pi * f * .43 * s) * np.exp(-s / (d * 1.6)))
n = int(.16 * SR); t = np.arange(n) / SR; tick = band(rng.standard_normal(n), 3000, 9000) * np.exp(-t / .002)
save('ChipDown', (clay(n, 0, 2650) + .62 * clay(n, .034, 3020) + .22 * norm(tick)) * np.clip(t / .0004, 0, 1), .50)
n = int(.48 * SR); t = np.arange(n) / SR; run = np.zeros(n); at = .004
for k in range(13): run += (.35 + .65 * rng.random()) * np.sin(np.pi * (k + 1) / 15) * clay(n, at, 2300 + 1100 * rng.random(), .009); at += .018 + .016 * rng.random()
save('ChipSlide', norm(run) + .10 * norm(band(rng.standard_normal(n), 900, 3000) * np.sin(np.pi * t / t[-1]) ** 2), .45)
n = int(1.0 * SR); t = np.arange(n) / SR; tune = np.zeros(n)
for i, f in enumerate([1046.5, 1318.5, 1568.0]): s = np.clip(t - .085 * i, 0, None); tune += (t >= .085 * i) * sum(a * np.sin(2 * np.pi * f * k * s) * np.exp(-s / d) for k, a, d in [(1, 1, .22), (2, .30, .13), (3.01, .12, .07)]) * np.clip(s / .002, 0, 1)
save('ChipWin', tune * np.clip((1.0 - t) / .2, 0, 1), .42)
n = int(.6 * SR); t = np.arange(n) / SR
save('TurnDing', sum(a * np.sin(2 * np.pi * 1760 * k * t) * np.exp(-t / d) for k, a, d in [(1, 1, .16), (2.01, .28, .08), (2.9, .10, .04)]) * np.clip(t / .0015, 0, 1) * np.clip((.6 - t) / .1, 0, 1), .38)
