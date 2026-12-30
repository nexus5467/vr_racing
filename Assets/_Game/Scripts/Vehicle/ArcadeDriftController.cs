using UnityEngine;
using PG;

namespace VRRacing
{
    /// <summary>
    /// Grip by default. A keyboard handbrake tap can initiate a slide when a turn is requested.
    /// Rigidbody yaw and trajectory remain separate so releasing steer or braking can end the assist.
    /// </summary>
    [DefaultExecutionOrder(1400)]
    [RequireComponent(typeof(CarController))]
    public class ArcadeDriftController : MonoBehaviour
    {
        [Header("平时纯抓地保护（前后平衡防推头 + 高速气动下压力稳贴山体螺旋下坡）")]
        [Range(1.00f, 2.00f)] public float normalFrontSideStiffness = 1.28f;
        [Range(1.00f, 2.00f)] public float normalRearSideStiffness  = 1.68f;
        [Range(0f, 1f)]       public float normalGripTCS            = 1.0f;
        public float aeroDownforceAt250Kmh = 9.5f; // 250 km/h 时向车底施加 ~1G 真实超跑下压力（低速几乎为0，高速牢牢贴紧下坡弯！）
        public float maxAeroDownforceAccel = 13.0f;

        [Header("起漂速度")]
        [Tooltip("键盘短按容错。持续给方向时才短暂补足起漂动作。两项时间设为零即可关闭。")]
        [Range(0f, .16f)] public float keyboardBuffer = .095f;
        [Range(0f, .28f)] public float keyboardKickTime = .225f;
        [Range(8f, 24f)] public float keyboardEntryKmh = 12f;
        [Range(0f, 40f)] public float keyboardYawResponse = 31f;
        public float minDriftSpeedKmh      = 18f;
        public float abortDriftSpeedKmh    = 5f;

        [Header("按住 Space 时的大角度漂移姿态")]
        public float steerTargetSlipDeg    = 50f;   // 按住 Space + 左/右（大斜角紧切 180° U 弯）
        public float neutralTargetSlipDeg  = 32f;   // 按住 Space 但短暂松开左右键（微调舒缓弯弧）
        public float maxSlipAngleDeg       = 60f;   // 防 180° 甩死硬上限
        public float kickSlipGain          = 7.2f;  // 起漂甩尾干脆度
        public float holdSlipGain          = 5.8f;  // 弯中稳角跟随
        public float flipSlipGain          = 11.0f; // 按住 Space 切反方向（S 弯翻漂）响应度
        public float maxBodyYawRateRad     = 3.0f;
        public float bodyYawFollowRate     = 15.0f;

        [Header("180° 城市发卡弯全程不断漂（1.8~2.1s 稳过整弯，绝不半途停住！）")]
        public float steerCornerAccel      = 36.0f; // 强力发卡弯向心加速度（适配 R=12~20m 城市 U 弯）
        public float neutralCornerAccel    = 22.0f;
        public float minTurnRateRad        = 1.25f; // 高速入弯也能立刻紧拐（绝不飞出外墙）
        public float maxTurnRateRad        = 1.95f;
        public float trajFollowGain        = 13.0f;
        public float highSpeedEntryDrag    = 11.5f; // >95 km/h 高速入急弯时顺滑降到合适过弯速度
        public float normalDriftDrag       = 3.2f;  // 正常漂移速度段（64~95 km/h）温和减速
        public float throttleFloorKmh      = 64f;   // 按住 W 时漂移最低保底速度（全程冲劲十足！）
        public float coastFloorKmh         = 52f;   // 就算松开 W / 键盘三键冲突也保底 52 km/h 绝不停住！
        public float floorPushAccel        = 14.0f; // 弯速跌破保底或擦墙掉速时立刻拉回弯速继续漂

        [Header("漂移轮胎特效与前轮自动反打（仅按住 Space 漂移时生效）")]
        [Range(0.18f, 0.65f)] public float driftRearSideStiffness  = 0.26f;
        [Range(0.30f, 0.90f)] public float driftFrontSideStiffness = 0.48f;
        [Range(0.20f, 0.70f)] public float driftRearAsymptoteSlip  = 0.34f;
        [Range(0f, 1f)]       public float driftCountersteerHelp   = 0.82f;

