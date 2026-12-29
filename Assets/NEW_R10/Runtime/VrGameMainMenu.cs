using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR;
using XRDevices = UnityEngine.XR.InputDevices;
using XRUsages = UnityEngine.XR.CommonUsages;

namespace VRRacing.Desktop
{
    // Unified VR + Desktop Main Menu (Tab on Desktop / Left Y or Menu button in VR).
    // Layout follows the user's 2-column racing design:
    //   Left column : Volume & Car Music / Graphics, Weather & VR Comfort / Tutorial & Track Actions
    //   Right column: Competitive (with 3 independent difficulty buttons) / Ghost / Free Roam
    // Includes a standalone VR laser pointer (with head-gaze fallback for wheel users) and a
    // one-time welcome tutorial in the Showroom.
    [DefaultExecutionOrder(2020)]
    public sealed class VrGameMainMenu : MonoBehaviour
    {
        const string TutorialPref = "VRRacing.TutorialSeen";
        const string MasterVolPref = "VRRacing.MasterVolume";
        const string AudioPref = "VRRacing.R09.";
        const string ShowroomScene = "NEW_R147_Showroom";
        static readonly string[] TrackNames = { "HEADLAND", "AFTERGLOW", "SWITCHBACK", "LOW TIDE" };
        static readonly string[] TrackStyles = { "AUTO", "SYNTH", "BREAKS", "AMBIENT" };
        static readonly string[] WeatherNames = { "干地", "微雨", "大雨", "动态", "雨夜" };
        static readonly string[] QualityNames = { "省电", "均衡", "高清" };
        static readonly string[] ComfortNames = { "关闭", "标准", "强效" };
        static readonly string[] DiffNames = { "轻松", "标准", "挑战" };
        static readonly int[] FieldOptions = { 4, 6, 8 };

        static readonly Color32 BgBackdrop = new Color32(4, 11, 20, 212);
        static readonly Color32 BgWindow = new Color32(7, 19, 32, 244);
        static readonly Color32 BgCard = new Color32(12, 29, 46, 240);
        static readonly Color32 BgCardSelected = new Color32(18, 46, 68, 250);
        static readonly Color32 Gold = new Color32(255, 204, 82, 255);
        static readonly Color32 Aqua = new Color32(94, 234, 216, 255);
        static readonly Color32 Green = new Color32(92, 242, 156, 255);
        static readonly Color32 White = new Color32(246, 250, 252, 255);
        static readonly Color32 Muted = new Color32(162, 189, 206, 255);
        static readonly Color32 BarTrack = new Color32(46, 76, 98, 190);
        static readonly Color32 BtnIdle = new Color32(22, 48, 72, 235);
        static readonly Color32 BtnHover = new Color32(38, 86, 120, 250);
        static readonly Color32 BtnActive = new Color32(30, 134, 154, 250);
        static readonly Color32 BtnActiveHover = new Color32(44, 168, 190, 255);
        static readonly Color32 BtnGold = new Color32(188, 132, 34, 245);
        static readonly Color32 BtnGoldHover = new Color32(226, 166, 52, 255);

        public static VrGameMainMenu Current { get; private set; }
        public static bool IsOpen => Current && Current.menuOpen;

        sealed class ButtonEntry
        {
            public RectTransform rect;
            public Image bg;
            public Text label;
            public Func<bool> isActive;
            public Func<bool> isGold;
            public Action onClick;
            public bool tutorialOnly;
        }

        readonly List<ButtonEntry> buttons = new List<ButtonEntry>(40);

        bool inShowroom;
        R147Showroom showroom;
        XrViewDirector view;
        VrCockpitRig rig;
        R09Soundscape radio;
        R160Quality qualityCtrl;

        Canvas menuCanvas, hintCanvas;
        RectTransform menuRoot, menuPanel, tutorialCard, hintRoot;
        Text headerModeLabel, masterVolText, musicVolText, songInfoText, ghostInfoText, tutorialBodyText;
        RectTransform masterVolFill, musicVolFill;
        Image compBorder, ghostBorder, roamBorder;
        Text compBadge, ghostBadge, roamBadge, hintLabel;
        GameObject trackActionsGroup, showroomCtaGroup, roamWarpGroup;
        RectTransform vrCursorDot;

        LineRenderer laser;
        Material ink, laserMat;
        Font font;
        Camera boundCam;
        bool boundStereo;

        bool menuOpen, tutorialOpen;
        bool uiDirty = true;
        bool ownsCursor, savedCursorVisible;
        CursorLockMode savedCursorLock;
        float savedTimeScale = 1f;
        bool pausedTime;
        bool prevVrToggle, prevVrTrigger;
        float masterVolume = 1f;
        float lookupTimer;
        int cachedGhostSlot = -2;
        float cachedGhostTime = -1f;
        string lastHintText;

        public void BindShowroom(R147Showroom hall)
        {
            inShowroom = true;
            showroom = hall;
            InitCommon();
        }

        public void BindTrack(XrViewDirector director, R160Quality quality)
        {
            inShowroom = false;
            view = director;
            qualityCtrl = quality;
            rig = FindObjectOfType<VrCockpitRig>(true);
            InitCommon();
        }

        void InitCommon()
        {
            Current = this;
            masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolPref, 1f));
            AudioListener.volume = masterVolume;
            radio = FindObjectOfType<R09Soundscape>();
            BuildUi();
            BuildLaser();

