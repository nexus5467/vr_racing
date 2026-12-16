using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using AOT;

namespace VRRacing
{
    /// <summary>
    /// Bridge to Logitech's TrueForce SDK. The SDK does not enumerate devices itself: it
    /// adopts a DirectInput 8 device created by the caller, so this class creates that
    /// device first and hands it over.
    /// </summary>
    public static class TrueForceNative
    {
        const uint DirectInputVersion = 0x0800;
        const uint Di8DevClassGameCtrl = 4;
        const uint DiedflAttachedOnly = 1;
        const uint DisclNonExclusive = 0x02;
        const uint DisclBackground = 0x08;
        const int TrueForceMode = 1;

        static readonly Guid IidDirectInput8W = new Guid("BF798031-483A-4DA2-AA99-5D64ED369700");
        static readonly EnumCallback EnumDeviceCallback = EnumDevice;

        static Guid foundGuid;
        static string foundProductName;
        static bool foundDevice;

        /// <summary>An open wheel handle. Closing it also releases the DirectInput device.</summary>
        public sealed class Session
        {
            internal IntPtr wheel;
            internal IntPtr device;
            internal IntPtr directInput;
            internal Sdk sdk;

            public string ProductName;
            public string DllDirectory;

            bool closed;
            float[] pinnedSamples;
            GCHandle pinnedHandle;
            bool isPinned;

            internal Session()
            {
            }

            public void Close()
            {
                if (closed)
                    return;
                closed = true;

                if (isPinned)
                {
                    pinnedHandle.Free();
                    isPinned = false;
                    pinnedSamples = null;
                }

                if (wheel != IntPtr.Zero)
                {
                    if (sdk != null)
                    {
                        sdk.ClearTf(wheel);
                        sdk.ClearKf(wheel);
                        sdk.CloseWheel(wheel);
                    }

                    wheel = IntPtr.Zero;
                }

                sdk?.Unload();
                sdk = null;

                ReleaseCom(device);
                device = IntPtr.Zero;
                ReleaseCom(directInput);
                directInput = IntPtr.Zero;
            }

            public int SetKinestheticTorque(double newtonMeters)
            {
                return sdk == null ? -1 : sdk.SetTorqueKf(wheel, newtonMeters);
            }

            public int SetOperatingRange(double degrees)
            {
                return sdk == null ? -1 : sdk.SetOperatingRange(wheel, degrees);
            }

            public bool TryGetOperatingRange(out double degrees)
            {
                degrees = 0;
                return sdk != null && sdk.GetOperatingRangeDegrees(wheel, out degrees) >= 0;
            }

            public int PushTexture(float[] samples, int count, double sampleRate)
            {
                if (sdk == null || samples == null || count <= 0)
                    return 0;

                if (!isPinned || !ReferenceEquals(pinnedSamples, samples))
                {
                    if (isPinned)
                        pinnedHandle.Free();

                    pinnedSamples = samples;
                    pinnedHandle = GCHandle.Alloc(samples, GCHandleType.Pinned);
                    isPinned = true;
                }

                return sdk.SetTorqueTf(wheel, pinnedHandle.AddrOfPinnedObject(), count, sampleRate);
            }


            public string Describe()
            {
                int supported = 0;
                double gainTf = 0, gainKf = 0, peak = 0, continuous = 0, low = 0, high = 0, range = 0;

                bool hasSupported = sdk.Supported(wheel, out supported) >= 0;
                int available = sdk.Available(wheel);
                bool hasAvailable = available >= 0;
                bool hasGainTf = sdk.GetGainTf(wheel, out gainTf) >= 0;
                bool hasGainKf = sdk.GetGainKf(wheel, out gainKf) >= 0;
                bool hasPeak = sdk.GetMaxPeakTorqueKf(wheel, out peak) >= 0;
                bool hasContinuous = sdk.GetMaxContinuousTorqueKf(wheel, out continuous) >= 0;
                bool hasRate = sdk.GetTorqueRateBounds(wheel, out low, out high) >= 0;
                bool hasRange = sdk.GetOperatingRangeDegrees(wheel, out range) >= 0;

                return $"{ProductName} | sdk={DllDirectory} | mode={TrueForceMode}" +
                       $" | supported={Value(hasSupported, supported)}" +
                       $" available={Value(hasAvailable, available)}" +
                       $" | gains TF={Value(hasGainTf, gainTf)} KF={Value(hasGainKf, gainKf)}" +
                       $" | torque peak={Value(hasPeak, peak)}Nm continuous={Value(hasContinuous, continuous)}Nm" +
                       $" | TF rate {Value(hasRate, low)}..{Value(hasRate, high)}Hz" +
                       $" | operating range={Value(hasRange, range)}deg";
            }

