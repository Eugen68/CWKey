// HF-Sun-SDR — decodificatore e keyer CW per SunSDR2 DX via TCI
// Copyright (C) 2026 IZ0JNY
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace HfSunSdr.Sdr
{
    /// <summary>
    /// Collegamento con la SDRplay API 3.x (sdrplay_api.dll / libsdrplay_api.so), installata con SDRuno o a parte.
    /// La libreria non è nel programma: si carica solo se c'è. Le strutture della API sono lette e scritte a
    /// distanze fisse dall'inizio (stesse per 3.07…3.15, x64); <see cref="Describe"/> mostra i valori letti per
    /// controllarle sul ricevitore vero.
    /// </summary>
    internal static unsafe class SdrPlayApi
    {
        private const string Lib = "sdrplay_api";

        static SdrPlayApi()
        {
            // su Windows la API non è nel PATH: si cerca nella sua cartella
            NativeLibrary.SetDllImportResolver(typeof(SdrPlayApi).Assembly, Resolve);
        }

        private static IntPtr Resolve(string name, Assembly asm, DllImportSearchPath? path)
        {
            if (name != Lib) return IntPtr.Zero;
            foreach (var p in Candidates())
                if (NativeLibrary.TryLoad(p, out var h)) return h;
            return IntPtr.Zero;
        }

        private static string[] Candidates()
        {
            if (OperatingSystem.IsWindows())
            {
                string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                return new[] { "sdrplay_api.dll", Path.Combine(pf, "SDRplay", "API", "x64", "sdrplay_api.dll"), Path.Combine(pf, "SDRplay", "API", "sdrplay_api.dll") };
            }
            if (OperatingSystem.IsMacOS())
                return new[] { "libsdrplay_api.dylib", "/usr/local/lib/libsdrplay_api.dylib", "/usr/local/lib/libsdrplay_api.so.3" };
            return new[] { "libsdrplay_api.so.3", "libsdrplay_api.so", "/usr/local/lib/libsdrplay_api.so.3", "/usr/local/lib/libsdrplay_api.so" };
        }

        // ---------------------------------------------------------------- funzioni

        [DllImport(Lib)] public static extern int sdrplay_api_Open();
        [DllImport(Lib)] public static extern int sdrplay_api_Close();
        [DllImport(Lib)] public static extern int sdrplay_api_ApiVersion(out float apiVer);
        [DllImport(Lib)] public static extern int sdrplay_api_LockDeviceApi();
        [DllImport(Lib)] public static extern int sdrplay_api_UnlockDeviceApi();
        [DllImport(Lib)] public static extern int sdrplay_api_GetDevices(byte* devices, out uint numDevs, uint maxDevs);
        [DllImport(Lib)] public static extern int sdrplay_api_SelectDevice(byte* device);
        [DllImport(Lib)] public static extern int sdrplay_api_ReleaseDevice(byte* device);
        [DllImport(Lib)] public static extern IntPtr sdrplay_api_GetErrorString(int err);
        [DllImport(Lib)] public static extern int sdrplay_api_GetDeviceParams(IntPtr dev, out IntPtr deviceParams);
        [DllImport(Lib)] public static extern int sdrplay_api_Init(IntPtr dev, CallbackFns* callbacks, IntPtr context);
        [DllImport(Lib)] public static extern int sdrplay_api_Uninit(IntPtr dev);
        [DllImport(Lib)] public static extern int sdrplay_api_Update(IntPtr dev, int tuner, int reason, int reasonExt1);

        public static string Error(int err)
        {
            try { return Marshal.PtrToStringAnsi(sdrplay_api_GetErrorString(err)) ?? $"errore {err}"; }
            catch { return $"errore {err}"; }
        }

        public static void Check(int err, string what)
        {
            if (err != 0) throw new InvalidOperationException($"SDRplay {what}: {Error(err)}");
        }

        // ---------------------------------------------------------------- costanti

        /// <summary>Versione della API per cui sono scritte le strutture.</summary>
        public const float ApiVersion = 3.07f;
        public const int TunerA = 1;

        // hwVer
        public const int Rsp1 = 1, Rsp1a = 255, Rsp2 = 2, RspDuo = 3, RspDx = 4, Rsp1b = 6, RspDxR2 = 7;

        // sdrplay_api_ReasonForUpdateT
        public const int UpdateDevFs = 0x1, UpdateDevPpm = 0x2;
        public const int UpdateRsp1aRfNotch = 0x20, UpdateRsp1aDabNotch = 0x40;
        public const int UpdateTunerGr = 0x8000, UpdateTunerFrf = 0x20000, UpdateTunerBwType = 0x40000, UpdateTunerIfType = 0x80000;
        public const int UpdateCtrlDecimation = 0x800000, UpdateCtrlAgc = 0x1000000, UpdateCtrlOverloadMsgAck = 0x4000000;

        // sdrplay_api_EventT
        public const int EventGainChange = 0, EventPowerOverloadChange = 1, EventDeviceRemoved = 2;

        public const int BwType200k = 200;
        public const int IfZero = 0;
        public const int AgcDisable = 0, Agc50Hz = 2;

        // ---------------------------------------------------------------- strutture (x64)

        /// <summary>sdrplay_api_DeviceT: SerNo[64], hwVer, tuner, rspDuoMode, valid, rspDuoSampleFreq, dev.</summary>
        public const int DeviceSize = 96;
        public const int DevSerNo = 0, DevHwVer = 64, DevTuner = 68, DevRspDuoMode = 72, DevHandle = 88;

        /// <summary>sdrplay_api_DeviceParamsT: tre puntatori.</summary>
        public const int ParDevParams = 0, ParRxChannelA = 8;

        /// <summary>sdrplay_api_DevParamsT.</summary>
        public const int DpPpm = 0, DpFsHz = 8, DpRsp1aRfNotch = 44, DpRsp1aDabNotch = 45;

        /// <summary>sdrplay_api_RxChannelParamsT (tunerParams, ctrlParams, rsp1aTunerParams…).</summary>
        public const int RxBwType = 0, RxIfType = 4, RxLoMode = 8, RxGainGrdB = 12, RxGainLna = 16, RxGainMinGr = 20,
            RxRfHz = 40, RxDcEnable = 72, RxIqEnable = 73, RxDecEnable = 74, RxDecFactor = 75, RxDecWide = 76,
            RxAgcEnable = 80, RxAgcSetPoint = 84;

        [StructLayout(LayoutKind.Sequential)]
        public struct CallbackFns
        {
            public IntPtr StreamACbFn, StreamBCbFn, EventCbFn;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void StreamCallback(short* xi, short* xq, IntPtr parameters, uint numSamples, uint reset, IntPtr context);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void EventCallback(int eventId, int tuner, IntPtr parameters, IntPtr context);

        public static string Model(int hwVer) => hwVer switch
        {
            Rsp1 => "RSP1", Rsp1a => "RSP1A", Rsp1b => "RSP1B", Rsp2 => "RSP2", RspDuo => "RSPduo", RspDx => "RSPdx", RspDxR2 => "RSPdx-R2",
            _ => $"RSP (hw {hwVer})",
        };
    }
}
