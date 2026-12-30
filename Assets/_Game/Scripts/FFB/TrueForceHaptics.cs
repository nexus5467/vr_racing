using UnityEngine;
using UnityEngine.InputSystem;

namespace VRRacing
{
    /// <summary>
    /// Drives the G923 through the TrueForce SDK: centering, damper and self-aligning torque
    /// on the kinaesthetic channel, road and impact texture on the TrueForce channel.
    /// When a session is open the legacy Logitech effects step aside and only keep the
    /// range and the rev LEDs.
    /// </summary>
    [RequireComponent(typeof(PG.CarController))]
    public class TrueForceHaptics : MonoBehaviour
    {
        [SerializeField] RacingSettings settings;
        [SerializeField] UvcpDriverAdapter adapter;

        [Header("Lifecycle")]
        [SerializeField] bool trueForceEnabled = true;
        [SerializeField] float retryInterval = 5f;

        [Header("Kinaesthetic torque (Nm)")]
        [Tooltip("Centering torque at full lock while stationary.")]
        [SerializeField] float springAtRest = 1.2f;
        [Tooltip("Centering torque at full lock at speed.")]
        [SerializeField] float springAtSpeed = 2.6f;
        [SerializeField] float damperNmPerDegreePerSecond = 0.0016f;
        [SerializeField] float damperAtRest = 0.35f;
        [Tooltip("Torque opposing the steering input as the car goes faster.")]
        [SerializeField] float aligningTorque = 1.8f;
        [Tooltip("Torque fed back from sideways sliding.")]
        [SerializeField] float slideTorque = 1f;
        [Tooltip("Peak motor torque of the G923 is 2.528 Nm, continuous 1.555 Nm.")]
        [SerializeField] float maxTorque = 2.5f;
        [Tooltip("The SDK commands positive torque counter-clockwise while the steer input is positive clockwise, so the stack runs inverted.")]
        [SerializeField] bool invertTorque = true;

        [Header("Road texture (Nm)")]
        [Tooltip("Speed at which the surface texture reaches full strength, in m/s.")]
        [SerializeField] float textureFullSpeed = 20f;

        [Header("Surface response")]
        [Tooltip("TrueForce amplitude (Nm), frequency (Hz), noise mix, kinaesthetic rumble amplitude (Nm) and rumble frequency (Hz).")]
        [SerializeField] SurfaceResponse asphaltSurface = new SurfaceResponse(0.30f, 80f, 0.60f, 0.09f, 24f);
        [SerializeField] SurfaceResponse sandSurface = new SurfaceResponse(0.55f, 32f, 0.85f, 0.18f, 8f);
        [SerializeField] SurfaceResponse sandRockSurface = new SurfaceResponse(0.70f, 50f, 0.70f, 0.20f, 13f);
        [SerializeField] SurfaceResponse rockSurface = new SurfaceResponse(0.80f, 65f, 0.55f, 0.22f, 18f);
        [SerializeField] SurfaceResponse gravelSurface = new SurfaceResponse(0.75f, 55f, 0.75f, 0.21f, 16f);
        [SerializeField] SurfaceResponse dirtSurface = new SurfaceResponse(0.60f, 40f, 0.80f, 0.17f, 10f);
        [SerializeField] SurfaceResponse grassSurface = new SurfaceResponse(0.40f, 38f, 0.85f, 0.09f, 8f);

        [Header("Suspension bumps")]
        [Tooltip("Suspension step above the moving baseline below which a bump is ignored.")]
        [SerializeField] float bumpThreshold = 0.006f;
        [Tooltip("Suspension step above the moving baseline that produces a full bump.")]
        [SerializeField] float bumpFullTravel = 0.04f;
        [Tooltip("Kinaesthetic kick of a full bump, Nm.")]
        [SerializeField] float bumpAmplitude = 1.2f;
        [Tooltip("TrueForce burst of a full bump, Nm.")]
        [SerializeField] float bumpTextureAmplitude = 1f;
        [Tooltip("TrueForce burst frequency of a bump, Hz.")]
        [SerializeField] float bumpFrequency = 24f;
        [SerializeField] float bumpDecay = 10f;
        [Tooltip("How fast the kinaesthetic bump kick fades, per second.")]
        [SerializeField] float bumpKickDecay = 22f;

        [Header("Impacts")]
        [SerializeField] float impactTorque = 1.8f;
        [SerializeField] float impactFullSpeed = 12f;
        [SerializeField] float impactMinSpeed = 2f;
        [SerializeField] float impactDecay = 6f;

