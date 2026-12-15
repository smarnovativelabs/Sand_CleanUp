using UnityEngine;
using UnityEngine.InputSystem;

namespace SandstormCleanup
{
    public sealed class OutpostTruck : MonoBehaviour
    {
        public enum Trip { Following, ToCamp, Unloading, Returning }
        public SaveSystem save;
        public DumpsterZone bed, machine;
        public Transform dock, tipper;
        public Transform rearLid;
        public Transform[] wheels;
        [Min(1)] public float baseCapacity = 30000;
        [Range(20,30)] public float stopDistance = 25f;
        public float followDistance => 2f * stopDistance;
        float nextParkCheck;
        Vector3 lastPlayerPosition;
        float stationarySince;
        bool approaching, trackingPlayer;
        static readonly int[] Prices = { 40000, 100000, 220000 };
        public int Level { get; private set; }
        public float Capacity => baseCapacity * (Level + 1);
        public int NextCost => Level < Prices.Length ? Prices[Level] : 0;
        public bool Upgrade()
        {
            int price = NextCost;
            if (price == 0 || save.upgrades.Coins < price) return false;
            save.upgrades.Coins -= price;
            Level++;
            bed.pileFullAtKg = Capacity;
            bed.RestoreDeposit(Cargo);
            save.SaveInBackground();
            return true;
        }
        public Trip State { get; private set; }
        public float Cargo => bed.DepositedKg;
        public bool CanLoad => State == Trip.Following && Cargo < Capacity;
        public bool CanSend => State == Trip.Following && Cargo > 0;
        public bool Waiting { get; private set; }
        readonly OutpostRoute route = new OutpostRoute();
        float timer, nextRoute;
        Vector3 plannedGoal;
        public string Status => State switch {
            Trip.ToCamp => "TO CAMP", Trip.Unloading => "UNLOADING",
            Trip.Returning => "RETURNING", _ => Cargo >= Capacity ? "FULL" : "FOLLOWING"
        };

        public void Send()
        {
            if (!CanSend || Time.timeScale <= 0 || save.player.player.input.Blocked) return;
            Dispatch();
        }

        public void DispatchIfFull()
        {
            if (CanSend && Cargo >= Capacity) Dispatch();
        }

        void Dispatch()
        {
            Change(Trip.ToCamp);
            save.SaveInBackground();
        }

        void Change(Trip state)
        {
            State = state;
            trackingPlayer = approaching = false;
            timer = nextRoute = 0;
            Waiting = false;
            route.Clear();
            tipper.localRotation = Quaternion.identity;
            if (rearLid) rearLid.localRotation = Quaternion.identity;
            bed.SetTipProgress(0);
        }

        public void Restore(float cargo, int state, Vector3 position, int level)
        {
            Level = Mathf.Clamp(level, 0, Prices.Length);
            bed.pileFullAtKg = Capacity;
            bed.RestoreDeposit(float.IsFinite(cargo) ? Mathf.Clamp(cargo, 0, Capacity) : 0);
            if (position.sqrMagnitude > 1 && position.sqrMagnitude < 500*500 &&
                route.Ground(position, this, out var point)) transform.position = point;
            // Unfinished tips must dock again. The payout and empty bed share one save snapshot.
            Change(Cargo > 0 && (Cargo >= Capacity || state == (int)Trip.ToCamp || state == (int)Trip.Unloading)
                ? Trip.ToCamp : state == (int)Trip.Returning ? Trip.Returning : Trip.Following);
        }

