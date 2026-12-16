#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public class HollowRiftBuilder
{
    [MenuItem("Tools/一键生成空间裂隙 (Hollow Rift)")]
    public static void CreateHollowRift()
    {
        Shader riftShader = Shader.Find("Custom/URP/HollowRift");
        Shader bubbleShader = Shader.Find("Custom/URP/HollowBubble");

        if (riftShader == null || bubbleShader == null)
        {
            EditorUtility.DisplayDialog("找不到 Shader", "请先确保 HollowRift.shader 和 HollowBubble.shader 已保存且无编译报错！", "确定");
            return;
        }

        string matFolder = "Assets/HollowRift_VFX";
        if (!AssetDatabase.IsValidFolder(matFolder))
        {
            AssetDatabase.CreateFolder("Assets", "HollowRift_VFX");
        }

        Material riftMat = CreateOrLoadMat($"{matFolder}/Mat_HollowRift.mat", riftShader);

        Material darkBubbleMat = CreateOrLoadMat($"{matFolder}/Mat_DarkRimBubble.mat", bubbleShader);
        darkBubbleMat.SetFloat("_SolidGlowMode", 0f);
        darkBubbleMat.SetFloat("_RimThickness", 0.042f);
        darkBubbleMat.SetFloat("_RimBrightness", 1.35f);
        darkBubbleMat.SetColor("_CenterColor", new Color(0.002f, 0.001f, 0.005f, 0.99f));

        Material glowDotMat = CreateOrLoadMat($"{matFolder}/Mat_NeonDot.mat", bubbleShader);
        glowDotMat.SetFloat("_SolidGlowMode", 1f);
        glowDotMat.SetFloat("_RimBrightness", 2.2f);

        AssetDatabase.SaveAssets();

        GameObject root = new GameObject("HollowRift_VFX");
        root.transform.position = new Vector3(0, 2.0f, 0);

        GameObject coreQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        coreQuad.name = "RiftCore_Billboard";
        coreQuad.transform.SetParent(root.transform, false);
        coreQuad.transform.localScale = Vector3.one * 3.8f;
        Object.DestroyImmediate(coreQuad.GetComponent<MeshCollider>());
        coreQuad.GetComponent<MeshRenderer>().sharedMaterial = riftMat;

        GameObject darkBubblesObj = new GameObject("PS_DarkRimBubbles");
        darkBubblesObj.transform.SetParent(root.transform, false);
        ConfigureDarkBubbles(darkBubblesObj.AddComponent<ParticleSystem>(), darkBubbleMat);

        GameObject glowDotsObj = new GameObject("PS_NeonGlowDots");
        glowDotsObj.transform.SetParent(root.transform, false);
        ConfigureGlowDots(glowDotsObj.AddComponent<ParticleSystem>(), glowDotMat);

        Selection.activeGameObject = root;
        SceneView.lastActiveSceneView?.FrameSelected();
        Debug.Log("空间裂隙 (HollowRift_VFX) 生成成功！");
    }

    private static Material CreateOrLoadMat(string path, Shader shader)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
        }
        return mat;
    }

    private static void ConfigureDarkBubbles(ParticleSystem ps, Material mat)
    {
        var main = ps.main;
        main.duration = 8f;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5.0f, 9.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.38f);
        main.maxParticles = 260;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(new Color(0.12f, 0.85f, 1.0f), 0.0f),
                new GradientColorKey(new Color(0.55f, 0.15f, 0.95f), 0.45f),
                new GradientColorKey(new Color(0.95f, 0.18f, 0.72f), 0.85f),
                new GradientColorKey(new Color(0.35f, 0.20f, 0.65f), 1.0f)
            },
            new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) }
        );
        main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };

        var emission = ps.emission;
        emission.rateOverTime = 45f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 1.75f;
        shape.radiusThickness = 0.55f;

        var limitVel = ps.limitVelocityOverLifetime;
        limitVel.enabled = true;
        limitVel.limit = 0.25f;
        limitVel.dampen = 0.08f;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.08f, 1f),
            new Keyframe(0.82f, 0.85f),
            new Keyframe(1f, 0f)
        );
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.55f;
        noise.frequency = 0.28f;
        noise.scrollSpeed = 0.2f;

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = mat;
    }

    private static void ConfigureGlowDots(ParticleSystem ps, Material mat)
    {
        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 5.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
        main.maxParticles = 80;

        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(new Color(0.1f, 0.95f, 1.0f), 0.0f),
                new GradientColorKey(new Color(1.0f, 0.18f, 0.78f), 0.55f),
                new GradientColorKey(new Color(1.0f, 0.9f, 1.0f), 1.0f)
            },
            new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) }
        );
        main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };

        var emission = ps.emission;
        emission.rateOverTime = 16f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 1.7f;
        shape.radiusThickness = 0.4f;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        AnimationCurve curve = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.15f, 1f),
            new Keyframe(1f, 0f)
        );
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, curve);

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = mat;
    }
}
#endif