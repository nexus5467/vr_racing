#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class CyberpunkTrackBuilder : EditorWindow
{
    private const string RootName = "Cyberpunk_RainyNight_Track";

    [MenuItem("Tools/Cyberpunk Racing/一键生成赛博雨夜赛道 (Build Track)")]
    public static void BuildTrack()
    {
        // 清理旧赛道
        GameObject old = GameObject.Find(RootName);
        if (old != null) DestroyImmediate(old);

        GameObject root = new GameObject(RootName);

        // 1. 生成共享材质与程序化贴图（大幅降低 VR DrawCall）
        Material roadMat = CreateWetRoadMaterial();
        Material railBaseMat = CreateDarkMetalMaterial(new Color(0.06f, 0.07f, 0.1f));
        Material cyanStripMat = CreateHoloMaterial(new Color(0.05f, 1.8f, 2.5f), new Color(0.1f, 0.8f, 2.2f), 2f, 2.5f);
        Material pinkStripMat = CreateHoloMaterial(new Color(2.4f, 0.12f, 1.4f), new Color(1.1f, 0.2f, 2.4f), 2f, -2.5f);
        Material chevronMat = CreateHoloMaterial(new Color(2.5f, 1.6f, 0.05f), new Color(2.5f, 0.2f, 0.4f), 1f, 2.2f);
        Material holoSignCyan = CreateHoloMaterial(new Color(0.05f, 1.7f, 2.4f), new Color(2.2f, 0.15f, 1.4f), 0f, 1.2f);
        Material holoSignPink = CreateHoloMaterial(new Color(2.3f, 0.15f, 1.5f), new Color(2.4f, 1.8f, 0.1f), 0f, -1.0f);
        Material holoSignGold = CreateHoloMaterial(new Color(2.4f, 1.4f, 0.1f), new Color(0.1f, 1.8f, 2.2f), 0f, 1.5f);

        Material[] buildingMats = new Material[]
        {
            CreateBuildingMaterial(new Color(0.03f, 0.04f, 0.08f), new Color(0.1f, 0.9f, 1.4f), new Color(1.4f, 0.2f, 1.1f)),
            CreateBuildingMaterial(new Color(0.04f, 0.03f, 0.09f), new Color(1.5f, 0.18f, 1.2f), new Color(1.6f, 0.9f, 0.15f)),
            CreateBuildingMaterial(new Color(0.02f, 0.05f, 0.08f), new Color(0.2f, 1.3f, 1.6f), new Color(0.6f, 0.3f, 1.6f))
        };

        // 2. 设计立体闭合环形赛道控制点（起跑直道 -> S弯峡谷 -> 霓虹隧道 -> 坡道发卡弯 -> 冲刺回直道）
        List<Vector3> controlPoints = new List<Vector3>
        {
            new Vector3(0, 0, 0),          // 起跑直道起点
            new Vector3(0, 0, 120),        // 起跑直道末端
            new Vector3(45, 3, 220),       // 高速右弯爬坡
            new Vector3(140, 8, 260),      // 霓虹隧道入口
            new Vector3(240, 10, 220),     // 隧道高点右弯
            new Vector3(290, 6, 120),      // 下坡高速左弯
            new Vector3(230, 2, 20),       // 连续 S 弯 1
            new Vector3(280, 0, -90),      // 连续 S 弯 2
            new Vector3(200, -2, -190),    // 发卡弯入弯
            new Vector3(80, 0, -180),      // 发卡弯出弯
            new Vector3(10, 0, -100)       // 回到起跑直道
        };

        int samplesPerSeg = 24;
        List<Vector3> spine = BuildClosedCatmullRom(controlPoints, samplesPerSeg);
        float roadWidth = 18f;

        // 3. 生成路面与左右发光护栏（自带精确 MeshCollider）
        BuildRoadAndRails(root.transform, spine, roadWidth, roadMat, railBaseMat, cyanStripMat, pinkStripMat);

        // 4. 生成起跑龙门架 & 人行天桥
        BuildStartGantry(root.transform, spine, roadWidth, railBaseMat, cyanStripMat, holoSignCyan);
        BuildSkybridge(root.transform, spine, (int)(spine.Count * 0.55f), roadWidth, railBaseMat, pinkStripMat, holoSignPink);
        BuildSkybridge(root.transform, spine, (int)(spine.Count * 0.82f), roadWidth, railBaseMat, cyanStripMat, holoSignGold);

        // 5. 生成赛博霓虹肋骨隧道（位于第 24% ~ 42% 赛段）
        BuildNeonTunnel(root.transform, spine, (int)(spine.Count * 0.24f), (int)(spine.Count * 0.42f), roadWidth, railBaseMat, cyanStripMat, pinkStripMat);

        // 6. 自动检测急弯并生成全息转向箭头 + 沿途霓虹路灯
        BuildCurveChevronsAndLamps(root.transform, spine, roadWidth, railBaseMat, chevronMat, cyanStripMat, pinkStripMat);

        // 7. 生成精细复合赛博摩天大楼峡谷 + 全息巨幕广告牌（严格外接圆防穿模）
        BuildCyberCity(root.transform, spine, roadWidth, buildingMats, new[] { holoSignCyan, holoSignPink, holoSignGold });

        // 8. 创建雨滴粒子系统 & 起跑点标记
        BuildRainSystem(root.transform, spine);
        CreateSpawnMarker(root.transform, spine[2], (spine[3] - spine[2]).normalized);

        // 9. 配置赛博雨夜环境光与深蓝紫雾效
        SetupCyberNightAtmosphere();

        Selection.activeGameObject = root;
        Debug.Log("<color=#00FFFF>【赛博雨夜赛道】一键生成完毕！</color>将你的 Player Car 移到 Track_StartSpawnPoint 即可直接开跑。");
    }

    // ========================================================================
    // 赛道几何生成
    // ========================================================================
    private static void BuildRoadAndRails(Transform parent, List<Vector3> spine, float width, Material roadMat, Material railMat, Material cyanMat, Material pinkMat)
    {
        int n = spine.Count;
        float halfW = width * 0.5f;

        Vector3[] verts = new Vector3[(n + 1) * 2];
        Vector2[] uvs = new Vector2[(n + 1) * 2];
        int[] tris = new int[n * 6];
        float distAccum = 0f;

        for (int i = 0; i <= n; i++)
        {
            Vector3 curr = spine[i % n];
            Vector3 next = spine[(i + 1) % n];
            Vector3 prev = spine[(i - 1 + n) % n];
            Vector3 fwd = (next - prev).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

            if (i > 0) distAccum += Vector3.Distance(spine[(i - 1) % n], curr);

            verts[i * 2] = curr - right * halfW;
            verts[i * 2 + 1] = curr + right * halfW;
            uvs[i * 2] = new Vector2(0f, distAccum * 0.08f);
            uvs[i * 2 + 1] = new Vector2(1f, distAccum * 0.08f);

            if (i < n)
            {
                int ti = i * 6;
                int vi = i * 2;
                tris[ti] = vi;
                tris[ti + 1] = vi + 2;
                tris[ti + 2] = vi + 1;
                tris[ti + 3] = vi + 1;
                tris[ti + 4] = vi + 2;
                tris[ti + 5] = vi + 3;
            }
        }

        Mesh roadMesh = new Mesh { name = "CyberRoad_Mesh" };
        roadMesh.vertices = verts;
        roadMesh.uv = uvs;
        roadMesh.triangles = tris;
        roadMesh.RecalculateNormals();
        roadMesh.RecalculateBounds();

        GameObject roadObj = new GameObject("Track_WetAsphalt");
        roadObj.transform.SetParent(parent, false);
        roadObj.AddComponent<MeshFilter>().sharedMesh = roadMesh;
        roadObj.AddComponent<MeshRenderer>().sharedMaterial = roadMat;
        roadObj.AddComponent<MeshCollider>().sharedMesh = roadMesh;

        BuildBarrierWall(parent, spine, -(halfW + 0.35f), 1.35f, "Barrier_Left", railMat, cyanMat, true);
        BuildBarrierWall(parent, spine, (halfW + 0.35f), 1.35f, "Barrier_Right", railMat, pinkMat, false);
    }

    private static void BuildBarrierWall(Transform parent, List<Vector3> spine, float offset, float height, string name, Material wallMat, Material neonMat, bool flipFace)
    {
        int n = spine.Count;
        Vector3[] verts = new Vector3[(n + 1) * 2];
        Vector2[] uvs = new Vector2[(n + 1) * 2];
        int[] tris = new int[n * 6];
        float distAccum = 0f;

        for (int i = 0; i <= n; i++)
        {
            Vector3 curr = spine[i % n];
            Vector3 next = spine[(i + 1) % n];
            Vector3 prev = spine[(i - 1 + n) % n];
            Vector3 fwd = (next - prev).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

            if (i > 0) distAccum += Vector3.Distance(spine[(i - 1) % n], curr);

            Vector3 basePos = curr + right * offset;
            verts[i * 2] = basePos - Vector3.up * 0.2f;
            verts[i * 2 + 1] = basePos + Vector3.up * height;
            uvs[i * 2] = new Vector2(distAccum * 0.1f, 0f);
            uvs[i * 2 + 1] = new Vector2(distAccum * 0.1f, 1f);

            if (i < n)
            {
                int ti = i * 6;
                int vi = i * 2;
                if (flipFace)
                {
                    tris[ti] = vi; tris[ti + 1] = vi + 1; tris[ti + 2] = vi + 2;
                    tris[ti + 3] = vi + 1; tris[ti + 4] = vi + 3; tris[ti + 5] = vi + 2;
                }
                else
                {
                    tris[ti] = vi; tris[ti + 1] = vi + 2; tris[ti + 2] = vi + 1;
                    tris[ti + 3] = vi + 1; tris[ti + 4] = vi + 2; tris[ti + 5] = vi + 3;
                }
            }
        }

        Mesh wallMesh = new Mesh { name = name + "_Mesh" };
        wallMesh.vertices = verts;
        wallMesh.uv = uvs;
        wallMesh.triangles = tris;
        wallMesh.RecalculateNormals();

        GameObject wallObj = new GameObject(name);
        wallObj.transform.SetParent(parent, false);
        wallObj.AddComponent<MeshFilter>().sharedMesh = wallMesh;
        wallObj.AddComponent<MeshRenderer>().sharedMaterial = wallMat;
        wallObj.AddComponent<MeshCollider>().sharedMesh = wallMesh;

        Vector3[] nVerts = new Vector3[(n + 1) * 2];
        for (int i = 0; i <= n; i++)
        {
            Vector3 curr = spine[i % n];
            Vector3 fwd = (spine[(i + 1) % n] - spine[(i - 1 + n) % n]).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            float inward = flipFace ? 0.12f : -0.12f;
            Vector3 p = curr + right * (offset + inward);
            nVerts[i * 2] = p + Vector3.up * (height - 0.35f);
            nVerts[i * 2 + 1] = p + Vector3.up * (height - 0.05f);
        }

        Mesh neonMesh = new Mesh { name = name + "_NeonStrip" };
        neonMesh.vertices = nVerts;
        neonMesh.uv = uvs;
        neonMesh.triangles = tris;
        neonMesh.RecalculateNormals();

        GameObject neonObj = new GameObject(name + "_NeonStrip");
        neonObj.transform.SetParent(wallObj.transform, false);
        neonObj.AddComponent<MeshFilter>().sharedMesh = neonMesh;
        neonObj.AddComponent<MeshRenderer>().sharedMaterial = neonMat;
    }

    // ========================================================================
    // 赛博建筑、隧道、天桥、转向箭头与路灯
    // ========================================================================
    private static void BuildStartGantry(Transform parent, List<Vector3> spine, float roadWidth, Material metalMat, Material neonMat, Material signMat)
    {
        Vector3 pos = spine[5];
        Vector3 fwd = (spine[6] - spine[4]).normalized;
        Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);

        GameObject gantry = new GameObject("Start_CyberGantry");
        gantry.transform.SetParent(parent, false);
        gantry.transform.SetPositionAndRotation(pos, rot);

        float halfW = roadWidth * 0.5f + 1.2f;
        CreateBox(gantry.transform, "Pillar_L", new Vector3(-halfW, 5.5f, 0), new Vector3(1.5f, 11f, 1.8f), metalMat);
        CreateBox(gantry.transform, "Pillar_R", new Vector3(halfW, 5.5f, 0), new Vector3(1.5f, 11f, 1.8f), metalMat);
        CreateBox(gantry.transform, "TopBeam", new Vector3(0, 10.5f, 0), new Vector3(roadWidth + 4f, 1.6f, 2.2f), metalMat);
        CreateBox(gantry.transform, "NeonBar", new Vector3(0, 9.5f, 0), new Vector3(roadWidth + 1.5f, 0.35f, 2.4f), neonMat);
        CreateBox(gantry.transform, "HoloBanner", new Vector3(0, 12.2f, 0), new Vector3(roadWidth * 0.85f, 2.4f, 0.25f), signMat);
    }

    private static void BuildSkybridge(Transform parent, List<Vector3> spine, int idx, float roadWidth, Material metalMat, Material neonMat, Material signMat)
    {
        int n = spine.Count;
        Vector3 pos = spine[idx % n];
        Vector3 fwd = (spine[(idx + 1) % n] - spine[(idx - 1 + n) % n]).normalized;
        Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);

        GameObject bridge = new GameObject("Cyber_Skybridge_" + idx);
        bridge.transform.SetParent(parent, false);
        bridge.transform.SetPositionAndRotation(pos, rot);

        float span = roadWidth + 12f;
        CreateBox(bridge.transform, "BridgeDeck", new Vector3(0, 9.5f, 0), new Vector3(span, 2.8f, 4.5f), metalMat);
        CreateBox(bridge.transform, "NeonTrimBottom", new Vector3(0, 8.0f, 0), new Vector3(span, 0.3f, 4.7f), neonMat);
        CreateBox(bridge.transform, "HoloAdFront", new Vector3(0, 10.0f, -2.4f), new Vector3(roadWidth * 0.7f, 2.2f, 0.15f), signMat);
        CreateBox(bridge.transform, "HoloAdBack", new Vector3(0, 10.0f, 2.4f), new Vector3(roadWidth * 0.7f, 2.2f, 0.15f), signMat);
    }

    private static void BuildNeonTunnel(Transform parent, List<Vector3> spine, int startIdx, int endIdx, float roadWidth, Material metalMat, Material cyanMat, Material pinkMat)
    {
        GameObject tunnelRoot = new GameObject("Cyber_NeonTunnel");
        tunnelRoot.transform.SetParent(parent, false);
        int n = spine.Count;

        for (int i = startIdx; i <= endIdx; i += 2)
        {
            Vector3 pos = spine[i % n];
            Vector3 fwd = (spine[(i + 1) % n] - spine[(i - 1 + n) % n]).normalized;
            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);

            GameObject arch = new GameObject("TunnelArch_" + i);
            arch.transform.SetParent(tunnelRoot.transform, false);
            arch.transform.SetPositionAndRotation(pos, rot);

            float halfW = roadWidth * 0.5f + 0.9f;
            Material glowMat = (i % 4 == 0) ? cyanMat : pinkMat;

            CreateBox(arch.transform, "Rib_L", new Vector3(-halfW, 4.5f, 0), new Vector3(1.1f, 9f, 1.6f), metalMat);
            CreateBox(arch.transform, "Rib_R", new Vector3(halfW, 4.5f, 0), new Vector3(1.1f, 9f, 1.6f), metalMat);
            CreateBox(arch.transform, "Rib_Top", new Vector3(0, 9.2f, 0), new Vector3(roadWidth + 2.8f, 1.2f, 1.6f), metalMat);
            CreateBox(arch.transform, "Glow_Top", new Vector3(0, 8.4f, 0), new Vector3(roadWidth + 0.5f, 0.3f, 0.45f), glowMat);
            CreateBox(arch.transform, "Glow_L", new Vector3(-halfW + 0.65f, 4.5f, 0), new Vector3(0.22f, 7.5f, 0.4f), glowMat);
            CreateBox(arch.transform, "Glow_R", new Vector3(halfW - 0.65f, 4.5f, 0), new Vector3(0.22f, 7.5f, 0.4f), glowMat);
        }
    }

    private static void BuildCurveChevronsAndLamps(Transform parent, List<Vector3> spine, float roadWidth, Material metalMat, Material chevronMat, Material cyanMat, Material pinkMat)
    {
        GameObject propsRoot = new GameObject("Track_LampsAndChevrons");
        propsRoot.transform.SetParent(parent, false);
        int n = spine.Count;
        float halfW = roadWidth * 0.5f + 1.4f;

        for (int i = 0; i < n; i += 5)
        {
            Vector3 pPrev = spine[(i - 2 + n) % n];
            Vector3 pCurr = spine[i];
            Vector3 pNext = spine[(i + 2) % n];

            Vector3 fwd1 = (pCurr - pPrev).normalized;
            Vector3 fwd2 = (pNext - pCurr).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd2).normalized;

            float turnSign = Vector3.SignedAngle(fwd1, fwd2, Vector3.up);
            if (Mathf.Abs(turnSign) > 6.5f)
            {
                float outerSide = turnSign > 0 ? -1f : 1f;
                Vector3 signPos = pCurr + right * (outerSide * (halfW + 0.8f)) + Vector3.up * 2.8f;
                Quaternion signRot = Quaternion.LookRotation(-fwd2, Vector3.up);
                GameObject chev = CreateBox(propsRoot.transform, "TurnChevron_" + i, signPos, new Vector3(5.5f, 1.8f, 0.15f), chevronMat);
                chev.transform.rotation = signRot;
            }

            if (i % 10 == 0)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 lampPos = pCurr + right * (side * halfW);
                    Quaternion lampRot = Quaternion.LookRotation(fwd2, Vector3.up);
                    GameObject lamp = new GameObject("StreetLamp_" + i + "_" + side);
                    lamp.transform.SetParent(propsRoot.transform, false);
                    lamp.transform.SetPositionAndRotation(lampPos, lampRot);

                    CreateBox(lamp.transform, "Pole", new Vector3(0, 4.2f, 0), new Vector3(0.28f, 8.4f, 0.28f), metalMat);
                    CreateBox(lamp.transform, "Arm", new Vector3(-side * 1.4f, 8.2f, 0), new Vector3(3.0f, 0.25f, 0.25f), metalMat);
                    CreateBox(lamp.transform, "LightBar", new Vector3(-side * 2.2f, 8.0f, 0), new Vector3(1.6f, 0.18f, 0.35f), side < 0 ? cyanMat : pinkMat);
                }
            }
        }
    }

    private static void BuildCyberCity(Transform parent, List<Vector3> spine, float roadWidth, Material[] bMats, Material[] holoMats)
    {
        GameObject cityRoot = new GameObject("Cyberpunk_Skyline");
        cityRoot.transform.SetParent(parent, false);

        Material darkMetal = CreateDarkMetalMaterial(new Color(0.04f, 0.045f, 0.06f));
        Material neonCyan = CreateHoloMaterial(new Color(0.05f, 1.8f, 2.5f), new Color(0.1f, 0.8f, 2.2f), 2f, 1.8f);
        Material neonPink = CreateHoloMaterial(new Color(2.4f, 0.12f, 1.4f), new Color(1.1f, 0.2f, 2.4f), 2f, -1.8f);
        Material neonGold = CreateHoloMaterial(new Color(2.4f, 1.4f, 0.1f), new Color(2.2f, 0.5f, 0.1f), 2f, 1.2f);
        Material[] trimMats = new[] { neonCyan, neonPink, neonGold };

        System.Random rng = new System.Random(2077);
        int n = spine.Count;
        float roadHalfW = roadWidth * 0.5f;

        // 记录已放置的大楼 (x, z, radius)，防止楼与楼互相穿插
        List<Vector3> placedBuildings = new List<Vector3>();

        for (int i = 0; i < n; i += 2)
        {
            Vector3 curr = spine[i];
            Vector3 fwd = (spine[(i + 1) % n] - spine[(i - 1 + n) % n]).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

            for (int side = -1; side <= 1; side += 2)
            {
                float w = 14f + (float)rng.NextDouble() * 18f;
                float d = 14f + (float)rng.NextDouble() * 18f;
                float h = 42f + (float)rng.NextDouble() * 110f;

                // 计算大楼外接圆半径，彻底防止边角扎进赛道
                float bldgRadius = Mathf.Sqrt(w * w + d * d) * 0.5f;
                float minSafeDistToCenter = roadHalfW + bldgRadius + 5.5f;

                float distFromCenter = minSafeDistToCenter + (float)rng.NextDouble() * 32f;
                Vector3 candidate = curr + right * (side * distFromCenter);
                candidate.y = curr.y - 12f;

                // 1. 严格检测：全赛道任意一点都不能与大楼外接圆重叠
                if (IsTooCloseToTrack(candidate, spine, minSafeDistToCenter)) continue;

                // 2. 检测楼与楼之间不互相穿模
                bool overlapOther = false;
                for (int b = 0; b < placedBuildings.Count; b++)
                {
                    float dx = candidate.x - placedBuildings[b].x;
                    float dz = candidate.z - placedBuildings[b].y;
                    float minGap = bldgRadius + placedBuildings[b].z + 2.5f;
                    if (dx * dx + dz * dz < minGap * minGap)
                    {
                        overlapOther = true;
                        break;
                    }
                }
                if (overlapOther) continue;

                placedBuildings.Add(new Vector3(candidate.x, candidate.z, bldgRadius));

                // 面向赛道方向对齐，形成赛博街道峡谷感
                Vector3 toTrack = curr - candidate;
                toTrack.y = 0f;
                if (toTrack.sqrMagnitude < 0.001f) toTrack = Vector3.forward;
                toTrack.Normalize();
                Quaternion bldgRot = Quaternion.LookRotation(toTrack, Vector3.up);

                GameObject bldgRoot = new GameObject("CyberTower_" + i + "_" + side);
                bldgRoot.transform.SetParent(cityRoot.transform, false);
                bldgRoot.transform.SetPositionAndRotation(candidate, bldgRot);

                Material bMat = bMats[rng.Next(bMats.Length)];
                Material trimMat = trimMats[rng.Next(trimMats.Length)];

                // --- 复合精细化赛博大楼结构 ---
                // 1) 底层宽裙楼 + 发光腰线
                float podiumH = Mathf.Min(16f, h * 0.25f);
                CreateBox(bldgRoot.transform, "Podium", new Vector3(0, podiumH * 0.5f, 0), new Vector3(w, podiumH, d), darkMetal);
                CreateBox(bldgRoot.transform, "Podium_NeonBelt", new Vector3(0, podiumH + 0.25f, 0), new Vector3(w + 0.4f, 0.45f, d + 0.4f), trimMat);

                // 2) 中段主塔
                float midW = w * 0.86f;
                float midD = d * 0.86f;
                float midH = h * 0.55f;
                CreateBox(bldgRoot.transform, "MainTower", new Vector3(0, podiumH + midH * 0.5f, 0), new Vector3(midW, midH, midD), bMat);

                // 3) 楼体四角垂直金属立柱
                for (int cx = -1; cx <= 1; cx += 2)
                {
                    for (int cz = -1; cz <= 1; cz += 2)
                    {
                        CreateBox(bldgRoot.transform, "CornerPillar",
                            new Vector3(cx * midW * 0.5f, podiumH + midH * 0.5f, cz * midD * 0.5f),
                            new Vector3(1.1f, midH, 1.1f), darkMetal);
                    }
                }

                // 4) 顶段阶梯收分塔楼 + 顶部发光框
                float topW = midW * 0.72f;
                float topD = midD * 0.72f;
                float topH = h * 0.22f;
                float topBaseY = podiumH + midH;
                CreateBox(bldgRoot.transform, "UpperTier", new Vector3(0, topBaseY + topH * 0.5f, 0), new Vector3(topW, topH, topD), bMat);
                CreateBox(bldgRoot.transform, "Crown_NeonRim", new Vector3(0, topBaseY + topH + 0.3f, 0), new Vector3(topW + 0.5f, 0.55f, topD + 0.5f), trimMat);

                // 5) 屋顶设备间 + 赛博通讯天线阵列
                float roofY = topBaseY + topH;
                CreateBox(bldgRoot.transform, "RoofUnit", new Vector3(-topW * 0.18f, roofY + 2.2f, 0), new Vector3(topW * 0.45f, 4.4f, topD * 0.45f), darkMetal);
                float antH = 8f + (float)rng.NextDouble() * 14f;
                CreateBox(bldgRoot.transform, "Antenna_Pole", new Vector3(topW * 0.2f, roofY + antH * 0.5f, topD * 0.15f), new Vector3(0.35f, antH, 0.35f), darkMetal);
                CreateBox(bldgRoot.transform, "Antenna_Beacon", new Vector3(topW * 0.2f, roofY + antH, topD * 0.15f), new Vector3(0.75f, 0.75f, 0.75f), neonPink);

                // 6) 面朝赛道侧悬挂全息巨幕广告牌
                if (rng.NextDouble() < 0.65)
                {
                    Material hMat = holoMats[rng.Next(holoMats.Length)];
                    float signW = Mathf.Min(midW * 0.75f, 6f + (float)rng.NextDouble() * 8f);
                    float signH = 10f + (float)rng.NextDouble() * 18f;
                    float signY = podiumH + signH * 0.5f + 4f + (float)rng.NextDouble() * Mathf.Max(2f, midH - signH - 6f);
                    CreateBox(bldgRoot.transform, "HoloBillboard", new Vector3(0, signY, midD * 0.5f + 0.9f), new Vector3(signW, signH, 0.25f), hMat);
                }
            }
        }
    }

    private static void BuildRainSystem(Transform parent, List<Vector3> spine)
    {
        GameObject rainObj = new GameObject("Cyber_RainParticles");
        rainObj.transform.SetParent(parent, false);
        rainObj.transform.position = new Vector3(130f, 55f, 30f);

        ParticleSystem ps = rainObj.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 1.8f;
        main.startSpeed = 42f;
        main.startSize = 0.08f;
        main.maxParticles = 4500;
        main.startColor = new Color(0.55f, 0.85f, 1f, 0.45f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 2200f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(380f, 1f, 500f);
        shape.rotation = new Vector3(90f, 0f, 0f);

        var renderer = rainObj.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 6.5f;
        renderer.velocityScale = 0.05f;
        Material rainMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        rainMat.SetColor("_BaseColor", new Color(0.5f, 0.85f, 1f, 0.45f));
        renderer.sharedMaterial = rainMat;
    }

    private static void CreateSpawnMarker(Transform parent, Vector3 pos, Vector3 fwd)
    {
        GameObject spawn = new GameObject("Track_StartSpawnPoint");
        spawn.transform.SetParent(parent, false);
        spawn.transform.SetPositionAndRotation(pos + Vector3.up * 0.6f, Quaternion.LookRotation(fwd, Vector3.up));
    }

    private static void SetupCyberNightAtmosphere()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.025f, 0.015f, 0.065f);
        RenderSettings.fogDensity = 0.0045f;

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.06f, 0.08f, 0.18f);
        RenderSettings.ambientEquatorColor = new Color(0.10f, 0.04f, 0.16f);
        RenderSettings.ambientGroundColor = new Color(0.02f, 0.02f, 0.04f);

        Light dirLight = Object.FindObjectOfType<Light>();
        if (dirLight != null && dirLight.type == LightType.Directional)
        {
            dirLight.color = new Color(0.35f, 0.55f, 0.95f);
            dirLight.intensity = 0.45f;
            dirLight.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
        }
    }

    // ========================================================================
    // 程序化材质与贴图（雨夜湿滑路面 / 摩天楼窗格 / 全息材质）
    // ========================================================================
    private static Material CreateWetRoadMaterial()
    {
        int w = 512, h = 512;
        Texture2D albedo = new Texture2D(w, h, TextureFormat.RGBA32, true);
        Texture2D smooth = new Texture2D(w, h, TextureFormat.RGBA32, true);
        Texture2D emissive = new Texture2D(w, h, TextureFormat.RGBA32, true);

        for (int y = 0; y < h; y++)
        {
            float v = (float)y / h;
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / w;
                float n = Mathf.PerlinNoise(u * 28f, v * 28f);
                float puddle = Mathf.PerlinNoise(u * 5.5f + 3.1f, v * 5.5f + 1.7f);

                Color col = new Color(0.05f, 0.055f, 0.07f) * Mathf.Lerp(0.75f, 1.25f, n);
                Color em = Color.black;

                if (u < 0.065f || u > 0.935f)
                {
                    bool isRed = ((int)(v * 8f) % 2) == 0;
                    col = isRed ? new Color(0.85f, 0.08f, 0.15f) : new Color(0.9f, 0.92f, 0.96f);
                    em = isRed ? new Color(0.7f, 0.05f, 0.12f) : new Color(0.25f, 0.35f, 0.45f);
                }
                else if ((u > 0.08f && u < 0.095f) || (u > 0.905f && u < 0.92f))
                {
                    col = new Color(0.1f, 0.9f, 1.0f);
                    em = new Color(0.1f, 1.2f, 1.6f);
                }
                else if (Mathf.Abs(u - 0.5f) < 0.012f && (v % 0.25f) < 0.14f)
                {
                    col = new Color(0.9f, 0.95f, 1.0f);
                    em = new Color(0.45f, 0.7f, 1.1f);
                }

                float wetGloss = puddle > 0.48f ? 0.95f : Mathf.Lerp(0.45f, 0.72f, n);
                albedo.SetPixel(x, y, col);
                smooth.SetPixel(x, y, new Color(0.15f, 0.15f, 0.15f, wetGloss));
                emissive.SetPixel(x, y, em);
            }
        }
        albedo.Apply(); smooth.Apply(); emissive.Apply();
        albedo.wrapMode = smooth.wrapMode = emissive.wrapMode = TextureWrapMode.Repeat;

        Material mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetTexture("_BaseMap", albedo);
        mat.SetTexture("_MetallicGlossMap", smooth);
        mat.SetFloat("_Smoothness", 1.0f);
        mat.SetTexture("_EmissionMap", emissive);
        mat.SetColor("_EmissionColor", Color.white);
        mat.EnableKeyword("_EMISSION");
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        return mat;
    }

    private static Material CreateBuildingMaterial(Color wallCol, Color winColA, Color winColB)
    {
        int w = 256, h = 512;
        Texture2D emTex = new Texture2D(w, h, TextureFormat.RGBA32, true);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int gx = x / 16;
                int gy = y / 12;
                int lx = x % 16;
                int ly = y % 12;

                bool inWin = lx >= 3 && lx <= 12 && ly >= 3 && ly <= 8;
                float seed = Mathf.Abs(Mathf.Sin(gx * 12.9898f + gy * 78.233f) * 43758.5453f) % 1f;
                Color c = Color.black;
                if (inWin && seed > 0.58f)
                {
                    c = (seed > 0.80f ? winColB : winColA) * Mathf.Lerp(0.4f, 1.3f, (seed - 0.58f) / 0.42f);
                }
                emTex.SetPixel(x, y, c);
            }
        }
        emTex.Apply();
        emTex.wrapMode = TextureWrapMode.Repeat;

        Material mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", wallCol);
        mat.SetFloat("_Smoothness", 0.72f);
        mat.SetFloat("_Metallic", 0.35f);
        mat.SetTexture("_EmissionMap", emTex);
        mat.SetColor("_EmissionColor", Color.white);
        mat.EnableKeyword("_EMISSION");
        return mat;
    }

    private static Material CreateDarkMetalMaterial(Color col)
    {
        Material mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", col);
        mat.SetFloat("_Metallic", 0.7f);
        mat.SetFloat("_Smoothness", 0.65f);
        return mat;
    }

    private static Material CreateHoloMaterial(Color mainCol, Color accentCol, float patternType, float speed)
    {
        Shader s = Shader.Find("Custom/URP/CyberHoloSign");
        if (s == null) s = Shader.Find("Universal Render Pipeline/Unlit");
        Material mat = new Material(s);
        mat.SetColor("_MainColor", mainCol);
        mat.SetColor("_AccentColor", accentCol);
        mat.SetFloat("_PatternType", patternType);
        mat.SetFloat("_ScrollSpeed", speed);
        return mat;
    }

    // ========================================================================
    // 数学与辅助方法
    // ========================================================================
    private static List<Vector3> BuildClosedCatmullRom(List<Vector3> pts, int samplesPerSeg)
    {
        List<Vector3> res = new List<Vector3>();
        int count = pts.Count;
        for (int i = 0; i < count; i++)
        {
            Vector3 p0 = pts[(i - 1 + count) % count];
            Vector3 p1 = pts[i];
            Vector3 p2 = pts[(i + 1) % count];
            Vector3 p3 = pts[(i + 2) % count];

            for (int j = 0; j < samplesPerSeg; j++)
            {
                float t = (float)j / samplesPerSeg;
                float t2 = t * t;
                float t3 = t2 * t;
                Vector3 p = 0.5f * (
                    (2f * p1) +
                    (-p0 + p2) * t +
                    (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                    (-p0 + 3f * p1 - 3f * p2 + p3) * t3
                );
                res.Add(p);
            }
        }
        return res;
    }

    private static bool IsTooCloseToTrack(Vector3 pos, List<Vector3> spine, float minDist)
    {
        float sqrMin = minDist * minDist;
        // 逐点全量检测，确保弯道处也绝不穿模
        for (int i = 0; i < spine.Count; i++)
        {
            float dx = pos.x - spine[i].x;
            float dz = pos.z - spine[i].z;
            if (dx * dx + dz * dz < sqrMin) return true;
        }
        return false;
    }

    private static GameObject CreateBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }
}
#endif