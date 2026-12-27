using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VRRacing.Finale;

namespace VRRacing.Desktop
{
    [DefaultExecutionOrder(1915)]
    public sealed class R11Cabins : MonoBehaviour
    {
        enum Face { Case, SpeedDial, RevDial, Speed, Gear, Shift, Pedals, Trip, Slip, Power, Knob, Engine, Fascia, Vent, Knurl, Bezel }

        static readonly string[] Models =
        {
            "ClassicV8Fastback", "DragCoupe", "ElectricSportsSaloon", "Hypercar",
            "MidEngineSportsCoupe", "PocketRocketHatch", "RallyHatchback", "SuperSaloon",
            "TargaSportsCar", "TrackDayCoupe", "V12GrandCoupe", "WidebodyDriftCoupe"
        };
        static readonly Color32[] Housings =
        {
            new Color32(57,42,29,255), new Color32(48,35,37,255), new Color32(44,52,57,255),
            new Color32(40,36,49,255), new Color32(43,47,50,255), new Color32(64,51,35,255),
            new Color32(37,48,43,255), new Color32(46,35,40,255), new Color32(56,47,39,255),
            new Color32(39,44,48,255), new Color32(69,48,38,255), new Color32(46,35,53,255)
        };
        static readonly Color32[] Markings =
        {
            new Color32(255,207,140,255), new Color32(245,103,70,255), new Color32(114,222,242,255),
            new Color32(209,165,245,255), new Color32(235,225,191,255), new Color32(229,206,111,255),
            new Color32(172,231,150,255), new Color32(247,164,151,255), new Color32(160,222,208,255),
            new Color32(190,232,250,255), new Color32(255,222,175,255), new Color32(221,145,249,255)
        };
        // Upholstered dashboard shells are separate submeshes of each authored R08 Body.
        static readonly int[] DashboardSlots = { 10, 11, 14, 10, 10, 11, 12, 11, 12, 10, 13, 11 };
        static readonly Color32[] DashboardColours =
        {
            new Color32(79,55,42,255), new Color32(61,54,54,255), new Color32(80,96,104,255),
            new Color32(57,62,72,255), new Color32(85,65,51,255), new Color32(83,73,46,255),
            new Color32(62,77,65,255), new Color32(73,56,63,255), new Color32(66,75,68,255),
            new Color32(52,62,70,255), new Color32(111,72,51,255), new Color32(60,49,66,255)
        };
        static readonly int Telemetry = Shader.PropertyToID("_Telemetry");
        static readonly int InputData = Shader.PropertyToID("_InputData");
        static R11Cabins current;
        R13Cockpit linkage;

        PG.CarController car;
        XrViewDirector view;
        Rigidbody body;
        MeshFilter dashFilter;
        Mesh stockFace, fittedFace;
        MeshRenderer thumbKeys, nearDetail;
        Material[] stockNear, fittedNear;
        MeshFilter nearFilter;
        Mesh nearSource, nearPadded;
        bool keysHidden;
        bool detailed;
        Mesh assembly, stockBody, fittedBody, stockWheel, fittedWheel;
        Material instruments, upperTrim, lowerTrim, rimTrim, spokeTrim, seatOuter, seatInset;
        MeshRenderer generated, originalDials, originalConsole, originalDash, bodyRenderer, wheelRenderer, centerMark;
        MeshFilter bodyFilter, wheelFilter;
        Material[] stockDash, fittedDash, stockBodyMaterials, fittedBodyMaterials, stockWheelMaterials, fittedWheelMaterials;
        bool markHidden;
        bool showing, dialsHidden, consoleHidden;
        float tripMetres, rpm;
        R179Readout readout;
        static readonly int Mechanical=Shader.PropertyToID("_R179Mechanical");
        readonly Stack<bool> renderStack = new Stack<bool>(4);

        public static void Install(PG.CarController driver, XrViewDirector view)
        {
            if (current && current.car == driver) return;
            if (current)
            {
                current.enabled = false;
                Destroy(current.gameObject);
                current = null;
            }
            if (!driver || !view) return;
            var rig = driver.GetComponent<R08WheelRig>();
            if (!rig || !rig.steering || !rig.steering.parent) return;

            var mount = rig.steering.parent;
            MeshRenderer dash = null, console = null, dials = null, bodyMesh = null;
            int model = -1;
            foreach (var part in mount.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (part.name.StartsWith("Dials", StringComparison.Ordinal)) dials = part;
                if (part.name.StartsWith("Console_", StringComparison.Ordinal)) console = part;
                if (part.name == "Body") bodyMesh = part;
                if (!part.name.EndsWith("_Cabin", StringComparison.Ordinal)) continue;
                int index = Array.IndexOf(Models, part.name.Substring(0, part.name.Length - "_Cabin".Length));
                if (index < 0) continue;
                dash = part;
                model = index;
            }
            if (model < 0 || !console || (!dials && model != 2)) return;
            var shader = Resources.Load<Shader>("R11Cabins");
            if (!shader || !shader.isSupported) return;
            var obj = new GameObject(Models[model] + " cabin instruments");
            obj.layer = console.gameObject.layer;
            obj.transform.SetParent(mount, false);
            current = obj.AddComponent<R11Cabins>();
            current.Fit(driver, view, rig.steering, dash, dials, console, bodyMesh, shader, model);
        }

