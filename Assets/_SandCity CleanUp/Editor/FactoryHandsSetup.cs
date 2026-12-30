using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;

namespace CanEmAll.Editor
{
    public static class FactoryHandsSetup
    {
        const string Folder="Assets/CanEmAll/Art/Hands/";
        static Transform Bone(GameObject g,string name)=>g.GetComponentsInChildren<Transform>().First(t=>t.name==name);
        static void Solve(Transform upper,Transform lower,Transform hand,Vector3 target,Vector3 pole)
        {
            Vector3 shoulder=upper.position; float a=Vector3.Distance(shoulder,lower.position),b=Vector3.Distance(lower.position,hand.position);
            Vector3 dir=(target-shoulder).normalized;float d=Mathf.Clamp(Vector3.Distance(shoulder,target),.05f,a+b-.005f);
            target=shoulder+dir*d;
            float along=(a*a-b*b+d*d)/(2*d);float height=Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            Vector3 bend=Vector3.ProjectOnPlane(pole-shoulder,dir).normalized;
            var elbow=shoulder+dir*along+bend*height;
            upper.rotation=Quaternion.FromToRotation(lower.position-shoulder,elbow-shoulder)*upper.rotation;
            lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,target-lower.position)*lower.rotation;
            var middle=hand.GetComponentsInChildren<Transform>().First(t=>t.name.EndsWith("Mid1"));
            hand.rotation=Quaternion.FromToRotation(middle.position-hand.position,Vector3.forward)*hand.rotation;
        }
        static void Pose(GameObject g,float t,int active,bool carry,Dictionary<Transform,Quaternion> bind)
        {
            foreach(var pair in bind)pair.Key.localRotation=pair.Value;
            foreach(int side in new[]{-1,1})
            {
                string prefix=side<0?"LArm":"RArm";
                float thrust=active==side?Mathf.Clamp01(t):0;
                var target=Vector3.Lerp(new Vector3(side*.26f,1.25f,.36f),new Vector3(side*.075f,1.43f,.56f),thrust);
                if(carry)target=new Vector3(side*.32f,1.15f,.43f);
                Solve(Bone(g,prefix+"Upper1"),Bone(g,prefix+"Forearm1"),Bone(g,prefix+"Hand"),target,new Vector3(side*.65f,1.02f,.10f));
                foreach(var b in g.GetComponentsInChildren<Transform>().Where(b=>b.name.StartsWith(prefix)&& (b.name.Contains("Index")||b.name.Contains("Mid")||b.name.Contains("Ring")||b.name.Contains("Pinky"))))
                    b.localRotation=bind[b]*Quaternion.Euler(0,0,carry?-25:-65);
                var thumb=Bone(g,prefix+"Thumb1");var thumb2=Bone(g,prefix+"Thumb2");var hand=Bone(g,prefix+"Hand");
                var thumbTarget=hand.position+new Vector3(side*.01f,-.035f,.08f);
                thumb.rotation=Quaternion.FromToRotation(thumb2.position-thumb.position,thumbTarget-thumb.position)*thumb.rotation;
                thumb2.localRotation=bind[thumb2]*Quaternion.Euler(0,0,-35);
            }
        }
        static AnimationClip Clip(GameObject g,string name,int active,bool carry,Dictionary<Transform,Quaternion> bind)
        {
            var clip=new AnimationClip {name=name,frameRate=60};
            var bones=bind.Keys.ToArray();var tracks=new Dictionary<Transform,AnimationCurve[]>();
            foreach(var b in bones)tracks[b]=new[]{new AnimationCurve(),new AnimationCurve(),new AnimationCurve(),new AnimationCurve()};
            float[] times={0,.065f,.14f,.19f,.32f,.5f};float[] extension={0,-.12f,1,.92f,.2f,0};
            for(int i=0;i<times.Length;i++)
            {
                Pose(g,active==0?0:extension[i],active,carry,bind);
                foreach(var b in bones){var q=b.localRotation;var c=tracks[b];c[0].AddKey(times[i],q.x);c[1].AddKey(times[i],q.y);c[2].AddKey(times[i],q.z);c[3].AddKey(times[i],q.w);}
            }
            foreach(var b in bones){var path=AnimationUtility.CalculateTransformPath(b,g.transform);var c=tracks[b];for(int k=0;k<4;k++)clip.SetCurve(path,typeof(Transform),"m_LocalRotation."+"xyzw"[k],c[k]);}
            clip.EnsureQuaternionContinuity();
            var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=active==0;AnimationUtility.SetAnimationClipSettings(clip,settings);
            string assetPath=Folder+name+".anim";var old=AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
            if(old){EditorUtility.CopySerialized(clip,old);UnityEngine.Object.DestroyImmediate(clip);return old;}
            AssetDatabase.CreateAsset(clip,assetPath);return clip;
        }
        static Material Material(string name,Color color)
        {
            string path=Folder+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}
            mat.SetColor("_BaseColor",color);mat.SetFloat("_Smoothness",.22f);return mat;
        }
        [MenuItem("Can Em All/Polish/Install rigged hands")]
        public static string Install()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/Scenes/Can_Em_All.unity"||Application.isPlaying)throw new InvalidOperationException("Open Can_Em_All in Edit Mode");
            var player=UnityEngine.Object.FindFirstObjectByType<FactoryPlayer>();
            var existing=player.GetComponentInChildren<FactoryHands>(true);
            var root=existing?existing.gameObject:new GameObject("RFPS Animated Hands");root.transform.SetParent(player.view.transform,false);
            var rig=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"Models/Player/UnityPilot1boneArms2.FBX"));rig.name="Arms Rig";
            var animator=rig.GetComponent<Animator>();UnityEngine.Object.DestroyImmediate(animator);
            var skin=rig.GetComponentInChildren<SkinnedMeshRenderer>();var source=skin.sharedMesh;
            var mesh=new Mesh {name="RFPS Arms Only",vertices=source.vertices,normals=source.normals,tangents=source.tangents,uv=source.uv,boneWeights=source.boneWeights,bindposes=source.bindposes};
            var weights=source.boneWeights;var arm=new HashSet<int>();var hands=new HashSet<int>();
            for(int i=0;i<skin.bones.Length;i++){if(skin.bones[i].IsChildOf(Bone(rig,"LArmUpper1"))||skin.bones[i].IsChildOf(Bone(rig,"RArmUpper1")))arm.Add(i);if(skin.bones[i].IsChildOf(Bone(rig,"LArmHand"))||skin.bones[i].IsChildOf(Bone(rig,"RArmHand")))hands.Add(i);}
            Func<int,HashSet<int>,float> weight=(v,set)=>{var w=weights[v];return(set.Contains(w.boneIndex0)?w.weight0:0)+(set.Contains(w.boneIndex1)?w.weight1:0)+(set.Contains(w.boneIndex2)?w.weight2:0)+(set.Contains(w.boneIndex3)?w.weight3:0);};
            var sleeves=new List<int>();var gloves=new List<int>();var tris=source.triangles;
            for(int i=0;i<tris.Length;i+=3){if(weight(tris[i],arm)<.5f||weight(tris[i+1],arm)<.5f||weight(tris[i+2],arm)<.5f)continue;var list=(weight(tris[i],hands)+weight(tris[i+1],hands)+weight(tris[i+2],hands)>1.3f)?gloves:sleeves;list.Add(tris[i]);list.Add(tris[i+1]);list.Add(tris[i+2]);}
            mesh.subMeshCount=2;mesh.SetTriangles(sleeves,0);mesh.SetTriangles(gloves,1);mesh.RecalculateBounds();
            var oldMesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"RFPSArmsFinal.asset");if(oldMesh){EditorUtility.CopySerialized(mesh,oldMesh);UnityEngine.Object.DestroyImmediate(mesh);mesh=oldMesh;}else AssetDatabase.CreateAsset(mesh,Folder+"RFPSArmsFinal.asset");skin.sharedMesh=mesh;
            skin.sharedMaterials=new[]{Material("Factory Sleeves",new Color(.72f,.83f,.85f)),Material("Factory Gloves",new Color(.045f,.055f,.065f))};
            skin.quality=SkinQuality.Bone4;skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;skin.receiveShadows=false;skin.updateWhenOffscreen=true;
            Bone(rig,"LArmCollarbone").position+=Vector3.down*.45f;Bone(rig,"RArmCollarbone").position+=Vector3.down*.45f;
            var bind=rig.GetComponentsInChildren<Transform>().Where(t=>t.name.Contains("Arm")).ToDictionary(t=>t,t=>t.localRotation);
            var idle=Clip(rig,"FactoryHands_Idle",0,false,bind);var left=Clip(rig,"FactoryHands_PunchLeft",-1,false,bind);var right=Clip(rig,"FactoryHands_PunchRight",1,false,bind);var carry=Clip(rig,"FactoryHands_Carry",0,true,bind);
            Pose(rig,0,0,false,bind);
            var ctrl=AssetDatabase.LoadAssetAtPath<AnimatorController>(Folder+"FactoryHands.controller");
            if(!ctrl){ctrl=AnimatorController.CreateAnimatorControllerAtPath(Folder+"FactoryHands.controller");var sm=ctrl.layers[0].stateMachine;
            foreach(var entry in new[]{("Idle",idle),("PunchLeft",left),("PunchRight",right),("Carry",carry)}){var state=sm.AddState(entry.Item1);state.motion=entry.Item2;if(entry.Item1=="Idle")sm.defaultState=state;}}
            animator=rig.AddComponent<Animator>();animator.runtimeAnimatorController=ctrl;animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            rig.transform.SetParent(root.transform,false);rig.transform.localPosition=new Vector3(0,-1.55f,.10f);
            var handsComponent=existing?existing:root.AddComponent<FactoryHands>();
            if(existing&&existing.motionRoot)Undo.DestroyObjectImmediate(existing.motionRoot.gameObject);
            handsComponent.animator=animator;handsComponent.player=player;handsComponent.motionRoot=rig.transform;
            var grip=root.GetComponent<FactoryCrateGrip>();if(grip)Undo.DestroyObjectImmediate(grip);
            player.hands=handsComponent;
            if(player.bat)player.bat.rightWrist=Bone(rig,"RArmHand");
            if(player.leftHand)Undo.DestroyObjectImmediate(player.leftHand.gameObject);if(player.rightHand)Undo.DestroyObjectImmediate(player.rightHand.gameObject);
            player.leftHand=player.rightHand=null;
            var glovesMesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"RFPSGloves.asset");
            var sleevesMesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"TailoredSleeves.asset");
            if(glovesMesh && sleevesMesh)
            {
                skin.sharedMesh=glovesMesh;skin.sharedMaterials=new[]{skin.sharedMaterials[1]};
                var sleeveObject=new GameObject("Tailored Sleeves");sleeveObject.transform.SetParent(rig.transform,false);
                var sleevesRenderer=sleeveObject.AddComponent<SkinnedMeshRenderer>();
                sleevesRenderer.sharedMesh=sleevesMesh;sleevesRenderer.bones=new[]{Bone(rig,"LArmUpper1"),Bone(rig,"LArmForearm1"),Bone(rig,"RArmUpper1"),Bone(rig,"RArmForearm1")};
                sleevesRenderer.rootBone=rig.transform;sleevesRenderer.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Factory Sleeves.mat");
                sleevesRenderer.updateWhenOffscreen=true;sleevesRenderer.receiveShadows=false;sleevesRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            PrefabUtility.SaveAsPrefabAsset(root,"Assets/CanEmAll/Prefabs/AnimatedHands.prefab");
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            return "Rigged arms installed: "+sleeves.Count/3+" sleeve triangles, "+gloves.Count/3+" glove triangles; four skeletal clips";
        }
    }
}


