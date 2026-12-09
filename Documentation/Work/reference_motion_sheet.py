from pathlib import Path
from PIL import Image,ImageDraw
files=sorted(Path('Documentation/ReferencePolish').glob('motion_*.png'))
s=Image.new('RGB',(1200,((len(files)+3)//4)*190))
for i,p in enumerate(files):
 im=Image.open(p);im.thumbnail((300,169));x=i%4*300;y=i//4*190;s.paste(im,(x,y));ImageDraw.Draw(s).text((x+4,y+171),p.stem,fill='white')
s.save('Documentation/ReferencePolish/motion-sheet.jpg')
print(len(files))
