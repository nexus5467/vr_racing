using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace VRRacing.EditorTools
{
    /// <summary>
    /// PCVR P1 专项优化工具集（全部位于菜单 VR Racing/Optimize/ 下）。
    /// 设计原则：只读审计零删改；所有烘焙/清理工具均幂等、不破坏磁盘材质归零红线，配合 Git 随时一键回滚。
    /// </summary>
    public static class PcvrOptimizationTools
    {
        static readonly string[] OfficialPcvrScenes =
        {
            "Assets/Scenes/RaceTest_NewTrack_2500.unity",
            "Assets/Scenes/Bridge_Standalone.unity",
            "Assets/Scenes/Ocean_Tunnel_Track.unity"
        };

        const string BridgeSkyMatPath = "Assets/_Game/Environment/NewTrack/BridgeExt/Materials/M_BridgeSky.mat";
        const string BridgeSkyTexPath = "Assets/_Game/Environment/NewTrack/BridgeExt/Textures/BridgeSky_Static_HDR.exr";
        const string LegacyBridgeSkyCubePath = "Assets/_Game/Environment/NewTrack/BridgeExt/Textures/Cubemap_BridgeSky_Static.asset";
        const string BridgeSkyBakerShaderPath = "Assets/_Game/Editor/Shaders/BridgeSkyBaker.shader";
        const string BakedPillarsDir = "Assets/_Game/Environment/NewTrack/StoneForest/BakedPillars";
        const string CityRouteAssetPath = "Assets/_Game/Resources/CityRaceRoute.asset";
        const string CityMergedWallMeshPath = "Assets/_Game/Environment/NewTrack/CityStreet/Meshes/City_AirWalls_Merged.asset";
        const string FerrariPrefabPath = "Assets/_Import/Ferrari812/Ferrari812_Race.prefab";
        const string FerrariAiVariantPath = "Assets/_Game/Vehicles/Ferrari812/Ferrari812_AI.prefab";

        // ====================================================================
        // 1. 只读未用资产依赖白名单审计
        // ====================================================================
        [MenuItem("VR Racing/Optimize/1. Audit Unused Assets (Read-Only Report)")]
        public static void AuditUnusedAssets()
        {
            var roots = new List<string>(OfficialPcvrScenes);

            // 任何 Resources 文件夹内的资产都会被 Unity 无条件打包，加入白名单
            foreach (string guid in AssetDatabase.FindAssets("", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.IndexOf("/Resources/", StringComparison.OrdinalIgnoreCase) >= 0 && !AssetDatabase.IsValidFolder(path))
                    roots.Add(path);
            }

            // 管线配置、Settings、XR 设置也加入依赖根
            foreach (string folder in new[] { "Assets/Settings", "Assets/XR", "Assets/XRI" })
            {
                if (!AssetDatabase.IsValidFolder(folder)) continue;
                foreach (string guid in AssetDatabase.FindAssets("", new[] { folder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!AssetDatabase.IsValidFolder(path))
                        roots.Add(path);
                }
            }

            EditorUtility.DisplayProgressBar("PCVR 资产依赖审计", "正在扫描三大正式场景的完整依赖树...", 0.25f);
            string[] deps = AssetDatabase.GetDependencies(roots.ToArray(), true);
            var used = new HashSet<string>(deps, StringComparer.OrdinalIgnoreCase);
            foreach (string r in roots) used.Add(r);

            var unusedFiles = new List<(string path, long bytes, string topFolder)>();
            long totalUnusedBytes = 0;

            string[] allGuids = AssetDatabase.FindAssets("", new[] { "Assets" });
            for (int i = 0; i < allGuids.Length; i++)
            {
                if (i % 500 == 0)
                    EditorUtility.DisplayProgressBar("PCVR 资产依赖审计", $"正在核对资产 {i}/{allGuids.Length}...", 0.25f + 0.7f * i / Mathf.Max(1, allGuids.Length));

                string path = AssetDatabase.GUIDToAssetPath(allGuids[i]);
                if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path))
                    continue;

                if (used.Contains(path))
                    continue;

                // 脚本、Shader、插件、Editor、字体模板默认不列为“冗余大资产”
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext == ".cs" || ext == ".asmdef" || ext == ".shader" || ext == ".hlsl" || ext == ".cginc" || ext == ".dll")
                    continue;
                if (path.Contains("/Editor/") || path.StartsWith("Assets/Plugins/", StringComparison.OrdinalIgnoreCase) ||
                    path.StartsWith("Assets/Settings/", StringComparison.OrdinalIgnoreCase) ||
                    path.StartsWith("Assets/XR/", StringComparison.OrdinalIgnoreCase))
                    continue;

                string fullPath = Path.GetFullPath(path);
                if (!File.Exists(fullPath)) continue;
                long size = new FileInfo(fullPath).Length;
                totalUnusedBytes += size;

                string[] parts = path.Split('/');
                string topFolder = parts.Length > 1 ? parts[1] : "(root)";
                unusedFiles.Add((path, size, topFolder));
            }

            EditorUtility.ClearProgressBar();

            var sb = new StringBuilder(16384);
            sb.AppendLine("# PCVR 正式三场景未引用资产只读审计报告");
            sb.AppendLine();
            sb.AppendLine($"> 生成时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}  ");
            sb.AppendLine($"> 审计白名单根场景：{string.Join("、", OfficialPcvrScenes)} + `Resources/` + `Settings/` + `XR/`  ");
            sb.AppendLine($"> 活跃依赖资产总数：**{used.Count}** · 未被引用资产数：**{unusedFiles.Count}** · 未引用总占用：**{totalUnusedBytes / (1024.0 * 1024.0):F1} MB**");
            sb.AppendLine();
            sb.AppendLine("## 一、按一级目录汇总（可外移隔离观察）");
            sb.AppendLine();
            sb.AppendLine("| 目录 | 未引用文件数 | 可释放磁盘空间 (MB) |");
            sb.AppendLine("|---|---:|---:|");

            foreach (var grp in unusedFiles
                .GroupBy(x => x.topFolder)
                .OrderByDescending(g => g.Sum(x => x.bytes)))
            {
                double mb = grp.Sum(x => x.bytes) / (1024.0 * 1024.0);
                sb.AppendLine($"| `Assets/{grp.Key}` | {grp.Count()} | {mb:F1} |");
            }

            sb.AppendLine();
            sb.AppendLine("## 二、体积 Top 50 未引用单文件");
            sb.AppendLine();
            sb.AppendLine("| 大小 (MB) | 路径 |");
            sb.AppendLine("|---:|---|");

            foreach (var item in unusedFiles.OrderByDescending(x => x.bytes).Take(50))
            {
                sb.AppendLine($"| {item.bytes / (1024.0 * 1024.0):F2} | `{item.path}` |");
            }

            sb.AppendLine();
            sb.AppendLine("> **安全清理建议**：切勿直接删除；可将上述确认不需要的目录/文件连同 `.meta` 按原相对路径移动到工程外 `D:\\Unity_Backups\\vr_racing_unused_assets\\`，打包并跑通全流程确认无缺图后再清理。");

            string reportPath = Path.GetFullPath("Docs/UnusedAssets_Report.md");
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8);

            Debug.Log($"[PcvrOptimize] 资产依赖审计完成：活跃依赖 {used.Count} 个，未引用 {unusedFiles.Count} 个（共 {totalUnusedBytes / (1024.0 * 1024.0):F1} MB）。报告已写入 Docs/UnusedAssets_Report.md");
            EditorUtility.RevealInFinder(reportPath);
        }

        // ====================================================================
        // 2. 离线烘焙 BridgeSky 静态宇宙星河全景 HDR 贴图（EXR + BC6H 压缩，节省 >95% 天空盒片元算力）
        // ====================================================================
        [MenuItem("VR Racing/Optimize/2. Bake BridgeSky HDR Sky Texture (>90% Sky GPU Save)")]
        public static void BakeBridgeSkyCubemap()
        {
            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(BridgeSkyMatPath);
            if (skyMat == null)
            {
                Debug.LogError($"[PcvrOptimize] 未找到桥天空盒材质：{BridgeSkyMatPath}");
                return;
            }

            Shader bakerShader = AssetDatabase.LoadAssetAtPath<Shader>(BridgeSkyBakerShaderPath);
            if (bakerShader == null)
                bakerShader = Shader.Find("Hidden/VRRacing/BridgeSkyBaker");

            if (bakerShader == null || !bakerShader.isSupported)
            {
                Debug.LogError($"[PcvrOptimize] 未找到或不支持烘焙 Shader：{BridgeSkyBakerShaderPath}。请确认 Console 中无 Shader 编译错误后重试。");
                return;
            }

            const int width = 4096;
            const int height = 2048;
            bool useHalf = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf);
            RenderTextureFormat rtFormat = useHalf ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGBFloat;
            TextureFormat texFormat = useHalf ? TextureFormat.RGBAHalf : TextureFormat.RGBAFloat;

            bool prevAsync = ShaderUtil.allowAsyncCompilation;
            RenderTexture prevActive = RenderTexture.active;
            Material bakeClone = null;
            RenderTexture rt = null;
            Texture2D tex = null;

            try
            {
                // 禁止异步着色器占位（防止 Blit 渲染成青色编译占位色）
                ShaderUtil.allowAsyncCompilation = false;

                bakeClone = new Material(bakerShader);
                bakeClone.CopyPropertiesFromMaterial(skyMat);
                bakeClone.SetFloat("_Blend", 1f);
                bakeClone.SetFloat("_NightAmount", 1f);
                bakeClone.SetFloat("_MeteorAmount", 0f); // 流星保持运行时实时动画，贴图只烘静态星空与行星环
                bakeClone.SetFloat("_UseBakedSky", 0f);

                rt = new RenderTexture(width, height, 0, rtFormat, RenderTextureReadWrite.Linear)
                {
                    useMipMap = false,
                    autoGenerateMips = false,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                rt.Create();

                Graphics.Blit(Texture2D.whiteTexture, rt, bakeClone, 0);

                RenderTexture.active = rt;
                tex = new Texture2D(width, height, texFormat, false, true);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                RenderTexture.active = prevActive;

                // 像素自检 + 上下半球方向校验（地平线上应有高光主弧/星云，地平线下为深海暗色 belowSea）
                Color[] pixels = tex.GetPixels();
                float upperMax = 0f, lowerMax = 0f;
                double upperSum = 0.0, lowerSum = 0.0;
                int upperCount = 0, lowerCount = 0;

                int yLowStart = height * 5 / 100;
                int yLowEnd = height * 45 / 100;
                int yHighStart = height * 55 / 100;
                int yHighEnd = height * 95 / 100;

                for (int y = yLowStart; y < yLowEnd; y += 4)
                {
                    int row = y * width;
                    for (int x = 0; x < width; x += 4)
                    {
                        Color c = pixels[row + x];
                        float lum = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                        if (lum > lowerMax) lowerMax = lum;
                        lowerSum += lum;
                        lowerCount++;
                    }
                }

                for (int y = yHighStart; y < yHighEnd; y += 4)
                {
                    int row = y * width;
                    for (int x = 0; x < width; x += 4)
                    {
                        Color c = pixels[row + x];
                        float lum = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                        if (lum > upperMax) upperMax = lum;
                        upperSum += lum;
                        upperCount++;
                    }
                }

                float upperAvg = upperCount > 0 ? (float)(upperSum / upperCount) : 0f;
                float lowerAvg = lowerCount > 0 ? (float)(lowerSum / lowerCount) : 0f;
                float peakLum = Mathf.Max(upperMax, lowerMax);
                float darkAvg = Mathf.Min(upperAvg, lowerAvg);

                if (peakLum < 0.30f || darkAvg > 0.25f || Mathf.Abs(upperMax - lowerMax) < 0.20f)
                {
                    Debug.LogError(
                        $"[PcvrOptimize] BridgeSky 烘焙像素自检未通过（可能是全灰/全黑/青色占位），已中止写入以避免破坏材质！\n" +
                        $"  upperMax={upperMax:F3}, upperAvg={upperAvg:F3}, lowerMax={lowerMax:F3}, lowerAvg={lowerAvg:F3}");
                    return;
                }

                bool flippedVertically = false;
                if (lowerMax > upperMax)
                {
                    // DX11 RenderTexture ReadPixels 若发生上下翻转，自动把星空翻回上半球（v > 0.5）
                    int halfH = height / 2;
                    for (int y = 0; y < halfH; y++)
                    {
                        int topRow = (height - 1 - y) * width;
                        int botRow = y * width;
                        for (int x = 0; x < width; x++)
                        {
                            Color tmp = pixels[botRow + x];
                            pixels[botRow + x] = pixels[topRow + x];
                            pixels[topRow + x] = tmp;
                        }
                    }
                    tex.SetPixels(pixels);
                    tex.Apply(false, false);
                    flippedVertically = true;
                }

                string texDir = Path.GetDirectoryName(BridgeSkyTexPath);
                if (!string.IsNullOrEmpty(texDir) && !Directory.Exists(texDir))
                    Directory.CreateDirectory(texDir);

                byte[] exrBytes = tex.EncodeToEXR(Texture2D.EXRFlags.CompressZIP);
                File.WriteAllBytes(BridgeSkyTexPath, exrBytes);

                AssetDatabase.ImportAsset(BridgeSkyTexPath, ImportAssetOptions.ForceSynchronousImport);
                var ti = AssetImporter.GetAtPath(BridgeSkyTexPath) as TextureImporter;
                if (ti != null)
                {
                    ti.textureType = TextureImporterType.Default;
                    ti.sRGBTexture = false;
                    ti.mipmapEnabled = false;
                    ti.streamingMipmaps = false;
                    ti.npotScale = TextureImporterNPOTScale.None;
                    ti.maxTextureSize = 4096;
                    ti.wrapModeU = TextureWrapMode.Repeat;
                    ti.wrapModeV = TextureWrapMode.Clamp;
                    ti.filterMode = FilterMode.Bilinear;
                    ti.anisoLevel = 0;
                    ti.textureCompression = TextureImporterCompression.CompressedHQ; // Windows PC 自动使用 BC6H HDR（约 8 MB 显存）
                    ti.SaveAndReimport();
                }

                // 清理旧版失败的 100 MB Cubemap .asset（如存在）
                if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(LegacyBridgeSkyCubePath) != null)
                {
                    AssetDatabase.DeleteAsset(LegacyBridgeSkyCubePath);
                }

                Texture2D bakedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(BridgeSkyTexPath);
                if (bakedTex == null)
                {
                    Debug.LogError($"[PcvrOptimize] 烘焙 EXR 导入失败：{BridgeSkyTexPath}");
                    return;
                }

                // 挂载烘焙后的全景 HDR 贴图并开启快路径，同时确保磁盘 _Blend 保持 0（严守洁净红线）
                skyMat.SetTexture("_BakedSkyTex", bakedTex);
                skyMat.SetFloat("_UseBakedSky", 1f);
                skyMat.EnableKeyword("_USE_BAKED_SKY_CUBEMAP");
                skyMat.SetFloat("_Blend", 0f);
                EditorUtility.SetDirty(skyMat);
                AssetDatabase.SaveAssets();

                double diskMb = exrBytes.Length / (1024.0 * 1024.0);
                Debug.Log(
                    $"[PcvrOptimize] BridgeSky HDR 全景贴图（{width}x{height} EXR, 磁盘 {diskMb:F1} MB, BC6H 显存 ~8 MB）烘焙完成并启用快路径！\n" +
                    $"  像素自检通过：skyPeakLum={peakLum:F2}, belowSeaAvg={darkAvg:F3}, autoFlipY={flippedVertically}；流星保持实时动画，M_BridgeSky._Blend 已归零。");
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = prevAsync;
                RenderTexture.active = prevActive;
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
                if (rt != null)
                {
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }
                if (bakeClone != null) UnityEngine.Object.DestroyImmediate(bakeClone);
            }
        }

        [MenuItem("VR Racing/Optimize/2b. Revert BridgeSky to Live Procedural")]
        public static void RevertBridgeSkyToProcedural()
        {
            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(BridgeSkyMatPath);
            if (skyMat == null) return;
            skyMat.SetFloat("_UseBakedSky", 0f);
            skyMat.DisableKeyword("_USE_BAKED_SKY_CUBEMAP");
            skyMat.SetFloat("_Blend", 0f);
            EditorUtility.SetDirty(skyMat);
            AssetDatabase.SaveAssets();
            Debug.Log("[PcvrOptimize] 已切回 BridgeSky 实时程序化模式（_Blend=0）。");
        }

        // ====================================================================
        // 3. 烘焙 380 根石柱柱面数据到网格 UV2/UV3 + 分块静态合批（恢复 SRP Batcher）
        // ====================================================================
        [MenuItem("VR Racing/Optimize/3. Bake 380 Pillar UVs & Batch (Restore SRP Batcher)")]
        public static void BakeStoneForestPillars()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[PcvrOptimize] 请退出 Play 模式后再执行石柱烘焙。");
                return;
            }

            GameObject root = GameObject.Find("StoneForest_Pillars");
            if (root == null)
            {
                Debug.LogError("[PcvrOptimize] 当前场景未找到 StoneForest_Pillars，请先打开 RaceTest_NewTrack_2500.unity。");
                return;
            }

            PillarCylinderUV[] pillars = root.GetComponentsInChildren<PillarCylinderUV>(true);
            if (pillars.Length == 0)
            {
                Debug.LogWarning("[PcvrOptimize] StoneForest_Pillars 下未找到 PillarCylinderUV（可能已经烘焙过）。");
                return;
            }

            if (!EditorUtility.DisplayDialog(
                "烘焙 380 根石柱恢复 SRP Batcher",
                $"找到 {pillars.Length} 个 PillarCylinderUV 组件。\n" +
                "本操作会将柱轴心/半径/接缝角烘焙进顶点 UV2/UV3，按材质与 220m 网格分块合并，清除所有 MaterialPropertyBlock 并把旧石柱子节点禁用保留（可随时回滚）。继续？",
                "开始烘焙", "取消"))
                return;

            EnsureAssetFolder(BakedPillarsDir);

            // stone_pillars.fbx 默认 isReadable=0，临时开启可读再在 finally 中恢复原状
            var flippedImporters = new List<ModelImporter>();
            var checkedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in pillars)
            {
                var mf = p.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || mf.sharedMesh.isReadable) continue;
                string meshAssetPath = AssetDatabase.GetAssetPath(mf.sharedMesh);
                if (string.IsNullOrEmpty(meshAssetPath) || !checkedPaths.Add(meshAssetPath)) continue;
                var mi = AssetImporter.GetAtPath(meshAssetPath) as ModelImporter;
                if (mi != null && !mi.isReadable)
                {
                    mi.isReadable = true;
                    mi.SaveAndReimport();
                    flippedImporters.Add(mi);
                }
            }

            try
            {
            // 按 (Material, GridX, GridZ) 分组，保留视锥体剔除粒度同时大幅压降 DrawCall
            const float cellSize = 220f;
            var buckets = new Dictionary<(Material mat, int cx, int cz), List<(MeshFilter mf, Transform tf, Vector4 centerRad, float seamRad)>>();
            int skipped = 0;

            foreach (var p in pillars)
            {
                var mf = p.GetComponent<MeshFilter>();
                var mr = p.GetComponent<MeshRenderer>();
                if (mf == null || mr == null || mf.sharedMesh == null || !mr.enabled)
                {
                    skipped++;
                    continue;
                }

                Bounds b = mf.sharedMesh.bounds;
                Vector3 c = p.transform.TransformPoint(b.center);
                Vector3 s = p.transform.lossyScale;
                float radius = 0.5f * (b.size.x * Mathf.Abs(s.x) + b.size.z * Mathf.Abs(s.z)) * 0.5f;
                if (radius < 0.05f) { skipped++; continue; }

                Material mat = mr.sharedMaterial;
                int cx = Mathf.FloorToInt(c.x / cellSize);
                int cz = Mathf.FloorToInt(c.z / cellSize);
                var key = (mat, cx, cz);
                if (!buckets.TryGetValue(key, out var list))
                {
                    list = new List<(MeshFilter, Transform, Vector4, float)>();
                    buckets[key] = list;
                }
                list.Add((mf, p.transform, new Vector4(c.x, c.y, c.z, radius), p.seamAngleDeg * Mathf.Deg2Rad));
            }

            // 清理旧的烘焙容器（幂等支持重跑）
            Transform oldBaked = root.transform.Find("__BakedPillarChunks");
            if (oldBaked != null) Undo.DestroyObjectImmediate(oldBaked.gameObject);

            var bakedContainer = new GameObject("__BakedPillarChunks");
            Undo.RegisterCreatedObjectUndo(bakedContainer, "Bake StoneForest Pillars");
            bakedContainer.transform.SetParent(root.transform, false);
            bakedContainer.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            bakedContainer.transform.localScale = Vector3.one;

            Matrix4x4 worldToContainer = bakedContainer.transform.worldToLocalMatrix;
            int chunkIndex = 0;
            int totalMergedPillars = 0;

            foreach (var kv in buckets)
            {
                Material mat = kv.Key.mat;
                var items = kv.Value;

                var verts = new List<Vector3>(8192);
                var norms = new List<Vector3>(8192);
                var uv1s = new List<Vector4>(8192);
                var uv2s = new List<Vector2>(8192);
                var tris = new List<int>(16384);

                foreach (var item in items)
                {
                    Mesh src = item.mf.sharedMesh;
                    Vector3[] srcV = src.vertices;
                    Vector3[] srcN = src.normals;
                    int[] srcT = src.triangles;
                    bool hasN = srcN != null && srcN.Length == srcV.Length;

                    Matrix4x4 xform = worldToContainer * item.tf.localToWorldMatrix;
                    Matrix4x4 normMat = xform.inverse.transpose;
                    int baseVertex = verts.Count;

                    for (int vi = 0; vi < srcV.Length; vi++)
                    {
                        verts.Add(xform.MultiplyPoint3x4(srcV[vi]));
                        norms.Add(hasN ? normMat.MultiplyVector(srcN[vi]).normalized : Vector3.up);
                        uv1s.Add(item.centerRad);
                        uv2s.Add(new Vector2(item.seamRad, 1f));
                    }

                    for (int ti = 0; ti < srcT.Length; ti++)
                        tris.Add(baseVertex + srcT[ti]);

                    totalMergedPillars++;
                }

                var chunkMesh = new Mesh
                {
                    name = $"Pillars_Baked_{chunkIndex:D2}_{kv.Key.cx}_{kv.Key.cz}",
                    indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
                };
                chunkMesh.SetVertices(verts);
                chunkMesh.SetNormals(norms);
                chunkMesh.SetUVs(1, uv1s);
                chunkMesh.SetUVs(2, uv2s);
                chunkMesh.SetTriangles(tris, 0, true);
                chunkMesh.RecalculateBounds();
                MeshUtility.SetMeshCompression(chunkMesh, ModelImporterMeshCompression.Medium);

                string assetPath = $"{BakedPillarsDir}/{chunkMesh.name}.asset";
                if (AssetDatabase.LoadAssetAtPath<Mesh>(assetPath) != null)
                    AssetDatabase.DeleteAsset(assetPath);
                AssetDatabase.CreateAsset(chunkMesh, assetPath);

                var chunkGo = new GameObject(chunkMesh.name);
                chunkGo.transform.SetParent(bakedContainer.transform, false);
                chunkGo.layer = root.layer;
                GameObjectUtility.SetStaticEditorFlags(
                    chunkGo,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

                chunkGo.AddComponent<MeshFilter>().sharedMesh = chunkMesh;
                var mr = chunkGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;

                chunkIndex++;
            }

            // 禁用旧的 380 个石柱 Renderer 与 PillarCylinderUV，清除 MPB（对象仍保留便于对照或回退）
            foreach (var p in pillars)
            {
                var mr = p.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    Undo.RecordObject(mr, "Disable Legacy Pillar Renderer");
                    mr.SetPropertyBlock(null);
                    mr.enabled = false;
                }
                Undo.RecordObject(p, "Disable PillarCylinderUV");
                p.enabled = false;
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log($"[PcvrOptimize] 石柱烘焙完成：{totalMergedPillars} 根石柱 → {chunkIndex} 个无 MPB 静态分块（跳过 {skipped} 个），已恢复 URP SRP Batcher 与静态合批！请 Ctrl+S 保存场景。");
            }
            finally
            {
                foreach (var mi in flippedImporters)
                {
                    mi.isReadable = false;
                    mi.SaveAndReimport();
                }
            }
        }

        // ====================================================================
        // 4. 离线烘焙城市 AI 路线 + 合并 788 个空气墙为 1 个静态 MeshCollider
        // ====================================================================
        [MenuItem("VR Racing/Optimize/4. Bake City AI Route & Merge 788 AirWalls")]
        public static void BakeCityRouteAndMergeAirWalls()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[PcvrOptimize] 请退出 Play 模式后再执行。");
                return;
            }

            if (!CityRaceManager.BuildRouteFromAirWalls(out List<Vector3> pts, out List<float> speeds))
            {
                Debug.LogError("[PcvrOptimize] 未能在当前场景从 AirWall_* 提取有效路径，请确认已打开 RaceTest_NewTrack_2500.unity 且空气墙尚未删除。");
                return;
            }

            EnsureAssetFolder("Assets/_Game/Resources");

            var routeAsset = AssetDatabase.LoadAssetAtPath<CityRaceRouteAsset>(CityRouteAssetPath);
            if (routeAsset == null)
            {
                routeAsset = ScriptableObject.CreateInstance<CityRaceRouteAsset>();
                AssetDatabase.CreateAsset(routeAsset, CityRouteAssetPath);
            }
            routeAsset.Points = pts.ToArray();
            routeAsset.SpeedLimits = speeds.ToArray();
            EditorUtility.SetDirty(routeAsset);

            // 收集所有激活的 AirWall_* BoxCollider 合并成一个静态 MeshCollider
            var airWalls = new List<BoxCollider>();
            foreach (var go in UnityEngine.Object.FindObjectsOfType<GameObject>(true))
            {
                if (!go.name.StartsWith("AirWall_", StringComparison.Ordinal) || !go.activeInHierarchy)
                    continue;
                var bc = go.GetComponent<BoxCollider>();
                if (bc != null && bc.enabled)
                    airWalls.Add(bc);
            }

            if (airWalls.Count == 0)
            {
                AssetDatabase.SaveAssets();
                Debug.Log($"[PcvrOptimize] 已烘焙离线城市路线（{pts.Count} 点 → {CityRouteAssetPath}），场景中无待合并的 AirWall BoxCollider。");
                return;
            }

            // 用标准立方体几何构建合并碰撞网格（12 三角/块 × 788 ≈ 9456 三角，PhysX BVH 极快）
            var verts = new List<Vector3>(airWalls.Count * 8);
            var tris = new List<int>(airWalls.Count * 36);
            Vector3[] unitCorners =
            {
                new Vector3(-0.5f, -0.5f, -0.5f), new Vector3( 0.5f, -0.5f, -0.5f),
                new Vector3( 0.5f,  0.5f, -0.5f), new Vector3(-0.5f,  0.5f, -0.5f),
                new Vector3(-0.5f, -0.5f,  0.5f), new Vector3( 0.5f, -0.5f,  0.5f),
                new Vector3( 0.5f,  0.5f,  0.5f), new Vector3(-0.5f,  0.5f,  0.5f)
            };
            int[] cubeTris =
            {
                0,2,1, 0,3,2, // back
                4,5,6, 4,6,7, // front
                0,1,5, 0,5,4, // bottom
                3,7,6, 3,6,2, // top
                0,4,7, 0,7,3, // left
                1,2,6, 1,6,5  // right
            };

            int wallLayer = airWalls[0].gameObject.layer;
            PhysicMaterial wallPhysMat = airWalls[0].sharedMaterial;

            foreach (var bc in airWalls)
            {
                int baseV = verts.Count;
                Transform tf = bc.transform;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 localPt = bc.center + Vector3.Scale(unitCorners[c], bc.size);
                    verts.Add(tf.TransformPoint(localPt));
                }
                for (int t = 0; t < cubeTris.Length; t++)
                    tris.Add(baseV + cubeTris[t]);
            }

            var mergedMesh = new Mesh
            {
                name = "City_AirWalls_Merged",
                indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mergedMesh.SetVertices(verts);
            mergedMesh.SetTriangles(tris, 0, true);
            mergedMesh.RecalculateNormals();
            mergedMesh.RecalculateBounds();
            MeshUtility.SetMeshCompression(mergedMesh, ModelImporterMeshCompression.Medium);

            EnsureAssetFolder(Path.GetDirectoryName(CityMergedWallMeshPath).Replace('\\', '/'));
            if (AssetDatabase.LoadAssetAtPath<Mesh>(CityMergedWallMeshPath) != null)
                AssetDatabase.DeleteAsset(CityMergedWallMeshPath);
            AssetDatabase.CreateAsset(mergedMesh, CityMergedWallMeshPath);

            GameObject existingMerged = GameObject.Find("City_AirWalls_MergedCollider");
            if (existingMerged != null) Undo.DestroyObjectImmediate(existingMerged);

            var mergedGo = new GameObject("City_AirWalls_MergedCollider");
            Undo.RegisterCreatedObjectUndo(mergedGo, "Merge City AirWalls");
            mergedGo.layer = wallLayer;
            mergedGo.isStatic = true;
            var mc = mergedGo.AddComponent<MeshCollider>();
            mc.sharedMesh = mergedMesh;
            mc.sharedMaterial = wallPhysMat;

            foreach (var bc in airWalls)
            {
                Undo.RecordObject(bc.gameObject, "Disable Individual AirWall");
                bc.gameObject.SetActive(false);
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log($"[PcvrOptimize] 离线城市路线（{pts.Count} 点 → {CityRouteAssetPath}）已烘焙，{airWalls.Count} 个 AirWall BoxCollider 已合并为 1 个静态 MeshCollider！请 Ctrl+S 保存场景。");
        }

        // ====================================================================
        // 5. 清理法拉利 Prefab 冗余死碰撞体 + 创建轻量 AI 车变体 + 接线 Switcher
        // ====================================================================
        [MenuItem("VR Racing/Optimize/5. Clean Ferrari Prefab, Create Light AI Variant & Wire Switcher")]
        public static void OptimizeFerrariPrefabAndSwitcher()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[PcvrOptimize] 请退出 Play 模式后再执行。");
                return;
            }

            GameObject ferrariAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FerrariPrefabPath);
            if (ferrariAsset == null)
            {
                Debug.LogError($"[PcvrOptimize] 未找到法拉利 Prefab：{FerrariPrefabPath}");
                return;
            }

            // A) 清理 Ferrari812_Race.prefab 内已禁用的旧 S34/G34 碰撞体对象，确保插值模式为 Interpolate
            int removedDeadColliders = 0;
            GameObject root = PrefabUtility.LoadPrefabContents(FerrariPrefabPath);
            try
            {
                var rb = root.GetComponent<Rigidbody>();
                if (rb != null)
                    rb.interpolation = RigidbodyInterpolation.Interpolate;

                var toRemove = new List<GameObject>();
                foreach (Collider col in root.GetComponentsInChildren<Collider>(true))
                {
                    if (col == null) continue;
                    string n = col.gameObject.name;
                    if (!col.enabled && (n.Contains("G34") || n.Contains("S34")))
                    {
                        // 仅在对象无 MeshRenderer 时安全删除，避免误伤视觉件
                        if (col.GetComponent<MeshRenderer>() == null && col.transform.childCount == 0)
                            toRemove.Add(col.gameObject);
                    }
                }

                foreach (var go in toRemove)
                {
                    if (go != null)
                    {
                        UnityEngine.Object.DestroyImmediate(go);
                        removedDeadColliders++;
                    }
                }

                PrefabUtility.SaveAsPrefabAsset(root, FerrariPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            // B) 创建轻量 AI 车 Prefab 变体（移除玩家脚本、关掉车外看不见的高模刹车卡钳与内饰，每辆 AI 省 ~13.4 万面）
            EnsureAssetFolder(Path.GetDirectoryName(FerrariAiVariantPath).Replace('\\', '/'));
            GameObject aiTemp = (GameObject)PrefabUtility.InstantiatePrefab(ferrariAsset);
            try
            {
                aiTemp.name = "Ferrari812_AI";
                DestroyComponentIfPresent<UvcpDriverAdapter>(aiTemp);
                DestroyComponentIfPresent<G923DriverInput>(aiTemp);
                DestroyComponentIfPresent<KeyboardDriverInput>(aiTemp);
                DestroyComponentIfPresent<DriverInputRouter>(aiTemp);
                DestroyComponentIfPresent<LogitechForceFeedback>(aiTemp);
                DestroyComponentIfPresent<TrueForceHaptics>(aiTemp);
                DestroyComponentIfPresent<VehicleTelemetry>(aiTemp);
                DestroyComponentIfPresent<VehicleSubstepTuner>(aiTemp);
                DestroyComponentIfPresent<ArcadeDriftController>(aiTemp);

                if (aiTemp.GetComponent<PG.RaceAIControl>() == null)
                    aiTemp.AddComponent<PG.RaceAIControl>();

                // 关闭车外几乎不可见的超高面零件（rear_brakes003_car 10.3万面 + 内饰/方向盘/旧仪表 ~3.5万面）
                string[] hideOnAi = { "rear_brakes003_car", "Fer_Interior_NoWheel", "Fer_SteerWheel", "Dashboard_NewCar" };
                int hiddenMeshCount = 0;
                foreach (var mr in aiTemp.GetComponentsInChildren<MeshRenderer>(true))
                {
                    foreach (string token in hideOnAi)
                    {
                        if (mr.gameObject.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            mr.enabled = false;
                            hiddenMeshCount++;
                            break;
                        }
                    }
                }

                PrefabUtility.SaveAsPrefabAsset(aiTemp, FerrariAiVariantPath);
                Debug.Log($"[PcvrOptimize] 已生成轻量 AI 变体 {FerrariAiVariantPath}（隐藏 {hiddenMeshCount} 个车内/高模卡钳渲染体，3 辆 AI 共省 ~40 万三角面）。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(aiTemp);
            }

            // C) 将法拉利 812 加到当前场景 PlayerVehicleSwitcher.carPrefabs 首位，防止切车后切不回法拉利
            var switcher = UnityEngine.Object.FindObjectOfType<PlayerVehicleSwitcher>();
            if (switcher != null)
            {
                var so = new SerializedObject(switcher);
                SerializedProperty prefabsProp = so.FindProperty("carPrefabs");
                if (prefabsProp != null && prefabsProp.isArray)
                {
                    bool alreadyHas = false;
                    for (int i = 0; i < prefabsProp.arraySize; i++)
                    {
                        if (prefabsProp.GetArrayElementAtIndex(i).objectReferenceValue == ferrariAsset)
                        {
                            alreadyHas = true;
                            break;
                        }
                    }

                    if (!alreadyHas)
                    {
                        prefabsProp.InsertArrayElementAtIndex(0);
                        prefabsProp.GetArrayElementAtIndex(0).objectReferenceValue = ferrariAsset;
                        SerializedProperty idxProp = so.FindProperty("initialIndex");
                        if (idxProp != null) idxProp.intValue = 0;
                        so.ApplyModifiedProperties();
                        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                        Debug.Log("[PcvrOptimize] 已将 Ferrari812_Race.prefab 加入 PlayerVehicleSwitcher.carPrefabs[0]（按 C/L3 可正常切回法拉利）。");
                    }
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[PcvrOptimize] 法拉利 Prefab 优化完成：清理 {removedDeadColliders} 个废弃 G34/S34 死碰撞体。");
        }

        // ====================================================================
        // 6. 批量为大尺寸环境贴图启用 PCVR Texture Mipmap Streaming
        // ====================================================================
        [MenuItem("VR Racing/Optimize/6. Enable Texture Mipmap Streaming (2K+ Environment Textures)")]
        public static void EnableTextureMipmapStreaming()
        {
            string[] targetFolders =
            {
                "Assets/_Game/Environment",
                "Assets/Davis3D",
                "Assets/LeartesStudios"
            };

            var validFolders = targetFolders.Where(AssetDatabase.IsValidFolder).ToArray();
            if (validFolders.Length == 0) return;

            string[] guids = AssetDatabase.FindAssets("t:Texture2D", validFolders);
            int updated = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (i % 50 == 0)
                        EditorUtility.DisplayProgressBar("启用 Mipmap Streaming", $"{i}/{guids.Length}: {Path.GetFileName(path)}", (float)i / Mathf.Max(1, guids.Length));

                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (importer == null) continue;
                    if (importer.textureType != TextureImporterType.Default && importer.textureType != TextureImporterType.NormalMap)
                        continue;
                    if (!importer.mipmapEnabled || importer.maxTextureSize < 1024 || importer.streamingMipmaps)
                        continue;

                    importer.streamingMipmaps = true;
                    importer.SaveAndReimport();
                    updated++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                EditorUtility.ClearProgressBar();
            }

            Debug.Log($"[PcvrOptimize] 已为 {updated} 张 1K/2K+ 环境贴图启用 Texture Mipmap Streaming（配合 QualitySettings 2048 MB 显存预算）。");
        }

        static void DestroyComponentIfPresent<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            if (c != null) UnityEngine.Object.DestroyImmediate(c);
        }

        static void EnsureAssetFolder(string assetFolderPath)
        {
            string normalized = assetFolderPath.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(normalized)) return;

            string[] parts = normalized.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