        [Header("松开 Space 瞬间回正与出弯小喷")]
        public float releaseAlignTimeSec   = 0.24f;
        public float miniTurboMinDriftSec  = 0.35f;
        public float miniTurboMinPeakDeg   = 18f;
        public float miniTurboDuration     = 0.58f;
        public float miniTurboAccel        = 9.8f;
        public float miniTurboMaxSpeedKmh  = 240f;

        [Header("实时调试状态（只读）")]
        [SerializeField] bool  isDrifting;
        [SerializeField] int   driftDir;       // -1 = 左漂, +1 = 右漂
        [SerializeField] float currentSlipDeg;
        [SerializeField] float driftDuration;
        [SerializeField] float peakDriftAngle;
        [SerializeField] float miniTurboTimer;

        public bool  IsDrifting => isDrifting;
        public int   DriftDirection => driftDir;
        public float CurrentSlipDeg => currentSlipDeg;
        public bool  IsMiniTurboActive => miniTurboTimer > 0f;

        CarController _car;
        Rigidbody _rb;
        UvcpDriverAdapter _adapter;
        CarVFX _carVfx;
        KeyboardDriverInput _keys;
        DriverInputRouter _router;
        bool _keySlide;
        float _tapWindow, _entrySpeed;
        Wheel[] _rearWheels;
        Wheel[] _frontWheels;

        float   _origHelpDrift;
        float[] _origRearAsymSlip;
        bool    _savedOriginals;

        float   _airborneTimer;
        float   _wallContactTimer;
        internal bool ScoreGrounded=>_wallContactTimer<=0 && _airborneTimer<=0 && isActiveAndEnabled;
        float   _releaseHelpTimer;
        float   _smoothedTargetTurnRate;
        float   _corrTurnRate;
        float   _measuredVelYawRate;
        Vector3 _prevHVelDir;
        bool    _hasPrevVel;

        // NEW R14.28. Bound only after the four player wheel hubs have
        // been verified. Unbound vehicles retain the original controller.
        internal Desktop.R168Drift SlideModel;
        void Awake()
        {
            _keys = GetComponent<KeyboardDriverInput>();
            _router = GetComponent<DriverInputRouter>();
            _car     = GetComponent<CarController>();
            _rb      = GetComponent<Rigidbody>();
            _adapter = GetComponent<UvcpDriverAdapter>();
            _carVfx  = GetComponentInChildren<CarVFX>(true);

            var allWheels = GetComponentsInChildren<Wheel>(true);
            var rears  = new System.Collections.Generic.List<Wheel>();
            var fronts = new System.Collections.Generic.List<Wheel>();
            foreach (var w in allWheels)
            {
                if (w == null) continue;
                if (w.HandBrakeWheel || w.DriveWheel) rears.Add(w);
                else fronts.Add(w);
            }
            _rearWheels  = rears.ToArray();
            _frontWheels = fronts.ToArray();
        }

        void OnCollisionEnter(Collision col) => HandleWallGraze(col);
        void OnCollisionStay(Collision col)  => HandleWallGraze(col);

        void HandleWallGraze(Collision col)
        {
            if (col.contactCount <= 0) return;
            Vector3 n = col.GetContact(0).normal;
            if (Mathf.Abs(n.y) < 0.55f)
            {
                _wallContactTimer = 0.16f;
                if (isDrifting && _rb != null)
                {
                    // 蹭护栏时防 180° 甩翻，同时保留弯中滑移势头不卡死在墙上
                    var av = _rb.angularVelocity;
                    av.y = Mathf.Clamp(av.y, -1.6f, 1.6f);
                    _rb.angularVelocity = av;
                }
            }
        }

        // NEW R14.43. A render frame can contain the entire press while
        // the wheel controller sees only the released state next fixed step.
        // Carry the edge for one physics step, never the steering or brake.
        bool pendingSpace;
        void Update()
        {
            if (isDrifting || !_adapter || !_adapter.enabled || !_keys || !_keys.isActiveAndEnabled ||
                !_router || _router.Mode == DriverInputRouter.SourceMode.Wheel ||
                !_car || !_car.IsPlayerVehicle || !ReferenceEquals(_car.CarControl, _adapter) ||
                Desktop.R148Drive.Starting || Desktop.R195Session.Consumes || Time.timeScale <= 0f)
            {
                pendingSpace = false;
                return;
            }
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if ((_keys.DriftHeld && _adapter.LastInput.Handbrake) ||
                (kb != null && kb[Desktop.R196Settings.Binding(4)].wasPressedThisFrame))
                pendingSpace = true;
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) { pendingSpace = false; _tapWindow = 0f; }
        }

