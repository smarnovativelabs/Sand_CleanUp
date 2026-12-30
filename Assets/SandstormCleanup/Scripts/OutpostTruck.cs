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
        // Chapter E uses a survey pin instead of a contract. Keep the same
        // loading distance and stalled-route recovery while cleaning it.
        bool CleaningSite => save && save.campaign && (save.campaign.Active || save.campaign.FinalPin);
        internal float LoadingStop => CleaningSite &&
            save.vacuum
            ? Mathf.Clamp(save.vacuum.Range-4,8,stopDistance) : stopDistance;
        public float followDistance => 2f * LoadingStop;
        Vector3 progressOrigin;
        float progressTime, recoveredUntil, nextProbe;
        int probe;
        Vector3 trackedGoal;
        float bestDistance, lastAdvance;
        // Repeated replans can keep the wheels turning on the same dead end.
        // Only treat that as a stall when the destination has stayed put.
        bool RouteLoop()
        {
            if(inDockLane || State==Trip.Unloading || (State==Trip.Following && !approaching))
            {
                bestDistance=0;
                return false;
            }
            var goal=State==Trip.ToCamp?ApproachPoint:save.player.player.transform.position;
            float distance=(transform.position-goal).sqrMagnitude;
            if(bestDistance==0 || (goal-trackedGoal).sqrMagnitude>64 || distance<bestDistance*.94f)
            {
                bestDistance=distance;
                lastAdvance=Time.time;
                trackedGoal=goal;
            }
            return Time.time-lastAdvance>=30;
        }
        internal bool Recovering => Time.time<recoveredUntil;
        // A stranded truck can only park on a supported footprint in sight.
        // The cargo stays in its bed until the normal sale at the dock.
        void RecoverFollower()
        {
            if(save.vacuum.DumpTarget || save.vacuum.State==VacuumGun.Mode.Dumping ||
               save.player.player.input.Blocked || save.vacuum.AwaitingIssue)return;
            var eye=save.player.player.view.transform;
            var direction=Vector3.ProjectOnPlane(eye.forward,Vector3.up).normalized;
            if(direction.sqrMagnitude<.5f)direction=Vector3.forward;
            direction=-direction;
            // Spread axle and ground tests over several frames on mobile.
            int end=probe+2;
            for(;probe<end;probe++)
            {
                int i=probe;
                float angle=((i%16+1)/2)*22.5f*(i%2==0?1:-1);
                var offset=Quaternion.Euler(0,angle,0)*direction*(i<16?10f:7f);
                if(!route.DrivePoint(eye.position+offset,this,out var spot,out var normal))continue;
                if(Mathf.Abs(spot.y-eye.position.y)>5)continue;
                if(Physics.Linecast(eye.position,spot+Vector3.up*2,save.vacuum.QueryMask,QueryTriggerInteraction.Ignore))continue;
                transform.SetPositionAndRotation(spot,Quaternion.LookRotation(Vector3.ProjectOnPlane(offset,normal),normal));
                Change(Trip.Following);
                return;
            }
        }

        void CheckRecovery()
        {
            bool loop=RouteLoop();
            if(State==Trip.Unloading || (State==Trip.Following && !CleaningSite) ||
               (!loop && (((State!=Trip.ToCamp || inDockLane) && !Waiting) ||
                          (transform.position-progressOrigin).sqrMagnitude>4)))
            {
                progressTime=Time.time;
                progressOrigin=transform.position;
                probe=0;
                return;
            }
            if(!loop && Time.time-progressTime<12)return;
            if(State!=Trip.ToCamp)
            {
                if(Time.time<nextProbe)return;
                nextProbe=Time.time+.1f;
                RecoverFollower();
                if(probe>=32 || probe==0){probe=0;lastAdvance=progressTime=Time.time;}
                return;
            }
            lastAdvance=progressTime=Time.time;
            if(!route.Ground(ApproachPoint,this,out var spot,true) ||
               (save.player.player.transform.position-spot).sqrMagnitude<36)return;
            transform.SetPositionAndRotation(spot,dock.rotation);
            Change(Trip.ToCamp);
            inDockLane=true;
            recoveredUntil=Time.time+3;
        }
        float nextParkCheck;
        bool approaching;
        bool inDockLane;
        // Turn clear of the flag, then reverse on the intake centreline.
        Vector3 ApproachPoint => dock.position + dock.forward * 10.7f;
        Vector3 UnloadPoint => dock.position - dock.rotation * transform.InverseTransformVector(
            tipper.TransformPoint(0,.64f,-.97f) - transform.position);
        [SerializeField] int[] capacityPrices = { 6000, 14000, 26000 };
        public int Level { get; private set; }
        public float Capacity => baseCapacity * (Level + 1);
        public int NextCost => Level < capacityPrices.Length ? capacityPrices[Level] : 0;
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
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            Debug.Log($"[TruckTrip] {State} -> {state}, cargo {Cargo:F1} kg, frame {Time.frameCount}");
#endif
            State = state;
            bestDistance=0;
            probe=0;
            progressTime=Time.time;
            progressOrigin=transform.position;
            inDockLane = false;
            approaching = false;
            timer = nextRoute = 0;
            Waiting = false;
            route.Clear();
            route.ResetObstacles();
            nextParkCheck = 0;
            tipper.localRotation = Quaternion.identity;
            if (rearLid) rearLid.localRotation = Quaternion.identity;
            bed.SetTipProgress(0);
        }

        public void Restore(float cargo, int state, Vector3 position, int level)
        {
            Level = Mathf.Clamp(level, 0, capacityPrices.Length);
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
            CheckRecovery();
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

        // Original Sand_Miner road pose, before the opening moved the truck to the steps.
        [SerializeField] Vector3 roadParking = new Vector3(-8.694101f,17.36f,249.5988f);
        [SerializeField] float roadYaw = 154.5215f;
        internal void ParkOnRoad()
        {
            if(State!=Trip.Following)return;
            Change(Trip.Following);
            transform.SetPositionAndRotation(roadParking,Quaternion.Euler(0,roadYaw,0));
        }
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

        // Digging can lower the surface under a stationary truck. Settle on the
        // spot instead of replacing its position with a nearby navigation cell.
        bool Settling()
        {
            if(Time.time<nextParkCheck)return false;
            var pos=transform.position;
            if(route.Support(pos,this,out float height,true) && Mathf.Abs(pos.y-height)>.03f)
            {
                if(Mathf.Abs(pos.y-height)>.35f)
                {
                    route.Clear();
                    nextRoute=0;
                }
                pos.y=Mathf.MoveTowards(pos.y,height,6f*Time.deltaTime);
                transform.position=pos;
                return true;
            }
            nextParkCheck=Time.time+.3f;
            return false;
        }

        internal bool WithinReturnRange(Vector3 position,Vector3 player)
        {
            float limit=LoadingStop*LoadingStop;
            if((position-player).sqrMagnitude>limit)return false;
            var marker=bed.outlet?bed.outlet:bed.transform;
            var offset=marker.position-transform.position;
            return (position+offset-save.player.player.view.transform.position).sqrMagnitude<=limit;
        }

        void DriveDockLane()
        {
            transform.rotation=Quaternion.RotateTowards(transform.rotation,dock.rotation,240f*Time.deltaTime);
            if(Quaternion.Angle(transform.rotation,dock.rotation)>.01f)return;
            var pos=transform.position;
            var target=State==Trip.ToCamp ? UnloadPoint : ApproachPoint;
            target.y=pos.y;
            var next=Vector3.MoveTowards(pos,target,Mathf.Min(.8f,5f*Time.deltaTime));
            if(!route.Ground(next,this,out var ground,true) || Mathf.Abs(ground.y-pos.y)>.45f)
            {
                Waiting=true;
                return;
            }
            Waiting=false;
            transform.position=Vector3.MoveTowards(pos,ground,5.5f*Time.deltaTime);
            if(transform.position!=ground || next!=target)return;
            if(State==Trip.ToCamp)Change(Trip.Unloading);
            else inDockLane=false;
        }

        void UpdateTrip()
        {
            if(State==Trip.Following && save.vacuum.AwaitingIssue)return;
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
            if (Settling()) return;
            if (save.vacuum.State == VacuumGun.Mode.Dumping && save.vacuum.DumpTarget == bed) return;
            bool hauling = State == Trip.ToCamp;
            Vector3 goal = hauling ? ApproachPoint : save.player.player.transform.position;
            Vector3 pos = transform.position;
            float distance = Vector2.Distance(new Vector2(pos.x,pos.z),new Vector2(goal.x,goal.z));
            float stop = hauling ? .6f : LoadingStop;
            if (!hauling)
            {
                // Keep following a moving player. Replan below when the goal has
                // moved materially, without cancelling a search every frame.
                if (State==Trip.Returning ? WithinReturnRange(pos,goal) : distance<=stop+.01f) approaching=false;
                else if (State == Trip.Returning || distance >= followDistance ||
                         (save.vacuum.TankFull && distance>stop+1f)) approaching = true;
                if (!approaching)
                {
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
            if (direction.sqrMagnitude < .0025f) { route.Advance(); return; }
            var facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(direction,transform.up),transform.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, 240*Time.deltaTime);
            if (Quaternion.Angle(transform.rotation, facing) > 15) return;
            // Short samples prevent a slow frame from skipping over the lip of a pit.
            float travel = Mathf.Min(direction.magnitude, Mathf.Min(.8f,(State == Trip.Following ? 12 : 19)*Time.deltaTime));
            if (State==Trip.Following) travel = Mathf.Min(travel, distance - stop);
            // The centre strip at the civic junction sits 32 cm above the lane.
            // A short final step must allow the same curb as a full driving frame.
            if (!route.DrivePoint(pos + direction.normalized * travel, this, out var target, out var normal) ||
                Mathf.Abs(target.y-pos.y) > Mathf.Max(.35f,.25f + .65f*travel))
            {
                route.RejectSegment();
                nextParkCheck=0;
                nextRoute = Time.time + .75f;
                Waiting = true;
                return;
            }
            // Pitch and bank with the road while keeping the same steering heading.
            transform.rotation=Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(direction,normal),normal),110f*Time.deltaTime);
            transform.position=Vector3.MoveTowards(pos,target,travel);
        }
        float Ease(float from,float to) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,timer));
    }
}
