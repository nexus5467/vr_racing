using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;

namespace VRRacing
{
    public class RacingHud : MonoBehaviour
    {
        [SerializeField] VehicleTelemetry telemetry;
        [SerializeField] VehicleSubstepTuner substeps;
        [SerializeField] DriverInputRouter inputRouter;
        [SerializeField] G923DriverInput wheelInput;
        [SerializeField] XrViewDirector viewDirector;

        [Header("HUD objects")]
        [Tooltip("World-space canvas used in VR. Keep it on the layer excluded by the rear-view mirror.")]
        [SerializeField] Canvas worldCanvas;
        [SerializeField] Text worldText;
        [SerializeField] Collider worldSaveCollider;
        [Tooltip("Screen-space canvas used in desktop mode.")]
        [SerializeField] Canvas overlayCanvas;
        [SerializeField] Text overlayText;
        [SerializeField] RectTransform overlaySaveRect;

        [Header("Recording")]
        [SerializeField] float recordInterval = 0.1f;
        [SerializeField] int maxRecordedSamples = 40000;
        [SerializeField] float hudRefreshInterval = 0.066f;

        readonly StringBuilder builder = new StringBuilder(512);
        readonly List<string> records = new List<string>(1024);
        float nextRecord;
        float nextHudRefresh;
        string saveStatus = "LOG: click SAVE or press F8";

        public bool Visible
        {
            get => gameObject.activeSelf;
            set => gameObject.SetActive(value);
        }

        void Awake()
        {
            Rebind();
        }

        /// <summary>
        /// Re-resolves the vehicle components after the HUD is moved under another car.
        /// </summary>
        public void Rebind()
        {
            telemetry = GetComponentInParent<VehicleTelemetry>();
            substeps = GetComponentInParent<VehicleSubstepTuner>();
            inputRouter = GetComponentInParent<DriverInputRouter>();
            wheelInput = GetComponentInParent<G923DriverInput>();
            if (viewDirector == null)
                viewDirector = FindObjectOfType<XrViewDirector>();
        }

        bool diagnostics;
        float nextHeatRefresh;
        string heatRow;
        Desktop.R169Thermal heatOwner;