        void FixedUpdate()
        {
            bool tap = pendingSpace;
            pendingSpace = false;
            if (_car == null || _rb == null || _car.CarControl == null || !_car.IsPlayerVehicle)
            {
                _tapWindow = 0f;
                return;
            }

            SaveOriginalsIfNeeded();

            float dt = Time.fixedDeltaTime;
            var ctrl = _car.CarControl;

            bool adapterDrives = _adapter && _adapter.enabled && ReferenceEquals(ctrl, _adapter);
            bool hbRaw = adapterDrives ? _adapter.LastInput.Handbrake : ctrl.HandBrake;
            bool keyboard = adapterDrives && _keys && _keys.isActiveAndEnabled && _router &&
                            _router.Mode != DriverInputRouter.SourceMode.Wheel;
            bool space = keyboard && _keys.DriftHeld && hbRaw;
            float request = keyboard ? _keys.TurnRequest : 0f;
            float steerIn  = ctrl.Horizontal;
            float throttle = ctrl.Acceleration;
            float brakeIn  = ctrl.BrakeReverse;

            Vector3 hVel     = new Vector3(_rb.velocity.x, 0f, _rb.velocity.z);
            float   hSpeed   = hVel.magnitude;
            float   speedKmh = hSpeed * 3.6f;
            Vector3 hVelDir  = hSpeed > 0.5f ? (hVel / hSpeed) : Vector3.zero;
            Vector3 hFwd     = new Vector3(transform.forward.x, 0f, transform.forward.z);
            if (hFwd.sqrMagnitude > 1e-4f) hFwd.Normalize();

            bool  movingForward = hSpeed > 1.2f && Vector3.Dot(hFwd, hVelDir) > -0.15f;
            float slipDeg = (hSpeed > 1.2f) ? Vector3.SignedAngle(hFwd, hVelDir, Vector3.up) : 0f;
            currentSlipDeg = slipDeg;

            // 测量真实水平速度转弯角速度
            if (hSpeed > 1.5f && _hasPrevVel)
            {
                float rawVelYaw = Vector3.SignedAngle(_prevHVelDir, hVelDir, Vector3.up) * Mathf.Deg2Rad / dt;
                rawVelYaw = Mathf.Clamp(rawVelYaw, -4.5f, 4.5f);
                _measuredVelYawRate = Mathf.Lerp(_measuredVelYawRate, rawVelYaw, dt * 16f);
            }
            else
            {
                _measuredVelYawRate = 0f;
            }
            if (hSpeed > 1.5f) { _prevHVelDir = hVelDir; _hasPrevVel = true; }
            else { _hasPrevVel = false; }

            // ★ 绝不允许 UVCP 在行驶/打方向/按油门期间用 3000 N·m 手刹把车刹停在弯里！
            // 仅在近乎静止（<5 km/h）且未按油门和方向键时才把 Space 交给原厂驻车
            if (_adapter != null && _adapter.enabled)
                _adapter.SuppressUvcpHandbrake = isDrifting || speedKmh >= 5f || throttle > 0.1f || Mathf.Abs(steerIn) > 0.08f;

            if (_wallContactTimer > 0f) _wallContactTimer -= dt;

            int groundedRear = 0;
            for (int i = 0; i < _rearWheels.Length; i++)
                if (_rearWheels[i].IsGrounded) groundedRear++;
            bool grounded = groundedRear > 0;
            _airborneTimer = grounded ? 0f : (_airborneTimer + dt);

            // 真实超跑高速气动下压力（v² 比例）：60km/h 仅 ~0.5 m/s² 无感，200~280km/h 牢牢把四轮压在山体下坡螺旋赛道上，杜绝悬空浮起不转弯！
            if (speedKmh > 60f && _airborneTimer < 0.35f)
            {
                float ratio = speedKmh / 250f;
                float df = Mathf.Min(maxAeroDownforceAccel, aeroDownforceAt250Kmh * ratio * ratio);
                _rb.AddForce(-transform.up * df, ForceMode.Acceleration);
            }

            // A short Space press and a steering key need not arrive on the same input frame.
            bool canKick = keyboard && grounded && movingForward && brakeIn < .1f &&
                           speedKmh >= Mathf.Min(keyboardEntryKmh, minDriftSpeedKmh);
            // Sample digital intent before steer-rate filtering. Consume a
            // buffered edge once. A brake, wall or lost contact invalidates it.
            var flight = Desktop.R161Flight.Current;
            bool ready = canKick && !isDrifting && _wallContactTimer <= 0f &&
                         !_car.FlightHold && !_rb.isKinematic && !Desktop.R164Course.Relocated &&
                         (!flight || (!flight.InAir && !flight.LockVehicle));
            if (!ready) _tapWindow = 0f;
            else if (space || tap) _tapWindow = keyboardBuffer;
            else _tapWindow = Mathf.Max(0f, _tapWindow - dt);
            bool keyboardStart = ready && (space || _tapWindow > 0f) && Mathf.Abs(request) > .5f;
            if (keyboardStart) _tapWindow = 0f;
            bool responsive = SlideModel && SlideModel.isActiveAndEnabled;
            if (responsive)
            {
                // The rack still moves after D/A is released. Do not mistake
                // that residual angle, or A+D held together, for a new flick.
                // Existing slides and steering from a physical wheel retain
                // their handbrake. The digital buffer remains available.
                bool slideBrake = hbRaw && (isDrifting || keyboardStart ||
                    !keyboard || !_router.SteeringFromKeys);
                if (SlideModel.Simulate(dt, hSpeed, slipDeg, _measuredVelYawRate, steerIn,
                    throttle, brakeIn, slideBrake, keyboardStart, request, _wallContactTimer > 0f, movingForward))
                {
                    if (!isDrifting) EnterDrift(SlideModel.Direction);
                    driftDir = SlideModel.Direction;
                    if (SlideModel.Active) driftDuration += dt;
                    peakDriftAngle = Mathf.Max(peakDriftAngle, Mathf.Abs(slipDeg));
                    return;
                }
                if (isDrifting)
                {
                    ExitDrift(allowMiniTurbo: SlideModel.RestoreSeconds > 0f &&
                        brakeIn < .1f && _wallContactTimer <= 0f);
                    _releaseHelpTimer = 0f;
                    _car.Steer.HelpDriftIntensity = _origHelpDrift;
                }
            }
            bool finishKick = _keySlide && canKick && driftDuration < keyboardKickTime &&
                              request * driftDir > .5f && _wallContactTimer <= 0f;
            if (isDrifting && ((!hbRaw && !finishKick) || (_keySlide && brakeIn >= .1f)))
                ExitDrift(allowMiniTurbo: brakeIn < .1f && _wallContactTimer <= 0f);

            if (!isDrifting)
            {
                ApplyNormalGripWheelParams();
                _car.Steer.TCS = normalGripTCS;

                if (_releaseHelpTimer > 0f && Mathf.Abs(slipDeg) > 8f && grounded && movingForward)
                {
                    _releaseHelpTimer -= dt;
                    float frac = Mathf.Clamp01(_releaseHelpTimer / Mathf.Max(0.05f, releaseAlignTimeSec));
                    _car.Steer.HelpDriftIntensity = driftCountersteerHelp * frac;

                    float playerTurnBias = steerIn * 0.9f;
                    float pullYaw = _measuredVelYawRate + (slipDeg * Mathf.Deg2Rad * 6.5f) + playerTurnBias;
                    var av = _rb.angularVelocity;
                    av.y = Mathf.Lerp(av.y, Mathf.Clamp(pullYaw, -2.8f, 2.8f), dt * 12f * frac);
                    _rb.angularVelocity = av;
                }
                else
                {
                    _releaseHelpTimer = 0f;
                    _car.Steer.HelpDriftIntensity = _origHelpDrift;
                }

                // 出弯小喷（不干涉任何转向）
                if (miniTurboTimer > 0f)
                {
                    miniTurboTimer -= dt;
                    if (grounded && movingForward && throttle > 0.2f && speedKmh < miniTurboMaxSpeedKmh)
                    {
                        float tNorm = Mathf.Clamp01(miniTurboTimer / miniTurboDuration);
                        _rb.AddForce(hFwd * (miniTurboAccel * Mathf.Pow(tNorm, 0.55f)), ForceMode.Acceleration);
                        EmitMiniTurboVfx();
                    }
                }

                // 车辆着地并向前行驶时才允许入漂
                if (responsive) return;
                if (keyboardStart || (hbRaw && grounded && movingForward && speedKmh >= minDriftSpeedKmh && (!space || brakeIn < .1f)))
                {
                    int initDir = 0;
                    if (keyboardStart)
                        initDir = request > 0f ? 1 : -1;
                    else if (Mathf.Abs(steerIn) > 0.08f)
                        initDir = steerIn < 0f ? -1 : 1;
                    else if (Mathf.Abs(slipDeg) > 6f)
                        initDir = slipDeg > 0f ? -1 : 1;

                    if (initDir != 0)
                    {
                        _keySlide = keyboardStart;
                        _tapWindow = 0f;
                        EnterDrift(initDir);
                    }
                    else
                        return;
                }
                else
                {
                    return;
                }
            }

            // ========== 2. 按住 Space 进行中：全程强劲不断的 180° U 形弯大漂移 ==========
            driftDuration += dt;

            if (speedKmh < abortDriftSpeedKmh || _airborneTimer > 0.45f)
            {
                ExitDrift(allowMiniTurbo: false);
                return;
            }

            // 彻底清空后轮刹车力矩（防止任何来源锁死车轮）
            for (int i = 0; i < _rearWheels.Length; i++)
            {
                _rearWheels[i].SetBrakeTorque(0f);
                if (_rearWheels[i].WheelCollider != null)
                    _rearWheels[i].WheelCollider.brakeTorque = 0f;
            }

            ApplyDriftWheelParams();
            _car.Steer.HelpDriftIntensity = driftCountersteerHelp;
            _car.Steer.TCS = 0f;

            // Steering onset and a faster yaw response are limited to turn-in. Keep the existing yaw cap.
            float entry = _keySlide && canKick && request * driftDir > .5f && _wallContactTimer <= 0f
                ? 1f - Mathf.SmoothStep(0f, 1f, driftDuration / Mathf.Max(.001f, keyboardKickTime))
                : 0f;
            float d         = driftDir;      // -1 左漂, +1 右漂
            float dirSlip   = -slipDeg * d;  // >0 正向漂移角
            float steerInto = Mathf.Lerp(steerIn * d, request * d, entry);   // +1 往弯内打, -1 切反方向
            peakDriftAngle  = Mathf.Max(peakDriftAngle, dirSlip);

            // 按住 Space 直接打反方向：拉回至 12° 内无缝翻转到另一侧漂移（S 弯连漂！）
            if (steerInto < -0.15f && dirSlip < 12f)
            {
                driftDir = -driftDir;
                _corrTurnRate = 0f;
                d = driftDir;
                dirSlip = -slipDeg * d;
                steerInto = steerIn * d;
            }

            // ---------- A) 目标漂移角 & 强劲弯弧（全程维持 1.25~1.95 rad/s，绝不半途不拐！）----------
            float targetSlipDeg;
            float slipGain;
            float rawTargetTurnRate;
            float safeSpeed = Mathf.Max(hSpeed, 8f);

            if (steerInto > 0.08f)
            {
                targetSlipDeg     = Mathf.Lerp(36f, steerTargetSlipDeg, Mathf.Clamp01(steerInto));
                slipGain          = (driftDuration < 0.25f) ? kickSlipGain : holdSlipGain;
                rawTargetTurnRate = Mathf.Clamp(steerCornerAccel / safeSpeed, minTurnRateRad, maxTurnRateRad);
                rawTargetTurnRate *= (0.78f + 0.22f * Mathf.Clamp01(steerInto));
            }
            else if (steerInto < -0.10f)
            {
                targetSlipDeg     = 0f;
                slipGain          = flipSlipGain;
                rawTargetTurnRate = -0.25f * Mathf.Clamp01(-steerInto);
            }
            else
            {
                targetSlipDeg     = neutralTargetSlipDeg;
                slipGain          = holdSlipGain;
                rawTargetTurnRate = Mathf.Clamp(neutralCornerAccel / safeSpeed, 0.70f, 1.25f);
            }

            // 就算轻微擦墙仍保留 70% 转弯力，绝不卡死在弯中不拐！
            float wallFactor = _wallContactTimer > 0f ? 0.70f : 1.0f;
            _smoothedTargetTurnRate = Mathf.Lerp(_smoothedTargetTurnRate, rawTargetTurnRate * wallFactor, dt * 11.5f);

            // ---------- B) 闭环弯弧 + 双重保底弯速（无论按不按 W、无论擦不擦墙都绝不半途停住！）----------
            float actualDirVelYaw = _measuredVelYawRate * d;
            if (grounded && hSpeed > 1.5f)
            {
                float turnErr = _smoothedTargetTurnRate - actualDirVelYaw;
                _corrTurnRate = Mathf.Clamp(_corrTurnRate + turnErr * dt * trajFollowGain, -2.4f, 2.4f);
                Quaternion rot = Quaternion.AngleAxis(_corrTurnRate * d * Mathf.Rad2Deg * dt, Vector3.up);
                Vector3 nextVelDir = (rot * hVelDir).normalized;

                float targetSpeed = hSpeed;
                float floorKmh = (throttle > 0.15f) ? throttleFloorKmh : coastFloorKmh;
                float floorMs = floorKmh / 3.6f;
                // Do not catapult a low-speed keyboard entry to cruising speed.
                if (_keySlide) floorMs = Mathf.Min(floorMs, Mathf.Max(9.4f, _entrySpeed + 1.5f + 3.8f * driftDuration));

                if (brakeIn > 0.1f)
                {
                    targetSpeed = Mathf.Max(0f, hSpeed - brakeIn * 14f * dt);
                }
                else if (hSpeed > floorMs)
                {
                    // 高速（>95 km/h）进急弯时顺滑减速至可轻松咬住 16m U 弯的黄金速度；中速段温和减速
                    float drag = (speedKmh > 95f) ? highSpeedEntryDrag : normalDriftDrag;
                    targetSpeed = Mathf.Max(floorMs, hSpeed - drag * dt);
                }
                else
                {
                    // 低于保底弯速（包括擦墙掉速或松 W）时强劲平滑拉回保底速度，彻底杜绝弯中停住！
                    targetSpeed = Mathf.Min(floorMs, hSpeed + floorPushAccel * dt);
                }

                Vector3 newVel = nextVelDir * targetSpeed;
                newVel.y = _rb.velocity.y;
                _rb.velocity = newVel;
            }

            // ---------- C) 车身偏航精确跟踪大漂移角 ----------
            float slipErrRad = (targetSlipDeg - dirSlip) * Mathf.Deg2Rad;
            float baseCurveYaw = (steerInto < -0.10f) ? actualDirVelYaw : Mathf.Max(0f, actualDirVelYaw);
            float desiredDirYaw = baseCurveYaw + slipErrRad * slipGain;

            if (dirSlip > maxSlipAngleDeg)
                desiredDirYaw = Mathf.Min(desiredDirYaw, baseCurveYaw - (dirSlip - maxSlipAngleDeg) * Mathf.Deg2Rad * 6f);

            desiredDirYaw = Mathf.Clamp(desiredDirYaw, -maxBodyYawRateRad, maxBodyYawRateRad);

            Vector3 angVel = _rb.angularVelocity;
            float currentDirYaw = angVel.y * d;
            float response = bodyYawFollowRate + keyboardYawResponse * entry;
            angVel.y = Mathf.Lerp(currentDirYaw, desiredDirYaw, dt * response) * d;
            _rb.angularVelocity = angVel;
        }

