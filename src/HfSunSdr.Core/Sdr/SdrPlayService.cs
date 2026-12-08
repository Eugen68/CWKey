// HF-Sun-SDR — decodificatore CW per SunSDR (TCI)
// Il servizio di Windows «SDRplay API Service»: senza di lui nessun programma vede l'RSP.

using System;
using System.Diagnostics;
using System.Threading;

namespace HfSunSdr.Sdr
{
    /// <summary>
    /// Controlla e avvia il servizio della SDRplay API con «sc.exe» (niente pacchetti in più). Il servizio a volte
    /// cade (errore interno della API) e Windows, dopo qualche tentativo, lo lascia fermo: si riavvia da qui.
    /// </summary>
    public static class SdrPlayService
    {
        public const string Name = "SDRplayAPIService";

        /// <summary>Vero se il servizio esiste ed è fermo; falso se gira, se non c'è o se non si sa.</summary>
        public static bool IsStopped() => Query() is string s && s.Contains("STOPPED", StringComparison.Ordinal);

        /// <summary>Vero se il servizio gira.</summary>
        public static bool IsRunning() => Query() is string s && s.Contains("RUNNING", StringComparison.Ordinal);

        /// <summary>Avvia il servizio e aspetta fino a <paramref name="waitMs"/> che giri. Vero se gira.</summary>
        public static bool TryStart(int waitMs = 6000)
        {
            if (!OperatingSystem.IsWindows()) return false;
            Run("start " + Name);
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < waitMs)
            {
                if (IsRunning()) { Thread.Sleep(1000); return true; }   // un secondo per farlo trovare i ricevitori
                Thread.Sleep(300);
            }
            return IsRunning();
        }

        private static string? Query() => OperatingSystem.IsWindows() ? Run("query " + Name) : null;

        private static string? Run(string args)
        {
            try
            {
                using var p = Process.Start(new ProcessStartInfo("sc.exe", args)
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                });
                if (p == null) return null;
                string o = p.StandardOutput.ReadToEnd();
                p.WaitForExit(5000);
                return o;
            }
            catch { return null; }
        }
    }
}
