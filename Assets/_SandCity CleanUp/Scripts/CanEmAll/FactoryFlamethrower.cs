using System.Collections.Generic;
using UnityEngine;

namespace CanEmAll
{
    /// <summary>
    /// Flame stream for the fifth FactoryPistol gun (reference: Flame Thrower.mp4). While the attack button is held the gun
    /// calls <see cref="Tick"/> every fire interval: a cone in front of the crosshair (stopped by walls, growing from the
    /// nozzle at flameSpeed) burns every creature in it. Living creatures take damage, glow, keep running and get an
    /// after-burn; knocked-out bodies in the flame keep burning and char black. Visuals are built here at runtime:
    /// billowing flame puffs from the nozzle, trailing smoke, flames on every burning body and a flickering light.
    /// </summary>
    [DefaultExecutionOrder(152)]
    public sealed class FactoryFlamethrower : MonoBehaviour
    {
        public FactoryPistol gun;
        [Tooltip("Tip of the flamethrower viewmodel; the flame starts here.")]
        public Transform nozzle;

        [Header("Flame reach")]
        [Tooltip("Furthest distance the flame burns (metres from the camera).")]
        public float range = 6.5f;
        [Tooltip("Half angle of the burning cone around the crosshair (degrees).")]
        public float coneDegrees = 13;
        [Tooltip("Cone width right at the camera (the stream is already this wide at the nozzle).")]
        public float nearRadius = .45f;
        [Tooltip("How fast the stream grows out to full range after the trigger is pressed (m/s).")]
        public float flameSpeed = 16;
        [Tooltip("Creature body radius added to the cone test.")]
        public float creatureRadius = .35f;

        [Header("Visuals")]
        [Tooltip("Soft puff material (URP Particles Unlit, alpha blended) for the flame, smoke and body fire.")]
        public Material flameMaterial;
        public Material smokeMaterial;
        [Tooltip("Flame puffs per second from the nozzle while firing.")]
        public float flameRate = 95;
        public float smokeRate = 16;
        [Tooltip("Flame particles per second on each burning creature.")]
        public float bodyFireRate = 26;
        public float flameStartSpeed = 13;
        [Tooltip("Optional: the flame / smoke / body fire systems. Empty = built at start.")]
        public ParticleSystem flame, smoke, bodyFire;
        public Light glow;
        public float glowIntensity = 2.2f, glowRange = 6;

        [Header("Audio")]
        [Tooltip("Looping roar while the trigger is held.")]
        public AudioClip loopClip;
        [Tooltip("Whoosh when the stream ignites.")]
        public AudioClip igniteClip;
        [Range(0, 1)] public float loopVolume = .55f, igniteVolume = .6f;

        /// <summary>The stream is out right now.</summary>
        public bool Firing => gun && gun.Visible && Time.time < lastTick + Mathf.Max(.05f, gun.fireInterval) * 1.6f;
        /// <summary>Creatures burned by the last tick (for tests).</summary>
        public int LastTickTargets { get; private set; }
        public int BurningCount => burning.Count;

        float lastTick = -10, fireStart = -10, flameCarry, smokeCarry, loopLevel;
        bool wasFiring;
        AudioSource loopSource, oneShot;
        readonly Collider[] nearby = new Collider[96];
        readonly RaycastHit[] sight = new RaycastHit[16];
        readonly List<FactoryCreature> touched = new List<FactoryCreature>();
        readonly HashSet<FactoryCreature> burning = new HashSet<FactoryCreature>();
        readonly List<FactoryCreature> burningScratch = new List<FactoryCreature>();

        void Awake()
        {
            if (!gun) gun = GetComponent<FactoryPistol>();
            if (!flame) flame = BuildFlame();
            if (!smoke) smoke = BuildSmoke();
            if (!bodyFire) bodyFire = BuildBodyFire();
            if (!glow)
            {
                glow = new GameObject("Flame Glow").AddComponent<Light>();
                glow.transform.SetParent(transform, false);
                glow.type = LightType.Point; glow.color = new Color(1, .55f, .2f); glow.shadows = LightShadows.None;
            }
            glow.range = glowRange; glow.enabled = false;
        }

