using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VRRacing.Finale;

namespace VRRacing.Desktop
{
    [DefaultExecutionOrder(1900)]
    public sealed class R11Heritage : MonoBehaviour
    {
        enum Car { None, PG86Drift, PG86Stock, S34Race, S34Stock, Trail, Motorbike, Truck }
        enum Finish { Leather, Fabric, Brushed, Carbon, Polymer, Anodized, Slip = 10, Race, Trip, Tachometer, Grade, Gear, Haulage, Throttle }

        static readonly int Data = Shader.PropertyToID("_Data");
        static readonly int Motion = Shader.PropertyToID("_Motion");

        PG.CarController car;
        XrViewDirector view;
        Material material;
        readonly List<Mesh> meshes = new List<Mesh>(2);
        readonly List<GameObject> assemblies = new List<GameObject>(3);
        Renderer originalWheel;
        bool originalWheelEnabled;
        float trip;
        R179Readout instruments;
        Rigidbody chassisBody;
        PG.DashboardInsideCar factory;
        R13Cockpit linkage;
        readonly R148Backlights dials = new R148Backlights();

        public static void Install(PG.CarController driver, XrViewDirector view)
        {
            if (!driver || driver.GetComponent<R08WheelRig>() || driver.GetComponentInChildren<R11Heritage>(true))
                return;

            Car type = Identify(driver);
            if (type == Car.None)
                return;

            var shader = Resources.Load<Shader>("R11Heritage");
            if (!shader || !shader.isSupported)
                return;

            var cabin = new GameObject("R11 " + type + " interior");
            cabin.transform.SetParent(driver.transform, false);
            cabin.AddComponent<R11Heritage>().Build(driver, view, type, shader);
        }

        static Car Identify(PG.CarController driver)
        {
            bool pg86 = false;
            bool s34 = false;
            int pgTrim = 0;
            int sTrim = 0;
            foreach (var part in driver.GetComponentsInChildren<Transform>(true))
            {
                switch (part.name)
                {
                    case "GMS_4x4_Steering_Wheel": return Car.Trail;
                    case "Motorbike_Handlebar": return Car.Motorbike;
                    case "Truck_Body_Front": return Car.Truck;
                    case "PG86_Bumper_F_2": return Car.PG86Drift;
                    case "PG86_Bumper_F_1": return Car.PG86Stock;
                    case "G34_Bumper_F_2": return Car.S34Race;
                    case "G34_Bumper_F_1": return Car.S34Stock;
                    case "PG86_Wing_L":
                    case "PG86_Wing_R":
                        pg86 = true;
                        pgTrim = Livery(part, "M_PG86", pgTrim);
                        break;
                    case "G34_Wing_L":
                    case "G34_Wing_R":
                        s34 = true;
                        sTrim = Livery(part, "M_S34", sTrim);
                        break;
                }
            }

            if (pg86 && pgTrim > 0) return pgTrim == 2 ? Car.PG86Drift : Car.PG86Stock;
            if (s34 && sTrim > 0) return sTrim == 2 ? Car.S34Race : Car.S34Stock;
            return Car.None;
        }

        static int Livery(Transform part, string stem, int previous)
        {
            if (!part.TryGetComponent(out Renderer renderer))
                return previous;
            foreach (Material material in renderer.sharedMaterials)
            {
                if (!material) continue;
                if (material.name.StartsWith(stem + "_1", StringComparison.Ordinal)) return 1;
                if (material.name.StartsWith(stem + "_2", StringComparison.Ordinal)) return 2;
            }
            return previous;
        }

