using System.Collections.Generic;
using UnityEngine;

namespace CanEmAll
{
    public sealed class FactoryReceiver : MonoBehaviour
    {
        public bool sellsCans;
        public FactorySession session;
        public FactoryMachineAudio machineAudio;
        [Header("Grinder (sellsCans = false)")]
        [Tooltip("Legacy fallback without solid cutters: height above the bottom of the intake where a corpse is ground.")]
        public float grindDepth = 0;
        [Tooltip("Legacy fall timeout without solid cutters. Solid cutters use Cutter Jam Timeout instead.")]
        public float maxFallSeconds = 1.6f;
        [Header("Cutter contact crushing")]
        [Min(2)] public int cutterHitsToCrush = 5;
        [Min(.1f)] public float cutterHitInterval = .45f;
        [Min(0)] public float cutterBounceSpeed = 3.2f;
        [Min(3)] public float cutterJamTimeout = 12f;
        [Min(.1f)] public float bloodFadeSeconds = 1.5f;
        [Tooltip("Optional roller/blade transforms that spin up while something is being ground. Must not be marked Static.")]
        public Transform[] rollers;
        public float rollerIdleSpeed = 90, rollerGrindSpeed = 900;
        [Tooltip("Degrees per second² the cutters spin up at shift start and wind down at shift end.")]
        public float rollerAcceleration = 240;
        [Tooltip("Top of the invisible player-only floor over the pit (world Y). Creatures and cans still fall through.")]
        public float playerLidTopY = 0;
        public AudioClip grindClip;
        [Range(0, 1)] public float grindVolume = .9f;