        void LateUpdate()
        {
            if (Time.timeScale <= 0) return;
            if (Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame) Send();
            if (State == Trip.Unloading)
            {
                timer += Time.deltaTime;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, dock.rotation, 240 * Time.deltaTime);
                if (Quaternion.Angle(transform.rotation,dock.rotation) > 1f) { timer=0; return; }
                // Open the rear flap before lifting. Return both to rest before departure.
                float gate = Ease(.1f,.65f) * (1f-Ease(2.5f,3f));
                float lift = Ease(.5f,1.45f) * (1f-Ease(1.95f,2.65f));
                if (rearLid) rearLid.localRotation = Quaternion.Euler(73f*gate,0,0);
                tipper.localRotation = Quaternion.Euler(-26f*lift,0,0);
                bed.SetTipProgress(Ease(.75f,1.95f));
                if (rearLid && timer>=.75f && timer<1.95f)
                    save.vacuum.TipSand(tipper,machine.SandLandingPoint);
                if (timer < 3.05f) return;
                float amount = Cargo;
                machine.Deposit(amount);
                bed.RestoreDeposit(0);
                save.upgrades.Coins += amount * save.upgrades.tool.coinsPerKg;
                Change(Trip.Returning);
                save.SaveInBackground();
                return;
            }

            bool hauling = State == Trip.ToCamp;
            // Leave space for the rear of the chassis to swing beside the hopper.
            Vector3 goal = hauling ? dock.position + dock.forward * 1.25f : save.player.player.transform.position;
            Vector3 pos = transform.position;
            float distance = Vector2.Distance(new Vector2(pos.x,pos.z),new Vector2(goal.x,goal.z));
            float stop = hauling ? .35f : stopDistance;
            if (!hauling)
            {
                // Small controller settling movements shouldn't keep restarting the wait.
                if (!trackingPlayer || (goal-lastPlayerPosition).sqrMagnitude > .0001f)
                {
                    trackingPlayer = true;
                    lastPlayerPosition = goal;
                    stationarySince = Time.time;
                    route.Clear();
                    nextRoute = 0;
                    Waiting = false;
                }
                if (distance <= stop + .01f) approaching = false;
                else if (Time.time - stationarySince >= .3f &&
                         (State == Trip.Returning || distance >= Mathf.Max(stop + .1f, followDistance)))
                    approaching = true;

                if (!approaching || Time.time - stationarySince < .3f ||
                    (save.vacuum.State == VacuumGun.Mode.Dumping && save.vacuum.DumpTarget == bed))
                {
                    if (!approaching && State == Trip.Returning && distance <= stop + .01f)
                        Change(Trip.Following);
                    if (!approaching && route.HasPath) route.Clear();
                    if (Time.time >= nextParkCheck)
                    {
                        nextParkCheck = Time.time + .35f;
                        if (route.Ground(pos,this,out var parked) && Mathf.Abs(parked.y-pos.y)<1f)
                            transform.position = parked;
                    }
                    return;
                }
            }
            else if (distance <= stop && Mathf.Abs(goal.y-pos.y) < 4)
            {
                Change(Trip.Unloading);
                if (route.Ground(pos,this,out var ground)) transform.position = ground;
                return;
            }

            if (!route.Searching && Time.time >= nextRoute &&
                (!route.HasPath || (goal-plannedGoal).sqrMagnitude > 36))
            {
                plannedGoal = goal;
                route.Begin(pos, goal);
                nextRoute = Time.time + .6f;
            }
            if (route.Searching)
            {
                route.Step(this);
                if (!route.Searching && !route.HasPath) nextRoute = Time.time + 3f;
            }
            if (!route.HasPath)
            {
                Waiting = !route.Searching;
                return;
            }
            Waiting = false;
            var direction = route.Next - pos;
            direction.y = 0;
            if (direction.sqrMagnitude < .05f) { route.Advance(); return; }
            var facing = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, 240*Time.deltaTime);
            if (Quaternion.Angle(transform.rotation, facing) > 40) return;
            float travel = Mathf.Min(direction.magnitude, (State == Trip.Following ? 12 : 19)*Time.deltaTime);
            if (!hauling) travel = Mathf.Min(travel, distance - stop);
            if (!route.Ground(pos + direction.normalized * travel, this, out var target) ||
                Mathf.Abs(target.y-pos.y) > .25f + .65f*travel)
            {
                route.Clear();
                nextRoute = Time.time + .75f;
                Waiting = true;
                return;
            }
            transform.position = target;
            foreach (var wheel in wheels) wheel.Rotate(Vector3.right, travel * Mathf.Rad2Deg / .56f);
        }
        float Ease(float from,float to) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,timer));
    }
}
