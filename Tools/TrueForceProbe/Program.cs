using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

static class Program
{
    const uint DirectInputVersion = 0x0800;
    const uint Di8DevClassGameCtrl = 4;
    const uint DiedflAttachedOnly = 1;
    const uint DisclNonExclusive = 0x02;
    const uint DisclBackground = 0x08;
    const int TrueForceMode = 1;
    const int SampleRate = 1000;

    static readonly Guid IidDirectInput8W = new Guid("BF798031-483A-4DA2-AA99-5D64ED369700");
    static readonly EnumCallback EnumDeviceCallback = EnumDevice;

    static IntPtr module;
    static IntPtr wheel;
    static IntPtr device;
    static IntPtr directInput;
    static string productName;

    static Guid foundGuid;
    static string foundProductName;
    static bool foundDevice;

    static DllOpenFn DllOpen;
    static DllCloseFn DllClose;
    static OpenByDirectInputFn OpenByDirectInput;
    static SetForceModeFn SetForceMode;
    static CloseWheelFn CloseWheel;
    static SupportedFn Supported;
    static SimpleFn Available;
    static GetDoubleFn GetGainTf;
    static GetDoubleFn GetGainKf;
    static GetDoubleFn GetMaxPeakTorqueKf;
    static GetDoubleFn GetMaxContinuousTorqueKf;
    static GetDoubleFn GetAngleDegrees;
    static GetDoubleFn GetAngularVelocityDegrees;
    static GetDoubleFn GetOperatingRangeDegrees;
    static SetDoubleFn SetOperatingRange;
    static GetRateBoundsFn GetTorqueRateBounds;
    static SetTorqueKfFn SetTorqueKf;
    static SetTorqueTfFn SetTorqueTf;
    static SimpleFn ClearKf;
    static SimpleFn ClearTf;

    // Optional exports: probed, not required.
    static GetDoubleFn GetTorqueKf;
    static GetDoubleFn GetHapticRate;
    static SimpleOutIntFn GetHapticThreadStatus;
    static SetIntFn SetStreamTf;

    static int Main(string[] args)
    {
        string mode = args.Length > 0 ? args[0].ToLowerInvariant() : "dump";

        try
        {
            if (!Open())
                return 1;

            DumpGetters();

            if (mode == "dump")
                return 0;

            if (mode == "clear")
            {
                if (ClearKf != null)
                    Console.WriteLine("ClearKF hr=0x" + ClearKf(wheel).ToString("X8"));
                if (ClearTf != null)
                    Console.WriteLine("ClearTF hr=0x" + ClearTf(wheel).ToString("X8"));
                return 0;
            }

            if (mode == "kf")
            {
                float amplitude = args.Length > 1 ? float.Parse(args[1]) : 0.5f;
                float seconds = args.Length > 2 ? float.Parse(args[2]) : 2f;
                RunKf(amplitude, seconds);
            }
            else if (mode == "tf")
            {
                float amplitude = args.Length > 1 ? float.Parse(args[1]) : 1f;
                float hz = args.Length > 2 ? float.Parse(args[2]) : 60f;
                float seconds = args.Length > 3 ? float.Parse(args[3]) : 3f;
                RunTf(amplitude, hz, 0f, seconds);
            }
            else if (mode == "tfn")
            {
                float amplitude = args.Length > 1 ? float.Parse(args[1]) : 1f;
                float seconds = args.Length > 2 ? float.Parse(args[2]) : 3f;
                RunTf(amplitude, 0f, 1f, seconds);
            }
            else if (mode == "sweep")
            {
                float amplitude = args.Length > 1 ? float.Parse(args[1]) : 1f;
                float seconds = args.Length > 2 ? float.Parse(args[2]) : 8f;
                RunSweep(amplitude, seconds);
            }
            else if (mode == "frames")
            {
                float amplitude = args.Length > 1 ? float.Parse(args[1]) : 1f;
                float hz = args.Length > 2 ? float.Parse(args[2]) : 60f;
                float seconds = args.Length > 3 ? float.Parse(args[3]) : 3f;
                RunTfFrames(amplitude, hz, seconds);
            }
            else if (mode == "stream")
            {
                float amplitude = args.Length > 1 ? float.Parse(args[1]) : 1f;
                float hz = args.Length > 2 ? float.Parse(args[2]) : 60f;
                float seconds = args.Length > 3 ? float.Parse(args[3]) : 3f;
                if (SetStreamTf != null)
                {
                    int hr = SetStreamTf(wheel, 1);
                    Console.WriteLine("SetStreamTF(1) hr=0x" + hr.ToString("X8"));
                }
                else
                {
                    Console.WriteLine("SetStreamTF not bound");
                }
                RunTf(amplitude, hz, 0f, seconds);
                if (SetStreamTf != null)
                {
                    int hr = SetStreamTf(wheel, 0);
                    Console.WriteLine("SetStreamTF(0) hr=0x" + hr.ToString("X8"));
                }
            }

            return 0;
        }
        finally
        {
            Close();
        }
    }

