using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using VRRacing;

namespace VRRacing.EditorTools
{
    public static class RacingTestSceneBuilder
    {
        const string ScenePath = "Assets/Scenes/RacingTest.unity";
        const string RaceTestScenePath = "Assets/Scenes/RaceTest.unity";
        const string DemoRaceScenePath = "Assets/UniversalVehicleController/Scenes/RaceScene.unity";
        const string SettingsPath = "Assets/_Game/Settings/RacingSettings.asset";
        const string CarPrefabPath = "Assets/UniversalVehicleController/ART/Prefabs/Vehicles/S34/S34_Race.prefab";
        const string XrOriginPrefabPath = "Assets/VRTemplateAssets/Prefabs/Setup/Complete XR Origin Set Up Variant.prefab";
        const string RaceConfigPath = "Assets/UniversalVehicleController/Balance/AI/RaceAIConfig.asset";
        const string RoadMaterialPath = "Assets/UniversalVehicleController/ART/Materials/Environment/M_RaceRoad.mat";
        const string WallMaterialPath = "Assets/UniversalVehicleController/ART/Materials/M_Gray.mat";
        const string ConeMaterialPath = "Assets/UniversalVehicleController/ART/Materials/Environment/M_Prototype_Checker_2_Orange.mat";
        const string VolumePrefabPath = "Assets/UniversalVehicleController/Graphics/GlobalVolume_p1.prefab";
        const string MirrorShaderPath = "Assets/_Game/Shaders/MirrorScreen.shader";
        const string MirrorMaterialPath = "Assets/_Game/Settings/MirrorScreen.mat";

        internal static readonly string[] DrivableCarPaths =
        {
            "Assets/UniversalVehicleController/ART/Prefabs/Vehicles/PG86/PG86_Drift.prefab",
            "Assets/UniversalVehicleController/ART/Prefabs/Vehicles/PG86/PG86_Stock.prefab",
            "Assets/UniversalVehicleController/ART/Prefabs/Vehicles/S34/S34_Race.prefab",
            "Assets/UniversalVehicleController/ART/Prefabs/Vehicles/S34/S34_Stock.prefab",
            "Assets/UniversalVehicleController/ART/Prefabs/Vehicles/GMS_4x4/GMS_4x4.prefab",
            "Assets/UniversalVehicleController/ART/Prefabs/Vehicles/Motorbike/Motorbike.prefab",
            "Assets/UniversalVehicleController/ART/Prefabs/Vehicles/Truck/Truck.prefab"
        };

        static readonly Vector3 MirrorLocalScale = new Vector3(0.30f, 0.10f, 1f);
        const int MirrorLayer = 5;
        const int WorldHudLayer = 5;
        static readonly Vector2 WorldHudSize = new Vector2(600f, 330f);
        const float WorldHudPixelsPerMeter = 1200f;

        [MenuItem("VR Racing/Build Test Scene")]
        public static void Build()
        {
            RacingSettings settings = EnsureSettings();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            SetupLighting();
            BuildGround();
            BuildBoundaries();
            BuildSlalom();

            GameObject playerCar = SpawnPlayerCar(settings, new Vector3(0f, 0.3f, 5f), Quaternion.identity);
            GameObject xrOrigin = SpawnXrOrigin(new Vector3(0f, 1.2f, 5f));
            Camera xrCamera = FindXrCamera(xrOrigin);

            var carController = playerCar.GetComponent<PG.CarController>();
            Transform seat = SeatOf(carController, playerCar.transform);
            ResolveMounts(seat, out Transform playerTarget, out Transform hudMount, out Transform mirrorMount);
            if (playerTarget == null || hudMount == null || mirrorMount == null)
            {
                Debug.LogError("[RacingTestSceneBuilder] car prefab is missing cockpit mounts; run VR Racing/Add Cockpit Mounts To Car Prefabs first.");
                return;
            }

            VrCockpitRig cockpitRig = SpawnCockpitRig(settings, xrOrigin, xrCamera, playerTarget);

            Camera desktopCamera = SpawnDesktopCamera(playerCar);
            Camera desktopCockpitCamera = SpawnDesktopCockpitCamera(playerTarget);
            XrViewDirector director = SpawnViewDirector(settings, xrOrigin, xrCamera, desktopCamera, desktopCockpitCamera);
            SpawnSmokeTest(director.gameObject, playerCar, desktopCamera);

            GameObject hudObject = SpawnHud(hudMount, out RacingHud hud);
            RearViewMirror mirror = SpawnMirror(settings, director, xrCamera, mirrorMount, playerCar);
            SpawnSwitcher(settings, playerCar, 2, desktopCamera, desktopCockpitCamera, cockpitRig, hud, mirror);

            GameObject pathRoot = BuildAiPath();
            SpawnAiCars(pathRoot);

            SpawnVolume();

            EditorSceneManager.SaveScene(scene, ScenePath);
            SetBuildScenes(ScenePath, RaceTestScenePath);
            AssetDatabase.SaveAssets();

            Debug.Log($"[RacingTestSceneBuilder] scene built: {ScenePath}");
        }

