using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.XR;

namespace VRRacing
{
    public class VrCockpitRig : MonoBehaviour
    {
        [SerializeField] Transform rigRoot;
        [Tooltip("Scene-authored mount inside the car that the headset eye tracks every frame. The rig itself stays unparented so switching cars only rebinds this target.")]
        [SerializeField] Transform playerTarget;
        [SerializeField] Camera viewCamera;
        [SerializeField] RacingSettings settings;
        [SerializeField] float calibrationTimeout = 3f;

        [Header("Recenter")]
        [Tooltip("Wheel button that re-pins the headset eye onto the player target. G923 R3 is button11.")]
        [SerializeField] string recenterButtonName = "button11";
        [Tooltip("Keyboard fallback with the same effect.")]
        [SerializeField] Key recenterKey = Key.H;

        [Tooltip("0 = camera only follows position, 0.5 = half body tilt, 1 = full body follow.")]
        [SerializeField, Range(0f, 1f)] float tiltWeight = 1f;

        PG.CarController car;
        Rigidbody seatBody;
        Desktop.R149Comfort bendShade;
        float rollAssist, edge, stableDeck;
        // NEW R14.47. The same gradual load envelope suppresses the last
        // bit of chassis bank only in hard turns. A straight grade or brake
        // cannot cross this threshold. Never blend the tracked head pose.
        float BankLimit => Mathf.Lerp(RoadRoll, .025f, stableDeck) * (1f - .38f * bend193.Load) *
            (1f - .55f * Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.38f,.95f,edge)));
        const float RoadRoll = .10f;

        // NEW R14.44. Only the car drives the peripheral mask. Never sample
        // the user's head velocity or filter the XR pose. Advance this state
        // once in LateUpdate, even when the runtime requests late poses.
        static float TurnDemand(float speed, float yaw, float sideways)
        {
            float moving = Mathf.InverseLerp(3f, 10f, speed);
            float turn = Mathf.InverseLerp(.19f, 1.08f, Mathf.Abs(yaw));
            float slip = Mathf.InverseLerp(.85f, 3.2f, Mathf.Abs(sideways));
            // A moderate turn at 160 km/h produces a very different field
            // of optic flow from a slow hairpin. Speed * yaw is a proxy for
            // lateral load, not the VR user's acceleration. Gate it against
            // small tracking noise and don't trigger on straight-line speed.
            float load = Mathf.InverseLerp(5.5f, 21f, speed * Mathf.Abs(yaw)) *
                         Mathf.InverseLerp(.07f,.24f,Mathf.Abs(yaw));
            float slide = slip * Mathf.Lerp(.82f,.97f,Mathf.InverseLerp(15f,38f,speed));
            float amount = Mathf.Max(Mathf.Max(turn,slide),load*.93f);
            return moving * amount * amount * (3f - 2f * amount);
        }

        // NEW R14.45. One sample per new physics time. Drop discontinuous
        // samples (including re-seating / portals). Never use eye velocity.
        struct RoadResponse
        {
            internal float settle192;
            bool sampled;
            float previousSpeed, stamp, acceleration, grade, hold;
            float reliefRate;
            public float PitchRelief { get; private set; }
            public float transient;
            public float Next(float speed, float pitch, float steer, float time, float dt, float previous)
            {
                float elapsed = time - stamp;
                if (!sampled || elapsed < 0f || elapsed > .12f)
                {
                    sampled = true;
                    grade = pitch;
                    previousSpeed = speed;
                    stamp = time;
                    acceleration = hold = reliefRate = PitchRelief = 0f;
                }
                else if (elapsed > .0001f)
                {
                    float rate = (speed - previousSpeed) / elapsed;
                    previousSpeed = speed;
                    stamp = time;
                    if (Mathf.Abs(rate) > 24f) rate = 0f;
                    acceleration += (rate - acceleration) * (1f - Mathf.Exp(-elapsed * 10f));
                }
                // Pass sustained grades, attenuate only sharp pitch transients.
                grade += Mathf.DeltaAngle(grade, pitch) * (1f - Mathf.Exp(-dt * 6.5f));
                float moving = Mathf.InverseLerp(2f,9f,speed);
                float desired = Mathf.Clamp(Mathf.DeltaAngle(pitch,grade),-2f,2f) * .72f * moving;
                // NEW R14.50. Ease only the seat's pitch correction after
                // a contact or a quick reversal. The actual head pose is
                // never a filter input. Do not coast through zero on recovery.
                float fast = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(22f,34f,speed));
                float pitchWeight=Mathf.Max(fast,Mathf.Clamp01(Mathf.Max(transient,settle192)*2.4f));
                if (pitchWeight > 0f && dt > 0f)
                {
                    float delta = desired - PitchRelief;
                    float rate = Mathf.Clamp(delta/dt,-22f,22f);
                    if (reliefRate*delta <= 0f) reliefRate = 0f;
                    reliefRate = Mathf.MoveTowards(reliefRate,rate,Mathf.Min(dt,.024f)*350f);
                    float step = Mathf.MoveTowards(PitchRelief,desired,Mathf.Abs(reliefRate)*dt);
                    PitchRelief = Mathf.Lerp(desired,step,pitchWeight);
                    if (PitchRelief == desired) reliefRate = 0f;
                }
                else { PitchRelief = desired; reliefRate = 0f; }
                float longitudinal = Mathf.InverseLerp(3.5f,10f,Mathf.Abs(acceleration)) * moving * .38f;
                float target = Mathf.Max(transient,Mathf.Max(steer,longitudinal));
                // Keep the peripheral anchor through the brief zero crossing
                // of an S-bend. Decay gently, then clear the pass on exit.
                // NEW R14.48. Start the peripheral anchor a little earlier
                // for a loaded, fast bend. Retain it during the short gap
                // between locks. Speed on its own never raises the mask.
                float fastBend = Mathf.InverseLerp(22f,40f,speed) *
                                 Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.12f,.68f,steer));
                // Sustain the peripheral reference across successive changes
                // of lock, even when the next turn is milder than the last.
                // A brake on a straight road cannot refresh this timer.
                float chain = fast*Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.48f,.78f,steer));
                if ((target >= previous && target > .1f) || chain > .05f)
                {
                    float keep = Mathf.Lerp(.115f,.21f,Mathf.InverseLerp(.2f,.8f,steer)) + .08f*fastBend + .085f*chain;
                    hold = Mathf.Max(hold-dt,keep);
                }
                else hold = Mathf.Max(0f,hold-dt);
                float attack = 4.4f + 1.2f*fastBend;
                float rateLimit = target > previous ? attack : hold > 0f ? .12f : Mathf.Lerp(.64f,1.6f,Mathf.InverseLerp(0f,.22f,previous));
                // A single long render frame should not cause a mask jump.
                float stepTime = Mathf.Min(dt,Mathf.Lerp(.05f,.022f,pitchWeight));
                return Mathf.MoveTowards(previous,target,stepTime*rateLimit);
            }
        }
        RoadResponse response;

        // Seat-only envelope. Brake input can pre-empt the initial pitch pulse.
        // A wall cue must clear before it can re-arm. No head pose, steering
        // force, translation or yaw offset is added by this filter.
        internal struct Transients191
        {
            float stop, hit, chain, carry, cooldown192, driftMemory192, blendRate192;
            internal float Recovery192 {get;private set;}
            bool touching;
            internal float Support {get;private set;}
            internal float Step(float dt,float speed,float brake,bool contact,bool drift,float turn)
            {
                if(dt<=0f)return Support;
                if(dt>.12f){this=default;return 0f;}
                float t=Mathf.Min(dt,.024f);
                float moving=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(3f,15f,speed));
                float pressure=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.38f,.92f,brake));
                stop=Mathf.MoveTowards(stop,.46f*pressure*moving,t*(pressure>.5f?2.8f:1.18f));
                // NEW R14.52. Multiple contacts with one wall are a single
                // cue. Resume a quiet exit even if the tyres are still rubbing.
                cooldown192=Mathf.Max(0,cooldown192-dt);
                if(contact&&!touching&&speed>4f&&cooldown192<=0){
                    hit=.6f*Mathf.Max(.45f,moving);
                    cooldown192=.64f;
                }else hit=Mathf.Max(0f,hit-dt*.98f);
                // Release the seat pitch damper later than the impact cue.
                // This keeps the rebound out of the second steering input.
                Recovery192=Mathf.MoveTowards(Recovery192,hit>.12f?hit:0f,t*(hit>Recovery192?3.2f:.86f));
                touching=contact;
                if(drift && turn>.33f && speed>9f) {
                    driftMemory192=Mathf.Min(.24f,driftMemory192+dt);
                    chain=.32f+driftMemory192*.5f;
                    carry=Mathf.Max(Mathf.Clamp(turn*.84f,.32f,.63f),carry-.75f*t);
                }
                else {
                    chain=Mathf.Max(0f,chain-dt);
                    driftMemory192=Mathf.Max(0f,driftMemory192-dt*.66f);
                    if(chain<=0f)carry=0f;
                }
                float link=carry*Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0f,.2f,chain));
                float goal=Mathf.Max(hit,Mathf.Max(stop,link*moving));
                // Rate-limited release at a change of lock, without delaying
                // a new brake cue or summing consecutive impulses.
                float delta=goal-Support;
                if(delta*blendRate192<=0)blendRate192=0;
                blendRate192=Mathf.MoveTowards(blendRate192,delta>0?3.6f:-1.45f,92f*t);
                Support=Mathf.MoveTowards(Support,goal,t*Mathf.Abs(blendRate192));
                return Support;
            }
        }
        // NEW R14.53. Only the residual vehicle roll follows this envelope.
        // The headset and the yaw of the vehicle are never filtered.
        internal struct Bend193
        {
            internal float Load {get;private set;}
            float hold,crest,settle;
            internal float Retain194;
            internal float Step(float dt,float speed,float demand,bool drift,float contact,bool reset)
            {
                if(reset||dt>.12f||speed<1.5f){this=default;return 0;}
                if(dt<=0)return Load;
                float high=Mathf.SmoothStep(0,1,Mathf.InverseLerp(17,35,speed));
                float sharp=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.51f,.90f,demand));
                float goal=Mathf.Max(sharp*Mathf.Lerp(.48f,1f,high),drift?high*.74f:0);
                float t=Mathf.Min(dt,.023f);
                if(contact>.08f)settle=Mathf.Max(settle,Mathf.Min(.92f,contact*2.05f));
                settle=Mathf.Max(0,settle-dt*1.35f);
                if(goal>.43f){
                    hold=Mathf.Lerp(.085f,.27f,high);
                    crest=Mathf.Max(goal,crest-t*.95f);
                }else hold=Mathf.Max(0,hold-dt);
                if(hold>0)goal=Mathf.Max(goal,crest*.93f);
                else crest=0;
                goal=Mathf.Max(goal,settle)*Mathf.InverseLerp(1.5f,8f,speed);
                Load=Mathf.MoveTowards(Load,goal,t*(goal>Load?3.2f:1.36f*(1f-Retain194)));
                return Load;
            }
        }
        // NEW R14.54. A sustained, loaded slide can span a short gap
        // between opposite locks. Only slow the release of existing support.
        // Neither held support nor a single impact may recharge the timer.
        internal struct DriftLink194
        {
            float confirmed, sampleSign, direction, age, opposite;
            bool reversed;

            internal float Step(float dt, float speed, float yaw, float sideways, float demand, bool drift, bool reset)
            {
                if (reset || dt > .12f || speed < 18f) { this = default; return 0f; }
                if (dt <= 0f) return 0f;

                bool loaded = drift && speed > 22f && demand > .62f &&
                              Mathf.Abs(yaw) > .19f && Mathf.Abs(sideways) > 1.1f;
                if (loaded)
                {
                    if (yaw * sampleSign <= 0f) confirmed = 0f;
                    sampleSign = Mathf.Sign(yaw);
                    // No single late frame may stand in for a sustained slide.
                    confirmed = Mathf.Min(.10f, confirmed + Mathf.Min(.022f, dt));
                    if (confirmed >= .10f)
                    {
                        direction = sampleSign;
                        age = opposite = 0f;
                        reversed = false;
                        return 0f;
                    }
                }
                else confirmed = 0f;

                if (direction == 0f) return 0f;
                // Expire in real time even if the renderer misses a frame.
                age += dt;
                if (!reversed && age < .34f)
                {
                    opposite = direction * yaw < -.09f ? opposite + Mathf.Min(.022f, dt) : 0f;
                    reversed = opposite >= .045f;
                }
                float end = reversed ? .54f : .34f;
                if (age >= end) { direction = 0f; return 0f; }
                float tail = Mathf.InverseLerp(end, end - .14f, age);
                return .93f * Mathf.InverseLerp(18f, 28f, speed) * tail * tail * (3f - 2f * tail);
            }
        }
        DriftLink194 driftLink194;
        Bend193 bend193;
        Transients191 transients;
        Desktop.R168Drift localDrift;

        void UpdateRoadComfort(float dt)
        {
            var mode = Desktop.R161Flight.Current;
            bool soft = !mode || mode.Mode != 0;
            // The bridge option is the most stable seat. Blend the change over
            // half a second; do not rotate or smooth the tracked head transform.
            stableDeck = Mathf.MoveTowards(stableDeck, mode && mode.Mode == 2 ? 1 : 0, dt*2f);
            rollAssist = Mathf.MoveTowards(rollAssist, soft ? 1f : 0f, dt * 3f);
            float demand;
            if (soft && seatBody && !seatBody.isKinematic && !Desktop.R164Course.Relocated)
            {
                Vector3 v = seatBody.velocity;
                float speed = v.magnitude;
                float yaw = Vector3.Dot(seatBody.angularVelocity, seatBody.transform.up);
                float sideways = Vector3.Dot(v, seatBody.transform.right);
                demand = TurnDemand(speed, yaw, sideways);
                float pitch = -Mathf.Asin(Mathf.Clamp(playerTarget.forward.y,-1f,1f)) * Mathf.Rad2Deg;
                if(!localDrift && Desktop.R168Drift.Current && Desktop.R168Drift.Current.transform==seatBody.transform)
                    localDrift=Desktop.R168Drift.Current;
                var grip=localDrift;
                float clock=Time.fixedTime;
                bool inFlight=mode&&mode.InAir;
                bool wall=grip&&clock>=grip.LastContact191&&clock-grip.LastContact191<.045f;
                float brake=grip&&clock>=grip.LastBrake191&&clock-grip.LastBrake191<.06f?grip.ServiceBrake191:0;
                bool sliding=grip&&(grip.Active||grip.Settling);
                var impact=Desktop.R166Impact.Current;
                bool struck=impact&&impact.LastCar==seatBody.transform&&Time.time-impact.LastStrike<.12f;
                bool reset = inFlight || Time.unscaledDeltaTime > .12f;
                if(reset)transients=default;
                response.transient=inFlight?0:transients.Step(dt,speed,brake,wall||struck,sliding,demand);
                float retain = driftLink194.Step(Time.unscaledDeltaTime, speed, yaw, sideways, demand, sliding, reset);
                bend193.Retain194 = retain;
                float corner193=bend193.Step(dt,speed,demand,sliding,transients.Recovery192,reset);
                response.settle192=Mathf.Max(transients.Recovery192,corner193*.36f);
                float next = response.Next(speed,pitch,demand,Time.fixedTime,dt,edge);
                edge = next < edge ? Mathf.Lerp(next, edge, retain) : next;
            }
            else
            {
                response = default; transients=default; bend193=default; driftLink194=default;
                edge = Mathf.MoveTowards(edge,0f,dt*2.2f);
            }
            if (bendShade) bendShade.Turn(Mathf.Clamp01(edge * (1f + .14f * stableDeck)));
        }

        void OnDestroy()
        {
            if (bendShade) Destroy(bendShade.gameObject);
        }
        ButtonControl recenterButton;
        bool recenterButtonDirty = true;
        Vector3 headLocalOffset;
        float headYawOffsetDeg;
        bool hasHeadOffset;
        bool lastTracked, stickPressed, provisional;
        float trackingGap;
        static bool pendingEntry;
        static Vector3 entryPosition;
        static float entryYaw;
        public bool EyeReady => hasHeadOffset && !provisional;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearEntry(){pendingEntry=false;}

        public static void CarrySeatedPose(Vector3 trackedCentre,Quaternion trackingToHall,Vector3 carHeading)
        {
            // Keep physical leaning and head turns across the asynchronous scene load.
            entryPosition=trackedCentre;
            entryYaw=Mathf.DeltaAngle(trackingToHall.eulerAngles.y,Quaternion.LookRotation(carHeading).eulerAngles.y);
            pendingEntry=true;
        }
        bool wasRigActive;
        float rigActiveTime;

        public Transform RigRoot
        {
            get => rigRoot;
            set => rigRoot = value;
        }

        public Transform PlayerTarget
        {
            get => playerTarget;
            set
            {
                playerTarget = value;
                EnsurePlayerRigidbodyInterpolated();
            }
        }

        public RacingSettings Settings
        {
            get => settings;
            set => settings = value;
        }

        public Camera ViewCamera
        {
            get => viewCamera;
            set => viewCamera = value;
        }

        void Awake()
        {
            car = GetComponent<PG.CarController>();

            if (settings != null)
            {
                tiltWeight = settings.TiltTransfer switch
                {
                    TiltTransferLevel.Soft => 0f,
                    TiltTransferLevel.Standard => 0.5f,
                    _ => 1f
                };
            }

            if (rigRoot != null)
            {
                if (viewCamera == null)
                    viewCamera = rigRoot.GetComponentInChildren<Camera>(true);

                // The template rig carries a CharacterController; a seated rig must not push the car.
                foreach (var controller in rigRoot.GetComponentsInChildren<CharacterController>(true))
                    controller.enabled = false;
            }
        }

        void OnEnable()
        {
            recenterButtonDirty = true;
            InputSystem.onDeviceChange += OnDeviceChange;
            Application.onBeforeRender += OnBeforeRender;
        }

        void OnDisable()
        {
            if (bendShade) bendShade.Turn(0f);
            wasRigActive = false;
            InputSystem.onDeviceChange -= OnDeviceChange;
            Application.onBeforeRender -= OnBeforeRender;
        }

        void OnDeviceChange(UnityEngine.InputSystem.InputDevice device, InputDeviceChange change)
        {
            recenterButton = null;
            recenterButtonDirty = true;
        }

        void Start()
        {
            EnsurePlayerRigidbodyInterpolated();
        }

        void EnsurePlayerRigidbodyInterpolated()
        {
            Rigidbody targetRb = null;
            if (playerTarget != null)
                targetRb = playerTarget.GetComponentInParent<Rigidbody>();
            if (targetRb == null && car != null)
                targetRb = car.RB;
            if (targetRb != seatBody) {
                edge=0f; response=default; transients=default; bend193=default; driftLink194=default;
                localDrift=targetRb?targetRb.GetComponent<Desktop.R168Drift>():null;
            }
            seatBody = targetRb;
            if (targetRb != null && targetRb.interpolation != RigidbodyInterpolation.Interpolate)
                targetRb.interpolation = RigidbodyInterpolation.Interpolate;
        }

        void OnBeforeRender()
        {
            if (rigRoot == null || playerTarget == null || !rigRoot.gameObject.activeInHierarchy)
                return;

            ApplyRigTransform();
        }

        void LateUpdate()
        {
            if (rigRoot == null || playerTarget == null)
                return;

            bool rigActive = rigRoot.gameObject.activeInHierarchy;
            if (rigActive && !wasRigActive)
            {
                hasHeadOffset = lastTracked = provisional = false;
                trackingGap=0;
                rigActiveTime = Time.unscaledTime;
                edge = 0f;
                response = default; transients=default; bend193=default; driftLink194=default;
                stableDeck = Desktop.R161Flight.Current && Desktop.R161Flight.Current.Mode == 2 ? 1f : 0f;
                rollAssist = Desktop.R161Flight.Current && Desktop.R161Flight.Current.Mode == 0 ? 0f : 1f;
                if (!bendShade && viewCamera)
                {
                    bendShade = Desktop.R149Comfort.Create(viewCamera);
                    bendShade.gameObject.layer = 5; // mirrors and car probes exclude UI
                }
                EnsurePlayerRigidbodyInterpolated();
            }
            wasRigActive = rigActive;

            if (!rigActive)
                return;

            UpdateRoadComfort(Mathf.Min(.05f, Time.unscaledDeltaTime));
            ButtonControl button = Desktop.R195Session.Enabled ? null : FindRecenterButton();
            bool recenterPressed = (Keyboard.current != null &&
                                    Keyboard.current[recenterKey].wasPressedThisFrame) ||
                                   (button != null && button.wasPressedThisFrame);
            bool stick=InputDevices.GetDeviceAtXRNode(XRNode.RightHand)
                .TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxisClick,out bool click)&&click;
            recenterPressed|=stick&&!stickPressed;
            stickPressed=stick;
            recenterPressed|=Desktop.R197Wheel.Recenter;
            if(Desktop.R195Session.Consumes)recenterPressed=false;
            bool tracked=Desktop.R149Visitor.ReadHead(out Vector3 raw,out _);
            if(recenterPressed){
                pendingEntry=false;hasHeadOffset=false;rigActiveTime=Time.unscaledTime;
            }
            if(tracked&&!lastTracked&&hasHeadOffset)hasHeadOffset=false;
            if(!hasHeadOffset)TryCalibrateHeadOffset(tracked,raw);
            if(tracked){trackingGap=0;lastTracked=true;}
            else if((trackingGap+=Mathf.Min(Time.unscaledDeltaTime,.07f))>.12f)lastTracked=false;

            ApplyRigTransform();
        }

        void ApplyRigTransform()
        {
            Vector3 seatPosition = playerTarget.position;
            Quaternion seatRotation = playerTarget.rotation;

            // Preserve the graded road and the full heading, then attenuate
            // only the chassis bank about that forward axis. Never delay yaw.
            float transfer = Mathf.Lerp(tiltWeight, Mathf.Min(.14f, tiltWeight), Desktop.R161Flight.Comfort);
            if (!Mathf.Approximately(transfer, 1f))
            {
                Vector3 flatForward = seatRotation * Vector3.forward;
                flatForward.y = 0f;
                Quaternion heading = flatForward.sqrMagnitude > 1e-4f
                    ? Quaternion.LookRotation(flatForward.normalized, Vector3.up)
                    : Quaternion.Euler(0f, seatRotation.eulerAngles.y, 0f);
                Quaternion tilt = Quaternion.Inverse(heading) * seatRotation;
                seatRotation = heading * Quaternion.Slerp(Quaternion.identity, tilt, transfer);
            }

            if (rollAssist > 0f && transfer > BankLimit)
            {
                Vector3 nose = seatRotation * Vector3.forward;
                // Keep the original pose near vertical where world-up is ambiguous.
                float level = Mathf.InverseLerp(.97f, .80f, Mathf.Abs(nose.y));
                if (level > 0f)
                {
                    var upright = Quaternion.LookRotation(nose, Vector3.up);
                    float amount = rollAssist * level * (1f - BankLimit / transfer);
                    seatRotation = Quaternion.Slerp(seatRotation, upright, amount);
                }
            }

            if (rollAssist > 0f && response.PitchRelief != 0f)
            {
                // Use the horizontal pitch axis. Do not add a yaw lag or
                // damp the player's own head pitch, even in late rendering.
                Vector3 axis = Vector3.Cross(Vector3.up, seatRotation * Vector3.forward);
                if (axis.sqrMagnitude > .25f)
                    seatRotation = Quaternion.AngleAxis(response.PitchRelief * transfer * rollAssist,axis) * seatRotation;
            }

            Quaternion yawCorrection = hasHeadOffset
                ? Quaternion.Euler(0f, -headYawOffsetDeg, 0f)
                : Quaternion.identity;
            Quaternion rigRotation = seatRotation * yawCorrection;

            // The headset eye sits well above the rig root (the Camera Offset is ~1.36 m), so the
            // rig is pushed down until the eye lands on the target instead of the rig origin.
            Vector3 headOffset = hasHeadOffset
                ? headLocalOffset
                : (viewCamera != null ? rigRoot.InverseTransformPoint(viewCamera.transform.position) : Vector3.zero);

            rigRoot.SetPositionAndRotation(seatPosition - rigRotation * headOffset, rigRotation);
        }

        ButtonControl FindRecenterButton()
        {
            if (recenterButton != null && recenterButton.device != null && recenterButton.device.added)
                return recenterButton;

            if (!recenterButtonDirty)
                return null;

            recenterButtonDirty = false;
            recenterButton = null;

            if (string.IsNullOrEmpty(recenterButtonName))
                return null;

            string ending = "/" + recenterButtonName;
            var devices = InputSystem.devices;
            for (int d = 0; d < devices.Count; d++)
            {
                if (!(devices[d] is Joystick joystick))
                    continue;

                var controls = joystick.allControls;
                for (int c = 0; c < controls.Count; c++)
                {
                    if (controls[c] is ButtonControl btn &&
                        btn.path.EndsWith(ending, StringComparison.Ordinal))
                    {
                        recenterButton = btn;
                        return recenterButton;
                    }
                }
            }

            return null;
        }

        void TryCalibrateHeadOffset(bool tracked,Vector3 raw)
        {
            if(viewCamera==null)return;
            if(!tracked && Time.unscaledTime-rigActiveTime<calibrationTimeout)return;
            provisional=!tracked;
            headLocalOffset = rigRoot.InverseTransformPoint(viewCamera.transform.position);
            Vector3 localForward = rigRoot.InverseTransformDirection(viewCamera.transform.forward);
            localForward.y = 0f;
            headYawOffsetDeg = localForward.sqrMagnitude > 1e-4f
                ? Mathf.Atan2(localForward.x, localForward.z) * Mathf.Rad2Deg
                : 0f;
            if(tracked&&pendingEntry){
                var shift=raw-entryPosition;
                if(shift.sqrMagnitude<.36f){
                    headLocalOffset-=shift;
                    headYawOffsetDeg=entryYaw;
                }
                pendingEntry=false;
            }
            hasHeadOffset = true;
            Debug.Log($"[VrCockpitRig] eye offset calibrated: pos={headLocalOffset}, yaw={headYawOffsetDeg:0.0}deg");
        }
    }
}
