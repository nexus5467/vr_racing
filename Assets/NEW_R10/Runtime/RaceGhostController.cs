using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // Automatically records valid player runs (Competitive & Ghost modes), caches each
    // car's fastest completed run to disk, and spawns a holographic ghost car in Ghost mode.
    [DefaultExecutionOrder(1940)]
    public sealed class RaceGhostController : MonoBehaviour
    {
        const uint Magic = 0x54534847; // "GHST"
        const int Version = 1;
        const float SampleInterval = 0.10f;
        const int MaxSamples = 24000; // 40 minutes @ 10 Hz

        public static RaceGhostController Current { get; private set; }

        struct Sample
        {
            public float time;
            public Vector3 pos;
            public Quaternion rot;
            public float metres;
        }

        readonly List<Sample> recording = new List<Sample>(2048);
        Sample[] playback;
        int playbackSlot = -1;
        float playbackBestTime = -1f;
        int playbackCursor;
        int deltaCursor;

        PlayerVehicleSwitcher switcher;
        PG.CarController activeCar;
        int activeSlot = -1;
        float nextRecordTime;
        bool wasRecording;

        GameObject ghostRoot;
        Material ghostMat;
        int visualSlot = -1;
        PG.CarController visualSource;

        public bool HasGhost => playback != null && playback.Length >= 2 && playbackBestTime > 0f;
        public float GhostBestTime => HasGhost ? playbackBestTime : -1f;
        public bool GhostVisible => ghostRoot && ghostRoot.activeSelf;
        public Vector3 GhostWorldPosition { get; private set; }
        public int GhostStage { get; private set; }
        public float GhostCourseMetres { get; private set; }
        public bool HasTimeDelta { get; private set; }
        // Negative = player is AHEAD of ghost; Positive = player is BEHIND ghost.
        public float TimeDeltaSeconds { get; private set; }
        public bool JustSavedNewGhost { get; private set; }
        public float PreviousGhostTime { get; private set; } = -1f;

        static string GhostDirectory => Path.Combine(Application.persistentDataPath, "Ghosts");
        static string GhostPath(int slot) => Path.Combine(GhostDirectory, $"ghost_slot_{Mathf.Clamp(slot, 0, 11)}.bin");

        public void Bind()
        {
            Current = this;
            switcher = FindObjectOfType<PlayerVehicleSwitcher>();
            EnsureGhostMaterial();
        }

        void OnEnable() => Current = this;
        void OnDisable()
        {
            if (Current == this) Current = null;
            SetGhostActive(false);
        }

        void OnDestroy()
        {
            DestroyGhostVisual();
            if (ghostMat) Destroy(ghostMat);
            if (Current == this) Current = null;
        }

        void EnsureGhostMaterial()
        {
            if (ghostMat) return;
            var shader = Resources.Load<Shader>("GhostCar");
            if (!shader) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader)
            {
                ghostMat = new Material(shader) { name = "GhostCarHologram" };
                if (ghostMat.HasProperty("_BaseColor"))
                    ghostMat.SetColor("_BaseColor", new Color(0.16f, 0.88f, 1.0f, 0.22f));
                if (ghostMat.HasProperty("_RimColor"))
                    ghostMat.SetColor("_RimColor", new Color(0.56f, 0.98f, 1.0f, 0.92f));
            }
        }

        void LateUpdate()
        {
            if (!switcher) switcher = FindObjectOfType<PlayerVehicleSwitcher>();
            var car = switcher ? switcher.CurrentCar : null;
            int slot = switcher ? switcher.CurrentIndex : -1;

            if (car != activeCar || slot != activeSlot)
            {
                activeCar = car;
                activeSlot = slot;
                LoadGhostForSlot(slot);
                ResetRecording();
                DestroyGhostVisual();
            }

            var race = R164Race.Current;
            if (!race || !car || !R164Course.Ready)
            {
                SetGhostActive(false);
                HasTimeDelta = false;
                return;
            }

            // 1) Record valid runs in both Competitive and Ghost modes so every PB run updates the ghost cache.
            bool shouldRecord = !RaceModeManager.IsFreeRoam && race.Started && !race.Finished && !race.Practising;
            if (shouldRecord)
            {
                if (!wasRecording)
                {
                    ResetRecording();
                    wasRecording = true;
                    RecordSample(0f, car.transform, R164Course.PlayerMetres);
                    nextRecordTime = SampleInterval;
                }
                else if (race.Elapsed >= nextRecordTime && recording.Count < MaxSamples)
                {
                    RecordSample(race.Elapsed, car.transform, R164Course.PlayerMetres);
                    nextRecordTime = race.Elapsed + SampleInterval;
                }
            }
            else if (wasRecording && !race.Started)
            {
                ResetRecording();
            }

            // 2) Playback holographic ghost car only in Ghost mode when a cached run exists.
            bool wantPlayback = RaceModeManager.IsGhost && HasGhost && !R148Drive.Starting;
            if (!wantPlayback)
            {
                SetGhostActive(false);
                HasTimeDelta = false;
                return;
            }

            EnsureGhostVisual(car, slot);
            if (!ghostRoot)
            {
                HasTimeDelta = false;
                return;
            }

            float t = race.Started ? race.Elapsed : 0f;
            Sample pose = EvaluateAtTime(t);
            GhostWorldPosition = pose.pos;
            GhostCourseMetres = pose.metres;
            GhostStage = R164Course.Stage(pose.metres);

            // Hide ghost only when on the opposite side of a portal rift from the player.
            bool sameSide = (pose.metres >= 1224f) == (R164Course.PlayerMetres >= 1224f);
            bool distOk = (pose.pos - car.transform.position).sqrMagnitude < 520f * 520f;
            bool showGhost = sameSide && distOk && (!race.Started || t <= playbackBestTime + 3f);

            if (showGhost)
            {
                ghostRoot.transform.SetPositionAndRotation(pose.pos, pose.rot);
                SetGhostActive(true);
            }
            else
            {
                SetGhostActive(false);
            }

            // 3) Compute real-time time delta (how many seconds ahead/behind our cached ghost at current course distance).
            if (race.Started && !race.Finished && R164Course.PlayerMetres > 12f)
            {
                float ghostTimeAtHere = EvaluateTimeAtMetres(R164Course.PlayerMetres);
                if (ghostTimeAtHere >= 0f)
                {
                    TimeDeltaSeconds = race.Elapsed - ghostTimeAtHere;
                    HasTimeDelta = true;
                }
                else
                {
                    HasTimeDelta = false;
                }
            }
            else if (race.Finished && HasGhost)
            {
                float compareTime = PreviousGhostTime > 0f ? PreviousGhostTime : playbackBestTime;
                TimeDeltaSeconds = race.Elapsed - compareTime;
                HasTimeDelta = true;
            }
            else
            {
                HasTimeDelta = false;
            }
        }

        public void OnRaceFinished(int slot, float finishTime, bool validRun)
        {
            JustSavedNewGhost = false;
            PreviousGhostTime = HasGhost ? playbackBestTime : -1f;

            if (!validRun || slot < 0 || slot >= 12 || finishTime <= 1f || recording.Count < 10)
                return;

            // Append exact finish-line sample.
            if (activeCar)
                RecordSample(finishTime, activeCar.transform, R164Course.Finish);

            bool isNewBest = !HasGhost || finishTime < playbackBestTime;
            if (!isNewBest) return;

            if (SaveGhostToDisk(slot, finishTime, recording))
            {
                JustSavedNewGhost = true;
                playback = recording.ToArray();
                playbackSlot = slot;
                playbackBestTime = finishTime;
                playbackCursor = deltaCursor = 0;
                Debug.Log($"[RaceGhost] Saved new PB ghost for slot {slot}: {finishTime:F2}s ({playback.Length} samples)");
            }
        }

        public void ResetRunFlags()
        {
            JustSavedNewGhost = false;
            PreviousGhostTime = HasGhost ? playbackBestTime : -1f;
            playbackCursor = deltaCursor = 0;
            ResetRecording();
        }

        void ResetRecording()
        {
            recording.Clear();
            wasRecording = false;
            nextRecordTime = 0f;
            playbackCursor = 0;
            deltaCursor = 0;
        }

        void RecordSample(float time, Transform t, float metres)
        {
            recording.Add(new Sample
            {
                time = time,
                pos = t.position,
                rot = t.rotation,
                metres = metres
            });
        }

        Sample EvaluateAtTime(float t)
        {
            int n = playback.Length;
            if (t <= playback[0].time) { playbackCursor = 0; return playback[0]; }
            if (t >= playback[n - 1].time) { playbackCursor = n - 2; return playback[n - 1]; }

            int i = Mathf.Clamp(playbackCursor, 0, n - 2);
            if (playback[i].time > t) i = 0;
            while (i < n - 2 && playback[i + 1].time < t) i++;
            playbackCursor = i;

            Sample a = playback[i];
            Sample b = playback[i + 1];
            float span = Mathf.Max(0.0001f, b.time - a.time);
            float u = Mathf.Clamp01((t - a.time) / span);

            // Never interpolate across a portal teleport jump (>35m step).
            if ((b.pos - a.pos).sqrMagnitude > 35f * 35f)
                return u < 0.5f ? a : b;

            return new Sample
            {
                time = t,
                pos = Vector3.Lerp(a.pos, b.pos, u),
                rot = Quaternion.Slerp(a.rot, b.rot, u),
                metres = Mathf.Lerp(a.metres, b.metres, u)
            };
        }

        float EvaluateTimeAtMetres(float m)
        {
            int n = playback.Length;
            if (n < 2) return -1f;
            if (m <= playback[0].metres) return playback[0].time;
            if (m >= playback[n - 1].metres) return playback[n - 1].time;

            int i = Mathf.Clamp(deltaCursor, 0, n - 2);
            if (playback[i].metres > m) i = 0;
            while (i < n - 2 && playback[i + 1].metres < m) i++;
            deltaCursor = i;

            Sample a = playback[i];
            Sample b = playback[i + 1];
            float span = b.metres - a.metres;
            if (span <= 0.001f) return a.time;
            float u = Mathf.Clamp01((m - a.metres) / span);
            return Mathf.Lerp(a.time, b.time, u);
        }

        void LoadGhostForSlot(int slot)
        {
            if (slot == playbackSlot && playback != null) return;
            playback = null;
            playbackBestTime = -1f;
            playbackSlot = slot;
            playbackCursor = deltaCursor = 0;
            JustSavedNewGhost = false;
            PreviousGhostTime = -1f;

            if (slot < 0 || slot >= 12) return;
            string path = GhostPath(slot);
            if (!File.Exists(path)) return;

            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var br = new BinaryReader(fs))
                {
                    if (br.ReadUInt32() != Magic) return;
                    int ver = br.ReadInt32();
                    if (ver != Version) return;
                    int fileSlot = br.ReadInt32();
                    float best = br.ReadSingle();
                    int count = br.ReadInt32();
                    if (fileSlot != slot || best <= 1f || count < 2 || count > MaxSamples + 16) return;

                    var arr = new Sample[count];
                    for (int i = 0; i < count; i++)
                    {
                        arr[i] = new Sample
                        {
                            time = br.ReadSingle(),
                            pos = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                            rot = new Quaternion(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                            metres = br.ReadSingle()
                        };
                    }
                    playback = arr;
                    playbackBestTime = best;
                    PreviousGhostTime = best;
                    Debug.Log($"[RaceGhost] Loaded PB ghost for slot {slot}: {best:F2}s ({count} samples)");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[RaceGhost] Failed to load ghost: " + ex.Message);
                playback = null;
                playbackBestTime = -1f;
            }
        }

        static bool SaveGhostToDisk(int slot, float totalTime, List<Sample> samples)
        {
            if (R164Race.Isolated) return false;
            try
            {
                Directory.CreateDirectory(GhostDirectory);
                string path = GhostPath(slot);
                string tmp = path + ".tmp";
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var bw = new BinaryWriter(fs))
                {
                    bw.Write(Magic);
                    bw.Write(Version);
                    bw.Write(slot);
                    bw.Write(totalTime);
                    bw.Write(samples.Count);
                    for (int i = 0; i < samples.Count; i++)
                    {
                        Sample s = samples[i];
                        bw.Write(s.time);
                        bw.Write(s.pos.x); bw.Write(s.pos.y); bw.Write(s.pos.z);
                        bw.Write(s.rot.x); bw.Write(s.rot.y); bw.Write(s.rot.z); bw.Write(s.rot.w);
                        bw.Write(s.metres);
                    }
                }
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[RaceGhost] Failed to save ghost: " + ex.Message);
                return false;
            }
        }

        void EnsureGhostVisual(PG.CarController sourceCar, int slot)
        {
            if (ghostRoot && visualSlot == slot && visualSource == sourceCar) return;
            DestroyGhostVisual();
            if (!sourceCar) return;

            EnsureGhostMaterial();
            if (!ghostMat) return;

            ghostRoot = new GameObject("GhostCarVisual");
            ghostRoot.transform.SetParent(transform, false);
            Transform srcRoot = sourceCar.transform;
            Matrix4x4 invRoot = srcRoot.worldToLocalMatrix;

            int builtParts = 0;
            var filters = sourceCar.GetComponentsInChildren<MeshFilter>(false);
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (!mf || !mf.sharedMesh) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (!mr || !mr.enabled) continue;
                // Skip HUD/UI/debug overlays or tiny particle planes attached to the car.
                if (mf.gameObject.layer == 5) continue;
                string n = mf.name;
                if (n.IndexOf("Shadow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Mirror", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("LightBeam", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("R149", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                var part = new GameObject("GhostPart_" + builtParts);
                part.transform.SetParent(ghostRoot.transform, false);
                Matrix4x4 rel = invRoot * mf.transform.localToWorldMatrix;
                part.transform.localPosition = rel.GetColumn(3);
                part.transform.localRotation = rel.rotation;
                part.transform.localScale = rel.lossyScale;

                part.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var gr = part.AddComponent<MeshRenderer>();
                int subCount = Mathf.Max(1, mf.sharedMesh.subMeshCount);
                if (subCount == 1)
                {
                    gr.sharedMaterial = ghostMat;
                }
                else
                {
                    var mats = new Material[subCount];
                    for (int m = 0; m < subCount; m++) mats[m] = ghostMat;
                    gr.sharedMaterials = mats;
                }
                gr.shadowCastingMode = ShadowCastingMode.Off;
                gr.receiveShadows = false;
                gr.lightProbeUsage = LightProbeUsage.Off;
                gr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                builtParts++;
            }

            if (builtParts == 0)
            {
                // Fallback clean aerodynamic silhouette if no mesh filter was ready yet.
                var fallback = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(fallback.GetComponent<Collider>());
                fallback.transform.SetParent(ghostRoot.transform, false);
                fallback.transform.localPosition = new Vector3(0f, 0.72f, 0f);
                fallback.transform.localScale = new Vector3(1.9f, 1.1f, 4.4f);
                var gr = fallback.GetComponent<MeshRenderer>();
                gr.sharedMaterial = ghostMat;
                gr.shadowCastingMode = ShadowCastingMode.Off;
                gr.receiveShadows = false;
            }

            visualSlot = slot;
            visualSource = sourceCar;
            ghostRoot.SetActive(false);
        }

        void SetGhostActive(bool on)
        {
            if (ghostRoot && ghostRoot.activeSelf != on)
                ghostRoot.SetActive(on);
        }

        void DestroyGhostVisual()
        {
            if (ghostRoot) Destroy(ghostRoot);
            ghostRoot = null;
            visualSlot = -1;
            visualSource = null;
        }
    }
}
