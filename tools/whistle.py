"""哨声配方：“体育老师铁哨”。要 numpy 和 scipy。
用法：python tools/whistle.py Assets/Paws/Shared/Resources/Paws/Whistle.wav"""
import sys, wave
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve

SR = 44100
# ---- 可调 ----
DUR, PITCH, HARM = 1.30, 2320, (1, .16, .06)      # 多长（秒）、音高（赫兹）、泛音各多响
ATTACK, RELEASE, SCOOP = .009, .045, .10          # 起音、收尾（秒），刚吹响时低多少
BREATH, HISS, CHIFF, FLUTTER = .15, .06, .6, .10  # 吹气声、嘶嘶声、开头那口气、颤动
DRIVE, ROOM, LOUD, SEED = 1.4, .022, .42, 5       # 压多紧、房间回声（大了会抖）、响度、随机种子

def band(x, lo, hi): return sosfilt(butter(2, [lo, hi], 'band', fs=SR, output='sos'), x)
def low(x, f): return sosfilt(butter(2, f, 'low', fs=SR, output='sos'), x)
def ease(x): x = np.clip(x, 0, 1); return x * x * (3 - 2 * x)

rng = np.random.default_rng(SEED); n = int(DUR * SR); t = np.arange(n) / SR; left = DUR - t
wob = low(rng.standard_normal(n), 9); wob /= np.std(wob) + 1e-9   # 人吹气的微小不稳
bend = 1 - SCOOP * np.exp(-t / .010) - .05 * np.clip(1 - left / RELEASE, 0, 1) + .0016 * wob
ph = 2 * np.pi * np.cumsum(PITCH * bend) / SR
y = sum(h * np.sin((k + 1) * ph + k * .7) for k, h in enumerate(HARM))
noise = rng.standard_normal(n); air = band(noise, PITCH * .8, PITCH * 1.25); air /= np.std(air); hiss = band(noise, 4200, 11000); hiss /= np.std(hiss)
y = y * (1 + .035 * wob + FLUTTER * np.sin(2 * np.pi * 31 * t + .4 * wob)) + BREATH * air + HISS * hiss + CHIFF * np.exp(-t / .012) * (.5 * air + .35 * hiss) * .5
y = np.tanh(DRIVE * y * ease(t / ATTACK) * ease(left / RELEASE)) / np.tanh(DRIVE)
m = int((DUR + .28) * SR); dry = np.zeros(m); dry[:n] = y
k = int(.30 * SR); ir = low(rng.standard_normal(k), 5200) * 10 ** (-3 * np.arange(k) / SR / .30); ir[:int(.011 * SR)] = 0; ir /= np.sqrt(np.sum(ir ** 2))
o = (dry + ROOM * fftconvolve(dry, ir)[:m]) * ease((m - 1 - np.arange(m)) / (SR * .03))
body = o[int(.05 * SR):n - int(.06 * SR)]; o = np.clip(o * min(LOUD / np.sqrt(np.mean(body ** 2)), .90 / np.abs(o).max()), -1, 1)
with wave.open(sys.argv[1], 'wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((o * 32767).astype('<i2').tobytes())
