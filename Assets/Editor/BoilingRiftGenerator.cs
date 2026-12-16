using UnityEngine;
using UnityEditor;

public class ZZZ_BoilingRiftGenerator : EditorWindow
{
    [MenuItem("Tools/VFX/生成沸腾霓虹空洞裂隙 (ZZZ Style)")]
    public static void GenerateRift()
    {
        GameObject root = new GameObject("ZZZ_Boiling_Void_Rift");
        root.transform.position = Vector3.zero;

        Shader riftShader = Shader.Find("Custom/URP/ZZZ_BoilingRift");
        if (riftShader == null)
        {
            Debug.LogError("找不到 Shader: Custom/URP/ZZZ_BoilingRift，请先创建 ZZZ_BoilingRift_URP.shader！");
            DestroyImmediate(root);
            return;
        }

        // 1. 沸腾主裂隙（使用 Quad 配合面向相机顶点变换）
        GameObject coreQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        coreQuad.name = "Boiling_Core_Quad";
        coreQuad.transform.SetParent(root.transform, false);
        coreQuad.transform.localScale = Vector3.one * 3.2f;
        DestroyImmediate(coreQuad.GetComponent<Collider>());

        Material coreMat = new Material(riftShader);
        coreQuad.GetComponent<MeshRenderer>().sharedMaterial = coreMat;

        // 准备粒子材质与程序化贴图
        Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (pShader == null) pShader = Shader.Find("Particles/Standard Unlit");

        Texture2D solidDotTex = CreateSolidDotTexture(128);
        Texture2D hollowRingTex = CreateHollowRingTexture(128);

        Material dotMat = CreateTransparentParticleMat(pShader, solidDotTex);
        Material ringMat = CreateTransparentParticleMat(pShader, hollowRingTex);

        // 2. 边缘及周围实心发光圆点（亮粉、青蓝、白光点）
        CreateNeonOrbs(root.transform, dotMat);

        // 3. 周围中空描边圆环
        CreateHollowRings(root.transform, ringMat);

        // 4. 外围散落星点/微粒
        CreateOuterSparkles(root.transform, dotMat);

        Selection.activeGameObject = root;
        Debug.Log("沸腾霓虹空洞裂隙已生成。建议在 URP Volume 中开启 Bloom（Threshold ~ 1.0）。");
    }

    private static Material CreateTransparentParticleMat(Shader shader, Texture2D tex)
    {
        Material mat = new Material(shader);
        mat.SetTexture("_BaseMap", tex);
        mat.SetTexture("_MainTex", tex);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 2f); // Additive
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.EnableKeyword("_BLENDMODE_ADD");
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
        mat.SetInt("_ZWrite", 0);
        mat.renderQueue = 3000;
        return mat;
    }

    private static void CreateNeonOrbs(Transform parent, Material mat)
    {
        GameObject go = new GameObject("PS_Neon_Orbs");
        go.transform.SetParent(parent, false);

        var ps = go.AddComponent<ParticleSystem>();
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = mat;
        renderer.sortingOrder = 2;

        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.16f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.19f);
        main.maxParticles = 90;

        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(new Color(2.4f, 0.35f, 2.0f), 0.0f), // 亮粉紫
                new GradientColorKey(new Color(0.3f, 1.8f, 3.0f), 0.5f), // 亮青蓝
                new GradientColorKey(new Color(3.2f, 3.0f, 3.6f), 1.0f)  // 亮白
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.2f),
                new GradientAlphaKey(1f, 0.8f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        main.startColor = new ParticleSystem.MinMaxGradient(grad);

        var emission = ps.emission;
        emission.rateOverTime = 24f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.72f;
        shape.radiusThickness = 0.45f;

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        AnimationCurve curve = new AnimationCurve(
            new Keyframe(0.0f, 0.0f),
            new Keyframe(0.25f, 1.0f),
            new Keyframe(0.6f, 0.55f),
            new Keyframe(0.85f, 1.05f),
            new Keyframe(1.0f, 0.0f)
        );
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, curve);
    }

    private static void CreateHollowRings(Transform parent, Material mat)
    {
        GameObject go = new GameObject("PS_Hollow_Rings");
        go.transform.SetParent(parent, false);

        var ps = go.AddComponent<ParticleSystem>();
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = mat;
        renderer.sortingOrder = 3;

        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.14f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        main.maxParticles = 45;

        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(new Color(2.2f, 0.4f, 2.3f), 0.0f),
                new GradientColorKey(new Color(0.4f, 1.7f, 3.1f), 1.0f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.95f, 0.25f),
                new GradientAlphaKey(0.85f, 0.75f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        main.startColor = new ParticleSystem.MinMaxGradient(grad);

        var emission = ps.emission;
        emission.rateOverTime = 11f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.85f;
        shape.radiusThickness = 0.35f;

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.3f, 1f, 0.9f));
    }

    private static void CreateOuterSparkles(Transform parent, Material mat)
    {
        GameObject go = new GameObject("PS_Outer_Sparkles");
        go.transform.SetParent(parent, false);

        var ps = go.AddComponent<ParticleSystem>();
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = mat;
        renderer.sortingOrder = 4;

        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.22f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.09f);
        main.maxParticles = 50;

        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(2.0f, 0.5f, 2.4f),
            new Color(0.5f, 1.7f, 3.0f)
        );

        var emission = ps.emission;
        emission.rateOverTime = 12f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 1.15f;
        shape.radiusThickness = 0.5f;
    }

    private static Texture2D CreateSolidDotTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float half = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half + 0.5f) / half;
                float dy = (y - half + 0.5f) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                // 边缘略带柔边，中心实心
                float alpha = Mathf.Clamp01(1.0f - Mathf.SmoothStep(0.55f, 0.98f, r));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        return tex;
    }

    private static Texture2D CreateHollowRingTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float half = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half + 0.5f) / half;
                float dy = (y - half + 0.5f) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                // 细描边中空环
                float ring = Mathf.Exp(-Mathf.Pow((r - 0.72f) / 0.11f, 2f));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(ring)));
            }
        }
        tex.Apply();
        return tex;
    }
}