        void Fit(PG.CarController driver, XrViewDirector cameras, Transform wheel, MeshRenderer dash,
            MeshRenderer dials, MeshRenderer console, MeshRenderer bodyMesh, Shader shader, int model)
        {
            car = driver;
            view = cameras;
            body = driver.GetComponent<Rigidbody>();
            originalDash = dash;
            originalDials = dials;
            originalConsole = console;
            dialsHidden = dials && dials.forceRenderingOff;
            consoleHidden = console.forceRenderingOff;
            instruments = new Material(shader) { name = Models[model] + " instrument materials" };
            instruments.SetFloat("_CabinStyle", model);

            bool detail = R12Coach.Fit(driver, cameras, model + 1, wheel);
            detailed = detail;
            if(detail)linkage=R10Fleet.Instance.GetComponent<R13Cockpit>();
            if (detail) FitTunnel(dash, console);
            var colour = Housings[model];
            var parts = new Parts(transform.worldToLocalMatrix, colour, Markings[model]);
            Transform center = console.transform;
            Transform pod = dials ? dials.transform : center;
            float wheelOffset = pod.InverseTransformPoint(wheel.position).x;
            float dialX = Mathf.Clamp(wheelOffset, -.02f, .02f);
            void Part(Transform mount, float x, float y, float w, float h, float depth, Face face, bool circle = false)
            {
                float fore = face == Face.Knob ? -.045f : mount == center ? -.033f : -.042f;
                parts.Add(mount, new Vector3(x, y, fore), w, h, depth, face, circle);
            }
            void Dial(float x, float y, float diameter, Face face) =>
                Part(pod, dialX + x, y, diameter, diameter, .048f, face, true);
            void Panel(float x, float y, float width, float height, Face face) =>
                Part(center, x, y, width, height, .056f, face);
            void Pod(float x, float y, float width, float height, Face face) =>
                Part(pod, dialX + x, y, width, height, .061f, face);
            void Knob(float x, float y, float scale) =>
                Part(center, x, y, scale, scale, .022f, Face.Knob, true);
            void Fascia(float x, float y, float z, float width, float height, float depth)
            {
                if (detail && width > .355f && height < .16f && y < -.103f) return;
                parts.Add(center, new Vector3(x, y, z), width, height, depth, Face.Fascia, false);
            }
            void Vent(float x, float y, float z, float width, float height, bool circular = false)
            {
                if (!detail) parts.Add(center, new Vector3(x, y, z), width, height, .052f, Face.Vent, circular);
            }

            if (dials)
            {
                float binnacleWidth = model == 1 ? .214f : model == 9 ? .242f : .268f;
                float binnacleHeight = model == 9 ? .076f : .094f;
                parts.Add(pod, new Vector3(dialX, .001f, -.005f), binnacleWidth, binnacleHeight,
                    .064f, Face.Fascia, model == 1);
            }

            switch (model)
            {
                case 0: // Twin cast-metal dials and a low radio console.
                    Dial(-.062f, .012f, .087f, Face.SpeedDial);
                    Dial(.053f, .012f, .087f, Face.RevDial);
                    Panel(0, -.024f, .236f, .084f, Face.Speed);
                    Knob(-.094f, -.024f, .029f);
                    Knob(.094f, -.024f, .029f);
                    Fascia(.095f, -.132f, -.036f, 1.04f, .060f, .081f);
                    Vent(.355f, -.13f, -.064f, .173f, .041f);
                    break;
                case 1: // Large drag tach, launch pedal bars and a separate gear lamp.
                    Dial(0, .007f, .096f, Face.RevDial);
                    Pod(.092f, .019f, .052f, .047f, Face.Gear);
                    Panel(-.035f, -.032f, .157f, .064f, Face.Pedals);
                    Panel(.092f, -.032f, .074f, .064f, Face.Speed);
                    Fascia(.085f, -.151f, -.065f, .86f, .091f, .092f);
                    Vent(.372f, -.151f, -.076f, .115f, .050f);
                    break;
                case 2: // Electric power strip and wide, low infotainment slab.
                    Fascia(-.003f, -.053f, -.012f, .386f, .148f, .080f);
                    Panel(-.073f, -.057f, .174f, .112f, Face.Speed);
                    Panel(.082f, -.057f, .133f, .091f, Face.Power);
                    Part(center, -.282f, -.032f, .117f, .031f, .039f, Face.Power);
                    Fascia(.106f, -.199f, -.069f, 1.125f, .059f, .088f);
                    Vent(.295f, -.194f, -.080f, .485f, .036f);
                    break;
                case 3: // Wide shift crown and a separate passenger tach module.
                    Pod(0, .037f, .240f, .030f, Face.Shift);
                    Pod(-.054f, -.001f, .113f, .049f, Face.Speed);
                    Pod(.053f, -.001f, .076f, .049f, Face.Gear);
                    Fascia(.082f, -.157f, -.067f, .84f, .134f, .127f);
                    Fascia(.015f, -.103f, -.025f, .316f, .164f, .106f);
                    Panel(-.055f, -.051f, .112f, .068f, Face.Speed);
                    Panel(.066f, -.051f, .111f, .056f, Face.Engine);
                    Vent(.286f, -.146f, -.084f, .260f, .055f);
                    Vent(-.545f, -.147f, -.081f, .106f, .051f);
                    break;
                case 4: // Single central tach and two asymmetric windows.
                    Dial(.014f, .004f, .089f, Face.RevDial);
                    Pod(-.090f, .014f, .093f, .052f, Face.Speed);
                    Fascia(.0f, -.146f, -.099f, .237f, .226f, .157f);
                    Vent(-.076f, -.082f, -.117f, .079f, .079f, true);
                    Vent(.071f, -.082f, -.117f, .079f, .079f, true);
                    parts.Add(center, new Vector3(-.012f, -.153f, -.113f), .118f, .050f, .081f, Face.Gear, false);
                    Fascia(.329f, -.165f, -.069f, .365f, .068f, .110f);
                    Vent(-.538f, -.149f, -.076f, .083f, .083f, true);
                    break;
                case 5: // Compact upright binnacle and a small off-axis speed repeater.
                    Dial(0, .008f, .084f, Face.SpeedDial);
                    Pod(.093f, .018f, .059f, .042f, Face.Gear);
                    Panel(-.035f, -.014f, .105f, .074f, Face.Speed);
                    Knob(.049f, -.015f, .026f);
                    Fascia(.235f, -.140f, -.061f, .743f, .068f, .102f);
                    Vent(.276f, -.135f, -.073f, .073f, .073f, true);
                    Vent(.396f, -.135f, -.073f, .073f, .073f, true);
                    break;
                case 6: // Bolt-on co-driver trip meter with distance and speed windows.
                    Pod(-.043f, .022f, .138f, .054f, Face.Speed);
                    Pod(.066f, .022f, .060f, .054f, Face.Gear);
                    Panel(.019f, .007f, .199f, .063f, Face.Trip);
                    Panel(-.014f, -.053f, .131f, .045f, Face.Speed);
                    Knob(.093f, -.049f, .031f);
                    Fascia(.009f, -.037f, -.013f, .259f, .163f, .088f);
                    Fascia(.118f, -.185f, -.081f, .714f, .100f, .123f);
                    Vent(.379f, -.180f, -.094f, .141f, .047f);
                    break;
                case 7: // Wide estate-car cluster with a separate load meter and selector.
                    Pod(-.067f, .016f, .120f, .066f, Face.Speed);
                    Dial(.054f, .007f, .084f, Face.RevDial);
                    Panel(-.049f, -.025f, .140f, .093f, Face.Pedals);
                    Panel(.078f, -.025f, .095f, .068f, Face.Gear);
                    Fascia(.076f, -.146f, -.055f, .912f, .074f, .106f);
                    Vent(.256f, -.141f, -.071f, .29f, .041f);
                    break;
                case 8: // Three independent heritage pods with a flat centre speed window.
                    Dial(-.082f, .009f, .066f, Face.SpeedDial);
                    Dial(0, .012f, .089f, Face.RevDial);
                    Dial(.082f, .009f, .062f, Face.Gear);
                    Panel(0, -.033f, .168f, .057f, Face.Speed);
                    Fascia(.106f, -.141f, -.048f, 1.00f, .076f, .092f);
                    Vent(.268f, -.130f, -.062f, .186f, .039f);
                    break;
                case 9: // Shallow strip across the cowl and a pit-style pedal module.
                    Pod(0, .037f, .249f, .026f, Face.Shift);
                    Pod(-.059f, -.003f, .103f, .048f, Face.Speed);
                    Pod(.035f, -.003f, .066f, .048f, Face.Gear);
                    Fascia(.13f, -.169f, -.093f, .860f, .157f, .156f);
                    Fascia(.012f, -.148f, -.106f, .251f, .190f, .123f);
                    parts.Add(center, new Vector3(-.046f, -.112f, -.118f), .127f, .066f, .082f, Face.Speed, false);
                    parts.Add(center, new Vector3(.066f, -.112f, -.118f), .078f, .058f, .082f, Face.Gear, false);
                    parts.Add(center, new Vector3(.006f, -.188f, -.118f), .212f, .057f, .083f, Face.Pedals, false);
                    Vent(.362f, -.149f, -.110f, .153f, .060f);
                    break;
                case 10: // Large GT dials with inset digital tach and knurled controls.
                    Dial(-.062f, .007f, .095f, Face.SpeedDial);
                    Dial(.054f, .007f, .095f, Face.RevDial);
                    Fascia(.04f, -.054f, -.013f, .314f, .149f, .091f);
                    Panel(0, -.025f, .179f, .081f, Face.Engine);
                    Knob(-.116f, -.044f, .032f);
                    Knob(.116f, -.044f, .032f);
                    Fascia(.118f, -.185f, -.065f, 1.10f, .102f, .107f);
                    Vent(.287f, -.178f, -.082f, .213f, .051f);
                    break;
                case 11: // Off-axis tach and a measured sideslip indicator.
                    Dial(-.038f, .013f, .093f, Face.RevDial);
                    Pod(.056f, .023f, .072f, .046f, Face.Gear);
                    Panel(.015f, -.017f, .219f, .096f, Face.Slip);
                    Part(center, -.089f, -.088f, .095f, .047f, .092f, Face.Speed);
                    Fascia(.043f, -.175f, -.075f, .784f, .106f, .138f);
                    Vent(.315f, -.161f, -.091f, .159f, .055f);
                    break;
            }

            assembly = parts.ToMesh(Models[model] + " instrument housing");
            gameObject.AddComponent<MeshFilter>().sharedMesh = assembly;
            generated = gameObject.AddComponent<MeshRenderer>();
            generated.sharedMaterial = instruments;
            generated.receiveShadows = false;
            generated.shadowCastingMode = ShadowCastingMode.Off;
            generated.forceRenderingOff = true;
            generated.lightProbeUsage = LightProbeUsage.Off;
            generated.reflectionProbeUsage = ReflectionProbeUsage.Off;

            stockDash = dash.sharedMaterials;
            fittedDash = (Material[])stockDash.Clone();
            float weave = model == 1 || model == 3 || model == 6 || model == 9 || model == 11 ? 1 : 0;
            Color dashColour = DashboardColours[model];
            upperTrim = TrimMaterial(shader, dashColour, .62f, weave);
            lowerTrim = TrimMaterial(shader, dashColour, .36f, weave);
            if (fittedDash.Length > 0) fittedDash[0] = upperTrim;
            if (fittedDash.Length > 1) fittedDash[1] = lowerTrim;
            // The inset panels live in a separate slot in each imported sports car.
            // Only assign them to the cockpit material set. Exterior views use stock.
            Color bolsters = Color.Lerp(new Color(.028f,.032f,.039f),dashColour,.32f);
            Color inserts = Color.Lerp(bolsters,dashColour,.57f);
            if (model==0 || model==8) {
                bolsters=Color.Lerp(bolsters,dashColour,.44f);
                inserts=Color.Lerp(inserts,new Color(.215f,.106f,.054f),model==0?.54f:.19f);
            }
            if (model==2) inserts=Color.Lerp(inserts,new Color(.18f,.211f,.217f),.41f);
            // The loom and leather panel are dyed separately.
            if(model==0) {bolsters=new Color32(92,52,35,255);inserts=new Color32(116,69,42,255);}
            if(model==8) {bolsters=new Color32(51,65,61,255);inserts=new Color32(83,102,91,255);}
            if(model==2) {bolsters=new Color32(55,66,73,255);inserts=new Color32(99,117,126,255);}
            if(model==5) {bolsters=new Color32(67,58,38,255);inserts=new Color32(121,95,70,255);}
            seatOuter=TrimMaterial(shader,bolsters,.79f,.05f);
            seatInset=TrimMaterial(shader,inserts,.96f,weave);
            seatInset.SetFloat("_TrimMode",1.4f);
            foreach (var material in new[]{upperTrim,lowerTrim,seatOuter,seatInset})
                material.SetFloat("_CabinStyle",model);
            foreach(var renderer in wheel.parent.GetComponentsInChildren<MeshRenderer>(true)){
                if(renderer.name!="Near" || !renderer.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh)continue;
                if(mf.sharedMesh.subMeshCount!=5)continue;
                int n=(int)mf.sharedMesh.GetIndexCount(2)/3;
                if(n!=28096 && n!=14880)continue;
                stockNear=renderer.sharedMaterials;
                if(stockNear.Length!=5)continue;
                nearDetail=renderer;
                fittedNear=(Material[])stockNear.Clone();
                // The quilted versions share a submesh between stitched pads
                // and metal hardware. Change only the two seat islands.
                if(n==28096 && mf.sharedMesh.isReadable)FitQuilt(mf);
                fittedNear[2]=seatInset;
                fittedNear[3]=seatOuter;
                Debug.Log($"R14 near trim {model+1} {n}");
                break;
            }
            FitBody(bodyMesh, console, dials, model);
            FitWheel(wheel, shader, model);
        }