            if (inShowroom && !R164Race.Isolated && PlayerPrefs.GetInt(TutorialPref, 0) == 0)
            {
                OpenMenu(true);
            }
        }

        void OnEnable() => Current = this;

        void OnDisable()
        {
            CloseMenu(false);
            if (Current == this) Current = null;
        }

        void OnDestroy()
        {
            CloseMenu(false);
            if (menuRoot) Destroy(menuRoot.gameObject);
            if (hintRoot) Destroy(hintRoot.gameObject);
            if (laser) Destroy(laser.gameObject);
            if (ink) Destroy(ink);
            if (laserMat) Destroy(laserMat);
            if (font) Destroy(font);
            if (Current == this) Current = null;
        }

        public void OpenMenu(bool showWelcomeTutorial = false)
        {
            if (menuOpen) return;
            if (inShowroom && showroom && (showroom.Loading || (showroom.Garage && showroom.Garage.Active >= 0)))
                return;
            if (!inShowroom && RaceModeManager.Current && RaceModeManager.Current.FinishOverlayOpen)
                return;

            menuOpen = true;
            tutorialOpen = showWelcomeTutorial;
            cachedGhostSlot = -2;
            uiDirty = true;
            if (tutorialCard) tutorialCard.gameObject.SetActive(tutorialOpen);
            if (menuPanel) menuPanel.gameObject.SetActive(!tutorialOpen);

            if (!IsHeadsetWorn()) TakeCursor();

            if (!inShowroom)
            {
                savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
                Time.timeScale = 0f;
                pausedTime = true;
            }

            RefreshAllLabels();
            uiDirty = false;
        }

        public void CloseMenu(bool markTutorialSeen = true)
        {
            if (markTutorialSeen && tutorialOpen && !R164Race.Isolated)
            {
                PlayerPrefs.SetInt(TutorialPref, 1);
                PlayerPrefs.Save();
            }
            tutorialOpen = false;
            if (!menuOpen) return;
            menuOpen = false;
            if (menuCanvas) menuCanvas.enabled = false;
            if (laser) laser.enabled = false;
            if (vrCursorDot) vrCursorDot.gameObject.SetActive(false);

            ReleaseCursor();

            if (pausedTime)
            {
                Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
                pausedTime = false;
            }
        }

        bool IsXrActive()
        {
            if (inShowroom) return XRSettings.isDeviceActive;
            return view && view.XrActive;
        }

        // Only route interaction exclusively to VR laser when a headset is actually tracked/worn.
        // If OpenXR stays loaded while Quest sits asleep on the desk, Desktop mouse clicks still work!
        bool IsHeadsetWorn()
        {
            return IsXrActive() && R149Visitor.ReadHead(out _, out _);
        }

        Camera ActiveEye()
        {
            if (inShowroom) return showroom ? showroom.Eye : Camera.main;
            return view ? view.ActiveCamera : Camera.main;
        }

        void Update()
        {
            if (!radio && !inShowroom && Time.unscaledTime >= lookupTimer)
            {
                lookupTimer = Time.unscaledTime + 1f;
                radio = FindObjectOfType<R09Soundscape>();
            }

            // Keyboard Tab / Esc toggle
            var k = Keyboard.current;
            bool blockedByGarage = inShowroom && showroom && showroom.Garage && showroom.Garage.Active >= 0;
            bool blockedByFinish = !inShowroom && RaceModeManager.Current && RaceModeManager.Current.FinishOverlayOpen;
            bool blockedByLoad = inShowroom && showroom && showroom.Loading;

            if (k != null && !blockedByGarage && !blockedByFinish && !blockedByLoad)
            {
                if (k.tabKey.wasPressedThisFrame && !k.altKey.isPressed && !k.ctrlKey.isPressed)
                {
                    if (menuOpen) CloseMenu(true);
                    else OpenMenu(false);
                    return;
                }
                if (menuOpen && k.escapeKey.wasPressedThisFrame)
                {
                    CloseMenu(true);
                    return;
                }
            }

            // VR controller toggle: Left Menu button or Left Y button tap
            if (IsXrActive() && !blockedByGarage && !blockedByFinish && !blockedByLoad)
            {
                var left = XRDevices.GetDeviceAtXRNode(XRNode.LeftHand);
                bool menuBtn = left.TryGetFeatureValue(XRUsages.menuButton, out bool mb) && mb;
                bool yBtn = left.TryGetFeatureValue(XRUsages.secondaryButton, out bool yb) && yb;
                bool down = menuBtn || yBtn;
                if (down && !prevVrToggle)
                {
                    if (menuOpen) CloseMenu(true);
                    else OpenMenu(false);
                }
                prevVrToggle = down;
            }
            else
            {
                prevVrToggle = false;
            }
        }

        void LateUpdate()
        {
            var eye = ActiveEye();
            bool xr = IsHeadsetWorn();

            // Subtle corner hint when menu is closed
            if (hintCanvas)
            {
                bool showHint = !menuOpen && !xr && eye &&
                    (!inShowroom || (showroom && !showroom.Loading && (!showroom.Garage || showroom.Garage.Active < 0))) &&
                    (inShowroom || (!R148Drive.Starting && (!RaceModeManager.Current || !RaceModeManager.Current.FinishOverlayOpen)));
                if (hintCanvas.enabled != showHint) hintCanvas.enabled = showHint;
                if (showHint && hintLabel)
                {
                    string h = inShowroom
                        ? $"[Tab] 主菜单（{RaceModeManager.ModeName(RaceModeManager.Mode)} · 音量 · 切歌 · 新手教程）"
                        : $"[Tab] 主菜单（{RaceModeManager.ModeName(RaceModeManager.Mode)} · 切歌 · 设置）";
                    if (h != lastHintText) { lastHintText = h; hintLabel.text = h; }
                }
            }

            if (!menuOpen || !eye || !menuCanvas)
            {
                if (menuCanvas && menuCanvas.enabled) menuCanvas.enabled = false;
                if (laser && laser.enabled) laser.enabled = false;
                return;
            }

            if (boundCam != eye || boundStereo != xr)
            {
                MountMenu(eye, xr);
                uiDirty = true;
            }
            if (!menuCanvas.enabled) menuCanvas.enabled = true;

            if (!xr && (Cursor.lockState != CursorLockMode.None || !Cursor.visible))
                TakeCursor();

            PositionMenu(eye, xr);
            if (uiDirty)
            {
                RefreshAllLabels();
                uiDirty = false;
            }

            if (xr) UpdateVrPointer(eye);
            else UpdateMousePointer();
        }

        void MountMenu(Camera eye, bool xr)
        {
            boundCam = eye;
            boundStereo = xr;
            if (xr)
            {
                menuCanvas.renderMode = RenderMode.WorldSpace;
                menuCanvas.worldCamera = eye;
                menuCanvas.sortingOrder = 60;
                menuRoot.anchorMin = menuRoot.anchorMax = menuRoot.pivot = new Vector2(0.5f, 0.5f);
                menuRoot.sizeDelta = new Vector2(920, 566);
                menuRoot.localScale = Vector3.one * 0.00172f;
            }
            else
            {
                menuCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                menuCanvas.sortingOrder = 60;
                menuRoot.anchorMin = Vector2.zero;
                menuRoot.anchorMax = Vector2.one;
                menuRoot.pivot = new Vector2(0.5f, 0.5f);
                menuRoot.offsetMin = menuRoot.offsetMax = Vector2.zero;
                menuRoot.localScale = Vector3.one;
            }
        }

        void PositionMenu(Camera eye, bool xr)
        {
            if (xr)
            {
                // Anchor comfortably in front of the player's horizontal view direction.
                Transform anchor = (!inShowroom && rig && rig.PlayerTarget) ? rig.PlayerTarget : eye.transform;
                Vector3 fwd = Vector3.ProjectOnPlane(anchor.forward, Vector3.up);
                if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                Quaternion rot = Quaternion.LookRotation(fwd.normalized, Vector3.up);
                Vector3 pos = anchor.position + rot * new Vector3(0f, 0.04f, 1.68f);
                menuRoot.SetPositionAndRotation(pos, rot);
            }
            else
            {
                float s = Mathf.Clamp(Mathf.Min(eye.pixelWidth / 1366f, eye.pixelHeight / 768f), 0.72f, 1.42f);
                if (menuPanel && Mathf.Abs(menuPanel.localScale.x - s) > 0.001f) menuPanel.localScale = Vector3.one * s;
                if (tutorialCard && Mathf.Abs(tutorialCard.localScale.x - s) > 0.001f) tutorialCard.localScale = Vector3.one * s;
            }
        }

        void UpdateMousePointer()
        {
            if (laser && laser.enabled) laser.enabled = false;
            if (vrCursorDot && vrCursorDot.gameObject.activeSelf) vrCursorDot.gameObject.SetActive(false);
            if (Mouse.current == null) return;

            Vector2 pos = Mouse.current.position.ReadValue();
            bool clicked = Mouse.current.leftButton.wasPressedThisFrame;

            for (int i = 0; i < buttons.Count; i++)
            {
                var b = buttons[i];
                if (b.tutorialOnly != tutorialOpen || !b.rect || !b.rect.gameObject.activeInHierarchy) continue;
                bool over = RectTransformUtility.RectangleContainsScreenPoint(b.rect, pos, null);
                ApplyButtonVisual(b, over);
                if (over && clicked)
                {
                    b.onClick?.Invoke();
                    uiDirty = true;
                    return;
                }
            }
        }

        void UpdateVrPointer(Camera eye)
        {
            var right = XRDevices.GetDeviceAtXRNode(XRNode.RightHand);
            Vector3 localHandPos = Vector3.zero;
            Quaternion localHandRot = Quaternion.identity;
            bool hasHand = right.isValid &&
                right.TryGetFeatureValue(XRUsages.isTracked, out bool tracked) && tracked &&
                right.TryGetFeatureValue(XRUsages.devicePosition, out localHandPos) &&
                right.TryGetFeatureValue(XRUsages.deviceRotation, out localHandRot);

            Ray ray;
            if (hasHand)
            {
                // Reconstruct tracking-space -> world-space transform using head pose vs eye transform.
                Transform parent = eye.transform.parent;
                Vector3 worldPos;
                Quaternion worldRot;
                if (!inShowroom && parent)
                {
                    worldPos = parent.TransformPoint(localHandPos);
                    worldRot = parent.rotation * localHandRot;
                }
                else if (R149Visitor.ReadHead(out Vector3 headLocalPos, out Quaternion headLocalRot))
                {
                    Quaternion originRot = eye.transform.rotation * Quaternion.Inverse(headLocalRot);
                    Vector3 originPos = eye.transform.position - originRot * headLocalPos;
                    worldPos = originPos + originRot * localHandPos;
                    worldRot = originRot * localHandRot;
                }
                else
                {
                    worldPos = eye.transform.position + eye.transform.right * 0.22f - eye.transform.up * 0.16f;
                    worldRot = eye.transform.rotation;
                }
                ray = new Ray(worldPos, worldRot * Vector3.forward);
            }
            else
            {
                // Wheel/head-gaze fallback: center of eye vision!
                ray = new Ray(eye.transform.position, eye.transform.forward);
            }

            Plane uiPlane = new Plane(menuRoot.forward, menuRoot.position);
            bool hitPlane = uiPlane.Raycast(ray, out float enter) && enter > 0.1f && enter < 6f;
            Vector3 hitWorld = hitPlane ? ray.GetPoint(enter) : ray.GetPoint(2.2f);

            if (laser)
            {
                laser.enabled = hasHand;
                if (hasHand)
                {
                    laser.SetPosition(0, ray.origin);
                    laser.SetPosition(1, hitWorld);
                }
            }

            // Trigger / A button / Space click
            bool triggerDown = false;
            if (hasHand)
            {
                if (right.TryGetFeatureValue(XRUsages.trigger, out float sq) && sq > 0.65f) triggerDown = true;
                if (right.TryGetFeatureValue(XRUsages.primaryButton, out bool aBtn) && aBtn) triggerDown = true;
            }
            var k = Keyboard.current;
            if (k != null && (k.spaceKey.isPressed || k.enterKey.isPressed)) triggerDown = true;
            bool clicked = triggerDown && !prevVrTrigger;
            prevVrTrigger = triggerDown;

            if (vrCursorDot)
            {
                vrCursorDot.gameObject.SetActive(hitPlane);
                if (hitPlane)
                {
                    Vector3 localPt = menuRoot.InverseTransformPoint(hitWorld);
                    vrCursorDot.anchoredPosition = new Vector2(localPt.x, localPt.y);
                }
            }

            for (int i = 0; i < buttons.Count; i++)
            {
                var b = buttons[i];
                if (b.tutorialOnly != tutorialOpen || !b.rect || !b.rect.gameObject.activeInHierarchy) continue;
                bool over = false;
                if (hitPlane)
                {
                    Vector3 ptInBtn = b.rect.InverseTransformPoint(hitWorld);
                    over = b.rect.rect.Contains(new Vector2(ptInBtn.x, ptInBtn.y));
                }
                ApplyButtonVisual(b, over);
                if (over && clicked)
                {
                    b.onClick?.Invoke();
                    uiDirty = true;
                    return;
                }
            }
        }

        void ApplyButtonVisual(ButtonEntry b, bool hover)
        {
            if (!b.bg) return;
            bool gold = b.isGold != null && b.isGold();
            bool active = b.isActive != null && b.isActive();
            Color32 target = gold ? (hover ? BtnGoldHover : BtnGold)
                : active ? (hover ? BtnActiveHover : BtnActive)
                : (hover ? BtnHover : BtnIdle);
            Color32 cur = b.bg.color;
            if (cur.r != target.r || cur.g != target.g || cur.b != target.b || cur.a != target.a)
                b.bg.color = target;
        }

        void RefreshAllLabels()
        {
            if (!menuPanel) return;

            var mode = RaceModeManager.Mode;
            string diffStr = RaceModeManager.IsCompetitive ? $" · {R164Race.DifficultyName(R164Race.Difficulty)}难度 · {R164Race.FieldSize}车" : "";
            if (headerModeLabel) headerModeLabel.text = $"当前模式：{RaceModeManager.ModeName(mode)}{diffStr}";

            // Volumes
            float musVol = radio ? radio.MusicLevel : Mathf.Clamp01(PlayerPrefs.GetFloat(AudioPref + "music", 0.51f));
            if (masterVolText) masterVolText.text = Mathf.RoundToInt(masterVolume * 100f) + "%";
            if (masterVolFill) masterVolFill.sizeDelta = new Vector2(Mathf.Max(2f, 180f * masterVolume), 8f);
            if (musicVolText) musicVolText.text = Mathf.RoundToInt(musVol * 100f) + "%";
            if (musicVolFill) musicVolFill.sizeDelta = new Vector2(Mathf.Max(2f, 180f * musVol), 8f);

            // Music track info (works in BOTH Showroom & Track!)
            int trk = radio ? radio.TrackIndex : Mathf.Clamp(PlayerPrefs.GetInt(AudioPref + "track", 0), 0, TrackNames.Length - 1);
            bool musOn = radio ? radio.MusicOn : PlayerPrefs.GetInt(AudioPref + "on", 1) != 0;
            if (songInfoText)
            {
                songInfoText.text = musOn
                    ? $"♪ {TrackNames[trk]}   ({TrackStyles[trk]})"
                    : $"♪ {TrackNames[trk]}   (已暂停)";
                songInfoText.color = musOn ? Aqua : Muted;
            }

            // Mode card highlights
            SetModeCardHighlight(compBorder, compBadge, RaceModeManager.IsCompetitive);
            SetModeCardHighlight(ghostBorder, ghostBadge, RaceModeManager.IsGhost);
            SetModeCardHighlight(roamBorder, roamBadge, RaceModeManager.IsFreeRoam);

            // Ghost record info (cached per car slot, zero per-frame disk I/O)
            if (ghostInfoText)
            {
                int slot = ResolveCurrentCarSlot();
                if (slot != cachedGhostSlot)
                {
                    cachedGhostSlot = slot;
                    cachedGhostTime = ReadGhostBestTime(slot);
                }
                float pb = cachedGhostTime;
                ghostInfoText.text = pb > 0f
                    ? $"当前车型已缓存最快影子：{R164RaceHud.Stamp(pb)}"
                    : "当前车型暂无缓存 · 首次完赛将自动建立影子基准";
                ghostInfoText.color = pb > 0f ? Green : Muted;
            }

            // Context-specific action groups
            if (showroomCtaGroup) showroomCtaGroup.SetActive(inShowroom);
            if (trackActionsGroup) trackActionsGroup.SetActive(!inShowroom);
            if (roamWarpGroup) roamWarpGroup.SetActive(!inShowroom && RaceModeManager.IsFreeRoam);

            if (tutorialBodyText)
            {
                tutorialBodyText.text = inShowroom
                    ? "1. 右侧直接点选模式与难度，左侧调好音量与歌单\n" +
                      "2. 关菜单后走近任意展车：E / 右扳机登车，F / 左X 改装\n" +
                      "3. 驾驶中随时按 Tab / 左手Y 唤出本菜单切歌或回展厅"
                    : RaceModeManager.IsFreeRoam
                        ? "休闲漫游模式：直接点下方赛段按钮一键传送看风景"
                        : "驾驶中随时按 Tab / 左手Y 暂停调音量、切歌、改防晕暗角";
            }

            // Update non-hovered button visual state cleanly
            for (int i = 0; i < buttons.Count; i++)
                ApplyButtonVisual(buttons[i], false);
        }

        void SetModeCardHighlight(Image border, Text badge, bool selected)
        {
            if (border) border.color = selected ? BgCardSelected : BgCard;
            if (badge)
            {
                badge.text = selected ? "● 当前已选" : "点击选择";
                badge.color = selected ? Gold : Muted;
            }
        }

        int ResolveCurrentCarSlot()
        {
            if (inShowroom && showroom)
                return showroom.Nearby >= 0 ? showroom.Nearby : (showroom.Selected >= 0 ? showroom.Selected : 0);
            var sw = FindObjectOfType<PlayerVehicleSwitcher>();
            return sw ? sw.CurrentIndex : 0;
        }

        static float ReadGhostBestTime(int slot)
        {
            if (RaceGhostController.Current && RaceGhostController.Current.HasGhost)
                return RaceGhostController.Current.GhostBestTime;
            if (slot < 0 || slot >= 12) return -1f;
            string path = Path.Combine(Application.persistentDataPath, "Ghosts", $"ghost_slot_{slot}.bin");
            if (!File.Exists(path)) return -1f;
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var br = new BinaryReader(fs))
                {
                    if (br.ReadUInt32() != 0x54534847) return -1f;
                    if (br.ReadInt32() != 1) return -1f;
                    br.ReadInt32();
                    return br.ReadSingle();
                }
            }
            catch { return -1f; }
        }

        // --- Setting Actions ---
        void StepMasterVolume(float delta)
        {
            masterVolume = Mathf.Clamp01(Mathf.Round((masterVolume + delta) * 10f) / 10f);
            AudioListener.volume = masterVolume;
            if (!R164Race.Isolated)
            {
                PlayerPrefs.SetFloat(MasterVolPref, masterVolume);
                PlayerPrefs.Save();
            }
        }

        void StepMusicVolume(float delta)
        {
            float cur = radio ? radio.MusicLevel : Mathf.Clamp01(PlayerPrefs.GetFloat(AudioPref + "music", 0.51f));
            float next = Mathf.Clamp01(Mathf.Round((cur + delta) * 10f) / 10f);
            if (radio) radio.SetMusicVolume(next);
            else if (!R164Race.Isolated)
            {
                PlayerPrefs.SetFloat(AudioPref + "music", next);
                PlayerPrefs.Save();
            }
        }

        void StepMusicTrack(int dir)
        {
            if (radio)
            {
                if (dir < 0) radio.PreviousTrack();
                else radio.NextTrack();
            }
            else
            {
                int cur = Mathf.Clamp(PlayerPrefs.GetInt(AudioPref + "track", 0), 0, TrackNames.Length - 1);
                int next = (cur + dir + TrackNames.Length) % TrackNames.Length;
                if (!R164Race.Isolated)
                {
                    PlayerPrefs.SetInt(AudioPref + "track", next);
                    PlayerPrefs.SetInt(AudioPref + "on", 1);
                    PlayerPrefs.Save();
                }
            }
        }

        void ToggleMusicPower()
        {
            if (radio) radio.TogglePower();
            else if (!R164Race.Isolated)
            {
                int on = PlayerPrefs.GetInt(AudioPref + "on", 1) != 0 ? 0 : 1;
                PlayerPrefs.SetInt(AudioPref + "on", on);
                PlayerPrefs.Save();
            }
        }

        void SelectQuality(int tier)
        {
            if (qualityCtrl) qualityCtrl.Set(tier, true);
            else if (!R164Race.Isolated)
            {
                PlayerPrefs.SetInt(R160Quality.Key(IsXrActive()), tier);
                PlayerPrefs.Save();
            }
        }

        int CurrentQuality()
        {
            if (qualityCtrl) return Mathf.Clamp(R160Quality.Tier, 0, 2);
            return Mathf.Clamp(PlayerPrefs.GetInt(R160Quality.Key(IsXrActive()), 1), 0, 2);
        }

        void SelectComfort(int level)
        {
            if (VrTurnComfort.Current) VrTurnComfort.Current.SetMode(level);
            else if (!R164Race.Isolated)
            {
                PlayerPrefs.SetInt("VRRacing.VR.ComfortVignette", Mathf.Clamp(level, 0, 2));
                PlayerPrefs.Save();
            }
        }

        int CurrentComfort()
        {
            return VrTurnComfort.Current
                ? VrTurnComfort.Current.Mode
                : Mathf.Clamp(PlayerPrefs.GetInt("VRRacing.VR.ComfortVignette", 1), 0, 2);
        }

        void SelectWeather(int mode)
        {
            R170Weather.SetMode(mode, true);
        }

        void SelectMode(RaceGameMode mode)
        {
            if (RaceModeManager.Current) RaceModeManager.Current.SetMode(mode, true);
            else
            {
                RaceModeManager.SetModeStatic(mode);
            }
        }

        void SelectCompetitiveDifficulty(int diff)
        {
            SelectMode(RaceGameMode.Competitive);
            R164Race.TrySetDifficulty(diff, true);
        }

        void SelectFieldSize(int size)
        {
            SelectMode(RaceGameMode.Competitive);
            R164Race.TrySetFieldSize(size, true);
        }

        void TakeCursor()
        {
            if (ownsCursor) return;
            savedCursorLock = Cursor.lockState;
            savedCursorVisible = Cursor.visible;
            ownsCursor = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void ReleaseCursor()
        {
            if (!ownsCursor) return;
            ownsCursor = false;
            Cursor.lockState = savedCursorLock;
            Cursor.visible = savedCursorVisible;
        }

        void BuildLaser()
        {
            var go = new GameObject("VrMenuLaser");
            go.transform.SetParent(transform, false);
            laser = go.AddComponent<LineRenderer>();
            laser.positionCount = 2;
            laser.startWidth = 0.005f;
            laser.endWidth = 0.002f;
            laser.useWorldSpace = true;
            var sh = Resources.Load<Shader>("R149Text");
            if (!sh) sh = Shader.Find("Universal Render Pipeline/Unlit");
            laserMat = new Material(sh) { color = Aqua };
            laser.sharedMaterial = laserMat;
            laser.startColor = Aqua;
            laser.endColor = White;
            laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            laser.receiveShadows = false;
            laser.enabled = false;
        }

        void BuildUi()
        {
            ink = new Material(Resources.Load<Shader>("R149Text"));
            font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial" }, 24);

            // --- Subtle top-center corner hint (Desktop) ---
            hintRoot = CreateCenterBox("MainMenuHint", transform, 470, 28);
            hintCanvas = hintRoot.gameObject.AddComponent<Canvas>();
            hintCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hintCanvas.sortingOrder = 28;
            hintRoot.anchorMin = hintRoot.anchorMax = hintRoot.pivot = new Vector2(0.5f, 1f);
            hintRoot.anchoredPosition = new Vector2(0f, -10f);
            var hBg = hintRoot.gameObject.AddComponent<Image>();
            hBg.color = new Color32(6, 19, 32, 185);
            hBg.material = ink;
            hBg.raycastTarget = false;
            hintLabel = CreateLabel("HintLabel", hintRoot, 10, 0, 450, 28, 13, Aqua, TextAnchor.MiddleCenter);

            // --- Main Menu Root ---
            menuRoot = CreateCenterBox("VrGameMainMenu", transform, 920, 566);
            menuCanvas = menuRoot.gameObject.AddComponent<Canvas>();
            menuCanvas.enabled = false;
            var backdrop = menuRoot.gameObject.AddComponent<Image>();
            backdrop.color = BgBackdrop;
            backdrop.material = ink;
            backdrop.raycastTarget = false;

            // --- 1) Main 2-Column Panel (900 x 548) ---
            menuPanel = CreateCenterBox("MainMenuPanel", menuRoot, 900, 548);
            var winBg = menuPanel.gameObject.AddComponent<Image>();
            winBg.color = BgWindow;
            winBg.material = ink;
            winBg.raycastTarget = false;
            CreateBlock("TopGoldAccent", menuPanel, 0, 0, 900, 4, Gold);

            // Header
            CreateLabel("Title", menuPanel, 22, 10, 260, 34, 22, White, TextAnchor.MiddleLeft).text = "VR RACING  /  主菜单";
            headerModeLabel = CreateLabel("HeaderMode", menuPanel, 280, 12, 460, 30, 14, Aqua, TextAnchor.MiddleLeft);
            AddButton("CloseBtn", menuPanel, 774, 11, 106, 32, "关闭  [Tab]", false, null, null, () => CloseMenu(true));
            CreateBlock("HeaderRule", menuPanel, 20, 50, 860, 2, new Color32(72, 118, 144, 145));

            // ==================== LEFT COLUMN: SETTINGS (x=20, w=416) ====================
            // Left Card 1: 音量与车载音乐 (y=62, h=154)
            var cVol = CreateBlock("CardVolume", menuPanel, 20, 62, 416, 154, BgCard);
            CreateBlock("AccentVol", cVol, 0, 0, 4, 154, Aqua);
            CreateLabel("T", cVol, 14, 6, 200, 24, 16, White, TextAnchor.MiddleLeft).text = "音量与车载音乐";

            CreateLabel("L1", cVol, 14, 34, 72, 24, 13, Muted, TextAnchor.MiddleLeft).text = "总音量";
            AddButton("MVolDown", cVol, 92, 33, 30, 26, "-", false, null, null, () => StepMasterVolume(-0.1f));
            CreateBlock("MVolBg", cVol, 128, 42, 180, 8, BarTrack);
            masterVolFill = CreateBlock("MVolFill", cVol, 128, 42, 180, 8, Aqua);
            AddButton("MVolUp", cVol, 314, 33, 30, 26, "+", false, null, null, () => StepMasterVolume(0.1f));
            masterVolText = CreateLabel("MVolPct", cVol, 348, 34, 56, 24, 13, White, TextAnchor.MiddleRight);

            CreateLabel("L2", cVol, 14, 65, 72, 24, 13, Muted, TextAnchor.MiddleLeft).text = "音乐音量";
            AddButton("BgmDown", cVol, 92, 64, 30, 26, "-", false, null, null, () => StepMusicVolume(-0.1f));
            CreateBlock("BgmBg", cVol, 128, 73, 180, 8, BarTrack);
            musicVolFill = CreateBlock("BgmFill", cVol, 128, 73, 100, 8, Gold);
            AddButton("BgmUp", cVol, 314, 64, 30, 26, "+", false, null, null, () => StepMusicVolume(0.1f));
            musicVolText = CreateLabel("BgmPct", cVol, 348, 65, 56, 24, 13, White, TextAnchor.MiddleRight);

            songInfoText = CreateLabel("SongInfo", cVol, 14, 93, 388, 22, 13, Aqua, TextAnchor.MiddleLeft);
            AddButton("SongPrev", cVol, 14, 118, 124, 28, "|<  上一曲", false, null, null, () => StepMusicTrack(-1));
            AddButton("SongPlay", cVol, 146, 118, 124, 28, "播放 / 暂停", false,
                () => radio ? radio.MusicOn : PlayerPrefs.GetInt(AudioPref + "on", 1) != 0, null, ToggleMusicPower);
            AddButton("SongNext", cVol, 278, 118, 124, 28, "下一曲  >|", false, null, null, () => StepMusicTrack(1));

            // Left Card 2: 画面、天气与 VR 防晕 (y=226, h=148)
            var cSet = CreateBlock("CardSettings", menuPanel, 20, 226, 416, 148, BgCard);
            CreateBlock("AccentSet", cSet, 0, 0, 4, 148, Aqua);
            CreateLabel("T", cSet, 14, 6, 240, 24, 16, White, TextAnchor.MiddleLeft).text = "画面、天气与 VR 防晕";

            CreateLabel("LQ", cSet, 14, 36, 76, 26, 13, Muted, TextAnchor.MiddleLeft).text = "清晰度";
            for (int i = 0; i < 3; i++)
            {
                int tier = i;
                AddButton("Q_" + i, cSet, 96 + i * 102, 35, 94, 28, QualityNames[i], false,
                    () => CurrentQuality() == tier, null, () => SelectQuality(tier));
            }

            CreateLabel("LC", cSet, 14, 72, 76, 26, 13, Muted, TextAnchor.MiddleLeft).text = "VR 防晕";
            for (int i = 0; i < 3; i++)
            {
                int lv = i;
                AddButton("C_" + i, cSet, 96 + i * 102, 71, 94, 28, ComfortNames[i], false,
                    () => CurrentComfort() == lv, null, () => SelectComfort(lv));
            }

            CreateLabel("LW", cSet, 14, 108, 76, 26, 13, Muted, TextAnchor.MiddleLeft).text = "赛道天气";
            for (int i = 0; i < 5; i++)
            {
                int wm = i;
                AddButton("W_" + i, cSet, 96 + i * 62, 107, 56, 28, WeatherNames[i], false,
                    () => R170Weather.Mode == wm, null, () => SelectWeather(wm));
            }

            // Left Card 3: 新手教程 / 赛道快捷操作 (y=384, h=148)
            var cTut = CreateBlock("CardTutorial", menuPanel, 20, 384, 416, 148, BgCard);
            CreateBlock("AccentTut", cTut, 0, 0, 4, 148, Gold);
            CreateLabel("T", cTut, 14, 6, 220, 24, 16, White, TextAnchor.MiddleLeft).text = "新手教程与快捷操作";
            AddButton("ShowTutBtn", cTut, 304, 6, 98, 24, "完整引导", false, null, null, () =>
            {
                tutorialOpen = true;
                tutorialCard.gameObject.SetActive(true);
                menuPanel.gameObject.SetActive(false);
            });

            tutorialBodyText = CreateLabel("TutBody", cTut, 14, 34, 388, 66, 12, Muted, TextAnchor.UpperLeft);

            // Track-only action buttons (Restart / Return to Showroom + FreeRoam warps)
            trackActionsGroup = new GameObject("TrackActions", typeof(RectTransform)) { layer = 5 };
            var trRect = (RectTransform)trackActionsGroup.transform;
            trRect.SetParent(cTut, false);
            trRect.anchorMin = trRect.anchorMax = trRect.pivot = Vector2.up;
            trRect.anchoredPosition = new Vector2(0, -68);
            trRect.sizeDelta = new Vector2(416, 76);

            AddButton("TrackRestart", trRect, 14, 42, 188, 28, "重新从起点开跑", false, null, null, () =>
            {
                CloseMenu(true);
                if (RaceModeManager.Current) RaceModeManager.Current.RestartTrack();
                else SceneManager.LoadSceneAsync(R147Showroom.Race, LoadSceneMode.Single);
            });
            AddButton("TrackShowroom", trRect, 214, 42, 188, 28, "返回港湾展厅", false, null, () => true, () =>
            {
                CloseMenu(true);
                if (RaceModeManager.Current) RaceModeManager.Current.ReturnToShowroom();
                else SceneManager.LoadSceneAsync(ShowroomScene, LoadSceneMode.Single);
            });

            roamWarpGroup = new GameObject("RoamWarps", typeof(RectTransform)) { layer = 5 };
            var rwRect = (RectTransform)roamWarpGroup.transform;
            rwRect.SetParent(trRect, false);
            rwRect.anchorMin = rwRect.anchorMax = rwRect.pivot = Vector2.up;
            rwRect.anchoredPosition = Vector2.zero;
            rwRect.sizeDelta = new Vector2(416, 36);
            for (int i = 0; i < 7; i++)
            {
                int stageIdx = i;
                AddButton("RW_" + i, rwRect, 14 + i * 56, 4, 52, 28, R164Race.StageName(i), false, null, null, () =>
                {
                    CloseMenu(true);
                    RaceModeManager.Current?.WarpToStage(stageIdx);
                });
            }

            // ==================== RIGHT COLUMN: GAME MODES (x=454, w=426) ====================
            // Right Card 1: 竞技 + 正下方 3 个独立难度按钮 (y=62, h=190)
            var cComp = CreateBlock("CardComp", menuPanel, 454, 62, 426, 190, BgCard);
            compBorder = cComp.GetComponent<Image>();
            CreateBlock("AccentComp", cComp, 0, 0, 426, 4, Gold);
            // Main clickable top half selects Competitive mode
            AddButton("SelectCompHit", cComp, 10, 10, 406, 84, "", false, () => RaceModeManager.IsCompetitive, null,
                () => SelectMode(RaceGameMode.Competitive));
            CreateLabel("CompTitle", cComp, 22, 16, 220, 34, 24, White, TextAnchor.MiddleLeft).text = "竞技";
            compBadge = CreateLabel("CompBadge", cComp, 260, 18, 144, 26, 13, Gold, TextAnchor.MiddleRight);
            CreateLabel("CompDesc", cComp, 22, 52, 384, 34, 13, Muted, TextAnchor.UpperLeft).text =
                "多车全程缠斗竞速 · 冲线正式名次结算 · 破纪录自动存影子";

            // Field size selector (4/6/8 cars)
            CreateLabel("FieldLbl", cComp, 22, 102, 74, 26, 13, Muted, TextAnchor.MiddleLeft).text = "同场车数";
            for (int i = 0; i < 3; i++)
            {
                int sz = FieldOptions[i];
                AddButton("Fld_" + sz, cComp, 104 + i * 100, 100, 90, 28, sz + " 车", false,
                    () => RaceModeManager.IsCompetitive && R164Race.FieldSize == sz, null, () => SelectFieldSize(sz));
            }

            // Three independent difficulty buttons right beneath 竞技 (as drawn by user!)
            CreateBlock("DiffRule", cComp, 14, 136, 398, 1, new Color32(90, 132, 158, 140));
            for (int i = 0; i < 3; i++)
            {
                int diff = i;
                AddButton("Diff_" + i, cComp, 14 + i * 134, 144, 126, 36, DiffNames[i], false,
                    () => RaceModeManager.IsCompetitive && R164Race.Difficulty == diff,
                    () => RaceModeManager.IsCompetitive && R164Race.Difficulty == diff,
                    () => SelectCompetitiveDifficulty(diff));
            }

            // Right Card 2: 影子对抗 (y=262, h=124)
            var cGhost = CreateBlock("CardGhost", menuPanel, 454, 262, 426, 124, BgCard);
            ghostBorder = cGhost.GetComponent<Image>();
            CreateBlock("AccentGhost", cGhost, 0, 0, 426, 4, Aqua);
            AddButton("SelectGhostHit", cGhost, 10, 10, 406, 104, "", false, () => RaceModeManager.IsGhost, null,
                () => SelectMode(RaceGameMode.Ghost));
            CreateLabel("GhostTitle", cGhost, 22, 16, 220, 34, 24, White, TextAnchor.MiddleLeft).text = "影子对抗";
            ghostBadge = CreateLabel("GhostBadge", cGhost, 260, 18, 144, 26, 13, Gold, TextAnchor.MiddleRight);
            CreateLabel("GhostDesc", cGhost, 22, 52, 384, 24, 13, Muted, TextAnchor.MiddleLeft).text =
                "无 AI 碰撞干扰 · 与自己过去的最快全息影子同场较量";
            ghostInfoText = CreateLabel("GhostInfo", cGhost, 22, 82, 384, 24, 13, Green, TextAnchor.MiddleLeft);

            // Right Card 3: 休闲 (y=396, h=136)
            var cRoam = CreateBlock("CardRoam", menuPanel, 454, 396, 426, 136, BgCard);
            roamBorder = cRoam.GetComponent<Image>();
            CreateBlock("AccentRoam", cRoam, 0, 0, 426, 4, Green);
            AddButton("SelectRoamHit", cRoam, 10, 10, 406, 76, "", false, () => RaceModeManager.IsFreeRoam, null,
                () => SelectMode(RaceGameMode.FreeRoam));
            CreateLabel("RoamTitle", cRoam, 22, 14, 220, 34, 24, White, TextAnchor.MiddleLeft).text = "休闲";
            roamBadge = CreateLabel("RoamBadge", cRoam, 260, 16, 144, 26, 13, Gold, TextAnchor.MiddleRight);
            CreateLabel("RoamDesc", cRoam, 22, 50, 384, 28, 13, Muted, TextAnchor.MiddleLeft).text =
                "无竞技无对抗 · 想停就停看银河海底 · 随时一键传送赛段";

            // Showroom quick-launch CTA inside bottom of Right Card 3
            showroomCtaGroup = new GameObject("ShowroomCta", typeof(RectTransform)) { layer = 5 };
            var scRect = (RectTransform)showroomCtaGroup.transform;
            scRect.SetParent(cRoam, false);
            scRect.anchorMin = scRect.anchorMax = scRect.pivot = Vector2.up;
            scRect.anchoredPosition = new Vector2(0, -90);
            scRect.sizeDelta = new Vector2(426, 40);
            AddButton("ShowroomBrowseBtn", scRect, 14, 2, 192, 34, "确定 · 继续逛展厅", false, null, null, () => CloseMenu(true));
            AddButton("ShowroomLaunchBtn", scRect, 218, 2, 194, 34, "立即驾驶出发 ▶", false, null, () => true, () =>
            {
                CloseMenu(true);
                showroom?.QuickBoardFromMenu();
            });

            // --- 2) First-time Welcome Tutorial Card (640 x 380) ---
            tutorialCard = CreateCenterBox("TutorialWelcomeCard", menuRoot, 640, 380);
            var tBg = tutorialCard.gameObject.AddComponent<Image>();
            tBg.color = BgWindow;
            tBg.material = ink;
            tBg.raycastTarget = false;
            CreateBlock("TutTopGold", tutorialCard, 0, 0, 640, 5, Gold);
            CreateLabel("TutH1", tutorialCard, 28, 18, 584, 40, 26, Gold, TextAnchor.MiddleCenter).text = "欢迎来到港湾车展 · 新手指南";
            CreateLabel("TutSub", tutorialCard, 28, 58, 584, 24, 14, Aqua, TextAnchor.MiddleCenter).text =
                "无需死记键盘快捷键，全部设置和模式均可在主菜单里直接点击完成";
            CreateBlock("TutRule", tutorialCard, 28, 90, 584, 2, new Color32(78, 126, 152, 150));
            CreateLabel("TutSteps", tutorialCard, 36, 104, 568, 196, 15, White, TextAnchor.UpperLeft).text =
                "① 展厅选车：走近 12 台展车中的任意一台，按 E（VR 按右扳机/A）登车出发，\n" +
                "   按 F（VR 按左手 X）给爱车换色改装。\n\n" +
                "② 打开主菜单：随时按 Tab（VR 按左手 Y 键或菜单键）弹出主菜单，\n" +
                "   直接用鼠标或 VR 射线选择【竞技（轻松/标准/挑战）】、【影子对抗】或【休闲】，\n" +
                "   并调节音量、切换车载音乐、调整 VR 防晕暗角与天气。\n\n" +
                "③ 赛道体验：右上角实时显示本赛段地图（对手为红点，影子为青点），\n" +
                "   休闲模式下在主菜单可直接一键传送任意赛段看风景！";

            AddButton("TutOpenMenu", tutorialCard, 72, 314, 236, 42, "打开主菜单选模式", true, null, () => true, () =>
            {
                if (!R164Race.Isolated) { PlayerPrefs.SetInt(TutorialPref, 1); PlayerPrefs.Save(); }
                tutorialOpen = false;
                tutorialCard.gameObject.SetActive(false);
                menuPanel.gameObject.SetActive(true);
                RefreshAllLabels();
            });
            AddButton("TutStartHall", tutorialCard, 332, 314, 236, 42, "知道了 · 开始逛展厅", true, null, null, () => CloseMenu(true));
            tutorialCard.gameObject.SetActive(false);

            // VR pointer hit dot
            vrCursorDot = CreateCenterBox("VrPointerDot", menuRoot, 14, 14);
            var dotImg = vrCursorDot.gameObject.AddComponent<Image>();
            dotImg.color = Gold;
            dotImg.material = ink;
            dotImg.raycastTarget = false;
            vrCursorDot.gameObject.SetActive(false);
        }

        void AddButton(string name, Transform parent, float x, float y, float w, float h, string text,
            bool tutorialOnly, Func<bool> isActive, Func<bool> isGold, Action onClick)
        {
            var r = CreateBlock(name, parent, x, y, w, h, BtnIdle);
            Text lbl = null;
            if (!string.IsNullOrEmpty(text))
            {
                lbl = CreateLabel("Lbl", r, 0, 0, w, h, 13, White, TextAnchor.MiddleCenter);
                lbl.text = text;
            }
            buttons.Add(new ButtonEntry
            {
                rect = r,
                bg = r.GetComponent<Image>(),
                label = lbl,
                isActive = isActive,
                isGold = isGold,
                onClick = onClick,
                tutorialOnly = tutorialOnly
            });
        }

        static RectTransform CreateCenterBox(string name, Transform parent, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var r = (RectTransform)go.transform;
            if (parent) r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        RectTransform CreateBlock(string name, Transform parent, float x, float y, float w, float h, Color32 tint)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = Vector2.up;
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            var img = go.AddComponent<Image>();
            img.color = tint;
            img.material = ink;
            img.raycastTarget = false;
            return r;
        }

        Text CreateLabel(string name, Transform parent, float x, float y, float w, float h, int size, Color32 color, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = Vector2.up;
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            var t = go.AddComponent<Text>();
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
    }
}
