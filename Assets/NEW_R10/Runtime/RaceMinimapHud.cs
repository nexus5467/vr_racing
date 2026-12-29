using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace VRRacing.Desktop
{
    // Per-stage track minimap (all rivals as red dots, player as gold marker)
    // paired with an always-accessible in-car music player ([ / ] prev/next, \ play/pause).
    [DefaultExecutionOrder(1860)]
    public sealed class RaceMinimapHud : MonoBehaviour
    {
        const int MapSize = 224;
        const float Pad = 18f;
        const int MaxRivals = 8;

        static readonly Color32 BgCard = new Color32(6, 20, 33, 214);
        static readonly Color32 BgMusic = new Color32(8, 24, 39, 224);
        static readonly Color32 BorderCol = new Color32(78, 134, 162, 165);
        static readonly Color32 TrackRim = new Color32(14, 34, 52, 240);
        static readonly Color32 TrackFill = new Color32(108, 226, 242, 235);
        static readonly Color32 ForkFill = new Color32(150, 198, 255, 220);
        static readonly Color32 StartDotCol = new Color32(92, 238, 152, 255);
        static readonly Color32 EndDotCol = new Color32(255, 196, 86, 255);
        static readonly Color32 RivalRed = new Color32(255, 58, 58, 255);
        static readonly Color32 PlayerGold = new Color32(255, 222, 89, 255);
        static readonly Color32 White = new Color32(244, 249, 251, 255);
        static readonly Color32 Aqua = new Color32(104, 237, 218, 255);
        static readonly Color32 Muted = new Color32(168, 194, 210, 255);
        static readonly Color32 BtnIdle = new Color32(22, 49, 72, 225);
        static readonly Color32 BtnHover = new Color32(42, 92, 128, 245);

        struct StageMap
        {
            public Texture2D tex;
            public float minX, minZ, scale, offX, offZ;
        }

        XrViewDirector view;
        R160Quality detail;
        PlayerVehicleSwitcher switcher;
        R09Soundscape radio;
        VrCockpitRig rig;

        Canvas canvas;
        RectTransform root, mapCard, musicCard, mapArea, playerDot, playerNose, ghostDot, musicProgress;
        RawImage mapImage;
        Text stageLabel, progressLabel, rivalCountLabel, songTitle, songStatus;
        readonly RectTransform[] rivalDots = new RectTransform[MaxRivals];
        readonly Image[] musicBtns = new Image[3];
        readonly Text[] musicBtnLabels = new Text[3];
        readonly StageMap[] stageCache = new StageMap[7];

        Material ink;
        Font font;
        Sprite dotSprite;
        Texture2D dotTex;
        Camera boundCam;
        bool stereo;
        bool visible = true;
        int currentStage = -1;
        float lookupTimer;
        int lastTrack = -2;
        bool lastMusicOn;

        public void Bind(XrViewDirector director, R160Quality owner)
        {
            view = director;
            detail = owner;
            switcher = FindObjectOfType<PlayerVehicleSwitcher>();
            rig = FindObjectOfType<VrCockpitRig>(true);
            radio = FindObjectOfType<R09Soundscape>();
            BuildUi();
        }

        void BuildUi()
        {
            ink = new Material(Resources.Load<Shader>("R149Text"));
            font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial" }, 24);
            dotTex = MakeCircleTexture(24);
            dotSprite = Sprite.Create(dotTex, new Rect(0, 0, dotTex.width, dotTex.height), new Vector2(0.5f, 0.5f), 100f);

            root = CreateBox("RaceMinimapHud", transform, 0, 0, 228, 344);
            canvas = root.gameObject.AddComponent<Canvas>();
            canvas.enabled = false;

            // --- Minimap Card (228 x 252) ---
            mapCard = CreateBlock("MinimapCard", root, 0, 0, 228, 252, BgCard);
            CreateBlock("MapTopAccent", mapCard, 0, 0, 228, 3, Aqua);
            stageLabel = CreateLabel("StageLabel", mapCard, 10, 5, 134, 24, 15, White, TextAnchor.MiddleLeft);
            progressLabel = CreateLabel("ProgressLabel", mapCard, 144, 5, 74, 24, 14, Aqua, TextAnchor.MiddleRight);
            rivalCountLabel = CreateLabel("RivalCount", mapCard, 10, 229, 208, 20, 12, Muted, TextAnchor.MiddleLeft);

            mapArea = CreateBox("MapArea", mapCard, 14, 30, 200, 198);
            CreateBlock("MapFrame", mapCard, 13, 29, 202, 200, BorderCol);
            mapArea.SetAsLastSibling();
            mapImage = mapArea.gameObject.AddComponent<RawImage>();
            mapImage.material = ink;
            mapImage.raycastTarget = false;

            // Rival red dots
            for (int i = 0; i < MaxRivals; i++)
            {
                var rim = CreateDot("Rival_" + i, mapArea, 10f, White, false);
                CreateDot("Core", rim, 7.2f, RivalRed, true);
                rim.gameObject.SetActive(false);
                rivalDots[i] = rim;
            }

            // Ghost cyan dot (for Ghost Time Trial mode)
            ghostDot = CreateDot("GhostDot", mapArea, 11.5f, White, false);
            CreateDot("Core", ghostDot, 8.2f, Aqua, true);
            ghostDot.gameObject.SetActive(false);

            // Player gold dot + heading nose
            playerDot = CreateDot("PlayerDot", mapArea, 13f, White, false);
            CreateDot("Core", playerDot, 9.6f, PlayerGold, true);
            playerNose = CreateBox("Nose", playerDot, 0, 0, 4, 8);
            playerNose.anchorMin = playerNose.anchorMax = new Vector2(0.5f, 0.5f);
            playerNose.pivot = new Vector2(0.5f, 0.0f);
            playerNose.anchoredPosition = new Vector2(0, 3f);
            var noseImg = playerNose.gameObject.AddComponent<Image>();
            noseImg.color = PlayerGold;
            noseImg.material = ink;
            noseImg.raycastTarget = false;

            // --- Car Music Player Card (228 x 84, docked below minimap) ---
            musicCard = CreateBlock("MusicCard", root, 0, 260, 228, 84, BgMusic);
            CreateBlock("MusicAccent", musicCard, 0, 0, 4, 84, PlayerGold);
            songTitle = CreateLabel("SongTitle", musicCard, 12, 5, 142, 22, 14, White, TextAnchor.MiddleLeft);
            songStatus = CreateLabel("SongStatus", musicCard, 152, 5, 68, 22, 11, Aqua, TextAnchor.MiddleRight);

            CreateBlock("MusicTrackBg", musicCard, 12, 31, 204, 4, new Color32(76, 108, 128, 140));
            musicProgress = CreateBlock("MusicTrackFill", musicCard, 12, 31, 1, 4, PlayerGold);

            string[] captions = { "|<", "||", ">|" };
            float[] xs = { 12f, 82f, 152f };
            for (int i = 0; i < 3; i++)
            {
                var btnRect = CreateBlock("MusicBtn_" + i, musicCard, xs[i], 42, 64, 30, BtnIdle);
                musicBtns[i] = btnRect.GetComponent<Image>();
                musicBtnLabels[i] = CreateLabel("Label", btnRect, 0, 0, 64, 30, 13, White, TextAnchor.MiddleCenter);
                musicBtnLabels[i].text = captions[i];
            }
        }

        void Update()
        {
            if (!view) return;
            var k = Keyboard.current;
            if (k != null && Time.timeScale > 0)
            {
                if (k.mKey.wasPressedThisFrame)
                {
                    visible = !visible;
                    if (detail) detail.Notify(visible ? "MAP   /   ON" : "MAP   /   OFF");
                }
                if (radio)
                {
                    if (k.leftBracketKey.wasPressedThisFrame || k.commaKey.wasPressedThisFrame)
                        TriggerPrev();
                    else if (k.rightBracketKey.wasPressedThisFrame || k.periodKey.wasPressedThisFrame)
                        TriggerNext();
                    else if (k.backslashKey.wasPressedThisFrame)
                        TriggerToggle();
                }
            }

            if (!radio && Time.unscaledTime >= lookupTimer)
            {
                lookupTimer = Time.unscaledTime + 1f;
                radio = FindObjectOfType<R09Soundscape>();
            }
            if (!switcher) switcher = FindObjectOfType<PlayerVehicleSwitcher>();
        }

        void TriggerPrev()
        {
            if (!radio) return;
            radio.PreviousTrack();
            if (detail) detail.Notify("♪  " + radio.TrackTitle);
        }

        void TriggerNext()
        {
            if (!radio) return;
            radio.NextTrack();
            if (detail) detail.Notify("♪  " + radio.TrackTitle);
        }

        void TriggerToggle()
        {
            if (!radio) return;
            radio.TogglePower();
            if (detail) detail.Notify(radio.MusicOn ? ("♪  " + radio.TrackTitle) : "♪  PAUSED");
        }

        void LateUpdate()
        {
            if (!view || !canvas) return;
            var eye = view.ActiveCamera;
            var car = switcher ? switcher.CurrentCar : null;
            bool show = visible && eye && car && R164Course.Ready;
            if (!show)
            {
                if (canvas.enabled) canvas.enabled = false;
                return;
            }

            bool xr = view.XrActive;
            if (boundCam != eye || stereo != xr) Mount(eye, xr);
            if (!canvas.enabled) canvas.enabled = true;

            if (xr)
            {
                var seat = rig && rig.PlayerTarget ? rig.PlayerTarget : null;
                var pose = seat ? seat : car.transform;
                Vector3 origin = seat ? seat.position : pose.position + pose.up * 1.15f;
                Quaternion rot = pose.rotation;
                if (R161Flight.Comfort > 0f)
                {
                    Vector3 flat = Vector3.ProjectOnPlane(pose.forward, Vector3.up);
                    if (flat.sqrMagnitude > 0.0001f)
                        rot = Quaternion.Slerp(rot, Quaternion.LookRotation(flat), 0.86f * R161Flight.Comfort);
                }
                // Mount symmetrically on the right side of the cockpit (R164RaceHud sits on the left).
                Vector3 offset = rot * new Vector3(0.62f, 0.24f, 1.66f);
                root.SetPositionAndRotation(origin + offset, Quaternion.LookRotation(offset, rot * Vector3.up));
            }
            else
            {
                float s = Mathf.Clamp(Mathf.Min(eye.pixelWidth / 1536f, eye.pixelHeight / 864f), 0.65f, 1.85f);
                if (Mathf.Abs(root.localScale.x - s) > 0.001f) root.localScale = Vector3.one * s;
                root.anchoredPosition = new Vector2(-18f, -18f);
            }

            UpdateMinimap(car.transform);
            UpdateMusic(xr);
        }

        void Mount(Camera eye, bool xr)
        {
            boundCam = eye;
            stereo = xr;
            if (xr)
            {
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = eye;
                canvas.sortingOrder = 31;
                root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
                root.sizeDelta = new Vector2(228, 344);
                root.localScale = Vector3.one * 0.00142f;
            }
            else
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 31;
                root.anchorMin = root.anchorMax = root.pivot = new Vector2(1f, 1f);
                root.sizeDelta = new Vector2(228, 344);
                root.anchoredPosition = new Vector2(-18f, -18f);
                root.localScale = Vector3.one;
            }
        }

        void UpdateMinimap(Transform playerTransform)
        {
            int stage = Mathf.Clamp(R164Course.PlayerStage, 0, 6);
            if (stage != currentStage)
            {
                currentStage = stage;
                EnsureStageTexture(stage);
                mapImage.texture = stageCache[stage].tex;
                stageLabel.text = R164Race.StageName(stage);
            }

            var map = stageCache[stage];
            if (!map.tex) return;

            float stStart = R164Course.Start(stage);
            float stEnd = R164Course.End(stage);
            float pct = Mathf.Clamp01((R164Course.PlayerMetres - stStart) / Mathf.Max(1f, stEnd - stStart));
            progressLabel.text = Mathf.RoundToInt(pct * 100f) + "%";

            // Player position & heading
            Vector2 pMap = WorldToMap(map, playerTransform.position);
            playerDot.anchoredPosition = pMap;
            Vector3 fwd = playerTransform.forward;
            float angleDeg = -Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            playerDot.localRotation = Quaternion.Euler(0f, 0f, angleDeg);

            // Rival red dots & Ghost cyan dot
            if (RaceModeManager.IsFreeRoam)
            {
                for (int i = 0; i < MaxRivals; i++)
                    if (rivalDots[i].gameObject.activeSelf) rivalDots[i].gameObject.SetActive(false);
                if (ghostDot && ghostDot.gameObject.activeSelf) ghostDot.gameObject.SetActive(false);
                rivalCountLabel.text = "休闲漫游 · Tab / 左手Y 主菜单传送";
            }
            else if (RaceModeManager.IsGhost)
            {
                for (int i = 0; i < MaxRivals; i++)
                    if (rivalDots[i].gameObject.activeSelf) rivalDots[i].gameObject.SetActive(false);
                var ghost = RaceGhostController.Current;
                bool showGhostDot = ghost && ghost.HasGhost && ghost.GhostStage == stage && ghost.GhostWorldPosition.sqrMagnitude > 0.01f;
                if (showGhostDot) ghostDot.anchoredPosition = WorldToMap(map, ghost.GhostWorldPosition);
                if (ghostDot && ghostDot.gameObject.activeSelf != showGhostDot) ghostDot.gameObject.SetActive(showGhostDot);
                rivalCountLabel.text = ghost && ghost.HasGhost
                    ? "青点: 历史最快影子"
                    : "首局基准录制中";
            }
            else
            {
                if (ghostDot && ghostDot.gameObject.activeSelf) ghostDot.gameObject.SetActive(false);
                var rivals = R162Rivals.Current;
                int total = rivals ? Mathf.Min(rivals.Count, MaxRivals) : 0;
                int inStage = 0;
                for (int i = 0; i < MaxRivals; i++)
                {
                    bool showDot = false;
                    if (i < total && rivals.Stage(i) == stage)
                    {
                        Vector3 rp = rivals.WorldPosition(i);
                        if (rp.sqrMagnitude > 0.01f)
                        {
                            rivalDots[i].anchoredPosition = WorldToMap(map, rp);
                            showDot = true;
                            inStage++;
                        }
                    }
                    if (rivalDots[i].gameObject.activeSelf != showDot)
                        rivalDots[i].gameObject.SetActive(showDot);
                }
                rivalCountLabel.text = total > 0
                    ? $"红点: 本赛段对手 {inStage}/{total}"
                    : "红点: 本赛段对手";
            }
        }

        void UpdateMusic(bool xr)
        {
            if (!radio)
            {
                songTitle.text = "♪ 车载音响待机";
                songStatus.text = "";
                musicProgress.sizeDelta = new Vector2(1f, 4f);
                return;
            }

            if (lastTrack != radio.TrackIndex || lastMusicOn != radio.MusicOn)
            {
                lastTrack = radio.TrackIndex;
                lastMusicOn = radio.MusicOn;
                songTitle.text = "♪ " + radio.TrackTitle;
                songTitle.color = radio.MusicOn ? White : Muted;
                songStatus.text = radio.MusicOn ? radio.TrackStyle : "已暂停";
                songStatus.color = radio.MusicOn ? Aqua : Muted;
                musicBtnLabels[1].text = radio.MusicOn ? "||" : ">";
            }

            musicProgress.sizeDelta = new Vector2(Mathf.Max(1f, 204f * radio.Progress), 4f);

            // Desktop mouse clicks on Prev / Play-Pause / Next buttons
            if (!xr && Mouse.current != null && Cursor.lockState != CursorLockMode.Locked)
            {
                Vector2 mousePos = Mouse.current.position.ReadValue();
                bool clicked = Mouse.current.leftButton.wasPressedThisFrame;
                for (int i = 0; i < 3; i++)
                {
                    bool over = RectTransformUtility.RectangleContainsScreenPoint(musicBtns[i].rectTransform, mousePos, null);
                    musicBtns[i].color = over ? BtnHover : BtnIdle;
                    if (over && clicked)
                    {
                        if (i == 0) TriggerPrev();
                        else if (i == 1) TriggerToggle();
                        else TriggerNext();
                    }
                }
            }
            else
            {
                for (int i = 0; i < 3; i++) musicBtns[i].color = BtnIdle;
            }
        }

        void EnsureStageTexture(int stage)
        {
            if (stageCache[stage].tex) return;

            float s0 = R164Course.Start(stage);
            float s1 = R164Course.End(stage);
            int samples = Mathf.Clamp(Mathf.CeilToInt((s1 - s0) / 8f), 80, 720);
            var pts = new Vector2[samples + 1];

            float minX = float.MaxValue, maxX = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;

            for (int i = 0; i <= samples; i++)
            {
                float s = Mathf.Lerp(s0, s1 - 2f, i / (float)samples);
                Vector3 p = R164Course.Point(s);
                pts[i] = new Vector2(p.x, p.z);
                if (p.x < minX) minX = p.x; if (p.x > maxX) maxX = p.x;
                if (p.z < minZ) minZ = p.z; if (p.z > maxZ) maxZ = p.z;
            }

            Vector2[] altPts = null;
            if (stage == 5)
            {
                int altSamples = 220;
                altPts = new Vector2[altSamples + 1];
                for (int i = 0; i <= altSamples; i++)
                {
                    float s = Mathf.Lerp(14676f, 16376f, i / (float)altSamples);
                    Vector3 p = R164Course.AltPoint(s);
                    altPts[i] = new Vector2(p.x, p.z);
                    if (p.x < minX) minX = p.x; if (p.x > maxX) maxX = p.x;
                    if (p.z < minZ) minZ = p.z; if (p.z > maxZ) maxZ = p.z;
                }
            }

            float spanX = Mathf.Max(40f, maxX - minX);
            float spanZ = Mathf.Max(40f, maxZ - minZ);
            float usable = MapSize - Pad * 2f;
            float scale = usable / Mathf.Max(spanX, spanZ);
            float offX = Pad + (usable - spanX * scale) * 0.5f;
            float offZ = Pad + (usable - spanZ * scale) * 0.5f;

            var tex = new Texture2D(MapSize, MapSize, TextureFormat.RGBA32, false)
            {
                name = "MinimapStage_" + stage,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[MapSize * MapSize];
            var bg = new Color32(8, 22, 36, 225);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = bg;

            Func<Vector2, Vector2> toPx = w => new Vector2(offX + (w.x - minX) * scale, offZ + (w.y - minZ) * scale);

            // Outer road casing
            DrawPolyline(pixels, pts, toPx, 3.6f, TrackRim);
            if (altPts != null) DrawPolyline(pixels, altPts, toPx, 3.4f, TrackRim);

            // Inner glowing road ribbon
            DrawPolyline(pixels, pts, toPx, 2.0f, TrackFill);
            if (altPts != null) DrawPolyline(pixels, altPts, toPx, 1.8f, ForkFill);

            // Start & End markers
            StampDisc(pixels, toPx(pts[0]), 4.2f, StartDotCol);
            StampDisc(pixels, toPx(pts[pts.Length - 1]), 4.2f, EndDotCol);

            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            stageCache[stage] = new StageMap
            {
                tex = tex,
                minX = minX,
                minZ = minZ,
                scale = scale,
                offX = offX,
                offZ = offZ
            };
        }

        Vector2 WorldToMap(StageMap map, Vector3 world)
        {
            float px = map.offX + (world.x - map.minX) * map.scale;
            float pz = map.offZ + (world.z - map.minZ) * map.scale;
            float nx = Mathf.Clamp01(px / MapSize);
            float ny = Mathf.Clamp01(pz / MapSize);
            return new Vector2(nx * mapArea.sizeDelta.x, ny * mapArea.sizeDelta.y);
        }

        static void DrawPolyline(Color32[] buf, Vector2[] pts, Func<Vector2, Vector2> toPx, float radius, Color32 col)
        {
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 a = toPx(pts[i]);
                Vector2 b = toPx(pts[i + 1]);
                float dist = Vector2.Distance(a, b);
                int steps = Mathf.Max(1, Mathf.CeilToInt(dist * 1.4f));
                for (int s = 0; s <= steps; s++)
                    StampDisc(buf, Vector2.Lerp(a, b, s / (float)steps), radius, col);
            }
        }

        static void StampDisc(Color32[] buf, Vector2 c, float radius, Color32 col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(c.x - radius - 1));
            int x1 = Mathf.Min(MapSize - 1, Mathf.CeilToInt(c.x + radius + 1));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(c.y - radius - 1));
            int y1 = Mathf.Min(MapSize - 1, Mathf.CeilToInt(c.y + radius + 1));
            float r2 = radius * radius;
            for (int y = y0; y <= y1; y++)
            {
                float dy = y - c.y;
                int row = y * MapSize;
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - c.x;
                    float d2 = dx * dx + dy * dy;
                    if (d2 <= r2) buf[row + x] = col;
                }
            }
        }

        static Texture2D MakeCircleTexture(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            float r = half - 0.8f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(half, half));
                float a = Mathf.Clamp01((r - d) * 1.4f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        static RectTransform CreateBox(string name, Transform parent, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var r = (RectTransform)go.transform;
            if (parent) r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = Vector2.up;
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        RectTransform CreateBlock(string name, Transform parent, float x, float y, float w, float h, Color32 tint)
        {
            var r = CreateBox(name, parent, x, y, w, h);
            var img = r.gameObject.AddComponent<Image>();
            img.color = tint;
            img.material = ink;
            img.raycastTarget = false;
            return r;
        }

        RectTransform CreateDot(string name, Transform parent, float size, Color32 tint, bool centered)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = centered ? new Vector2(0.5f, 0.5f) : Vector2.zero;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = Vector2.zero;
            r.sizeDelta = new Vector2(size, size);
            var img = go.AddComponent<Image>();
            img.sprite = dotSprite;
            img.color = tint;
            img.material = ink;
            img.raycastTarget = false;
            return r;
        }

        Text CreateLabel(string name, Transform parent, float x, float y, float w, float h, int size, Color32 color, TextAnchor align)
        {
            var r = CreateBox(name, parent, x, y, w, h);
            var t = r.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.material = ink;
            t.alignment = align;
            t.raycastTarget = false;
            t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        void OnDestroy()
        {
            for (int i = 0; i < stageCache.Length; i++)
                if (stageCache[i].tex) Destroy(stageCache[i].tex);
            if (dotSprite) Destroy(dotSprite);
            if (dotTex) Destroy(dotTex);
            if (root) Destroy(root.gameObject);
            if (ink) Destroy(ink);
            if (font) Destroy(font);
        }
    }
}