        void FitQuilt(MeshFilter target)
        {
            var source=target.sharedMesh;
            var v=source.vertices;
            var split=new List<int>[4];
            for(int i=1;i<=3;i++)split[i]=new List<int>();
            int pads=0, seams=0;
            for(int slot=1;slot<=3;slot++){
                var tri=source.GetTriangles(slot);
                for(int i=0;i<tri.Length;i+=3){
                    int a=tri[i], b=tri[i+1], c=tri[i+2];
                    float x=Mathf.Abs((v[a].x+v[b].x+v[c].x)/3);
                    int dest=slot;
                    if(x>.14f && x<.55f){
                        if(slot==1){dest=2;pads++;}
                        if(slot==2){dest=3;seams++;}
                    }
                    split[dest].Add(a);split[dest].Add(b);split[dest].Add(c);
                }
            }
            if(pads!=14016 || seams!=27272)return;
            nearSource=source;nearFilter=target;
            nearPadded=Instantiate(source);
            for(int i=1;i<=3;i++)nearPadded.SetTriangles(split[i],i,false);
            nearPadded.UploadMeshData(true);
            Debug.Log($"R14 quilt {pads}/{seams}");
        }

        static Material TrimMaterial(Shader shader, Color colour, float tone, float weave)
        {
            var material = new Material(shader) { name = "R11 dashboard upholstery" };
            material.SetFloat("_TrimMode", 1);
            material.SetColor("_TrimColour", colour * tone);
            material.SetFloat("_Weave", weave);
            return material;
        }

