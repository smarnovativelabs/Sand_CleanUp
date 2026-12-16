using UnityEngine;
using System.Linq;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace SandstormCleanup {
internal sealed class EdgeStage {
 internal System.Action<EdgeSchedule> Sample;
 internal System.Action Restore;
 internal Camera Camera;
 static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
 static float Ease(float a,float b,float t)=>SmoothStep(0,1,InverseLerp(a,b,t));
 static void Release(Object obj) {
 if(Application.isPlaying)Object.Destroy(obj);
 else Object.DestroyImmediate(obj);
 }
 internal void Build(SaveSystem save,EdgeSequence data) {
 var terrain=save.burial.GetComponent<Terrain>();var truck=save.vacuum.truck;
 var train=save.surfaces.First(x=>x.name=="Sakuragawa_Train").transform;
 var city=GameObject.Find("Sand_City");
 var oldPos=truck.transform.position;var oldRot=truck.transform.rotation;
 var wheelRot=truck.wheels.Select(x=>x.localRotation).ToArray();
 var trainPos=train.position;var floor=terrain.transform.position;
 var sun=RenderSettings.sun;var intensity=sun.intensity;var sunColor=sun.color;
 var fog=RenderSettings.fogColor;var density=RenderSettings.fogDensity;var prev=terrain.drawHeightmap;
 var hidden=new List<Renderer>();var all=new List<Object>();
 var blocks=save.surfaces.Select(x=>{var b=new MaterialPropertyBlock();x.GetComponent<Renderer>().GetPropertyBlock(b);return b;}).ToArray();
 Transform Node(string n,Transform parent=null){
 var obj=new GameObject(n);
 if(parent)obj.transform.SetParent(parent,false);else all.Add(obj);
 return obj.transform;}
 var root=Node("Edge film set");
 if(!Application.isPlaying)root.gameObject.hideFlags=HideFlags.HideAndDontSave;
 Restore=()=>{foreach(var o in all)if(o)Release(o);};
 var cam=Camera=Node("Prime lens",root).gameObject.AddComponent<Camera>();cam.enabled=true;cam.depth=100;cam.cullingMask=~((1<<11)|(1<<8)|(1<<5));cam.nearClipPlane=.035f;cam.farClipPlane=850;cam.allowMSAA=false;cam.allowHDR=false;
 Material Paint(string hex,bool lit=true){
 var m=new Material(lit?data.lit:data.unlit);m.hideFlags=HideFlags.HideAndDontSave;all.Add(m);
 ColorUtility.TryParseHtmlString("#"+hex,out var c);m.color=c;return m;}
 Material Cloud(string file){
 var a=data.Texture(file);var m=new Material(data.dust);all.Add(m);m.SetTexture("_BaseMap",a);m.SetFloat("_Surface",1);m.SetFloat("_SrcBlend",5);m.SetFloat("_DstBlend",10);m.SetFloat("_ZWrite",0);m.SetFloat("_Cull",0);m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.renderQueue=3000;return m;}
 var meshes=new Dictionary<PrimitiveType,UnityEngine.Mesh>();
 Transform Part(Transform p,Material mat,Vector3 pos,Vector3 size,PrimitiveType type=PrimitiveType.Cube){
 if(!meshes.TryGetValue(type,out var mesh)){var tmp=GameObject.CreatePrimitive(type);tmp.hideFlags=HideFlags.HideAndDontSave;meshes[type]=mesh=tmp.GetComponent<MeshFilter>().sharedMesh;tmp.SetActive(false);Release(tmp);}
 var q=Node("set",p);q.localPosition=pos;q.localScale=size;
 q.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=q.gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=mat;
 if(type==PrimitiveType.Quad){renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;}return q;}
 Transform Ball(Transform p,Material m,Vector3 a,Vector3 scale)=>Part(p,m,a,scale,PrimitiveType.Sphere);
 Transform Bar(Transform p,Material m,Vector3 a,Vector3 b,float w){
 var h=Part(p,m,(a+b)*.5f,V(w,(b-a).magnitude*.5f,w),PrimitiveType.Cylinder);
 h.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);return h;}
 void Hide(Renderer r){if(r&&!r.forceRenderingOff){hidden.Add(r);r.forceRenderingOff=true;}}
 var parked=new List<Renderer>();
 Restore=()=>{
 foreach(var r in hidden)if(r)r.forceRenderingOff=false;
 foreach(var r in parked)if(r)r.forceRenderingOff=false;
 if(terrain){terrain.transform.position=floor;terrain.drawHeightmap=prev;}
 for(int i=0;i<blocks.Length;i++)if(save && save.surfaces[i])save.surfaces[i].GetComponent<Renderer>().SetPropertyBlock(blocks[i]);
 if(train)train.position=trainPos;
 if(truck){truck.transform.SetPositionAndRotation(oldPos,oldRot);for(int i=0;i<wheelRot.Length;i++)truck.wheels[i].localRotation=wheelRot[i];}
 if(sun){sun.intensity=intensity;sun.color=sunColor;}
 RenderSettings.fogColor=fog;RenderSettings.fogDensity=density;
 foreach(var o in all)if(o)Release(o);
 };
 foreach(var r in save.player.transform.root.GetComponentsInChildren<Renderer>())Hide(r);
 foreach(var r in Object.FindObjectsByType<ParticleSystemRenderer>(FindObjectsSortMode.None))if(r.gameObject.scene==save.gameObject.scene)Hide(r);
 int split=hidden.Count;
 {
 foreach(var r in truck.GetComponentsInChildren<Renderer>())Hide(r);
 foreach(var r in truck.machine.GetComponentsInChildren<Renderer>())Hide(r);
 foreach(var r in city.GetComponentsInChildren<Renderer>())if(r.bounds.center.z>225||r.name.Contains("Ridge"))Hide(r);
 }
 parked.AddRange(hidden.Skip(split));hidden.RemoveRange(split,hidden.Count-split);
 bool before=true;
 var red=Paint("D03327");var complexion=Paint("CC8962");var gold=Paint("F3A633");var dark=Paint("1B2533");var white=Paint("F4E7CE");var blue=Paint("276F88");var hair=Paint("382329");var denim=Paint("334C61");var brass=Paint("EAA02F");brass.SetFloat("_Metallic",.55f);brass.SetFloat("_Smoothness",.66f);
 var early=Node("Before",root);
 var people=Node("Evacuees",early);
 var cast=new List<Transform>();
 for(int j=0;j<data.actors.Length;j++){
 var model=data.actors[j];
 var n=model.name.Replace("_Parabole_A","").Replace("-1","");
 bool kid=n=="Girl"||n=="Boy";
 var h=Object.Instantiate(model,people,false).transform;cast.Add(h);
 var imported=h.GetComponent<Animator>();if(imported)imported.enabled=false;
 h.localScale=Vector3.one*(j==0?1.08f:.94f+.027f*(j%4));
 foreach(var r in h.GetComponentsInChildren<Renderer>()){
 if(r is SkinnedMeshRenderer sk)sk.updateWhenOffscreen=true;
 r.sharedMaterials=r.sharedMaterials.Select(mat=>{
 var m=Paint("FFFFFF");m.SetFloat("_Smoothness",.13f);m.SetFloat("_Cull",0);
 var tx=data.Texture(kid?(mat.name.Contains("Hair")?"BlondHair_Parabole_A":model.name):n+(mat.name.Contains("Hair")?" Hair":" Atlas"));
 if(j==4||j==3)m.color=j==4?new Color(.92f,.67f,.62f):new Color(.67f,.85f,1);
 m.SetTexture("_BaseMap",tx);
 if(mat.name.Contains("Hair")){m.EnableKeyword("_ALPHATEST_ON");m.SetFloat("_AlphaClip",1);m.SetFloat("_Cutoff",.33f);}
 return m;}).ToArray();}
 }
 // Keep the wrist on the near grip as the shoulders bob during the walk.
 var bones=cast[0].GetComponentsInChildren<Transform>(true);
 Transform Bone(string suffix)=>bones.FirstOrDefault(b=>b.name.EndsWith(":"+suffix));
 var shoulder=Bone("RightArm");var elbow=Bone("RightForeArm");var hand=Bone("RightHand");
 var fingers=Bone("RightHandMiddle1");
 void HoldGrip(Vector3 grip){
     if(!shoulder||!elbow||!hand)return;
     var target=grip+V(-.075f,.009f,.008f);
     var delta=target-shoulder.position;
     float upper=Vector3.Distance(shoulder.position,elbow.position);
     float lower=Vector3.Distance(hand.position,elbow.position);
     float len=Clamp(delta.magnitude,Abs(upper-lower)+.001f,upper+lower-.001f);
     float along=(len*len+upper*upper-lower*lower)/(2*len);
     var pole=Vector3.ProjectOnPlane(V(0,-1,-.35f),delta).normalized;
     var bent=delta.normalized*along+pole*Sqrt(Max(0,upper*upper-along*along));
     shoulder.rotation=Quaternion.FromToRotation(elbow.position-shoulder.position,bent)*shoulder.rotation;
     elbow.rotation=Quaternion.FromToRotation(hand.position-elbow.position,target-elbow.position)*elbow.rotation;
     if(fingers)hand.rotation=Quaternion.FromToRotation(fingers.position-hand.position,grip-hand.position)*hand.rotation;
 }
 var bike=Node("Lina bike",early);
 Vector3 A=V(-.49f,.33f,0),B=V(.49f,.33f,0),C=V(0,.29f,0),D=V(-.14f,.77f,0),E=V(.32f,.78f,0);
 var rims=new List<Transform>();foreach(var centre in new[]{A,B}){var rim=Node("Spokes",bike);rim.localPosition=centre;rims.Add(rim);
 for(int i=0;i<32;i++){float a=i*PI/16,b=a+PI/16;
 var u=V(Cos(a),Sin(a),0);var v=V(Cos(b),Sin(b),0);
 Bar(bike,dark,centre+u*.31f,centre+v*.31f,.048f);if(i%2==0)Bar(rim,white,Vector3.zero,u*.29f,.006f);}}
 Bar(bike,red,A,C,.045f);Bar(bike,red,A,D,.034f);Bar(bike,red,D,C,.055f);Bar(bike,red,D,E,.046f);Bar(bike,red,C,E,.062f);Bar(bike,red,B,E,.047f);Bar(bike,dark,D,D+Vector3.up*.12f,.034f);Ball(bike,dark,D+Vector3.up*.14f,V(.26f,.085f,.14f));Bar(bike,dark,E,V(.29f,.995f,0),.035f);Bar(bike,dark,V(.29f,.995f,-.24f),V(.29f,.995f,.24f),.036f);Bar(bike,dark,V(0,.29f,-.06f),V(0,.29f,.06f),.14f);
 foreach(float side in new[]{-1f,1f})
 Bar(bike,dark,V(.29f,.995f,side*.145f),V(.29f,.995f,side*.245f),.052f);
 Bar(bike,dark,V(0,.29f,-.07f),V(.073f,.195f,-.07f),.019f);
 Part(bike,dark,V(.073f,.195f,-.07f),V(.09f,.025f,.08f));
 var ribbon=Part(bike,red,V(.29f,.85f,-.21f),V(.051f,.30f,.02f));var bell=Node("Lost bell",early);
 Ball(bell,brass,V(0,.035f,0),V(.119f,.09f,.119f));Bar(bell,dark,V(0,0,0),V(0,.022f,0),.125f);Bar(bell,brass,V(0,.07f,0),V(0,.09f,0),.028f);
 var sign=Node("Sign",early);sign.position=V(32,.57f,12);Bar(sign,steel(),Vector3.zero,V(0,2.3f,0),.08f);Material steel()=>denim;
 Part(sign,blue,V(0,2,0),V(1.65f,.55f,.1f));Part(sign,white,V(0,2,-.056f),V(1,.067f,.025f));
 foreach(var side in new[]{-1,1})Part(sign,white,V(.38f,2+side*.097f,-.063f),V(.31f,.065f,.028f)).localEulerAngles=V(0,0,-side*38);
 Part(early,denim,V(9,.22f,52.1f),V(16,.71f,4));
var contact=Ball(root,Paint("473F3B",false),Vector3.zero,V(3.6f,.024f,6.6f));contact.gameObject.SetActive(!before);
var tyreCloud=Cloud("ParticleCloudWhite");tyreCloud.SetColor("_BaseColor",new Color(.81f,.62f,.43f,.42f));
var cloud=new[]{Cloud("dust0"),Cloud("dust1"),Cloud("dust2"),Cloud("dust3")};var glow=Cloud("flare");
 var storm=Node("Front",root);var bank=new List<Transform>();
 for(int i=0;i<55;i++)bank.Add(Part(storm,before?cloud[i%4]:tyreCloud,Vector3.zero,Vector3.one,PrimitiveType.Quad));
 var grit=new List<Transform>();
 for(int i=0;i<25;i++)grit.Add(Part(storm,i%3==0?white:gold,Vector3.zero,V(.055f,.009f,.022f)));
 var lamps=new List<Transform>();
 for(int i=0;i<2;i++)lamps.Add(Part(root,glow,Vector3.zero,V(2,2,2),PrimitiveType.Quad));
 var veil=Cloud("Dust_01");veil.SetColor("_BaseColor",new Color(.81f,.52f,.32f,.56f));
var wisps=new List<Transform>();
for(int i=0;i<32;i++)wisps.Add(Part(storm,i%4==0?tyreCloud:veil,Vector3.zero,Vector3.one,PrimitiveType.Quad));
var plumes=new List<Transform>();var tones=new List<Material>();
 for(int i=0;i<12;i++){var mat=new Material(cloud[i%4]);all.Add(mat);float c=.44f+.33f*(i/4);mat.SetColor("_BaseColor",new Color(c,c*.98f,c*.92f,.67f));tones.Add(mat);}
 for(int i=0;i<160;i++)plumes.Add(Part(storm,tones[i%12],Vector3.zero,Vector3.one,PrimitiveType.Quad));
 var motes=new List<Transform>();var gritDark=Paint("71462B",false);var gritLight=Paint("EBAF64",false);
 for(int i=0;i<72;i++)motes.Add(Part(storm,i%2==0?gritDark:gritLight,Vector3.zero,Vector3.one,PrimitiveType.Quad));
 var junk=new List<Transform>();var wood=Paint("A96741");var metal=Paint("8F9EA8");var leather=Paint("533C2D");
for(int i=0;i<36;i++){
 var q=Node("Debris",storm);junk.Add(q);
 switch(i%9){
 case 0:
 Part(q,wood,Vector3.zero,V(1.48f,1.38f,1.4f));
 foreach(float z in new[]{-.74f,.74f}){
 Part(q,leather,V(0,0,z),V(1.8f,.15f,.09f)).localEulerAngles=V(0,0,40);
 foreach(float x in new[]{-.67f,.67f})Part(q,leather,V(x,0,z),V(.15f,1.48f,.1f));}break;
 case 1:
 Part(q,blue,Vector3.zero,V(2.6f,1.05f,.084f));Part(q,white,V(0,0,0),V(1.9f,.19f,.105f));Bar(q,dark,V(0,-1.65f,0),Vector3.zero,.11f);break;
 case 2:Part(q,metal,Vector3.zero,V(2.7f,1.23f,.08f));for(int b=-3;b<=3;b++)Part(q,denim,V(b*.36f,0,0),V(.085f,1.22f,.13f));break;
 case 3:Part(q,red,V(0,0,0),V(1,.2f,1));Part(q,red,V(0,.48f,.46f),V(1,.86f,.12f));foreach(int k in new[]{-1,1})foreach(int l in new[]{-1,1})Part(q,dark,V(k*.43f,-.42f,l*.42f),V(.09f,.81f,.09f));break;
 default:Part(q,i%2==0?leather:white,Vector3.zero,V(1.41f,.21f,.1f));break;
 }}
 // Keep the tyre, walker and cut-in on the same pavement line, clear of the raised lawn.
 var pathOffset=V(-.46f,0,0);
 var drift=Ball(early,Paint("C18B56"),pathOffset+V(33.70f,.48f,12.60f),Vector3.zero);
var edgeDust=new List<Transform>();
 for(int i=0;i<30;i++)edgeDust.Add(Part(root,tyreCloud,Vector3.zero,Vector3.one,PrimitiveType.Quad));
 var clean=new MaterialPropertyBlock();clean.SetTexture("_SandMask",Texture2D.blackTexture);clean.SetTexture("_PavingCoverage",Texture2D.blackTexture);
 bool? wasClean=null;
 float seed(int i)=>Mathf.Repeat(Sin(i*12.834f)*12498.4f,1f);
 var bankMeshes=bank.Select(q=>q.GetComponent<MeshRenderer>()).ToArray();
 var parkPosition=V(7,17.17f,251.5f);
 Sample=sequence=>{
 float t=sequence.weatherTime;
 bool hideCamp=sequence.truckTime<78;
 if(before!=hideCamp){
 before=hideCamp;
 foreach(var w in wisps)w.gameObject.SetActive(before);
 foreach(var q in plumes)q.gameObject.SetActive(before);
 foreach(var q in motes)q.gameObject.SetActive(before);
 foreach(var q in junk)q.gameObject.SetActive(before);
 
 foreach(var r in parked)if(r)r.forceRenderingOff=before;
 for(int i=0;i<bank.Count;i++)bankMeshes[i].sharedMaterial=before?cloud[i%4]:tyreCloud;
 contact.gameObject.SetActive(!before);
 }
 bool isClean=t<49;
 if(wasClean!=isClean){for(int i=0;i<blocks.Length;i++)save.surfaces[i].GetComponent<Renderer>().SetPropertyBlock(isClean?clean:blocks[i]);wasClean=isClean;}
 terrain.drawHeightmap=t>=30;
 early.gameObject.SetActive(t<49);people.gameObject.SetActive(t<25.6f);
 float rise=Ease(32.6f,48,t);
 terrain.transform.position=floor-Vector3.up*(1-rise)*14.7f;
 train.position=trainPos+Vector3.right*Min(165,Pow(Max(0,sequence.trainTime-27.05f),2)*1.34f);
 if(sequence.trainTime>=49) train.position=trainPos;
 float darken=Ease(11,30,t)*(1-Ease(48,56,t));
 sun.intensity=intensity*(1.04f-.69f*darken);
 sun.color=Color.Lerp(new Color(1,.947f,.84f),new Color(1,.59f,.22f),darken);
 float haze=(Ease(21,43,t)*.225f+Ease(43,49,t)*.775f)*(1-Ease(49,55,t));
 RenderSettings.fogDensity=Lerp(.0028f,.066f,haze);
 RenderSettings.fogColor=Color.Lerp(new Color(.65f,.78f,.85f),new Color(.65f,.49f,.346f),Max(haze,darken));
 t=sequence.bikeTime;
 if(t<49){
 bike.position=pathOffset+V(30.3f+3.06f*Clamp01(t/4.7f),.526f,13.75f);float Tilt(float second)=>-12*Ease(29.3f,29.88f,second)-69*Ease(29.88f,30.30f,second);
 bike.localEulerAngles=V(Tilt(t),0,0);
 foreach(var w in rims)w.localRotation=Quaternion.Euler(0,0,-Clamp01(t/4.7f)*565);ribbon.localEulerAngles=V(0,0,-20-Sin(t*9)*16-47*Ease(12,23,t));
 // Follow the handlebars until release. The bell hits on the recorded chime.
 float fall=Clamp01((t-29.88f)/.46f);
 var launch=bike.position+Quaternion.Euler(Tilt(Min(t,29.88f)),0,0)*V(.29f,1.02f,-.14f);
 var landing=pathOffset+V(33.60f,.535f,12.60f);
 var arc=Vector3.Lerp(launch,landing,fall);
 arc.y=Lerp(launch.y,landing.y,fall*fall);
 float bounce=Abs(Sin(Max(0,t-30.34f)*11))*Clamp01(1-(t-30.34f)*1.5f)*.085f;
 bell.position=arc+V(Ease(30.34f,31.27f,t)*.125f,bounce,0);
 drift.localScale=V(1.34f,.17f,.82f)*Ease(31.27f,32.28f,t);bell.eulerAngles=V(Tilt(Min(t,29.88f))*(1-fall),0,-fall*360);
 sign.gameObject.SetActive(t>=4.7f);sign.eulerAngles=V(0,0,-3*Sin(t*6)*darken-82*Ease(35,37,t));
 }
 for(int i=0;i<cast.Count;i++){
 var actor=cast[i];var cue=sequence.cast[i];
 actor.gameObject.SetActive(cue!=null);
 if(cue==null||!cue.motion)continue;
 cue.motion.SampleAnimation(actor.gameObject,Min(cue.motion.length,sequence.motionTime[i]));
 actor.localPosition+=cue.offset;
 if(i==0 && sequence.bikeTime<4.7f){
     actor.position+=pathOffset;
     HoldGrip(bike.position+V(.29f,.995f,.20f));
 }
 }
 t=sequence.truckTime;
 Vector3 Road(float x){
 float bend=Ease(-42,7,x);
 float roadY=17.285f+.10f*Ease(-16,-10,x);
 return V(x,Lerp(roadY,17.17f,Ease(-10,-5,x)),265.1f-13.6f*bend);}
 // Stop after 30 of 34 seconds on the arrival track (42 source seconds).
 float u=Clamp01((t-78)/37.05f);
 float d=u<.9f?u/.95f:1-(1-u)*(1-u)/.19f;
 float xx=Lerp(-51.5f,parkPosition.x,d);Vector3 car=Road(xx);
 car=Vector3.Lerp(car,parkPosition,Ease(.89f,1,d))+sequence.truckOffset;
 var rot=Quaternion.LookRotation(Road(xx+.1f)-Road(xx-.1f));
 if(!before){contact.SetPositionAndRotation(car+V(0,.012f,0),rot);truck.transform.SetPositionAndRotation(car,rot);
 for(int i=0;i<wheelRot.Length;i++)truck.wheels[i].localRotation=wheelRot[i]*Quaternion.Euler(d*60.73f/.81f*Rad2Deg,0,0);}
 t=sequence.cameraTime;
 void Shot(Vector3 eye,Vector3 aim,float fov,float roll=0){
 if(sequence.shot){eye+=sequence.shot.offset;aim+=sequence.shot.aimOffset;fov+=sequence.shot.lensOffset;}
 cam.transform.position=eye;cam.transform.rotation=Quaternion.LookRotation(aim-eye)*Quaternion.Euler(0,0,roll);cam.fieldOfView=fov;}
 void Dolly(float a,float b,Vector3 p,Vector3 end,Vector3 look,Vector3 to,float f,float lens){
 float q=InverseLerp(a,b,t);q=Lerp(q,SmoothStep(0,1,q),.37f);Shot(Vector3.Lerp(p,end,q),Vector3.Lerp(look,to,q),Lerp(f,lens,q));}
 if(t>=123)Dolly(123,131,V(-32,23,-13),V(-40,19,-29),V(-64,12,-37),V(-63,12,-37),46,40);
 else if(t>=120)Dolly(120,122.6f,V(-29,13,-22),V(-37,10,-33),V(-66,8,-37),V(-62,7.8f,-37),48,42);
 else if(t<4.7f)Shot(bike.position+V(-.78f+t*.23f,.75f+t*.068f,-2.20f-t*.035f),bike.position+V(.04f,.69f,0),46);
else if(t<8)Dolly(4.7f,8,V(30,6.4f,5),V(35,7.25f,3.5f),V(48,1.55f,17),V(50,1.6f,18),46,48);
else if(t<11)Dolly(8,11,V(-30,9,4),V(-36,10,2),V(-54,1,18),V(-55,1,18),42,44);
else if(t<15||t>=52&&t<58)Dolly(t<15?11:52,t<15?15:58,V(-65,9,41),V(-49,13,43),V(-42,16,89),V(-42,15,89),52,49);
else if(t<18.5f||t>=58&&t<62)Dolly(t<19?15:58,t<19?18.5f:62,V(38,t<19?8:19,51),V(31,t<19?10:23,52),V(18,9,91),V(19,9,91),44,40);
else if(t<22)Dolly(18.5f,22,V(31,36,14),V(24,39,25),V(-88,22,57),V(-98,26,57),53,49);
else if(t<25.6f)Dolly(22,25.6f,V(9.5f,4.65f,42.65f),V(7.7f,2.85f,45.3f),V(11.0f,1.55f,45.5f),V(10.2f,1.63f,52),78,42);
else if(t<28)Dolly(25.6f,28,V(-18,7,45),V(-15,6,46),V(-9,4,55),V(-6,5,55),44,42);
else if(t<32) {
 // Lead the fall instead of snapping the camera to the bell on impact.
 float k=Ease(29.18f,30.98f,t);
 var eye=Vector3.Lerp(V(34.45f,1.84f,13.05f),V(33.65f,.94f,11.86f),k);
 var focus=Vector3.Lerp(V(33.65f,1.585f,13.61f),V(33.61f,.579f,12.60f),Ease(29.65f,30.56f,t));
 focus.x+=.115f*Ease(30.34f,31.27f,t);
 Shot(eye+pathOffset,focus+pathOffset,34+27*Sin(k*PI));
}
else if(t<35)Dolly(32,35,V(29,10,40),V(37,12,39),V(28,3,55),V(61,4,55),50,53);
else if(t<38)Dolly(35,38,V(31,2.1f,6.6f),V(32,2.4f,7.1f),V(32,1.95f,12),V(33,1.33f,12),41,44);
else if(t<43)Dolly(38,43,V(-65,9,41),V(-49,16,43),V(-42,16,89),V(-42,15,89),51,52);
else if(t<52)Dolly(43,49,V(30,19,4),V(37,24,3),V(48,8,19),V(50,12,20),49,52);
else if(t<70)Dolly(62,70,V(63,26,-5),V(40,19,-5),V(21,5,48),V(12,5,48),50,48);
else if(t<78)Dolly(70,78,V(-74,46,8),V(-55,38,4),V(-6,6,48),V(5,6,53),49,46);
else if(t<82)Shot(car+V(-6,5.55f,-1.55f+.3f*(t-78)),car+V(5,2.15f,0),57-(t-78));
else if(t<86)Shot(car+V(.42f*(t-82),2.1f+.21f*(t-82),-11.85f),car+V(.36f,1.86f,0),36);
else if(t<94)Shot(car+rot*V(8.7f,4.5f+(t-86)*.21f,-7.6f),car+rot*V(0,1.78f,1),43);
else if(t<103)Dolly(94,103,V(-24,31,224),V(-13,27,225),V(-7,19,258),V(2,19,255),53,49);
else if(t<110)Shot(car+rot*V(-8.35f,7.05f,-12.5f),Vector3.Lerp(car+V(4,.9f,0),V(17,19.6f,255),.39f+.11f*Ease(103,110,t)),55);
else if(t<116)Shot(car+V(2.6f-Ease(110,116,t)*5.1f,2.5f,-11.85f),car+V(0,1.8f,0),39);
else Dolly(116,119.45f,V(5.25f,19.45f,254),V(8,18.85f,254.4f),V(18.58f,20.16f,258),V(18.58f,20.16f,258),64,66);
t=sequence.weatherTime;
bool wind=t>=10&&t<51;
storm.gameObject.SetActive(wind||!before);
var ct=cam.transform;
float Growth(int id)=>Ease(16.9f+id*.55f,23.9f+id*.55f,t);
 void Grow(Transform q,int id,float x,float z){
 float g=Growth(id);q.position=Vector3.Lerp(V(x,0,z),q.position,g);q.localScale*=g;}
 if(wind){
 for(int i=0;i<wisps.Count;i++){
 var q=wisps[i];int id=i/16;
 float k=seed(i+78);float p=Repeat(.173f*i+t*.147f,1);
 float h=i%4==0?p*.1f:p;
 float theta=i*32.31f+t*(2.3f+k*.8f);
 float scale=id==0?1:.68f;
 float r=scale*(5+14*Pow(h,3)+k*4+Exp(-h*12)*9);
 float px=(t-21)*4.7f-49+id*17;
 float pz=31+id*63;
 if(t>=32){px=(t-40)*10-64+id*36;pz=69-id*54;}
 if(t>31&&t<32&&i<12){
 // Feather each streak before it reaches the curb or wraps.
 float pass=Repeat(1.45f*t+.291f*i,1);
 q.position=pathOffset+V(33.04f+.93f*pass,.557f+.026f*Sin(i),12.50f+.2f*k);
 q.localScale=V(.43f,.118f,1)*(Ease(31.05f,31.97f,t)*Sin(PI*pass));
 q.rotation=ct.rotation*Quaternion.Euler(0,0,-8+11*k);continue;}
 q.position=V(px+Sin(h*4+t*.78f)*h*4+10*h*h+Cos(theta)*r,.6f+scale*h*49+Sin(theta),pz+Cos(h*5+t*.8f)*h*5+Sin(theta)*r);
 q.rotation=ct.rotation*Quaternion.Euler(0,0,Sin(theta)*14+10);
 q.localScale=V(14+15*h,6+6*h,1)*scale*Ease(15,19,t)*(1-Ease(42,46,t))*Sin(PI*p);Grow(q,id,px,pz);
 }
 for(int i=0;i<junk.Count;i++){
 var q=junk[i];int id=i/18;
 float k=seed(i+321);
 float h=Repeat(i*.113f+t*(.052f+.042f*k),1);
 float scale=id==0?1:.68f;
 float theta=i*4.44f+t*(1.48f+.64f*k)+h*1.3f;
 float escape=i%4==1?Ease(.56f,.94f,h):0;
 float radius=scale*(6+14*h*h+3*k+escape*25+1.3f*Sin(t*2+i));
 float px=(t-21)*4.7f-49+id*17;
 float pz=31+id*63;
 if(t>=32){px=(t-40)*10-64+id*36;pz=69-id*54;}
 q.position=V(px+Sin(h*4+t*.78f)*h*4+10*h*h+Cos(theta)*radius,1+scale*h*47+Sin(theta*2)*1.15f-escape*17,pz+Cos(h*5+t*.8f)*h*5+Sin(theta)*radius);
 q.rotation=Quaternion.Euler(t*(112+93*k)+i*36,theta*Rad2Deg,Sin(theta)*77+t*93);
 q.localScale=Vector3.one*scale*Ease(15,19,t)*(1-Ease(42,45,t))*Min(Ease(0,.08f,h),1-Ease(.89f,1,h))*(.68f+k*.67f);Grow(q,id,px,pz);
 }
 for(int i=0;i<160;i++){
 var q=plumes[i];int id=i/80;
 float h=Repeat(i*.0397f+t*.159f,1);
 float theta=i*12.321f+.47f*Sin(t*2+i)+t*(4.6f-h*2.8f)+5*h;
 float scale=id==0?1:.68f;
 float radius=scale*(1.7f+16*Pow(h,3.7f)+.48f*Sin(theta*3)+6*Exp(-h*18));
 float px=(t-21)*4.7f-49+id*17;
 float pz=31+id*63;
 if(t>=32){px=(t-40)*10-64+id*36;pz=69-id*54;}
 Vector3 pivot=V(px+Sin(h*4+t*.78f)*h*4+10*h*h,scale*h*53+1.13f*Sin(theta*2),pz+Cos(h*5+t*.8f)*h*5);
 q.position=pivot+V(Cos(theta)*radius,0,Sin(theta)*radius);
 q.rotation=ct.rotation*Quaternion.Euler(0,0,Sin(theta)*12+10);
 float rad=(2.9f+radius*1.12f)*Min(1,(1-h)*7)*Ease(13,19,t)*(1-Ease(42,46,t));
 q.localScale=V(rad*1.96f,rad*1.42f,1);Grow(q,id,px,pz);
 }
 float gust=Ease(15,23,t)*(.48f+.52f*Ease(20,46,t));
 for(int i=0;i<motes.Count;i++){
 var q=motes[i];float k=seed(i+7);
 float x=Repeat(t*(1.22f+1.28f*k)+i*1.357f,2.4f)-1.2f;
 float y=.88f*seed(33+i)-.44f+.07f*Sin(t*4+i*3+x*2);
 float depth=.8f+4*seed(i+52);
 q.position=ct.TransformPoint(V(x,y,1)*depth);q.rotation=ct.rotation*Quaternion.Euler(0,0,Sin(i*3+t*4+x*2)*9);
 float sz=gust*(.00055f+.0011f*Pow(k,5))*depth;
 q.localScale=V(sz*(1.3f+3*k),sz,1);
 }
 }
 if(wind||!before){
 for(int i=0;i<bank.Count;i++){
 var q=bank[i];q.gameObject.SetActive(wind||i<8);
 float r=seed(i+1),k=seed(i+116);
 q.rotation=ct.rotation*Quaternion.Euler(0,0,i*97+t*(8*r-4));
 if(wind){
 // The final gust advances from behind the roofs, then covers the lens.
 // Keep the quads clear of the near plane as the camera cranes upwards.
 if(t>=43){
     float cover=Ease(43.45f,48.3f,t);
     if(i<8){
         float depth=3+i*.83f;
         float sweep=1-Ease(43.5f+i*.21f,47.2f+i*.19f,t);
         q.position=ct.TransformPoint(V(-2.7f*sweep+.22f*Sin(t+i),.28f*Sin(i*3+t*.81f),1)*depth);
         q.localScale=Vector3.one*(depth*(1.55f+2.15f*cover));
     }else{
         q.position=V(2+((i-8)%12)*7+9*(t-43)+k*6,11+(i%4)*6+2*Sin(t+i),39+18*r);
         q.localScale=Vector3.one*(17+14*k);
     }
     continue;
 }
 // Keep a rolling dust ceiling behind the landmarks through the burial.
 if(i>=43 && t>=32){
    q.position=V(-148+(t-32)*5+i%6*49,32+16*Sin(i*13+t*.56f),127+(i%2)*24);
    q.localScale=Vector3.one*(94+28*k);continue;
 }
 
 float w=(40+50*k)*(1-Ease(27,36,t));if(t>=32&&t<38&&i%2==0){q.position=V(-98+4*(t-32)+r*10,10+40*k,-55+i*4);q.localScale=Vector3.one*78;continue;}if(t>=32){w=(19+26*k)*Ease(32,48,t);q.position=V((t-40)*14-37+r*28,2+7*k,-5+i*2.3f);q.localScale=Vector3.one*w;continue;}
 q.position=V(-177+(t-10)*5.7f+r*22,8+(i%3)*16+Sin(t*.48f+i)*6,-80+i*5+14*k);
 q.localScale=Vector3.one*w;
 }else{
 float p=Repeat(t*.5f+i*.125f,1);
 q.position=car+rot*V((i%2==0?-1:1)*1.37f,.21f+p*.59f,-3-p*3);
 q.localScale=Vector3.one*((1.36f+p*1.98f)*Sin(PI*p))*(1-Ease(111,116,t));}
 }
 for(int i=0;i<grit.Count;i++){
 var q=grit[i];q.gameObject.SetActive(wind&&i<25*Ease(14,37,t));
 q.position=ct.TransformPoint(V(Repeat(t*(6+6*seed(i))+i*13,16)-8,Sin(i*333+t*1.3f)*2,1+seed(i+504)*6));q.rotation=ct.rotation*Quaternion.Euler(0,0,Sin(i+t)*20);}
}
for(int i=0;i<2;i++){var q=lamps[i];q.gameObject.SetActive(!before&&sequence.truckTime>=82&&sequence.truckTime<84);q.position=car+rot*V((i==0?-1:1)*1.04f,1.43f,3.95f);q.rotation=ct.rotation;}
for(int i=0;i<edgeDust.Count;i++){
 var q=edgeDust[i];float phase=Repeat(i*.317f+t*.184f,1);
 var point=before?(i%3==0?V(-70,1,74):i%3==1?V(-13,1,73):V(10,1,72)):V(17,17.45f,i%2==0?250:263);
 float strength=before?Ease(12,34,t)*(1-Ease(47,59,t)):Ease(90,102,t)*(1-Ease(111,119,t));
 q.rotation=ct.rotation*Quaternion.Euler(0,0,10*Sin(t+i));
 q.position=point+V(phase*7-3,phase*2+seed(i)*2+(before?rise*9:0),seed(i+10)*3-1.5f);
 q.localScale=V(5,2.6f,1)*strength*Sin(PI*phase);}
 };
 }
}
}
