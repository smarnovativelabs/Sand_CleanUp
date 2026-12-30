#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CanEmAll.Editor
{
    public sealed class FactoryPitRimPlaytest : MonoBehaviour
    {
        const string Report = "Temp/PitRimPlaytest.txt";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (!File.Exists("Temp/RunPitRimPlaytest.flag")) return;
            File.Delete("Temp/RunPitRimPlaytest.flag");
            var session = FindFirstObjectByType<FactorySession>(); session.PersistProgress = false;
            File.WriteAllText(Report, "");
            new GameObject("Pit rim verification").AddComponent<FactoryPitRimPlaytest>().StartCoroutine(Run());
        }
        static void Check(bool ok, string message)
        {
            File.AppendAllText(Report, (ok ? "PASS: " : "FAIL: ") + message + "\n");
            if (!ok) throw new Exception(message);
        }
        static IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1);
            var intro = FindFirstObjectByType<FactoryIntroduction>(); if (intro) intro.enabled = false;
            FindFirstObjectByType<FactorySession>().NextShiftButton();
            Time.timeScale = 1;
            var rim = GameObject.Find("Grinder Rim Collision").GetComponent<MeshCollider>();
            Check(rim.enabled && !rim.isTrigger && !rim.convex, "Solid concave rim follows the opening");
            var v = rim.sharedMesh.vertices; var t = rim.sharedMesh.triangles; int tested = 0;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                if (Vector3.Cross(b - a, c - a).normalized.y < .7f) continue;
                var center = (a + b + c) / 3;
                Check(rim.Raycast(new Ray(center + Vector3.up, Vector3.down), out var hit, 1.1f), "Rim top triangle " + tested++ + " supports contact");
            }
            Check(tested > 10, "All authored top faces checked");
            Check(!rim.Raycast(new Ray(new Vector3(-6.14f, 1, 11.12f), Vector3.down), out var opening, 2), "Central grinder opening remains clear");
            var probes = new List<Rigidbody>();
            int playerLayer = LayerMask.NameToLayer("Player");
            int creatureLayer = FindFirstObjectByType<FactorySession>().creaturePrefabs[0].gameObject.layer;
            foreach (int layer in new[] { playerLayer, creatureLayer })
            foreach (var position in new[] { new Vector3(-7.97f, .8f, 10), new Vector3(-7.97f, .8f, 12.5f), new Vector3(-4.3f, .8f, 10), new Vector3(-4.3f, .8f, 12.5f), new Vector3(-6.14f, .8f, 13.35f) })
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere); go.name = "Rim physics probe";
                go.layer = layer < 0 ? 0 : layer; go.transform.position = position; go.transform.localScale = Vector3.one * .24f;
                var body = go.AddComponent<Rigidbody>(); body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                probes.Add(body);
            }
            yield return new WaitForSeconds(2);
            foreach (var body in probes)
            {
                Check(body.position.y > .05f, "Physics body supported on rim: " + LayerMask.LayerToName(body.gameObject.layer) + " " + body.position);
                Destroy(body.gameObject);
            }
            File.AppendAllText(Report, "COMPLETE\n");
        }
    }
}
#endif