        /// <summary>One burn step (called by the gun every fire interval while the button is held).</summary>
        public void Tick()
        {
            if (!Firing || Time.time - lastTick > .4f) fireStart = Time.time;
            lastTick = Time.time;
            Resolve();
        }

        void Resolve()
        {
            touched.Clear();
            LastTickTargets = 0;
            var view = gun.player.view.transform;
            Vector3 origin = view.position, forward = view.forward;
            float reach = Mathf.Min(range, 1.2f + (Time.time - fireStart) * flameSpeed);
            float spread = Mathf.Tan(coneDegrees * Mathf.Deg2Rad);
            int count = Physics.OverlapSphereNonAlloc(origin, reach + creatureRadius, nearby, FactoryBarrierLayer.QueryMask, QueryTriggerInteraction.Ignore);
            int damage = gun.Damage;
            for (int i = 0; i < count; i++)
            {
                var creature = nearby[i].GetComponentInParent<FactoryCreature>();
                if (!creature || touched.Contains(creature) || creature.Delivering || !creature.gameObject.activeInHierarchy) continue;
                var item = creature.GetComponent<FactoryItem>();
                if (item && (item.isPlayerPicked || item.Container)) continue;
                touched.Add(creature);
                Vector3 centre = creature.transform.position + Vector3.up * .45f;
                if (creature.Health <= 0 && item && item.Body && !item.Body.isKinematic) centre = item.Body.worldCenterOfMass;
                Vector3 offset = centre - origin;
                float along = Vector3.Dot(offset, forward);
                if (along < 0 || along > reach + creatureRadius) continue;
                float lateral = (offset - forward * along).magnitude;
                if (lateral > nearRadius + along * spread + creatureRadius) continue;
                if (Blocked(origin, centre, creature)) continue;
                LastTickTargets++;
                burning.Add(creature);
                if (creature.Health > 0)
                {
                    if (creature.Hit(damage, forward, false, true)) gun.CountHit();
                }
                else creature.Ignite();
            }
        }

        /// <summary>A wall (anything but creatures and the player) between the camera and the target stops the flame.</summary>
        bool Blocked(Vector3 from, Vector3 to, FactoryCreature target)
        {
            Vector3 delta = to - from;
            int n = Physics.RaycastNonAlloc(from, delta.normalized, sight, delta.magnitude, FactoryBarrierLayer.QueryMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = sight[i].collider;
                if (c.transform.IsChildOf(gun.player.transform) || c.GetComponentInParent<FactoryCreature>() || c.GetComponentInParent<FactoryItem>()) continue;
                return true;
            }
            return false;
        }

        void LateUpdate()
        {
            bool firing = Firing && gun.Selected;
            var view = gun && gun.player ? gun.player.view.transform : null;
            if (firing && view)
            {
                Vector3 start = nozzle ? nozzle.position : view.position + view.right * .2f - view.up * .2f + view.forward * .6f;
                // Aim the stream at the crosshair a few metres out so it converges on what the player looks at.
                Vector3 aim = view.position + view.forward * Mathf.Min(range * .6f, 5f);
                var rotation = Quaternion.LookRotation(aim - start, view.up);
                flame.transform.SetPositionAndRotation(start, rotation);
                smoke.transform.SetPositionAndRotation(start + rotation * Vector3.forward * .3f, rotation);
                flameCarry += flameRate * Time.deltaTime;
                smokeCarry += smokeRate * Time.deltaTime;
                int f = (int)flameCarry, s = (int)smokeCarry;
                if (f > 0) { flame.Emit(f); flameCarry -= f; }
                if (s > 0) { smoke.Emit(s); smokeCarry -= s; }
                glow.enabled = true;
                glow.transform.position = start + rotation * Vector3.forward * 1.8f;
                glow.intensity = glowIntensity * (.75f + .25f * Mathf.PerlinNoise(Time.time * 14, .3f));
                if (!wasFiring) PlayIgnite();
            }
            else if (glow.enabled) glow.enabled = false;
            wasFiring = firing;
            UpdateBodyFire();
            UpdateAudio(firing);
        }

