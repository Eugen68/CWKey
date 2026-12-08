// HF-Sun-SDR — decodificatore CW per SunSDR (TCI)
// Il PC va in sospensione o si risveglia (Windows): per chiudere l'SDR prima che la sospensione lo faccia cadere.

using System;
using System.Runtime.InteropServices;

namespace HfSunSdr.Rig
{
    /// <summary>
    /// Avvisi di Windows prima della sospensione e dopo il risveglio, con PowerRegisterSuspendResumeNotification
    /// (powrprof.dll, nessun pacchetto in più e nessuna finestra). Windows aspetta che <see cref="Suspending"/>
    /// finisca prima di sospendere: lì si chiude l'SDR. Su Linux e macOS non fa niente.
    /// </summary>
    public static class PowerEvents
    {
        /// <summary>Il PC sta per andare in sospensione.</summary>
        public static event Action? Suspending;
        /// <summary>Il PC si è appena risvegliato.</summary>
        public static event Action? Resumed;

        private const int DEVICE_NOTIFY_CALLBACK = 2;
        private const int PBT_APMSUSPEND = 0x4, PBT_APMRESUMESUSPEND = 0x7, PBT_APMRESUMEAUTOMATIC = 0x12;

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate uint Callback(IntPtr context, uint type, IntPtr setting);

        [StructLayout(LayoutKind.Sequential)]
        private struct SubscribeParameters { public IntPtr Callback; public IntPtr Context; }

        [DllImport("powrprof.dll")]
        private static extern uint PowerRegisterSuspendResumeNotification(int flags, IntPtr recipient, out IntPtr handle);

        private static Callback? _cb;   // tenuto vivo: Windows lo chiama per tutta la vita del programma
        private static IntPtr _params, _handle;
        private static bool _started;
        private static long _lastResume;

        /// <summary>Comincia ad ascoltare (una volta sola). Falso se non si è potuto (non Windows o errore).</summary>
        public static bool Start()
        {
            if (_started) return _handle != IntPtr.Zero;
            _started = true;
            if (!OperatingSystem.IsWindows()) return false;
            try
            {
                _cb = OnPower;
                // i parametri in memoria non gestita, che non si sposta e resta finché il programma lavora
                _params = Marshal.AllocHGlobal(Marshal.SizeOf<SubscribeParameters>());
                Marshal.StructureToPtr(new SubscribeParameters { Callback = Marshal.GetFunctionPointerForDelegate(_cb), Context = IntPtr.Zero }, _params, false);
                uint r = PowerRegisterSuspendResumeNotification(DEVICE_NOTIFY_CALLBACK, _params, out _handle);
                return r == 0;
            }
            catch { return false; }
        }

        private static uint OnPower(IntPtr context, uint type, IntPtr setting)
        {
            try
            {
                if (type == PBT_APMSUSPEND) Suspending?.Invoke();
                else if (type is PBT_APMRESUMEAUTOMATIC or PBT_APMRESUMESUSPEND)
                {
                    // al risveglio arrivano tutti e due: uno solo basta
                    long now = Environment.TickCount64;
                    if (now - _lastResume > 5000) { _lastResume = now; Resumed?.Invoke(); }
                }
            }
            catch { }
            return 0;
        }
    }
}
