using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace VRRacing.EditorTools
{
    public static class SmokeTest
    {
        const string ScenePath = "Assets/Scenes/RaceTest.unity";
        const float RunSeconds = 6f;

        static float startTime;
        static float runStart;
        static int errorCount;
        static bool running;
        static Vector3 playerStart;
        static Vector3[] aiStart;

        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath);
            Application.logMessageReceived += OnLog;

            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
            running = true;
            startTime = -1f;
            runStart = Time.realtimeSinceStartup;
        }

        static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error)
                errorCount++;
        }

        static void Tick()
        {
            if (!running)
                return;

            if (Time.realtimeSinceStartup - runStart > 90f)
            {
                Debug.LogError("[SmokeTest] watchdog timeout");
                running = false;
                EditorApplication.update -= Tick;
                EditorApplication.Exit(1);
                return;
            }

            if (!EditorApplication.isPlaying)
            {
                if (Time.realtimeSinceStartup - runStart > 30f)
                {
                    Debug.LogError("[SmokeTest] play mode did not start");
                    running = false;
                    EditorApplication.update -= Tick;
                    EditorApplication.Exit(1);
                }

                return;
            }

            if (startTime < 0f)
            {
                startTime = Time.realtimeSinceStartup;
                CaptureStarts();
                return;
            }

            if (Time.realtimeSinceStartup - startTime < RunSeconds)
                return;

            Finish();
        }

        static void CaptureStarts()
        {
            var player = GameObject.Find("Player Car");
            playerStart = player != null ? player.transform.position : Vector3.zero;

            var aiCars = new[]
            {
                GameObject.Find("AI Car 1"),
                GameObject.Find("AI Car 2"),
                GameObject.Find("AI Car 3")
            };

            aiStart = new Vector3[aiCars.Length];
            for (int i = 0; i < aiCars.Length; i++)
                aiStart[i] = aiCars[i] != null ? aiCars[i].transform.position : Vector3.zero;
        }

        static void Finish()
        {
            running = false;
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;

            var player = GameObject.Find("Player Car");
            bool pass = errorCount == 0;

            if (player != null)
            {
                var controller = player.GetComponent<PG.CarController>();
                var telemetry = player.GetComponent<VehicleTelemetry>();
                var substeps = player.GetComponent<VehicleSubstepTuner>();
                Vector3 moved = player.transform.position - playerStart;

                Debug.Log($"[SmokeTest] player: pos={player.transform.position}, moved={moved.magnitude:0.00}m, " +
                          $"speed={controller.CurrentSpeed:0.00} m/s, gear={controller.CurrentGear}, " +
                          $"rpm={controller.EngineRPM:0}, substeps={substeps.SubstepsBelowThreshold}/{substeps.SubstepsAboveThreshold}");

                if (telemetry != null)
                    Debug.Log($"[SmokeTest] telemetry: speed={telemetry.SpeedKmh:0.0} km/h, slip={telemetry.MaxSlip:0.00}");

                if (controller.CurrentSpeed < 0.01f && moved.magnitude < 0.5f)
                    Debug.Log("[SmokeTest] player car is stationary (no input in batch mode).");
            }
            else
            {
                pass = false;
                Debug.LogError("[SmokeTest] player car not found");
            }

            bool hasAi = GameObject.Find("AI Car 1") != null;
            for (int i = 1; hasAi && i <= 3; i++)
            {
                var car = GameObject.Find($"AI Car {i}");
                if (car == null)
                {
                    pass = false;
                    Debug.LogError($"[SmokeTest] AI Car {i} not found");
                    continue;
                }

                Vector3 moved = car.transform.position - aiStart[i - 1];
                var controller = car.GetComponent<PG.CarController>();

                Debug.Log($"[SmokeTest] AI Car {i}: moved={moved.magnitude:0.0}m, speed={controller.CurrentSpeed:0.00} m/s, " +
                          $"gear={controller.CurrentGear}");

                if (moved.magnitude < 2f)
                    pass = false;
            }

            Debug.Log($"[SmokeTest] errors={errorCount}, result={(pass ? "PASS" : "FAIL")}");

            EditorApplication.Exit(pass ? 0 : 1);
        }
    }
}
