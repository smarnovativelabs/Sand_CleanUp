using UnityEngine;
using UnityEngine.InputSystem;

namespace SandstormCleanup
{
    public sealed class OutpostTruck : MonoBehaviour
    {
        public enum Trip { Following, ToCamp, Unloading, Returning }
        public SaveSystem save;
        public DumpsterZone bed, machine;
        public Transform intakeSpiral;
        [Tooltip("Sand processed per second after the intake stops receiving sand.")]
        [Min(1)] public float processingKgPerSecond = 1000f;
        float spiralSpeed, lastIntakeKg, pendingKg;
        Transform vibratingBody;
        Vector3 restPosition;
        float vibrationPhase;
        public Transform dock, tipper;
        public Transform rearLid;
        public Transform[] wheels;
        [Min(1)] public float baseCapacity = 30000;
        [Range(20,30)] public float stopDistance = 25f;
        public float followDistance => 2f * stopDistance;
        float nextParkCheck;
        bool approaching;
        float stalled, nextProbe;
        Vector3 lastProgress;
        int probe;
        readonly Plane[] viewPlanes=new Plane[6];
        public bool NeedsClearView {get;private set;}
        bool inDockLane;
        // Turn clear of the flag, then reverse on the intake centreline.
        Vector3 ApproachPoint => dock.position + dock.forward * 10.7f;
        Vector3 UnloadPoint => dock.position - dock.rotation * transform.InverseTransformVector(
            tipper.TransformPoint(0,.64f,-.97f) - transform.position);
        static readonly int[] Prices = { 40000, 100000, 220000 };
        public int Level { get; private set; }
        public float Capacity => baseCapacity * (Level + 1);
        public int NextCost => Level < Prices.Length ? Prices[Level] : 0;
        public bool Upgrade()
        {
            int price = NextCost;
            if (price == 0 || save.upgrades.Coins < price) return false;
            save.upgrades.ChangeCoins(-price);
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
            ResetProgress();
            inDockLane = false;
            approaching = false;
            timer = nextRoute = 0;
            Waiting = false;
            route.Clear();
            route.ResetObstacles();
            recoveryProbe = 0;
            nextParkCheck = 0;
            tipper.localRotation = Quaternion.identity;
            if (rearLid) rearLid.localRotation = Quaternion.identity;
            bed.SetTipProgress(0);
        }

        public void Restore(float cargo, int state, Vector3 position, int level)
        {
            Level = Mathf.Clamp(level, 0, Prices.Length);
            bed.pileFullAtKg = Capacity;
            bed.RestoreDeposit(float.IsFinite(cargo) ? Mathf.Clamp(cargo, 0, Capacity) : 0);
            if (position.sqrMagnitude > 1 && position.sqrMagnitude < 500*500)
            {
                // A saved dock pose has no room to turn. Resume from the clear end of the lane.
                if (dock && state != (int)Trip.Following)
                {
                    var local = Quaternion.Inverse(dock.rotation)*(position-dock.position);
                    if (Mathf.Abs(local.x)<.6f && local.z>=3f && local.z<10.7f) position=ApproachPoint;
                }
                if (route.Ground(position, this, out var point)) transform.position = point;
                else if (FindSupport(position, 0, 16, out point)) transform.position = point;
            }
            // Unfinished tips must dock again. The payout and empty bed share one save snapshot.
            Change(Cargo > 0 && (Cargo >= Capacity || state == (int)Trip.ToCamp || state == (int)Trip.Unloading)
                ? Trip.ToCamp : state == (int)Trip.Returning ? Trip.Returning : Trip.Following);
        }

        void LateUpdate()
        {
            if (Time.timeScale <= 0) return;
            transform.GetPositionAndRotation(out var previousPosition, out var previousRotation);
            UpdateTrip();
            RollWheels(previousPosition, previousRotation);
            if (intakeSpiral && machine)
                UpdateIntake(machine.DepositedKg, State == Trip.Unloading && timer >= .5f, Time.deltaTime);
        }