            public string DescribeMotion()
            {
                double angle = 0, velocity = 0, range = 0;
                bool hasAngle = sdk.GetAngleDegrees(wheel, out angle) >= 0;
                bool hasVelocity = sdk.GetAngularVelocityDegrees(wheel, out velocity) >= 0;
                bool hasRange = sdk.GetOperatingRangeDegrees(wheel, out range) >= 0;
                return $"angle={Value(hasAngle, angle)}deg rate={Value(hasVelocity, velocity)}deg/s" +
                       $" range={Value(hasRange, range)}";
            }
        }

        public static bool TryOpen(double operatingRangeDegrees, out Session session, out string message)
        {
            session = null;

            if (!Sdk.TryLoad(out Sdk sdk, out message))
                return false;

            if (sdk.DllOpen() == 0)
            {
                message = $"{sdk.SdkDirectory}: dllOpen() returned 0";
                sdk.Unload();
                return false;
            }

            sdk.Opened = true;

            IntPtr hwnd = Process.GetCurrentProcess().MainWindowHandle;
            int hr = CreateDirectInputDevice(hwnd, out IntPtr device, out IntPtr directInput, out string deviceError);
            if (hr < 0)
            {
                message = deviceError;
                sdk.Unload();
                return false;
            }

            hr = sdk.OpenByDirectInput(device, out IntPtr wheel);
            if (hr < 0 || wheel == IntPtr.Zero)
            {
                message = $"logiWheelOpenByDirectInputW failed (hr=0x{hr:X8})";
                ReleaseCom(device);
                ReleaseCom(directInput);
                sdk.Unload();
                return false;
            }

            hr = sdk.SetForceMode(wheel, TrueForceMode);
            if (hr < 0)
            {
                message = $"logiWheelSetForceMode(1) failed (hr=0x{hr:X8})";
                sdk.CloseWheel(wheel);
                ReleaseCom(device);
                ReleaseCom(directInput);
                sdk.Unload();
                return false;
            }

            session = new Session
            {
                wheel = wheel,
                device = device,
                directInput = directInput,
                sdk = sdk,
                ProductName = foundProductName,
                DllDirectory = sdk.SdkDirectory
            };

            // Entering TrueForce mode resets the wheel to its widest range, so the game has to
            // restore the configured lock afterwards or the axis would span 900 degrees.
            int rangeHr = session.SetOperatingRange(operatingRangeDegrees);
            string rangeNote = rangeHr < 0 ? $" | range set failed (hr=0x{rangeHr:X8})" : string.Empty;

            message = session.Describe() + rangeNote;
            return true;
        }

        static int CreateDirectInputDevice(IntPtr hwnd, out IntPtr device, out IntPtr directInput, out string error)
        {
            device = IntPtr.Zero;
            directInput = IntPtr.Zero;
            error = null;

            IntPtr module = GetModuleHandleW(IntPtr.Zero);
            Guid iid = IidDirectInput8W;
            int hr = DirectInput8Create(module, DirectInputVersion, ref iid, out directInput, IntPtr.Zero);
            if (hr < 0)
            {
                error = $"DirectInput8Create failed (hr=0x{hr:X8})";
                return hr;
            }

            foundDevice = false;
            hr = VTable<EnumDevicesFn>(directInput, 4)(directInput, Di8DevClassGameCtrl,
                                                      EnumDeviceCallback, IntPtr.Zero, DiedflAttachedOnly);
            if (hr < 0)
            {
                error = $"EnumDevices failed (hr=0x{hr:X8})";
                ReleaseCom(directInput);
                directInput = IntPtr.Zero;
                return hr;
            }

            if (!foundDevice)
            {
                error = "no DirectInput device with 'G923' in its product name";
                ReleaseCom(directInput);
                directInput = IntPtr.Zero;
                return -1;
            }

            Guid guid = foundGuid;
            hr = VTable<CreateDeviceFn>(directInput, 3)(directInput, ref guid, out device, IntPtr.Zero);
            if (hr < 0)
            {
                error = $"CreateDevice failed (hr=0x{hr:X8})";
                ReleaseCom(directInput);
                directInput = IntPtr.Zero;
                return hr;
            }

            int formatHr = VTable<SetDataFormatFn>(device, 11)(device, GetdfDIJoystick());
            if (formatHr < 0)
            {
                error = $"SetDataFormat failed (hr=0x{formatHr:X8})";
                ReleaseAll(ref device, ref directInput);
                return formatHr;
            }

            int levelHr = VTable<SetCooperativeLevelFn>(device, 13)(device, hwnd, DisclNonExclusive | DisclBackground);
            if (levelHr < 0)
            {
                error = $"SetCooperativeLevel failed (hr=0x{levelHr:X8})";
                ReleaseAll(ref device, ref directInput);
                return levelHr;
            }

            int acquireHr = VTable<AcquireFn>(device, 7)(device);
            if (acquireHr < 0)
            {
                error = $"Acquire failed (hr=0x{acquireHr:X8})";
                ReleaseAll(ref device, ref directInput);
                return acquireHr;
            }

            return acquireHr;
        }

