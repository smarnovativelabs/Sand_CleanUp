from PIL import Image,ImageDraw
from pathlib import Path
files=sorted(Path('Documentation/RFPSMotion').glob('frame_*.png'));out=Image.new('RGB',(1600,205*((len(files)+4)//5)))
for i,p in enumerate(files):
 im=Image.open(p).convert('RGB');im.thumbnail((320,180));x=i%5*320;y=i//5*205;out.paste(im,(x,y+20));ImageDraw.Draw(out).text((x+4,y+3),p.name,fill='white')
out.save('Documentation/RFPSMotion/contact-sheet.jpg');print(len(files))