    static bool Open()
    {
        string path = FindDll();
        if (path == null)
        {
            Console.WriteLine("trueforce_sdk_x64.dll not found");
            return false;
        }

        module = LoadLibraryW(path);
        if (module == IntPtr.Zero)
        {
            Console.WriteLine("LoadLibraryW failed " + Marshal.GetLastWin32Error());
            return false;
        }

        DllOpen = Bind<DllOpenFn>("dllOpen");
        DllClose = Bind<DllCloseFn>("dllClose");
        OpenByDirectInput = Bind<OpenByDirectInputFn>("logiWheelOpenByDirectInputW");
        SetForceMode = Bind<SetForceModeFn>("logiWheelSetForceMode");
        CloseWheel = Bind<CloseWheelFn>("logiWheelClose");
        Supported = Bind<SupportedFn>("logiTrueForceSupported");
        Available = Bind<SimpleFn>("logiTrueForceAvailable");
        GetGainTf = Bind<GetDoubleFn>("logiTrueForceGetGainTF");
        GetGainKf = Bind<GetDoubleFn>("logiTrueForceGetGainKF");
        GetMaxPeakTorqueKf = Bind<GetDoubleFn>("logiTrueForceGetMaxPeakTorqueKF");
        GetMaxContinuousTorqueKf = Bind<GetDoubleFn>("logiTrueForceGetMaxContinuousTorqueKF");
        GetAngleDegrees = Bind<GetDoubleFn>("logiTrueForceGetAngleDegrees");
        GetAngularVelocityDegrees = Bind<GetDoubleFn>("logiTrueForceGetAngularVelocityDegrees");
        GetOperatingRangeDegrees = Bind<GetDoubleFn>("logiWheelGetOperatingRangeDegrees");
        SetOperatingRange = Bind<SetDoubleFn>("logiWheelSetOperatingRangeDegrees");
        GetTorqueRateBounds = Bind<GetRateBoundsFn>("logiTrueForceGetTorqueTFRateBounds");
        SetTorqueKf = Bind<SetTorqueKfFn>("logiTrueForceSetTorqueKF");
        SetTorqueTf = Bind<SetTorqueTfFn>("logiTrueForceSetTorqueTFfloat");
        ClearKf = Bind<SimpleFn>("logiTrueForceClearKF");
        ClearTf = Bind<SimpleFn>("logiTrueForceClearTF");

        GetTorqueKf = Bind<GetDoubleFn>("logiTrueForceGetTorqueKF");
        GetHapticRate = Bind<GetDoubleFn>("logiTrueForceGetHapticRate");
        GetHapticThreadStatus = Bind<SimpleOutIntFn>("logiTrueForceGetHapticThreadStatus");
        SetStreamTf = Bind<SetIntFn>("logiTrueForceSetStreamTF");

        if (DllOpen == null || OpenByDirectInput == null || SetForceMode == null ||
            SetTorqueKf == null || SetTorqueTf == null)
        {
            Console.WriteLine("SDK is missing expected exports");
            return false;
        }

        int hr = DllOpen();
        Console.WriteLine("dllOpen hr=0x" + hr.ToString("X8"));
        if (hr == 0)
            return false;

        if (SetForceMode == null)
            return false;

        IntPtr hwnd = GetConsoleWindow();
        if (hwnd == IntPtr.Zero)
            hwnd = GetDesktopWindow();

        Guid iid = IidDirectInput8W;
        int di8 = DirectInput8Create(GetModuleHandleW(IntPtr.Zero), DirectInputVersion,
                                     ref iid, out directInput, IntPtr.Zero);
        if (di8 < 0)
        {
            Console.WriteLine("DirectInput8Create failed 0x" + di8.ToString("X8"));
            return false;
        }

        foundDevice = false;
        int enumHr = VTable<EnumDevicesFn>(directInput, 4)(directInput, Di8DevClassGameCtrl,
                                                           EnumDeviceCallback, IntPtr.Zero,
                                                           DiedflAttachedOnly);
        Console.WriteLine("EnumDevices hr=0x" + enumHr.ToString("X8") +
                          " found=" + (foundDevice ? foundProductName : "none"));
        if (!foundDevice)
            return false;

        productName = foundProductName;

        Guid guid = foundGuid;
        int createHr = VTable<CreateDeviceFn>(directInput, 3)(directInput, ref guid, out device, IntPtr.Zero);
        Console.WriteLine("CreateDevice hr=0x" + createHr.ToString("X8"));
        if (createHr < 0)
            return false;

        int formatHr = VTable<SetDataFormatFn>(device, 11)(device, GetdfDIJoystick());
        Console.WriteLine("SetDataFormat hr=0x" + formatHr.ToString("X8"));
        if (formatHr < 0)
            return false;

        int levelHr = VTable<SetCooperativeLevelFn>(device, 13)(device, hwnd,
                                                                DisclNonExclusive | DisclBackground);
        Console.WriteLine("SetCooperativeLevel hr=0x" + levelHr.ToString("X8"));

        int acquireHr = VTable<AcquireFn>(device, 7)(device);
        Console.WriteLine("Acquire hr=0x" + acquireHr.ToString("X8"));
        if (acquireHr < 0)
            return false;

        int openHr = OpenByDirectInput(device, out wheel);
        Console.WriteLine("OpenByDirectInput hr=0x" + openHr.ToString("X8") +
                          " wheel=" + wheel.ToString("X"));
        if (openHr < 0 || wheel == IntPtr.Zero)
            return false;

        int modeHr = SetForceMode(wheel, TrueForceMode);
        Console.WriteLine("SetForceMode(1) hr=0x" + modeHr.ToString("X8"));
        if (modeHr < 0)
            return false;

        if (SetOperatingRange != null)
        {
            int rangeHr = SetOperatingRange(wheel, 360.0);
            Console.WriteLine("SetOperatingRange(360) hr=0x" + rangeHr.ToString("X8"));
        }

        return true;
    }

