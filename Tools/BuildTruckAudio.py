"""Original delivery truck and rolling gate effects, generated deterministically."""
from pathlib import Path
import wave
import numpy as np

OUT = Path(__file__).resolve().parents[1] / 'Assets/_Can Em All/Audio/SFX/Truck'
OUT.mkdir(parents=True, exist_ok=True)
SR = 32000
rng = np.random.default_rng(418)
def noise(n, cutoff):
    f = np.fft.rfftfreq(n, 1 / SR)
    spectrum = (rng.normal(size=len(f)) + 1j*rng.normal(size=len(f))) / (1+(f/cutoff)**4)
    spectrum[0] = 0
    y = np.fft.irfft(spectrum, n)
    return y / max(.001, np.std(y))
def save(name, y, loop=False):
    y = np.tanh(y*.65); y -= y.mean()
    if not loop:
        count = min(320, len(y)//4)
        y[:count] *= np.linspace(0,1,count); y[-count:] *= np.linspace(1,0,count)
    y *= min(.8/max(.001,np.max(np.abs(y))), .18/max(.001,np.std(y)))
    with wave.open(str(OUT/(name+'.wav')), 'wb') as w:
        w.setparams((1,2,SR,len(y),'NONE','not compressed'))
        w.writeframes((y*32767).astype('<i2').tobytes())
    print(name, round(len(y)/SR,2))
t=np.arange(SR*4)/SR
pulse=(.5+.5*np.sin(2*np.pi*24*t))**5
engine=.4*np.sin(2*np.pi*48*t)+.2*np.sin(2*np.pi*96*t)+.1*np.sin(2*np.pi*144*t)
engine+=noise(len(t),650)*(.1+.28*pulse)
save('Truck Diesel Loop',engine,True)
gate=.2*np.sin(2*np.pi*110*t)+noise(len(t),2300)*(.13+.2*(.5+.5*np.sin(2*np.pi*16*t))**6)
save('Roller Gate Loop',gate,True)
t=np.arange(int(.35*SR))/SR
save('Gate Latch',(.5*np.sin(2*np.pi*180*t)+.18*np.sin(2*np.pi*790*t)+noise(len(t),2800)*.4)*np.exp(-t*20))
t=np.arange(SR)/SR
env=np.clip(t/.015,0,1)*np.clip((.34-t)/.02,0,1)
save('Truck Reverse Beep',np.sin(2*np.pi*850*t)*env*.35,True)
t=np.arange(int(.65*SR))/SR
save('Truck Air Brake',noise(len(t),4000)*np.sin(np.pi*t/.65)**2*np.exp(-t*3)*.5)
t=np.arange(int(.8*SR))/SR
phase=2*np.pi*(22*t+30*t*t)
save('Truck Ignition',(np.sin(phase)*.35+noise(len(t),1000)*.18)*np.sin(np.pi*t/.8)**.4)
