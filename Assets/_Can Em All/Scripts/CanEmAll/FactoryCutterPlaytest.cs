#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CanEmAll.Editor
{
    public sealed class FactoryCutterPlaytest : MonoBehaviour
    {
        FactorySession session;
        const string Report = "Temp/CutterPlaytest.txt";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (!File.Exists("Temp/RunCutterPlaytest.flag")) return;
            File.Delete("Temp/RunCutterPlaytest.flag");
            var s = FindFirstObjectByType<FactorySession>();
            if (!s) return;
            s.PersistProgress = false;
            var test = new GameObject("Cutter verification").AddComponent<FactoryCutterPlaytest>();
            test.session = s;
            File.WriteAllText(Report, "");
            test.StartCoroutine(test.Guard());
        }
        void Check(bool ok, string message)
        {
            File.AppendAllText(Report, (ok ? "PASS: " : "FAIL: ") + message + "\n");
            if (!ok) throw new Exception(message);
        }
        IEnumerator Guard()
        {
            var routine = Run();
            while (true)
            {
                bool more;
                try { more = routine.MoveNext(); }
                catch (Exception e) { File.AppendAllText(Report, e.ToString()); yield break; }
                if (!more) yield break;
                yield return routine.Current;
            }
        }
        IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1);
            var intro = FindFirstObjectByType<FactoryIntroduction>();
            if (intro) intro.enabled = false;
            session.shiftSeconds = 180;
            if (session.Phase == ShiftPhase.Upgrades) session.NextShiftButton();
            Time.timeScale = 1;
            yield return new WaitForSeconds(6);
            var player = session.player.GetComponent<Rigidbody>();
            player.position = session.elevator.position + Vector3.forward * 4;
            yield return new WaitForSeconds(1);
            Check(session.MachinesRunning, "Shift running");
            var receiver = FindObjectsByType<FactoryReceiver>(FindObjectsSortMode.None).First(r => !r.sellsCans);
            Check(receiver.rollers.All(t => t.GetComponent<MeshCollider>() && !t.GetComponent<MeshCollider>().isTrigger && t.GetComponent<Rigidbody>().isKinematic), "Four solid moving cutter colliders");
            for (int type = 0; type < session.creaturePrefabs.Length; type++)
            {
                var item = Instantiate(session.creaturePrefabs[type], new Vector3(-3, .2f, 18), Quaternion.identity);
                var creature = item.GetComponent<FactoryCreature>();
                creature.Spawn(session, type);
                creature.Hit(999, Vector3.forward);
                yield return new WaitForFixedUpdate();
                item.transform.position = new Vector3(-6.14f, -.5f, 11.4f);
                item.Body.position = item.transform.position;
                item.Body.linearVelocity = Vector3.down;
                Physics.SyncTransforms();
                int before = session.Processed, bounces = 0;
                bool partialSkin = false, fullyStripped = false;
                float start = Time.time, previousVelocity = -1;
                while (!item.Consumed && Time.time - start < 10)
                {
                    yield return new WaitForFixedUpdate();
                    float velocity = item.Body.linearVelocity.y;
                    if (velocity > 1.5f && previousVelocity <= 1.5f) bounces++;
                    previousVelocity = velocity;
                    partialSkin |= creature.CrushProgress > .05f && creature.CrushProgress < .95f;
                    fullyStripped |= !item.Consumed && creature.CrushProgress >= .999f;
                }
                Check(item.Consumed && session.Processed == before + 1, "Type " + type + " crushed once before jam timeout (" + (Time.time-start).ToString("F2") + "s)");
                Check(bounces >= 2, "Type " + type + " repeatedly bounces: " + bounces);
                Check(partialSkin && fullyStripped, "Type " + type + " gradually loses skin and shows full flesh before consumption");
                Check(!receiver.Accept(item), "Consumed creature cannot be queued twice");
                item.gameObject.SetActive(true);
                item.transform.position = new Vector3(-3, .2f, 18);
                item.ResetForSpawn();
                creature.Spawn(session, type);
                var block = new MaterialPropertyBlock();
                creature.GetComponentInChildren<SkinnedMeshRenderer>().GetPropertyBlock(block);
                Check(creature.CrushProgress == 0 && block.GetFloat("_CrushProgress") == 0, "Type " + type + " pooled respawn restores skin");
                Destroy(item.gameObject);
            }
            var hazard = FindFirstObjectByType<FactoryPitHazard>();
            hazard.enabled = false;
            player.position = new Vector3(-6.14f, -.6f, 11.4f);
            player.transform.position = player.position;
            player.linearVelocity = Vector3.zero;
            yield return new WaitForSeconds(2);
            Check(player.position.y > -3.2f && player.position.y < -.5f, "Player lands inside pit on cutters: " + player.position);
            Check(true, "Cutter physics verification complete");
        }
    }
}
#endif
