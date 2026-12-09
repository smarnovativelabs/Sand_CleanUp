"""Creature effects V3, using rubberduck's CC0 creature pack (see AudioSources/.../SOURCE.txt).
Uses dedicated cute/alien/bug/burble effects, never RFPS human pain/gasp recordings.
Footsteps and landing clips are retained; existing Unity asset GUIDs stay unchanged.
"""
from pathlib import Path
import subprocess
import wave
import numpy as np
import imageio_ffmpeg

ROOT=Path(__file__).resolve().parents[1]
SOURCES=ROOT/'Tools/AudioSources/RubberduckCreatures'
OUT=ROOT/'Assets/_Can Em All/Audio/SFX/Creatures'
SR=32000
FF=imageio_ffmpeg.get_ffmpeg_exe()
# Each character has a different source palette, not a differently pitched human voice.
PALETTES={
 'Blue': ('burble_01','burble_02','alien_01',1.05,4200),
 'Red': ('alien_03','alien_04','alien_06',.88,3800),
 'Orange': ('cute_05','cute_06','cute_07',1.05,4500),
 'Pink': ('cute_01','cute_02','cute_03',1.06,4300),
 'Creepy': ('bug_01','bug_02','bug_04',.96,4100),
}

def source(name):
    data=subprocess.check_output([FF,'-v','error','-i',str(SOURCES/(name+'.ogg')),'-ac','1','-ar',str(SR),'-f','f32le','-'])
    y=np.frombuffer(data,dtype='<f4').copy()
    # Remove dead air only, preserving expressive attacks, articulations and tails.
    active=np.flatnonzero(np.abs(y)>max(.001,np.max(np.abs(y))*.015))
    if len(active):y=y[max(0,active[0]-240):min(len(y),active[-1]+480)]
    return y

def render(y,rate,high,duration=None):
    if duration is not None:
        # Preserve pitch when tightening action cues, then apply a small character tuning.
        filters=f'rubberband=tempo={len(y)/SR/duration:.5f}:pitch={rate}:transients=crisp,highpass=f=95,lowpass=f={high}'
        r=subprocess.run([FF,'-v','error','-f','f32le','-ar',str(SR),'-ac','1','-i','pipe:0','-af',filters,'-f','f32le','pipe:1'],input=y.astype('<f4').tobytes(),stdout=subprocess.PIPE,stderr=subprocess.PIPE,check=True)
        y=np.frombuffer(r.stdout,dtype='<f4').copy()
    else:
        y=np.interp(np.arange(0,len(y)-1,rate),np.arange(len(y)),y)
    k=min(160,len(y)//5);y[:k]*=np.linspace(0,1,k);y[-k:]*=np.linspace(1,0,k)
    return y

def write(path,y,rms):
    y=y-y.mean();y=np.tanh(y);y*=min(.72/max(.001,np.max(np.abs(y))),rms/max(.001,np.std(y)))
    y=np.concatenate((y,np.zeros(int(.025*SR))))
    with wave.open(str(path),'wb') as w:
        w.setparams((1,2,SR,len(y),'NONE','not compressed'));w.writeframes((y*32767).astype('<i2').tobytes())
    return y

preview=[]
for character,(first,second,third,rate,high) in PALETTES.items():
    folder=OUT/character;folder.mkdir(parents=True,exist_ok=True)
    a,b,c=source(first),source(second),source(third)
    # Keep the three distinct calls for hit variety. Faster short cues carry urgency;
    # the longer descending-tuned call serves as a defeat reaction.
    cues={
      'Idle 1':render(a,rate*.96,high,min(.75,len(a)/SR)),
      'Idle 2':render(b,rate*.94,high,min(.8,len(b)/SR)),
      'Run 1':np.concatenate([render(c,rate*1.06,high,.16),np.zeros(int(.09*SR)),render(a,rate*1.1,high,.19)]),
      'Run 2':np.concatenate([render(b,rate*1.09,high,.18),np.zeros(int(.12*SR)),render(c,rate*1.02,high,.17)]),
      'Hit 1':render(a,rate*1.12,high,.3),
      'Hit 2':render(b,rate*1.05,high,.37),
      'Hit 3':render(c,rate*1.16,high,.34),
      'Jump':render(c,rate*1.08,high,.26),
      'Knockout':render(b,rate*.78,high,.68),
    }
    for name,y in cues.items():
        y=write(folder/(name+'.wav'),y,.18 if name.startswith('Hit') else .14 if name=='Knockout' else .12)
        if name in ['Idle 1','Hit 1','Hit 2','Hit 3']:preview.extend([y,np.zeros(int(.22*SR))])
    preview.append(np.zeros(int(.65*SR)))
    print(character,first,second,third)
write(ROOT/'Temp/Creature Voices V3 Preview.wav',np.concatenate(preview),.15)
print('Replaced 45 creature voice cues; no human pain/gasp samples.')
