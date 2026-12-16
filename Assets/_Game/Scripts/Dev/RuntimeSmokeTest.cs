using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace VRRacing
{
    public class RuntimeSmokeTest : MonoBehaviour
    {
        [SerializeField] GameObject playerCar;
        [SerializeField] Camera desktopCamera;
        [SerializeField] float duration = 8f;
        [SerializeField] bool autodrive = true;

        public static bool Requested => Environment.GetCommandLineArgs().Contains("-smoketest");
        static bool CaptureRequested => Environment.GetCommandLineArgs().Contains("-capture");

        IEnumerator Start()
        {
            if (CaptureRequested)
            {
                yield return CaptureViews();
                yield break;
            }

            if (!Requested)
                yield break;

            var car = playerCar != null ? playerCar.GetComponent<PG.CarController>() : null;
            if (car == null)
            {
                Debug.Log("[SmokeTest] player car missing");
                Application.Quit(2);
                yield break;
            }

            Vector3 playerStart = car.transform.position;
            var aiCars = new[] { "AI Car 1", "AI Car 2", "AI Car 3" }
                .Select(GameObject.Find)
                .Where(go => go != null)
                .Select(go => go.transform)
                .ToArray();
            Vector3[] aiStart = aiCars.Select(t => t.position).ToArray();

            if (autodrive)
            {
                var driver = gameObject.AddComponent<SmokeAutodrive>();
                driver.Car = car;
                car.CarControl = driver;
            }

            yield return new WaitForSeconds(duration);

            float playerDistance = Vector3.Distance(playerStart, car.transform.position);
            Debug.Log($"[SmokeTest] player distance={playerDistance:0.0}m speed={car.CurrentSpeed * 3.6f:0.0}km/h " +
                      $"gear={car.CurrentGear} rpm={car.EngineRPM:0} grounded={car.VehicleIsGrounded}");

            bool pass = playerDistance > 8f;

            for (int i = 0; i < aiCars.Length; i++)
            {
                float distance = Vector3.Distance(aiStart[i], aiCars[i].position);
                var aiCar = aiCars[i].GetComponent<PG.CarController>();
                Debug.Log($"[SmokeTest] AI {i + 1} distance={distance:0.0}m speed={aiCar.CurrentSpeed * 3.6f:0.0}km/h " +
                          $"gear={aiCar.CurrentGear}");

                if (distance < 2f)
                    pass = false;
            }

            Debug.Log($"[SmokeTest] result={(pass ? "PASS" : "FAIL")}");
            Application.Quit(pass ? 0 : 1);
        }

        IEnumerator CaptureViews()
        {
            yield return new WaitForSeconds(2f);
            ScreenCapture.CaptureScreenshot(Path.Combine(Directory.GetCurrentDirectory(), "capture_chase.png"));
            yield return new WaitForSeconds(1f);

            var car = playerCar != null ? playerCar.GetComponent<PG.CarController>() : null;
            var chase = desktopCamera != null ? desktopCamera.GetComponent<DesktopChaseCamera>() : null;
            if (chase != null)
                chase.enabled = false;

            if (desktopCamera != null && car != null && car.FirstPersonCameraPos != null)
            {
                Transform seat = car.FirstPersonCameraPos;
                desktopCamera.transform.SetPositionAndRotation(seat.position, seat.rotation);
                yield return new WaitForSeconds(1f);
                ScreenCapture.CaptureScreenshot(Path.Combine(Directory.GetCurrentDirectory(), "capture_cockpit.png"));
            }

            Debug.Log("[SmokeTest] screenshots captured");
            yield return new WaitForSeconds(1f);
            Application.Quit(0);
        }
    }

    public class SmokeAutodrive : MonoBehaviour, PG.ICarControl
    {
        public PG.CarController Car;

        float time;

        public float Acceleration => time < 5f ? 1f : 0f;
        public float BrakeReverse => time > 6.5f ? 1f : 0f;
        public float Horizontal => Mathf.Sin(time * 1.1f) * 0.35f;
        public float Pitch => 0f;
        public bool HandBrake => false;
        public bool Boost => false;

        void Update()
        {
            time += Time.deltaTime;

            if (Car != null)
                Car.CarControl = this;
        }
    }
}
