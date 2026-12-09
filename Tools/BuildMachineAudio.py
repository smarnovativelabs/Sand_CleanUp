"""Build original mechanical layers and mix project-owned impact samples. No video/music baked into loops."""
from pathlib import Path
import subprocess
import wave
import numpy as np
import imageio_ffmpeg

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Assets/_Can Em All/Audio/SFX/Machine'
OUT.mkdir(parents=True, exist_ok=True)
SR = 32000
rng = np.random.default_rng(901)

def noise(n, low, high):
    f = np.fft.rfftfreq(n, 1 / SR)
    spectrum = rng.normal(size=len(f)) + 1j * rng.normal(size=len(f))
    spectrum *= np.minimum(1, (f / max(1, low)) ** 2) / (1 + (f / high) ** 4)
    spectrum[0] = 0
    y = np.fft.irfft(spectrum, n)
    return y / max(.001, np.std(y))

def save(name, y, loop=False):
    y = np.tanh(y * .7)
    y -= y.mean()
    if not loop:
        fade = min(int(.012 * SR), len(y) // 4)
        y[:fade] *= np.linspace(0, 1, fade)
        y[-fade:] *= np.linspace(1, 0, fade)
    y *= min(.85 / max(.001, np.max(np.abs(y))), .22 / max(.001, np.std(y)))
    with wave.open(str(OUT / (name + '.wav')), 'wb') as w:
        w.setparams((1, 2, SR, len(y), 'NONE', 'not compressed'))
        w.writeframes((y * 32767).astype('<i2').tobytes())
    print(name, round(len(y) / SR, 2), 'sec, peak', round(float(np.max(np.abs(y))), 3))

def sample(path):
    data = subprocess.check_output([imageio_ffmpeg.get_ffmpeg_exe(), '-v', 'error', '-i', str(ROOT / path), '-f', 'f32le', '-ac', '1', '-ar', str(SR), '-'])
    return np.frombuffer(data, dtype='<f4').copy()

t = np.arange(4 * SR) / SR
motor = .35*np.sin(2*np.pi*58*t) + .2*np.sin(2*np.pi*116*t) + .12*np.sin(2*np.pi*232*t)
motor += .16*noise(len(t), 80, 1400)*(1+.2*np.sin(2*np.pi*7*t))
save('Grinder Motor Loop', motor, True)
teeth = np.maximum(0, np.sin(2*np.pi*18*t))**9
save('Cutter Rattle Loop', .15*noise(len(t), 250, 2600)+teeth*(.42*noise(len(t), 300, 4200)+.2*np.sin(2*np.pi*680*t)), True)
save('Processing Loop', .22*np.sin(2*np.pi*95*t)+.13*np.sin(2*np.pi*190*t)+noise(len(t), 120, 2200)*(.13+.22*np.maximum(0,np.sin(2*np.pi*6*t))**4), True)
save('Conveyor Loop', .12*np.sin(2*np.pi*80*t)+.07*np.sin(2*np.pi*320*t)+noise(len(t), 100, 1700)*(.12+.08*np.cos(2*np.pi*4*t)), True)
save('Pipe Flow Loop', noise(len(t), 90, 1800)*(.23+.07*np.sin(2*np.pi*3*t)), True)
for name, start, end, duration in [('Machine Start', 25, 120, 1.05), ('Machine Stop', 110, 22, .85)]:
    t = np.arange(int(duration*SR))/SR
    phase = 2*np.pi*(start*t+(end-start)*t*t/(2*duration))
    env = np.sin(np.pi*np.minimum(1,t/duration))**.5
    y = (np.sin(phase)*.4+np.sin(phase*3)*.12+noise(len(t),100,1700)*.15)*env
    save(name,y)

flesh = sample('Assets/RFPS/Package/Sounds/squish.ogg')
metal = sample('Assets/RFPS/Package/Sounds/Impacts/impactMetal2.ogg')
for i in range(3):
    t=np.arange(int(.38*SR))/SR
    y=noise(len(t),100,2200)*np.exp(-t*13)*.35 + np.sin(2*np.pi*(130*t-60*t*t))*np.exp(-t*22)*.5
    count=min(len(y),len(flesh));y[:count]+=flesh[:count]*.65
    count=min(len(y),len(metal));y[:count]+=metal[:count]*.18
    save('Cutter Bite '+str(i+1),y)
t=np.arange(int(.72*SR))/SR
y=noise(len(t),65,2600)*np.exp(-t*7)*(.25+.3*np.sin(2*np.pi*29*t)**2)+.5*np.sin(2*np.pi*70*t)*np.exp(-t*10)
count=min(len(y),len(flesh));y[:count]+=flesh[:count]*.8
save('Final Crush',y)
t=np.arange(int(.5*SR))/SR
y=noise(len(t),400,4800)*np.sin(np.pi*t/.5)**2*.28
y+=np.sin(2*np.pi*145*t)*np.exp(-t*16)*.22
save('Processing Press',y)
t=np.arange(int(.4*SR))/SR
y=(np.sin(2*np.pi*870*t)+.4*np.sin(2*np.pi*1430*t))*np.exp(-t*18)*.18
count=min(len(y),len(metal));y[:count]+=metal[:count]*.7
save('Can Eject',y)