    static void DumpGetters()
    {
        Console.WriteLine("--- getters ---");
        Console.WriteLine("product            = " + productName);

        int supported = 0;
        if (Supported != null && Supported(wheel, out supported) >= 0)
            Console.WriteLine("supported          = " + supported);
        if (Available != null)
            Console.WriteLine("available          = " + Available(wheel));

        double value;
        if (GetGainTf != null && GetGainTf(wheel, out value) >= 0)
            Console.WriteLine("gain TF            = " + value);
        if (GetGainKf != null && GetGainKf(wheel, out value) >= 0)
            Console.WriteLine("gain KF            = " + value);
        if (GetMaxPeakTorqueKf != null && GetMaxPeakTorqueKf(wheel, out value) >= 0)
            Console.WriteLine("max peak torque    = " + value);
        if (GetMaxContinuousTorqueKf != null && GetMaxContinuousTorqueKf(wheel, out value) >= 0)
            Console.WriteLine("max cont torque    = " + value);

        double low, high;
        if (GetTorqueRateBounds != null && GetTorqueRateBounds(wheel, out low, out high) >= 0)
            Console.WriteLine("TF rate bounds     = " + low + ".." + high);

        if (GetHapticRate != null && GetHapticRate(wheel, out value) >= 0)
            Console.WriteLine("haptic rate        = " + value);
        else
            Console.WriteLine("haptic rate        = (call failed)");

        int status = -1;
        if (GetHapticThreadStatus != null && GetHapticThreadStatus(wheel, out status) >= 0)
            Console.WriteLine("haptic thread      = " + status);
        else
            Console.WriteLine("haptic thread      = (call failed)");

        if (GetOperatingRangeDegrees != null && GetOperatingRangeDegrees(wheel, out value) >= 0)
            Console.WriteLine("operating range    = " + value);

        if (GetAngleDegrees != null && GetAngleDegrees(wheel, out value) >= 0)
            Console.WriteLine("angle              = " + value);
        if (GetAngularVelocityDegrees != null && GetAngularVelocityDegrees(wheel, out value) >= 0)
            Console.WriteLine("angular velocity   = " + value);
        if (GetTorqueKf != null && GetTorqueKf(wheel, out value) >= 0)
            Console.WriteLine("torque KF          = " + value);
    }