        void Build(PG.CarController driver, XrViewDirector cameras, Car type, Shader shader)
        {
            car = driver;
            chassisBody=driver.GetComponent<Rigidbody>();
            view = cameras;
            factory = driver.GetComponentInChildren<PG.DashboardInsideCar>(true);
            if (factory)
            {
                // Dashboard_NewCar and Dashboard_OldCar keep the printed
                // dial, speed needle and RPM needle on separate child meshes.
                foreach (var face in factory.GetComponentsInChildren<MeshRenderer>(true))
                    dials.Add(face, 0);
            }
            material = new Material(shader) { name = type + " interior materials" };
            var bar = type == Car.Motorbike && driver is PG.BikeController rider ? rider.Handlebar : driver.SteerWheel;
            bool tailored = R12Coach.Fit(driver, cameras, 12 + (int)type, bar) && bar && bar.Find("R12 steering");
            if(R10Fleet.Instance)linkage=R10Fleet.Instance.GetComponent<R13Cockpit>();
            var details = new Model();
            Transform chassis = transform;
            switch (type)
            {
                case Car.PG86Drift:
                    Drift(details);
                    if (!tailored) Wheel(false);
                    break;
                case Car.PG86Stock:
                    Original86(details);
                    break;
                case Car.S34Race:
                    Race34(details);
                    if (!tailored) Wheel(true);
                    break;
                case Car.S34Stock:
                    Road34(details);
                    break;
                case Car.Trail:
                    Trail(details);
                    break;
                case Car.Motorbike:
                    Motorbike(details);
                    if (car is PG.BikeController bike && bike.Handlebar)
                        chassis = AlignedMount(bike.Handlebar, "Instrument bridge");
                    break;
                case Car.Truck:
                    Truck(details);
                    var cab = Array.Find(car.GetComponentsInChildren<Transform>(true), part => part.name == "Truck_Body_Front");
                    if (cab) chassis = AlignedMount(cab, "Dash and radio rack");
                    break;
            }
            Attach(details, chassis, "Detailed instrument panel");
            LateUpdate();
        }

        Transform AlignedMount(Transform parent, string label)
        {
            // Dashboard coordinates come from the vehicle root; the mount follows the animated assembly.
            var mount = new GameObject(label).transform;
            mount.SetPositionAndRotation(car.transform.position, car.transform.rotation);
            mount.SetParent(parent, true);
            assemblies.Add(mount.gameObject);
            return mount;
        }

        void Attach(Model model, Transform parent, string label)
        {
            var part = new GameObject(label);
            part.transform.SetParent(parent, false);
            var mesh = model.Compile(label);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            meshes.Add(mesh);
            assemblies.Add(part);
        }

        void Wheel(bool circuit)
        {
            Transform pivot = car.SteerWheel;
            if (!pivot || !pivot.TryGetComponent(out originalWheel))
                return;
            originalWheelEnabled = originalWheel.enabled;

            var model = new Model();
            Color grip = Ink(0x27282b);
            Color metal = Ink(circuit ? 0x535961 : 0xb8a898);
            Color accent = Ink(circuit ? 0xeded53 : 0xcf6247);
            float radius = circuit ? .158f : .164f;
            model.Rim(radius, circuit ? .022f : .019f, circuit ? -.111f : -.19f, grip, circuit ? Finish.Fabric : Finish.Leather);

            var origin = new Vector3(0, 0, -.011f);
            if (circuit)
            {
                model.Brace(new Vector3(-.147f, -.026f, .004f), origin, .052f, .014f, metal, Finish.Carbon);
                model.Brace(origin, new Vector3(.147f, -.026f, .004f), .052f, .014f, metal, Finish.Carbon);
                model.Brace(origin, new Vector3(0, -.113f, .004f), .062f, .014f, metal, Finish.Carbon);

                foreach (int side in new[] { -1, 1 })
                {
                    model.Box(new Vector3(.101f * side, -.021f, -.009f), .050f, .059f, .013f, .009f, Ink(0x3e424c), Finish.Polymer);
                    model.Disc(new Vector3(.106f * side, -.002f, -.017f), .008f, .008f, accent, Finish.Anodized);
                    model.Disc(new Vector3(.106f * side, -.028f, -.017f), .007f, .008f, Ink(0x5ba2ad), Finish.Anodized);
                }
            }
            else
            {
                model.Brace(new Vector3(-.153f, .010f, .003f), origin, .028f, .011f, metal, Finish.Brushed);
                model.Brace(origin, new Vector3(.153f, .010f, .003f), .028f, .011f, metal, Finish.Brushed);
                model.Brace(origin, new Vector3(0, -.149f, .003f), .031f, .011f, metal, Finish.Brushed);
                model.Box(new Vector3(-.104f, .003f, -.009f), .046f, .008f, .002f, .003f, Ink(0x333239), Finish.Polymer);
                model.Box(new Vector3(.104f, .003f, -.009f), .046f, .008f, .002f, .003f, Ink(0x333239), Finish.Polymer);
            }
            model.Disc(new Vector3(0, 0, -.023f), .054f, .021f, grip, Finish.Polymer, 24);
            model.Disc(new Vector3(0, 0, -.038f), .035f, .010f, metal, circuit ? Finish.Carbon : Finish.Brushed, 24);
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI / 3f;
                model.Bolt(new Vector3(Mathf.Sin(angle) * .043f, Mathf.Cos(angle) * .043f, -.034f), .005f, metal);
            }
            model.Box(new Vector3(0, radius + .001f, -.019f), .017f, .022f, .007f, .003f, accent, Finish.Fabric);
            Attach(model, pivot, "Steering wheel and quick release");
            originalWheel.enabled = false;
        }

