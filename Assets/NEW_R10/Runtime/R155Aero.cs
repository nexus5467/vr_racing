using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // The two kit parts are already in chassis space. The exhibit's stand
    // has an extra translation, so attach to their actual common parent.
    [DisallowMultipleComponent]
    public sealed class R155Aero : MonoBehaviour
    {
        const string Name = "R155 812 ducts and underbody";
        Mesh geometry;
        Material finish;
        MeshRenderer part;


        // Called on the private, still-readable trim clone in both scenes.
        // The same donor also contains two earlier projector inserts.
        public static void StripStockPipes(Mesh trim)
        {
            if (!trim || !trim.isReadable || trim.vertexCount != 45471 ||
                trim.subMeshCount != 22 || trim.GetIndexCount(7) != 8160) return;
            var sub = trim.GetTriangles(7);
            if (sub[178*3] != 31277 || sub[497*3+2] != 31692 ||
                sub[1152*3] != 32355 || sub[1471*3+2] != 32770 ||
                sub[2208*3] != 33444 || sub[2719*3+2] != 33849) return;
            var keep = new List<int>(sub);
            // Both signatures must match before removing a single optical
            // face. Retain the physical headlamp covers in slot 15.
            int[] lenses = trim.GetTriangles(13);
            bool lamps = lenses.Length == 360 && lenses[0] == 37144 && lenses[359] == 37290 &&
                sub[0] == 31024 && sub[49*3+2] == 31110 &&
                sub[566*3] == 31759 && sub[1023*3+2] == 32190 &&
                sub[1540*3] == 32837 && sub[2023*3+2] == 33293 &&
                sub[2104*3] == 33359 && sub[2127*3+2] == 33378;
            keep.RemoveRange(2208*3, 512*3);
            if (lamps)
            {
                keep.RemoveRange(2104*3, 24*3);
                keep.RemoveRange(1540*3, 484*3);
            }
            keep.RemoveRange(1152*3, 320*3);
            if (lamps) keep.RemoveRange(566*3, 458*3);
            keep.RemoveRange(178*3, 320*3);
            if (lamps)
            {
                keep.RemoveRange(0, 50*3);
                trim.SetTriangles(System.Array.Empty<int>(), 13, false);
                Debug.Log("R158 812 retired donor projectors");
            }
            trim.SetTriangles(keep, 7, false);
            Debug.Log("R156 812 retired four donor pipes");
        }

        public static void Fit(Transform root, List<Renderer> exterior)
        {
            if (!root) return;
            bool race = exterior != null;
            if (!race && root.childCount == 0) return;
            var chassis = race ? root : root.GetChild(0);
            string fins = race ? "R11_Fins" : "Exhibit 9";
            string wells = race ? "R10_Lining" : "Exhibit 7";
            if (!chassis.Find(fins) || !chassis.Find(wells)) return;
            var cached = chassis.Find(Name);
            R155Aero owner;
            if (cached)
            {
                if (!cached.TryGetComponent(out owner) || !owner.part) return;
            }
            else
            {
                var shader = Resources.Load<Shader>("R155Aero");
                var source = Resources.Load<TextAsset>("R155AeroData");
                if (!shader || !shader.isSupported || !source)
                {
                    Debug.LogWarning("R155 using original 812 grille and wheel wells");
                    return;
                }
                Mesh mesh;
                try
                {
                    using (var stream = new MemoryStream(source.bytes, false))
                    using (var reader = new BinaryReader(stream))
                        mesh = R10Fleet.Decode(reader, Name);
                }
                catch (System.Exception error)
                {
                    Debug.LogWarning("R155 retaining original 812 parts. " + error.Message);
                    return;
                }
                finally { Resources.UnloadAsset(source); }

                var obj = new GameObject(Name) { layer = chassis.gameObject.layer };
                obj.transform.SetParent(chassis, false);
                owner = obj.AddComponent<R155Aero>();
                owner.geometry = mesh;
                owner.finish = new Material(shader) { name = "812 graphite and satin alloy" };
                owner.finish.SetFloat("_RoadSet", race ? 1f : 0f);
                obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = owner.part = obj.AddComponent<MeshRenderer>();
                r.sharedMaterial = owner.finish;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                Debug.Log("R155 812 aero fitted, vertices=" + mesh.vertexCount + " race=" + race);
            }
            // Retire only the standalone kit pieces. Leave the stock
            // undertray, grille badge, lamps and bumper shell in place.
            foreach (Transform child in chassis)
            {
                if (child.name != fins && child.name != wells) continue;
                if (!child.TryGetComponent<MeshRenderer>(out var old)) continue;
                old.enabled = false;
                exterior?.Remove(old);
            }
            R177Rear.Install(owner.gameObject,root,race);
            owner.part.forceRenderingOff = false;
            if (race && !exterior.Contains(owner.part)) exterior.Add(owner.part);
        }

        void OnDestroy()
        {
            if (geometry) Destroy(geometry);
            if (finish) Destroy(finish);
        }
    }
}
