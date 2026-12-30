using UnityEngine;
using UnityEngine.Rendering;
namespace SandstormCleanup
{
    public sealed class DustyWind : MonoBehaviour
    {
        public Transform follow;
        public Vector3 direction=new Vector3(1,0,.35f);
        [Range(0,1)] public float intensity=.35f;
        public GameObject dustSpecsPrefab, windFlowsPrefab;
        [Header("Dust storm")]
        [Range(0,1)] public float stormStrength=.75f;
        public float stormSpeed=11;
        public int stormParticleLimit=320;
        /// <summary>GPU budget of the dust sprites for one of the game's quality settings.</summary>
        [System.Serializable]
        public struct DustBudget
        {
            [Tooltip("Fraction of the authored particle count and emission rate.")]
            [Range(.05f,1)] public float particleScale;
            [Tooltip("Largest on-screen sprite size, as a fraction of screen height.")]
            [Range(.05f,.35f)] public float maxParticleSize;
            [Tooltip("Alpha multiplier so fewer sprites still read as the same haze.")]
            [Range(1,2)] public float alphaBoost;
            public DustBudget(float scale,float size,float boost){particleScale=scale;maxParticleSize=size;alphaBoost=boost;}
        }
        [Header("Quality settings (Low / Medium / High from the game's settings)")]
        [Tooltip("The big soft dust sprites stack over the whole screen when looking at the sky or horizon. " +
                 "On a Helio P35 / PowerVR GE8320 the authored storm (High) gives ~13.5 FPS at the sky, Medium ~26 FPS.")]
        public DustBudget low=new DustBudget(.15f,.12f,1.5f);
        public DustBudget medium=new DustBudget(.28f,.17f,1.35f);
        public DustBudget high=new DustBudget(1,.35f,1);
        /// <summary>Applied level: 1 Low, 2 Medium, 3 High.</summary>
        public int Level{get;private set;}
        float emissionScale=1, nextGustUpdate;
        readonly System.Collections.Generic.List<ParticleSystem> windLayers=new System.Collections.Generic.List<ParticleSystem>();
        // Authored values of each wind layer, so quality can be switched both ways at runtime.
        readonly System.Collections.Generic.List<(int max,float rate,Color color,float size)> windDefaults=new System.Collections.Generic.List<(int,float,Color,float)>();
        ParticleSystem.MinMaxGradient dustColor;
        ParticleSystem dust;
        Material material;
        Texture2D texture;
        Material sky;
        Material originalSky;
        BoxCollider shelter;
        OutpostDoor entrance, balcony;
        ParticleSystem doorwayDust;
        bool filterWind;
        float nextWisp, filterUntil;
        void Start()
        {
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogColor=new Color(.73f,.59f,.40f);RenderSettings.fogDensity=.0035f;
            if(RenderSettings.skybox&&RenderSettings.skybox.HasProperty("_SkyTint"))
            {
                originalSky=RenderSettings.skybox;sky=new Material(originalSky);
                sky.SetColor("_SkyTint",new Color(.70f,.54f,.36f));
                if(sky.HasProperty("_AtmosphereThickness"))sky.SetFloat("_AtmosphereThickness",1.5f);
                RenderSettings.skybox=sky;
            }
            if(dustSpecsPrefab&&windFlowsPrefab)
            {
                if(follow)transform.position=follow.position+Vector3.up*2-direction.normalized*10;
                SpawnWind(dustSpecsPrefab,false);
                SpawnWind(windFlowsPrefab,true);
            }
            texture=new Texture2D(64,64,TextureFormat.RGBA32,false);
            texture.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<64;y++)for(int x=0;x<64;x++){
                float r=Vector2.Distance(new Vector2(x+.5f,y+.5f),Vector2.one*32)/32;
                float turbulence=Mathf.PerlinNoise(x*.09f+7,y*.09f+19)*.7f+Mathf.PerlinNoise(x*.21f,y*.21f)*.3f;
                texture.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-r*r),2)*Mathf.Lerp(.3f,1,turbulence)));
            }
            texture.Apply();
            material=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            material.SetTexture("_BaseMap",texture);material.SetFloat("_Surface",1);
            material.SetFloat("_Blend",0);material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite",0);material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");material.renderQueue=3000;
            dust=gameObject.AddComponent<ParticleSystem>();dust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=dust.main;main.loop=true;main.prewarm=true;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=stormParticleLimit;
            main.startLifetime=new ParticleSystem.MinMaxCurve(4,7);main.startSize=new ParticleSystem.MinMaxCurve(5,11);main.startSpeed=0;
            main.startRotation=new ParticleSystem.MinMaxCurve(0,Mathf.PI*2);
            main.startColor=new ParticleSystem.MinMaxGradient(new Color(.70f,.48f,.25f,.23f),new Color(.89f,.69f,.40f,.29f));
            var shape=dust.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(48,7,48);
            var emission=dust.emission;emission.rateOverTime=60*stormStrength;
            var velocity=dust.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;
            velocity.x=direction.normalized.x*stormSpeed;velocity.y=.12f;velocity.z=direction.normalized.z*stormSpeed;
            var noise=dust.noise;noise.enabled=true;noise.strength=.8f;noise.frequency=.18f;noise.scrollSpeed=.4f;noise.quality=ParticleSystemNoiseQuality.Low;
            var color=dust.colorOverLifetime;color.enabled=true;var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.2f),new GradientAlphaKey(.7f,.7f),new GradientAlphaKey(0,1)});color.color=gradient;
            var renderer=dust.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.maxParticleSize=AuthoredMaxParticleSize;
            dustColor=main.startColor;
            SetupOutpost();
            ApplyLevel(CityQuality.Level);
            dust.Play();
        }
        void SetupOutpost()
        {
            var building=GameObject.Find("Countainer_House")?.transform.Find("Base_Container");
            if(!building)return;
            entrance=building.Find("Entrance")?.GetComponent<OutpostDoor>();
            balcony=building.Find("Balcony door")?.GetComponent<OutpostDoor>();
            // One local volume covers both floors. The balcony and front steps stay outdoors.
            var volume=new GameObject("Outpost wind shelter");
            volume.layer=2; // Ignore Raycast
            volume.transform.SetParent(building,false);
            shelter=volume.AddComponent<BoxCollider>();
            shelter.isTrigger=true;
            shelter.center=new Vector3(-19,5.02f,0);
            shelter.size=new Vector3(12.2f,6.42f,15.24f);

            var wisps=new GameObject("Doorway dust");
            wisps.transform.SetParent(building,false);
            doorwayDust=wisps.AddComponent<ParticleSystem>();
            doorwayDust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var m=doorwayDust.main;
            m.playOnAwake=false;m.maxParticles=4;m.simulationSpace=ParticleSystemSimulationSpace.World;
            m.startLifetime=1.15f;m.startSpeed=0;m.startSize=new ParticleSystem.MinMaxCurve(.35f,.68f);
            m.startColor=new Color(.84f,.65f,.39f,.095f);
            var shape=doorwayDust.shape;shape.enabled=false;
            var emit=doorwayDust.emission;emit.enabled=false;
            var fade=doorwayDust.colorOverLifetime;fade.enabled=true;fade.color=dust.colorOverLifetime.color;
            var r=doorwayDust.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.maxParticleSize=.14f;
            UpdateOutpost();
        }
        void Filter(ParticleSystem ps,bool active)
        {
            var t=ps.trigger;
            if(active)
            {
                t.SetCollider(0,shelter);
                t.enter=t.inside=ParticleSystemOverlapAction.Kill;
                t.exit=t.outside=ParticleSystemOverlapAction.Ignore;
                t.radiusScale=1;
            }
            t.enabled=active;
        }
        void UpdateOutpost()
        {
            if(!shelter||!follow)return;
            // No trigger work in the city. Unity handles overlaps without CPU particle readback.
            bool near=(follow.position-shelter.transform.TransformPoint(shelter.center)).sqrMagnitude<80*80;
            // World-space particles stay behind on fast travel. Keep filtering through their lifetime.
            if(near)filterUntil=Time.time+7.2f;
            bool active=near || Time.time<filterUntil;
            if(filterWind!=active)
            {
                filterWind=active;
                Filter(dust,active);
                foreach(var layer in windLayers)Filter(layer,active);
            }
            if(!near||Time.time<nextWisp||stormStrength<=0)return;
            nextWisp=Time.time+(Level==1?.9f:.6f);
            if(entrance&&entrance.IsOpen)Wisp(entrance,-shelter.transform.forward);
            if(balcony&&balcony.IsOpen)Wisp(balcony,shelter.transform.right);
        }
        void Wisp(OutpostDoor door,Vector3 inward)
        {
            var lateral=Vector3.Cross(Vector3.up,inward);
            var p=new ParticleSystem.EmitParams{
                position=door.transform.position-inward*.32f+Vector3.down*.82f+lateral*Random.Range(-.4f,.4f),
                velocity=inward*.95f+Vector3.up*.12f
            };
            doorwayDust.Emit(p,1);
        }
        const float AuthoredMaxParticleSize=.35f;
        /// <summary>Applies the dust budget of quality level 1 Low, 2 Medium or 3 High.</summary>
        public void ApplyLevel(int level)
        {
            Level=Mathf.Clamp(level,1,3);
            var b=Level==1?low:Level==2?medium:high;
            emissionScale=b.particleScale;
            if(dust)
            {
                var main=dust.main;
                main.maxParticles=Mathf.Max(1,Mathf.RoundToInt(stormParticleLimit*b.particleScale));
                main.startColor=new ParticleSystem.MinMaxGradient(Boost(dustColor.colorMin,b.alphaBoost),Boost(dustColor.colorMax,b.alphaBoost));
                dust.GetComponent<ParticleSystemRenderer>().maxParticleSize=b.maxParticleSize;
            }
            for(int i=0;i<windLayers.Count;i++)
            {
                var ps=windLayers[i];if(!ps)continue;var d=windDefaults[i];
                var main=ps.main;main.maxParticles=Mathf.Max(1,Mathf.RoundToInt(d.max*b.particleScale));
                main.startColor=Boost(d.color,b.alphaBoost);
                var emission=ps.emission;emission.rateOverTime=d.rate*emissionScale;
                ps.GetComponent<ParticleSystemRenderer>().maxParticleSize=Mathf.Min(d.size,b.maxParticleSize);
            }
        }
        /// <summary>Shows or hides every dust and wind sprite (used for on-device A/B measurements).</summary>
        public void SetVisible(bool visible)
        {
            if(doorwayDust)doorwayDust.GetComponent<ParticleSystemRenderer>().enabled=visible;
            if(dust)dust.GetComponent<ParticleSystemRenderer>().enabled=visible;
            foreach(var ps in windLayers)if(ps)ps.GetComponent<ParticleSystemRenderer>().enabled=visible;
        }
        static Color Boost(Color c,float boost)=>new Color(c.r,c.g,c.b,Mathf.Clamp01(c.a*boost));
        void SpawnWind(GameObject prefab,bool flow)
        {
            var instance=Instantiate(prefab,transform);
            instance.name=flow?"Desert wind flows - Wind VFX URP":"Blowing sand - Wind VFX URP";
            foreach(var ps in instance.GetComponentsInChildren<ParticleSystem>(true))
            {
                ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var renderer=ps.GetComponent<ParticleSystemRenderer>();
                if(!renderer||!renderer.enabled)continue;
                var main=ps.main;main.loop=true;main.prewarm=true;main.playOnAwake=false;
                main.simulationSpace=ParticleSystemSimulationSpace.World;
                main.maxParticles=flow?48:180;
                main.startLifetime=new ParticleSystem.MinMaxCurve(4,7);
                main.startSpeed=0;
                main.startSize=new ParticleSystem.MinMaxCurve(3,7);
                main.startColor=flow?new Color(.87f,.72f,.46f,.16f):new Color(.81f,.65f,.40f,.24f);
                var emission=ps.emission;emission.enabled=true;emission.SetBursts(new ParticleSystem.Burst[0]);
                emission.rateOverTime=(flow?7:28)*Mathf.Clamp01(intensity/.48f);emission.rateOverDistance=0;
                var shape=ps.shape;shape.enabled=true;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(45,7,45);
                var velocity=ps.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;
                Vector3 drift=direction.normalized*(flow?5:4);
                velocity.x=drift.x;velocity.y=.05f;velocity.z=drift.z;
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                windLayers.Add(ps);
                windDefaults.Add((main.maxParticles,emission.rateOverTime.constant,main.startColor.color,renderer.maxParticleSize));
                ps.Play();
            }
        }
        void LateUpdate()
        {
            UpdateOutpost();
            // Follows the settings panel live: changing Low/Medium/High in game re-applies the budget.
            if(dust&&CityQuality.Level!=Level)ApplyLevel(CityQuality.Level);
            Vector3 wind=direction.sqrMagnitude>.001f?direction.normalized:Vector3.right;
            if(follow)transform.position=follow.position+Vector3.up*1.5f-wind*14;
            if(Time.time < nextGustUpdate) return;
            nextGustUpdate=Time.time+.1f;
            // Slow gusts alter existing particles as well as emission, without burst spawning.
            float gust=.7f+.3f*Mathf.PerlinNoise(Time.time*.09f,4.2f);
            float strength=Mathf.Clamp01(stormStrength)*gust;
            if(dust)
            {
                var emission=dust.emission;emission.rateOverTime=Mathf.Lerp(12,80,strength)*emissionScale;
                var velocity=dust.velocityOverLifetime;velocity.x=wind.x*stormSpeed*gust;velocity.z=wind.z*stormSpeed*gust;
            }
            foreach(var ps in windLayers)
            {
                var velocity=ps.velocityOverLifetime;velocity.x=wind.x*stormSpeed*gust;velocity.z=wind.z*stormSpeed*gust;
            }
            RenderSettings.fogDensity=Mathf.Lerp(.0035f,.008f,strength);
        }
        void OnDestroy(){if(material)Destroy(material);if(texture)Destroy(texture);if(sky){if(RenderSettings.skybox==sky)RenderSettings.skybox=originalSky;Destroy(sky);}}
    }
}
