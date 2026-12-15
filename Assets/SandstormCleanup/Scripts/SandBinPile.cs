using UnityEngine;
using UnityEngine.Rendering;

namespace SandstormCleanup
{
    // One small height grid per bin. Deposit-driven updates smoothly join three heaps.
    public sealed class SandBinPile : MonoBehaviour
    {
        Mesh pileMesh;
        Vector3[] vertices;
        float lastShapeFill=-1,shapeFill;
        static Material sharedMaterial;
        static int users;
        Transform mound;
        Vector3 loadedScale;
        internal void SetTipProgress(float progress)
        {
            if(!mound)return;
            mound.localScale=new Vector3(loadedScale.x,loadedScale.y*(1-progress),loadedScale.z*(1-progress));
            mound.localPosition=new Vector3(0,FloorHeight,-loadedScale.z*progress);
            if(progress>=1)mound.gameObject.SetActive(false);
        }
        MeshRenderer pileRenderer;
        public bool BlocksAim(Ray aim,float distance)=>
            pileRenderer && pileRenderer.bounds.IntersectRay(aim,out float entry) && entry<distance;
        bool ownsResources;
        const float FloorHeight=.355f;
        public Vector3 LandingPoint=>mound?mound.TransformPoint(new Vector3(-.5f,Height(-.5f,-.25f,shapeFill),-.25f)):transform.position+Vector3.up*FloorHeight;

        public void SetAmount(float kilograms,float fullAt)
        {
            if(kilograms<=0){if(mound)mound.gameObject.SetActive(false);return;}
            if(!mound)Create();
            mound.gameObject.SetActive(true);
            // Gentler early growth: avoid the cube-root curve's large initial size jump.
            float fill=Mathf.Clamp01(kilograms/fullAt);
            float scale=Mathf.Pow(fill,.6f);
            loadedScale=new Vector3(1.24f,1.3f*scale,.74f);
            SetTipProgress(0);
            // At the base dumping rate this updates roughly 10 times/second, with no idle work.
            if(lastShapeFill<0 || Mathf.Abs(fill-lastShapeFill)>=.002f || (fill==1 && lastShapeFill!=1))
            {
                shapeFill=lastShapeFill=fill;
                for(int i=0;i<vertices.Length;i++)vertices[i].y=Height(vertices[i].x,vertices[i].z,fill);
                pileMesh.vertices=vertices;pileMesh.RecalculateNormals();pileMesh.RecalculateBounds();
            }
        }
        static float Heap(float x,float z,float cx,float cz,float radius,float height)
        {
            float dx=(x-cx)/radius,dz=(z-cz)/radius;
            float h=Mathf.Max(0,1-dx*dx-dz*dz);
            return h*h*height;
        }
        static float Height(float x,float z,float fill)
        {
            float radius=Mathf.Lerp(.32f,.95f,Mathf.Sqrt(fill));
            float a=Heap(x,z,-.5f,-.25f,radius,1);
            float b=Heap(x,z,.5f,-.25f,radius,.86f);
            float c=Heap(x,z,0,.45f,radius,.93f);
            // Smooth union avoids intersecting surfaces and sharp seams between heaps.
            float peaks=Mathf.Pow(a*a*a*a+b*b*b*b+c*c*c*c,.25f);
            float edge=Mathf.Clamp01((1-x*x)*(1-z*z));
            float merge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.85f,fill));
            return Mathf.Lerp(peaks, .65f*Mathf.Pow(edge,.65f)+.35f*peaks,merge)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.15f,edge));
        }
        void Create()
        {
            if(!pileMesh)
            {
                const int columns=16,rows=12;
                vertices=new Vector3[(columns+1)*(rows+1)];
                var uv=new Vector2[vertices.Length];
                var triangles=new int[columns*rows*6];
                int t=0;
                for(int z=0;z<=rows;z++)for(int x=0;x<=columns;x++)
                {
                    float u=x/(float)columns,v=z/(float)rows;
                    float px=u*2-1,pz=v*2-1;
                    int i=z*(columns+1)+x;
                    vertices[i]=new Vector3(px,0,pz);uv[i]=new Vector2(u,v);
                }
                for(int z=0;z<rows;z++)for(int x=0;x<columns;x++)
                {
                    int i=z*(columns+1)+x;
                    triangles[t++]=i;triangles[t++]=i+columns+1;triangles[t++]=i+1;
                    triangles[t++]=i+1;triangles[t++]=i+columns+1;triangles[t++]=i+columns+2;
                }
                pileMesh=new Mesh{name="Merging sand heaps",vertices=vertices,uv=uv,triangles=triangles};
                pileMesh.MarkDynamic();
            }
            if(!sharedMaterial)
            {
                sharedMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Deposited dry sand",enableInstancing=true};
                sharedMaterial.SetColor("_BaseColor",new Color(.76f,.55f,.30f));
                sharedMaterial.SetFloat("_Smoothness",0);sharedMaterial.SetFloat("_Metallic",0);
                var terrain=FindFirstObjectByType<DeepSandBurial>();
                if(terrain)
                {
                    var layers=terrain.GetComponent<Terrain>().terrainData.terrainLayers;
                    if(layers.Length>0&&layers[0]&&layers[0].diffuseTexture)
                    {sharedMaterial.SetTexture("_BaseMap",layers[0].diffuseTexture);sharedMaterial.SetColor("_BaseColor",Color.white);}
                }
            }
            users++;ownsResources=true;
            var go=new GameObject("Deposited sand pile",typeof(MeshFilter),typeof(MeshRenderer));
            mound=go.transform;mound.SetParent(transform,false);mound.localPosition=Vector3.up*FloorHeight;
            go.GetComponent<MeshFilter>().sharedMesh=pileMesh;
            var renderer=go.GetComponent<MeshRenderer>();pileRenderer=renderer;renderer.sharedMaterial=sharedMaterial;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=true;
        }
        void OnDestroy()
        {
            if(mound)Destroy(mound.gameObject);
            if(pileMesh)Destroy(pileMesh);
            if(!ownsResources)return;
            users--;
            if(users<=0){if(sharedMaterial)Destroy(sharedMaterial);sharedMaterial=null;users=0;}
        }
    }
}
