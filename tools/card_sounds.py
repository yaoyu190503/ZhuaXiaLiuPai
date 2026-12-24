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
