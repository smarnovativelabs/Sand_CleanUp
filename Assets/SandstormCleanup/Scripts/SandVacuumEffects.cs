using UnityEngine;
using UnityEngine.Rendering;

namespace SandstormCleanup
{
    // Bounded, reused systems: grains travel to the nozzle/bin; dust stays at the source.
    [DefaultExecutionOrder(100)] // Follow the vacuum's final pose in LateUpdate.
    public sealed class SandVacuumEffects : MonoBehaviour
    {
        // Same base colour as the Dune Ripples terrain texture in DeepBurialSetup.
        static readonly Color DuneSand=new Color(.72f,.54f,.32f);
        ParticleSystem suction, discharge, dust, shovel;
        ParticleSystem tipper;
        public bool Wide { get; set; }
        const float HalfBar=.39f;
        Mesh wind;
        MeshRenderer windRenderer;
        Material windMaterial;
        bool blowing;
        public void Airflow(bool active,bool outward)
        {
            if(!windRenderer)
            {
                if(!active)return;
                BuildWind();
            }
            if(windRenderer.enabled!=active)windRenderer.enabled=active;
            if(active && blowing!=outward)
            {
                blowing=outward;
                windMaterial.SetFloat("_Direction",outward?-1:1);
            }
        }

        // One static batch of curved strips, animated on the GPU in muzzle space.
        void BuildWind()
        {
            const int lanes=16,steps=12;
            var vertices=new Vector3[lanes*(steps+1)*2];
            var uv=new Vector4[vertices.Length];
            var indices=new int[lanes*steps*6];
            int v=0,k=0;
            for(int i=0;i<lanes;i++)
            {
                float seed=Mathf.Repeat(i*.618034f,1);
                float x=Mathf.Lerp(-HalfBar,HalfBar,(i+.5f)/lanes);
                bool thin=i%3==0;
                float width=thin?.007f:.054f+seed*.035f;
                for(int j=0;j<=steps;j++)
                {
                    float t=(float)j/steps;
                    float arc=4*t*(1-t);
                    float offset=x*(1+.9f*t)+(.04f*seed-.064f)*arc;
                    var centre=new Vector3(offset,.025f+t*(2.6f+seed*1.65f),-arc*(.05f+.13f*seed)-.1f*t);
                    var edge=Vector3.right*width*(.5f+t);
                    for(int side=-1;side<=1;side+=2)
                    {
                        vertices[v]=centre+edge*side;
                        uv[v++]=new Vector4(side,t,seed,thin?.66f:.23f);
                    }
                    if(j==0)continue;
                    indices[k++]=v-4;indices[k++]=v-3;indices[k++]=v-2;
                    indices[k++]=v-2;indices[k++]=v-3;indices[k++]=v-1;
                }
            }
            wind=new Mesh{name="Wide airflow",vertices=vertices,triangles=indices};
            wind.SetUVs(0,uv);
            wind.UploadMeshData(true);
            var go=new GameObject("Wide airflow");
            go.transform.SetParent(nozzle,false);
            go.AddComponent<MeshFilter>().sharedMesh=wind;
            windRenderer=go.AddComponent<MeshRenderer>();
            windRenderer.shadowCastingMode=ShadowCastingMode.Off;
            windRenderer.receiveShadows=false;
            windMaterial=new Material(Resources.Load<Shader>("WideAirflow"));
            windRenderer.sharedMaterial=windMaterial;
        }
        float pourRemainder;
        public void TipSand(Transform hinge,Vector3 destination)
        {
            if(!tipper)
            {
                tipper=Create("Sand grains - tipper",96,false,true);
                var main=tipper.main;
                main.gravityModifier=1;
                tipper.GetComponent<ParticleSystemRenderer>().maxParticleSize=.06f;
            }
            pourRemainder+=Time.deltaTime*200;
            int count=Mathf.Min(14,(int)pourRemainder);
            pourRemainder-=Mathf.Floor(pourRemainder);
            Vector3 origin=hinge.TransformPoint(new Vector3(0,.64f,-.97f));
            Vector3 velocity=(destination-origin)/.39f-Physics.gravity*.195f;
            for(int i=0;i<count;i++)
            {
                Color sand=DuneSand*Random.Range(.8f,1.16f);
                sand.a=1;
                tipper.Emit(new ParticleSystem.EmitParams{
                    position=origin+hinge.right*Random.Range(-.93f,.93f),
                    velocity=velocity+Random.insideUnitSphere*.44f,
                    startColor=sand,startLifetime=.41f,startSize=Random.Range(.17f,.32f)
                },1);
            }
        }
        readonly ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[240];
        Transform nozzle;
        Vector3 dumpTarget;
        Material material;
        Texture2D texture;
        float dumpEmission, dumpDustEmission;

