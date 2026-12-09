"""Cute creature UI: soft bubble pop, toy-like reward notes and a cheerful completion melody."""
from pathlib import Path
import numpy as np
import wave
OUT = Path(__file__).resolve().parents[1] / 'Assets/_Can Em All/Resources/FactoryAudio'
OUT.mkdir(parents=True, exist_ok=True)
SR=32000
def save(name,y):
    y-=y.mean();k=min(100,len(y)//4);y[:k]*=np.linspace(0,1,k);y[-k:]*=np.linspace(1,0,k)
    y*=.7/max(.001,np.max(np.abs(y)))
    with wave.open(str(OUT/(name+'.wav')),'wb') as w:
        w.setparams((1,2,SR,len(y),'NONE','not compressed'));w.writeframes((y*32767).astype('<i2').tobytes())
t=np.arange(int(.12*SR))/SR
# Rounded descending bubble, with no noise burst or metallic overtones.
phase=2*np.pi*(470*t+230*.022*(1-np.exp(-t/.022)))
click=np.sin(phase)*(1-np.exp(-t*450))*np.exp(-t*40)
save('UI Click',click)
def bell(t,start,freq,decay):
    u=np.maximum(0,t-start);env=(t>=start)*(1-np.exp(-u*350))*np.exp(-u*decay)
    # Soft toy-piano timbre: harmonic overtones and a gentle, short echo.
    note=(np.sin(2*np.pi*freq*u)+.08*np.sin(2*np.pi*freq*2*u)*np.exp(-u*12))*env
    delay=int(.045*SR)
    return note+np.concatenate([np.zeros(delay),note[:-delay]])*.12
t=np.arange(int(.9*SR))/SR;y=np.zeros_like(t)
for start,freq in [(0,523.25),(.085,659.25),(.17,783.99),(.255,1046.5)]:
    y+=bell(t,start,freq,8)
    y+=bell(t,start,freq*.5,12)*.15
save('Upgrade Success',y)
# Shift ending has a recognisable announcement and resolved fanfare, distinct from
# the quick ascending upgrade reward. Extend the former 1.35 s cue by exactly 2 s.
t=np.arange(int(3.35*SR))/SR;y=np.zeros_like(t)
# Two spaced attention chimes, followed by a deliberate completion phrase.
for start,freq,gain in [(0,783.99,.65),(.32,783.99,.65),
                        (.78,659.25,.48),(1.02,783.99,.5),(1.28,1046.5,.55),
                        (1.62,987.77,.4),(1.87,783.99,.4)]:
    y+=bell(t,start,freq,5.5)*gain
    y+=bell(t,start,freq*.5,8)*gain*.17
# A warm final tonic chord makes the ending explicit; the tail stays audible
# through the added time, rather than extending the file with silence.
for freq,gain in [(261.63,.25),(523.25,.46),(659.25,.31),(783.99,.3),(1046.5,.2)]:
    y+=bell(t,2.18,freq,3.1)*gain
y[-int(.16*SR):]*=np.linspace(1,0,int(.16*SR))
save('Shift Complete',y)
print('Created UI Click, Upgrade Success and Shift Complete')