        static void ReleaseAll(ref IntPtr device, ref IntPtr directInput)
        {
            ReleaseCom(device);
            device = IntPtr.Zero;
            ReleaseCom(directInput);
            directInput = IntPtr.Zero;
        }

        [MonoPInvokeCallback(typeof(EnumCallback))]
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

        static T VTable<T>(IntPtr instance, int index) where T : Delegate
        {
            IntPtr vtable = Marshal.ReadIntPtr(instance);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(vtable, index * IntPtr.Size), typeof(T));
        }

        static void ReleaseCom(IntPtr instance)
        {
            if (instance == IntPtr.Zero)
                return;
            VTable<ReleaseComFn>(instance, 2)(instance);
        }

        static string Value(bool valid, double value) => valid ? value.ToString("0.###") : "?";

        internal sealed class Sdk
        {
            public string SdkDirectory;
            public bool Opened;

            IntPtr module;

            internal DllOpenFn DllOpen;
            internal OpenByDirectInputFn OpenByDirectInput;
            internal SetForceModeFn SetForceMode;
            internal CloseWheelFn CloseWheel;
            internal SupportedFn Supported;
            internal SimpleFn Available;
            internal GetDoubleFn GetGainTf;
            internal GetDoubleFn GetGainKf;
            internal GetDoubleFn GetMaxPeakTorqueKf;
            internal GetDoubleFn GetMaxContinuousTorqueKf;
            internal GetDoubleFn GetAngleDegrees;
            internal GetDoubleFn GetAngularVelocityDegrees;
            internal GetDoubleFn GetOperatingRangeDegrees;
            internal SetDoubleFn SetOperatingRange;
            internal GetRateBoundsFn GetTorqueRateBounds;
            internal SetTorqueKfFn SetTorqueKf;
            internal SetTorqueTfFn SetTorqueTf;
            internal SimpleFn ClearKf;
            internal SimpleFn ClearTf;

            DllCloseFn dllClose;

            public static bool TryLoad(out Sdk sdk, out string error)
            {
                sdk = null;
                error = null;

                string path = FindDll();
                if (path == null)
                {
                    error = "trueforce_sdk_x64.dll not found under Program Files\\Logi\\Trueforce";
                    return false;
                }

                IntPtr module = LoadLibraryW(path);
                if (module == IntPtr.Zero)
                {
                    error = $"LoadLibraryW failed (win32 {Marshal.GetLastWin32Error()}) for {path}";
                    return false;
                }

                sdk = new Sdk
                {
                    SdkDirectory = Path.GetFileName(Path.GetDirectoryName(path)),
                    module = module,
                    DllOpen = Bind<DllOpenFn>(module, "dllOpen"),
                    dllClose = Bind<DllCloseFn>(module, "dllClose"),
                    OpenByDirectInput = Bind<OpenByDirectInputFn>(module, "logiWheelOpenByDirectInputW"),
                    SetForceMode = Bind<SetForceModeFn>(module, "logiWheelSetForceMode"),
                    CloseWheel = Bind<CloseWheelFn>(module, "logiWheelClose"),
                    Supported = Bind<SupportedFn>(module, "logiTrueForceSupported"),
                    Available = Bind<SimpleFn>(module, "logiTrueForceAvailable"),
                    GetGainTf = Bind<GetDoubleFn>(module, "logiTrueForceGetGainTF"),
                    GetGainKf = Bind<GetDoubleFn>(module, "logiTrueForceGetGainKF"),
                    GetMaxPeakTorqueKf = Bind<GetDoubleFn>(module, "logiTrueForceGetMaxPeakTorqueKF"),
                    GetMaxContinuousTorqueKf = Bind<GetDoubleFn>(module, "logiTrueForceGetMaxContinuousTorqueKF"),
                    GetAngleDegrees = Bind<GetDoubleFn>(module, "logiTrueForceGetAngleDegrees"),
                    GetAngularVelocityDegrees = Bind<GetDoubleFn>(module, "logiTrueForceGetAngularVelocityDegrees"),
                    GetOperatingRangeDegrees = Bind<GetDoubleFn>(module, "logiWheelGetOperatingRangeDegrees"),
                    SetOperatingRange = Bind<SetDoubleFn>(module, "logiWheelSetOperatingRangeDegrees"),
                    GetTorqueRateBounds = Bind<GetRateBoundsFn>(module, "logiTrueForceGetTorqueTFRateBounds"),
                    SetTorqueKf = Bind<SetTorqueKfFn>(module, "logiTrueForceSetTorqueKF"),
                    SetTorqueTf = Bind<SetTorqueTfFn>(module, "logiTrueForceSetTorqueTFfloat"),
                    ClearKf = Bind<SimpleFn>(module, "logiTrueForceClearKF"),
                    ClearTf = Bind<SimpleFn>(module, "logiTrueForceClearTF")
                };

                if (sdk.DllOpen == null || sdk.dllClose == null || sdk.OpenByDirectInput == null ||
                    sdk.SetForceMode == null || sdk.CloseWheel == null || sdk.Supported == null ||
                    sdk.Available == null || sdk.GetGainTf == null || sdk.GetGainKf == null ||
                    sdk.GetMaxPeakTorqueKf == null || sdk.GetMaxContinuousTorqueKf == null ||
                    sdk.GetAngleDegrees == null || sdk.GetAngularVelocityDegrees == null ||
                    sdk.GetOperatingRangeDegrees == null || sdk.SetOperatingRange == null ||
                    sdk.GetTorqueRateBounds == null ||
                    sdk.SetTorqueKf == null || sdk.SetTorqueTf == null ||
                    sdk.ClearKf == null || sdk.ClearTf == null)
                {
                    error = $"{path} is missing expected TrueForce exports";
                    sdk.Unload();
                    sdk = null;
                    return false;
                }

                return true;
            }