        static Color Ink(int rgb)
        {
            Color srgb = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            return QualitySettings.activeColorSpace == ColorSpace.Linear ? srgb.linear : srgb;
        }

        static void Drift(Model m)
        {
            var oxide = Ink(0xa87759);
            var plate = Ink(0x62636a);
            var grip = Ink(0x454049);
            m.Box(new Vector3(.057f, .905f, .522f), .316f, .132f, .096f, .017f, grip, Finish.Fabric);
            m.Box(new Vector3(.032f, .900f, .475f), .234f, .105f, .016f, .009f, plate, Finish.Brushed);
            m.Dial(new Vector3(-.020f, .910f, .464f), .043f, oxide, Ink(0xffb780), Finish.Slip);
            m.Box(new Vector3(.071f, .918f, .463f), .061f, .058f, .020f, .009f, Ink(0x2d2929), Finish.Polymer);
            m.Face(new Vector3(.071f, .918f, .451f), .043f, .040f, Ink(0xffa475), Finish.Gear);
            m.Bolt(new Vector3(-.073f, .935f, .462f), .005f, oxide);
            m.Bolt(new Vector3(.138f, .935f, .462f), .005f, oxide);
            m.Bolt(new Vector3(-.073f, .865f, .462f), .005f, oxide);
            m.Bolt(new Vector3(.138f, .865f, .462f), .005f, oxide);
            // The lever and its guard sit low in the original centre console.
            m.Brace(new Vector3(.021f, .770f, .438f), new Vector3(.039f, .854f, .410f), .018f, .015f, oxide, Finish.Brushed);
            m.Box(new Vector3(.039f, .855f, .403f), .032f, .061f, .034f, .009f, Ink(0x3c2e32), Finish.Leather);
            m.Box(new Vector3(.039f, .868f, .385f), .022f, .011f, .004f, .004f, Ink(0xad5548), Finish.Anodized);
            for (int i = 0; i < 3; i++)
            {
                float x = .112f + i * .022f;
                m.Brace(new Vector3(x, .876f, .466f), new Vector3(x, .891f, .447f), .006f, .005f, oxide, Finish.Brushed);
            }
        }

        static void Original86(Model m)
        {
            var plum = Ink(0x62434b);
            var ivory = Ink(0xceaa82);
            m.Box(new Vector3(.029f, .952f, .583f), .331f, .063f, .095f, .019f, plum, Finish.Leather);
            m.Box(new Vector3(.029f, .931f, .531f), .311f, .009f, .010f, .004f, ivory, Finish.Brushed);
            m.Box(new Vector3(.008f, .922f, .530f), .160f, .055f, .042f, .008f, Ink(0x5a4b47), Finish.Polymer);
            m.Face(new Vector3(.008f, .923f, .507f), .112f, .034f, Ink(0xf5a963), Finish.Trip);
            for (int i = 0; i < 5; i++)
                m.Box(new Vector3(-.108f, .918f - i * .009f, .557f), .081f, .004f, .037f, .002f, Ink(0x805558), Finish.Polymer);
            m.Disc(new Vector3(-.059f, .921f, .504f), .010f, .008f, ivory, Finish.Brushed);
            m.Disc(new Vector3(.075f, .921f, .504f), .010f, .008f, ivory, Finish.Brushed);
        }

