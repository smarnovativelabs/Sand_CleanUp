#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace CanEmAll.Editor
{
    public sealed class FactoryPlaytest : MonoBehaviour
    {
        /// <summary>Write "factory" or "bat" here and the next Play (button or menu) runs that playtest once.</summary>
        public const string RequestFile = "Temp/RunPlaytest.flag";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartRequestedPlaytest()
        {
            if (!File.Exists(RequestFile)) return;
            string test = File.ReadAllText(RequestFile).Trim().ToLowerInvariant();
            File.Delete(RequestFile);
            if (!FindFirstObjectByType<FactorySession>()) { Debug.LogWarning("Playtest '" + test + "' skipped: no FactorySession in the loaded scene."); return; }
            Directory.CreateDirectory("Temp/ReferenceReview");
            var runner = new GameObject("Playtest Runner (" + test + ")");
            if (test == "bat") runner.AddComponent<FactoryBatPlaytest>().Begin();
            else runner.AddComponent<FactoryPlaytest>().Begin();
            Debug.Log("Playtest '" + test + "' started. Report: " + (test == "bat" ? "Temp/BatPlaytest.txt" : "Temp/ReferenceReview/playtest.txt"));
        }
        readonly List<string> passed = new List<string>();
        FactorySession session;
        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("FAIL: " + name);
            passed.Add(name); Debug.Log("Factory test PASS: " + name);
        }
        public void Begin() => StartCoroutine(RunGuarded());
        IEnumerator RunGuarded()
        {
            var routine = Run();
            while (true)
            {
                bool next;
                try { next = routine.MoveNext(); }
                catch (Exception e)
                {
                    File.WriteAllText("Temp/ReferenceReview/playtest.txt", string.Join("\n", passed) + "\n" + e);
                    Debug.LogException(e); yield break;
                }
                if (!next) break;
                yield return routine.Current;
            }
            File.WriteAllText("Temp/ReferenceReview/playtest.txt", "PASS\n" + string.Join("\n", passed));
        }
        IEnumerator Run()
        {
            session = FindFirstObjectByType<FactorySession>(); session.PersistProgress = false;
            var player = session.player; var playerBody = player.GetComponent<Rigidbody>(); // full RFPS walker moves this body
            var look = player.view.transform.parent.GetComponent<RFPSFull.SmoothMouseLook>();
            int startFrame = Time.frameCount;
            for (int i = 0; i < 5; i++) yield return null;
            Check(Time.frameCount > startFrame + 2, "Player loop advances while unfocused");
            Check(!player.hands.HandsVisible, "Empty-handed idle hides hands");
            if(player.bat)player.bat.Select(true);else player.hands.SetWeaponEquipped(true);
            yield return new WaitForSeconds(.35f);
            yield return new WaitForEndOfFrame();
            Check(player.hands.HandsVisible, "Equipment visibility hook shows hands");
            if(player.bat)player.bat.Select(false);else player.hands.SetWeaponEquipped(false);
            yield return new WaitForSeconds(.35f);
            Check(FindObjectsByType<Camera>(FindObjectsSortMode.None).Count(c => c.enabled) == 1, "Exactly one active gameplay camera");
            Check(NavMesh.CalculateTriangulation().vertices.Length > 0, "Factory navigation baked");
            var touch = FindObjectsByType<FactoryTouchArea>(FindObjectsSortMode.None).First(t => t.isJoystick);
            var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { pointerId = 17 };
            pointer.position = RectTransformUtility.WorldToScreenPoint(null, touch.transform.position);
            touch.OnPointerDown(pointer);
            Check(player.input.TouchMove == Vector2.zero, "Joystick centre dead zone suppresses drift");
            pointer.position = RectTransformUtility.WorldToScreenPoint(null, touch.transform.TransformPoint(new Vector3(55,55,0)));
            touch.OnDrag(pointer);
            Check(player.input.TouchMove.magnitude > .95f && player.input.TouchMove.magnitude <= 1.001f, "Diagonal joystick has continuous clamped magnitude");
            touch.OnPointerUp(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { pointerId = 18 });
            Check(touch.ActivePointer == 17 && player.input.TouchMove.magnitude > .95f, "Second finger cannot release movement pointer");
            touch.OnPointerUp(pointer);
            Check(player.input.TouchMove == Vector2.zero && !player.input.TouchSprint, "Joystick release clears movement and sprint");
            playerBody.position = new Vector3(-11, 1.1f, 17);
            player.transform.position = playerBody.position;
            yield return new WaitForSeconds(.3f);
            var before = player.transform.position;
            player.input.TouchMove = Vector2.up;
            player.input.TouchSprint = true;
            yield return new WaitForSeconds(.7f);
            Check(player.hands.HandsVisible, "Empty-handed running shows hands");
            player.input.TouchMove = Vector2.zero;
            player.input.TouchSprint = false;
            yield return new WaitForSeconds(.04f);
            Check(player.hands.HandsVisible && player.hands.RunBlend>0 && player.hands.RunBlend<1, "Stopping sprint lowers arms before hiding");
            yield return new WaitForSeconds(.25f);
            Check(!player.hands.HandsVisible, "Sprint recovery ends with hands hidden");
            Check(Vector3.Distance(before, player.transform.position) > .7f, "Mobile joystick drives RFPS rigidbody movement");
            float oldYaw = look.rotationX; player.input.AddLook(new Vector2(180,0));
            yield return new WaitForSeconds(.2f);
            Check(Mathf.Abs(look.rotationX - oldYaw) > 1, "Mobile look feeds original RFPS SmoothMouseLook");
            session.SpawnWave(); yield return new WaitForSeconds(.3f);
            Check(session.ActiveCreatures > 0, "Truck wave spawns supplied creature model");
            var creature = FindObjectsByType<FactoryCreature>(FindObjectsSortMode.None).First(c => c.Health > 0);
            var agent = creature.GetComponent<NavMeshAgent>();
            Check(agent.isOnNavMesh, "Creature is attached to baked navigation");
            // Isolate the contact check from random delivery positions beside walls/other creatures.
            if (NavMesh.SamplePosition(new Vector3(-10,0,20), out var testSpot, 2, NavMesh.AllAreas))
            {
                agent.Warp(testSpot.position);
                creature.GetComponent<Rigidbody>().position = testSpot.position;
            }
            agent.ResetPath();
            agent.isStopped = true;
            look.enabled = false;
            playerBody.position = creature.transform.position + new Vector3(0, .95f, -1.3f);
            player.transform.position = playerBody.position;
            yield return new WaitForSeconds(.3f); // Full RFPS camera follows its sibling player object; aim once it has arrived.
            look.transform.rotation = Quaternion.LookRotation(creature.transform.position + Vector3.up * .65f - player.view.transform.position);
            yield return new WaitForSeconds(.1f);
            int hp = creature.Health; float stamina = player.Stamina;
            Check(player.Punch(), "First-person skeletal punch starts");
            Check(player.hands.HandsVisible, "Punch shows hands immediately");
            Check(creature.Health == hp && player.PunchPending, "Damage waits for animation contact");
            Check(!player.Punch(), "Punch cooldown rejects repeated same-frame attack");
            yield return new WaitForSeconds(.22f);
            Check(creature.Health < hp && player.Stamina < stamina, "Punch consumes stamina and damages creature");
            Check(player.hands && player.hands.PunchCount == 1, "Rigged hands play one punch per attack");
            creature.Hit(100, Vector3.forward);
            var item = creature.GetComponent<FactoryItem>();
            Check(item.available && !agent.enabled && !item.Body.isKinematic, "Knockout switches NavMesh to single rigidbody");
            Check(player.Pick(item), "Original pick-and-place attaches corpse to RFPS holder");
            yield return new WaitForSeconds(.7f);
            Check(item.transform.parent == player.holdPoint && item.Body.isKinematic, "Shared carry lerp settles in RFPS hands");
            Check(!player.hands.HandsVisible, "Creature carry hides hands");
            var angle = item.transform.localEulerAngles;
            player.RotateHeld(45); yield return new WaitForSeconds(.7f);
            Check(Quaternion.Angle(Quaternion.Euler(angle), item.transform.localRotation) > 20, "Rotate held item");
            playerBody.position = new Vector3(-10, 1.1f, 18);
            player.transform.position = playerBody.position;
            look.transform.rotation = Quaternion.identity;
            yield return new WaitForSeconds(.1f);
            player.Throw(); yield return new WaitForFixedUpdate();
            Check(!item.isPlayerPicked && !item.Body.isKinematic && item.Body.linearVelocity.magnitude > 5, "Throw restores rigidbody with full forward velocity");
            bool left = player.hands.LastWasLeft;
            var punchTouch = FindFirstObjectByType<FactoryPunchTouch>(FindObjectsInactive.Include);
            punchTouch.OnPointerDown(pointer);
            Check(player.input.PunchHeld && player.hands.LastWasLeft != left, "Touch press alternates skeletal punch hand");
            punchTouch.OnPointerUp(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { pointerId = 18 });
            Check(player.input.PunchHeld, "Unrelated finger cannot release held punch");
            punchTouch.OnPointerUp(pointer);
            Check(!player.input.PunchHeld, "Punch pointer release stops repeated attacks");
            yield return new WaitForSeconds(.25f);
            yield return new WaitForSeconds(player.punchCooldown);
            Check(!player.hands.HandsVisible, "Completed punch retracts and hides hands");
            var grinder = FindObjectsByType<FactoryReceiver>(FindObjectsSortMode.None).First(r => !r.sellsCans);
            int processed = session.Processed;
            item.Body.position = grinder.transform.position; item.transform.position = grinder.transform.position;
            item.Body.linearVelocity = Vector3.zero;
            yield return new WaitForSeconds(.1f);
            Check(item.Claimed && !item.CanPickItem() && session.Processed == processed, "Grinder claims corpse and lets it fall before grinding");
            for (float t = 0; t < grinder.cutterJamTimeout + .5f && session.Processed == processed; t += Time.deltaTime) yield return null;
            Check(session.Processed == processed + 1, "Actual grinder trigger consumes one corpse");
            Check(!grinder.Accept(item), "Consumed corpse cannot be processed twice");
            int groundType = creature.TypeIndex;
            if (grinder.meatMesh)
            {
                yield return null;
                Check(grinder.ChunksInTransit == grinder.chunksPerCreature && session.Queued == 0, "Ground meat rides the pipe before reaching the can machine");
            }
            for (float t = 0; t < 6 && session.ActiveCans == 0; t += Time.deltaTime) yield return null;
            Check(session.ActiveCans > 0, "Factory processing produces pooled can");
            var can = FindObjectsByType<FactoryItem>(FindObjectsSortMode.None).First(i => i.kind == FactoryItemKind.Can);
            if (session.canMeshes != null && session.canMeshes.Length > 0)
                Check(can.GetComponent<FactoryCanSkin>() && can.GetComponent<FactoryCanSkin>().Variant == Mathf.Clamp(groundType, 0, session.canMeshes.Length - 1), "Can wears the label of the creature it was made from");
            var crate = FindFirstObjectByType<FactoryCrate>();
            Check(crate.TryStore(can), "Crate packs a can");
            Check(can.Container == crate && can.Body.isKinematic, "Packed item remains stable in crate");
            Check(player.Pick(crate.GetComponent<FactoryItem>()), "RFPS can carry loaded crate");
            yield return new WaitForSeconds(.7f);
            yield return new WaitForEndOfFrame();
            Check(!player.hands.HandsVisible, "Loaded crate carry hides hands");
            player.RotateHeld(45);
            yield return new WaitForSeconds(.6f);
            Check(!player.hands.HandsVisible && Quaternion.Angle(crate.transform.localRotation,Quaternion.identity)>20, "Crate rotates freely without grip hands");
            player.Drop(); yield return new WaitForSeconds(.2f);
            Check(crate.GetComponent<BoxCollider>().isTrigger, "Carry release preserves crate trigger collider");
            var funnel = FindObjectsByType<FactoryReceiver>(FindObjectsSortMode.None).First(r => r.sellsCans);
            int money = session.Money;
            crate.EmptyInto(funnel);
            Check(session.Money == money + 1 && crate.Contents.Count == 0, "Bulk sale pays once and removes crate contents");
            Check(!funnel.Accept(can), "Sold can cannot be sold twice");
            can = session.SpawnCan();
            Check(can.gameObject.activeSelf && !can.Consumed, "Pooled can resets after reuse");
            Check(player.Pick(can), "Can pickup succeeds");
            player.hands.SetWeaponEquipped(true);
            player.input.TouchSprint=true; player.input.TouchMove=Vector2.up;
            yield return new WaitForSeconds(.6f);
            Check(!player.hands.HandsVisible, "Can carry overrides running and equipped-hand visibility");
            player.hands.SetWeaponEquipped(false);
            player.input.TouchSprint=false; player.input.TouchMove=Vector2.zero;
            player.Drop();
            can.Body.position = funnel.transform.position; can.transform.position = funnel.transform.position;
            can.Body.linearVelocity = Vector3.zero;
            yield return new WaitForSeconds(.2f);
            Check(session.Money == money + 2, "Actual funnel trigger credits sale");
            // Accelerate only the final shift interval. Regular player/physics behavior was tested above.
            typeof(FactorySession).GetProperty("Remaining").GetSetMethod(true).Invoke(session, new object[]{.1f});
            yield return new WaitForSeconds(.2f);
            Check(session.Phase == ShiftPhase.Closing, "Timer expires into closing phase without forcing upgrades");
            int active = session.ActiveCreatures; session.SpawnWave();
            Check(session.ActiveCreatures == active, "Night stops new delivery waves");
            playerBody.position = session.elevator.position; player.transform.position = session.elevator.position;
            Check(session.EnterUpgrades() && player.input.Blocked && Time.timeScale == 0, "Elevator opens upgrades and freezes gameplay");
            var upgrade = session.upgrades.First(u => u.effect == UpgradeEffect.Damage);
            if (session.Level(upgrade) < upgrade.maxLevel)
            {
                int oldDamage = player.damage; int oldMoney = session.Money;
                Check(session.Buy(upgrade), "Earned cash purchases available upgrade");
                Check(player.damage > oldDamage && session.Money < oldMoney, "Upgrade changes damage and debits balance");
            }
            int day = session.Day; session.StartShift();
            Check(session.Day == day + 1 && session.Phase == ShiftPhase.Working && !player.input.Blocked && Time.timeScale == 1, "Next shift restores input, clock and progression");
            look.enabled = true;
            playerBody.position = new Vector3(-10,1.1f,18); player.transform.position = playerBody.position;
        }
    }
}

#endif