    static void PrintHaptic()
    {
        double rate = 0;
        int rateHr = GetHapticRate != null ? GetHapticRate(wheel, out rate) : -1;
        Console.WriteLine("haptic rate        = " + (rateHr >= 0 ? rate.ToString() : "?") +
                          " (hr=0x" + rateHr.ToString("X8") + ")");

        int status = -1;
        int statusHr = GetHapticThreadStatus != null ? GetHapticThreadStatus(wheel, out status) : -1;
        Console.WriteLine("haptic thread      = " + (statusHr >= 0 ? status.ToString() : "?") +
                          " (hr=0x" + statusHr.ToString("X8") + ")");
    }

    static int PushTf(float[] buffer, int count)
    {
        GCHandle pinned = GCHandle.Alloc(buffer, GCHandleType.Pinned);
        try
        {
            return SetTorqueTf(wheel, pinned.AddrOfPinnedObject(), count, SampleRate);
        }
        finally
        {
            pinned.Free();
        }
    }

    static void RunKf(float amplitude, float seconds)
    {
        Console.WriteLine("KF " + amplitude + " Nm for " + seconds + " s");
        int hr = SetTorqueKf(wheel, amplitude);
        Console.WriteLine("SetTorqueKF hr=0x" + hr.ToString("X8"));
        SampleWhile(seconds);
        SetTorqueKf(wheel, 0);
        Console.WriteLine("KF released");
    }

    static void RunTf(float amplitude, float hz, float noiseMix, float seconds)
    {
        Console.WriteLine("TF " + amplitude + " Nm freq=" + hz + " noise=" + noiseMix +
                          " for " + seconds + " s");
        Stream(seconds, amplitude, hz, noiseMix, 10, false);
        ClearTf(wheel);
        Console.WriteLine("TF cleared");
    }

    static void RunSweep(float amplitude, float seconds)
    {
        Console.WriteLine("TF sweep 20..200 Hz at " + amplitude + " Nm for " + seconds + " s");
        StreamSweep(seconds, amplitude);
        ClearTf(wheel);
        Console.WriteLine("TF cleared");
    }

    static void RunTfFrames(float amplitude, float hz, float seconds)
    {
        Console.WriteLine("TF frames 90 fps " + amplitude + " Nm freq=" + hz +
                          " for " + seconds + " s");
        Stream(seconds, amplitude, hz, 0f, 0, true);
        ClearTf(wheel);
        Console.WriteLine("TF cleared");
    }