        [MenuItem("VR Racing/Build Race Scene")]
        public static void BuildRaceScene()
        {
            RacingSettings settings = EnsureSettings();

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(DemoRaceScenePath) == null)
            {
                Debug.LogError($"[RacingTestSceneBuilder] missing demo scene: {DemoRaceScenePath}");
                return;
            }

            var scene = EditorSceneManager.OpenScene(DemoRaceScenePath, OpenSceneMode.Single);

            GameObject cars = GameObject.Find("Cars");
            Vector3 startPosition = new Vector3(-1667.81f, 74.6f, 126.44f);
            Quaternion startRotation = new Quaternion(0f, 0.911034f, 0f, 0.4123314f);

            if (cars != null)
            {
                Transform display = cars.transform.Find("S34_Race");
                if (display != null)
                {
                    startPosition = display.position;
                    startRotation = display.rotation;
                }

                cars.SetActive(false);
            }

            GameObject controller = GameObject.Find("GameController_WithCarSelector");
            if (controller != null)
                controller.SetActive(false);

            GameObject playerCar = SpawnPlayerCar(settings, startPosition + Vector3.up * 0.05f, startRotation);
            GameObject xrOrigin = SpawnXrOrigin(startPosition + Vector3.up * 1.2f);
            Camera xrCamera = FindXrCamera(xrOrigin);

            var carController = playerCar.GetComponent<PG.CarController>();
            Transform seat = SeatOf(carController, playerCar.transform);
            ResolveMounts(seat, out Transform playerTarget, out Transform hudMount, out Transform mirrorMount);
            if (playerTarget == null || hudMount == null || mirrorMount == null)
            {
                Debug.LogError("[RacingTestSceneBuilder] car prefab is missing cockpit mounts; run VR Racing/Add Cockpit Mounts To Car Prefabs first.");
                return;
            }

            VrCockpitRig cockpitRig = SpawnCockpitRig(settings, xrOrigin, xrCamera, playerTarget);

            Camera desktopCamera = SpawnDesktopCamera(playerCar);
            Camera desktopCockpitCamera = SpawnDesktopCockpitCamera(playerTarget);
            XrViewDirector director = SpawnViewDirector(settings, xrOrigin, xrCamera, desktopCamera, desktopCockpitCamera);

            GameObject hudObject = SpawnHud(hudMount, out RacingHud hud);
            // The center mirror quad is the wrong target: the driver wants the two door mirrors.
            // Their glass has to be added on the existing housings, so the mirror is left out
            // until that placement is confirmed.
            RearViewMirror mirror = null;
            SpawnSwitcher(settings, playerCar, 2, desktopCamera, desktopCockpitCamera, cockpitRig, hud, mirror);

            SpawnRaceAiCars(startPosition, startRotation);

            EditorSceneManager.SaveScene(scene, RaceTestScenePath);
            SetBuildScenes(RaceTestScenePath);
            AssetDatabase.SaveAssets();

            Debug.Log($"[RacingTestSceneBuilder] race scene built: {RaceTestScenePath}");
        }

