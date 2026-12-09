"""Original, rounded two-tone truck arrival honk; short double toot."""
from pathlib import Path
import wave
import numpy as np

sr = 32000
t = np.arange(int(.95 * sr)) / sr
y = np.zeros_like(t)
for start, duration in [(0, .22), (.32, .52)]:
    u = np.maximum(0, t-start)
    env = (t >= start) * np.clip(u/.025, 0, 1) * np.clip((duration-u)/.06, 0, 1)
    # Brass-like harmonics, softened upper partials and a tiny pressure wobble.
    for freq in [220, 277.18]:
        phase = 2*np.pi*(freq*u + .13*np.sin(2*np.pi*4*u))
        tone = sum(np.sin(phase*h)/h**1.6 for h in range(1, 7))
        y += tone * env
y -= y.mean()
y *= min(.75/np.max(np.abs(y)), .24/np.std(y))
path = Path(__file__).resolve().parents[1] / 'Assets/_Can Em All/Audio/SFX/Truck/Truck Arrival Horn.wav'
with wave.open(str(path), 'wb') as w:
    w.setparams((1, 2, sr, len(y), 'NONE', 'not compressed'))
    w.writeframes((y*32767).astype('<i2').tobytes())
print(path)
