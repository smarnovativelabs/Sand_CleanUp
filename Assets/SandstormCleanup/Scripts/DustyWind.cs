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
        readonly System.Collections.Generic.List<ParticleSystem> windLayers=new System.Collections.Generic.List<ParticleSystem>();
        ParticleSystem dust;
        Material material;
        Texture2D texture;
        Material sky;
        Material originalSky;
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
            renderer.maxParticleSize=.35f;
            dust.Play();
        }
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
                ps.Play();
            }
        }
        void LateUpdate()
        {
            Vector3 wind=direction.sqrMagnitude>.001f?direction.normalized:Vector3.right;
            if(follow)transform.position=follow.position+Vector3.up*1.5f-wind*14;
            // Slow gusts alter existing particles as well as emission, without burst spawning.
            float gust=.7f+.3f*Mathf.PerlinNoise(Time.time*.09f,4.2f);
            float strength=Mathf.Clamp01(stormStrength)*gust;
            if(dust)
            {
                var emission=dust.emission;emission.rateOverTime=Mathf.Lerp(12,80,strength);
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
