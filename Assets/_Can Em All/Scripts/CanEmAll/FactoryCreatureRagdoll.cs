using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CanEmAll
{
    // Built once per pooled creature from its own skeleton; no duplicate animated model.
    [DefaultExecutionOrder(250)]
    public sealed class FactoryCreatureRagdoll : MonoBehaviour
    {
        public Material eyeMaterial;
        public Material eyelidMaterial;
        public bool Active { get; private set; }
        public bool Simulating { get; private set; }
        public int JointCount => bodies.Count;
        public bool EyesVisible => eyes && eyes.activeSelf;
        readonly List<Rigidbody> bodies=new List<Rigidbody>();
        readonly List<Collider> shapes=new List<Collider>();
        Transform[] bones;
        Vector3[] positions;
        Quaternion[] rotations;
        FactoryItem item;
        Rigidbody rootBody;
        CapsuleCollider torso;
        Vector3 originalCenter;
        float originalHeight, originalRadius;
        GameObject eyes;
        void Awake()
        {
            item=GetComponent<FactoryItem>(); rootBody=GetComponent<Rigidbody>();
            torso=GetComponent<CapsuleCollider>();
            originalCenter=torso.center;originalHeight=torso.height;originalRadius=torso.radius;
            bones=GetComponent<FactoryCreature>().visual.GetComponentsInChildren<Transform>();
            positions=bones.Select(t=>t.localPosition).ToArray();rotations=bones.Select(t=>t.localRotation).ToArray();
            var map=bones.GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());
            foreach(var name in new[]{"Head","UpperArm.L","Forearm.L","UpperArm.R","Forearm.R","Thigh.L","Shin.L","Thigh.R","Shin.R"})
            {
                if(!map.TryGetValue(name,out var bone))continue;
                var body=bone.gameObject.AddComponent<Rigidbody>();body.mass=name=="Head"?.35f:.10f;
                // Animated bones must not be overwritten by stale interpolated physics poses.
                body.isKinematic=true;body.interpolation=RigidbodyInterpolation.None;
                body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
                body.angularDamping=.7f;body.solverIterations=10;body.solverVelocityIterations=4;body.maxAngularVelocity=12;
                var shape=bone.gameObject.AddComponent<SphereCollider>();
                float radius=name=="Head"?.23f:name.StartsWith("Thigh")?.065f:.045f;
                shape.radius=radius/Mathf.Abs(bone.lossyScale.x);
                if(name=="Head")shape.center=bone.InverseTransformVector(transform.up*.09f+transform.forward*.06f);
                shape.enabled=false;shapes.Add(shape);
                var joint=bone.gameObject.AddComponent<CharacterJoint>();
                var parent=bone.parent;Rigidbody connected=null;
                while(parent&&parent!=transform&&!connected){connected=parent.GetComponent<Rigidbody>();parent=parent.parent;}
                joint.connectedBody=connected?connected:rootBody;
                joint.enablePreprocessing=false;joint.enableProjection=true;joint.projectionDistance=.025f;
                joint.lowTwistLimit=new SoftJointLimit{limit=-25};joint.highTwistLimit=new SoftJointLimit{limit=25};
                joint.swing1Limit=new SoftJointLimit{limit=name=="Head"?25:65};joint.swing2Limit=new SoftJointLimit{limit=35};
                bodies.Add(body);
            }
            var colliders=GetComponentsInChildren<Collider>(true);
            for(int i=0;i<colliders.Length;i++)for(int j=i+1;j<colliders.Length;j++)Physics.IgnoreCollision(colliders[i],colliders[j]);
            BuildEyes(map);
        }
        void BuildEyes(Dictionary<string,Transform> map)
        {
            eyes=new GameObject("Knockout X eyes");eyes.transform.SetParent(map["Head"],false);
            foreach(var name in new[]{"Eye.L","Eye.R"})
            {
                if(!map.TryGetValue(name,out var eye))continue;
                var mark=new GameObject(name+" cross");mark.transform.SetParent(eyes.transform,false);
                float side=Mathf.Sign(Vector3.Dot(eye.position-map["Head"].position,transform.right));
                mark.transform.position=eye.position+transform.up*.025f+transform.forward*.02f-transform.right*(side*.018f);
                mark.transform.rotation=transform.rotation;
                var lid=GameObject.CreatePrimitive(PrimitiveType.Sphere);lid.name="Closed eyelid";
                Destroy(lid.GetComponent<Collider>());lid.transform.SetParent(mark.transform,false);
                var lidScale=lid.transform.lossyScale;
                float eyeSpacing=Vector3.Distance(map["Eye.L"].position,map["Eye.R"].position);
                float lidWidth=Mathf.Min(.22f,eyeSpacing*.98f);
                lid.transform.localScale=new Vector3(lidWidth/lidScale.x,.205f/lidScale.y,.11f/lidScale.z);
                lid.GetComponent<Renderer>().sharedMaterial=eyelidMaterial;
                // Thin raised black strokes, attached to the physical head rather than billboards.
                foreach(float angle in new[]{45f,-45f})
                {
                    var bar=GameObject.CreatePrimitive(PrimitiveType.Cube);bar.name="X stroke";
                    Destroy(bar.GetComponent<Collider>());bar.transform.SetParent(mark.transform,false);
                    bar.transform.position=mark.transform.position+transform.forward*.06f;
                    bar.transform.rotation=transform.rotation*Quaternion.Euler(0,0,angle);
                    var scale=bar.transform.lossyScale;
                    bar.transform.localScale=new Vector3(.105f/scale.x,.023f/scale.y,.009f/scale.z);
                    var renderer=bar.GetComponent<Renderer>();renderer.sharedMaterial=eyeMaterial;
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            eyes.SetActive(false);
        }
        public void ResetPose()
        {
            Active=false;SetSimulation(false);eyes.SetActive(false);
            for(int i=0;i<bones.Length;i++){bones[i].localPosition=positions[i];bones[i].localRotation=rotations[i];}
            foreach(var b in bodies){b.position=b.transform.position;b.rotation=b.transform.rotation;}
            torso.center=originalCenter;torso.height=originalHeight;torso.radius=originalRadius;
        }
        public void KnockOut(Vector3 velocity,Vector3 spin)
        {
            var skin = GetComponentInChildren<SkinnedMeshRenderer>(true);
            bool hasDeadEyes = skin && skin.sharedMesh && skin.sharedMesh.GetBlendShapeIndex("Dead_Eyes") >= 0;
            Active=true;eyes.SetActive(!hasDeadEyes);
            torso.center=new Vector3(originalCenter.x,.28f,originalCenter.z);torso.height=.38f;torso.radius=.16f;
            rootBody.linearVelocity=velocity;rootBody.angularVelocity=spin;
            SetSimulation(true);
            foreach(var b in bodies){b.linearVelocity=velocity;b.angularVelocity=spin;}
        }
        public void Suspend() {if(Active)SetSimulation(false);}
        void SetSimulation(bool value)
        {
            Simulating=value;
            foreach(var b in bodies){if(!value&&!b.isKinematic){b.linearVelocity=Vector3.zero;b.angularVelocity=Vector3.zero;}b.isKinematic=!value;}
            foreach(var c in shapes)c.enabled=value;
        }
        void LateUpdate()
        {
            bool simulate=Active&&!item.isPlayerPicked&&!item.Container&&!rootBody.isKinematic;
            if(simulate!=Simulating)
            {
                SetSimulation(simulate);
                if(simulate)foreach(var b in bodies)b.linearVelocity=rootBody.linearVelocity;
            }
        }
        void OnDisable(){if(eyes)SetSimulation(false);}
    }
}