        static RacingSettings EnsureSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<RacingSettings>(SettingsPath);
            if (settings != null)
                return settings;

            System.IO.Directory.CreateDirectory("Assets/_Game/Settings");
            settings = ScriptableObject.CreateInstance<RacingSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            AssetDatabase.SaveAssets();
            return settings;
        }

        static void SetupLighting()
        {
            var sun = new GameObject("Directional Light");
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.9f);
            light.intensity = 1.4f;
            light.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.65f, 0.8f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.45f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.22f, 0.2f);
        }

        static void BuildGround()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(50f, 1f, 40f);
            ground.transform.position = new Vector3(0f, 0f, 100f);
            ground.layer = 9;
            ground.GetComponent<Renderer>().sharedMaterial =
                AssetDatabase.LoadAssetAtPath<Material>(RoadMaterialPath);
        }

        static void BuildBoundaries()
        {
            Material wallMaterial = AssetDatabase.LoadAssetAtPath<Material>(WallMaterialPath);

            CreateWall("Wall_North", new Vector3(0f, 2f, 300f), new Vector3(500f, 4f, 2f), wallMaterial);
            CreateWall("Wall_South", new Vector3(0f, 2f, -100f), new Vector3(500f, 4f, 2f), wallMaterial);
            CreateWall("Wall_East", new Vector3(250f, 2f, 100f), new Vector3(2f, 4f, 400f), wallMaterial);
            CreateWall("Wall_West", new Vector3(-250f, 2f, 100f), new Vector3(2f, 4f, 400f), wallMaterial);
        }

        static void CreateWall(string name, Vector3 position, Vector3 size, Material material)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = name;
            wall.transform.position = position;
            wall.transform.localScale = size;
            wall.layer = 12;
            if (material != null)
                wall.GetComponent<Renderer>().sharedMaterial = material;
        }

        static void BuildSlalom()
        {
            Material coneMaterial = AssetDatabase.LoadAssetAtPath<Material>(ConeMaterialPath);

            for (int i = 0; i < 8; i++)
            {
                float x = (i % 2 == 0) ? -4f : 4f;
                var cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cone.name = $"SlalomCone_{i:00}";
                cone.transform.position = new Vector3(x, 0.5f, 40f + i * 10f);
                cone.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);
                cone.layer = 17;
                if (coneMaterial != null)
                    cone.GetComponent<Renderer>().sharedMaterial = coneMaterial;
            }
        }

        static GameObject SpawnPlayerCar(RacingSettings settings, Vector3 position, Quaternion rotation)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefabPath);
            var car = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            car.name = "Player Car";
            car.transform.SetPositionAndRotation(position, rotation);

            var wheel = car.AddComponent<G923DriverInput>();
            SetReference(wheel, "settings", settings);

            car.AddComponent<KeyboardDriverInput>();
            car.AddComponent<DriverInputRouter>();

            var adapter = car.AddComponent<UvcpDriverAdapter>();
            SetReference(adapter, "settings", settings);

            car.AddComponent<VehicleTelemetry>();

            var tuner = car.AddComponent<VehicleSubstepTuner>();
            SetReference(tuner, "settings", settings);

            var ffb = car.AddComponent<LogitechForceFeedback>();
            SetReference(ffb, "settings", settings);

            var trueForce = car.AddComponent<TrueForceHaptics>();
            SetReference(trueForce, "settings", settings);

            return car;
        }

        static GameObject SpawnXrOrigin(Vector3 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(XrOriginPrefabPath);
            var origin = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            origin.name = "XR Origin";
            origin.transform.position = position;

            if (Object.FindObjectOfType<XRInteractionManager>() == null)
            {
                var manager = new GameObject("XR Interaction Manager");
                manager.AddComponent<XRInteractionManager>();
            }

            return origin;
        }

        static Camera FindXrCamera(GameObject xrOrigin)
        {
            var cameras = xrOrigin.GetComponentsInChildren<Camera>(true);
            foreach (Camera camera in cameras)
            {
                if (camera.CompareTag("MainCamera"))
                    return camera;
            }

            return cameras.Length > 0 ? cameras[0] : null;
        }

        static VrCockpitRig SpawnCockpitRig(RacingSettings settings, GameObject xrOrigin, Camera xrCamera, Transform playerTarget)
        {
            var rigObject = new GameObject("Cockpit Rig");
            var rig = rigObject.AddComponent<VrCockpitRig>();
            SetReference(rig, "settings", settings);
            SetReference(rig, "rigRoot", xrOrigin.transform);
            SetReference(rig, "playerTarget", playerTarget);
            SetReference(rig, "viewCamera", xrCamera);
            return rig;
        }

        static void ResolveMounts(Transform seat, out Transform playerTarget, out Transform hudMount, out Transform mirrorMount)
        {
            playerTarget = CockpitMounts.Find(seat, CockpitMounts.PlayerTargetName);
            hudMount = CockpitMounts.Find(seat, CockpitMounts.HudMountName);
            mirrorMount = CockpitMounts.Find(seat, CockpitMounts.MirrorMountName);
        }

        static Camera SpawnDesktopCamera(GameObject playerCar)
        {
            var cameraObject = new GameObject("Desktop Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = playerCar.transform.position + new Vector3(0f, 3f, -8f);

            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 65f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 3000f;

            cameraObject.AddComponent<AudioListener>();
            var chase = cameraObject.AddComponent<DesktopChaseCamera>();
            chase.Target = playerCar.transform;

            return camera;
        }

        static Camera SpawnDesktopCockpitCamera(Transform playerTarget)
        {
            var cameraObject = new GameObject("Desktop Cockpit Camera");
            cameraObject.transform.SetPositionAndRotation(playerTarget.position, playerTarget.rotation);

            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 70f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 3000f;
            camera.enabled = false;

            var listener = cameraObject.AddComponent<AudioListener>();
            listener.enabled = false;

            var cockpit = cameraObject.AddComponent<DesktopCockpitCamera>();
            cockpit.Target = playerTarget;

            return camera;
        }

        static XrViewDirector SpawnViewDirector(RacingSettings settings, GameObject xrOrigin, Camera xrCamera, Camera desktopCamera, Camera desktopCockpitCamera)
        {
            var directorObject = new GameObject("View Director");
            var director = directorObject.AddComponent<XrViewDirector>();
            SetReference(director, "settings", settings);
            SetReference(director, "vrRigRoot", xrOrigin);
            SetReference(director, "xrCamera", xrCamera);
            SetReference(director, "desktopCamera", desktopCamera);
            SetReference(director, "desktopCockpitCamera", desktopCockpitCamera);
            return director;
        }

        static void SpawnSmokeTest(GameObject directorObject, GameObject playerCar, Camera desktopCamera)
        {
            var smoke = directorObject.AddComponent<RuntimeSmokeTest>();
            SetReference(smoke, "playerCar", playerCar);
            SetReference(smoke, "desktopCamera", desktopCamera);
        }

        static GameObject SpawnHud(Transform mount, out RacingHud hud)
        {
            var hudObject = new GameObject("HUD");
            hudObject.transform.SetParent(mount, false);
            hudObject.transform.localPosition = Vector3.zero;
            hudObject.transform.localRotation = Quaternion.identity;
            hud = hudObject.AddComponent<RacingHud>();

            Canvas worldCanvas = BuildWorldHud(hudObject.transform, out Text worldText, out Collider worldSaveCollider);
            Canvas overlayCanvas = BuildOverlayHud(hudObject.transform, out Text overlayText, out RectTransform overlaySaveRect);

            SetReference(hud, "worldCanvas", worldCanvas);
            SetReference(hud, "worldText", worldText);
            SetReference(hud, "worldSaveCollider", worldSaveCollider);
            SetReference(hud, "overlayCanvas", overlayCanvas);
            SetReference(hud, "overlayText", overlayText);
            SetReference(hud, "overlaySaveRect", overlaySaveRect);
            return hudObject;
        }

        static Canvas BuildWorldHud(Transform parent, out Text text, out Collider saveCollider)
        {
            var canvasObject = new GameObject("HudCanvas", typeof(RectTransform), typeof(Canvas));
            canvasObject.layer = WorldHudLayer;
            canvasObject.transform.SetParent(parent, false);

            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;

            var canvasRect = (RectTransform)canvasObject.transform;
            canvasRect.sizeDelta = WorldHudSize;
            canvasRect.localScale = Vector3.one / WorldHudPixelsPerMeter;

            var background = canvasObject.AddComponent<Image>();
            background.color = new Color(0.03f, 0.05f, 0.07f, 0.78f);
            background.raycastTarget = false;

            text = CreateHudText(canvasObject.transform, WorldHudLayer, 20,
                new Vector2(18f, 78f), new Vector2(-18f, -14f));

            GameObject saveButton = CreateWorldSaveButton(canvasObject.transform);
            saveCollider = saveButton.GetComponent<Collider>();
            return canvas;
        }

        static Canvas BuildOverlayHud(Transform parent, out Text text, out RectTransform saveRect)
        {
            var canvasObject = new GameObject("HudOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(parent, false);

            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(canvasObject.transform, false);

            var panelRect = (RectTransform)panel.transform;
            panelRect.anchorMin = new Vector2(0f, 1f);
            panelRect.anchorMax = new Vector2(0f, 1f);
            panelRect.pivot = new Vector2(0f, 1f);
            panelRect.anchoredPosition = new Vector2(24f, -24f);
            panelRect.sizeDelta = new Vector2(760f, 350f);

            var panelImage = panel.GetComponent<Image>();
            panelImage.color = new Color(0.03f, 0.05f, 0.07f, 0.82f);
            panelImage.raycastTarget = false;

            text = CreateHudText(panel.transform, 0, 22, new Vector2(18f, 86f), new Vector2(-18f, -14f));

            var buttonObject = new GameObject("SaveLog", typeof(RectTransform), typeof(Image));
            buttonObject.transform.SetParent(panel.transform, false);

            var buttonRect = (RectTransform)buttonObject.transform;
            buttonRect.anchorMin = new Vector2(0.5f, 0f);
            buttonRect.anchorMax = new Vector2(0.5f, 0f);
            buttonRect.pivot = new Vector2(0.5f, 0f);
            buttonRect.anchoredPosition = new Vector2(0f, 16f);
            buttonRect.sizeDelta = new Vector2(712f, 52f);

            var buttonImage = buttonObject.GetComponent<Image>();
            buttonImage.color = new Color(0.12f, 0.42f, 0.58f, 0.95f);
            buttonImage.raycastTarget = false;

            CreateButtonLabel(buttonObject.transform, 0, 24);
            saveRect = buttonRect;
            return canvas;
        }

        static GameObject CreateWorldSaveButton(Transform parent)
        {
            var buttonObject = new GameObject("SaveLog", typeof(RectTransform), typeof(Image), typeof(BoxCollider));
            buttonObject.layer = WorldHudLayer;
            buttonObject.transform.SetParent(parent, false);

            var rect = (RectTransform)buttonObject.transform;
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 14f);
            rect.sizeDelta = new Vector2(540f, 48f);

            var image = buttonObject.GetComponent<Image>();
            image.color = new Color(0.12f, 0.42f, 0.58f, 0.95f);
            image.raycastTarget = false;

            var collider = buttonObject.GetComponent<BoxCollider>();
            collider.size = new Vector3(540f, 48f, 2f);
            collider.isTrigger = false;

            CreateButtonLabel(buttonObject.transform, WorldHudLayer, 22);
            return buttonObject;
        }

        static Text CreateHudText(Transform parent, int layer, int fontSize, Vector2 offsetMin, Vector2 offsetMax)
        {
            var textObject = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textObject.layer = layer;
            textObject.transform.SetParent(parent, false);

            var rect = (RectTransform)textObject.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;

            var text = textObject.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.lineSpacing = 1.05f;
            text.color = new Color(0.85f, 0.98f, 1f);
            text.alignment = TextAnchor.UpperLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        static void CreateButtonLabel(Transform parent, int layer, int fontSize)
        {
            var labelObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelObject.layer = layer;
            labelObject.transform.SetParent(parent, false);

            var rect = (RectTransform)labelObject.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var label = labelObject.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = fontSize;
            label.text = "SAVE LOG  (click / F8)";
            label.color = new Color(0.92f, 0.98f, 1f);
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        static RearViewMirror SpawnMirror(RacingSettings settings, XrViewDirector director, Camera xrCamera, Transform mount, GameObject playerCar)
        {
            Material material = EnsureMirrorMaterial();
            if (material == null)
                return null;

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Rear View Mirror";
            quad.layer = MirrorLayer;
            quad.transform.SetParent(mount, false);
            quad.transform.localPosition = Vector3.zero;
            quad.transform.localRotation = Quaternion.identity;
            quad.transform.localScale = MirrorLocalScale;

            Object.DestroyImmediate(quad.GetComponent<Collider>());

            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var mirror = quad.AddComponent<RearViewMirror>();
            SetReference(mirror, "settings", settings);
            SetReference(mirror, "viewDirector", director);
            SetReference(mirror, "eyeCamera", xrCamera);
            SetReference(mirror, "hideRenderersRoot", playerCar.transform);
            SetInt(mirror, "mirrorLayer", MirrorLayer);
            return mirror;
        }

        static Material EnsureMirrorMaterial()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(MirrorShaderPath);
            if (shader == null)
            {
                Debug.LogError($"[RacingTestSceneBuilder] missing mirror shader: {MirrorShaderPath}");
                return null;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(MirrorMaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, MirrorMaterialPath);
            }

            return material;
        }

        static void SpawnSwitcher(
            RacingSettings settings,
            GameObject playerCar,
            int initialIndex,
            Camera desktopCamera,
            Camera desktopCockpitCamera,
            VrCockpitRig cockpitRig,
            RacingHud hud,
            RearViewMirror mirror)
        {
            var switcherObject = new GameObject("Player Vehicle Switcher");
            var switcher = switcherObject.AddComponent<PlayerVehicleSwitcher>();

            SetReference(switcher, "settings", settings);
            SetReference(switcher, "initialCar", playerCar.GetComponent<PG.CarController>());
            SetInt(switcher, "initialIndex", initialIndex);
            SetReference(switcher, "chaseCamera", desktopCamera.GetComponent<DesktopChaseCamera>());
            SetReference(switcher, "cockpitCamera", desktopCockpitCamera.GetComponent<DesktopCockpitCamera>());
            SetReference(switcher, "cockpitRig", cockpitRig);
            SetReference(switcher, "hud", hud);
            SetReference(switcher, "mirror", mirror);
            SetObjectArray(switcher, "carPrefabs", LoadCarPrefabs());
        }

        static GameObject[] LoadCarPrefabs()
        {
            var prefabs = new List<GameObject>(DrivableCarPaths.Length);
            foreach (string path in DrivableCarPaths)
            {
                // Keep all original mount definitions, but restrict the default cycling list.
                var model = System.IO.Path.GetFileNameWithoutExtension(path);
                if (model == "Motorbike" || model == "Truck" || model == "PG86_Stock" || model == "S34_Stock")
                    continue;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                    Debug.LogWarning($"[RacingTestSceneBuilder] missing car prefab: {path}");
                prefabs.Add(prefab);
            }

            return prefabs.ToArray();
        }

        static Transform SeatOf(PG.CarController car, Transform fallback)
        {
            return car != null && car.FirstPersonCameraPos != null ? car.FirstPersonCameraPos : fallback;
        }

        static void SetBuildScenes(params string[] paths)
        {
            var scenes = new List<EditorBuildSettingsScene>(paths.Length);
            foreach (string path in paths)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                    scenes.Add(new EditorBuildSettingsScene(path, true));
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        static GameObject BuildAiPath()
        {
            var pathObject = new GameObject("AI Path");
            pathObject.transform.position = Vector3.zero;

            var path = pathObject.AddComponent<PG.AIPath>();
            path.LoopedPath = true;
            path.MaxSpeedLimit = 55f;

            var waypoints = new List<Transform>();
            Vector3[] positions =
            {
                new Vector3(60f, 0f, 10f),
                new Vector3(60f, 0f, 190f),
                new Vector3(10f, 0f, 220f),
                new Vector3(-45f, 0f, 190f),
                new Vector3(-45f, 0f, 10f),
                new Vector3(10f, 0f, -20f)
            };

            var waypointRoot = new GameObject("Waypoints").transform;
            waypointRoot.SetParent(pathObject.transform, false);

            foreach (Vector3 position in positions)
            {
                var point = new GameObject($"WP_{waypoints.Count:00}").transform;
                point.SetParent(waypointRoot, false);
                point.position = position;
                waypoints.Add(point);
            }

            var serialized = new SerializedObject(path);
            SerializedProperty list = serialized.FindProperty("Waypoints");
            list.arraySize = waypoints.Count;

            for (int i = 0; i < waypoints.Count; i++)
            {
                SerializedProperty element = list.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("Point").objectReferenceValue = waypoints[i];
                element.FindPropertyRelative("OvertakeZoneLeft").floatValue = 2f;
                element.FindPropertyRelative("OvertakeZoneRight").floatValue = 2f;
                element.FindPropertyRelative("SpeedLimit").floatValue = 55f;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return pathObject;
        }

        static void SpawnAiCars(GameObject pathObject)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefabPath);
            var config = AssetDatabase.LoadAssetAtPath<PG.BaseAIConfigAsset>(RaceConfigPath);
            var path = pathObject.GetComponent<PG.AIPath>();

            for (int i = 0; i < 3; i++)
            {
                var car = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                car.name = $"AI Car {i + 1}";
                car.transform.SetPositionAndRotation(
                    new Vector3(60f + (i - 1) * 2.4f, 0.3f, 12f + i * 7f),
                    Quaternion.LookRotation(Vector3.forward, Vector3.up));

                var ai = car.AddComponent<PG.RaceAIControl>();
                ai.AIConfigAsset = config;
                ai.AIPath = path;
            }
        }

        // Spawns the AI grid on the race scene's own AIPath, just behind the player start.
        static void SpawnRaceAiCars(Vector3 startPosition, Quaternion startRotation)
        {
            var path = Object.FindObjectOfType<PG.AIPath>();
            if (path == null)
            {
                Debug.LogWarning("[RacingTestSceneBuilder] demo scene has no AIPath; AI cars skipped.");
                return;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefabPath);
            var config = AssetDatabase.LoadAssetAtPath<PG.BaseAIConfigAsset>(RaceConfigPath);

            for (int i = 0; i < 3; i++)
            {
                float lateral = (i - 1) * 3f;
                float behind = 7f + i * 6f;

                var car = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                car.name = $"AI Car {i + 1}";
                car.transform.SetPositionAndRotation(
                    startPosition + startRotation * new Vector3(lateral, 0.05f, -behind),
                    startRotation);

                var ai = car.AddComponent<PG.RaceAIControl>();
                ai.AIConfigAsset = config;
                ai.AIPath = path;
            }
        }

        static void SpawnVolume()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VolumePrefabPath);
            if (prefab == null)
                return;

            PrefabUtility.InstantiatePrefab(prefab);
        }

        static void SetReference(Object target, string propertyName, Object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogError($"[RacingTestSceneBuilder] {target.GetType().Name}.{propertyName} not found");
                return;
            }

            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetVector(Object target, string propertyName, Vector3 value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogError($"[RacingTestSceneBuilder] {target.GetType().Name}.{propertyName} not found");
                return;
            }

            property.vector3Value = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetInt(Object target, string propertyName, int value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogError($"[RacingTestSceneBuilder] {target.GetType().Name}.{propertyName} not found");
                return;
            }

            property.intValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetObjectArray(Object target, string propertyName, Object[] values)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogError($"[RacingTestSceneBuilder] {target.GetType().Name}.{propertyName} not found");
                return;
            }

            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
