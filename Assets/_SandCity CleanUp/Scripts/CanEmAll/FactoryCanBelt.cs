using System.Collections.Generic;
using UnityEngine;

namespace CanEmAll
{
    public sealed class FactoryCanBelt : MonoBehaviour
    {
        public FactorySession session;
        public Renderer beltRenderer;
        public float stepDistance = .55f, stepSeconds = .4f;
        sealed class Rider { public FactoryItem item; public bool landed, pausedFall; }
        readonly List<Rider> riders = new List<Rider>();
        int stepsPending;
        float stepRemaining, surfaceTravel;
        public int CompletedSteps { get; private set; }
        public bool Moving => stepRemaining > 0;
        [Tooltip("Material slot containing the belt surface.")]
        public int beltMaterialIndex;
        [Tooltip("Texture offset per metre of forward can movement, matching the belt UV direction.")]
        public Vector2 uvPerMetre = new Vector2(0, -.08385608f);
        MaterialPropertyBlock surfaceBlock;
        Vector2 authoredTiling, authoredOffset;
        public Vector2 SurfaceOffset { get; private set; }
        public void Register(FactoryItem item) { riders.RemoveAll(r => r.item == item); riders.Add(new Rider { item = item }); }
        void Awake()
        {
            if (!beltRenderer) beltRenderer = GetComponent<Renderer>();
            var materials = beltRenderer.sharedMaterials;
            if (beltMaterialIndex < 0 || beltMaterialIndex >= materials.Length || !materials[beltMaterialIndex]) return;
            var material = materials[beltMaterialIndex];
            string property = material.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
            authoredTiling = material.GetTextureScale(property);
            authoredOffset = material.GetTextureOffset(property);
            SurfaceOffset = authoredOffset;
            surfaceBlock = new MaterialPropertyBlock();
        }
        void FixedUpdate()
        {
            if(!session || !beltRenderer) return;
            var bounds=beltRenderer.bounds;
            for(int i=riders.Count-1;i>=0;i--)
            {
                var r=riders[i]; var item=r.item;
                if(!item || !item.gameObject.activeInHierarchy || item.Consumed || item.isPlayerPicked || item.Container) { riders.RemoveAt(i); continue; }
                var body=item.Body;
                if(!session.MachinesRunning) { if(!body.isKinematic) { body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;body.isKinematic=true;r.pausedFall=!r.landed; } continue; }
                if(r.pausedFall) { body.isKinematic=false;r.pausedFall=false; }
                if(!r.landed)
                {
                    var collider=item.GetComponent<Collider>();
                    if(collider && collider.bounds.min.y<=bounds.max.y+.025f && body.position.z>=bounds.min.z && body.position.z<=bounds.max.z && Mathf.Abs(body.position.x-bounds.center.x)<bounds.extents.x)
                    {
                        r.landed=true;body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;body.isKinematic=true;
                        body.position += Vector3.up * (bounds.max.y-collider.bounds.min.y+.005f);
                        stepsPending++;
                    }
                }
            }
            if(!session.MachinesRunning)return;
            if(stepRemaining<=0 && stepsPending>0) { stepsPending--;stepRemaining=stepDistance; }
            if(stepRemaining<=0)return;
            float duration=Mathf.Max(.18f,stepSeconds*session.ProcessingSeconds/Mathf.Max(.1f,session.processSeconds));
            float distance=Mathf.Min(stepRemaining,stepDistance/duration*Time.fixedDeltaTime);
            stepRemaining-=distance;surfaceTravel+=distance;
            foreach(var r in riders) if(r.landed && r.item && !r.item.isPlayerPicked) r.item.Body.MovePosition(r.item.Body.position+Vector3.back*distance);
            for(int i=riders.Count-1;i>=0;i--) if(riders[i].landed && riders[i].item.Body.position.z<bounds.min.z) {
                var body=riders[i].item.Body;body.isKinematic=false;body.linearVelocity=Vector3.back*.6f;riders.RemoveAt(i);
            }
            AnimateSurface();
            if(stepRemaining<=0)CompletedSteps++;
        }
        public void ClearProcessing()
        {
            // Finished cans remain available for sale, but no previous shift's belt step resumes.
            foreach (var rider in riders)
                if (rider.item && !rider.item.Consumed && !rider.item.isPlayerPicked)
                    rider.item.Body.isKinematic=false;
            riders.Clear(); stepsPending=0; stepRemaining=0; surfaceTravel=0; CompletedSteps=0;
            AnimateSurface();
        }
        void AnimateSurface()
        {
            if (surfaceBlock == null) return;
            SurfaceOffset = authoredOffset + Vector2.Scale(uvPerMetre, authoredTiling) * surfaceTravel;
            beltRenderer.GetPropertyBlock(surfaceBlock, beltMaterialIndex);
            var st = new Vector4(authoredTiling.x, authoredTiling.y, SurfaceOffset.x, SurfaceOffset.y);
            surfaceBlock.SetVector("_BaseMap_ST", st);
            surfaceBlock.SetVector("_MainTex_ST", st);
            beltRenderer.SetPropertyBlock(surfaceBlock, beltMaterialIndex);
        }
    }
}
