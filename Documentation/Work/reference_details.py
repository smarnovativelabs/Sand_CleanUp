import cv2
from PIL import Image,ImageDraw
v=cv2.VideoCapture('D:/Unity Recordings/new rec.mp4')
for name,times in [('running',[2+i*.1 for i in range(18)]),('eyes',[43.8,44.2,44.6,45,46,48])]:
 s=Image.new('RGB',(1200,((len(times)+2)//3)*250))
 for i,t in enumerate(times):
  v.set(cv2.CAP_PROP_POS_MSEC,t*1000);ok,f=v.read()
  im=Image.fromarray(cv2.cvtColor(f,cv2.COLOR_BGR2RGB));im.thumbnail((400,225));x=i%3*400;y=i//3*250;s.paste(im,(x,y));ImageDraw.Draw(s).text((x+4,y+227),str(t),fill='white')
 s.save('Documentation/ReferencePolish/'+name+'.jpg')
