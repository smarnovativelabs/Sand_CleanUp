"""Build original, quiet mechanical lift cues (mono, seamless motor loops)."""
from pathlib import Path
import numpy as np
import wave
OUT = Path(__file__).resolve().parents[1] / 'Assets/_Can Em All/Audio/SFX/Lift'
OUT.mkdir(parents=True, exist_ok=True)
SR = 32000
rng = np.random.default_rng(715)
def noise(n, cutoff):
    f = np.fft.rfftfreq(n, 1/SR)
    s = (rng.normal(size=len(f))+1j*rng.normal(size=len(f)))/(1+(f/cutoff)**4)
    s[0] = 0
    y = np.fft.irfft(s,n)
    return y/max(.001,np.std(y))
def save(name,y,loop=False):
    y = np.tanh(y*.7); y -= y.mean()
    if not loop:
        k = min(320,len(y)//4); y[:k] *= np.linspace(0,1,k); y[-k:] *= np.linspace(1,0,k)
    y *= min(.8/max(.001,np.max(np.abs(y))), .18/max(.001,np.std(y)))
    with wave.open(str(OUT/(name+'.wav')),'wb') as w:
        w.setparams((1,2,SR,len(y),'NONE','not compressed'));w.writeframes((y*32767).astype('<i2').tobytes())
    print(name,round(len(y)/SR,2))
t = np.arange(4*SR)/SR
save('Lift Travel Loop',.3*np.sin(2*np.pi*55*t)+.12*np.sin(2*np.pi*165*t)+noise(len(t),750)*(.12+.03*np.sin(2*np.pi*5*t)),True)
save('Lift Door Loop',.16*np.sin(2*np.pi*210*t)+noise(len(t),2000)*(.15+.04*np.sin(2*np.pi*12*t)),True)
t=np.arange(int(.22*SR))/SR
save('Lift Door Latch',(.4*np.sin(2*np.pi*160*t)+.15*np.sin(2*np.pi*690*t)+noise(len(t),1700)*.2)*np.exp(-t*23))
t=np.arange(int(.7*SR))/SR
phase=2*np.pi*(38*t+40*t*t)
save('Lift Start',(.3*np.sin(phase)+.12*np.sin(phase*3)+.1*noise(len(t),1000))*np.sin(np.pi*t/.7)**.5)
save('Lift Stop',(.25*np.sin(2*np.pi*(100*t-50*t*t))+.18*noise(len(t),1300))*np.exp(-t*7))
t=np.arange(int(1.1*SR))/SR
y=np.zeros_like(t)
for start,freq in [(0,880),(.22,660)]:
    u=np.maximum(0,t-start);env=(t>=start)*(1-np.exp(-u*180))*np.exp(-u*6)
    y+=(np.sin(2*np.pi*freq*u)+.16*np.sin(2*np.pi*freq*2.01*u))*env*.35
save('Lift Arrival Chime',y)
