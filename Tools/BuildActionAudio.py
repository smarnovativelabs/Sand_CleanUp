"""Original soft creature-game action cues (deterministic, mono PCM)."""
from pathlib import Path
import numpy as np
import wave

OUT = Path(__file__).resolve().parents[1] / 'Assets/_Can Em All/Resources/FactoryAudio'
OUT.mkdir(parents=True, exist_ok=True)
SR = 32000
rng = np.random.default_rng(315)

def save(name, y):
    y -= y.mean()
    y[:80] *= np.linspace(0, 1, 80)
    y[-160:] *= np.linspace(1, 0, 160)
    y *= .72 / max(.001, np.max(np.abs(y)))
    with wave.open(str(OUT / (name + '.wav')), 'wb') as w:
        w.setparams((1, 2, SR, len(y), 'NONE', 'not compressed'))
        w.writeframes((y * 32767).astype('<i2').tobytes())
    print(name, round(len(y) / SR, 2), 'seconds')

def time(seconds): return np.arange(int(seconds * SR)) / SR
def noise(t): return np.convolve(rng.normal(0, 1, len(t)), np.ones(18) / 18, mode='same')

t = time(.18)
save('Item Pick', np.sin(2*np.pi*(320*t+650*t*t)) * (1-np.exp(-t*250))*np.exp(-t*22))
t = time(.20)
save('Item Drop', (np.sin(2*np.pi*(145*t+65*.025*(1-np.exp(-t/.025))))+.15*noise(t))* (1-np.exp(-t*500))*np.exp(-t*25))
t = time(.28)
save('Item Throw', noise(t)*np.sin(np.pi*t/.28)**1.6 + .08*np.sin(2*np.pi*(340*t-300*t*t))*np.sin(np.pi*t/.28)**2)
t = time(.22)
save('Punch Hit', (np.sin(2*np.pi*(80*t+140*.018*(1-np.exp(-t/.018))))+.45*noise(t))*(1-np.exp(-t*700))*np.exp(-t*28))
t = time(.45)
y = np.zeros_like(t)
for start, freq in [(0, 783.99), (.075, 1046.5)]:
    u = np.maximum(0, t-start)
    y += (np.sin(2*np.pi*freq*u)+.09*np.sin(2*np.pi*freq*2*u))*(t>=start)*(1-np.exp(-u*350))*np.exp(-u*15)
save('Can Sell', y)