        void SaveOriginalsIfNeeded()
        {
            if (_savedOriginals || _car == null) return;
            _origHelpDrift = _car.Steer.HelpDriftIntensity;
            _origRearAsymSlip = new float[_rearWheels.Length];
            for (int i = 0; i < _rearWheels.Length; i++)
            {
                var wc = _rearWheels[i].WheelCollider;
                _origRearAsymSlip[i] = wc != null ? wc.sidewaysFriction.asymptoteSlip : 0.80f;
            }
            _savedOriginals = true;
        }

        void EnterDrift(int dir)
        {
            _entrySpeed = Vector3.ProjectOnPlane(_rb.velocity,Vector3.up).magnitude;
            isDrifting       = true;
            driftDir         = dir;
            driftDuration    = 0f;
            peakDriftAngle   = 0f;
            miniTurboTimer   = 0f;
            _releaseHelpTimer = 0f;
            _smoothedTargetTurnRate = Mathf.Clamp(Mathf.Abs(_measuredVelYawRate), 0.75f, 1.40f);
            _corrTurnRate    = 0f;
        }

        void ExitDrift(bool allowMiniTurbo)
        {
            bool qualifyMiniTurbo = allowMiniTurbo &&
                                    driftDuration >= miniTurboMinDriftSec &&
                                    peakDriftAngle >= miniTurboMinPeakDeg &&
                                    _car != null && _car.CarControl != null &&
                                    _car.CarControl.Acceleration > 0.25f;

            isDrifting = false;
            _keySlide = false;
            driftDir = 0;
            _smoothedTargetTurnRate = 0f;
            _corrTurnRate = 0f;
            _releaseHelpTimer = releaseAlignTimeSec;

            ApplyNormalGripWheelParams();
            if (_car != null)
                _car.Steer.TCS = normalGripTCS;

            if (qualifyMiniTurbo)
            {
                miniTurboTimer = miniTurboDuration;
                TriggerMiniTurboBurstVfx();
            }
        }

