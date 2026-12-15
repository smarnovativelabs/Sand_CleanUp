using UnityEditor;
using UnityEngine;
using System.IO;

namespace SandstormCleanup.Editor
{
    // Periodic wind field, baked offline. A 16 m repeat is shared by terrain and mesh coatings.
    internal static class WindSandBake
    {
        const int Size = 1024;
        const string Root = "Assets/SandstormCleanup/Terrain/";
        static float Random01(int x,int y)
        {
            unchecked
            {
                uint n=(uint)x*0x1f123bb5u+(uint)y*0x5f356495u+3391u;
                n=(n^(n>>16))*0x7feb352du;
                n=(n^(n>>15))*0x846ca68bu;
                return ((n^(n>>16))&0xffffffu)/16777216f;
            }
        }
        static float Noise(float u,float v,int sx,int sy)
        {
            float x=u*sx,y=v*sy;
            int i=Mathf.FloorToInt(x),j=Mathf.FloorToInt(y);
            x-=i;y-=j;x*=x*(3-2*x);y*=y*(3-2*y);
            i=(i%sx+sx)%sx;j=(j%sy+sy)%sy;
            int k=(i+1)%sx,l=(j+1)%sy;
            return Mathf.Lerp(Mathf.Lerp(Random01(i,j),Random01(k,j),x),
                              Mathf.Lerp(Random01(i,l),Random01(k,l),x),y)-.5f;
        }

        [MenuItem("Sandstorm/Rebuild wind sand textures")]
        internal static void Bake()
        {
            var pixels=new Color32[Size*Size];
            var heights=new float[Size*Size];
            for(int y=0;y<Size;y++)for(int x=0;x<Size;x++)
            {
                float u=(x+.5f)/Size,v=(y+.5f)/Size;
                float drift=Noise(u,v,5,4),gust=Noise(u+.28f,v,12,9);
                float broad=Noise(u+.4f,v+.12f,3,3);
                float mask=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.1f,.43f,drift+.42f*gust));
                float phase=u*36+v*9+drift*1.36f+.67f*gust+.2f*Noise(u,v,25,17);
                float a=Mathf.PI*2*phase;
                float crest=Mathf.Sin(a+.42f*Mathf.Sin(a))*.78f+
                            .22f*Mathf.Sin(2*Mathf.PI*(u*27+v*6+gust+drift));
                float ripple=crest*(.075f+.925f*mask);
                float speck=Random01(x,y)-.5f;
                float grit=Noise(u,v,214,243);
                float variation=.033f*broad+.022f*gust+.02f*Noise(u,v,46,33)+
                                .031f*ripple+.032f*grit+.081f*speck;
                if(speck<-.483f)variation-=.07f;
                float warmth=.042f*Noise(u,v+.43f,6,5);
                // URP terrain reads diffuse alpha as smoothness. Keep dry grains matte.
                pixels[y*Size+x]=new Color(.742f+variation,.568f+variation-warmth*.4f,
                                          .352f+variation-warmth,0);
                heights[y*Size+x]=ripple*.0042f+grit*.0017f+speck*.0014f;
            }
            Write("Wind Sand",pixels,Size,false);
            int half=Size/2;
            var normals=new Color32[half*half];
            float H(int x,int y)=>heights[(y&(Size-1))*Size+(x&(Size-1))];
            for(int y=0;y<Size;y+=2)for(int x=0;x<Size;x+=2)
            {
                var n=new Vector3(H(x-1,y)-H(x+1,y),H(x,y-1)-H(x,y+1),32f/Size).normalized;
                normals[y/2*half+x/2]=new Color(.5f+.5f*n.x,.5f+.5f*n.y,.5f+.5f*n.z,1);
            }
            Write("Wind Sand Normal",normals,half,true);
        }
        static void Write(string name,Color32[] colors,int size,bool normal)
        {
            var texture=new Texture2D(size,size,normal?TextureFormat.RGB24:TextureFormat.RGBA32,false,true);
            string path=Root+name+".png";
            try
            {
                texture.SetPixels32(colors);
                texture.Apply();
                File.WriteAllBytes(path,texture.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(texture); }
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var imp=(TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            imp.sRGBTexture=!normal;
            imp.alphaSource=normal?TextureImporterAlphaSource.None:TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency=false;
            imp.mipmapEnabled=true;
            imp.wrapMode=TextureWrapMode.Repeat;
            imp.filterMode=FilterMode.Trilinear;
            imp.anisoLevel=2;
            imp.isReadable=false;
            imp.maxTextureSize=size;
            var android=imp.GetPlatformTextureSettings("Android");
            android.overridden=true;
            android.maxTextureSize=size;
            android.format=TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
        }
    }
}
