"""牌落桌、摸牌的声音，自己合成的。要 numpy、scipy。用法：python tools/card_sounds.py Assets/Paws/Shared/Resources/Paws"""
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
