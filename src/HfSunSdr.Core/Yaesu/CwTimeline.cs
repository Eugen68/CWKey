// HF-Sun-SDR — decodificatore e keyer CW per SunSDR2 DX via TCI
// Copyright (C) 2026 IZ0JNY
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;

namespace HfSunSdr.Yaesu
{
    /// <summary>Un pezzo della manipolazione: tasto giù o su per un certo numero di punti; <see cref="Echo"/> alla fine di un carattere.</summary>
    public readonly record struct CwStep(bool Down, int Units, string? Echo);

    /// <summary>
    /// Testo → sequenza di tasto giù/su in punti (PARIS: punto 1, linea 3, pausa tra elementi 1, tra caratteri 3,
    /// tra parole 7). Serve al keyer sulla linea DTR/RTS e a stimare quando il keyer della radio ha mandato ogni carattere.
    /// </summary>
    public static class CwTimeline
    {
        /// <summary>Durata di un punto in ms.</summary>
        public static double UnitMs(int wpm) => 1200.0 / Math.Clamp(wpm, 4, 99);

        public static List<CwStep> Build(string text)
        {
            var steps = new List<CwStep>();
            string t = (text ?? "").ToUpperInvariant();
            bool any = false;
            for (int i = 0; i < t.Length; i++)
            {
                char c = t[i];
                if (c == ' ')
                {
                    // 7 punti tra le parole: 3 già messi dopo il carattere, ne mancano 4
                    if (any) steps.Add(new CwStep(false, 4, " "));
                    any = false;
                    continue;
                }
                string? code = null, echo = null;
                if (c is '|' or '<')
                {
                    int end = t.IndexOf(c == '|' ? '|' : '>', i + 1);
                    if (end > i && Morse.MorseCode.Prosigns.TryGetValue(t.Substring(i + 1, end - i - 1), out var ps))
                    {
                        code = ps; echo = t.Substring(i + 1, end - i - 1); i = end;
                    }
                }
                if (code == null)
                {
                    if (!Morse.MorseCode.Encode.TryGetValue(c, out code)) continue;
                    echo = c switch { '+' => "AR", '=' => "BT", _ => c.ToString() };
                }
                for (int k = 0; k < code.Length; k++)
                {
                    steps.Add(new CwStep(true, code[k] == '-' ? 3 : 1, null));
                    steps.Add(new CwStep(false, k == code.Length - 1 ? 3 : 1, k == code.Length - 1 ? echo : null));
                }
                any = true;
            }
            return steps;
        }

        /// <summary>Durata totale in ms alla velocità data.</summary>
        public static double DurationMs(string text, int wpm)
        {
            int units = 0;
            foreach (var s in Build(text)) units += s.Units;
            return units * UnitMs(wpm);
        }
    }
}
