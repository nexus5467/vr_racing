using System.IO;
using UnityEditor;
using UnityEngine;

namespace VRRacing.EditorTools
{
    /// <summary>
    /// 为 2500m 灰模生成无缝贴图（沥青 / 混凝土）并建立材质。
    /// UV 已在 Blender 里按真实米数烘焙，这里 tile 参数的单位是"米"，不是 UV 倍数。
    /// </summary>
    public static class TrackTextureBaker
    {
        const string OUT_DIR = "Assets/_Game/Environment/NewTrack/Textures";
        const string MAT_DIR = "Assets/_Game/Environment/NewTrack/Materials";
        const int RES = 1024;

        // ---------------------------------------------------------------- 噪声
        static int Mod(int a, int m)
        {
            int r = a % m;
            return r < 0 ? r + m : r;
        }

        static float Hash2(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393) ^ (uint)(y * 668265263) ^ (uint)(seed * 2246822519);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        /// <summary>周期性 value noise：格点坐标对 period 取模，因此贴图天然无缝。</summary>
        static float TileNoise(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            int x0 = Mod(ix, period), x1 = Mod(ix + 1, period);
            int y0 = Mod(iy, period), y1 = Mod(iy + 1, period);
            float a = Hash2(x0, y0, seed), b = Hash2(x1, y0, seed);
            float c = Hash2(x0, y1, seed), d = Hash2(x1, y1, seed);
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float FBm(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0f, amp = 1f, norm = 0f;
            int p = basePeriod;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * TileNoise(u, v, p, seed + o * 131);
                norm += amp;
                amp *= 0.5f;
                p *= 2;
            }
            return sum / norm;
        }