        void ApplyNormalGripWheelParams()
        {
            if (_rearWheels != null)
            {
                for (int i = 0; i < _rearWheels.Length; i++)
                {
                    var w = _rearWheels[i];
                    if (w == null || w.WheelCollider == null) continue;
                    float gStiff = (w.CurrentGroundConfig != null && w.CurrentGroundConfig.WheelStiffness > 0.05f)
                        ? w.CurrentGroundConfig.WheelStiffness : 1f;
                    var sf = w.WheelCollider.sidewaysFriction;
                    sf.stiffness = gStiff * normalRearSideStiffness;
                    if (_savedOriginals && _origRearAsymSlip != null && i < _origRearAsymSlip.Length)
                        sf.asymptoteSlip = _origRearAsymSlip[i];
                    w.WheelCollider.sidewaysFriction = sf;
                }
            }
            if (_frontWheels != null)
            {
                for (int i = 0; i < _frontWheels.Length; i++)
                {
                    var w = _frontWheels[i];
                    if (w == null || w.WheelCollider == null) continue;
                    float gStiff = (w.CurrentGroundConfig != null && w.CurrentGroundConfig.WheelStiffness > 0.05f)
                        ? w.CurrentGroundConfig.WheelStiffness : 1f;
                    var sf = w.WheelCollider.sidewaysFriction;
                    sf.stiffness = gStiff * normalFrontSideStiffness;
                    w.WheelCollider.sidewaysFriction = sf;
                }
            }
        }

