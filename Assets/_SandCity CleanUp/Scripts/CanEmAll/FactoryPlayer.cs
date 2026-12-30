using UnityEngine;
using UnityEngine.InputSystem;

namespace CanEmAll
{
    public sealed class FactoryPlayer : MonoBehaviour
    {
        public Camera view;
        public FactoryInput input;
        public FactorySession session;
        public bool TutorialEquipmentLocked => session && session.Tutorial && session.Tutorial.Active;
        // Weapons stay locked until their unlock upgrade is bought (no session = everything usable).
        bool Unlocked(UpgradeEffect unlock) => !session || session.WeaponUnlocked(unlock);
        public bool BatUnlocked => Unlocked(UpgradeEffect.UnlockBat);
        public bool KnifeUnlocked => Unlocked(UpgradeEffect.UnlockKnife);
        public bool GunUnlocked(FactoryPistol gun) => Unlocked(GunUnlock(gun));
        public UpgradeEffect GunUnlock(FactoryPistol gun) =>
            gun && gun == flamethrower ? UpgradeEffect.UnlockFlamethrower : gun && gun == shotgun ? UpgradeEffect.UnlockShotgun : gun && gun == ak47 ? UpgradeEffect.UnlockAK47 : gun && gun == uzi ? UpgradeEffect.UnlockUzi : UpgradeEffect.UnlockPistol;
        public FactoryHands hands;
        public FactoryBat bat;
        public FactoryKnife knife;
        public FactoryPistol pistol;
        [Tooltip("Second gun on the FactoryPistol logic: the full-auto Uzi (MP9). Empty = no Uzi.")]
        public FactoryPistol uzi;
        [Tooltip("Third gun on the FactoryPistol logic: the full-auto RFPS AK47. Empty = no AK47.")]
        public FactoryPistol ak47;
        [Tooltip("Fourth gun on the FactoryPistol logic: the RFPS pump shotgun (pellet spread). Empty = no shotgun.")]
        public FactoryPistol shotgun;
        [Tooltip("Fifth gun on the FactoryPistol logic: the flamethrower (FactoryFlamethrower cone). Empty = no flamethrower.")]
        public FactoryPistol flamethrower;
        /// <summary>Every gun on the FactoryPistol logic (entries may be null).</summary>
        public FactoryPistol[] Guns => new[] { pistol, uzi, ak47, shotgun, flamethrower };
        /// <summary>The gun currently in hand (pistol, Uzi, AK47, shotgun or flamethrower), or null.</summary>
        public FactoryPistol ActiveGun => pistol && pistol.Selected ? pistol : uzi && uzi.Selected ? uzi : ak47 && ak47.Selected ? ak47 : shotgun && shotgun.Selected ? shotgun : flamethrower && flamethrower.Selected ? flamethrower : null;
        public bool GunVisible => (pistol && pistol.Visible) || (uzi && uzi.Visible) || (ak47 && ak47.Visible) || (shotgun && shotgun.Visible) || (flamethrower && flamethrower.Visible);
        public bool GunShownOrSelected => GunVisible || ActiveGun != null;
        public void DeselectGuns(FactoryPistol except = null)
        {
            if (pistol && pistol != except && pistol.Selected) pistol.Select(false);
            if (uzi && uzi != except && uzi.Selected) uzi.Select(false);
            if (ak47 && ak47 != except && ak47.Selected) ak47.Select(false);
            if (shotgun && shotgun != except && shotgun.Selected) shotgun.Select(false);
            if (flamethrower && flamethrower != except && flamethrower.Selected) flamethrower.Select(false);
        }
        public FactoryVacuumGun vacuum;
        public FactoryActionAudio ActionAudio { get; private set; }
        public Transform holdPoint, leftHand, rightHand;
        [Tooltip("White rim shown around the item you can grab (CanEmAll/Pickup Outline). Empty = old yellow tint.")]
        public Material outlineMaterial;
        public float reach = 2f, throwSpeed = 4, punchCooldown = .5f, maxStamina = 100;
        public int damage = 1;
        public float punchReach = 1.25f, batReach = 1.7f, knifeReach = 1.55f;
        [Tooltip("Knife: cycle length relative to the punch cooldown.")]
        public float knifeCycle = 1.2f;
        [Tooltip("Stamina drained per second while sprinting (attack costs: fist 20, bat 15, knife 6, knife finisher 9).")]
        public float sprintStaminaPerSecond = 15;
        public float staminaRegenPerSecond = 10;
        [Tooltip("After running dry, sprint unlocks again once stamina refills to this value.")]
        public float sprintUnlockStamina = 30;
        public float Stamina { get; private set; } = 100;
        public FactoryItem Held { get; private set; }
        public FactoryItem Target { get; private set; }
        public string Prompt { get; private set; }
        float lastPunch = -10, nextRegen;
        float impactTime;
        float nextAttackTime;
        int attackDamage;
        float attackReach, attackRadius=.3f;
        bool punchPending;
        bool attackWithBat, attackWithKnife;
        float carryYaw; // player-applied rotation of the held item around the view's up axis
        [Tooltip("Where the hold point sits in front of the camera when nothing is in the way.")]
        public Vector3 carryOffset = new Vector3(0, -.12f, 1.6f);
        [Tooltip("Extra upward speed added to a throw so it arcs instead of dropping straight away.")]
        public float throwLift = 1.6f;
        [Tooltip("Seconds a released item ignores the player's body, so it cannot shove or lift the player.")]
        public float releaseIgnoreSeconds = .4f;
        Vector3 carryCenter; // visual centre of the held item, in its own local space
        float carryRadius;
        Vector3 carryBaseScale = Vector3.one;
        float carryViewScale = 1;
        Collider[] playerColliders;
        RigidbodyInterpolation heldInterpolation;
        /// <summary>What is currently pushing the held item toward the camera (null = nothing).</summary>
        public Collider CarryObstruction { get; private set; }
        public bool PunchPending => punchPending;
        /// <summary>A bat or knife swing is in progress (weapon switching waits for it).</summary>
        public bool MeleeAttacking => (bat && bat.Attacking) || (knife && knife.Attacking);
        Vector3 leftRest, rightRest;
        Renderer[] highlighted;
        MaterialPropertyBlock highlightBlock;
        readonly RaycastHit[] hits = new RaycastHit[24];
        void Awake() { highlightBlock = new MaterialPropertyBlock(); if(holdPoint)carryBaseScale=holdPoint.localScale; ActionAudio = GetComponent<FactoryActionAudio>(); if (!ActionAudio) ActionAudio = gameObject.AddComponent<FactoryActionAudio>(); }
        void Start()
        {
            if (leftHand) leftRest = leftHand.localPosition;
            if (rightHand) rightRest = rightHand.localPosition;
        }
        void ValidateHeld()
        {
            if (Held && (!Held.gameObject.activeInHierarchy || Held.Consumed || !Held.isPlayerPicked || (holdPoint && Held.transform.parent != holdPoint)))
                Held = null;
        }
        void Update()
        {
            ValidateHeld();
            if (input.Blocked) { punchPending = false; return; }
            if (punchPending && Time.time >= impactTime)
            {
                punchPending = false;
                if (!Held) ResolvePunchImpact();
            }
            if (input.PunchHeld && !Held && !(vacuum && vacuum.Selected)) Punch();
            UpdateStamina();
            FindTarget();
            if (Held) KeepCarryClear();
            var kb = Keyboard.current; var mouse = Mouse.current;
            if (kb != null)
            {
                if (kb.eKey.wasPressedThisFrame) Interact();
                if (kb.qKey.wasPressedThisFrame && !(vacuum && vacuum.Selected)) Drop();
                if (kb.rKey.wasPressedThisFrame) RotateHeld(45);
                if (kb.escapeKey.wasPressedThisFrame) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            }
            if (mouse != null && input.DesktopWorldPointer && mouse.leftButton.wasPressedThisFrame)
            {
                if (Held) Throw();
                else if (!(vacuum && vacuum.Selected) && !TryPickItemAtScreenPoint(mouse.position.ReadValue())) Punch();
            }
            float swing = Mathf.Sin(Mathf.Clamp01((Time.time - lastPunch) / .28f) * Mathf.PI);
            if (leftHand) leftHand.localPosition = leftRest + Vector3.forward * swing * .32f;
            if (rightHand) rightHand.localPosition = rightRest + Vector3.forward * swing * .08f;
            if (Held && Held.GetComponent<FactoryCrate>() is FactoryCrate crate)
            {
                // Held colliders are disabled by the shared carry system. Explicitly accept
                // nearby receiver volumes so a carried basket can still be tipped/deposited.
                if (Physics.Raycast(view.transform.position, view.transform.forward, out var hit, reach, FactoryBarrierLayer.QueryMask, QueryTriggerInteraction.Collide))
                {
                    var receiver = hit.collider.GetComponent<FactoryReceiver>();
                    if (receiver && Vector3.Distance(Held.transform.position, receiver.transform.position) < 2f) crate.EmptyInto(receiver);
                }
            }
        }
        /// <summary>Grab the reachable item under the pointer, independently of crosshair focus.</summary>
        public bool TryPickItemAtScreenPoint(Vector2 screenPosition)
        {
            if (input.Blocked || Held || !view || (vacuum && vacuum.Selected)) return false;
            var ray = view.ScreenPointToRay(screenPosition);
            int count = Physics.RaycastNonAlloc(ray, hits, reach, FactoryBarrierLayer.QueryMask, QueryTriggerInteraction.Collide);
            FactoryItem clicked = null;
            float nearest = reach;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.collider.transform.IsChildOf(transform) || hit.distance >= nearest) continue;
                var item = hit.collider.GetComponentInParent<FactoryItem>();
                if (hit.collider.isTrigger && (!item || item.kind == FactoryItemKind.Crate)) continue;
                nearest = hit.distance;
                clicked = item;
            }
            return clicked && clicked.CanPickItem() && Pick(clicked);
        }
        void UpdateStamina()
        {
            bool sprinting = input.Sprint && input.moveX * input.moveX + input.moveY * input.moveY > .01f;
            if (sprinting)
            {
                Stamina = Mathf.Max(0, Stamina - sprintStaminaPerSecond * Time.deltaTime);
                nextRegen = Mathf.Max(nextRegen, Time.time + .5f);
                if (Stamina <= 0) input.SprintLocked = true;
            }
            else if (Time.time > nextRegen) Stamina = Mathf.MoveTowards(Stamina, maxStamina, Time.deltaTime * staminaRegenPerSecond);
            // Hysteresis: once drained, sprint stays off until the bar has partly refilled (no on/off stutter at zero).
            if (input.SprintLocked && Stamina >= sprintUnlockStamina) input.SprintLocked = false;
        }
        void FindTarget()
        {
            FactoryItem found = null;
            float nearest = reach;
            int count = Physics.RaycastNonAlloc(view.transform.position, view.transform.forward, hits, reach, FactoryBarrierLayer.QueryMask, QueryTriggerInteraction.Collide);
            // Respect the closest solid obstruction; triggers that are machine zones are ignored.
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.collider.transform.IsChildOf(transform) || hit.distance >= nearest) continue;
                var item = hit.collider.GetComponentInParent<FactoryItem>();
                if (hit.collider.isTrigger && (!item || item.kind==FactoryItemKind.Crate)) continue;
                nearest = hit.distance; found = item && item.CanPickItem() ? item : null;
            }
            if (!found)
            {
                // Forgiving aim: a thin sphere finds small items (cans) just off the crosshair,
                // but never beyond the first solid surface the centre ray hit.
                count = Physics.SphereCastNonAlloc(view.transform.position, .22f, view.transform.forward, hits, nearest, FactoryBarrierLayer.QueryMask, QueryTriggerInteraction.Collide);
                float best = float.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    var hit = hits[i];
                    if (hit.distance <= 0 || hit.distance >= best || hit.collider.transform.IsChildOf(transform)) continue;
                    var item = hit.collider.GetComponentInParent<FactoryItem>();
                    if (!item || !item.CanPickItem() || (hit.collider.isTrigger && item.kind==FactoryItemKind.Crate)) continue;
                    best = hit.distance; found = item;
                }
            }
            if (found != Target)
            {
                SetHighlight(false); Target = found;
                highlighted = Target ? OutlineRenderers(Target) : null;
                SetHighlight(true);
            }
            if(vacuum && vacuum.Selected){Prompt=input.UseTouchControls?"HOLD SUCK | EJECT TO RELEASE | TYPE TO SWITCH":"SUCK: HOLD LMB   EJECT: HOLD RMB   TYPE: Q / WHEEL   STOW: V";return;}
            bool atExit = session.Phase == ShiftPhase.Closing && session.InLift;
            if (input.UseTouchControls)
                Prompt = atExit ? "RETURN TO THE LIFT • END SHIFT" : Held ? (Target && Target.kind == FactoryItemKind.Crate ? "PLACE IN CRATE" : "PLACE, ROTATE OR THROW") : Target ? "GRAB " + Target.itemName.ToUpper() : bat && bat.Selected ? "HOLD SWING TO ATTACK" : knife && knife.Selected ? "HOLD STAB TO ATTACK" : ActiveGun ? (ActiveGun.Ammo > 0 ? "HOLD SHOOT TO FIRE" : "OUT OF AMMO") : "HOLD PUNCH TO ATTACK";
            else Prompt = atExit ? "END SHIFT  /  E" : Held ? (Target && Target.kind == FactoryItemKind.Crate ? "PLACE IN CRATE  /  E" : "PLACE  E     DROP  Q     THROW  LMB     ROTATE  R") : Target ? "PICK UP " + Target.itemName.ToUpper() + "  /  E" : bat && bat.Selected ? "SWING LMB   /   FISTS B" : knife && knife.Selected ? "STAB LMB   /   FISTS 1" : ActiveGun ? (ActiveGun.Ammo > 0 ? "SHOOT LMB   RELOAD R   /   FISTS 1" : "OUT OF AMMO   /   FISTS 1") : "PUNCH LMB   /   BAT B   KNIFE 4   PISTOL 5   UZI 6   AK47 7   SHOTGUN 8   FLAMER 9";
        }
        /// <summary>The item's main visible meshes (skips particles and small attachments such as knockout eye marks).</summary>
        static Renderer[] OutlineRenderers(FactoryItem item)
        {
            var all = item.GetComponentsInChildren<Renderer>();
            float largest = 0;
            foreach (var r in all) if (r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer)) largest = Mathf.Max(largest, r.bounds.size.magnitude);
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (var r in all)
                if (r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer) && r.bounds.size.magnitude >= largest * .3f) list.Add(r);
            return list.ToArray();
        }
        void SetHighlight(bool active)
        {
            if (highlighted == null) return;
            if (!outlineMaterial)
            {
                highlightBlock ??= new MaterialPropertyBlock();
                highlightBlock.Clear();
                if (active) highlightBlock.SetColor("_BaseColor", new Color(1.2f, 1.2f, .65f));
                foreach (var r in highlighted) if (r) r.SetPropertyBlock(active ? highlightBlock : null);
                return;
            }
            // Reference: a white rim around the grabbable item, added as an extra material while targeted.
            // Cut-out/transparent meshes (the wire crate) would show the hull through their holes, so they keep the tint.
            foreach (var r in highlighted)
            {
                if (!r) continue;
                var mats = r.sharedMaterials;
                if (System.Array.Exists(mats, m => m && m != outlineMaterial && (m.renderQueue >= 2450 || m.IsKeywordEnabled("_ALPHATEST_ON"))))
                {
                    highlightBlock ??= new MaterialPropertyBlock();
                    highlightBlock.Clear();
                    if (active) highlightBlock.SetColor("_BaseColor", new Color(1.2f, 1.2f, .65f));
                    r.SetPropertyBlock(active ? highlightBlock : null);
                    continue;
                }
                int at = System.Array.IndexOf(mats, outlineMaterial);
                if (active && at < 0)
                {
                    System.Array.Resize(ref mats, mats.Length + 1); mats[mats.Length - 1] = outlineMaterial; r.sharedMaterials = mats;
                }
                else if (!active && at >= 0)
                {
                    var kept = new System.Collections.Generic.List<Material>(mats); kept.RemoveAll(m => m == outlineMaterial); r.sharedMaterials = kept.ToArray();
                }
            }
        }
        public void Interact()
        {
            if (input.Blocked) return;
            if (session.EnterUpgrades()) return;
            if (Held) { Place(); return; }
            if (session.Tutorial && session.Tutorial.PickupTarget) { Pick(session.Tutorial.PickupTarget); return; }
            if (Target && !(vacuum && vacuum.Selected)) Pick(Target);
        }
        public bool Pick(FactoryItem item)
        {
            ValidateHeld();
            if ((vacuum && vacuum.Selected) || Held || punchPending || !item || !item.CanPickItem() || !holdPoint) return false;
            if (item.Container) item.Container.Remove(item);
            SetHighlight(false); Target = null;
            var ragdoll=item.GetComponent<FactoryCreatureRagdoll>();if(ragdoll)ragdoll.Suspend();
            if(item.TryGetComponent<FactoryCrate>(out var carriedCrate))carriedCrate.PrepareCarry();
            carryViewScale=1;holdPoint.localScale=carryBaseScale;holdPoint.localPosition=carryOffset;
            carryYaw = 0;
            MeasureCarry(item);
            item.BeginCarry(holdPoint, item.pickedPosition, item.pickedAngle, item.camChildScale);
            if (!item.isPlayerPicked) return false;
            // An interpolated kinematic body keeps writing its last physics pose, so the carried item
            // lagged and jittered behind the turning camera. It simply follows its parent while held.
            if (item.Body) { heldInterpolation = item.Body.interpolation; item.Body.interpolation = RigidbodyInterpolation.None; }
            Held = item;
            ActionAudio.Picked();
            if(bat) bat.SuppressForCarry();
            if(knife) knife.SuppressForCarry();
            if(pistol) pistol.SuppressForCarry();
            if(uzi) uzi.SuppressForCarry();
            if(ak47) ak47.SuppressForCarry();
            if(shotgun) shotgun.SuppressForCarry();
            if(flamethrower) flamethrower.SuppressForCarry();
            if(hands) hands.HideForCarry();
            return true;
        }
        public void Drop() => Release(false);
        public void Throw() => Release(true);
        void Release(bool throwing)
        {
            if (!Held) return;
            var item = Held; Held = null;
            // Carry keeps the item clear of walls along the view ray; this also covers sideways
            // overlap (e.g. looking down beside a wall) so it is never released inside geometry.
            Vector3 center = item.transform.TransformPoint(carryCenter);
            if (Physics.CheckSphere(center, carryRadius * .8f, SolidMask, QueryTriggerInteraction.Ignore))
            {
                Vector3 eye = view.transform.position, dir = center - eye;
                float dist = dir.magnitude;
                if (dist > .01f && Physics.SphereCast(eye, carryRadius * .8f, dir / dist, out var hit, dist, SolidMask, QueryTriggerInteraction.Ignore))
                    item.transform.position += dir / dist * (hit.distance - dist);
            }
            // Set the velocity directly: a force on the root alone is shared with the ragdoll limbs
            // (halving the throw), and the player's own motion is inherited so a running throw or
            // drop leaves the hands instead of being run into.
            var body = GetComponent<Rigidbody>();
            Vector3 carried = body ? Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up) : Vector3.zero;
            Vector3 velocity = carried + (throwing ? view.transform.forward * throwSpeed + Vector3.up * throwLift : Vector3.zero);
            if(item.kind==FactoryItemKind.Crate){var upright=Quaternion.Euler(0,view.transform.eulerAngles.y+carryYaw,0);item.transform.rotation=upright;item.Body.rotation=upright;}
            item.Release(Vector3.zero);
            if (item.Body)
            {
                item.Body.interpolation = heldInterpolation;
                item.Body.linearVelocity = velocity;
                item.Body.angularVelocity = throwing && item.kind!=FactoryItemKind.Crate ? view.transform.right * 4 + Random.insideUnitSphere * 2 : Vector3.zero;
            }
            if(item.TryGetComponent<FactoryCrate>(out var releasedCrate))releasedCrate.ReleaseContents();
            IgnorePlayerBriefly(item);
            if (throwing) ActionAudio.Thrown(); else ActionAudio.Dropped();
            // A punch button still held from before the throw must not fire the moment the hands are free.
            if (input.PunchHeld) nextAttackTime = Mathf.Max(nextAttackTime, Time.time + .3f);
        }
        int SolidMask => FactoryBarrierLayer.QueryMask & ~(1 << gameObject.layer) & ~LayerMask.GetMask("Player Clip");
        /// <summary>Visual centre and a conservative radius of the item, used to keep it out of walls and floors while carried.</summary>
        void MeasureCarry(FactoryItem item)
        {
            Bounds b = default; bool any = false;
            foreach (var r in item.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; }
            }
            if (!any) { carryCenter = Vector3.zero; carryRadius = .2f; return; }
            carryCenter = item.transform.InverseTransformPoint(b.center);
            carryRadius = Mathf.Max(.05f,b.extents.magnitude * item.camChildScale / Mathf.Max(.001f,Mathf.Abs(item.transform.lossyScale.x)));
        }
        /// <summary>Retract and compact the carried view together, preserving its angular size
        /// instead of pulling a full-size object through the camera near plane.</summary>
        void KeepCarryClear()
        {
            var cam=view.transform;
            var pose=Quaternion.Euler(0,carryYaw,0)*Quaternion.Euler(Held.pickedAngle);
            Vector3 centerInHold=Held.pickedPosition+pose*(carryCenter*Held.camChildScale);
            Vector3 offset=holdPoint.localRotation*Vector3.Scale(carryBaseScale,centerInHold);
            Vector3 wanted=carryOffset+offset;
            float distance=wanted.magnitude;
            if(distance<.01f)return;
            var direction=cam.TransformDirection(wanted/distance);
            float radius=carryRadius*Mathf.Max(carryBaseScale.x,Mathf.Max(carryBaseScale.y,carryBaseScale.z));
            float minimumScale=Mathf.Clamp((view.nearClipPlane+.035f)/Mathf.Max(.1f,wanted.z-radius),.08f,1);
            float clearance=1;
            CarryObstruction=null;
            // Solve for the largest compact pose whose swept bounds fit before the obstacle.
            // Recheck from authored dimensions, never from last frame's shrunken bounds.
            for(int i=0;i<8;i++)
            {
                float r=radius*clearance;
                if(!Physics.SphereCast(cam.position,r,direction,out var hit,distance*clearance,SolidMask,QueryTriggerInteraction.Ignore))
                {
                    if(Physics.CheckSphere(cam.position+direction*distance*clearance,r,SolidMask,QueryTriggerInteraction.Ignore) && clearance>minimumScale+.001f){clearance=Mathf.Max(minimumScale,clearance*.75f);continue;}
                    break;
                }
                CarryObstruction=hit.collider;
                float next=Mathf.Clamp((hit.distance-.035f)/distance,minimumScale,clearance);
                if(clearance-next<.001f)break;
                clearance=next;
            }
            carryViewScale=clearance<carryViewScale?clearance:Mathf.Lerp(carryViewScale,clearance,1-Mathf.Exp(-8*Time.deltaTime));
            holdPoint.localScale=carryBaseScale*carryViewScale;
            holdPoint.localPosition=carryOffset*carryViewScale;
        }
        void IgnorePlayerBriefly(FactoryItem item)
        {
            playerColliders ??= GetComponents<Collider>();
            var itemColliders = item.GetComponentsInChildren<Collider>();
            foreach (var a in playerColliders) foreach (var c in itemColliders) if (a && c) Physics.IgnoreCollision(a, c, true);
            StartCoroutine(RestoreCollision(itemColliders));
        }
        System.Collections.IEnumerator RestoreCollision(Collider[] itemColliders)
        {
            yield return new WaitForSeconds(releaseIgnoreSeconds);
            foreach (var a in playerColliders) foreach (var c in itemColliders) if (a && c) Physics.IgnoreCollision(a, c, false);
        }
        public void Place()
        {
            if (!Held) return;
            if (Target && Target.kind == FactoryItemKind.Crate && Held.kind != FactoryItemKind.Crate)
            {
                var basket=Target.GetComponent<FactoryCrate>();
                if(basket.Contents.Count>=basket.capacity)return;
                var item=Held;Held=null;item.Body.interpolation=heldInterpolation;
                var opening=basket.transform.TransformPoint(new Vector3(0,basket.innerSize.y+.25f,0));
                item.PlaceAt(opening,Quaternion.Euler(0,view.transform.eulerAngles.y+carryYaw,0),item.normalScale,()=>SettlePlaced(item));
                ActionAudio.Dropped();
                return;
            }
            if (Physics.Raycast(view.transform.position, view.transform.forward, out var hit, reach, FactoryBarrierLayer.QueryMask, QueryTriggerInteraction.Ignore) && hit.normal.y > .5f)
            {
                var item = Held; Held = null;
                if (item.Body) item.Body.interpolation = heldInterpolation;
                float clearance = item.kind == FactoryItemKind.Creature ? .5f : item.kind == FactoryItemKind.Crate ? .12f : .24f;
                // Keep the rotation the player chose while carrying, then hand the item back to
                // physics so it settles on the surface (crates sit flat, knocked-out creatures go limp).
                item.PlaceAt(hit.point + Vector3.up * clearance, Quaternion.Euler(0, view.transform.eulerAngles.y + carryYaw, 0), item.normalScale, () => SettlePlaced(item));
                ActionAudio.Dropped();
            }
            else Drop();
        }
        static void SettlePlaced(FactoryItem item)
        {
            if (!item || item.isPlayerPicked || item.Container || item.Consumed || !item.Body) return;
            if (item.kind == FactoryItemKind.Creature && !item.available) return; // live creatures stay driven by their AI
            item.Body.isKinematic = false;
            item.Body.linearVelocity = Vector3.zero;
            item.Body.angularVelocity = Vector3.zero;
        }
        public void RotateHeld(float degrees = 45)
        {
            if (!Held) return;
            // Accumulate from the intended angle (not the mid-animation pose) so quick repeated taps all count.
            carryYaw = Mathf.Repeat(carryYaw + degrees, 360);
            Held.RetargetCarry(Held.pickedPosition, (Quaternion.Euler(0, carryYaw, 0) * Quaternion.Euler(Held.pickedAngle)).eulerAngles);
        }
        public bool Punch()
        {
            if(vacuum && vacuum.Selected)return false;
            if(ActiveGun)return !Held && !input.Blocked && ActiveGun.Fire();
            bool useKnife=knife && knife.Selected;
            bool useBat=!useKnife && bat && bat.Selected;
            bool slash=useKnife && knife.NextIsSlash;
            float cost=useBat?15:useKnife?(slash?9:6):20; // fist 20, bat 15, knife 6 (combo finisher 9)
            if (Held || input.Blocked || punchPending || Time.time < nextAttackTime || Stamina < cost || (useBat && !bat.Ready) || (useKnife && !knife.Ready) ||
                (!useBat && bat && bat.Visible) || (!useKnife && knife && knife.Visible) || GunVisible) return false;
            float duration=punchCooldown*(useBat?1.45f:useKnife?knifeCycle*(slash?1.15f:1):1);
            Stamina -= cost; lastPunch = Time.time; nextAttackTime=Time.time+duration; nextRegen = Time.time + .65f;
            punchPending = true;
            attackDamage=damage+(useBat||useKnife?1:0)+(slash?1:0);attackReach=useBat?batReach:useKnife?knifeReach+(slash?.25f:0):punchReach;
            attackRadius=slash?.55f:.3f; // the slash sweeps a wider arc
            attackWithBat=useBat||useKnife; // heavy hit: big number, blood spray, launch on knockout
            attackWithKnife=useKnife;
            impactTime = Time.time + duration * (useBat?.32f:useKnife?knife.contactFraction:(hands ? hands.impactFraction : .28f));
            if(useKnife)knife.Swing(duration,slash);
            else if(useBat)bat.Swing(duration);
            else { ActionAudio.Swing(false); if (hands) hands.PlayPunch(duration); }
            return true;
        }
        void ResolvePunchImpact()
        {
            // A short sphere cast makes thumb aiming forgiving, while line-of-sight prevents wall hits.
            int count = Physics.SphereCastNonAlloc(view.transform.position, attackRadius, view.transform.forward, hits, attackReach, FactoryBarrierLayer.QueryMask, QueryTriggerInteraction.Ignore);
            FactoryCreature target = null; float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var creature = hits[i].collider.GetComponentInParent<FactoryCreature>();
                if (!creature || creature.Health <= 0 || hits[i].distance >= nearest) continue;
                var point = creature.transform.position + Vector3.up * .55f;
                if (Physics.Linecast(view.transform.position, point, out var sight, FactoryBarrierLayer.QueryMask, QueryTriggerInteraction.Ignore) && sight.collider.GetComponentInParent<FactoryCreature>() != creature) continue;
                target = creature; nearest = hits[i].distance;
            }
            if (target && target.Hit(attackDamage, view.transform.forward, attackWithBat))
            {
                if(hands) hands.HitFeedback();
                if(attackWithKnife && knife) knife.PlayImpact(target.transform.position + Vector3.up * .55f);
                else if(attackWithBat && bat) bat.PlayImpact(target.transform.position + Vector3.up * .55f);
                else if (!attackWithBat) ActionAudio.PunchHit(target.transform.position + Vector3.up * .55f);
            }
        }
        public void PunchButton() => Punch();
        public void RotateButton() => RotateHeld();
        void OnDisable() { punchPending = false; SetHighlight(false); }
    }
}




