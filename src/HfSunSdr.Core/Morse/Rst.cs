// HF-Sun-SDR — decodificatore CW per SunSDR (TCI)
// Rapporti RST in CW, come si sentono in aria: 599, 579, 449, 5NN, 57N, TU5NN…

using System;

namespace HfSunSdr.Morse
{
    /// <summary>
    /// Riconosce un rapporto RST in una parola decodificata. R = leggibilità (3–5), S = forza (1–9),
    /// T = tono (7–9). In CW il 9 si manda spesso tagliato come N (5NN, 57N). R 1–2 e T sotto 7 non si
    /// usano quasi mai e assomigliano ai numeri progressivi dei contest (001, 123): non si prendono.
    /// </summary>
    public static class Rst
    {
        public static bool IsReport(string word)
        {
            if (string.IsNullOrEmpty(word)) return false;
            string w = word.Trim().ToUpperInvariant();
            // «TU5NN», «UR599», «RST579»: il rapporto attaccato alla parola davanti
            foreach (var pre in new[] { "RST", "TU", "UR" })
                if (w.Length > pre.Length + 2 && w.StartsWith(pre, StringComparison.Ordinal)) { w = w[pre.Length..]; break; }
            // forme dei pile-up: 5NNN, 5995
            if (w is "5NNN" or "5995") return true;
            if (w.Length != 3) return false;
            char r = w[0], s = w[1], t = w[2];
            bool okR = r is >= '3' and <= '5';
            bool okS = s is >= '1' and <= '9' || s == 'N';
            bool okT = t is >= '7' and <= '9' || t == 'N';
            return okR && okS && okT;
        }

        /// <summary>Il testo contiene un rapporto RST fra le parole (separate da spazi).</summary>
        public static bool HasReport(string text)
        {
            foreach (var w in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                if (IsReport(w)) return true;
            return false;
        }
    }
}