        // The old selector is split between the body and cabin meshes. Only remove
        // triangles completely inside the volume occupied by the new console.
        bool[] RecessMask(Transform source, MeshRenderer console, Vector3[] vertices)
        {
            var inside = new bool[vertices.Length];
            if (!detailed) return inside;
            var m = car.transform.worldToLocalMatrix * source.localToWorldMatrix;
            var p = car.transform.InverseTransformPoint(console.transform.position);
            for (int j = 0; j < vertices.Length; j++)
            {
                var d = m.MultiplyPoint3x4(vertices[j]) - p;
                inside[j] = Mathf.Abs(d.x) < .119f && d.y > -.538f && d.y < -.197f &&
                    d.z > -.484f && d.z < -.066f;
            }
            return inside;
        }

        static bool InRecess(bool[] mask, int a, int b, int c) => mask[a] && mask[b] && mask[c];

        void FitTunnel(MeshRenderer dash, MeshRenderer console)
        {
            dashFilter = dash.GetComponent<MeshFilter>();
            if (!dashFilter || !dashFilter.sharedMesh || !dashFilter.sharedMesh.isReadable) return;
            stockFace = dashFilter.sharedMesh;
            var mask = RecessMask(dashFilter.transform, console, stockFace.vertices);
            for (int j = 0; j < stockFace.subMeshCount; j++)
            {
                var sub = stockFace.GetSubMesh(j);
                if (sub.topology != MeshTopology.Triangles) continue;
                int start = sub.baseVertex;
                var indices = stockFace.GetTriangles(j, false);
                var keep = new List<int>(indices.Length);
                for (int k = 0; k < indices.Length; k += 3)
                {
                    if (InRecess(mask, indices[k] + start, indices[k+1] + start, indices[k+2] + start)) continue;
                    keep.Add(indices[k]); keep.Add(indices[k+1]); keep.Add(indices[k+2]);
                }
                if (keep.Count == indices.Length) continue;
                if (!fittedFace) fittedFace = Instantiate(stockFace);
                fittedFace.SetTriangles(keep,j,false,start);
            }
            if (fittedFace) fittedFace.UploadMeshData(true);
        }

