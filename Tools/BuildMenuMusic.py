"""Original 16-bar cute-creature menu loop: toy marimba, plucks, soft bass and tiny percussion."""
from pathlib import Path
import wave
import numpy as np

OUT = Path(__file__).resolve().parents[1] / 'Assets/_Can Em All/Audio/Music'
OUT.mkdir(parents=True, exist_ok=True)
SR = 44100
BEAT = 60/108
N = round(64*BEAT*SR)
mix = np.zeros((N,2),dtype=np.float64)
rng = np.random.default_rng(52)
def hz(midi): return 440*2**((midi-69)/12)
def place(y, beat, gain, pan=0):
    # Wrap release tails into the beginning, so the musical phrase loops without a cut.
    start = round(beat*BEAT*SR)
    gains = np.sqrt(np.array([1-pan,1+pan])*.5)*gain
    ids = (np.arange(len(y))+start)%N
    mix[ids] += y[:,None]*gains
def note(midi, duration, kind):
    t=np.arange(round(duration*SR))/SR; f=hz(midi)
    if kind=='bell':
        y=np.sin(2*np.pi*f*t)*np.exp(-t*5)+.13*np.sin(2*np.pi*f*3*t)*np.exp(-t*14)
        y*=1-np.exp(-t*600)
    elif kind=='pluck':
        y=sum(np.sin(2*np.pi*f*k*t)*np.exp(-t*(4+k*2))/k**1.5 for k in range(1,5))
        y*=1-np.exp(-t*350)
    elif kind=='bass':
        y=(np.sin(2*np.pi*f*t)+.12*np.sin(2*np.pi*f*2*t))*np.exp(-t*3)*(1-np.exp(-t*100))
    else:
        env=np.minimum(1,t/.12)*np.minimum(1,(duration-t)/.3)
        y=(np.sin(2*np.pi*f*t)+.16*np.sin(2*np.pi*f*2*t))*env*.5
    y[-min(600,len(y)):] *= np.linspace(1,0,min(600,len(y)))
    return y
chords=[(48,[60,64,67]),(43,[59,62,67]),(45,[60,64,69]),(41,[60,65,69]),
        (48,[60,64,67]),(40,[59,64,67]),(41,[60,65,69]),(43,[59,62,67])]
melodies=[[(0,76),(1,79),(1.5,81),(2.5,79),(3,76)],
          [(0,74),(1.5,71),(2,74),(3,79)],
          [(0,76),(1,81),(2,79),(3,76)],
          [(.5,77),(1,76),(2,72),(3,69)],
          [(0,72),(.75,76),(1.5,79),(2.5,84)],
          [(0,83),(1,79),(2,76)],
          [(0,81),(1.5,77),(2.5,76),(3,74)],
          [(0,74),(1,71),(2,67),(3.5,71)]]
for bar in range(16):
    root, chord=chords[bar%8]; b=bar*4
    for offset in [0,2]: place(note(root,.65,'bass'),b+offset,.14,-.05)
    for i in range(8):
        offset=i*.5+(.035 if i%2 else 0)
        place(note(chord[i%3],.45,'pluck'),b+offset,.055*(1 if i%2==0 else .8),-.3 if i%2==0 else .3)
    for pitch in chord: place(note(pitch,2.4,'pad'),b,.012,.1)
    for offset,pitch in melodies[bar%8]:
        if bar>=8 and offset==0: pitch+=12 if bar in [8,12] else 0
        place(note(pitch,.85,'bell'),b+offset,.15*rng.uniform(.9,1.05),rng.uniform(-.16,.16))
    # Quiet rounded kick and finger-tap backbeat, no harsh snare or industrial texture.
    t=np.arange(int(.14*SR))/SR
    kick=np.sin(2*np.pi*(65*t+1.2*(1-np.exp(-t*30))))*np.exp(-t*35)
    tap=np.convolve(rng.normal(size=len(t)),np.ones(13)/13,mode='same')*np.exp(-t*70)
    for offset in [0,2]: place(kick,b+offset,.05)
    for offset in [1,3]: place(tap,b+offset,.035,.15)
# Small stereo room reflection, also circular at the loop seam.
mix += np.roll(mix[:,::-1],round(.11*SR),axis=0)*.13
mix -= mix.mean(axis=0)
mix *= min(.72/np.max(np.abs(mix)),.13/np.sqrt(np.mean(mix*mix)))
with wave.open(str(OUT/'Creature Meadow Menu.wav'),'wb') as w:
    w.setparams((2,2,SR,N,'NONE','not compressed')); w.writeframes((mix*32767).astype('<i2').tobytes())
print('Menu loop:',round(N/SR,2),'seconds; peak',round(float(np.max(np.abs(mix))),3),'RMS',round(float(np.sqrt(np.mean(mix*mix))),3))