        static void Race34(Model m)
        {
            var carbon = Ink(0x454d54);
            var yellow = Ink(0xd7dc45);
            m.Box(new Vector3(.099f, .947f, .556f), .202f, .104f, .118f, .024f, carbon, Finish.Carbon);
            m.Box(new Vector3(.092f, .951f, .498f), .167f, .077f, .022f, .013f, Ink(0x282d33), Finish.Anodized);
            m.Face(new Vector3(.092f, .951f, .486f), .139f, .058f, Ink(0x9bdced), Finish.Race);
            m.Bolt(new Vector3(.000f, .955f, .500f), .005f, yellow);
            m.Bolt(new Vector3(.191f, .955f, .500f), .005f, yellow);
            m.Brace(new Vector3(-.005f, .954f, .526f), new Vector3(-.106f, .893f, .554f), .031f, .023f, Ink(0x666b6d), Finish.Brushed);
            m.Brace(new Vector3(-.005f, .890f, .505f), new Vector3(-.106f, .893f, .554f), .024f, .017f, carbon, Finish.Carbon);
            for (int i = 0; i < 3; i++)
                m.Box(new Vector3(.023f + i * .044f, .883f, .490f), .028f, .017f, .022f, .004f, i == 0 ? yellow : carbon, Finish.Anodized);
        }

        static void Road34(Model m)
        {
            var slate = Ink(0x515f66);
            var silver = Ink(0xc5c5b8);
            m.Box(new Vector3(.075f, .956f, .575f), .307f, .053f, .087f, .019f, slate, Finish.Leather);
            m.Box(new Vector3(.075f, .944f, .529f), .291f, .022f, .012f, .008f, silver, Finish.Brushed);
            m.Box(new Vector3(.096f, .928f, .514f), .163f, .068f, .065f, .012f, Ink(0x4a5055), Finish.Polymer);
            m.Dial(new Vector3(.051f, .929f, .489f), .022f, silver, Ink(0xecdd9e), Finish.Tachometer);
            m.Dial(new Vector3(.096f, .929f, .489f), .022f, silver, Ink(0xecdd9e), Finish.Throttle);
            m.Box(new Vector3(.141f, .929f, .483f), .037f, .044f, .015f, .008f, silver, Finish.Brushed);
            m.Face(new Vector3(.141f, .929f, .474f), .027f, .032f, Ink(0xebc879), Finish.Gear);
            m.Bolt(new Vector3(.022f, .951f, .479f), .004f, silver);
            m.Bolt(new Vector3(.168f, .951f, .479f), .004f, silver);
        }

        static void Trail(Model m)
        {
            var olive = Ink(0x777760);
            var rubber = Ink(0x4c5450);
            var amber = Ink(0xeba96c);
            m.Box(new Vector3(.008f, 1.081f, .653f), .330f, .163f, .090f, .024f, olive, Finish.Polymer);
            m.Box(new Vector3(.011f, 1.084f, .606f), .270f, .118f, .018f, .017f, rubber, Finish.Fabric);
            m.Dial(new Vector3(-.026f, 1.088f, .591f), .053f, Ink(0xb4a589), Ink(0xd9e09d), Finish.Grade);
            m.Box(new Vector3(.072f, 1.086f, .592f), .067f, .085f, .020f, .011f, Ink(0x33372d), Finish.Polymer);
            m.Face(new Vector3(.072f, 1.092f, .581f), .046f, .049f, amber, Finish.Gear);
            foreach (int side in new[] { -1, 1 })
            {
                float x = .011f + side * .140f;
                m.Brace(new Vector3(x, 1.024f, .595f), new Vector3(x, 1.137f, .595f), .025f, .026f, Ink(0x9b8f73), Finish.Anodized);
                m.Bolt(new Vector3(x, 1.122f, .577f), .006f, amber);
                m.Bolt(new Vector3(x, 1.035f, .577f), .006f, amber);
            }
            m.Box(new Vector3(.013f, 1.146f, .620f), .273f, .015f, .064f, .006f, rubber, Finish.Polymer);
        }