        void UpdateBodyFire()
        {
            if (burning.Count == 0) return;
            burningScratch.Clear();
            burningScratch.AddRange(burning);
            var emit = new ParticleSystem.EmitParams();
            foreach (var creature in burningScratch)
            {
                if (!creature || !creature.gameObject.activeInHierarchy || !creature.Burning) { burning.Remove(creature); continue; }
                var item = creature.GetComponent<FactoryItem>();
                if (item && (item.Container || item.isPlayerPicked)) { burning.Remove(creature); continue; } // vacuumed, carried or in a crate
                float expected = bodyFireRate * Time.deltaTime;
                int n = (int)expected + (Random.value < expected - (int)expected ? 1 : 0);
                if (n == 0) continue;
                Vector3 centre = item && item.Body && !item.Body.isKinematic ? item.Body.worldCenterOfMass : creature.transform.position + Vector3.up * .4f;
                for (int i = 0; i < n; i++)
                {
                    var p = Random.insideUnitSphere; p.y = Mathf.Abs(p.y) * .8f;
                    emit.position = centre + Vector3.Scale(p, new Vector3(.3f, .35f, .3f));
                    emit.velocity = Vector3.up * Random.Range(.4f, 1.1f) + Random.insideUnitSphere * .2f;
                    emit.applyShapeToPosition = false;
                    bodyFire.Emit(emit, 1);
                }
            }
        }

        void UpdateAudio(bool firing)
        {
            if (!loopClip) return;
            if (!loopSource)
            {
                loopSource = gameObject.AddComponent<AudioSource>();
                loopSource.clip = loopClip; loopSource.loop = true; loopSource.playOnAwake = false;
                loopSource.spatialBlend = 0; loopSource.dopplerLevel = 0; loopSource.volume = 0;
            }
            bool on = firing && FactoryAudioState.GameplayOn;
            loopLevel = Mathf.MoveTowards(loopLevel, on ? 1 : 0, Time.deltaTime * (on ? 8 : 3.5f));
            loopSource.volume = loopLevel * loopVolume;
            loopSource.pitch = 1.05f + .05f * Mathf.Sin(Time.time * 3.1f);
            if (loopLevel > 0 && !loopSource.isPlaying) loopSource.Play();
            else if (loopLevel <= 0 && loopSource.isPlaying) loopSource.Stop();
        }

        void PlayIgnite()
        {
            if (!igniteClip || !FactoryAudioState.GameplayOn) return;
            if (!oneShot)
            {
                oneShot = gameObject.AddComponent<AudioSource>();
                oneShot.playOnAwake = false; oneShot.spatialBlend = 0; oneShot.dopplerLevel = 0;
            }
            oneShot.pitch = Random.Range(.95f, 1.05f);
            oneShot.PlayOneShot(igniteClip, igniteVolume);
        }

        void OnDisable()
        {
            if (glow) glow.enabled = false;
            if (loopSource) loopSource.Stop();
            loopLevel = 0; wasFiring = false;
        }

        // ---- Particle systems (built in code so the look lives in one place) ----

        ParticleSystem NewSystem(string name, Material material, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var emission = ps.emission; emission.enabled = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortMode = ParticleSystemSortMode.YoungestInFront;
            renderer.maxParticleSize = 3;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var rotation = ps.rotationOverLifetime; rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            // Flame Puff.png holds four different puffs (2 x 2); each particle picks one.
            var sheet = ps.textureSheetAnimation; sheet.enabled = true;
            sheet.numTilesX = 2; sheet.numTilesY = 2;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0, 3.99f);
            ps.Play();
            return ps;
        }

        static ParticleSystem.MinMaxGradient Gradient(Color[] colors, float[] times, float[] alphas, float[] alphaTimes)
        {
            var g = new Gradient();
            var ck = new GradientColorKey[colors.Length]; for (int i = 0; i < colors.Length; i++) ck[i] = new GradientColorKey(colors[i], times[i]);
            var ak = new GradientAlphaKey[alphas.Length]; for (int i = 0; i < alphas.Length; i++) ak[i] = new GradientAlphaKey(alphas[i], alphaTimes[i]);
            g.SetKeys(ck, ak);
            return new ParticleSystem.MinMaxGradient(g);
        }