        // ---------------------------------------------------------------- 法线
        static Texture2D NormalFromHeight(float[] h, int w, int hh, float strength)
        {
            var tex = new Texture2D(w, hh, TextureFormat.RGBA32, true, true);
            var px = new Color[w * hh];
            for (int y = 0; y < hh; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int xl = Mod(x - 1, w), xr = Mod(x + 1, w);
                    int yd = Mod(y - 1, hh), yu = Mod(y + 1, hh);
                    float dx = (h[y * w + xr] - h[y * w + xl]) * strength;
                    float dy = (h[yu * w + x] - h[yd * w + x]) * strength;
                    var n = new Vector3(-dx, -dy, 1f).normalized;
                    px[y * w + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        // ---------------------------------------------------------------- 生成
        static void MakeAsphalt()
        {
            var albedo = new Color[RES * RES];
            var height = new float[RES * RES];

            for (int y = 0; y < RES; y++)
            {
                for (int x = 0; x < RES; x++)
                {
                    float u = x / (float)RES, v = y / (float)RES;

                    // 注意：这些是 **sRGB 目标亮度**（贴图按 sRGB 导入），沥青实测 0.24~0.32
                    float grain = FBm(u, v, 256, 3, 11);          // 骨料颗粒
                    float fine = FBm(u, v, 512, 2, 27);           // 更细的砂感
                    float patch = FBm(u, v, 6, 4, 41);            // 大尺度斑驳（修补痕迹）
                    float blotch = FBm(u, v, 3, 2, 53);           // 油渍/色差

                    float val = 0.275f * (0.80f + 0.40f * grain) * (0.90f + 0.20f * blotch);
                    // 稀疏的亮骨料颗粒
                    float stone = Mathf.Pow(fine, 9f) * 3.0f;
                    val += stone * 0.55f;
                    // 深色斑块（沥青修补/油迹），不再做龟裂纹
                    float patchMask = Mathf.SmoothStep(0.48f, 0.68f, patch);
                    val *= Mathf.Lerp(1f, 0.72f, patchMask);
                    // 极淡的细线（摊铺接缝），比龟裂自然
                    float seam = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(FBm(u, v, 4, 2, 71) - 0.5f) * 2f), 40f);
                    val *= 1f - seam * 0.10f;

                    val = Mathf.Clamp01(val);
                    // 沥青略偏冷
                    albedo[y * RES + x] = new Color(val * 0.97f, val * 0.99f, val * 1.02f, 1f);

                    height[y * RES + x] = grain * 0.60f + fine * 0.28f + patch * 0.12f;
                }
            }

            WritePng(albedo, "T_Asphalt_Albedo", false, 0.5f);
            var nrm = NormalFromHeight(height, RES, RES, 2.4f);
            SaveTex(nrm, "T_Asphalt_Normal");
            ConfigureNormal(OUT_DIR + "/T_Asphalt_Normal.png");
        }

        static void MakeConcrete()
        {
            var albedo = new Color[RES * RES];
            var height = new float[RES * RES];

            for (int y = 0; y < RES; y++)
            {
                for (int x = 0; x < RES; x++)
                {
                    float u = x / (float)RES, v = y / (float)RES;

                    // sRGB 目标亮度：混凝土约 0.52
                    float grain = FBm(u, v, 256, 3, 101);
                    float fine = FBm(u, v, 384, 2, 113);
                    float patch = FBm(u, v, 5, 4, 127);
                    float stain = FBm(u, v, 2, 3, 139);

                    float val = 0.55f * (0.86f + 0.26f * grain) * (0.92f + 0.16f * stain);
                    // 气孔麻点
                    float pore = Mathf.Pow(fine, 12f) * 3f;
                    val *= 1f - pore * 0.42f;
                    // 污渍
                    val *= Mathf.Lerp(1f, 0.78f, Mathf.SmoothStep(0.50f, 0.72f, patch));

                    val = Mathf.Clamp01(val);
                    albedo[y * RES + x] = new Color(val, val * 0.995f, val * 0.985f, 1f);

                    height[y * RES + x] = grain * 0.5f + fine * 0.25f + patch * 0.25f - pore * 0.2f;
                }
            }

            WritePng(albedo, "T_Concrete_Albedo", false, 0.5f);
            var nrm = NormalFromHeight(height, RES, RES, 2.0f);
            SaveTex(nrm, "T_Concrete_Normal");
            ConfigureNormal(OUT_DIR + "/T_Concrete_Normal.png");
        }

        static void WritePng(Color[] px, string name, bool linear, float gamma)
        {
            var tex = new Texture2D(RES, RES, TextureFormat.RGBA32, true, linear);
            tex.SetPixels(px);
            tex.Apply(true, false);
            SaveTex(tex, name);
        }

        static void SaveTex(Texture2D tex, string name)
        {
            Directory.CreateDirectory(OUT_DIR);
            string path = OUT_DIR + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;   // 颜色贴图：按 sRGB 解码，写入值即肉眼亮度
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.filterMode = FilterMode.Trilinear;
                imp.anisoLevel = 16;
                imp.mipmapEnabled = true;
                imp.maxTextureSize = RES;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            Debug.Log("[Tex] " + path);
        }

        static void ConfigureNormal(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            imp.textureType = TextureImporterType.NormalMap;
            imp.sRGBTexture = false;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 16;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
        }

        // ---------------------------------------------------------------- 材质
        static Material MakeMat(string name, string albedo, string normal,
                                Color tint, float tileMeters, float smoothness, float bumpScale,
                                bool markings = false)
        {
            Directory.CreateDirectory(MAT_DIR);
            string path = MAT_DIR + "/" + name + ".mat";

            var shader = Shader.Find("VRRacing/TrackSurface");
            bool custom = shader != null;
            if (!custom) shader = Shader.Find("Universal Render Pipeline/Lit");

            var mat = new Material(shader);

            var a = AssetDatabase.LoadAssetAtPath<Texture2D>(OUT_DIR + "/" + albedo + ".png");
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>(OUT_DIR + "/" + normal + ".png");
            mat.SetTexture("_BaseMap", a);
            mat.SetTexture("_BumpMap", n);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_BumpScale", bumpScale);

            if (custom)
            {
                mat.SetFloat("_Smoothness", smoothness);
                mat.SetFloat("_Metallic", 0f);
                mat.SetFloat("_TileScale", 1f / tileMeters);
                if (markings)
                {
                    mat.SetFloat("_Markings", 1f);
                    mat.EnableKeyword("_MARKINGS");
                }
                else
                {
                    mat.SetFloat("_Markings", 0f);
                    mat.DisableKeyword("_MARKINGS");
                }
            }
            else
            {
                mat.SetFloat("_Smoothness", smoothness);
                mat.SetFloat("_Metallic", 0f);
                float t = 1f / tileMeters;
                mat.SetTextureScale("_BaseMap", new Vector2(t, t));
                mat.SetTextureScale("_BumpMap", new Vector2(t, t));
            }

            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mat, path);
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        [MenuItem("VR Racing/Preview/4. Bake Track Textures")]
        public static void Bake()
        {
            MakeAsphalt();
            MakeConcrete();

            var asphalt = MakeMat("M_Track_Asphalt", "T_Asphalt_Albedo", "T_Asphalt_Normal",
                                  Color.white, 8f, 0.12f, 0.6f, markings: true);
            var concrete = MakeMat("M_Track_Concrete", "T_Concrete_Albedo", "T_Concrete_Normal",
                                   new Color(0.90f, 0.90f, 0.89f), 6f, 0.18f, 0.6f);
            var rail = MakeMat("M_Track_Rail", "T_Concrete_Albedo", "T_Concrete_Normal",
                               new Color(0.86f, 0.87f, 0.85f), 2f, 0.26f, 0.45f);
            var body = MakeMat("M_Track_BodySide", "T_Concrete_Albedo", "T_Concrete_Normal",
                               new Color(0.60f, 0.61f, 0.63f), 5f, 0.14f, 0.6f);
            var kerb = MakeMat("M_Track_Kerb", "T_Concrete_Albedo", "T_Concrete_Normal",
                               Color.white, 1.4f, 0.22f, 0.35f);
            if (kerb.HasProperty("_KerbMode"))
            {
                kerb.SetFloat("_KerbMode", 1f);
                kerb.SetFloat("_CurbStripeLength", 2.4f);   // 每段红/白 2.4 m
                kerb.SetFloat("_CurbWidth", 0f);
                EditorUtility.SetDirty(kerb);
            }

            // 路缘石已是实体几何，路面上不再画那条假的路缘石带
            if (asphalt.HasProperty("_CurbWidth"))
            {
                asphalt.SetFloat("_CurbWidth", 0f);
                asphalt.SetFloat("_LineHalfWidth", 0.008f);
                asphalt.SetFloat("_LineDash", 12f);
                EditorUtility.SetDirty(asphalt);
            }

            Apply(asphalt, concrete, rail, body, kerb);
            AssetDatabase.SaveAssets();
            Debug.Log("[Tex] 纹理与材质完成");
        }

        [MenuItem("VR Racing/Preview/5. Apply Track Materials")]
        public static void Reapply()
        {
            Apply(AssetDatabase.LoadAssetAtPath<Material>(MAT_DIR + "/M_Track_Asphalt.mat"),
                  AssetDatabase.LoadAssetAtPath<Material>(MAT_DIR + "/M_Track_Concrete.mat"),
                  AssetDatabase.LoadAssetAtPath<Material>(MAT_DIR + "/M_Track_Rail.mat"),
                  AssetDatabase.LoadAssetAtPath<Material>(MAT_DIR + "/M_Track_BodySide.mat"),
                  AssetDatabase.LoadAssetAtPath<Material>(MAT_DIR + "/M_Track_Kerb.mat"));
        }

        static void Apply(Material asphalt, Material concrete, Material rail, Material body, Material kerb)
        {
            var root = GameObject.Find("Track_2500_Greybox");
            if (root == null)
            {
                Debug.LogError("[Tex] 找不到 Track_2500_Greybox");
                return;
            }

            foreach (Transform c in root.transform)
            {
                string n = c.name;
                Material m = null;
                if (n == "Road_Deck") m = asphalt;
                else if (n == "Ring_Body") m = body;
                else if (n.StartsWith("Kerb")) m = kerb;
                else if (n.StartsWith("Guardrail")) m = rail;
                else if (n.StartsWith("PORT")) m = concrete;
                if (m == null) continue;

                var mr = c.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                var mats = mr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = m;
                mr.sharedMaterials = mats;
                UnityEditor.EditorUtility.SetDirty(mr);
                Debug.Log("[Tex] " + n + " <- " + (m != null ? m.name : "NULL"));
            }
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);

            // 预览地面提亮，让赛道路面能跳出来
            var ground = GameObject.Find("Preview_Ground");
            if (ground != null)
            {
                var gmr = ground.GetComponent<MeshRenderer>();
                if (gmr != null && gmr.sharedMaterial != null)
                {
                    var gm = gmr.sharedMaterial;
                    if (gm.HasProperty("_BaseColor"))
                        gm.SetColor("_BaseColor", new Color(0.165f, 0.195f, 0.135f, 1f));
                    EditorUtility.SetDirty(gm);
                }
            }
        }
    }
}