        void UpdateIntake(float totalKg, bool tipping, float dt)
        {
            // Player pours arrive in small increments. The truck credits its load once at the end.
            float received = totalKg - lastIntakeKg;
            lastIntakeKg = totalKg;
            if (received > 0f) pendingKg += received;
            if (!tipping && pendingKg <= 0f && spiralSpeed <= 0f) return;

            bool working = tipping || pendingKg > 0f;
            if (!tipping && received <= 0f)
                pendingKg = Mathf.Max(0f, pendingKg - Mathf.Max(1f, processingKgPerSecond) * dt);
            spiralSpeed = Mathf.MoveTowards(spiralSpeed, working ? 180f : 0f, 540f * dt);
            if (spiralSpeed <= 0f) { StopVibration(); return; }
            intakeSpiral.Rotate(Vector3.up, spiralSpeed * dt, Space.Self);

            // Only the machine mesh and its spiral move. The dock and collision boxes stay fixed.
            if (!vibratingBody)
            {
                vibratingBody = intakeSpiral.parent;
                restPosition = vibratingBody.localPosition;
            }
            vibrationPhase = Mathf.Repeat(vibrationPhase + dt * 5.5f, 1f);
            float phase = vibrationPhase * 2f * Mathf.PI;
            vibratingBody.localPosition = restPosition + new Vector3(
                .012f * Mathf.Sin(phase), .005f * Mathf.Cos(phase * 2f), 0f) * (spiralSpeed / 180f);
        }

        void StopVibration()
        {
            if (vibratingBody) vibratingBody.localPosition = restPosition;
            vibratingBody = null;
            vibrationPhase = 0f;
        }

        void OnDisable() => StopVibration();

        void RollWheels(Vector3 previousPosition, Quaternion previousRotation)
        {
            transform.GetPositionAndRotation(out var currentPosition, out var currentRotation);
            var delta = currentPosition - previousPosition;
            delta.y = 0; // Ignore suspension height corrections while parked.
            if (delta == Vector3.zero && previousRotation.Equals(currentRotation)) return;

            const float tyreRadius = .81f;
            var forward = currentRotation * Vector3.forward;
            var previousForward = previousRotation * Vector3.forward;
            float yaw = Mathf.Atan2(previousForward.z * forward.x - previousForward.x * forward.z,
                Vector3.Dot(previousForward, forward));
            float distance = Vector3.Dot(delta, forward);
            // Each side travels a different arc, including when turning in place at the dock.
            foreach (var wheel in wheels)
            {
                float roll = (distance - wheel.localPosition.x * yaw) / tyreRadius;
                wheel.Rotate(Vector3.right, roll * Mathf.Rad2Deg, Space.Self);
            }
        }

        int recoveryProbe;
        Vector3 initialParking;
        void Awake() => initialParking=transform.position;
        // Probe behind the truck first, then around it. Never drive through a hole to recover.
        bool FindSupport(Vector3 origin, int first, int count, out Vector3 safe)
        {
            for(int i=first;i<first+count;i++)
            {
                int spoke=i%8;
                float angle=((spoke+1)/2)*(spoke%2==0?45f:-45f);
                var candidate=origin-Quaternion.Euler(0,angle,0)*transform.forward*(1.5f*(1+i/8));
                if(route.Ground(candidate,this,out safe) && Mathf.Abs(safe.y-origin.y)<2.5f)
                    return true;
            }
            safe=origin;
            return false;
        }

        bool Supported(Vector3 pos)
        {
            if(Time.time<nextParkCheck)return recoveryProbe==0;
            if(recoveryProbe>=64) recoveryProbe=0;
            if(recoveryProbe==0 && route.Ground(pos,this,out var parked))
            {
                nextParkCheck=Time.time+.35f;
                transform.position=parked;
                return true;
            }
            route.Clear();
            Waiting=true;
            if(FindSupport(pos,recoveryProbe,8,out var safe))
            {
                transform.position=safe;
                recoveryProbe=0;
                route.ResetObstacles();
                nextParkCheck=Time.time+.35f;
                nextRoute=0;
                Waiting=false;
                return true;
            }
            recoveryProbe+=8;
            if(recoveryProbe>=64)
            {
                // Even the last nearby patch has been excavated. Recover at the authored parking spot.
                if(route.Ground(initialParking,this,out safe))
                {
                    transform.position=safe;
                    recoveryProbe=0;
                    route.ResetObstacles();
                    nextRoute=0;
                    Waiting=false;
                    return true;
                }
                nextParkCheck=Time.time+3f;
            }
            return false;
        }

        void ResetProgress()
        {
            lastProgress=transform.position;
            stalled=nextProbe=0;
            probe=0;
            NeedsClearView=false;
        }