        const double TextureRate = 1000.0;
        const float MaxFrameTextureSamples = 128f;

        static int activeCount;
        static uint noiseState = 0x9E3779B9u;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            activeCount = 0;
            IsDrivingForces = false;
        }

        readonly float[] textureBuffer = new float[128];

        PG.CarController car;
        TrueForceNative.Session session;
        float nextAttempt;
        float currentRetryDelay;
        float nextMotionLog;
        float nextRangeCheck;
        float texturePhase;
        float lastAngleDegrees;
        float impactKick;
        float impactNoise;
        float bumpEnvelope;
        float bumpKick;
        float suspensionJolt;
        float[] bumpBaseline;
        float rumblePhase;
        float rumbleNoise;
        float surfaceRumble;
        float lastKf;
        float lastGrounded;
        float lastBump;
        string lastSurface = "asphalt";
        string lastLayer;
        bool reportedFailure;
        bool reportedStreamFailure;
        bool subscribed;

        public RacingSettings Settings
        {
            get => settings;
            set => settings = value;
        }

        /// <summary>True while this component owns the wheel's force output.</summary>
        public static bool IsDrivingForces { get; private set; }

        void Awake()
        {
            car = GetComponent<PG.CarController>();
            if (adapter == null)
                adapter = GetComponent<UvcpDriverAdapter>();
        }

        void OnEnable()
        {
            activeCount++;
            currentRetryDelay = Mathf.Max(1f, retryInterval);
            nextAttempt = 0f;
            InputSystem.onDeviceChange += OnDeviceChange;
            Subscribe();
        }