        void FitBody(MeshRenderer shell, MeshRenderer console, MeshRenderer dials, int model)
        {
            if (!shell) return;
            bodyRenderer = shell;
            bodyFilter = shell.GetComponent<MeshFilter>();
            if (!bodyFilter || !bodyFilter.sharedMesh) return;
            stockBody = bodyFilter.sharedMesh;
            stockBodyMaterials = shell.sharedMaterials;
            fittedBodyMaterials = (Material[])stockBodyMaterials.Clone();
            int dashboard = DashboardSlots[model];
            if (dashboard < fittedBodyMaterials.Length) fittedBodyMaterials[dashboard] = upperTrim;
            // R08 body slots were measured in the source submeshes. Avoid reusing
            // these indices if a future import changes either of the seat groups.
            if (dashboard+3 < fittedBodyMaterials.Length && stockBody.subMeshCount>dashboard+3) {
                uint outer=stockBody.GetIndexCount(dashboard+2)/3;
                uint inside=stockBody.GetIndexCount(dashboard+3)/3;
                if ((outer==2724 || outer==3880 || outer==4328 || outer==4692 || outer==4694) &&
                    (inside==1296 || inside==2448 || inside==3024)) {
                    fittedBodyMaterials[dashboard+2]=seatOuter;
                    // The shells with rear benches have interleaved
                    // triangles. Keep a common dye on both base submeshes.
                    fittedBodyMaterials[dashboard+3]=(inside>1296)?seatOuter:seatInset;
                    Debug.Log($"R14 seat materials {model+1} {outer}/{inside}");
                }
            }
            if (!stockBody.isReadable) return;

            var glass = R10Fleet.Instance.GetComponent<R13Cockpit>();
            var vertices = stockBody.vertices;
            bool blades = glass && glass.Parked != null && glass.Parked.Length == vertices.Length;
            var rear = R10Fleet.Instance.GetComponent<R14Rear>();
            bool bench = rear && rear.Fits(vertices.Length);
            var tunnelZone = RecessMask(bodyFilter.transform, console, vertices);
            var consoleZone = PanelVertices(console, bodyFilter.transform, vertices, new Vector3(.021f, .028f, .094f));
            var dialZone = PanelVertices(dials, bodyFilter.transform, vertices, new Vector3(.009f, .012f, .076f));
            for (int slot = 0; slot < stockBody.subMeshCount; slot++)
            {
                var subMesh = stockBody.GetSubMesh(slot);
                if (subMesh.topology != MeshTopology.Triangles) continue;
                var indices = stockBody.GetTriangles(slot, false);
                var keep = new List<int>(indices.Length);
                for (int i = 0; i < indices.Length; i += 3)
                {
                    int a = indices[i] + subMesh.baseVertex;
                    int b = indices[i + 1] + subMesh.baseVertex;
                    int c = indices[i + 2] + subMesh.baseVertex;
                    if (blades && glass.HideBlade(slot,a,b,c)) continue;
                    if (bench && rear.HideSeat(slot,a,b,c)) continue;
                    bool inConsole = consoleZone[a] && consoleZone[b] && consoleZone[c];
                    bool inDials = slot != dashboard && dialZone[a] && dialZone[b] && dialZone[c];
                    if (inConsole || inDials || InRecess(tunnelZone, a, b, c)) continue;
                    keep.Add(indices[i]);
                    keep.Add(indices[i + 1]);
                    keep.Add(indices[i + 2]);
                }
                if (keep.Count == indices.Length) continue;
                if (!fittedBody) fittedBody = Instantiate(stockBody);
                fittedBody.SetTriangles(keep, slot, false, subMesh.baseVertex);
            }
            if (fittedBody)
            {
                fittedBody.name = Models[model] + " body with original cockpit plates removed";
                fittedBody.UploadMeshData(true);
            }
        }