    static void Stream(float seconds, float amplitude, float hz, float noiseMix,
                       int blockMilliseconds, bool framePacing)
    {
        float[] buffer = new float[SampleRate];
        Stopwatch clock = Stopwatch.StartNew();
        double phase = 0;
        long pushed = 0;
        int blocks = 0;
        int lastHr = 0;
        Random random = new Random(12345);

        while (true)
        {
            double elapsed = clock.Elapsed.TotalSeconds;
            if (elapsed >= seconds)
                break;

            int target;
            if (framePacing)
            {
                double frames = Math.Floor(elapsed * 90.0) + 1;
                target = (int)(frames / 90.0 * SampleRate);
            }
            else
            {
                target = (int)(elapsed * SampleRate);
            }

            int count = target - (int)pushed;
            if (count <= 0)
            {
                Thread.Sleep(1);
                continue;
            }
            if (count > buffer.Length)
                count = buffer.Length;

            for (int i = 0; i < count; i++)
            {
                phase += 2.0 * Math.PI * hz / SampleRate;
                if (phase > 2.0 * Math.PI * 1000.0)
                    phase -= 2.0 * Math.PI * 1000.0;

                double tone = hz > 0 ? Math.Sin(phase) : 0;
                double noise = random.NextDouble() * 2.0 - 1.0;
                buffer[i] = (float)(amplitude * ((1.0 - noiseMix) * tone + noiseMix * noise));
            }

            lastHr = PushTf(buffer, count);
            pushed += count;
            blocks++;

            if (framePacing)
                Thread.Sleep(11);
            else if (blockMilliseconds > 0)
                Thread.Sleep(blockMilliseconds);
        }

        Console.WriteLine("stream blocks=" + blocks + " samples=" + pushed +
                          " lastHr=0x" + lastHr.ToString("X8"));
        PrintHaptic();
    }

    static void StreamSweep(float seconds, float amplitude)
    {
        float[] buffer = new float[SampleRate];
        Stopwatch clock = Stopwatch.StartNew();
        double phase = 0;
        long pushed = 0;
        int lastHr = 0;

        while (true)
        {
            double elapsed = clock.Elapsed.TotalSeconds;
            if (elapsed >= seconds)
                break;

            int target = (int)(elapsed * SampleRate) + 1;
            int count = target - (int)pushed;
            if (count <= 0)
            {
                Thread.Sleep(1);
                continue;
            }
            if (count > buffer.Length)
                count = buffer.Length;

            for (int i = 0; i < count; i++)
            {
                double t = elapsed + (double)i / SampleRate;
                double f = 20.0 * Math.Pow(10.0, t / seconds);
                phase += 2.0 * Math.PI * f / SampleRate;
                buffer[i] = (float)(amplitude * Math.Sin(phase));
            }

            lastHr = PushTf(buffer, count);
            pushed += count;
            Thread.Sleep(10);
        }

        Console.WriteLine("sweep samples=" + pushed + " lastHr=0x" + lastHr.ToString("X8"));
    }