        void ApplyDriftWheelParams()
        {
            for (int i = 0; i < _rearWheels.Length; i++)
            {
                var w = _rearWheels[i];
                var wc = w.WheelCollider;
                if (wc == null) continue;
                float gStiff = (w.CurrentGroundConfig != null && w.CurrentGroundConfig.WheelStiffness > 0.05f)
                    ? w.CurrentGroundConfig.WheelStiffness : 1f;
                var sf = wc.sidewaysFriction;
                sf.stiffness     = gStiff * driftRearSideStiffness;
                sf.asymptoteSlip = driftRearAsymptoteSlip;
                wc.sidewaysFriction = sf;
            }
            for (int i = 0; i < _frontWheels.Length; i++)
            {
                var w = _frontWheels[i];
                var wc = w.WheelCollider;
                if (wc == null) continue;
                float gStiff = (w.CurrentGroundConfig != null && w.CurrentGroundConfig.WheelStiffness > 0.05f)
                    ? w.CurrentGroundConfig.WheelStiffness : 1f;
                var sf = wc.sidewaysFriction;
                sf.stiffness = gStiff * driftFrontSideStiffness;
                wc.sidewaysFriction = sf;
            }
        }

        void TriggerMiniTurboBurstVfx()
        {
            if (_carVfx == null) return;
            for (int i = 0; i < _carVfx.BackFireParticles.Count; i++)
                if (_carVfx.BackFireParticles[i] != null) _carVfx.BackFireParticles[i].Emit(2);
        }

        void EmitMiniTurboVfx()
        {
            if (_carVfx == null) return;
            for (int i = 0; i < _carVfx.BoostParticles.Count; i++)
                if (_carVfx.BoostParticles[i] != null) _carVfx.BoostParticles[i].Emit(1);
        }

        void OnDisable()
        {
            pendingSpace = false;
            _tapWindow = 0f;
            _hasPrevVel = false;
            _measuredVelYawRate = 0f;
            if (_adapter != null) _adapter.SuppressUvcpHandbrake = false;
            isDrifting = false;
            _keySlide = false;
            driftDir = 0;
            miniTurboTimer = 0f;
            _releaseHelpTimer = 0f;
            if (_car != null && _savedOriginals) _car.Steer.HelpDriftIntensity = _origHelpDrift;
        }
    }
}
