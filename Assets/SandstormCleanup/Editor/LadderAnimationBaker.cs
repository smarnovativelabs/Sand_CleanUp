using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

namespace SandstormCleanup.Editor
{
    public static class LadderAnimationBaker
    {
        [Serializable] class Hand {public Vector3 position;public float curl;}
        [Serializable] class Sample {public float time;public Hand left,right;}
        [Serializable] class Track {public Sample[] samples;}
        const string Input="Assets/SandstormCleanup/Art/Animation/LadderGripTargets.json",Output="Assets/SandstormCleanup/Art/Animation/LadderClimb.anim";
        [InitializeOnLoadMethod] static void Schedule(){EditorApplication.delayCall+=()=>{if(!EditorApplication.isPlayingOrWillChangePlaymode && File.Exists(Input) && (!File.Exists("Assets/SandstormCleanup/Resources/LadderPoses.asset")||!File.Exists(Output)||File.GetLastWriteTimeUtc(Input)>File.GetLastWriteTimeUtc(Output)))Bake();};}
        [MenuItem("Sandstorm/Bake Blender Ladder Animation")]
        static void Bake()
        {
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Can Em All/Art/Hands/Models/Player/UnityPilot1boneArms2.FBX");
            var rig=UnityEngine.Object.Instantiate(source);rig.hideFlags=HideFlags.HideAndDontSave;
            try
            {
                rig.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                foreach(var a in rig.GetComponentsInChildren<Animator>())UnityEngine.Object.DestroyImmediate(a);
                var all=rig.GetComponentsInChildren<Transform>();var bones=all.Where(t=>t.name.Contains("Arm")&&t!=rig.transform).ToArray();
                var rotations=bones.Select(t=>t.localRotation).ToArray();var positions=bones.Select(t=>t.localPosition).ToArray();
                var curves=bones.Select(t=>Enumerable.Range(0,7).Select(_=>new AnimationCurve()).ToArray()).ToArray();
                Transform Bone(string n)=>all.First(t=>t.name==n);
                var track=JsonUtility.FromJson<Track>(File.ReadAllText(Input));
                var poses=ScriptableObject.CreateInstance<LadderPoseFrames>();poses.name="LadderPoses";
                poses.paths=bones.Select(t=>AnimationUtility.CalculateTransformPath(t,rig.transform)).ToArray();
                poses.frameCount=track.samples.Length;
                poses.positions=new Vector3[bones.Length*poses.frameCount];poses.rotations=new Quaternion[poses.positions.Length];
                int sampleIndex=0;
                foreach(var frame in track.samples)
                {
                    for(int i=0;i<bones.Length;i++){bones[i].localRotation=rotations[i];bones[i].localPosition=positions[i];}
                    foreach(int side in new[]{-1,1})
                    {
                        string prefix=side<0?"LArm":"RArm";var pose=side<0?frame.left:frame.right;
                        Bone(prefix+"Collarbone").position+=Vector3.down*.18f;
                        var upper=Bone(prefix+"Upper1");var lower=Bone(prefix+"Forearm1");var hand=Bone(prefix+"Hand");
                        var shoulder=upper.position;float a=Vector3.Distance(shoulder,lower.position),b=Vector3.Distance(lower.position,hand.position);
                        var dir=(pose.position-shoulder).normalized;float d=Mathf.Clamp(Vector3.Distance(shoulder,pose.position),.05f,a+b-.003f);
                        float along=(a*a-b*b+d*d)/(2*d);var bend=Vector3.ProjectOnPlane(new Vector3(side*.5f,1.02f,.1f)-shoulder,dir).normalized;
                        var elbow=shoulder+dir*along+bend*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
                        upper.rotation=Quaternion.FromToRotation(lower.position-shoulder,elbow-shoulder)*upper.rotation;
                        lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,shoulder+dir*d-lower.position)*lower.rotation;
                        var mid=Bone(prefix+"Mid1");hand.rotation=Quaternion.FromToRotation(mid.position-hand.position,new Vector3(0,.12f,1))*hand.rotation;
                        // Bend each phalanx towards the palm, independent of the FBX's local bone axes.
                        var index=Bone(prefix+"Index1");var pinky=Bone(prefix+"Pinky1");
                        var forward=(mid.position-hand.position).normalized;
                        var across=Vector3.ProjectOnPlane(index.position-pinky.position,forward).normalized;
                        var palmDown=Vector3.Cross(forward,across).normalized*side;
                        float closed=Mathf.InverseLerp(.2f,.82f,pose.curl);
                        foreach(string digit in new[]{"Index","Mid","Ring","Pinky"})
                        {
                            for(int joint=1;joint<=3;joint++)
                            {
                                var bone=Bone(prefix+digit+joint);
                                float openAngle=joint==1?4:joint==2?12:20;
                                float closedAngle=joint==1?15:joint==2?80:130;
                                float angle=Mathf.Lerp(openAngle,closedAngle,closed)*Mathf.Deg2Rad;
                                var desired=forward*Mathf.Cos(angle)+palmDown*Mathf.Sin(angle);
                                var current=bone.childCount>0?bone.GetChild(0).position-bone.position:bone.TransformDirection(Vector3.left);
                                bone.rotation=Quaternion.FromToRotation(current,desired)*bone.rotation;
                            }
                        }
                        for(int joint=1;joint<=3;joint++)
                        {
                            var bone=Bone(prefix+"Thumb"+joint);
                            var current=bone.childCount>0?bone.GetChild(0).position-bone.position:bone.TransformDirection(Vector3.left);
                            var closedDirection=(forward*(joint==1?.8f:.35f)-across*.65f+palmDown*(joint==1?.35f:.65f)).normalized;
                            bone.rotation=Quaternion.FromToRotation(current,Vector3.Slerp(current.normalized,closedDirection,Mathf.Lerp(.35f,1,closed)))*bone.rotation;
                        }
                    }
                    for(int i=0;i<bones.Length;i++)
                    {
                        var p=bones[i].localPosition;var q=bones[i].localRotation;
                        poses.positions[sampleIndex*bones.Length+i]=p;poses.rotations[sampleIndex*bones.Length+i]=q;
                        float[] values={p.x,p.y,p.z,q.x,q.y,q.z,q.w};
                        for(int j=0;j<7;j++)curves[i][j].AddKey(frame.time,values[j]);
                    }
                    sampleIndex++;
                }
                var clip=new AnimationClip{name="LadderClimb",frameRate=40};
                for(int i=0;i<bones.Length;i++)for(int j=0;j<7;j++)
                {
                    var curve=curves[i][j];for(int k=0;k<curve.length;k++){AnimationUtility.SetKeyLeftTangentMode(curve,k,AnimationUtility.TangentMode.Linear);AnimationUtility.SetKeyRightTangentMode(curve,k,AnimationUtility.TangentMode.Linear);}
                    clip.SetCurve(AnimationUtility.CalculateTransformPath(bones[i],rig.transform),typeof(Transform),j<3?"m_LocalPosition."+"xyz"[j]:"m_LocalRotation."+"xyzw"[j-3],curve);
                }
                clip.EnsureQuaternionContinuity();var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=true;AnimationUtility.SetAnimationClipSettings(clip,settings);
                Directory.CreateDirectory(Path.GetDirectoryName(Output));var old=AssetDatabase.LoadAssetAtPath<AnimationClip>(Output);
                if(old){EditorUtility.CopySerialized(clip,old);UnityEngine.Object.DestroyImmediate(clip);}else AssetDatabase.CreateAsset(clip,Output);
                const string posesPath="Assets/SandstormCleanup/Resources/LadderPoses.asset";
                var oldPoses=AssetDatabase.LoadAssetAtPath<LadderPoseFrames>(posesPath);
                if(oldPoses){EditorUtility.CopySerialized(poses,oldPoses);UnityEngine.Object.DestroyImmediate(poses);}else AssetDatabase.CreateAsset(poses,posesPath);
                AssetDatabase.SaveAssets();Debug.Log("Baked Blender ladder grip targets onto original controller arm rig.");
            }
            finally{UnityEngine.Object.DestroyImmediate(rig);}
        }
    }
}

