"""哨声配方：最早那版带小球的警哨，制作人挑的 0 号。要 numpy。
用法：python tools/whistle.py Assets/Paws/Shared/Resources/Paws/Whistle.wav"""
import sys, wave
import numpy as np

SR = 44100
# ---- 可调 ----
DUR, PITCH = .92, 2780                          # 多长（秒）、音高（赫兹）
TRILL, PITCH_SHAKE, LOUD_SHAKE = 36, 150, .42   # 小球每秒转几圈，音高和响度抖多少
ATTACK, RELEASE, BREATH, PEAK = .018, .13, .10, .82   # 起音、收尾（秒），吹气声，最响处

n = round(DUR * SR); t = np.arange(n) / SR; left = DUR - t
fall = np.clip(left / RELEASE, 0, 1); fall = fall * fall * (3 - 2 * fall)
f = PITCH + PITCH_SHAKE * np.sin(2 * np.pi * TRILL * t) * np.clip(t / .08, 0, 1) - 420 * np.exp(-t / .016) - 260 * np.clip(1 - left / RELEASE, 0, 1)
p = 2 * np.pi * np.cumsum(f) / SR; tone = np.sin(p) + .16 * np.sin(2 * p) + .06 * np.sin(3 * p)
noise = np.random.default_rng(7).uniform(-1, 1, n); air = np.zeros(n); v = 0
for i in range(n): v += (noise[i] - v) * .45; air[i] = v
hiss = np.diff(air, prepend=0)
o = np.clip(t / ATTACK, 0, 1) * fall * (tone * (1 - LOUD_SHAKE * (.5 + .5 * np.sin(2 * np.pi * TRILL * t + 1.1))) + hiss * BREATH * (1 + 2 * np.exp(-t / .03)))
o *= PEAK / np.abs(o).max()
with wave.open(sys.argv[1], 'wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((o * 32767).astype('<i2').tobytes())
