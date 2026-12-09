import cv2
from PIL import Image,ImageDraw
from pathlib import Path
out=Path('Documentation/ReferencePolish');out.mkdir(exist_ok=True)
v=cv2.VideoCapture('D:/Unity Recordings/new rec.mp4')
for name,times in [('overview',list(range(0,100,4))),('hit',[40.8+i*.14 for i in range(20)])]:
 sheet=Image.new('RGB',(1000, int((len(times)+3)//4)*160))
 for i,t in enumerate(times):
  v.set(0 if False else cv2.CAP_PROP_POS_MSEC,t*1000); ok,f=v.read()
  if not ok:continue
  im=Image.fromarray(cv2.cvtColor(f,cv2.COLOR_BGR2RGB));im.thumbnail((250,140));x=i%4*250;y=i//4*160;sheet.paste(im,(x,y));ImageDraw.Draw(sheet).text((x+5,y+140),f'{t:.2f}s',fill='white')
 sheet.save(out/(name+'.jpg'))
