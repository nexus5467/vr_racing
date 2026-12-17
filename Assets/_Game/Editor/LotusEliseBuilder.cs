using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace VRRacing.EditorTools
{
    /// <summary>
    /// 一键清洗并装配黑色敞篷莲花 Elise S1（LotusElise_Race.prefab）：
    /// - 复用 Ferrari812_Race.prefab 已调好的 UVCP 物理/漂移/G923/TrueForce/音效/粒子底盘（不动原法拉利资产）；
    /// - 剥离 FBX 内置的 51m 展示地台(SOL01)、假阴影(Layer3)、女驾驶员骨骼(Girl1)、软顶棚(Layer10 -> 敞篷)；
    /// - 替换为全套 URP Lit 曜石黑金属漆 / 哑光内饰 / 铝合金轮毂 / 透明防影玻璃 / 发光车灯材质；
    /// - 自动对齐 4 轮轴心与 WheelCollider、绑定 G923 随动方向盘、配置 VR 座舱视点与后视镜挂点；
    /// - 自动写入当前场景 PlayerVehicleSwitcher.carPrefabs[1]（按 C 或方向盘 L3 与法拉利一键互切）。
    /// </summary>
    public static class LotusEliseBuilder
    {
        const string DonorFerrariPrefabPath = "Assets/_Import/Ferrari812/Ferrari812_Race.prefab";
        const string LotusRootDir = "Assets/_Game/Vehicles/LotusElise";
        const string LotusFbxPath = LotusRootDir + "/LotusElise.fbx";
        const string LotusTexDir = LotusRootDir + "/Textures";
        const string LotusMatDir = LotusRootDir + "/Materials";
        const string LotusPrefabPath = LotusRootDir + "/LotusElise_Race.prefab";

        [MenuItem("VR Racing/Vehicles/Build Black Convertible Lotus Elise (Prefab + Switcher)")]
        public static void BuildBlackConvertibleLotusElise()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[LotusBuilder] 请退出 Play 模式后再执行装配。");
                return;
            }

            if (!File.Exists(LotusFbxPath))
            {
                Debug.LogError($"[LotusBuilder] 未找到模型文件：{LotusFbxPath}");
                return;
            }

            GameObject donorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DonorFerrariPrefabPath);
            if (donorPrefab == null)
            {
                Debug.LogError($"[LotusBuilder] 未找到基础底盘 Prefab：{DonorFerrariPrefabPath}");
                return;
            }

            // 1. 清洗 FBX 导入设置（关掉内置相机/灯光/女驾驶员 60 根骨骼动画）
            ConfigureFbxImporter();

            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(LotusFbxPath);
            if (fbxAsset == null)
            {
                Debug.LogError($"[LotusBuilder] 无法加载 FBX：{LotusFbxPath}");
                return;
            }

            // 2. 创建/更新全套黑色敞篷 URP 材质
            var mats = BuildUrpMaterials();

            // 3. 实例化底盘并替换视觉、车轮、方向盘、碰撞体、座舱挂点
            GameObject root = null;
            try
            {
                root = (GameObject)PrefabUtility.InstantiatePrefab(donorPrefab);
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                root.name = "LotusElise_Race";
                root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                root.transform.localScale = Vector3.one;

                // 提取原法拉利底盘里的 2 盏无阴影聚光大灯，放到莲花大灯位置
                Transform lightsRoot = new GameObject("Lotus_Lights").transform;
                lightsRoot.SetParent(root.transform, false);
                ExtractDonorHeadlights(root.transform, lightsRoot);

                // 删除法拉利外观、碰撞体和旧 UVCP 空 View 骨架
                DestroyChildIfExists(root.transform, "Fer_Visual");
                DestroyChildIfExists(root.transform, "Fer_Colliders");
                DestroyChildIfExists(root.transform, "View");

                // 实例化莲花 FBX（车头原本朝 -Z，绕 Y 转 180° 对齐 Unity +Z 车头）
                GameObject visualRoot = new GameObject("Lotus_Visual");
                visualRoot.transform.SetParent(root.transform, false);
                visualRoot.transform.localPosition = Vector3.zero;
                visualRoot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                visualRoot.transform.localScale = Vector3.one;

                GameObject fbxInstance = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, visualRoot.transform);
                PrefabUtility.UnpackPrefabInstance(fbxInstance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                fbxInstance.name = "Lotus_Model";
                fbxInstance.transform.localPosition = Vector3.zero;
                fbxInstance.transform.localRotation = Quaternion.identity;
                fbxInstance.transform.localScale = Vector3.one;

                // 剥离杂物（展示厅地台 SOL01、假地影 Layer3、女驾驶员 Girl1、敞篷拆掉软顶 Layer10）
                StripJunkAndRoof(fbxInstance.transform);

                // 定位 4 个独立轮子与方向盘
                var wheelMeshes = new List<Transform>();
                Transform steerWheelMesh = null;
                MeshRenderer layer1Mr = null;
                MeshRenderer layer6Mr = null;
                MeshRenderer layer5Mr = null;

                foreach (Transform child in fbxInstance.GetComponentsInChildren<Transform>(true))
                {
                    string shortName = StripNamespace(child.name);
                    if (shortName.Equals("Layer2", StringComparison.OrdinalIgnoreCase) ||
                        shortName.Equals("Layer16", StringComparison.OrdinalIgnoreCase) ||
                        shortName.Equals("Layer17", StringComparison.OrdinalIgnoreCase) ||
                        shortName.Equals("Layer18", StringComparison.OrdinalIgnoreCase))
                    {
                        wheelMeshes.Add(child);
                    }
                    else if (shortName.Equals("Layer12", StringComparison.OrdinalIgnoreCase))
                    {
                        steerWheelMesh = child;
                    }
                    else if (shortName.Equals("Layer1", StringComparison.OrdinalIgnoreCase))
                    {
                        layer1Mr = child.GetComponent<MeshRenderer>();
                    }
                    else if (shortName.Equals("Layer6", StringComparison.OrdinalIgnoreCase))
                    {
                        layer6Mr = child.GetComponent<MeshRenderer>();
                    }
                    else if (shortName.Equals("Layer5", StringComparison.OrdinalIgnoreCase))
                    {
                        layer5Mr = child.GetComponent<MeshRenderer>();
                    }
                }

                // 替换全车 URP 材质（轮胎用 M_Lotus_Tire，车身/内饰黑件用 M_Lotus_TrimBlack）
                var wheelSet = new HashSet<Transform>(wheelMeshes);
                foreach (MeshRenderer mr in fbxInstance.GetComponentsInChildren<MeshRenderer>(true))
                {
                    bool isWheel = wheelSet.Contains(mr.transform);
                    ApplyUrpMaterials(mr, mats, isWheel);
                }

                // 绑定 4 轮到 UVCP Wheels/FL, FR, RL, RR（按车体局部象限几何识别，100% 防左右反）
                int wiredWheels = WireWheels(root.transform, wheelMeshes);

                // 绑定独立方向盘到 CarController.SteerWheel（带 11.4° 转向柱倾角）
                var car = root.GetComponent<PG.CarController>();
                Transform steerPivot = WireSteeringWheel(root.transform, steerWheelMesh);
                if (car != null)
                {
                    car.VehicleName = "LotusElise_Convertible";
                    if (steerPivot != null)
                    {
                        car.SteerWheel = steerPivot;
                        car.SteerWheelMaxAngle = 180f;
                    }

                    // 刷新 BaseViews，保证座舱内外 VehicleIsVisible 始终有效、车轮正常转动且无空引用
                    var baseViews = new List<MeshRenderer>();
                    if (layer1Mr != null) baseViews.Add(layer1Mr);
                    if (layer6Mr != null) baseViews.Add(layer6Mr);
                    if (layer5Mr != null) baseViews.Add(layer5Mr);
                    car.BaseViews = baseViews.ToArray();
                }

                // 防止 VehicleDamageController.Start() 对 40 万面高模调用 m.mesh 导致运行时克隆卡顿
                ConfigureDamageIgnore(root);

                // 构建贴合莲花 Elise (3.99m x 1.76m) 尺寸的多盒体底盘碰撞体（离地间隙 0.24m 防磕坡）
                BuildLotusColliders(root.transform);

                // 调整质心 COM 与 VR 第一人称座舱视点 / HUD / 中央后视镜挂点
                ConfigureCockpitAndCom(root.transform);

                // 确保 Rigidbody 插值开启（PCVR 90Hz 零抖动）
                var rb = root.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                }

                // 保存 Prefab
                EnsureFolder(LotusRootDir);
                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, LotusPrefabPath);
                AssetDatabase.SaveAssets();

                // 自动注册到当前场景 PlayerVehicleSwitcher.carPrefabs[1]
                bool switcherUpdated = RegisterInSceneVehicleSwitcher(savedPrefab);

                Debug.Log(
                    $"[LotusBuilder] 黑色敞篷莲花 Elise 装配完成：{LotusPrefabPath}\n" +
                    $"  已绑定车轮={wiredWheels}/4，方向盘={(steerPivot != null ? "OK" : "未找到")}，软顶已移除（敞篷），车漆=曜石金属黑。\n" +
                    $"  PlayerVehicleSwitcher 挂载={(switcherUpdated ? "已写入 carPrefabs[1]（进 Play 按 C 或方向盘 L3 即可与法拉利无缝切换，请 Ctrl+S 保存场景！）" : "当前场景未找到 PlayerVehicleSwitcher，可手动拖入 carPrefabs")}。");
            }
            finally
            {
                if (root != null)
                    UnityEngine.Object.DestroyImmediate(root);
            }
        }

        static void ConfigureFbxImporter()
        {
            var mi = AssetImporter.GetAtPath(LotusFbxPath) as ModelImporter;
            if (mi == null) return;

            bool dirty = false;
            if (mi.importCameras) { mi.importCameras = false; dirty = true; }
            if (mi.importLights) { mi.importLights = false; dirty = true; }
            if (mi.importAnimation) { mi.importAnimation = false; dirty = true; }
            if (mi.animationType != ModelImporterAnimationType.None) { mi.animationType = ModelImporterAnimationType.None; dirty = true; }
            if (mi.importBlendShapes) { mi.importBlendShapes = false; dirty = true; }
            if (mi.isReadable) { mi.isReadable = false; dirty = true; }
            if (mi.meshCompression != ModelImporterMeshCompression.Low) { mi.meshCompression = ModelImporterMeshCompression.Low; dirty = true; }
            if (mi.meshOptimizationFlags != MeshOptimizationFlags.Everything) { mi.meshOptimizationFlags = MeshOptimizationFlags.Everything; dirty = true; }
            if (mi.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription)
            {
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                dirty = true;
            }

            if (dirty)
                mi.SaveAndReimport();
        }

        struct LotusMaterialSet
        {
            public Material PaintBlack;
            public Material TrimBlack;
            public Material Tire;
            public Material InteriorGrey;
            public Material Chrome;
            public Material Glass;
            public Material Mirror;
            public Material Logo;
            public Material Plaque;
            public Material Headlight;
            public Material TaillightRed;
            public Material TurnAmber;
        }

        static LotusMaterialSet BuildUrpMaterials()
        {
            EnsureFolder(LotusMatDir);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
                throw new InvalidOperationException("未找到 Universal Render Pipeline/Lit Shader。");

            Texture2D logoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(LotusTexDir + "/logo.png");
            Texture2D plaqueTex = AssetDatabase.LoadAssetAtPath<Texture2D>(LotusTexDir + "/plaque.jpeg");

            var set = new LotusMaterialSet
            {
                // 曜石金属黑车漆：低金属度 + 高清漆光滑度（URP 金属流下 F0 菲涅尔反射最饱满，霓虹/星河倒影清晰锐利）
                PaintBlack = CreateOrUpdateLitMat(
                    LotusMatDir + "/M_Lotus_PaintBlack.mat", urpLit,
                    new Color(0.018f, 0.020f, 0.026f, 1f), metallic: 0.15f, smoothness: 0.94f),

                // 哑光缎面黑内饰/饰条/方向盘/座椅
                TrimBlack = CreateOrUpdateLitMat(
                    LotusMatDir + "/M_Lotus_TrimBlack.mat", urpLit,
                    new Color(0.055f, 0.058f, 0.065f, 1f), metallic: 0.08f, smoothness: 0.28f),

                // 哑光轮胎橡胶
                Tire = CreateOrUpdateLitMat(
                    LotusMatDir + "/M_Lotus_Tire.mat", urpLit,
                    new Color(0.045f, 0.045f, 0.048f, 1f), metallic: 0.0f, smoothness: 0.14f),

                // 莲花标志性拉丝暗灰铝合金座舱饰件
                InteriorGrey = CreateOrUpdateLitMat(
                    LotusMatDir + "/M_Lotus_InteriorGrey.mat", urpLit,
                    new Color(0.28f, 0.30f, 0.33f, 1f), metallic: 0.45f, smoothness: 0.58f),

                // 亮银铝合金轮毂与镀铬件（黑车配亮银轮毂对比度极佳）
                Chrome = CreateOrUpdateLitMat(
                    LotusMatDir + "/M_Lotus_Chrome.mat", urpLit,
                    new Color(0.82f, 0.84f, 0.88f, 1f), metallic: 0.94f, smoothness: 0.88f),

                // 镜面材质
                Mirror = CreateOrUpdateLitMat(
                    LotusMatDir + "/M_Lotus_Mirror.mat", urpLit,
                    new Color(0.82f, 0.86f, 0.90f, 1f), metallic: 1.0f, smoothness: 0.98f),

                // 车标与方向盘标
                Logo = CreateOrUpdateLitMat(
                    LotusMatDir + "/M_Lotus_Logo.mat", urpLit,
                    Color.white, metallic: 0.25f, smoothness: 0.82f, baseMap: logoTex),

                // 车牌
                Plaque = CreateOrUpdateLitMat(
                    LotusMatDir + "/M_Lotus_Plaque.mat", urpLit,
                    Color.white, metallic: 0.10f, smoothness: 0.55f, baseMap: plaqueTex),

                // 发光前大灯（冷白氙气感）
                Headlight = CreateOrUpdateLitMat(
                    LotusMatDir + "/M_Lotus_Headlight.mat", urpLit,
                    new Color(0.95f, 0.97f, 1.0f, 1f), metallic: 0.1f, smoothness: 0.92f,
                    emission: new Color(2.4f, 2.5f, 2.8f, 1f)),

                // 发光红尾灯/高位刹车灯
                TaillightRed = CreateOrUpdateLitMat(
                    LotusMatDir + "/M_Lotus_TaillightRed.mat", urpLit,
                    new Color(0.65f, 0.02f, 0.02f, 1f), metallic: 0.1f, smoothness: 0.88f,
                    emission: new Color(2.2f, 0.06f, 0.04f, 1f)),

                // 琥珀色转向灯/侧标灯
                TurnAmber = CreateOrUpdateLitMat(
                    LotusMatDir + "/M_Lotus_TurnAmber.mat", urpLit,
                    new Color(0.90f, 0.45f, 0.05f, 1f), metallic: 0.1f, smoothness: 0.85f,
                    emission: new Color(0.65f, 0.28f, 0.02f, 1f)),

                // 高透清澈汽车风挡玻璃（URP Transparent + 禁用投影避免把座舱变黑）
                Glass = CreateOrUpdateGlassMat(LotusMatDir + "/M_Lotus_Glass.mat", urpLit)
            };

            AssetDatabase.SaveAssets();
            return set;
        }

        static Material CreateOrUpdateLitMat(
            string path, Shader shader, Color baseColor, float metallic, float smoothness,
            Texture2D baseMap = null, Color? emission = null)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_Cull", 2f);
            mat.SetFloat("_ZWrite", 1f);
            mat.SetInt("_SrcBlend", (int)BlendMode.One);
            mat.SetInt("_DstBlend", (int)BlendMode.Zero);
            mat.SetFloat("_WorkflowMode", 1f); // Metallic
            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_Color", baseColor);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_EnvironmentReflections", 1f);
            mat.SetFloat("_SpecularHighlights", 1f);
            mat.SetTexture("_BaseMap", baseMap);
            mat.SetTexture("_MainTex", baseMap);
            mat.SetOverrideTag("RenderType", "Opaque");
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = -1;

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material CreateOrUpdateGlassMat(string path, Shader shader)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            var glassTint = new Color(0.08f, 0.11f, 0.14f, 0.20f);
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 0f);   // Alpha
            mat.SetFloat("_BlendModePreserveSpecular", 1f);
            mat.SetFloat("_Cull", 2f);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.One);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
            mat.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetColor("_BaseColor", glassTint);
            mat.SetColor("_Color", glassTint);
            mat.SetFloat("_Metallic", 0.0f);
            mat.SetFloat("_Smoothness", 0.96f);
            mat.SetFloat("_EnvironmentReflections", 1f);
            mat.SetFloat("_SpecularHighlights", 1f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetShaderPassEnabled("ShadowCaster", false);
            mat.SetShaderPassEnabled("DepthOnly", false);
            mat.renderQueue = (int)RenderQueue.Transparent;

            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void ApplyUrpMaterials(MeshRenderer mr, LotusMaterialSet mats, bool isWheel)
        {
            Material[] src = mr.sharedMaterials;
            if (src == null || src.Length == 0) return;

            var dst = new Material[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                string n = src[i] != null ? src[i].name.ToLowerInvariant() : "";
                if (n.Contains("carros")) dst[i] = mats.PaintBlack;
                else if (n.Contains("verre")) dst[i] = mats.Glass;
                else if (n.Contains("mirroir")) dst[i] = mats.Mirror;
                else if (n.Contains("chrome")) dst[i] = mats.Chrome;
                else if (n.Contains("gris")) dst[i] = mats.InteriorGrey;
                else if (n.Contains("logo") || n.Contains("ecusson")) dst[i] = mats.Logo;
                else if (n.Contains("plaque")) dst[i] = mats.Plaque;
                else if (n.Contains("lamp-avant")) dst[i] = mats.Headlight;
                else if (n.Contains("lamp-arr-orange") || n.Contains("feu-2")) dst[i] = mats.TurnAmber;
                else if (n.Contains("lamp-arr") || n.Contains("feu")) dst[i] = mats.TaillightRed;
                else if (n.Contains("black")) dst[i] = isWheel ? mats.Tire : mats.TrimBlack;
                else dst[i] = mats.TrimBlack;
            }
            mr.sharedMaterials = dst;
        }

        static void StripJunkAndRoof(Transform fbxRoot)
        {
            var toDestroy = new List<GameObject>();
            foreach (Transform t in fbxRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t == fbxRoot) continue;
                string sn = StripNamespace(t.name);
                if (sn.IndexOf("SOL01", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sn.IndexOf("Girl1", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sn.Equals("Layer3", StringComparison.OrdinalIgnoreCase) ||   // 假阴影面片
                    sn.Equals("Layer10", StringComparison.OrdinalIgnoreCase) ||  // 敞篷：移除软顶棚
                    sn.IndexOf("Bone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    t.GetComponent<Camera>() != null ||
                    t.GetComponent<Light>() != null ||
                    t.GetComponent<SkinnedMeshRenderer>() != null)
                {
                    toDestroy.Add(t.gameObject);
                }
            }

            foreach (GameObject go in toDestroy)
            {
                if (go != null)
                    UnityEngine.Object.DestroyImmediate(go);
            }

            foreach (Animator anim in fbxRoot.GetComponentsInChildren<Animator>(true))
                UnityEngine.Object.DestroyImmediate(anim);
        }

        static int WireWheels(Transform carRoot, List<Transform> wheelMeshes)
        {
            Transform wheelsParent = carRoot.Find("Wheels");
            if (wheelsParent == null || wheelMeshes.Count == 0)
            {
                Debug.LogWarning($"[LotusBuilder] 车轮装配跳过：Wheels={wheelsParent != null}, foundMeshes={wheelMeshes.Count}");
                return 0;
            }

            int wired = 0;
            foreach (Transform wm in wheelMeshes)
            {
                Vector3 carLocal = carRoot.InverseTransformPoint(wm.position);
                bool isLeft = carLocal.x < 0f;
                bool isFront = carLocal.z > 0f;
                string slotName = isFront ? (isLeft ? "FL" : "FR") : (isLeft ? "RL" : "RR");

                Transform wheelSlot = wheelsParent.Find(slotName);
                if (wheelSlot == null)
                {
                    Debug.LogWarning($"[LotusBuilder] 未找到轮位 {slotName}");
                    continue;
                }

                // 对齐 WheelCollider 位置与莲花轮毂半径 (0.36m)，保留法拉利已调好的弹簧/阻尼/摩擦曲线
                wheelSlot.localPosition = new Vector3(carLocal.x, 0.35f, carLocal.z);
                wheelSlot.localRotation = Quaternion.identity;

                var wc = wheelSlot.GetComponent<WheelCollider>();
                if (wc != null)
                {
                    wc.radius = 0.36f;
                    wc.center = new Vector3(0f, 0.08f, 0f);
                }

                var wheelComp = wheelSlot.GetComponent<PG.Wheel>();
                Transform wheelView = wheelComp != null ? wheelComp.WheelView : null;
                Transform wheelHub = wheelComp != null ? wheelComp.WheelHub : null;

                if (wheelHub != null)
                {
                    // 清空旧法拉利刹车钳网格，保留空节点防空引用
                    ClearChildren(wheelHub);
                    foreach (var r in wheelHub.GetComponents<Renderer>()) UnityEngine.Object.DestroyImmediate(r);
                    foreach (var mf in wheelHub.GetComponents<MeshFilter>()) UnityEngine.Object.DestroyImmediate(mf);
                }

                if (wheelView == null)
                {
                    var wvGo = new GameObject("WheelView");
                    wvGo.transform.SetParent(wheelSlot, false);
                    wheelView = wvGo.transform;
                    if (wheelComp != null) wheelComp.WheelView = wheelView;
                }
                else
                {
                    ClearChildren(wheelView);
                    foreach (var r in wheelView.GetComponents<Renderer>()) UnityEngine.Object.DestroyImmediate(r);
                    foreach (var mf in wheelView.GetComponents<MeshFilter>()) UnityEngine.Object.DestroyImmediate(mf);
                }

                wheelView.localPosition = Vector3.zero;
                wheelView.localRotation = Quaternion.identity;
                wheelView.localScale = Vector3.one;

                // 以 worldPositionStays=true 挂入 WheelView，自动保留左右轮毂朝外的准确旋向，同时滚动轴严格对齐 +X
                wm.SetParent(wheelView, true);
                wm.name = $"Lotus_Wheel_{slotName}";
                wm.localPosition = Vector3.zero;
                wired++;
            }

            return wired;
        }

        static Transform WireSteeringWheel(Transform carRoot, Transform steerMesh)
        {
            if (steerMesh == null) return null;

            Vector3 pivotLocalPos = carRoot.InverseTransformPoint(steerMesh.position);
            var pivotGo = new GameObject("Lotus_SteerWheel");
            pivotGo.transform.SetParent(carRoot, false);
            pivotGo.transform.localPosition = pivotLocalPos;
            // CarController.FixedUpdate 会覆盖 SteerWheel.localRotation 为 AngleAxis(StartX, right) * AngleAxis(angle, back)
            // 莲花 FBX 原始 R=(-11.4,0,0)，车体转 180° 后转向柱倾角为 +11.4°
            pivotGo.transform.localRotation = Quaternion.Euler(11.4f, 0f, 0f);
            pivotGo.transform.localScale = Vector3.one;

            steerMesh.SetParent(pivotGo.transform, true);
            steerMesh.name = "Lotus_SteerWheel_Mesh";
            return pivotGo.transform;
        }

        static void ExtractDonorHeadlights(Transform carRoot, Transform lightsRoot)
        {
            Transform view = carRoot.Find("View");
            if (view == null) return;

            var spots = view.GetComponentsInChildren<Light>(true);
            int idx = 0;
            foreach (Light l in spots)
            {
                if (l.type != LightType.Spot) continue;
                Transform lt = l.transform;
                lt.SetParent(lightsRoot, false);
                bool isLeft = (idx % 2 == 0);
                lt.name = isLeft ? "Headlight_L" : "Headlight_R";
                lt.localPosition = new Vector3(isLeft ? -0.62f : 0.62f, 0.56f, 1.76f);
                lt.localRotation = Quaternion.Euler(4f, 0f, 0f);
                l.shadows = LightShadows.None;
                idx++;
                if (idx >= 2) break;
            }
        }

        static void ConfigureDamageIgnore(GameObject root)
        {
            var dmg = root.GetComponent<PG.VehicleDamageController>();
            if (dmg == null) return;

            dmg.IgnoreDeformMeshes.Clear();
            dmg.IgnoreDeformColliders.Clear();
            dmg.IgnoreFindInChildsMeshesAndColliders.Clear();

            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                dmg.IgnoreDeformMeshes.Add(mf);

            Transform visual = root.transform.Find("Lotus_Visual");
            if (visual != null) dmg.IgnoreFindInChildsMeshesAndColliders.Add(visual);
            Transform wheels = root.transform.Find("Wheels");
            if (wheels != null) dmg.IgnoreFindInChildsMeshesAndColliders.Add(wheels);
        }

        static void BuildLotusColliders(Transform carRoot)
        {
            var colRoot = new GameObject("Lotus_Colliders");
            colRoot.transform.SetParent(carRoot, false);

            // 实测莲花 Elise 车身尺寸：长 3.99m (Z:-1.99..+1.99)，宽 1.85m，底盘离地 0.24m 防磕斜拉桥坡道
            AddBoxCollider(colRoot.transform, "B0_ChassisMain", new Vector3(0f, 0.50f, 0.00f), new Vector3(1.74f, 0.52f, 3.84f));
            AddBoxCollider(colRoot.transform, "B1_Nose",        new Vector3(0f, 0.42f, 1.42f), new Vector3(1.62f, 0.36f, 1.08f));
            AddBoxCollider(colRoot.transform, "B2_RearDeck",    new Vector3(0f, 0.78f, -1.10f), new Vector3(1.68f, 0.40f, 1.48f));
            AddBoxCollider(colRoot.transform, "B3_Windshield",  new Vector3(0f, 0.96f, 0.42f), new Vector3(1.38f, 0.42f, 0.72f));
        }

        static void AddBoxCollider(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var bc = go.AddComponent<BoxCollider>();
            bc.center = center;
            bc.size = size;
        }

        static void ConfigureCockpitAndCom(Transform carRoot)
        {
            Transform com = carRoot.Find("COM");
            if (com != null)
                com.localPosition = new Vector3(0f, 0.22f, -0.05f);

            Transform fp = carRoot.Find("FirstPerson_CameraPos");
            if (fp != null)
            {
                // 方向盘中心 (-0.302, 0.713, +0.438)，座椅靠背 Z≈-0.18，前风挡上沿 Y=1.16
                // 眼位设在 (-0.305, 0.99, -0.05)：正对方向盘中心、畅通前视且完全敞篷观星
                fp.localPosition = new Vector3(-0.305f, 0.99f, -0.05f);
                fp.localRotation = Quaternion.identity;

                Transform playerTarget = fp.Find(CockpitMounts.PlayerTargetName);
                if (playerTarget != null)
                {
                    playerTarget.localPosition = Vector3.zero;
                    playerTarget.localRotation = Quaternion.identity;
                }

                Transform hudMount = fp.Find(CockpitMounts.HudMountName);
                if (hudMount != null)
                {
                    hudMount.localPosition = new Vector3(-0.32f, -0.12f, 0.56f);
                    hudMount.localRotation = Quaternion.identity;
                }

                Transform mirrorMount = fp.Find(CockpitMounts.MirrorMountName);
                if (mirrorMount != null)
                {
                    // 精确落在莲花 Elise 中央后视镜坐标 (0.00, 1.076, +0.234)
                    mirrorMount.localPosition = new Vector3(0.305f, 0.086f, 0.284f);
                    mirrorMount.localRotation = Quaternion.identity;
                }
            }
        }

        static bool RegisterInSceneVehicleSwitcher(GameObject lotusPrefab)
        {
            if (lotusPrefab == null) return false;
            var switcher = UnityEngine.Object.FindObjectOfType<PlayerVehicleSwitcher>(true);
            if (switcher == null) return false;

            var so = new SerializedObject(switcher);
            SerializedProperty arr = so.FindProperty("carPrefabs");
            if (arr == null || !arr.isArray) return false;

            // 先检查是否已存在，若已存在则确保在索引 1（紧跟法拉利 [0]）
            int existingIdx = -1;
            for (int i = 0; i < arr.arraySize; i++)
            {
                if (arr.GetArrayElementAtIndex(i).objectReferenceValue == lotusPrefab)
                {
                    existingIdx = i;
                    break;
                }
            }

            if (existingIdx == 1)
            {
                return true;
            }
            if (existingIdx > 1)
            {
                arr.MoveArrayElement(existingIdx, 1);
            }
            else if (existingIdx == -1)
            {
                int insertAt = arr.arraySize >= 1 ? 1 : 0;
                arr.InsertArrayElementAtIndex(insertAt);
                arr.GetArrayElementAtIndex(insertAt).objectReferenceValue = lotusPrefab;
            }

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(switcher);
            EditorSceneManager.MarkSceneDirty(switcher.gameObject.scene);
            return true;
        }

        static void DestroyChildIfExists(Transform parent, string name)
        {
            Transform t = parent.Find(name);
            if (t != null)
                UnityEngine.Object.DestroyImmediate(t.gameObject);
        }

        static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(parent.GetChild(i).gameObject);
        }

        static string StripNamespace(string name)
        {
            int colon = name.LastIndexOf(':');
            return colon >= 0 ? name.Substring(colon + 1) : name;
        }

        static void EnsureFolder(string assetPath)
        {
            string[] parts = assetPath.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
