using System;
using System.Collections;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace VRRacing.Desktop
{
    public enum RaceGameMode
    {
        Competitive = 0, // 竞技模式（3 难度 + AI 对抗 + 终点结算）
        Ghost = 1,       // 影子对抗（与历史最高纪录全息幽灵车竞速）
        FreeRoam = 2     // 休闲漫游（无 AI、无倒计时、1-7 快速传送赛段）
    }

    // Coordinates the three gameplay modes, Free-Roam quick stage warp, and the
    // formal finish settlement screen (Play Again / Return to Showroom / Continue).
    [DefaultExecutionOrder(1995)]
    public sealed class RaceModeManager : MonoBehaviour
    {
        const string ModePrefKey = "VRRacing.RaceMode";
        const string ShowroomScene = "NEW_R147_Showroom";
        static readonly string[] ModeLabels = { "竞技模式", "影子对抗", "休闲漫游" };
        static readonly float[] WarpStations = { 16f, 1260f, 6930f, 9430f, 10750f, 13360f, 18150f };
        static readonly string[] CarNames =
        {
            "812 GTS", "V8 FASTBACK", "ELECTRIC GT", "HYPERCAR", "POCKET ROCKET", "RALLY HATCH",
            "TARGA", "TRACK DAY", "WIDEBODY", "PG86", "S34", "GMS 4×4"
        };

        static readonly Color32 BgDim = new Color32(4, 12, 22, 224);
        static readonly Color32 BgCard = new Color32(8, 22, 36, 242);
        static readonly Color32 BgFreeBar = new Color32(6, 20, 33, 212);
        static readonly Color32 Gold = new Color32(255, 206, 86, 255);
        static readonly Color32 Silver = new Color32(214, 228, 238, 255);
        static readonly Color32 Bronze = new Color32(236, 158, 96, 255);
        static readonly Color32 Aqua = new Color32(94, 234, 216, 255);
        static readonly Color32 Green = new Color32(92, 242, 156, 255);
        static readonly Color32 RedSoft = new Color32(255, 118, 108, 255);
        static readonly Color32 White = new Color32(246, 250, 252, 255);
        static readonly Color32 Muted = new Color32(168, 194, 210, 255);
        static readonly Color32 BtnPrimary = new Color32(28, 128, 148, 245);
        static readonly Color32 BtnPrimaryHover = new Color32(44, 168, 190, 255);
        static readonly Color32 BtnSecondary = new Color32(24, 52, 76, 235);
        static readonly Color32 BtnSecondaryHover = new Color32(42, 86, 118, 250);

        static RaceGameMode currentMode = RaceGameMode.Competitive;
        public static RaceModeManager Current { get; private set; }
        public static RaceGameMode Mode { get { EnsureModeLoaded(); return currentMode; } private set => currentMode = value; }
        public static bool IsCompetitive => Mode == RaceGameMode.Competitive;
        public static bool IsGhost => Mode == RaceGameMode.Ghost;
        public static bool IsFreeRoam => Mode == RaceGameMode.FreeRoam;
        public static string ModeName(RaceGameMode m) => ModeLabels[Mathf.Clamp((int)m, 0, 2)];

        static bool modeLoaded;
        static void EnsureModeLoaded()
        {
            if (modeLoaded) return;
            modeLoaded = true;
            if (R164Race.Isolated) { Mode = RaceGameMode.Competitive; return; }
            Mode = (RaceGameMode)Mathf.Clamp(PlayerPrefs.GetInt(ModePrefKey, 0), 0, 2);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearStatic()
        {
            modeLoaded = false;
            Current = null;
        }

        XrViewDirector view;
        R160Quality detail;
        PlayerVehicleSwitcher switcher;
        VrCockpitRig rig;

        // Finish settlement overlay
        Canvas finishCanvas;
        RectTransform finishRoot, finishCard;
        Text finishBanner, finishSubtitle, finishBadge, finishStats, finishSplits, finishBoard;
        readonly Image[] finishBtns = new Image[3];
        Camera finishCam;
        bool finishStereo;
        bool finishShown, finishDismissed;
        bool ownsCursor, savedCursorVisible;
        CursorLockMode savedCursorLock;

        // Free-roam bottom toolbar (Desktop)
        Canvas roamCanvas;
        RectTransform roamRoot;
        Text roamInfo;
        readonly Image[] warpBtns = new Image[7];
        Image roamShowroomBtn;

        Material ink;
        Font font;
        bool warping;
        bool loadingScene;
        bool freeRoamFinishToasted;
        float lastFinishRefresh;

        public bool FinishOverlayOpen => finishShown && !finishDismissed && finishCanvas && finishCanvas.enabled;

        public void Bind(XrViewDirector director, R160Quality owner)
        {
            EnsureModeLoaded();
            Current = this;
            view = director;
            detail = owner;
            switcher = FindObjectOfType<PlayerVehicleSwitcher>();
            rig = FindObjectOfType<VrCockpitRig>(true);
            BuildUi();
        }

        void OnEnable()
        {
            EnsureModeLoaded();
            Current = this;
        }

        void OnDisable()
        {
            ReleaseCursor();
            if (Current == this) Current = null;
        }

        void OnDestroy()
        {
            ReleaseCursor();
            if (finishRoot) Destroy(finishRoot.gameObject);
            if (roamRoot) Destroy(roamRoot.gameObject);
            if (ink) Destroy(ink);
            if (font) Destroy(font);
            if (Current == this) Current = null;
        }

        public static void SetModeStatic(RaceGameMode next)
        {
            EnsureModeLoaded();
            Mode = next;
            if (!R164Race.Isolated)
            {
                PlayerPrefs.SetInt(ModePrefKey, (int)Mode);
                PlayerPrefs.Save();
            }
        }

        public void WarpToStage(int stage)
        {
            if (!warping && IsFreeRoam) StartCoroutine(WarpToStageRoutine(stage));
        }

        public void SetMode(RaceGameMode next, bool notify = true)
        {
            if (loadingScene) return;
            Mode = next;
            if (!R164Race.Isolated)
            {
                PlayerPrefs.SetInt(ModePrefKey, (int)Mode);
                PlayerPrefs.Save();
            }

            finishShown = false;
            finishDismissed = false;
            freeRoamFinishToasted = false;
            if (finishCanvas) finishCanvas.enabled = false;
            ReleaseCursor();

            RaceGhostController.Current?.ResetRunFlags();

            var race = R164Race.Current;
            bool needRestart = race && (race.Started || race.Finished || race.CountingDown) && !IsFreeRoam;
            if (notify)
            {
                string extra = IsFreeRoam
                    ? "  ·  无对抗自由驾驶（按 1-7 快速传送赛段）"
                    : IsGhost
                        ? (RaceGhostController.Current && RaceGhostController.Current.HasGhost
                            ? $"  ·  目标影子 {R164RaceHud.Stamp(RaceGhostController.Current.GhostBestTime)}"
                            : "  ·  暂无纪录，本局将建立首个影子基准")
                        : $"  ·  {R164Race.DifficultyName(R164Race.Difficulty)}难度 / {R164Race.FieldSize} 车";
                string msg = needRestart
                    ? $"已切换 {ModeName(Mode)}  ·  按 Tab 从起点开跑"
                    : $"模式  /  {ModeName(Mode)}{extra}";
                if (detail) detail.Notify(ModeName(Mode));
                R164Race.Toast(msg);
            }
        }

        void Update()
        {
            if (loadingScene || !view) return;
            var k = Keyboard.current;
            if (k != null && Time.timeScale > 0)
            {
                // F2 cycles Competitive -> Ghost -> FreeRoam
                if (k.f2Key.wasPressedThisFrame && !k.altKey.isPressed && !k.ctrlKey.isPressed)
                {
                    var next = (RaceGameMode)(((int)Mode + 1) % 3);
                    SetMode(next, true);
                }

                // Finish overlay shortcuts (work immediately after crossing finish line!)
                if (FinishOverlayOpen)
                {
                    if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) { ReturnToShowroom(); return; }
                    if (k.escapeKey.wasPressedThisFrame) { DismissFinishOverlay(); return; }
                }
                else if (!VrGameMainMenu.IsOpen)
                {
                    // Free-Roam instant stage warps (keys 1-7)
                    if (IsFreeRoam && !warping && !R148Drive.Starting)
                    {
                        int warpIdx = -1;
                        if (k.digit1Key.wasPressedThisFrame) warpIdx = 0;
                        else if (k.digit2Key.wasPressedThisFrame) warpIdx = 1;
                        else if (k.digit3Key.wasPressedThisFrame) warpIdx = 2;
                        else if (k.digit4Key.wasPressedThisFrame) warpIdx = 3;
                        else if (k.digit5Key.wasPressedThisFrame) warpIdx = 4;
                        else if (k.digit6Key.wasPressedThisFrame) warpIdx = 5;
                        else if (k.digit7Key.wasPressedThisFrame) warpIdx = 6;
                        if (warpIdx >= 0) StartCoroutine(WarpToStageRoutine(warpIdx));
                    }
                }
            }

            // Free-Roam gentle arrival toast when reaching harbor (no forced modal)
            if (IsFreeRoam && R164Course.Ready)
            {
                if (!freeRoamFinishToasted && R164Course.PlayerMetres >= R164Course.Finish - 25f)
                {
                    freeRoamFinishToasted = true;
                    R164Race.Toast("已抵达月下云港  ·  可继续兜风或按 1-7 传送其他赛段");
                }
                else if (freeRoamFinishToasted && R164Course.PlayerMetres < R164Course.Finish - 400f)
                {
                    freeRoamFinishToasted = false;
                }
            }
        }

        void LateUpdate()
        {
            if (loadingScene || !view) return;
            var race = R164Race.Current;
            var eye = view.ActiveCamera;
            if (!switcher) switcher = FindObjectOfType<PlayerVehicleSwitcher>();
            var car = switcher ? switcher.CurrentCar : null;
            bool xr = view.XrActive;

            // --- 1) Formal Finish Settlement Screen (Competitive & Ghost modes) ---
            bool raceDone = race && race.Finished && !IsFreeRoam;
            if (raceDone && !finishShown)
            {
                finishShown = true;
                finishDismissed = false;
                PopulateFinishOverlay(race);
                if (!xr) TakeCursor();
            }
            else if (!raceDone && finishShown)
            {
                finishShown = false;
                finishDismissed = false;
                ReleaseCursor();
            }

            bool showFinish = finishShown && !finishDismissed && eye && car;
            if (finishCanvas)
            {
                if (finishCanvas.enabled != showFinish) finishCanvas.enabled = showFinish;
                if (showFinish)
                {
                    if (finishCam != eye || finishStereo != xr) MountFinishCanvas(eye, xr);
                    PositionFinishCanvas(eye, car.transform, xr);
                    if (Time.unscaledTime >= lastFinishRefresh + 0.35f)
                    {
                        PopulateFinishOverlay(race);
                        lastFinishRefresh = Time.unscaledTime;
                    }
                    if (!xr) HandleFinishClicks();
                }
            }

            // --- 2) Free-Roam Bottom Quick-Warp Bar (Desktop only, unobtrusive) ---
            bool showRoamBar = IsFreeRoam && !xr && !VrGameMainMenu.IsOpen && eye && car && !R148Drive.Starting && R164Course.Ready;
            if (roamCanvas)
            {
                if (roamCanvas.enabled != showRoamBar) roamCanvas.enabled = showRoamBar;
                if (showRoamBar)
                {
                    float s = Mathf.Clamp(Mathf.Min(eye.pixelWidth / 1536f, eye.pixelHeight / 864f), 0.72f, 1.5f);
                    if (Mathf.Abs(roamRoot.localScale.x - s) > 0.001f) roamRoot.localScale = Vector3.one * s;
                    roamInfo.text = warping
                        ? "休闲漫游  ·  正在加载目标赛段路面..."
                        : $"休闲漫游  ·  当前：{R164Race.StageName(R164Course.PlayerStage)}  ·  按 1-7 快速传送  ·  F2 切换模式";
                    HandleRoamBarClicks();
                }
            }
        }

        void PopulateFinishOverlay(R164Race race)
        {
            if (!race) return;
            var ghost = RaceGhostController.Current;
            string carName = race.Slot >= 0 && race.Slot < CarNames.Length ? CarNames[race.Slot] : "赛车";

            if (IsGhost)
            {
                bool hadPrev = ghost && ghost.PreviousGhostTime > 0f;
                bool beat = hadPrev && race.Elapsed < ghost.PreviousGhostTime;
                if (!hadPrev)
                {
                    finishBanner.text = "首个影子基准已建立！";
                    finishBanner.color = Aqua;
                    finishSubtitle.text = $"{carName}  ·  下局起即可与本次纪录同场竞速";
                }
                else if (beat)
                {
                    float diff = ghost.PreviousGhostTime - race.Elapsed;
                    finishBanner.text = "挑战成功！战胜过去的自己！";
                    finishBanner.color = Green;
                    finishSubtitle.text = $"{carName}  ·  比历史最快影子快 {diff:F2} 秒";
                }
                else
                {
                    float diff = race.Elapsed - ghost.PreviousGhostTime;
                    finishBanner.text = "影子对抗完赛";
                    finishBanner.color = Gold;
                    finishSubtitle.text = $"{carName}  ·  距历史最快影子慢 +{diff:F2} 秒";
                }

                finishBadge.text = ghost && ghost.JustSavedNewGhost
                    ? "★ 已自动缓存为该车型最新最快影子纪录"
                    : (hadPrev ? $"历史最快影子：{R164RaceHud.Stamp(ghost.PreviousGhostTime)}" : "练习或漏段不覆盖影子缓存");
                finishBadge.color = ghost && ghost.JustSavedNewGhost ? Green : Muted;
                finishStats.text = $"本次总用时  {R164RaceHud.Stamp(race.Elapsed)}     ·     车型  {carName}";
            }
            else
            {
                int place = race.Position;
                finishBanner.text = place == 1 ? "第 1 名 · 冠军！"
                    : place == 2 ? "第 2 名 · 亚军"
                    : place == 3 ? "第 3 名 · 季军"
                    : $"完赛 · 第 {place} 名";
                finishBanner.color = place == 1 ? Gold : place == 2 ? Silver : place == 3 ? Bronze : White;

                string gapStr = place == 1 ? "全程领跑夺冠" : $"距冠军 +{race.FinalGap:F2} 秒";
                finishSubtitle.text = $"{carName}  ·  {R164Race.DifficultyName(R164Race.Difficulty)}难度  ·  {R164Race.FieldSize} 车竞技  ·  {gapStr}";

                var badgeSb = new StringBuilder(64);
                if (race.NewBest) badgeSb.Append("★ 刷新个人最佳纪录   ");
                if (ghost && ghost.JustSavedNewGhost) badgeSb.Append("★ 已同步更新影子纪录缓存");
                if (badgeSb.Length == 0)
                    badgeSb.Append(race.Practising ? "练习场次（不写入个人纪录）"
                        : race.PreviousBest > 0f ? $"个人最佳参考：{R164RaceHud.Stamp(race.PreviousBest)}" : "首次完赛纪录已保存");
                finishBadge.text = badgeSb.ToString();
                finishBadge.color = (race.NewBest || (ghost && ghost.JustSavedNewGhost)) ? Green : Muted;
                finishStats.text = $"总用时  {R164RaceHud.Stamp(race.Elapsed)}     ·     超越  {race.Passes} 次     ·     {R170Weather.Name}";
            }

            // 7-stage splits
            var splitSb = new StringBuilder(160);
            splitSb.Append("【赛段分段】\n");
            for (int i = 0; i < 7; i++)
            {
                splitSb.Append(R164Race.StageName(i)).Append("  ").Append(R164RaceHud.Stamp(race.Split(i)));
                splitSb.Append(i % 2 == 1 ? "\n" : "      ");
            }
            finishSplits.text = splitSb.ToString();

            // Leaderboard (Competitive mode) or Ghost tips
            var boardSb = new StringBuilder(240);
            if (IsCompetitive)
            {
                boardSb.Append("【本场名次榜】\n");
                int size = R164Race.FieldSize;
                for (int i = 0; i < size; i++)
                {
                    int id = race.StandingDriver(i + 1);
                    float g = race.StandingGap(i + 1);
                    string driverStr;
                    if (id < 0)
                    {
                        driverStr = "你 (" + carName + ")";
                    }
                    else
                    {
                        int slot = R162Rivals.SlotFor(id);
                        string model = slot >= 0 && slot < CarNames.Length ? CarNames[slot] : "对手";
                        driverStr = $"#{R162Rivals.NumberFor(id)} {model}";
                    }
                    string timeStr = g < 0f
                        ? $"剩余 {Mathf.CeilToInt(race.Remaining(i + 1))}m"
                        : (i == 0 ? R164RaceHud.Stamp(race.StandingTime(1)) : $"+{g:F2}s");
                    boardSb.Append($"P{i + 1}  {driverStr,-18} {timeStr}\n");
                }
            }
            else
            {
                boardSb.Append("【影子对抗说明】\n");
                boardSb.Append("· 系统已自动按车型缓存你的最快全程轨迹\n");
                boardSb.Append("· 在竞技模式或影子模式刷新纪录都会自动更新\n");
                boardSb.Append("· 按 Tab 立即与最新影子再来一局\n");
                boardSb.Append("· 按 Enter 返回港湾展厅切换其他车型");
            }
            finishBoard.text = boardSb.ToString();
        }

        void HandleFinishClicks()
        {
            if (Mouse.current == null) return;
            Vector2 pos = Mouse.current.position.ReadValue();
            bool clicked = Mouse.current.leftButton.wasPressedThisFrame;
            for (int i = 0; i < 3; i++)
            {
                bool over = RectTransformUtility.RectangleContainsScreenPoint(finishBtns[i].rectTransform, pos, null);
                finishBtns[i].color = i == 0
                    ? (over ? BtnPrimaryHover : BtnPrimary)
                    : (over ? BtnSecondaryHover : BtnSecondary);
                if (over && clicked)
                {
                    if (i == 0) RestartTrack();
                    else if (i == 1) ReturnToShowroom();
                    else DismissFinishOverlay();
                    return;
                }
            }
        }

        void HandleRoamBarClicks()
        {
            if (Mouse.current == null || Cursor.lockState == CursorLockMode.Locked) return;
            Vector2 pos = Mouse.current.position.ReadValue();
            bool clicked = Mouse.current.leftButton.wasPressedThisFrame;
            for (int i = 0; i < 7; i++)
            {
                bool over = RectTransformUtility.RectangleContainsScreenPoint(warpBtns[i].rectTransform, pos, null);
                warpBtns[i].color = over ? BtnPrimaryHover : BtnSecondary;
                if (over && clicked && !warping)
                {
                    StartCoroutine(WarpToStageRoutine(i));
                    return;
                }
            }
            if (roamShowroomBtn)
            {
                bool over = RectTransformUtility.RectangleContainsScreenPoint(roamShowroomBtn.rectTransform, pos, null);
                roamShowroomBtn.color = over ? BtnPrimaryHover : BtnPrimary;
                if (over && clicked) ReturnToShowroom();
            }
        }

        void DismissFinishOverlay()
        {
            finishDismissed = true;
            if (finishCanvas) finishCanvas.enabled = false;
            ReleaseCursor();
        }

        public void RestartTrack()
        {
            if (loadingScene) return;
            loadingScene = true;
            ReleaseCursor();
            SceneManager.LoadSceneAsync(R147Showroom.Race, LoadSceneMode.Single);
        }

        public void ReturnToShowroom()
        {
            if (loadingScene) return;
            loadingScene = true;
            ReleaseCursor();
            string scene = Application.CanStreamedLevelBeLoaded(ShowroomScene) ? ShowroomScene : R147Showroom.Race;
            SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
        }

        IEnumerator WarpToStageRoutine(int stage)
        {
            if (!switcher || !switcher.CurrentCar || !R164Course.Ready) yield break;
            warping = true;
            var car = switcher.CurrentCar;
            var rb = car.RB ? car.RB : car.GetComponent<Rigidbody>();
            float s = WarpStations[Mathf.Clamp(stage, 0, WarpStations.Length - 1)];
            Vector3 targetPos = R164Course.Point(s);
            Vector3 fwd = (R164Course.Point(s + 5f) - R164Course.Point(Mathf.Max(0f, s - 2f))).normalized;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            Quaternion targetRot = Quaternion.LookRotation(fwd, Vector3.up);

            R164Race.Toast($"正在传送至 {R164Race.StageName(stage)}...");

            bool prevKin = rb && rb.isKinematic;
            if (rb)
            {
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
            }
            car.transform.SetPositionAndRotation(targetPos + Vector3.up * 1.6f, targetRot);

            // Wait for streamed terrain/bridge/ocean road collider to appear beneath the car (up to 6s).
            float deadline = Time.unscaledTime + 6f;
            float groundY = targetPos.y;
            bool hitRoad = false;
            int mask = ~(1 << 2); // exclude IgnoreRaycast
            while (Time.unscaledTime < deadline)
            {
                yield return null;
                if (!car) { warping = false; yield break; }
                car.transform.SetPositionAndRotation(targetPos + Vector3.up * 1.6f, targetRot);
                var hits = Physics.RaycastAll(targetPos + Vector3.up * 5f, Vector3.down, 14f, mask, QueryTriggerInteraction.Ignore);
                float bestDist = float.MaxValue;
                for (int h = 0; h < hits.Length; h++)
                {
                    if (hits[h].collider.transform.IsChildOf(car.transform)) continue;
                    if (hits[h].distance < bestDist)
                    {
                        bestDist = hits[h].distance;
                        groundY = hits[h].point.y;
                        hitRoad = true;
                    }
                }
                if (hitRoad) break;
            }

            if (car)
            {
                car.transform.SetPositionAndRotation(new Vector3(targetPos.x, groundY + 0.35f, targetPos.z), targetRot);
                if (rb)
                {
                    rb.isKinematic = prevKin;
                    rb.velocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                R164Race.Toast($"已传送至  {R164Race.StageName(stage)}");
            }
            warping = false;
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

        void MountFinishCanvas(Camera eye, bool xr)
        {
            finishCam = eye;
            finishStereo = xr;
            if (xr)
            {
                finishCanvas.renderMode = RenderMode.WorldSpace;
                finishCanvas.worldCamera = eye;
                finishCanvas.sortingOrder = 50;
                finishRoot.anchorMin = finishRoot.anchorMax = finishRoot.pivot = new Vector2(0.5f, 0.5f);
                finishRoot.sizeDelta = new Vector2(720, 470);
                finishRoot.localScale = Vector3.one * 0.00185f;
            }
            else
            {
                finishCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                finishCanvas.sortingOrder = 50;
                finishRoot.anchorMin = Vector2.zero;
                finishRoot.anchorMax = Vector2.one;
                finishRoot.pivot = new Vector2(0.5f, 0.5f);
                finishRoot.offsetMin = finishRoot.offsetMax = Vector2.zero;
                finishRoot.localScale = Vector3.one;
            }
        }

        void PositionFinishCanvas(Camera eye, Transform carTransform, bool xr)
        {
            if (xr)
            {
                var seat = rig && rig.PlayerTarget ? rig.PlayerTarget : carTransform;
                Vector3 fwd = Vector3.ProjectOnPlane(seat.forward, Vector3.up);
                if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                Quaternion rot = Quaternion.LookRotation(fwd.normalized, Vector3.up);
                Vector3 pos = seat.position + rot * new Vector3(0f, 0.12f, 1.85f);
                finishRoot.SetPositionAndRotation(pos, rot);
            }
            else
            {
                float s = Mathf.Clamp(Mathf.Min(eye.pixelWidth / 1366f, eye.pixelHeight / 768f), 0.72f, 1.45f);
                if (Mathf.Abs(finishCard.localScale.x - s) > 0.001f) finishCard.localScale = Vector3.one * s;
            }
        }

        void BuildUi()
        {
            ink = new Material(Resources.Load<Shader>("R149Text"));
            font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial" }, 26);

            // --- Finish Overlay ---
            finishRoot = CreateCenterBox("RaceFinishOverlay", transform, 720, 470);
            finishCanvas = finishRoot.gameObject.AddComponent<Canvas>();
            finishCanvas.enabled = false;
            var dim = finishRoot.gameObject.AddComponent<Image>();
            dim.color = BgDim;
            dim.material = ink;
            dim.raycastTarget = false;

            finishCard = CreateCenterBox("FinishCard", finishRoot, 680, 444);
            var cardImg = finishCard.gameObject.AddComponent<Image>();
            cardImg.color = BgCard;
            cardImg.material = ink;
            cardImg.raycastTarget = false;

            CreateTopBlock("TopBar", finishCard, 0, 0, 680, 5, Gold);
            finishBanner = CreateTopLabel("Banner", finishCard, 26, 18, 628, 48, 34, Gold, TextAnchor.MiddleCenter);
            finishSubtitle = CreateTopLabel("Subtitle", finishCard, 26, 68, 628, 26, 16, White, TextAnchor.MiddleCenter);
            finishBadge = CreateTopLabel("Badge", finishCard, 26, 98, 628, 24, 15, Green, TextAnchor.MiddleCenter);
            CreateTopBlock("Rule1", finishCard, 26, 128, 628, 2, new Color32(80, 128, 154, 150));
            finishStats = CreateTopLabel("Stats", finishCard, 26, 136, 628, 28, 16, Aqua, TextAnchor.MiddleCenter);

            finishSplits = CreateTopLabel("Splits", finishCard, 28, 174, 290, 190, 15, White, TextAnchor.UpperLeft);
            finishBoard = CreateTopLabel("Board", finishCard, 336, 174, 320, 190, 14, Silver, TextAnchor.UpperLeft);

            string[] btnTexts = { "再来一局", "返回展厅   [Enter]", "继续游览   [Esc]" };
            float[] btnXs = { 34f, 246f, 458f };
            for (int i = 0; i < 3; i++)
            {
                var r = CreateTopBlock("FinishBtn_" + i, finishCard, btnXs[i], 380, 188, 44, i == 0 ? BtnPrimary : BtnSecondary);
                finishBtns[i] = r.GetComponent<Image>();
                CreateTopLabel("Text", r, 0, 0, 188, 44, 16, White, TextAnchor.MiddleCenter).text = btnTexts[i];
            }

            // --- Free-Roam Bottom Bar (Desktop) ---
            roamRoot = CreateCenterBox("FreeRoamBar", transform, 760, 68);
            roamCanvas = roamRoot.gameObject.AddComponent<Canvas>();
            roamCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            roamCanvas.sortingOrder = 32;
            roamCanvas.enabled = false;
            roamRoot.anchorMin = roamRoot.anchorMax = roamRoot.pivot = new Vector2(0.5f, 0f);
            roamRoot.anchoredPosition = new Vector2(0f, 16f);

            var rImg = roamRoot.gameObject.AddComponent<Image>();
            rImg.color = BgFreeBar;
            rImg.material = ink;
            rImg.raycastTarget = false;
            CreateTopBlock("RoamTopLine", roamRoot, 0, 0, 760, 3, Aqua);

            roamInfo = CreateTopLabel("RoamInfo", roamRoot, 14, 5, 732, 22, 13, Aqua, TextAnchor.MiddleLeft);
            for (int i = 0; i < 7; i++)
            {
                var b = CreateTopBlock("WarpBtn_" + i, roamRoot, 14 + i * 86, 32, 80, 28, BtnSecondary);
                warpBtns[i] = b.GetComponent<Image>();
                CreateTopLabel("L", b, 0, 0, 80, 28, 13, White, TextAnchor.MiddleCenter).text = $"{i + 1} {R164Race.StageName(i)}";
            }
            var sr = CreateTopBlock("RoamShowroomBtn", roamRoot, 622, 32, 124, 28, BtnPrimary);
            roamShowroomBtn = sr.GetComponent<Image>();
            CreateTopLabel("L", sr, 0, 0, 124, 28, 13, White, TextAnchor.MiddleCenter).text = "返回展厅";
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

        RectTransform CreateTopBlock(string name, Transform parent, float x, float y, float w, float h, Color32 tint)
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

        Text CreateTopLabel(string name, Transform parent, float x, float y, float w, float h, int size, Color32 color, TextAnchor align)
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