            public void Unload()
            {
                if (module == IntPtr.Zero)
                    return;
                if (Opened)
                    dllClose?.Invoke();
                FreeLibrary(module);
                module = IntPtr.Zero;
                Opened = false;
            }

            static string FindDll()
            {
                string root = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Logi", "Trueforce");
                if (!Directory.Exists(root))
                    return null;

                string bestPath = null;
                Version bestVersion = null;

                foreach (string directory in Directory.GetDirectories(root))
                {
                    string candidate = Path.Combine(directory, "trueforce_sdk_x64.dll");
                    if (!File.Exists(candidate))
                        continue;

                    string name = Path.GetFileName(directory).Replace('_', '.');
                    if (!Version.TryParse(name, out Version version))
                        continue;

                    if (bestVersion == null || version > bestVersion)
                    {
                        bestVersion = version;
                        bestPath = candidate;
                    }
                }

                return bestPath;
            }

            static T Bind<T>(IntPtr module, string export) where T : Delegate
            {
                IntPtr address = GetProcAddress(module, export);
                return address == IntPtr.Zero
                    ? null
                    : (T)(object)Marshal.GetDelegateForFunctionPointer(address, typeof(T));
            }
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
        internal delegate int EnumCallback(IntPtr instance, IntPtr context);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate int EnumDevicesFn(IntPtr self, uint deviceType, EnumCallback callback, IntPtr context, uint flags);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate int CreateDeviceFn(IntPtr self, ref Guid instanceGuid, out IntPtr device, IntPtr outer);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate int SetDataFormatFn(IntPtr self, IntPtr format);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate int SetCooperativeLevelFn(IntPtr self, IntPtr window, uint flags);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate int AcquireFn(IntPtr self);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate uint ReleaseComFn(IntPtr self);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate int DllOpenFn();

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate int DllCloseFn();

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate int OpenByDirectInputFn(IntPtr device, out IntPtr wheel);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate int SetForceModeFn(IntPtr wheel, int mode);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate int CloseWheelFn(IntPtr wheel);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate int SupportedFn(IntPtr wheel, out int value);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate int GetDoubleFn(IntPtr wheel, out double value);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate int SetDoubleFn(IntPtr wheel, double value);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate int GetRateBoundsFn(IntPtr wheel, out double low, out double high);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate int SetTorqueKfFn(IntPtr wheel, double newtonMeters);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate int SetTorqueTfFn(IntPtr wheel, IntPtr samples, int count, double sampleRate);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate int SimpleFn(IntPtr wheel);

        [DllImport("dinput8.dll")]
        static extern int DirectInput8Create(IntPtr instance, uint version, ref Guid iid,
                                             out IntPtr directInput, IntPtr outer);

        [DllImport("dinput8.dll")]
        static extern IntPtr GetdfDIJoystick();

        [DllImport("kernel32.dll")]
        static extern IntPtr GetModuleHandleW(IntPtr name);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr LoadLibraryW(string path);

        [DllImport("kernel32.dll")]
        static extern bool FreeLibrary(IntPtr module);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        static extern IntPtr GetProcAddress(IntPtr module, string name);
    }
}