        // NEW R14.29. One extra line only in the requested diagnostics
        // panel. Build at most four times a second, shared by both eyes.
        void AppendTemperatures()
        {
            if (!diagnostics) return;
            var model = Desktop.R169Thermal.Current;
            if (!model) return;
            if (heatOwner != model || Time.unscaledTime >= nextHeatRefresh)
            {
                heatOwner = model;
                nextHeatRefresh = Time.unscaledTime + .25f;
                int mark = builder.Length;
                builder.Append("TYRE/DISC C");
                for (int i = 0; i < 4; ++i)
                {
                    var p = model.Wheels[i];
                    builder.Append(i == 0 ? " FL" : i == 1 ? " FR" : i == 2 ? " RL" : " RR");
                    builder.Append(Mathf.RoundToInt(p.TyreC)).Append('/').Append(Mathf.RoundToInt(p.DiscC));
                }
                heatRow = builder.ToString(mark, builder.Length - mark);
                builder.Length = mark;
            }
            builder.Append(heatRow).Append('\n');
        }
        void Update()
        {
            if (telemetry == null)
                return;

            // Let the new race panel own the default sight line. Keep F8,
            // recording and the manually requested diagnostic overlay intact.
            if (Keyboard.current != null && Keyboard.current.backquoteKey.wasPressedThisFrame)
                diagnostics = !diagnostics;
            bool show = diagnostics || !Desktop.R164Race.Current;
            bool xrActive = viewDirector != null
                ? viewDirector.XrActive
                : XRSettings.isDeviceActive;

            if (worldCanvas != null && worldCanvas.gameObject.activeSelf != (show && xrActive))
                worldCanvas.gameObject.SetActive(show && xrActive);
            if (overlayCanvas != null && overlayCanvas.gameObject.activeSelf != (show && !xrActive))
                overlayCanvas.gameObject.SetActive(show && !xrActive);

            if (show && Time.unscaledTime >= nextHudRefresh)
            {
                nextHudRefresh = Time.unscaledTime + Mathf.Max(0.016f, hudRefreshInterval);
                UpdateText();
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            HandleSaveInput();

            if (Time.unscaledTime >= nextRecord)
            {
                nextRecord = Time.unscaledTime + recordInterval;
                RecordSample();
            }
#endif
        }

        void UpdateText()
        {
            var sample = telemetry.Sample;
            builder.Clear();

            builder.Append("SPD ").Append(sample.SpeedKmh.ToString("000")).Append(" km/h   GEAR ")
                   .Append(telemetry.GearLabel)
                   .Append("   RPM ").Append(sample.Rpm.ToString("0000")).Append('\n');

            if (wheelInput != null)
            {
                builder.Append("THR raw ").Append(FormatSigned(wheelInput.ThrottleRawValue))
                       .Append(" rest ").Append(FormatSigned(wheelInput.ThrottleRestValue))
                       .Append(" -> ").Append(wheelInput.ThrottleInputValue.ToString("0.00"))
                       .Append("  car ").Append(sample.Throttle.ToString("0.00")).Append('\n');

                builder.Append("BRK raw ").Append(FormatSigned(wheelInput.BrakeRawValue))
                       .Append(" rest ").Append(FormatSigned(wheelInput.BrakeRestValue))
                       .Append(" -> ").Append(wheelInput.BrakeInputValue.ToString("0.00"))
                       .Append("  car ").Append(sample.Brake.ToString("0.00")).Append('\n');

                builder.Append("STR raw ").Append(FormatSigned(wheelInput.SteerRawValue))
                       .Append(" -> ").Append(FormatSigned(wheelInput.SteerInputValue))
                       .Append("   wheel ").Append(sample.SteerAngle.ToString("+00.0;-00.0;00.0")).Append('\n');

                builder.Append("RANGE ").Append(wheelInput.SteeringRangeDegrees.ToString("0"))
                       .Append("   SLIP ").Append(sample.MaxSlip.ToString("0.00")).Append('\n');
            }
            else
            {
                builder.Append("THR ").Append(sample.Throttle.ToString("0.00"))
                       .Append("   BRK ").Append(sample.Brake.ToString("0.00"))
                       .Append("   SLIP ").Append(sample.MaxSlip.ToString("0.00")).Append('\n');
                builder.Append("STEER wheel ").Append(sample.SteerAngle.ToString("+00.0;-00.0;00.0")).Append('\n');
            }

            builder.Append("SRC ").Append(ActiveSourceName());
            builder.Append("   FPS ").Append((1f / Mathf.Max(Time.unscaledDeltaTime, 1e-5f)).ToString("000"));
            if (substeps != null)
            {
                builder.Append("   SUB ").Append(substeps.SubstepsBelowThreshold)
                       .Append('/').Append(substeps.SubstepsAboveThreshold)
                       .Append('@').Append(substeps.SpeedThreshold.ToString("0"));
            }
            builder.Append('\n');

            AppendTemperatures();
            builder.Append(PedalStateText()).Append('\n');
            builder.Append(saveStatus);

            string text = builder.ToString();
            if (worldText != null && (worldCanvas == null || worldCanvas.gameObject.activeSelf))
                worldText.text = text;
            if (overlayText != null && (overlayCanvas == null || overlayCanvas.gameObject.activeSelf))
                overlayText.text = text;
        }

        string ActiveSourceName()
        {
            if (inputRouter == null || string.IsNullOrEmpty(inputRouter.ActiveSourceName))
                return "-";

            string name = inputRouter.ActiveSourceName;
            return name.Length > 26 ? name.Substring(0, 26) : name;
        }

        string PedalStateText()
        {
            if (wheelInput == null)
                return "PEDALS n/a";
            if (!wheelInput.WheelBound)
                return "PEDALS waiting for wheel";
            if (!wheelInput.IsActive)
                return "PEDALS G923 inactive (axes at 0)";

            return $"PEDALS active, rest T{FormatSigned(wheelInput.ThrottleRestValue)} B{FormatSigned(wheelInput.BrakeRestValue)}";
        }

        void HandleSaveInput()
        {
            if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame)
            {
                SaveLog();
                return;
            }

            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
                return;

            Vector2 screenPoint = mouse.position.ReadValue();

            if (overlayCanvas != null && overlayCanvas.gameObject.activeSelf && overlaySaveRect != null &&
                RectTransformUtility.RectangleContainsScreenPoint(overlaySaveRect, screenPoint, null))
            {
                SaveLog();
                return;
            }

            Camera camera = Camera.main;
            if (worldCanvas == null || !worldCanvas.gameObject.activeSelf || camera == null || worldSaveCollider == null)
                return;

            Ray ray = camera.ScreenPointToRay(screenPoint);
            if (Physics.Raycast(ray, out RaycastHit hit, 100f, 1 << worldSaveCollider.gameObject.layer,
                                QueryTriggerInteraction.Ignore) &&
                hit.collider == worldSaveCollider)
            {
                SaveLog();
            }
        }