        void Collide(ParticleSystem ps, float dampen)
        {
            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.Low;
            int playerLayer = gun && gun.player ? 1 << gun.player.gameObject.layer : 0;
            collision.collidesWith = FactoryBarrierLayer.QueryMask & ~playerLayer & ~LayerMask.GetMask("Ignore Raycast", "Gun");
            collision.dampen = dampen; collision.bounce = 0; collision.lifetimeLoss = 0;
            collision.radiusScale = .35f;
            collision.enableDynamicColliders = false;
        }

        ParticleSystem BuildFlame()
        {
            var ps = NewSystem("Flame Stream", flameMaterial, 500);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.55f, .75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(flameStartSpeed * .85f, flameStartSpeed * 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(.3f, .45f);
            main.gravityModifier = -.3f;
            var shape = ps.shape; shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 5.5f; shape.radius = .04f;
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .45f), new Keyframe(.2f, 2.3f), new Keyframe(.6f, 4.6f), new Keyframe(1, 6f)));
            var color = ps.colorOverLifetime; color.enabled = true;
            color.color = Gradient(
                new[] { new Color(1, .97f, .6f), new Color(1, .82f, .28f), new Color(1, .52f, .1f), new Color(.85f, .25f, .05f), new Color(.3f, .18f, .14f) },
                new[] { 0, .25f, .55f, .8f, 1 },
                new[] { 0, 1, 1, .6f, 0 }, new[] { 0, .05f, .65f, .88f, 1 });
            var drag = ps.limitVelocityOverLifetime; drag.enabled = true;
            drag.limit = 100; drag.drag = 1.6f; drag.multiplyDragByParticleSize = false; drag.multiplyDragByParticleVelocity = false;
            var noise = ps.noise; noise.enabled = true;
            noise.strength = .9f; noise.frequency = .6f; noise.scrollSpeed = 1.2f; noise.quality = ParticleSystemNoiseQuality.Low;
            Collide(ps, .55f);
            return ps;
        }

        ParticleSystem BuildSmoke()
        {
            var ps = NewSystem("Flame Smoke", smokeMaterial ? smokeMaterial : flameMaterial, 160);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(flameStartSpeed * .55f, flameStartSpeed * .7f);
            main.startSize = new ParticleSystem.MinMaxCurve(.6f, .9f);
            main.gravityModifier = -.35f;
            var shape = ps.shape; shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 9; shape.radius = .08f;
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 1), new Keyframe(1, 3.4f)));
            var color = ps.colorOverLifetime; color.enabled = true;
            color.color = Gradient(new[] { new Color(.22f, .18f, .17f), new Color(.36f, .34f, .34f) }, new[] { 0f, 1 },
                new[] { 0, 0, .3f, 0 }, new[] { 0, .3f, .55f, 1 });
            var drag = ps.limitVelocityOverLifetime; drag.enabled = true;
            drag.limit = 100; drag.drag = 1.8f; drag.multiplyDragByParticleSize = false; drag.multiplyDragByParticleVelocity = false;
            var noise = ps.noise; noise.enabled = true;
            noise.strength = .5f; noise.frequency = .4f; noise.quality = ParticleSystemNoiseQuality.Low;
            Collide(ps, .5f);
            var renderer = ps.GetComponent<ParticleSystemRenderer>(); renderer.sortingFudge = 10; // behind the flame
            return ps;
        }

        ParticleSystem BuildBodyFire()
        {
            var ps = NewSystem("Burning Bodies", flameMaterial, 600);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .6f);
            main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(.22f, .42f);
            main.gravityModifier = -.5f;
            var shape = ps.shape; shape.enabled = false;
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .6f), new Keyframe(.3f, 1.2f), new Keyframe(1, .2f)));
            var color = ps.colorOverLifetime; color.enabled = true;
            color.color = Gradient(
                new[] { new Color(1, .95f, .6f), new Color(1, .6f, .18f), new Color(.8f, .22f, .06f) }, new[] { 0, .4f, 1 },
                new[] { 0, .95f, 0 }, new[] { 0, .15f, 1 });
            return ps;
        }
    }
}