        // A rail fence or a deep excavation can disconnect whole components
        // of the road grid. Only recover once normal path attempts have stalled.
        bool RecoverRoute(Vector3 goal,bool hauling,float distance)
        {
            if((transform.position-lastProgress).sqrMagnitude>16f)
                ResetProgress();
            stalled+=Time.deltaTime;
            if(stalled<10f || Time.time<nextProbe)return false;
            // Already inside the normal follow band: park instead of
            // relocating a truck the player can walk to.
            if(!hauling && distance<followDistance)
            {
                Change(Trip.Following);
                return true;
            }
            nextProbe=Time.time+.1f;
            var eye=save.player.player.view;
            GeometryUtility.CalculateFrustumPlanes(eye,viewPlanes);
            bool Visible(Vector3 p)=>GeometryUtility.TestPlanesAABB(viewPlanes,
                new Bounds(p+Vector3.up*2f,new Vector3(11,6,11)));
            NeedsClearView=Visible(transform.position);
            if(NeedsClearView)return false;
            // Four probes per batch, no global scan or extra path search.
            for(int i=0;i<(hauling?1:4);i++)
            {
                Vector3 candidate=goal;
                if(!hauling)
                {
                    int index=probe++%128;
                    float angle=(index%32)*137.508f*Mathf.Deg2Rad;
                    float radius=stopDistance+(index/32)*6f;
                    if(radius>=followDistance)continue;
                    candidate+=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*radius;
                }
                if(!route.Ground(candidate,this,out var safe))continue;
                if(Visible(safe)){NeedsClearView=true;continue;}
                transform.position=safe;
                route.Clear();
                route.ResetObstacles();
                nextRoute=nextParkCheck=0;
                Waiting=false;
                ResetProgress();
                // Keep the actual cargo. Normal dock travel and tipping pay it once.
                if(hauling)inDockLane=true;
                else if(Vector3.Distance(new Vector3(goal.x,safe.y,goal.z),safe)<=followDistance)
                    Change(Trip.Following);
                return true;
            }
            return false;
        }

        void DriveDockLane()
        {
            transform.rotation=Quaternion.RotateTowards(transform.rotation,dock.rotation,240f*Time.deltaTime);
            if(Quaternion.Angle(transform.rotation,dock.rotation)>.01f)return;
            var pos=transform.position;
            var target=State==Trip.ToCamp ? UnloadPoint : ApproachPoint;
            target.y=pos.y;
            var next=Vector3.MoveTowards(pos,target,5f*Time.deltaTime);
            if(!route.Ground(next,this,out var ground,true) || Mathf.Abs(ground.y-pos.y)>.45f)
            {
                Waiting=true;
                return;
            }
            Waiting=false;
            transform.position=ground;
            if(next!=target)return;
            if(State==Trip.ToCamp)Change(Trip.Unloading);
            else inDockLane=false;
        }

        void UpdateTrip()
        {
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
                if(save.campaign && save.campaign.Ready)save.campaign.Sale(amount,true);
                else save.upgrades.ChangeCoins(amount * save.upgrades.tool.coinsPerKg);
                Change(Trip.Returning);
                inDockLane=true;
                save.SaveInBackground();
                return;
            }

            if(inDockLane){DriveDockLane();return;}
            if (!Supported(transform.position)) return;
            if (save.vacuum.State == VacuumGun.Mode.Dumping && save.vacuum.DumpTarget == bed) return;
            bool hauling = State == Trip.ToCamp;
            Vector3 goal = hauling ? ApproachPoint : save.player.player.transform.position;
            Vector3 pos = transform.position;
            float distance = Vector2.Distance(new Vector2(pos.x,pos.z),new Vector2(goal.x,goal.z));
            float stop = hauling ? .6f : stopDistance;
            if (!hauling)
            {
                // Keep following a moving player. Replan below when the goal has
                // moved materially, without cancelling a search every frame.
                if (distance <= stop + .01f) approaching = false;
                else if (State == Trip.Returning || distance >= followDistance) approaching = true;
                if (!approaching)
                {
                    ResetProgress();
                    if (State == Trip.Returning) Change(Trip.Following);
                    if (route.Searching || route.HasPath) route.Clear();
                    Waiting = false;
                    return;
                }
            }
            else if (distance <= stop && Mathf.Abs(goal.y-pos.y) < 4)
            {
                if(route.Ground(goal,this,out var ground))
                {
                    transform.position=Vector3.MoveTowards(pos,ground,5f*Time.deltaTime);
                    if(transform.position==ground){inDockLane=true;route.Clear();}
                }
                else Waiting=true;
                return;
            }

            if (RecoverRoute(goal,hauling,distance))return;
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
                // Allow a completed search some driving time even when the player
                // travelled more than six metres during the search.
                if (!route.Searching && route.HasPath) nextRoute = Time.time + .6f;
                if (!route.Searching && !route.HasPath)
                {
                    route.ResetObstacles();
                    nextRoute = Time.time + 3f;
                }
            }
            if (!route.HasPath)
            {
                Waiting |= !route.Searching;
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
                route.RejectSegment();
                nextParkCheck=0;
                nextRoute = Time.time + .75f;
                Waiting = true;
                return;
            }
            transform.position = target;
        }
        float Ease(float from,float to) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,timer));
    }
}