        void OnDisable()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;
            Unsubscribe();
            Close();
            activeCount = Mathf.Max(0, activeCount - 1);
        }

        void OnApplicationQuit()
        {
            Close();
        }

        void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected)
            {
                currentRetryDelay = Mathf.Max(1f, retryInterval);
                nextAttempt = 0f;
            }
        }

        void Update()
        {
            // NEW R14.56. Close clears both native force channels. TryOpen
            // seeds the wheel angle on resume instead of replaying an old kick.
            if (Desktop.R196Settings.ReleaseWheel)
            {
                Close();
                impactKick = impactNoise = bumpKick = bumpEnvelope = suspensionJolt = 0f;
                surfaceRumble = rumbleNoise = lastKf = 0f;
                return;
            }

            bool wanted = trueForceEnabled && (settings == null || settings.FfbEnabled);
            if (!wanted)
            {
                Close();
                return;
            }

            if (session == null)
            {
                if (activeCount == 1 && Time.unscaledTime >= nextAttempt)
                {
                    TryOpen();
                    if (session == null)
                    {
                        nextAttempt = Time.unscaledTime + currentRetryDelay;
                        currentRetryDelay = Mathf.Min(currentRetryDelay * 2f, 60f);
                    }
                }

                return;
            }

            DriveForces(Time.unscaledDeltaTime);

            if (Time.unscaledTime >= nextRangeCheck)
            {
                nextRangeCheck = Time.unscaledTime + 1f;
                EnsureOperatingRange();
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Time.unscaledTime >= nextMotionLog)
            {
                nextMotionLog = Time.unscaledTime + 5f;
                Transform visual = car != null ? car.SteerWheel : null;
                string visualAngle = visual != null
                    ? $"{NormalizeDegrees(visual.localRotation.eulerAngles.z):0}deg"
                    : "unassigned";
                Debug.Log($"[TrueForce] {session.DescribeMotion()}" +
                          $" | steer={(adapter != null ? adapter.LastInput.Steer : 0f):0.00}" +
                          $" visual={visualAngle}" +
                          $" | kf={lastKf:0.00}Nm surf={lastSurface} layer={lastLayer ?? "-"}" +
                          $" wheels={DescribeWheels()}" +
                          $" grounded={lastGrounded:0.00} rumble={surfaceRumble:0.00} bump={lastBump:0.00}");
            }
#endif
        }

        // Entering TrueForce mode resets the wheel to 879 degrees and the legacy Logitech SDK
        // polls the device every frame, so the game lock is re-asserted when it drifts.
        void EnsureOperatingRange()
        {
            double target = settings != null ? settings.SteeringRangeDegrees : 360.0;
            if (!session.TryGetOperatingRange(out double current) ||
                Mathf.Abs((float)(current - target)) <= 1f)
            {
                return;
            }

            int hr = session.SetOperatingRange(target);
            Debug.LogWarning($"[TrueForce] operating range was {current:0}deg, restoring {target:0}deg (hr={hr})");
        }

        void TryOpen()
        {
            if (TrueForceNative.TryOpen(settings != null ? settings.SteeringRangeDegrees : 360.0,
                                        out TrueForceNative.Session opened, out string message))
            {
                session = opened;
                IsDrivingForces = true;
                reportedFailure = false;
                reportedStreamFailure = false;
                lastAngleDegrees = adapter != null
                    ? adapter.LastInput.Steer * (settings != null ? settings.SteeringRangeDegrees * 0.5f : 180f)
                    : 0f;
                nextMotionLog = Time.unscaledTime + 2f;
                nextRangeCheck = Time.unscaledTime + 1f;
                Debug.Log($"[TrueForce] open: {message}");
                return;
            }

            if (reportedFailure)
                return;

            reportedFailure = true;
            Debug.LogWarning($"[TrueForce] not available: {message} (retrying every {retryInterval:0}s)");
        }

        void Close()
        {
            if (session == null)
                return;

            session.Close();
            session = null;
            IsDrivingForces = false;
            impactKick = 0f;
            impactNoise = 0f;
            bumpKick = 0f;
            surfaceRumble = 0f;
            rumbleNoise = 0f;
            Debug.Log("[TrueForce] closed");
        }

        void Subscribe()
        {
            if (subscribed || car == null)
                return;

            car.CollisionAction += OnCarCollision;
            subscribed = true;
        }

        void Unsubscribe()
        {
            if (!subscribed)
                return;

            if (car != null)
                car.CollisionAction -= OnCarCollision;

            subscribed = false;
        }

        void FixedUpdate()
        {
            if (Desktop.R196Settings.ReleaseWheel) return;
            PG.Wheel[] wheels = car != null ? car.Wheels : null;
            if (wheels == null)
                return;

            if (bumpBaseline == null || bumpBaseline.Length < wheels.Length)
                bumpBaseline = new float[wheels.Length];

            for (int i = 0; i < wheels.Length; i++)
            {
                PG.Wheel wheel = wheels[i];
                if (wheel == null || !wheel.IsGrounded)
                    continue;

                // Road undulation moves the suspension smoothly; a pothole or kerb shows up as
                // a step on top of that baseline. Subtracting it keeps normal cornering quiet.
                float diff = wheel.SuspensionPosDiff;
                bumpBaseline[i] = Mathf.Lerp(bumpBaseline[i], diff, 0.25f);

                float travel = Mathf.Abs(diff - bumpBaseline[i]);
                if (travel > suspensionJolt)
                    suspensionJolt = travel;

                float bump = Mathf.Clamp01((travel - bumpThreshold) /
                                           Mathf.Max(0.001f, bumpFullTravel - bumpThreshold));
                if (bump <= 0f)
                    continue;

                float side = Vector3.Dot(wheel.transform.position - car.transform.position, car.transform.right);
                float sign = side >= 0f ? -1f : 1f;
                float kick = bump * bumpAmplitude;
                if (Mathf.Abs(bumpKick) < kick)
                    bumpKick = kick * sign;
            }
        }

        void DriveForces(float dt)
        {
            if (car == null || dt <= 0f)
                return;

            float gain = settings != null ? settings.FfbGain : 0.7f;
            float halfRange = settings != null ? settings.SteeringRangeDegrees * 0.5f : 180f;
            float speed01 = Mathf.Clamp01(Mathf.Abs(car.CurrentSpeed) / 20f);

            float steer = adapter != null ? adapter.LastInput.Steer : 0f;
            float angle = steer * halfRange;
            float angularVelocity = Mathf.Clamp((angle - lastAngleDegrees) / dt, -1500f, 1500f);
            lastAngleDegrees = angle;

            float spring = -Mathf.Lerp(springAtRest, springAtSpeed, speed01) * Mathf.Clamp(angle / halfRange, -1f, 1f);
            float damper = -angularVelocity * damperNmPerDegreePerSecond * Mathf.Lerp(damperAtRest, 1f, speed01);

            float aligning = 0f;
            if (adapter != null && car.RB != null)
            {
                float lateral = Vector3.Dot(car.RB.velocity, car.transform.right);
                float slide = Mathf.Clamp(lateral / 6f, -1f, 1f);
                aligning = -steer * aligningTorque * (0.15f + 0.85f * speed01) + slide * slideTorque * speed01;
            }

            impactKick = Mathf.MoveTowards(impactKick, 0f, impactDecay * dt);
            impactNoise = Mathf.MoveTowards(impactNoise, 0f, impactDecay * dt);
            bumpKick = Mathf.MoveTowards(bumpKick, 0f, bumpKickDecay * dt);

            float kf = (spring + damper + aligning) * gain + impactKick + bumpKick + surfaceRumble;
            // NEW R14.43. Soften aligning torque as the front contact patch
            // saturates. Never reverse the combined torque or increase magnitude.
            float rack = Desktop.R169Effects.SteeringLoad(car);
            if (rack < 1f && kf * aligning * gain > 0f)
                kf = Mathf.MoveTowards(kf, 0f, (1f - rack) * Mathf.Min(Mathf.Abs(kf), Mathf.Abs(aligning * gain)));
            if (invertTorque)
                kf = -kf;

            kf = Mathf.Clamp(kf, -maxTorque, maxTorque);
            lastKf = kf;

            int torqueHr = session.SetKinestheticTorque(kf);
            DriveTexture(dt, gain);

            if (torqueHr < 0 && !reportedStreamFailure)
            {
                reportedStreamFailure = true;
                Debug.LogWarning($"[TrueForce] torque call rejected (hr=0x{torqueHr:X8})");
            }
        }

        void DriveTexture(float dt, float gain)
        {
            SurfaceSample sample = SampleSurfaces();
            float grounded = sample.Grounded;
            float speed01 = Mathf.Clamp01(Mathf.Abs(car.CurrentSpeed) / textureFullSpeed);
            float rollover = RolloverFactor();

            float jolt = suspensionJolt;
            suspensionJolt = 0f;
            float bump = Mathf.Clamp01((jolt - bumpThreshold) /
                                       Mathf.Max(0.001f, bumpFullTravel - bumpThreshold));
            bumpEnvelope = Mathf.MoveTowards(bumpEnvelope, 0f, bumpDecay * dt);
            bumpEnvelope = Mathf.Max(bumpEnvelope, bump);

            UpdateRumble(dt, sample.Response, speed01, grounded, gain);

            float amplitude = sample.Response.tfAmplitude *
                              (0.25f + 0.75f * speed01) * grounded * gain;
            amplitude += impactNoise * 1.2f * gain;
            amplitude += rollover * 1.1f * gain;
            amplitude += bumpEnvelope * bumpTextureAmplitude * gain;
            amplitude = Mathf.Min(amplitude, maxTorque);

            float frequency = Mathf.Lerp(sample.Response.tfFrequency, bumpFrequency, bumpEnvelope);
            float noiseAmount = sample.Response.noise;

            int count = Mathf.Clamp(Mathf.CeilToInt(dt * (float)TextureRate), 1,
                                    Mathf.Min(textureBuffer.Length, (int)MaxFrameTextureSamples));

            for (int i = 0; i < count; i++)
            {
                texturePhase += 1f / (float)TextureRate;
                if (texturePhase > 10f)
                    texturePhase -= 10f;

                float tone = Mathf.Sin(texturePhase * frequency * 2f * Mathf.PI);
                textureBuffer[i] = amplitude * ((1f - noiseAmount) * tone + noiseAmount * NextNoise());
            }

            lastSurface = SurfaceLabel(sample.Kind);
            lastLayer = sample.Layer;
            lastGrounded = grounded;
            lastBump = bumpEnvelope;

            int streamHr = session.PushTexture(textureBuffer, count, TextureRate);
            if (streamHr < 0 && !reportedStreamFailure)
            {
                reportedStreamFailure = true;
                Debug.LogWarning($"[TrueForce] texture stream rejected (hr=0x{streamHr:X8})");
            }
        }

        void OnCarCollision(PG.VehicleController vehicle, Collision collision)
        {
            if (Desktop.R196Settings.ReleaseWheel || car == null || collision.contactCount == 0)
                return;

            float approach = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, collision.GetContact(0).normal));
            if (approach < impactMinSpeed)
                return;

            float strength = Mathf.Clamp01(approach / impactFullSpeed);
            bool landing = collision.GetContact(0).normal.y > 0.6f;
            if (landing)
                strength = Mathf.Min(1f, strength * 1.25f);

            Vector3 localContact = car.transform.InverseTransformPoint(collision.GetContact(0).point);
            float kickSign = localContact.x >= 0f ? -1f : 1f;

            impactKick = Mathf.Max(Mathf.Abs(impactKick), strength * impactTorque) * kickSign;
            impactNoise = Mathf.Max(impactNoise, strength);
        }

        // TerrainGroundEntity only knows the authored GroundConfigs (in the race scene just
        // index 3 -> Asphalt); every other layer fell back to Desert, so sand, sand rock and
        // rock all produced the same feedback. The layer name is read directly instead.
        SurfaceSample SampleSurfaces()
        {
            var sample = new SurfaceSample
            {
                Kind = SurfaceKind.Asphalt,
                Grounded = 1f,
                Response = asphaltSurface
            };

            PG.Wheel[] wheels = car != null ? car.Wheels : null;
            if (wheels == null || wheels.Length == 0)
                return sample;

            int groundedCount = 0;
            float tfAmplitude = 0f, tfFrequency = 0f, noise = 0f, rumbleAmplitude = 0f, rumbleFrequency = 0f;

            foreach (PG.Wheel wheel in wheels)
            {
                if (wheel == null || !wheel.IsGrounded)
                    continue;

                groundedCount++;
                SurfaceKind kind = Classify(wheel, out string layer);
                SurfaceResponse response = ResponseOf(kind);

                tfAmplitude += response.tfAmplitude;
                tfFrequency += response.tfFrequency;
                noise += response.noise;
                rumbleAmplitude += response.rumbleAmplitude;
                rumbleFrequency += response.rumbleFrequency;

                if (response.tfAmplitude > sample.Response.tfAmplitude || groundedCount == 1)
                {
                    sample.Kind = kind;
                    sample.Layer = layer;
                }
            }

            sample.Grounded = groundedCount / (float)wheels.Length;
            if (groundedCount == 0)
            {
                sample.Kind = SurfaceKind.Asphalt;
                sample.Response = asphaltSurface;
                return sample;
            }

            float inv = 1f / groundedCount;
            sample.Response = new SurfaceResponse(
                tfAmplitude * inv,
                tfFrequency * inv,
                noise * inv,
                rumbleAmplitude * inv,
                rumbleFrequency * inv);
            return sample;
        }

        SurfaceKind Classify(PG.Wheel wheel, out string layerName)
        {
            layerName = null;

            WheelHit hit = wheel.GetHit;
            PG.IGroundEntity entity = hit.collider != null
                ? PG.GroundDetection.GetGroundEntity(hit.collider.gameObject)
                : null;

            if (entity is PG.TerrainGroundEntity terrain &&
                terrain.TryGetDominantTextureIndex(hit.point, out int textureIndex))
            {
                layerName = terrain.GetDominantLayerName(textureIndex);
                SurfaceKind fromLayer = KindFromLayerName(layerName);
                if (fromLayer != SurfaceKind.Unknown)
                    return fromLayer;
            }

            if (entity != null)
                return KindFromGroundConfig(entity.GetGroundConfig(hit.point));

            return KindFromGroundConfig(wheel.CurrentGroundConfig);
        }

        static SurfaceKind KindFromLayerName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return SurfaceKind.Unknown;

            if (Contains(name, "asphalt")) return SurfaceKind.Asphalt;
            if (Contains(name, "sandrock") || Contains(name, "sand_rock") || Contains(name, "sand rock"))
                return SurfaceKind.SandRock;
            if (Contains(name, "sand")) return SurfaceKind.Sand;
            if (Contains(name, "rock")) return SurfaceKind.Rock;
            if (Contains(name, "gravel") || Contains(name, "stone")) return SurfaceKind.Gravel;
            if (Contains(name, "dirt") || Contains(name, "mud") || Contains(name, "soil")) return SurfaceKind.Dirt;
            if (Contains(name, "grass") || Contains(name, "ground")) return SurfaceKind.Grass;
            return SurfaceKind.Unknown;
        }

        static bool Contains(string text, string token)
        {
            return text.IndexOf(token, System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static SurfaceKind KindFromGroundConfig(PG.GroundConfig config)
        {
            if (config == null)
                return SurfaceKind.Asphalt;

            switch (config.GroundType)
            {
                case PG.GroundType.Sand:
                case PG.GroundType.Desert: return SurfaceKind.Sand;
                case PG.GroundType.Gravel: return SurfaceKind.Gravel;
                case PG.GroundType.Dirt: return SurfaceKind.Dirt;
                case PG.GroundType.Ground: return SurfaceKind.Grass;
                default: return SurfaceKind.Asphalt;
            }
        }

        SurfaceResponse ResponseOf(SurfaceKind kind)
        {
            switch (kind)
            {
                case SurfaceKind.Sand: return sandSurface;
                case SurfaceKind.SandRock: return sandRockSurface;
                case SurfaceKind.Rock: return rockSurface;
                case SurfaceKind.Gravel: return gravelSurface;
                case SurfaceKind.Dirt: return dirtSurface;
                case SurfaceKind.Grass: return grassSurface;
                default: return asphaltSurface;
            }
        }

        string DescribeWheels()
        {
            PG.Wheel[] wheels = car != null ? car.Wheels : null;
            if (wheels == null)
                return "-";

            var builder = new System.Text.StringBuilder(32);
            for (int i = 0; i < wheels.Length; i++)
            {
                if (i > 0)
                    builder.Append(',');

                if (wheels[i] == null || !wheels[i].IsGrounded)
                {
                    builder.Append("air");
                    continue;
                }

                builder.Append(SurfaceLabel(Classify(wheels[i], out _)));
            }

            return builder.ToString();
        }

        static string SurfaceLabel(SurfaceKind kind)
        {
            switch (kind)
            {
                case SurfaceKind.Sand: return "sand";
                case SurfaceKind.SandRock: return "sandRock";
                case SurfaceKind.Rock: return "rock";
                case SurfaceKind.Gravel: return "gravel";
                case SurfaceKind.Dirt: return "dirt";
                case SurfaceKind.Grass: return "grass";
                default: return "asphalt";
            }
        }

        // The kinaesthetic channel is the one that is reliably felt, so the surface also
        // modulates torque with a zero-mean low-frequency rumble; it never biases the
        // spring/damper/aligning torque, it only rides on top of it.
        void UpdateRumble(float dt, SurfaceResponse surface, float speed01, float grounded, float gain)
        {
            rumblePhase += surface.rumbleFrequency * dt;
            if (rumblePhase > 1000f)
                rumblePhase -= 1000f;

            float wave = Mathf.Sin(rumblePhase * 2f * Mathf.PI);
            rumbleNoise = Mathf.Lerp(rumbleNoise, NextNoise(), 1f - Mathf.Exp(-dt * 25f));

            surfaceRumble = (wave * 0.7f + rumbleNoise * 0.3f) *
                            surface.rumbleAmplitude *
                            (0.1f + 0.9f * speed01) * grounded * gain;
        }

        struct SurfaceSample
        {
            public SurfaceResponse Response;
            public SurfaceKind Kind;
            public float Grounded;
            public string Layer;
        }

        enum SurfaceKind
        {
            Asphalt,
            Sand,
            SandRock,
            Rock,
            Gravel,
            Dirt,
            Grass,
            Unknown
        }

        [System.Serializable]
        public struct SurfaceResponse
        {
            [Tooltip("TrueForce vibration amplitude, Nm.")] public float tfAmplitude;
            [Tooltip("TrueForce vibration frequency, Hz.")] public float tfFrequency;
            [Range(0f, 1f)] public float noise;
            [Tooltip("Kinaesthetic rumble amplitude, Nm.")] public float rumbleAmplitude;
            [Tooltip("Kinaesthetic rumble frequency, Hz.")] public float rumbleFrequency;

            public SurfaceResponse(float tfAmplitude, float tfFrequency, float noise,
                                   float rumbleAmplitude, float rumbleFrequency)
            {
                this.tfAmplitude = tfAmplitude;
                this.tfFrequency = tfFrequency;
                this.noise = noise;
                this.rumbleAmplitude = rumbleAmplitude;
                this.rumbleFrequency = rumbleFrequency;
            }
        }

        float RolloverFactor()
        {
            if (car == null)
                return 0f;

            float upright = Vector3.Dot(car.transform.up, Vector3.up);
            return upright >= 0.5f ? 0f : Mathf.Clamp01((0.5f - upright) / 1.5f);
        }

        static float NextNoise()
        {
            noiseState = noiseState * 1664525u + 1013904223u;
            return ((noiseState >> 8) & 0xFFFF) / 32767.5f - 1f;
        }

        static float NormalizeDegrees(float degrees)
        {
            return degrees > 180f ? degrees - 360f : degrees;
        }
    }
}