    static void SampleWhile(float seconds)
    {
        Stopwatch clock = Stopwatch.StartNew();
        int ticks = 0;
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            Thread.Sleep(100);
            ticks++;
            if (ticks % 5 != 0)
                continue;

            double kf;
            string kfText = "?";
            if (GetTorqueKf != null && GetTorqueKf(wheel, out kf) >= 0)
                kfText = kf.ToString("0.###");
            Console.WriteLine("  t=" + clock.Elapsed.TotalSeconds.ToString("0.0") +
                              " KF=" + kfText);
        }
    }

    static void Close()
    {
        try
        {
            if (wheel != IntPtr.Zero)
            {
                if (ClearTf != null) ClearTf(wheel);
                if (ClearKf != null) ClearKf(wheel);
                if (CloseWheel != null) CloseWheel(wheel);
                wheel = IntPtr.Zero;
            }
            if (DllClose != null)
                DllClose();
        }
        catch (Exception)
        {
        }

        ReleaseCom(device);
        device = IntPtr.Zero;
        ReleaseCom(directInput);
        directInput = IntPtr.Zero;
    }

    static string FindDll()
    {
        string root = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Logi", "Trueforce");
        if (!System.IO.Directory.Exists(root))
            return null;

        string bestPath = null;
        Version bestVersion = null;
        foreach (string directory in System.IO.Directory.GetDirectories(root))
        {
            string candidate = System.IO.Path.Combine(directory, "trueforce_sdk_x64.dll");
            if (!System.IO.File.Exists(candidate))
                continue;

            string name = System.IO.Path.GetFileName(directory).Replace('_', '.');
            Version version;
            if (!Version.TryParse(name, out version))
                continue;

            if (bestVersion == null || version > bestVersion)
            {
                bestVersion = version;
                bestPath = candidate;
            }
        }
        return bestPath;
    }

    static T Bind<T>(string export) where T : class
    {
        IntPtr address = GetProcAddress(module, export);
        if (address == IntPtr.Zero)
            return null;
        return (T)(object)Marshal.GetDelegateForFunctionPointer(address, typeof(T));
    }

    static void ReleaseCom(IntPtr instance)
    {
        if (instance == IntPtr.Zero)
            return;
        VTable<ReleaseComFn>(instance, 2)(instance);
    }

    static T VTable<T>(IntPtr instance, int index) where T : class
    {
        IntPtr vtable = Marshal.ReadIntPtr(instance);
        return (T)(object)Marshal.GetDelegateForFunctionPointer(
            Marshal.ReadIntPtr(vtable, index * IntPtr.Size), typeof(T));
    }

    static int EnumDevice(IntPtr instancePtr, IntPtr context)
    {
        DIDeviceInstanceW instance = Marshal.PtrToStructure<DIDeviceInstanceW>(instancePtr);
        if (instance.tszProductName != null &&
            instance.tszProductName.IndexOf("G923", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            foundGuid = instance.guidInstance;
            foundProductName = instance.tszProductName;
            foundDevice = true;
            return 0;
        }
        return 1;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DIDeviceInstanceW
    {
        public int dwSize;
        public Guid guidInstance;
        public Guid guidProduct;
        public int dwDevType;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string tszInstanceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string tszProductName;
        public Guid guidFFDriver;
        public ushort wUsagePage;
        public ushort wUsage;
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int EnumCallback(IntPtr instance, IntPtr context);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int EnumDevicesFn(IntPtr self, uint deviceType, EnumCallback callback, IntPtr context, uint flags);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int CreateDeviceFn(IntPtr self, ref Guid instanceGuid, out IntPtr device, IntPtr outer);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int SetDataFormatFn(IntPtr self, IntPtr format);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int SetCooperativeLevelFn(IntPtr self, IntPtr window, uint flags);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int AcquireFn(IntPtr self);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate uint ReleaseComFn(IntPtr self);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int DllOpenFn();

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int DllCloseFn();

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int OpenByDirectInputFn(IntPtr device, out IntPtr wheel);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int SetForceModeFn(IntPtr wheel, int mode);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int CloseWheelFn(IntPtr wheel);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int SupportedFn(IntPtr wheel, out int value);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int SimpleOutIntFn(IntPtr wheel, out int value);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int GetDoubleFn(IntPtr wheel, out double value);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int SetDoubleFn(IntPtr wheel, double value);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int SetIntFn(IntPtr wheel, int value);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int GetRateBoundsFn(IntPtr wheel, out double low, out double high);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int SetTorqueKfFn(IntPtr wheel, double newtonMeters);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int SetTorqueTfFn(IntPtr wheel, IntPtr samples, int count, double sampleRate);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int SimpleFn(IntPtr wheel);

    [DllImport("dinput8.dll")]
    static extern int DirectInput8Create(IntPtr instance, uint version, ref Guid iid,
                                         out IntPtr directInput, IntPtr outer);

    [DllImport("dinput8.dll")]
    static extern IntPtr GetdfDIJoystick();

    [DllImport("kernel32.dll")]
    static extern IntPtr GetModuleHandleW(IntPtr name);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr LoadLibraryW(string path);

    [DllImport("kernel32.dll")]
    static extern IntPtr GetProcAddress(IntPtr module, string name);

    [DllImport("kernel32.dll")]
    static extern IntPtr GetConsoleWindow();

    [DllImport("user32.dll")]
    static extern IntPtr GetDesktopWindow();
}
