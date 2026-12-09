using UnityEngine;
using UnityEngine.AI;

namespace CanEmAll
{
    [RequireComponent(typeof(FactoryItem), typeof(NavMeshAgent), typeof(FactoryCreatureAudio))]
    public sealed class FactoryCreature : MonoBehaviour
    {
        public Transform visual;
        public int maxHealth = 5;
        public float walkSpeed = .3f;
        public float runSpeed = 3.6f;
        [Min(.01f)] public float walkAnimationSpeed = .24f;
        [Min(.01f)] public float runAnimationSpeed = 1.8f;
        [Tooltip("Every hit makes the creature run from the player for this long. Without further damage it then calms down and wanders again; the player being near does not scare it on its own.")]
        public float calmDownSeconds = 4;
        [Tooltip("How far ahead a flee destination is picked.")]
        public float fleeDistance = 6f;
        [Tooltip("NavMesh agent acceleration / turn speed while fleeing, so the run reaches full speed instead of braking at every waypoint.")]
        public float fleeAcceleration = 22, fleeAngularSpeed = 720;
        [Tooltip("Upper limit for the walk/run playback rate. The run clip moves its planted feet at runAnimationSpeed at rate 1, so a creature running at runSpeed needs runSpeed / runAnimationSpeed (about 2) or its feet slide.")]
        public float maxAnimationSpeed = 2.6f;
        float fleeUntil, wanderAcceleration, wanderAngularSpeed, shownAnimationSpeed, lastPlan = -10;
        /// <summary>Running from the player because of a recent hit.</summary>
        public bool Fleeing => Health > 0 && Time.time < fleeUntil;
        [Tooltip("Flee targets closer than this to a wall of the pen are penalised (two walls = corner).")]
        public float cornerMargin = 1.5f;
        [Tooltip("After any hit the creature panics: it flees regardless of distance, a little faster.")]
        public float panicSeconds = 1.6f, panicSpeedMultiplier = 1.1f;
        [Tooltip("Fist hit: brief stagger time and knock-back speed (the bat uses its own, larger values).")]
        public float punchStaggerSeconds = .16f, punchKnockSpeed = 2.6f;
        float panicUntil, reactionTilt = 24;
        public bool Panicking => Health > 0 && Time.time < panicUntil;
        public int Health { get; private set; }
        public FactorySession session;
        NavMeshAgent agent;
        FactoryItem item;
        Renderer[] renderers;
        MaterialPropertyBlock block;
        float nextDecision, flashUntil;
        Vector3 visualOrigin;
        Animator animator;
        float staggerUntil, reactionStart=-10;
        Vector3 knockVelocity, reactionDirection;
        Quaternion visualRotation;
        FactoryCreatureRagdoll ragdoll;
        FactoryCreatureAudio creatureAudio;
        bool deliverySoundStarted;
        float previousYaw, gaitLean, turnLean;
        float knockoutTime;
        public bool Delivering { get; private set; }
        public bool WaitingInTruck { get; private set; }
        Vector3 deliveryStart, deliveryLanding;
        float deliveryStarted;
        Transform cargoParent;
        Vector3 cargoLocalPosition;
        RigidbodyInterpolation deliveryInterpolation;
        bool landingPool = true;
        [Tooltip("Seconds a wounded creature leaves a drip trail after its last hit (reference 27.0-27.8s).")]
        public float bleedSeconds = 6;
        [Tooltip("Distance between drips while a wounded creature moves.")]
        public float dripSpacing = .32f;
        float bleedUntil;
        Vector3 lastDrip;
        [Tooltip("CanEmAll/Creature Wounds overlay: skin tears away to skull and ribs with each hit. Empty = no wounds.")]
        public Material woundMaterial;
        [Tooltip("Seconds for a wound to spread to its new size after a hit.")]
        public float woundSpreadSeconds = .2f;
        [Tooltip("Baked surface points (rest space / mesh height): head back, left, right, top; torso back, left, right; forehead.")]
        public Vector3[] woundAnchors;
        [Tooltip("Radius of a fresh wound, how much every older wound widens per hit, and the extra on a knockout.")]
        public float woundStartRadius = .085f, woundGrowth = .045f, woundKnockoutGrowth = .06f;
        SkinnedMeshRenderer body;
        const int MaxWounds = 4;
        readonly Vector4[] wounds = new Vector4[MaxWounds]; // xyz anchor, w target radius
        readonly float[] woundShownRadius = new float[MaxWounds];
        int woundCount;
        float crushTarget, crushShown;
        public float CrushProgress => crushShown;
        static readonly int CrushProgressId = Shader.PropertyToID("_CrushProgress");
        readonly System.Collections.Generic.List<int> usedAnchors = new System.Collections.Generic.List<int>();
        static readonly int[] WoundIds = { Shader.PropertyToID("_WoundA"), Shader.PropertyToID("_WoundB"), Shader.PropertyToID("_WoundC"), Shader.PropertyToID("_WoundD") };
        // Hit order: first wound on the back or a side of the head, then the torso, then elsewhere — never a used spot.
        static readonly int[][] AnchorPools = { new[] { 0, 1, 2 }, new[] { 4, 5, 6 }, new[] { 0, 1, 2, 3 }, new[] { 4, 5, 6, 3, 7 } };
        public int WoundCount => woundCount;
        public Vector3 WoundCentre(int i) => wounds[i];
        public bool Staggered => Health>0 && Time.time<staggerUntil;
        [Header("Fire (flamethrower)")]
        [Tooltip("Seconds a creature keeps burning (orange glow, flames on the body, after-burn damage) after the flame last touched it.")]
        public float burnSeconds = 2.5f;
        [Tooltip("After-burn: damage every this many seconds while burning and alive. 0 = no after-burn.")]
        public float afterBurnInterval = .7f;
        [Tooltip("Char gained per flame tick, and per second while the body burns. 1 = fully charred (dark, as in the reference).")]
        public float charPerTick = .05f, charPerSecond = .4f;
        [Tooltip("Body colour when fully charred (multiplies the skin).")]
        public Color charredTint = new Color(.16f, .1f, .09f);
        [Tooltip("Hot glow while burning (multiplies the skin, pulses).")]
        public Color burnTint = new Color(1.25f, .6f, .32f);
        float burnUntil, nextAfterBurn, charAmount;
        /// <summary>On fire right now (glow + flames on the body).</summary>
        public bool Burning => Time.time < burnUntil && !Delivering;
        /// <summary>0 = untouched, 1 = fully charred.</summary>
        public float Char => charAmount;
        /// <summary>Flame contact: sets the creature (alive or knocked out) on fire and chars it a little more.</summary>
        public void Ignite()
        {
            if (Delivering) return;
            if (!Burning) nextAfterBurn = Time.time + afterBurnInterval;
            burnUntil = Time.time + burnSeconds;
            charAmount = Mathf.Min(1, charAmount + charPerTick);
        }
        static readonly int Speed = Animator.StringToHash("Speed");
        // Purple to match the creature blood (age rating: no red gore cues).
        static readonly Color HitTint = new Color(.85f, .4f, 1f), DamageNumberColor = new Color(.82f, .45f, 1f);
        void Awake()
        {
            agent = GetComponent<NavMeshAgent>(); item = GetComponent<FactoryItem>();
            deliveryInterpolation = GetComponent<Rigidbody>().interpolation;
            renderers = GetComponentsInChildren<Renderer>(); block = new MaterialPropertyBlock();
            if (visual) { visualOrigin = visual.localPosition; visualRotation=visual.localRotation; }
            animator = GetComponentInChildren<Animator>();
            ragdoll = GetComponent<FactoryCreatureRagdoll>();
            creatureAudio = GetComponent<FactoryCreatureAudio>();
            body = GetComponentInChildren<SkinnedMeshRenderer>(true);
            wanderAcceleration = agent.acceleration; wanderAngularSpeed = agent.angularSpeed;
        }
        /// <summary>Older wounds widen; a fresh one opens at an unused anchor (back/sides first).</summary>
        public void CrushWounds(float progress)
        {
            if (Health > 0 || !session || session.lowGore || !woundMaterial) return;
            crushTarget = Mathf.Max(crushTarget, Mathf.Clamp01(progress));
            SetWoundLayer(true);
        }
        void AddWound()
        {
            for (int i = 0; i < woundCount; i++) wounds[i].w += woundGrowth;
            if (woundCount >= MaxWounds) return;
            var pool = AnchorPools[woundCount];
            var options = new System.Collections.Generic.List<int>();
            foreach (int a in pool) if (!usedAnchors.Contains(a)) options.Add(a);
            if (options.Count == 0) for (int a = 0; a < woundAnchors.Length; a++) if (!usedAnchors.Contains(a)) options.Add(a);
            if (options.Count == 0) return;
            int pick = options[Random.Range(0, options.Count)];
            usedAnchors.Add(pick);
            var c = woundAnchors[pick];
            wounds[woundCount] = new Vector4(c.x, c.y, c.z, woundStartRadius);
            woundShownRadius[woundCount] = 0;
            woundCount++;
        }
        void ClearWounds()
        {
            for (int i = 0; i < MaxWounds; i++) { wounds[i] = Vector4.zero; woundShownRadius[i] = 0; }
            woundCount = 0; usedAnchors.Clear();
            crushTarget = crushShown = 0;
            block.Clear();
            foreach (var r in renderers) r.SetPropertyBlock(block);
            SetWoundLayer(false);
        }
        void SetWoundLayer(bool on)
        {
            if (!body || !woundMaterial) return;
            var mats = body.sharedMaterials;
            int at = System.Array.IndexOf(mats, woundMaterial);
            if (on && at < 0) { System.Array.Resize(ref mats, mats.Length + 1); mats[mats.Length - 1] = woundMaterial; body.sharedMaterials = mats; }
            else if (!on && at >= 0) { var kept = new System.Collections.Generic.List<Material>(mats); kept.RemoveAll(m => m == woundMaterial); body.sharedMaterials = kept.ToArray(); }
        }
        void SetDeadEyes(bool dead)
        {
            if (!body || !body.sharedMesh) return;
            int index = body.sharedMesh.GetBlendShapeIndex("Dead_Eyes");
            if (index >= 0) body.SetBlendShapeWeight(index, dead ? 100f : 0f);
        }
        /// <summary>Index into the session's Creature Prefabs; picks the can label this creature's meat becomes.</summary>
        public int TypeIndex { get; private set; }
        /// <summary>Rare golden creature (Shiny Creatures upgrade): its cans sell for more.</summary>
        public bool Shiny { get; private set; }
        Material glowLayer;
        /// <summary>Shiny look: the session's CanEmAll/Shiny Glow material is drawn on top of the body (like the wound layer).</summary>
        public void SetShiny(bool shiny)
        {
            Shiny = shiny;
            if (!body) return;
            var mats = new System.Collections.Generic.List<Material>(body.sharedMaterials);
            if (glowLayer) mats.Remove(glowLayer);
            glowLayer = shiny && session ? session.shinyCreatureMaterial : null;
            if (glowLayer) mats.Add(glowLayer);
            body.sharedMaterials = mats.ToArray();
        }
        /// <param name="typeIndex">Creature Prefabs index; -1 keeps the type it already had (respawns in tests).</param>
        public void Spawn(FactorySession owner, int typeIndex = -1)
        {
            creatureAudio.ResetForSpawn();
            Delivering = false; WaitingInTruck = false;
            // NavMesh owns the living transform. Rigidbody interpolation otherwise
            // restores stale physics poses between frames, shortening each step.
            item.Body.interpolation = RigidbodyInterpolation.None;
            session = owner; if (typeIndex >= 0) TypeIndex = typeIndex; Health = maxHealth; SetShiny(false);
            item.available = false; item.Body.isKinematic = true;
            transform.rotation = Quaternion.identity;
            if(ragdoll)ragdoll.ResetPose();
            ResetReaction();
            previousYaw=transform.eulerAngles.y;gaitLean=turnLean=0;
            agent.enabled = true;
            agent.Warp(transform.position);
            if(agent.isOnNavMesh)agent.isStopped=false;
            nextDecision = 0; flashUntil = 0; landingPool = true; bleedUntil = 0; panicUntil = 0;
            fleeUntil = 0; shownAnimationSpeed = 0; SetFleeing(false);
            burnUntil = 0; charAmount = 0;
            ClearWounds();
            if (animator)
            {
                animator.enabled = true;
                animator.Rebind();
                animator.SetFloat(Speed, 1);
                animator.speed = 0;
                animator.Update(0);
            }
            SetDeadEyes(false);
        }
        public void StageInTruck(Transform truck, Vector3 position)
        {
            Delivering = true; WaitingInTruck = true;
            agent.enabled = false;
            transform.position = position;
            transform.rotation = Quaternion.LookRotation(Vector3.back);
            transform.SetParent(truck, true);
            cargoParent = truck; cargoLocalPosition = transform.localPosition;
            item.Body.interpolation = RigidbodyInterpolation.None;
            item.Body.position = position; item.Body.rotation = transform.rotation;
            if (animator) { animator.SetFloat(Speed, 0); animator.speed = 1; }
        }
        public void DeliverFromTruck(Vector3 start, Vector3 landing, float delay)
        {
            WaitingInTruck = false;
            Delivering = true; deliveryStart = start; deliveryLanding = landing;
            deliveryStarted = Time.time + delay;
            deliverySoundStarted = false;
            agent.enabled = false;
            transform.position = start;
            Vector3 forward = landing - start; forward.y = 0;
            if (forward.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(forward);
            if (animator) { animator.SetFloat(Speed, 1); animator.speed = 1; }
        }
        void Update()
        {
            if (WaitingInTruck)
            {
                // Kinematic physics poses must follow the moving truck, not the old spawn point.
                Vector3 position = cargoParent.TransformPoint(cargoLocalPosition);
                transform.position = position;
                item.Body.position = position;
                item.Body.rotation = transform.rotation;
                return;
            }
            if (Delivering)
            {
                if (!deliverySoundStarted && Time.time >= deliveryStarted) { creatureAudio.Jump(); deliverySoundStarted = true; }
                float t = Mathf.Clamp01((Time.time - deliveryStarted) / .65f);
                transform.position = Vector3.Lerp(deliveryStart, deliveryLanding, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * .25f);
                if (t >= 1)
                {
                    creatureAudio.Land();
                    Delivering = false; item.Body.interpolation = RigidbodyInterpolation.None; agent.enabled = true; agent.Warp(deliveryLanding);
                    if (agent.isOnNavMesh) agent.isStopped = false;
                    nextDecision = 0;
                }
                return;
            }
            if(Health>0 && agent.enabled && agent.isOnNavMesh)
            {
                if(Staggered)
                {
                    agent.isStopped=true;
                    Vector3 step=knockVelocity*Time.deltaTime;
                    if(NavMesh.Raycast(transform.position,transform.position+step,out var edge,agent.areaMask))
                        step=Vector3.ClampMagnitude(edge.position-transform.position,Mathf.Max(0,edge.distance-.05f));
                    agent.Move(step);
                    knockVelocity*=Mathf.Exp(-9*Time.deltaTime);
                }
                else if(reactionStart>-1 && agent.isStopped) { agent.isStopped=false; nextDecision=0; }
            }
            if (Health > 0 && !Staggered && agent.enabled && agent.isOnNavMesh)
            {
                var away = transform.position - session.player.transform.position; away.y = 0;
                bool panicking = Time.time < panicUntil;
                // Reference: a creature only runs because it was just hit; it calms down once no damage has come for a while.
                bool fleeing = Time.time < fleeUntil;
                if (fleeing != fleeMode) nextDecision = 0; // just hit, or just calmed down: re-plan this frame
                // A running creature re-plans before it reaches its target, so it never brakes mid-escape.
                bool almostThere = fleeing && !agent.pathPending && agent.hasPath && agent.remainingDistance < 1.6f;
                if (Time.time >= nextDecision || (almostThere && Time.time >= lastPlan + .3f))
                {
                    lastPlan = Time.time;
                    nextDecision = Time.time + (fleeing ? Random.Range(.8f, 1.2f) : Random.Range(.8f, 1.5f));
                    SetFleeing(fleeing);
                    agent.speed = fleeing ? runSpeed * (panicking ? panicSpeedMultiplier : 1) : walkSpeed;
                    var target = fleeing ? PickFleeTarget(away) : ClampToArea(transform.position + Random.insideUnitSphere * 3);
                    if (NavMesh.SamplePosition(target, out var hit, 2, agent.areaMask) && IsGroundRoute(hit.position)) agent.SetDestination(hit.position);
                }
            }
            if (animator && animator.enabled && animator.runtimeAnimatorController)
            {
                Vector3 velocity = Health > 0 && !Staggered && agent.enabled && agent.isOnNavMesh ? agent.velocity : Vector3.zero;
                float speed = new Vector2(velocity.x, velocity.z).magnitude;
                // Smooth gait weights, but match cadence to actual velocity without damping lag.
                float movement = 1 + Mathf.InverseLerp(walkSpeed, runSpeed, speed);
                animator.SetFloat(Speed, movement, .12f, Time.deltaTime);
                float runWeight = Mathf.Clamp01(animator.GetFloat(Speed) - 1);
                float referenceSpeed = Mathf.Lerp(walkAnimationSpeed, runAnimationSpeed, runWeight);
                float targetRate = speed < .01f ? 0 : Mathf.Min(maxAnimationSpeed, speed / Mathf.Max(.01f, referenceSpeed));
                // Ease the playback rate so velocity jitter from path corners doesn't make the legs flicker.
                shownAnimationSpeed = Mathf.Lerp(shownAnimationSpeed, targetRate, 1 - Mathf.Exp(-20 * Time.deltaTime));
                animator.speed = shownAnimationSpeed;
            }
            if (!landingPool) CheckLanding();
            if (Health > 0 && Time.time < bleedUntil) Drip();
            for (int i = 0; i < MaxWounds; i++)
            {
                woundShownRadius[i] = Mathf.MoveTowards(woundShownRadius[i], wounds[i].w, Time.deltaTime * woundStartRadius / Mathf.Max(.01f, woundSpreadSeconds));
                var w = wounds[i]; w.w = woundShownRadius[i];
                block.SetVector(WoundIds[i], w);
            }
            UpdateBurn();
            block.SetColor("_BaseColor", Time.time < flashUntil && !Burning ? HitTint : BurnColor());
            // Finish each quarter-stage during the bounce, including full flesh before the final bite.
            if (!session || session.MachinesRunning)
                crushShown = Mathf.MoveTowards(crushShown, crushTarget, Time.deltaTime / Mathf.Max(.01f, woundSpreadSeconds));
            block.SetFloat(CrushProgressId, session && session.lowGore ? 0 : crushShown);
            foreach (var r in renderers) r.SetPropertyBlock(block);
        }
        void UpdateBurn()
        {
            if (!Burning) return;
            // A burning body keeps charring; the living one also takes small after-burn hits.
            charAmount = Mathf.Min(1, charAmount + charPerSecond * Time.deltaTime * (Health > 0 ? .5f : 1));
            if (Health > 0 && afterBurnInterval > 0 && Time.time >= nextAfterBurn && session)
            {
                nextAfterBurn = Time.time + afterBurnInterval;
                Hit(1, transform.forward, false, true);
            }
        }
        Color BurnColor()
        {
            Color color = Color.Lerp(Color.white, charredTint, Mathf.SmoothStep(0, 1, charAmount));
            if (!Burning) return color;
            // Hot flicker on top of the char, fading out over the last half second of the burn.
            float heat = Mathf.Clamp01((burnUntil - Time.time) / .5f) * (.75f + .25f * Mathf.Sin(Time.time * 23 + GetInstanceID()));
            return Color.Lerp(color, color * burnTint + new Color(.18f, .05f, 0) * charAmount, heat);
        }
        bool fleeMode;
        void SetFleeing(bool fleeing)
        {
            fleeMode = fleeing;
            agent.acceleration = fleeing ? fleeAcceleration : wanderAcceleration;
            agent.angularSpeed = fleeing ? fleeAngularSpeed : wanderAngularSpeed;
            agent.autoBraking = !fleeing; // wander still stops gently at its spot
        }
        public bool IsGroundRoute(Vector3 destination)
        {
            // Creatures belong on the slaughter floor; reject stair/mezzanine routes.
            float ceiling = session.creatureArea.center.y + .05f;
            if (destination.y > ceiling || !agent.isOnNavMesh) return false;
            var path = new NavMeshPath();
            if (!agent.CalculatePath(destination, path) || path.status != NavMeshPathStatus.PathComplete) return false;
            foreach (var corner in path.corners) if (corner.y > ceiling) return false;
            return true;
        }
        Vector3 ClampToArea(Vector3 p)
        {
            var area = session.creatureArea;
            p.x = Mathf.Clamp(p.x, area.min.x, area.max.x); p.z = Mathf.Clamp(p.z, area.min.z, area.max.z); p.y = transform.position.y;
            return p;
        }
        /// <summary>
        /// Samples directions around the creature and scores each reachable spot: far from the player, roughly
        /// away from them, not past them, and not wedged in a corner of the pen.
        /// </summary>
        Vector3 PickFleeTarget(Vector3 away)
        {
            Vector3 position = transform.position, player = session.player.transform.position;
            Vector3 awayDir = away.sqrMagnitude > .001f ? away.normalized : transform.forward;
            var area = session.creatureArea;
            float bestScore = float.MinValue; Vector3 best = position + awayDir * 2;
            float start = Random.Range(0, 360f);
            for (int i = 0; i < FleeSamples; i++)
            {
                Vector3 dir = Quaternion.Euler(0, start + i * 360f / FleeSamples, 0) * Vector3.forward;
                Vector3 candidate = ClampToArea(position + dir * fleeDistance);
                if (NavMesh.Raycast(position, candidate, out var edge, agent.areaMask)) candidate = edge.position;
                float travel = FlatDistance(position, candidate);
                if (travel < .75f) continue; // blocked straight away
                float edgeX = Mathf.Min(candidate.x - area.min.x, area.max.x - candidate.x);
                float edgeZ = Mathf.Min(candidate.z - area.min.z, area.max.z - candidate.z);
                float wallPenalty = Mathf.Max(0, cornerMargin - edgeX) + Mathf.Max(0, cornerMargin - edgeZ);
                float passPlayer = SegmentDistance(player, position, candidate) < 1.6f ? 4 : 0;
                float score = FlatDistance(candidate, player) + Vector3.Dot(dir, awayDir) * 1.5f + travel * .3f
                              - wallPenalty * 1.5f - passPlayer + Random.Range(0, .4f);
                if (score > bestScore) { bestScore = score; best = candidate; }
            }
            return best;
        }
        const int FleeSamples = 8;
        static float FlatDistance(Vector3 a, Vector3 b) { a.y = b.y = 0; return Vector3.Distance(a, b); }
        static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
        {
            p.y = a.y = b.y = 0;
            Vector3 ab = b - a; float t = ab.sqrMagnitude < 1e-4f ? 0 : Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector3.Distance(p, a + ab * t);
        }
        /// <summary>Wounded and moving: leave a footstep-spaced trail of drops behind it.</summary>
        void Drip()
        {
            Vector3 travelled = transform.position - lastDrip; travelled.y = 0;
            if (travelled.magnitude < dripSpacing) return;
            lastDrip = transform.position;
            Vector3 back = -travelled.normalized;
            Vector3 side = Vector3.Cross(Vector3.up, back) * Random.Range(-.08f, .08f);
            FactoryBlood.Splat(transform.position + back * .12f + side, back, Random.Range(.26f, .4f), .06f, session.lowGore);
        }
        /// <summary>Once the launched body comes down, a pool spreads under it where it lies (reference 43.0-43.5s).</summary>
        void CheckLanding()
        {
            float age = Time.time - knockoutTime;
            if (item.isPlayerPicked || item.Container || age > 4) { landingPool = true; return; }
            if (age < .25f) return;
            Vector3 centre = transform.position;
            if (!item.Body.isKinematic && item.Body.linearVelocity.y < -1.2f) return;
            int count = Physics.RaycastNonAlloc(centre + Vector3.up * .1f, Vector3.down, groundHits, .7f, FactoryBarrierLayer.QueryMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (groundHits[i].collider.GetComponentInParent<FactoryItem>()) continue; // own limbs, other bodies
                landingPool = true;
                creatureAudio.Land();
                FactoryBlood.Splat(centre, item.Body.isKinematic ? Vector3.zero : item.Body.linearVelocity, 1.9f, .9f, session.lowGore);
                return;
            }
        }
        static readonly RaycastHit[] groundHits = new RaycastHit[8];
        void ResetReaction()
        {
            staggerUntil=0;reactionStart=-10;knockVelocity=Vector3.zero;
            if(visual) { visual.localPosition=visualOrigin;visual.localRotation=visualRotation; }
        }
        void LateUpdate()
        {
            if(!visual || Health<=0 || Delivering)return;
            if(reactionStart<0)
            {
                float speed=agent.enabled&&agent.isOnNavMesh?agent.velocity.magnitude:0;
                float turn=Mathf.DeltaAngle(previousYaw,transform.eulerAngles.y)/Mathf.Max(.001f,Time.deltaTime);
                previousYaw=transform.eulerAngles.y;
                float response=1-Mathf.Exp(-10*Time.deltaTime);
                gaitLean=Mathf.Lerp(gaitLean,Mathf.InverseLerp(walkSpeed,runSpeed,speed)*5,response);
                turnLean=Mathf.Lerp(turnLean,Mathf.Clamp(-turn*.025f,-6,6)*Mathf.Clamp01(speed),response);
                visual.localRotation=visualRotation*Quaternion.Euler(gaitLean,0,turnLean);
                return;
            }
            float t=Mathf.Clamp01((Time.time-reactionStart)/.4f);
            float weight=t<.18f?Mathf.SmoothStep(0,1,t/.18f):1-Mathf.SmoothStep(0,1,(t-.18f)/.82f);
            Vector3 local=transform.InverseTransformDirection(reactionDirection);
            visual.localPosition=visualOrigin+Vector3.up*(.09f*Mathf.Sin(t*Mathf.PI));
            visual.localRotation=Quaternion.AngleAxis(reactionTilt*weight,Vector3.Cross(Vector3.up,local))*visualRotation;
            if(t>=1)ResetReaction();
        }
        /// <param name="fire">Flamethrower tick: no stagger, wounds or blood per tick (the body chars instead); the creature keeps running.</param>
        public bool Hit(int damage, Vector3 direction, bool batHit=false, bool fire=false)
        {
            if (Health <= 0 || Delivering) return false;
            if (damage > 0 && session.Tutorial && session.Tutorial.Active && session.Tutorial.TargetCreature == this)
                damage = Health; // The guided first creature needs only one successful hit.
            Health = Mathf.Max(0, Health - damage); flashUntil = Time.time + .16f;
            if (!fire || Health == 0 || Random.value < .35f) creatureAudio.ReactToHit(Health == 0);
            // Reference: a small red number just above the head that floats up.
            // Knockouts and bat hits get the big, shaking number.
            bool heavy = Health == 0 || batHit;
            Vector3 numberAt = transform.position + Vector3.up * 1.2f + (fire ? Random.insideUnitSphere * .25f : Vector3.zero);
            session.feedback.Show(numberAt, "-" + damage, session.lowGore ? new Color(.2f, 1, .8f) : DamageNumberColor, .4f, heavy);
            if (fire)
            {
                Ignite();
                // Burning creatures run instead of staggering (reference: they keep fleeing while on fire).
                panicUntil = Time.time + panicSeconds;
                fleeUntil = Time.time + Mathf.Max(calmDownSeconds, panicSeconds);
                if (Health > 0) return true;
            }
            else { bleedUntil = Time.time + bleedSeconds; lastDrip = transform.position; }
            // Each hit tears more skin away: 1 punch = 25%, 4 punches (or a knockout) = skull and ribs fully exposed.
            if (!fire && !session.lowGore && woundMaterial && woundAnchors != null && woundAnchors.Length >= 8)
            {
                // A bat hit (2 damage) tears two new places at once.
                for (int i = 0; i < Mathf.Clamp(damage, 1, MaxWounds); i++) AddWound();
                if (Health <= 0) { while (woundCount < MaxWounds) AddWound(); for (int i = 0; i < woundCount; i++) wounds[i].w += woundKnockoutGrowth; }
                SetWoundLayer(true);
            }
            // Reference hit: dark splatter on the floor at the creature's feet plus a burst of droplets.
            Vector3 sprayDirection = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (!fire)
            {
                FactoryBlood.Splat(transform.position, sprayDirection, batHit ? 1.7f : .85f, .12f, session.lowGore);
                FactoryBlood.Spray(transform.position + Vector3.up * .45f, sprayDirection, batHit ? 26 : 12, session.lowGore);
            }
            if (Health == 0)
            {
                ResetReaction();
                knockoutTime = Time.time; landingPool = false;
                agent.enabled = false;
                if (animator) animator.enabled = false;
                SetDeadEyes(true);
                item.available = true;
                item.Body.position = transform.position;
                item.Body.rotation = transform.rotation;
                item.Body.interpolation = deliveryInterpolation;
                item.Body.isKinematic = false;
                Vector3 launch=batHit?Vector3.ProjectOnPlane(direction,Vector3.up).normalized:direction.normalized;
                if(ragdoll)ragdoll.KnockOut(launch*(batHit?5.2f:2)+Vector3.up*(batHit?3.5f:1.5f),Vector3.Cross(Vector3.up,launch)*(batHit?7:3));
                else {
                    item.Body.AddForce(launch * (batHit?5.2f:2) + Vector3.up * (batHit?3.5f:1.5f), ForceMode.Impulse);
                    item.Body.AddTorque(batHit?Vector3.Cross(Vector3.up,launch)*2.8f:Vector3.forward*2, ForceMode.Impulse);
                }
            }
            else
            {
                // Both fists and bat jolt the creature back; the bat just hits much harder.
                reactionDirection=Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
                if(reactionDirection.sqrMagnitude<.01f)reactionDirection=transform.forward;
                reactionStart=Time.time;
                staggerUntil=Time.time+(batHit?.32f:punchStaggerSeconds);
                knockVelocity=reactionDirection*(batHit?7:punchKnockSpeed);
                reactionTilt=batHit?24:15;
                panicUntil=Time.time+panicSeconds;
                fleeUntil=Time.time+Mathf.Max(calmDownSeconds,panicSeconds); // each hit restarts the timer
                if(agent.enabled && agent.isOnNavMesh) { agent.ResetPath();agent.isStopped=true; }
            }
            return true;
        }
    }
}