        static bool[] PanelVertices(MeshRenderer panel, Transform shell, Vector3[] vertices, Vector3 margin)
        {
            var mask = new bool[vertices.Length];
            if (!panel || !panel.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) return mask;
            var bounds = filter.sharedMesh.bounds;
            bounds.Expand(margin);
            var shellToPanel = panel.transform.worldToLocalMatrix * shell.localToWorldMatrix;
            for (int i = 0; i < vertices.Length; i++)
                mask[i] = bounds.Contains(shellToPanel.MultiplyPoint3x4(vertices[i]));
            return mask;
        }

        // Clearance below the lowest gauge at the authored eye point, in metres.
        static readonly float[] RimDrop = { .040f,.042f,.006f,.016f,.028f,.054f,.019f,.024f,.044f,.009f,.044f,.035f };
        Vector3 originalPivot, driverPivot;
        void FitWheel(Transform wheel, Shader shader, int model)
        {
            wheelRenderer = wheel.GetComponent<MeshRenderer>();
            wheelFilter = wheel.GetComponent<MeshFilter>();
            if (!wheelRenderer || !wheelFilter || !wheelFilter.sharedMesh) return;
            originalPivot = wheel.localPosition;
            driverPivot = originalPivot - wheel.parent.InverseTransformVector(car.transform.up * RimDrop[model]);
            stockWheel = wheelFilter.sharedMesh;
            stockWheelMaterials = wheelRenderer.sharedMaterials;
            fittedWheelMaterials = (Material[])stockWheelMaterials.Clone();
            bool motorsport = model == 1 || model == 3 || model == 6 || model == 9 || model == 11;
            rimTrim = TrimMaterial(shader, DashboardColours[model], motorsport ? .24f : .38f, motorsport ? 1 : 0);
            rimTrim.SetFloat("_TrimMode", 2);
            rimTrim.SetColor("_WheelAccent", Markings[model]);
            rimTrim.SetFloat("_CabinStyle", model);
            spokeTrim = TrimMaterial(shader, DashboardColours[model], motorsport ? .49f : .84f, motorsport ? 1 : 0);
            spokeTrim.SetFloat("_TrimMode", 3);
            spokeTrim.SetFloat("_CabinStyle", model);
            if (fittedWheelMaterials.Length > 0) fittedWheelMaterials[0] = rimTrim;
            if (fittedWheelMaterials.Length > 1) fittedWheelMaterials[1] = rimTrim;
            if (fittedWheelMaterials.Length > 2) fittedWheelMaterials[2] = spokeTrim;
            foreach (var part in wheel.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (detailed && part.name.StartsWith("ThumbKeys", StringComparison.Ordinal))
                {
                    thumbKeys = part;
                    keysHidden = part.forceRenderingOff;
                }
                if (!part.name.StartsWith("CenterMark", StringComparison.Ordinal)) continue;
                centerMark = part;
                markHidden = part.forceRenderingOff;
            }
            if (!stockWheel.isReadable) return;
            var positions = stockWheel.vertices;
            for (int i = 0; i < positions.Length; i++)
            {
                Vector3 p = positions[i];
                float grip = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.105f, .165f, new Vector2(p.x, p.y).magnitude));
                if (model == 3 || model == 9)
                {
                    // Keep the top rim clear of the driver's primary display.
                    float top = Mathf.Clamp01((p.y - .084f) / .075f);
                    p.y -= (model == 9 ? .034f : .023f) * top * grip;
                    p.x *= 1 + (model == 9 ? .044f : .024f) * grip;
                }
                else if (model == 4)
                {
                    p.y *= 1 + .075f * grip;
                    p.x *= 1 - .04f * grip;
                }
                else if (model == 2 || model == 11)
                {
                    p.y += Mathf.Clamp01((-p.y - .078f) / .10f) * grip * (model == 2 ? .036f : .026f);
                }
                else if (model == 0 || model == 8 || model == 10)
                {
                    p.z -= grip * (model == 0 ? .027f : .015f);
                }
                positions[i] = p;
            }
            fittedWheel = Instantiate(stockWheel);
            fittedWheel.name = Models[model] + " reshaped steering wheel";
            fittedWheel.vertices = positions;
            fittedWheel.RecalculateBounds();
            fittedWheel.UploadMeshData(true);
        }

        void LateUpdate()
        {
            if (!car || !body || !instruments) return;
            Vector3 velocity = body.velocity;
            tripMetres += velocity.magnitude * Time.deltaTime;
            if (!view || !(view.DesktopCockpit || view.XrActive)) return;
            bool connected=linkage&&linkage.BoundTo(car);
            rpm=connected?linkage.Tachometer*car.MaxRPM:
                Mathf.Lerp(rpm, car.EngineRPM, 1 - Mathf.Exp(-Time.deltaTime * 16));
            var signals=readout.Apply(car,linkage,instruments);
            float slip=R179Readout.Slip(car.transform.InverseTransformDirection(velocity));
            float needle=connected?linkage.SpeedNeedle:velocity.magnitude*3.6f;
            float front=0,rear=0;
            // Live axle maxima from the player's simulation. No second wheel query.
            var heat=R169Thermal.Current;
            if(heat&&heat.gameObject==car.gameObject){
                var wheels=heat.Wheels;
                front=Mathf.Max(wheels[0].DiscC,wheels[1].DiscC);
                rear=Mathf.Max(wheels[2].DiscC,wheels[3].DiscC);
            }
            instruments.SetVector(Mechanical,R148Instruments.Testing ?
                new Vector4(320,888,888,1)*R148Instruments.Needle:
                new Vector4(needle,front,rear,R171ABS.Pulse));
            instruments.SetVector(Telemetry, R148Instruments.Readout(velocity.magnitude * 3.6f,
                Mathf.Clamp01(rpm / Mathf.Max(1, car.MaxRPM)), car.CurrentGear, tripMetres));
            float sweep = R148Instruments.Needle;
            instruments.SetVector(InputData, R148Instruments.Testing
                ? new Vector4(sweep, sweep, 45 * sweep, 8888 * sweep)
                : new Vector4(signals.y, signals.z, slip, rpm));
        }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += BeginCamera;
            RenderPipelineManager.endCameraRendering += EndCamera;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            RenderPipelineManager.endCameraRendering -= EndCamera;
            renderStack.Clear();
            SetPresentation(false);
        }

        void BeginCamera(ScriptableRenderContext context, Camera camera)
        {
            renderStack.Push(showing);
            SetPresentation(view && (view.DesktopCockpit || view.XrActive) && camera == view.ActiveCamera);
        }

        void EndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (renderStack.Count != 0) SetPresentation(renderStack.Pop());
        }

        void SetPresentation(bool cockpit)
        {
            if (showing == cockpit || !generated) return;
            showing = cockpit;
            generated.forceRenderingOff = !cockpit;
            if (originalDials) originalDials.forceRenderingOff = cockpit || dialsHidden;
            if (originalConsole) originalConsole.forceRenderingOff = cockpit || consoleHidden;
            if (originalDash) originalDash.sharedMaterials = cockpit ? fittedDash : stockDash;
            if (bodyFilter && fittedBody) bodyFilter.sharedMesh = cockpit ? fittedBody : stockBody;
            if (nearFilter && nearPadded)nearFilter.sharedMesh = cockpit ? nearPadded : nearSource;
            if (nearDetail && fittedNear != null)
                nearDetail.sharedMaterials = cockpit ? fittedNear : stockNear;
            if (bodyRenderer && fittedBodyMaterials != null)
                bodyRenderer.sharedMaterials = cockpit ? fittedBodyMaterials : stockBodyMaterials;
            if (wheelFilter && stockWheel) wheelFilter.transform.localPosition = cockpit ? driverPivot : originalPivot;
            if (wheelFilter && fittedWheel) wheelFilter.sharedMesh = cockpit ? fittedWheel : stockWheel;
            if (wheelRenderer && fittedWheelMaterials != null)
                wheelRenderer.sharedMaterials = cockpit ? fittedWheelMaterials : stockWheelMaterials;
            if (dashFilter && fittedFace) dashFilter.sharedMesh = cockpit ? fittedFace : stockFace;
            if (thumbKeys) thumbKeys.forceRenderingOff = cockpit || keysHidden;
            if (centerMark) centerMark.forceRenderingOff = cockpit || markHidden;
        }

        void OnDestroy()
        {
            if (current == this) current = null;
            Destroy(assembly);
            Destroy(instruments);
            if (nearFilter && nearSource)nearFilter.sharedMesh = nearSource;
            if (nearPadded)Destroy(nearPadded);
            if (nearDetail && stockNear != null) nearDetail.sharedMaterials = stockNear;
            Destroy(seatOuter);
            Destroy(seatInset);
            Destroy(upperTrim);
            Destroy(lowerTrim);
            Destroy(rimTrim);
            Destroy(spokeTrim);
            Destroy(fittedWheel);
            Destroy(fittedFace);
            Destroy(fittedBody);
        }

        sealed class Parts
        {
            readonly Matrix4x4 toAssembly;
            readonly Color32 caseColour, ink;
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Vector4> surfaces = new List<Vector4>();
            readonly List<Color32> colours = new List<Color32>();
            readonly List<int> triangles = new List<int>();

            public Parts(Matrix4x4 toAssembly, Color32 caseColour, Color32 ink)
            {
                this.toAssembly = toAssembly;
                this.caseColour = caseColour;
                this.ink = ink;
            }

            public void Add(Transform mount, Vector3 center, float width, float height, float depth, Face face, bool round)
            {
                var matrix = toAssembly * mount.localToWorldMatrix;
                Vector2 halfSize = new Vector2(width, height) * .5f;
                bool knob = face == Face.Knob;
                bool glazed = face != Face.Fascia && face != Face.Vent && !knob;
                int count = knob ? 48 : round ? 36 : 16;
                float corner = Mathf.Min(.011f, height * .24f);
                Vector2 Outline(int index)
                {
                    if (round)
                    {
                        float angle = index * (2 * Mathf.PI / count);
                        return Vector2.Scale(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), halfSize);
                    }
                    int quadrant = index / 4;
                    float angleAtCorner = (quadrant * 3 + index % 4) * Mathf.PI / 6;
                    var origin = new Vector2(quadrant == 0 || quadrant == 3 ? 1 : -1, quadrant < 2 ? 1 : -1);
                    return Vector2.Scale(halfSize - Vector2.one * corner, origin)
                        + new Vector2(Mathf.Cos(angleAtCorner), Mathf.Sin(angleAtCorner)) * corner;
                }
                int Point(Vector2 xy, float z, Face kind, Color32 colour, float shoulder=0)
                {
                    int index = vertices.Count;
                    vertices.Add(matrix.MultiplyPoint3x4(center + new Vector3(xy.x, xy.y, z)));
                    uv.Add(new Vector2(.5f + xy.x / width, .5f + xy.y / height));
                    surfaces.Add(new Vector4((float)kind, width / height, round ? 1 : 0, shoulder));
                    colours.Add(colour);
                    return index;
                }

                // R178. A rolled retaining lip projects in front of the glass.
                // The radio knobs have a 24-flute machined skirt and a separate
                // front chamfer. Keep every piece in the original single batch.
                int ring = vertices.Count;
                int rings = knob ? 6 : glazed ? 5 : 3;
                float frontScale = knob ? .795f : .94f;
                for (int stage = 0; stage < rings; stage++)
                {
                    float scale = stage == 1 ? 1 : stage == 0 ? .94f : .87f;
                    float z = stage == 0 ? 0 : stage == 1 ? .006f : depth;
                    Face edge = Face.Case;
                    if(knob){
                        scale = stage == 0 ? frontScale : stage == 1 ? .936f : stage < 4 ? 1 : stage == 4 ? .89f : .79f;
                        z = stage == 0 ? 0 : stage == 1 ? .00062f : stage == 2 ? .0016f :
                            stage == 3 ? .0091f : stage == 4 ? .0106f : depth;
                        edge = Face.Knurl;
                    }else if(glazed){
                        scale = stage == 0 ? frontScale : stage == 1 ? .951f : stage == 2 ? .982f :
                                stage == 3 ? 1 : .87f;
                        z = stage == 0 ? 0 : stage == 1 ? -.0011f : stage == 2 ? -.00078f :
                            stage == 3 ? .0045f : depth;
                        edge = Face.Bezel;
                    }
                    for (int i = 0; i < count; i++){
                        bool groove = knob && (i & 1) != 0 && (stage == 2 || stage == 3);
                        float shoulder = groove ? .17f : stage == 0 ? .43f : stage == 1 ? 1 :
                                         stage == 2 ? .87f : stage == 3 ? .52f : .13f;
                        Point(Outline(i) * (scale - (groove ? .052f : 0)), z, edge, caseColour, shoulder);
                    }
                }
                for (int stage = 0; stage < rings-1; stage++)
                {
                    int start = ring + stage * count;
                    for (int i = 0; i < count; i++)
                    {
                        int a = start + i, b = start + (i + 1) % count;
                        Triangle(a, b, b + count);
                        Triangle(a, b + count, a + count);
                    }
                }
                int front = vertices.Count;
                for (int i = 0; i < count; i++) Point(Outline(i) * frontScale, 0, face, ink);
                int pivot = Point(Vector2.zero, 0, face, ink);
                int rear = Point(Vector2.zero, depth, knob ? Face.Knurl : glazed ? Face.Bezel : Face.Case, caseColour, .13f);
                for (int i = 0; i < count; i++)
                {
                    Triangle(pivot, front + (i + 1) % count, front + i);
                    Triangle(rear, ring + (rings-1) * count + i, ring + (rings-1) * count + (i + 1) % count);
                }
            }

            void Triangle(int a, int b, int c)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetUVs(1, surfaces);
                mesh.SetColors(colours);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