        [Header("Meat to can machine")]
        [Tooltip("Meat chunk model that rides from the grinder up the glass pipe into the can machine. Empty = meat is queued instantly.")]
        public Mesh meatMesh;
        public Material meatMaterial;
        public float meatScale = 1f;
        [Tooltip("Narrowest inside radius of the pipe in world metres.")]
        [Min(.01f)] public float pipeInnerRadius = .30f;
        [Tooltip("Clearance reserved for the pipe wall and bends in the centreline route.")]
        [Min(0)] public float pipeClearance = .05f;
        // A bounding sphere contains every orientation, including the chunk's random spin.
        float ChunkRadius => meatMesh ? meatMesh.bounds.extents.magnitude : 0;
        float ParentScale => Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y), Mathf.Abs(transform.lossyScale.z));
        float SafePipeRadius => Mathf.Max(0, pipeInnerRadius - pipeClearance);
        public float EffectiveMeatScale => Mathf.Min(Mathf.Max(0, meatScale), SafePipeRadius / Mathf.Max(.0001f, ChunkRadius * ParentScale));
        float ChunkWobble => Mathf.Min(.07f, Mathf.Max(0, SafePipeRadius - ChunkRadius * ParentScale * EffectiveMeatScale));
        public int chunksPerCreature = 4;
        [Tooltip("Seconds between chunks of the same creature.")]
        public float chunkSpacing = .18f;
        [Tooltip("Metres per second along the pipe.")]
        public float meatSpeed = 3.2f;
        [Tooltip("World-space route after the rollers: pit wall → pipe bottom → up the pipe → elbow → into the machine (last point is hidden inside it).")]
        public Vector3[] meatPath =
        {
            new Vector3(-6.13f, -1.7f, 10.3f), new Vector3(-6.13f, -1.05f, 9.53f), new Vector3(-6.13f, .55f, 9.53f),
            new Vector3(-6.13f, 1.05f, 9.3f), new Vector3(-6.13f, 1.22f, 8.9f), new Vector3(-6.13f, 1.22f, 8.2f),
            new Vector3(-6.2f, 1.0f, 7.4f)
        };

        struct Falling { public FactoryItem item; public float claimedAt, nextHit; public int hits; }
        bool hasSolidCutters;
        sealed class Chunk { public Transform transform; public Vector3 start, wobble, spinAxis; public float startTime, length; public int batch; }
        readonly List<Falling> falling = new List<Falling>();
        readonly List<Chunk> chunks = new List<Chunk>();
        readonly Stack<Transform> chunkPool = new Stack<Transform>();
        readonly Dictionary<int, int> batchRemaining = new Dictionary<int, int>(), batchType = new Dictionary<int, int>();
        readonly HashSet<int> enteringBatches = new HashSet<int>();
        public bool HasMeatEntering => enteringBatches.Count > 0;
        int nextBatch;
        Collider intake;
        AudioSource audioSource;
        float boostUntil, rollerSpeed;
        public int FallingCount => falling.Count;
        public int ChunksInTransit => chunks.Count;

        void Awake()
        {
            intake = GetComponent<Collider>();
            if (rollers != null)
                foreach (var roller in rollers)
                    if (roller && roller.GetComponent<FactoryCutter>()) hasSolidCutters = true;

            if (grindClip)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.spatialBlend = 1; audioSource.playOnAwake = false; audioSource.minDistance = 3;
            }
        }
        void OnTriggerEnter(Collider other) => Receive(other);
        void OnTriggerStay(Collider other) => Receive(other);
        void Receive(Collider other)
        {
            var item = other.GetComponentInParent<FactoryItem>();
            if (!item || item.isPlayerPicked) return;
            var crate = item.GetComponent<FactoryCrate>();
            if (crate)
            {
                crate.EmptyInto(this);
                if (sellsCans) crate.ScheduleChuteReturn();
            }
            else Accept(item);
        }
        public bool Accept(FactoryItem item)
        {
            if (!item || !item.available || item.Consumed || item.isPlayerPicked || item.Claimed) return false;
            if (sellsCans && item.kind == FactoryItemKind.Can)
            {
                bool hasSkin = item.TryGetComponent<FactoryCanSkin>(out var skin);
                bool shiny = hasSkin && skin.Shiny;
                int type = hasSkin ? Mathf.Max(0, skin.Variant) : 0;
                if (!item.Consume()) return false;
                session.SellCan(shiny, type); return true;
            }
            if (!sellsCans && item.kind == FactoryItemKind.Creature && session.CanQueue && session.MachinesRunning)
            {
                Claim(item); return true;
            }
            return false;
        }
        /// <summary>The corpse can no longer be grabbed; solid cutters bounce and crush it over repeated contacts.</summary>
        void Claim(FactoryItem item)
        {
            if (item.Container) item.Container.Remove(item);
            item.Claimed = true;
            var body = item.Body;
            if (body)
            {
                body.isKinematic = false;
                // Steer towards the pit centre so a corpse landing on the rim still drops in.
                Vector3 toCentre = transform.position - item.transform.position; toCentre.y = 0;
                Vector3 v = body.linearVelocity;
                body.linearVelocity = new Vector3(toCentre.x * 2.5f, Mathf.Min(v.y, 0), toCentre.z * 2.5f);
            }
            falling.Add(new Falling { item = item, claimedAt = Time.time });
        }
        float GrindHeight => intake ? intake.bounds.min.y + grindDepth : transform.position.y - 1;
        public void CutterContact(FactoryItem item, Vector3 point)
        {
            if (sellsCans || !session || !session.MachinesRunning) return;
            if (!item.Claimed && !Accept(item)) return;
            for (int i = 0; i < falling.Count; i++)
            {
                var f = falling[i];
                if (f.item != item || Time.time < f.nextHit) continue;
                f.hits++;
                f.nextHit = Time.time + cutterHitInterval;
                falling[i] = f;
                boostUntil = Time.time + .8f;
                if (f.hits >= cutterHitsToCrush)
                {
                    falling.RemoveAt(i);
                    Grind(item);
                    return;
                }
                // Accelerate the whole ragdoll together so joints don't stretch apart.
                Vector3 inward = Vector3.ProjectOnPlane(transform.position - item.transform.position, Vector3.up);
                inward = Vector3.ClampMagnitude(inward * 1.5f, 1.2f);
                float bounce = cutterBounceSpeed * Mathf.Lerp(1, .65f, (float)f.hits / cutterHitsToCrush);
                foreach (var body in item.GetComponentsInChildren<Rigidbody>())
                {
                    if (body.isKinematic) continue;
                    body.linearVelocity = inward + Vector3.up * bounce;
                    body.angularVelocity = new Vector3((f.hits % 2 == 0 ? 1 : -1) * 4, 1, 2);
                }
                if (item.TryGetComponent<FactoryCreature>(out var creature)) creature.CrushWounds((float)f.hits / Mathf.Max(1, cutterHitsToCrush - 1));
                FactoryBlood.Spray(point + Vector3.up * .08f, Vector3.up, 10, session.lowGore);
                if (machineAudio) machineAudio.Bite();
                else if (audioSource) audioSource.PlayOneShot(grindClip, grindVolume * .55f);
                return;
            }
        }
        public void StopMachines()
        {
            rollerSpeed = 0; boostUntil = 0;
            if (audioSource) audioSource.Stop();
        }
        void Update()
        {
            if (!sellsCans && session && !session.MachinesRunning)
            {
                StopMachines();
                // Preserve transit progress instead of jumping to the machine next shift.
                foreach (var chunk in chunks) chunk.startTime += Time.deltaTime;
                for (int i = 0; i < falling.Count; i++) { var f = falling[i]; f.claimedAt += Time.deltaTime; f.nextHit += Time.deltaTime; falling[i] = f; }
                return;
            }
            for (int i = falling.Count - 1; i >= 0; i--)
            {
                var f = falling[i];
                if (!f.item || f.item.Consumed || !f.item.gameObject.activeInHierarchy) { falling.RemoveAt(i); continue; }
                bool reached = !hasSolidCutters && f.item.transform.position.y <= GrindHeight;
                if (!reached && Time.time - f.claimedAt < (hasSolidCutters ? cutterJamTimeout : maxFallSeconds)) continue;
                falling.RemoveAt(i);
                Grind(f.item);
            }
            MoveChunks();
            if (rollers != null && rollers.Length > 0)
            {
                // Reference: the cutters run for the whole shift and stop when the shift ends.
                bool shift = !session || session.Phase == ShiftPhase.Working;
                float target = Time.time < boostUntil ? rollerGrindSpeed : shift ? rollerIdleSpeed : 0;
                float accel = target > rollerSpeed && target == rollerGrindSpeed ? rollerAcceleration * 8 : rollerAcceleration;
                rollerSpeed = Mathf.MoveTowards(rollerSpeed, target, accel * Time.deltaTime);
                // Neighbouring shafts counter-rotate so the teeth pull inward like a real shredder.
                for (int i = 0; i < rollers.Length; i++)
                    if (rollers[i] && !rollers[i].GetComponent<FactoryCutter>()) rollers[i].Rotate(Vector3.right, (i % 2 == 0 ? 1 : -1) * rollerSpeed * Time.deltaTime, Space.Self);
            }
        }
        public void ClearProcessing()
        {
            StopMachines(); boostUntil = 0;
            foreach (var chunk in chunks) ReleaseChunk(chunk.transform);
            chunks.Clear(); batchRemaining.Clear(); batchType.Clear(); enteringBatches.Clear(); nextBatch = 0;
            foreach (var entry in falling)
                if (entry.item && !entry.item.Consumed) { entry.item.Claimed = false; entry.item.Consume(); }
            falling.Clear();
        }
        public float RollerSpeed => rollerSpeed;
        void Grind(FactoryItem item)
        {
            Vector3 point = item.transform.position;
            int type = item.TryGetComponent<FactoryCreature>(out var creature) ? creature.TypeIndex | (creature.Shiny ? FactorySession.ShinyMeat : 0) : 0;
            item.Claimed = false; // Consume() handles the pool return and its own guards
            if (!item.Consume()) return;
            session.CreatureGround();
            if (falling.Count == 0) FadePitStains();
            boostUntil = Time.time + 1.1f;
            FactoryBlood.Spray(point + Vector3.up * .3f, Vector3.up, 34, session.lowGore);
            // A second burst at the mouth of the pit so the player sees it from the floor.
            if (intake) FactoryBlood.Spray(new Vector3(point.x, intake.bounds.max.y - .2f, point.z), Vector3.up, 14, session.lowGore);
            if (machineAudio) machineAudio.Crushed();
            else if (audioSource) audioSource.PlayOneShot(grindClip, grindVolume);
            SendMeat(point, type);
        }
        void FadePitStains()
        {
            // Include the blade surfaces below the intake trigger as well as the pit interior.
            Bounds bounds = intake ? intake.bounds : new Bounds(transform.position, Vector3.one);
            if (rollers != null)
                foreach (var roller in rollers)
                    if (roller)
                        foreach (var collider in roller.GetComponentsInChildren<Collider>()) bounds.Encapsulate(collider.bounds);
            bounds.Expand(.2f);
            FactoryBlood.FadeInBounds(bounds, bloodFadeSeconds);
        }
        /// <summary>Chunks ride the pipe; the creature is queued for canning once its last chunk is inside the machine.</summary>
        void SendMeat(Vector3 from, int type)
        {
            if (!meatMesh || meatPath == null || meatPath.Length == 0 || chunksPerCreature <= 0) { session.QueueMeat(type); return; }
            int batch = nextBatch++;
            batchRemaining[batch] = chunksPerCreature; batchType[batch] = type;
            for (int i = 0; i < chunksPerCreature; i++)
            {
                var c = new Chunk
                {
                    transform = GetChunk(), batch = batch, startTime = Time.time + i * chunkSpacing,
                    start = from + new Vector3(Random.Range(-.35f, .35f), 0, Random.Range(-.3f, .3f)),
                    wobble = Random.insideUnitSphere * ChunkWobble, spinAxis = Random.onUnitSphere
                };
                c.length = PathLength(c.start);
                c.transform.position = c.start;
                c.transform.rotation = Random.rotation;
                c.transform.gameObject.SetActive(false); // appears when its turn starts
                chunks.Add(c);
            }
        }
        void MoveChunks()
        {
            for (int i = chunks.Count - 1; i >= 0; i--)
            {
                var c = chunks[i];
                float travelled = (Time.time - c.startTime) * meatSpeed;
                if (travelled < 0) continue;
                if (!c.transform.gameObject.activeSelf) c.transform.gameObject.SetActive(true);
                if (travelled >= c.length)
                {
                    enteringBatches.Add(c.batch);
                    ReleaseChunk(c.transform); chunks.RemoveAt(i);
                    if (--batchRemaining[c.batch] == 0)
                    {
                        session.QueueMeat(batchType[c.batch]);
                        batchRemaining.Remove(c.batch); batchType.Remove(c.batch); enteringBatches.Remove(c.batch);
                    }
                    continue;
                }
                // Wobble uses only the clearance left after fitting the rotating mesh.
                c.transform.position = PointAlong(c.start, travelled) + c.wobble * Mathf.Sin(travelled * 5) * Mathf.Clamp01(travelled);
                c.transform.Rotate(c.spinAxis, 360 * Time.deltaTime, Space.World);
            }
        }
        float PathLength(Vector3 start)
        {
            float total = 0; Vector3 previous = start;
            foreach (var p in meatPath) { total += Vector3.Distance(previous, p); previous = p; }
            return total;
        }
        Vector3 PointAlong(Vector3 start, float distance)
        {
            Vector3 previous = start;
            foreach (var p in meatPath)
            {
                float leg = Vector3.Distance(previous, p);
                if (distance <= leg) return Vector3.Lerp(previous, p, leg > 0 ? distance / leg : 1);
                distance -= leg; previous = p;
            }
            return previous;
        }
        Transform GetChunk()
        {
            Transform chunk;
            if (chunkPool.Count > 0) chunk = chunkPool.Pop();
            else
            {
                var go = new GameObject("Meat chunk");
                go.transform.SetParent(transform, false);
                // Rotate around the geometry centre, not the imported model's offset pivot.
                var visual = new GameObject("Centred meat mesh");
                visual.transform.SetParent(go.transform, false);
                visual.transform.localPosition = -meatMesh.bounds.center;
                visual.AddComponent<MeshFilter>().sharedMesh = meatMesh;
                var renderer = visual.AddComponent<MeshRenderer>(); renderer.sharedMaterial = meatMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                chunk = go.transform;
            }
            chunk.localScale = Vector3.one * EffectiveMeatScale;
            return chunk;
        }
        void ReleaseChunk(Transform t) { t.gameObject.SetActive(false); chunkPool.Push(t); }
        void OnDrawGizmosSelected()
        {
            if (sellsCans || meatPath == null || meatPath.Length == 0) return;
            Gizmos.color = new Color(1, .4f, .3f);
            Vector3 previous = transform.position + Vector3.down * 1.5f;
            foreach (var p in meatPath) { Gizmos.DrawLine(previous, p); Gizmos.DrawWireSphere(p, .08f); previous = p; }
        }
    }
}