        static void Motorbike(Model m)
        {
            var titanium = Ink(0x9baea8);
            var bronze = Ink(0xb49865);
            var rubber = Ink(0x3c4547);
            m.Box(new Vector3(0, 1.120f, .540f), .202f, .020f, .068f, .009f, rubber, Finish.Polymer);
            m.Box(new Vector3(0, 1.112f, .510f), .145f, .012f, .017f, .005f, titanium, Finish.Brushed);
            m.Box(new Vector3(0, 1.086f, .511f), .081f, .067f, .055f, .015f, rubber, Finish.Polymer);
            m.Box(new Vector3(0, 1.086f, .482f), .057f, .049f, .008f, .009f, bronze, Finish.Anodized);
            m.Face(new Vector3(0, 1.087f, .477f), .044f, .038f, Ink(0x8de0bd), Finish.Gear);
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 mount = new Vector3(.168f * side, 1.035f, .508f);
                m.Brace(new Vector3(.084f * side, 1.117f, .526f), mount, .022f, .017f, titanium, Finish.Brushed);
                m.Brace(mount, new Vector3(.183f * side, .964f, .504f), .024f, .018f, bronze, Finish.Anodized);
                m.Box(mount, .051f, .054f, .040f, .011f, rubber, Finish.Polymer);
                m.Disc(mount - Vector3.forward * .024f, .016f, .012f, titanium, Finish.Brushed);
                m.Bolt(mount - Vector3.forward * .031f, .008f, bronze);
            }
        }

        static void Truck(Model m)
        {
            var umber = Ink(0x765b4d);
            var nickel = Ink(0xbab3a4);
            var charcoal = Ink(0x3d3734);
            m.Box(new Vector3(-.047f, 2.077f, 1.885f), .442f, .167f, .106f, .027f, umber, Finish.Leather);
            m.Box(new Vector3(-.047f, 2.142f, 1.829f), .421f, .026f, .019f, .009f, nickel, Finish.Brushed);
            m.Box(new Vector3(-.046f, 2.082f, 1.819f), .319f, .126f, .055f, .021f, charcoal, Finish.Polymer);
            m.Box(new Vector3(-.046f, 2.105f, 1.787f), .224f, .086f, .013f, .012f, nickel, Finish.Brushed);
            m.Face(new Vector3(-.046f, 2.105f, 1.779f), .198f, .066f, Ink(0x9ace91), Finish.Haulage);
            m.Disc(new Vector3(-.175f, 2.092f, 1.781f), .019f, .023f, charcoal, Finish.Polymer);
            m.Disc(new Vector3(.083f, 2.092f, 1.781f), .019f, .023f, charcoal, Finish.Polymer);
            for (int i = 0; i < 4; i++)
            {
                m.Box(new Vector3(-.122f + i * .049f, 2.047f, 1.787f), .034f, .013f, .013f, .003f, nickel, Finish.Anodized);
                m.Box(new Vector3(.138f, 2.115f - i * .016f, 1.825f), .050f, .006f, .011f, .003f, charcoal, Finish.Polymer);
            }
            m.Bolt(new Vector3(-.237f, 2.141f, 1.817f), .008f, nickel);
            m.Bolt(new Vector3(.141f, 2.141f, 1.817f), .008f, nickel);
        }

        void LateUpdate()
        {
            if (!car || !material) return;
            bool connected=linkage&&linkage.BoundTo(car);
            float speed=connected?linkage.SpeedKph/3.6f:car.CurrentSpeed;
            trip += speed * Time.deltaTime * .001f;
            if (view && !view.XrActive && !view.DesktopCockpit) return;
            material.SetVector(Data, R148Instruments.Readout(speed * 3.6f, connected?linkage.Tachometer:Mathf.Clamp01(car.EngineRPM / Mathf.Max(1, car.MaxRPM)), car.CurrentGear, trip));
            instruments.Apply(car,linkage,material);
            dials.Apply(R148Instruments.Level);
            if (R148Instruments.Testing)
            {
                float t = R148Instruments.Needle;
                // The factory controller writes in Update. Preserve the dashboard sweep during start-up.
                if (factory && factory.isActiveAndEnabled && !factory.IsDead)
                {
                    if (factory.SpeedArrow)
                        factory.SpeedArrow.localRotation = Quaternion.AngleAxis(Mathf.Lerp(factory.MinSpeedAngle, factory.MaxSpeedAngle, t), Vector3.forward);
                    if (factory.RPMArrow)
                        factory.RPMArrow.localRotation = Quaternion.AngleAxis(Mathf.Lerp(factory.MinRPMAngle, factory.MaxRPMAngle, t), Vector3.forward);
                }
                material.SetVector(Motion, new Vector4(18*t, -9*t, 55*t, t));
                return;
            }
            // The existing donor scale is in m/s. Preserve the factory
            // self-test, damage behaviour and calibrated sweep end stops.
            if(connected&&factory&&factory.isActiveAndEnabled&&!factory.IsDead){
                float speedDial=Mathf.Clamp01(linkage.SpeedNeedle/(3.6f*Mathf.Max(.01f,factory.MaxSpeed)));
                if(factory.SpeedArrow)factory.SpeedArrow.localRotation=Quaternion.AngleAxis(
                    Mathf.Lerp(factory.MinSpeedAngle,factory.MaxSpeedAngle,speedDial),Vector3.forward);
                if(factory.RPMArrow)factory.RPMArrow.localRotation=Quaternion.AngleAxis(
                    Mathf.Lerp(factory.MinRPMAngle,factory.MaxRPMAngle,linkage.Tachometer),Vector3.forward);
            }
            // Derive the attitude from gravity, independent of yaw and Euler wrapping.
            var up=car.transform.InverseTransformDirection(Vector3.up);
            float roll=Mathf.Atan2(up.x,up.y)*Mathf.Rad2Deg;
            float pitch=-Mathf.Asin(Mathf.Clamp(up.z,-1,1))*Mathf.Rad2Deg;
            float slip=chassisBody?R179Readout.Slip(car.transform.InverseTransformDirection(chassisBody.velocity)):
                speed<1?0:car.VelocityAngle;
            material.SetVector(Motion, new Vector4(roll,pitch,slip,
                connected?linkage.Travel.x:Mathf.Clamp01(car.CurrentAcceleration)));
        }

        void OnDisable() => dials.Apply(1);

        void OnDestroy()
        {
            if (originalWheel) originalWheel.enabled = originalWheelEnabled;
            foreach (var assembly in assemblies) if (assembly) Destroy(assembly);
            foreach (var mesh in meshes) if (mesh) Destroy(mesh);
            if (material) Destroy(material);
        }

        sealed class Model
        {
            readonly List<Vector3> points = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Vector2> finish = new List<Vector2>();
            readonly List<Color> colors = new List<Color>();
            readonly List<int> triangles = new List<int>();

            void Vertex(Vector3 point, Vector2 texcoord, Color color, Finish surface)
            {
                points.Add(point);
                uv.Add(texcoord);
                finish.Add(new Vector2((int)surface, 0));
                colors.Add(color);
            }

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, Finish surface)
            {
                int first = points.Count;
                Vertex(a, Vector2.zero, color, surface);
                Vertex(b, Vector2.right, color, surface);
                Vertex(c, Vector2.one, color, surface);
                Vertex(d, Vector2.up, color, surface);
                triangles.AddRange(new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
            }

            public void Face(Vector3 center, float width, float height, Color color, Finish surface)
            {
                Vector3 x = Vector3.right * (width * .5f);
                Vector3 y = Vector3.up * (height * .5f);
                Quad(center - x - y, center + x - y, center + x + y, center - x + y, color, surface);
            }

            public void Box(Vector3 center, float width, float height, float depth, float chamfer, Color color, Finish surface)
            {
                float x = width * .5f;
                float y = height * .5f;
                float c = Mathf.Min(chamfer, Mathf.Min(x, y) * .90f);
                var shape = new[]
                {
                    new Vector2(-x + c, -y), new Vector2(x - c, -y), new Vector2(x, -y + c), new Vector2(x, y - c),
                    new Vector2(x - c, y), new Vector2(-x + c, y), new Vector2(-x, y - c), new Vector2(-x, -y + c)
                };
                Housing(center, shape, depth, color, surface);
            }

            public void Disc(Vector3 center, float radius, float depth, Color color, Finish surface, int sides = 16)
            {
                var shape = new Vector2[sides];
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * Mathf.PI * 2f / sides;
                    shape[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                }
                Housing(center, shape, depth, color, surface);
            }

            void Housing(Vector3 center, Vector2[] shape, float depth, Color color, Finish surface)
            {
                float front = -depth * .5f;
                float chamfer = Mathf.Min(.007f, depth * .28f);
                Vector3 At(int i, float scale, float z) => center + new Vector3(shape[i].x * scale, shape[i].y * scale, z);
                for (int i = 0; i < shape.Length; i++)
                {
                    int j = (i + 1) % shape.Length;
                    Quad(At(i, 1, front + chamfer), At(j, 1, front + chamfer), At(j, .89f, front), At(i, .89f, front), color, surface);
                    Quad(At(i, 1, -front), At(j, 1, -front), At(j, 1, front + chamfer), At(i, 1, front + chamfer), color, surface);
                    Quad(At(i, .89f, front), At(j, .89f, front), center + Vector3.forward * front, center + Vector3.forward * front, color, surface);
                    Quad(At(j, 1, -front), At(i, 1, -front), center - Vector3.forward * front, center - Vector3.forward * front, color, surface);
                }
            }

            public void Dial(Vector3 center, float radius, Color bezel, Color ink, Finish mode)
            {
                Disc(center, radius, .027f, bezel, Finish.Brushed, 30);
                Disc(center - Vector3.forward * .013f, radius * .87f, .009f, Ink(0x2b2c2b), Finish.Polymer, 28);
                Face(center - Vector3.forward * .018f, radius * 1.67f, radius * 1.67f, ink, mode);
            }

            public void Bolt(Vector3 center, float radius, Color color)
            {
                Disc(center, radius, .005f, color, Finish.Brushed, 6);
                Box(center - Vector3.forward * .003f, radius * 1.18f, radius * .21f, .001f, .0005f, Ink(0x332f2c), Finish.Polymer);
            }

            public void Brace(Vector3 from, Vector3 to, float width, float depth, Color color, Finish surface)
            {
                Vector3 direction = (to - from).normalized;
                Vector3 x = Vector3.Cross(Vector3.forward, direction).normalized * (width * .5f);
                Vector3 z = Vector3.Cross(direction, x.normalized) * (depth * .5f);
                Quad(from - x - z, from + x - z, to + x - z, to - x - z, color, surface);
                Quad(from + x + z, from - x + z, to - x + z, to + x + z, color, surface);
                Quad(from + x - z, from + x + z, to + x + z, to + x - z, color, surface);
                Quad(from - x + z, from - x - z, to - x - z, to - x + z, color, surface);
                Quad(from - x + z, from + x + z, from + x - z, from - x - z, color, surface);
                Quad(to - x - z, to + x - z, to + x + z, to - x + z, color, surface);
            }

            public void Rim(float radius, float thickness, float bottom, Color color, Finish surface)
            {
                const int segments = 48;
                const int section = 10;
                int first = points.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float around = i * Mathf.PI * 2f / segments;
                    var radial = new Vector3(Mathf.Cos(around), Mathf.Sin(around), 0);
                    var center = new Vector3(radial.x * radius, Mathf.Max(bottom, radial.y * radius), 0);
                    for (int j = 0; j < section; j++)
                    {
                        float arc = j * Mathf.PI * 2f / section;
                        Vector3 p = center + radial * (Mathf.Cos(arc) * thickness) + Vector3.forward * (Mathf.Sin(arc) * thickness);
                        Vertex(p, new Vector2(i / (float)segments, j / (float)section), color, surface);
                    }
                }
                for (int i = 0; i < segments; i++)
                for (int j = 0; j < section; j++)
                {
                    int a = first + i * section + j;
                    int b = first + i * section + (j + 1) % section;
                    triangles.AddRange(new[] { a, a + section, b, b, a + section, b + section });
                }
            }

            public Mesh Compile(string label)
            {
                var mesh = new Mesh { name = label };
                mesh.SetVertices(points);
                mesh.SetUVs(0, uv);
                mesh.SetUVs(1, finish);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