        public void Initialize(Transform muzzle)
        {
            nozzle = muzzle;
            texture = new Texture2D(32,32,TextureFormat.RGBA32,false);
            texture.name = "Soft sand particle";
            texture.wrapMode = TextureWrapMode.Clamp;
            for(int y=0;y<32;y++)for(int x=0;x<32;x++)
            {
                float r = Vector2.Distance(new Vector2(x+.5f,y+.5f),Vector2.one*16)/16;
                texture.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-r*r),2)));
            }
            texture.Apply();
            material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            material.name = "Natural sand particles (runtime)";
            material.SetTexture("_BaseMap",texture);
            material.SetColor("_BaseColor",Color.white);
            material.SetFloat("_Surface",1); material.SetFloat("_Blend",0);
            material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite",0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue=3000;
            suction=Create("Sand grains - suction",240,false);
            discharge=Create("Sand grains - dumping",160,false,true);
            dust=Create("Sand dust - contact puffs",96,true);
            shovel=Create("Sand grains - shovel",48,false);
            var grains=shovel.main;
            grains.gravityModifier=.95f;
            shovel.GetComponent<ParticleSystemRenderer>().maxParticleSize=.019f;
        }

        ParticleSystem Create(string label,int capacity,bool cloud,bool dumping=false)
        {
            var go=new GameObject(label);go.transform.SetParent(transform,false);
            var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.loop=false;main.playOnAwake=false;
            main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=capacity;
            main.startSpeed=0;main.startLifetime=cloud?1.25f:1.15f;
            main.startSize=cloud?.6f:.05f;
            var emission=ps.emission;emission.enabled=false;
            var shape=ps.shape;shape.enabled=false;
            var color=ps.colorOverLifetime;color.enabled=true;
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(dumping?1:0,0),new GradientAlphaKey(1,.08f),
                    new GradientAlphaKey(1,(cloud || dumping) ? .65f : .94f),new GradientAlphaKey(0,1)});
            color.color=gradient;
            if(cloud)
            {
                var size=ps.sizeOverLifetime;size.enabled=true;
                size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.45f,1,2.3f));
                var noise=ps.noise;noise.enabled=true;noise.strength=.15f;
                noise.frequency=.6f;noise.scrollSpeed=.3f;noise.quality=ParticleSystemNoiseQuality.Low;
            }
            var renderer=go.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.maxParticleSize=cloud?.15f:.006f;
            return ps;
        }

        public void Scoop(Vector3 point,Vector3 normal)
        {
            if(!shovel)return;
            var origin=point+normal*.16f;
            Puff(origin,normal,5,.54f);
            for(int i=0;i<20;i++)
            {
                Color grain=DuneSand*Random.Range(.48f,.88f);
                grain.a=1;
                var scatter=Vector3.ProjectOnPlane(Random.insideUnitSphere,normal);
                shovel.Emit(new ParticleSystem.EmitParams{
                    position=origin+scatter*.25f,
                    velocity=Vector3.up*Random.Range(1.2f,2.3f)+normal*.65f+scatter*1.6f,
                    startLifetime=Random.Range(.36f,.57f),startSize=Random.Range(.04f,.085f),
                    startColor=grain
                },1);
            }
        }

        public void Collect(Vector3 point,Vector3 normal,float radius)
        {
            if(!suction)return;
            Vector3 tangent=Vector3.Cross(normal,Vector3.up);
            if(tangent.sqrMagnitude<.01f)tangent=Vector3.right;
            tangent.Normalize();Vector3 bitangent=Vector3.Cross(normal,tangent);
            float spread=Mathf.Clamp(radius*.12f,.18f,.65f);
            float distanceScale=Mathf.Clamp(Vector3.Distance(point,nozzle.position)/8,1,2);
            for(int i=0;i<14;i++)
            {
                Vector2 disk=Random.insideUnitCircle*spread;
                EmitGrain(suction,point+normal*Random.Range(.04f,.18f)+tangent*disk.x+bitangent*disk.y,distanceScale);
            }
            Puff(point+normal*.15f,normal,2,.55f);
        }

        public void Dump(Vector3 target,float deltaTime)
        {
            if(!discharge)return;
            dumpTarget=target;
            dumpEmission+=deltaTime*180;
            // Dust rises from the receiving sand, not from the gun.
            dumpDustEmission+=deltaTime*24;
            int puffs=Mathf.Min(4,Mathf.FloorToInt(dumpDustEmission));dumpDustEmission-=puffs;
            if(puffs>0)Puff(target,Vector3.up,puffs,.7f);
        }

        void EmitGrain(ParticleSystem ps,Vector3 position,float scale)
        {
            Color grain=DuneSand*Random.Range(.77f,1.17f);
            grain.a=1f;
            ps.Emit(new ParticleSystem.EmitParams{
                position=position,velocity=ps==discharge ? Vector3.zero : Vector3.up*Random.Range(.3f,.9f),
                startLifetime=Random.Range(.95f,1.25f),startSize=Random.Range(.012f,.035f)*scale,
                startColor=grain
            },1);
        }

        void Puff(Vector3 point,Vector3 normal,int count,float size)
        {
            for(int i=0;i<count;i++)dust.Emit(new ParticleSystem.EmitParams{
                position=point+Random.insideUnitSphere*.15f,
                velocity=normal*Random.Range(.2f,.55f)+new Vector3(.12f,.08f,.04f),
                startSize=Random.Range(size*.65f,size),startLifetime=Random.Range(.8f,1.5f),
                startColor=new Color(DuneSand.r,DuneSand.g,DuneSand.b,Random.Range(.14f,.23f))
            },1);
        }

        void LateUpdate()
        {
            if(!nozzle||!suction)return;
            Guide(suction,nozzle.position,false);
            Guide(discharge,dumpTarget,true);
            // Emit after steering so the first visible frame stays at the funnel lip.
            int count=Mathf.Min(24,Mathf.FloorToInt(dumpEmission));dumpEmission-=count;
            for(int i=0;i<count;i++)EmitGrain(discharge,nozzle.position+Random.insideUnitSphere*.012f+(Wide?nozzle.right*Random.Range(-.29f,.29f):Vector3.zero),1);
        }
        void Guide(ParticleSystem ps,Vector3 target,bool dumping)
        {
            int count=ps.GetParticles(buffer);
            for(int i=0;i<count;i++)
            {
                Vector3 delta=target-buffer[i].position;
                if(Wide && !dumping)
                    delta+=nozzle.right*((buffer[i].randomSeed%1024)/511.5f-1f)*(HalfBar*nozzle.lossyScale.x);
                float distanceSq=delta.sqrMagnitude;
                if(distanceSq < (dumping ? .018f : .012f*.012f)){buffer[i].remainingLifetime=0;continue;}
                float age=1-buffer[i].remainingLifetime/buffer[i].startLifetime;
                float phase=(buffer[i].randomSeed%1000)*.017f+age*12;
                Vector3 curl=Vector3.Cross(delta.normalized,Vector3.up)*Mathf.Sin(phase)*.45f;
                Vector3 lift=Vector3.up*(dumping?-age*.6f:(1-age)*.65f);
                // Straighten the last 30 cm so lift and swirl cannot hold grains above the opening.
                float drift=dumping ? 1f : Mathf.Clamp01(distanceSq/.09f);
                buffer[i].velocity=delta*8+(curl+lift)*drift;
            }
            ps.SetParticles(buffer,count);
        }
        public void Clear()
        {
            if(windRenderer)windRenderer.enabled=false;
            if(shovel)shovel.Clear();
            if(suction)suction.Clear();if(discharge)discharge.Clear();if(dust)dust.Clear();dumpEmission=0;dumpDustEmission=0;
        }
        void OnDisable()=>Clear();
        void OnDestroy(){if(wind)Destroy(wind);if(windMaterial)Destroy(windMaterial);if(material)Destroy(material);if(texture)Destroy(texture);}
    }
}