        void RecordSample()
        {
            if (telemetry == null)
                return;

            if (records.Count >= maxRecordedSamples)
                records.RemoveRange(0, maxRecordedSamples / 4);

            var sample = telemetry.Sample;
            float fps = 1f / Mathf.Max(Time.unscaledDeltaTime, 1e-5f);

            string steerRaw = "-";
            string steerIn = "-";
            string throttleRaw = "-";
            string throttleRest = "-";
            string throttleIn = "-";
            string brakeRaw = "-";
            string brakeRest = "-";
            string brakeIn = "-";

            if (wheelInput != null)
            {
                steerRaw = FormatSigned(wheelInput.SteerRawValue);
                steerIn = FormatSigned(wheelInput.SteerInputValue);
                throttleRaw = FormatSigned(wheelInput.ThrottleRawValue);
                throttleRest = FormatSigned(wheelInput.ThrottleRestValue);
                throttleIn = wheelInput.ThrottleInputValue.ToString("0.000");
                brakeRaw = FormatSigned(wheelInput.BrakeRawValue);
                brakeRest = FormatSigned(wheelInput.BrakeRestValue);
                brakeIn = wheelInput.BrakeInputValue.ToString("0.000");
            }

            string line = string.Format(
                "t={0:000000.00} spd={1:000} gear={2} rpm={3:0000} | steer raw={4} in={5} wheel={6:+00.0;-00.0;00.0} | " +
                "thr raw={7} rest={8} in={9} car={10:0.000} | brk raw={11} rest={12} in={13} car={14:0.000} | " +
                "slip={15:0.00} fps={16:000} src={17} | pos={18:0.0},{19:0.0}",
                Time.unscaledTime, sample.SpeedKmh, telemetry.GearLabel, sample.Rpm,
                steerRaw, steerIn, sample.SteerAngle,
                throttleRaw, throttleRest, throttleIn, sample.Throttle,
                brakeRaw, brakeRest, brakeIn, sample.Brake,
                sample.MaxSlip, fps, ActiveSourceName(),
                telemetry.transform.position.x, telemetry.transform.position.z);

            records.Add(line);
        }

        void SaveLog()
        {
            try
            {
                string directory = Path.Combine(Application.persistentDataPath, "Logs");
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, $"input_{DateTime.Now:yyyyMMdd_HHmmss}.log");

                var lines = new List<string>(records.Count + 16)
                {
                    $"VR Racing input log  {DateTime.Now:yyyy-MM-dd HH:mm:ss}",
                    $"source={ActiveSourceName()}",
                    $"wheel={(wheelInput != null ? wheelInput.BoundProduct : "none")}",
                    $"axes steer={(wheelInput != null ? wheelInput.SteerPath : "-")} " +
                    $"throttle={(wheelInput != null ? wheelInput.ThrottlePath : "-")} " +
                    $"brake={(wheelInput != null ? wheelInput.BrakePath : "-")}",
                    $"pedal rest T{(wheelInput != null ? FormatSigned(wheelInput.ThrottleRestValue) : "-")} " +
                    $"B{(wheelInput != null ? FormatSigned(wheelInput.BrakeRestValue) : "-")} " +
                    $"active={(wheelInput != null && wheelInput.IsActive)}",
                    $"steering range={(wheelInput != null ? wheelInput.SteeringRangeDegrees : 0f):0} " +
                    $"visual lock={(wheelInput != null ? wheelInput.SteeringRangeDegrees * 0.5f : 0f):0}",
                    $"samples={records.Count}",
                    ""
                };

                lines.AddRange(records);
                File.WriteAllLines(path, lines, Encoding.UTF8);

                saveStatus = $"SAVED {records.Count} samples -> {Path.GetFileName(path)}";
                Debug.Log($"[RacingHud] input log saved: {path} ({records.Count} samples)");
            }
            catch (Exception exception)
            {
                saveStatus = "SAVE FAILED: " + exception.GetType().Name;
                Debug.LogError($"[RacingHud] failed to save input log: {exception}");
            }
        }

        static string FormatSigned(float value)
        {
            return value.ToString("+0.000;-0.000;0.000");
        }
    }
}
