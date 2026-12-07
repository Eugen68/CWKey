// HF-Sun-SDR — decodificatore e keyer CW per SunSDR2 DX via TCI
// Copyright (C) 2026 IZ0JNY
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace HfSunSdr.Yaesu
{
    /// <summary>
    /// Protocollo CAT Yaesu delle radio recenti (FTDX10, FTDX101D/MP, FT-710): comandi ASCII di due lettere
    /// chiusi da «;», gli stessi in lettura (senza parametri) e in scrittura. Qui solo formati e conversioni,
    /// senza porta seriale, così si provano senza la radio.
    /// </summary>
    public static class YaesuCat
    {
        /// <summary>Lunghezza massima di un messaggio nella memoria del keyer (KM).</summary>
        public const int MaxKeyerText = 50;

        /// <summary>Frequenza del VFO A o B: «FA014025000;» (9 cifre in Hz).</summary>
        public static string SetFreq(char vfo, long hz) =>
            $"F{char.ToUpperInvariant(vfo)}{Math.Clamp(hz, 0, 999_999_999).ToString("D9", CultureInfo.InvariantCulture)};";

        /// <summary>Velocità del keyer interno, 4…60 WPM: «KS025;».</summary>
        public static string SetKeyerSpeed(int wpm) => $"KS{Math.Clamp(wpm, 4, 60).ToString("D3", CultureInfo.InvariantCulture)};";

        /// <summary>Modo del ricevitore principale: «MD03;».</summary>
        public static string SetMode(string mode, bool cwLower = false) => $"MD0{ModeChar(mode, cwLower)};";

        /// <summary>Codice del modo Yaesu (MD0x) dal modo in minuscolo come lo usa il programma (cw, usb, lsb…).</summary>
        public static char ModeChar(string mode, bool cwLower = false) => (mode ?? "").Trim().ToLowerInvariant() switch
        {
            "lsb" => '1',
            "usb" => '2',
            "cw" or "cwu" => cwLower ? '7' : '3',
            "cwl" or "cwr" => '7',
            "fm" => '4',
            "am" => '5',
            "rtty" or "rttyl" => '6',
            "rttyu" => '9',
            "digl" or "datal" => '8',
            "digu" or "datau" => 'C',
            "nfm" => 'B',
            "sam" or "amn" => 'D',
            "psk" => 'E',
            _ => '3',
        };

        /// <summary>Modo in minuscolo dal codice MD0x; <paramref name="lower"/> vero per CW-L.</summary>
        public static string ParseMode(char c, out bool lower)
        {
            lower = false;
            switch (char.ToUpperInvariant(c))
            {
                case '1': return "lsb";
                case '2': return "usb";
                case '3': return "cw";
                case '7': lower = true; return "cw";
                case '4': return "fm";
                case '5': return "am";
                case '6': lower = true; return "rtty";
                case '9': return "rtty";
                case '8': lower = true; return "digl";
                case 'C': return "digu";
                case 'A': return "digfm";
                case 'B': return "nfm";
                case 'D': return "amn";
                case 'E': return "psk";
                case 'F': return "digfmn";
                default: return "";
            }
        }

        /// <summary>Pitch CW dal parametro di KP (00…75, passi di 10 Hz da 300 Hz).</summary>
        public static int PitchFromKp(int n) => 300 + 10 * Math.Clamp(n, 0, 75);

        /// <summary>Nome della radio dalla risposta a «ID;».</summary>
        public static string Model(string id) => (id ?? "").Trim() switch
        {
            "0761" => "FTDX10",
            "0681" => "FTDX101D",
            "0682" => "FTDX101MP",
            "0800" => "FT-710",
            "0670" => "FT-991A",
            "0650" => "FT-891",
            "" => "",
            var x => "Yaesu ID " + x,
        };

        /// <summary>
        /// Parametro di KY per far partire la memoria di testo 1–5 scritta con KM: sul FTDX10 «6»…«A»
        /// (KY1…KY5 sono le memorie MESSAGE registrate col tasto e rispondono «?;» se sono di testo; provato sulla radio).
        /// </summary>
        public static char TextMemoryPlay(int memory) => "6789A"[Math.Clamp(memory, 1, 5) - 1];

        /// <summary>
        /// Testo per la memoria del keyer della radio: maiuscolo, una riga, solo i caratteri che il keyer conosce.
        /// AR e BT diventano «+» e «=»; le altre abbreviazioni unite partono come lettere.
        /// </summary>
        public static string KeyerText(string text)
        {
            string t = (text ?? "").ToUpperInvariant().Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
            t = t.Replace("|AR|", "+").Replace("|BT|", "=").Replace("<AR>", "+").Replace("<BT>", "=");
            var sb = new StringBuilder(t.Length);
            foreach (char c in t)
            {
                if (c == ' ') { if (sb.Length > 0 && sb[^1] != ' ') sb.Append(' '); }
                else if (Morse.MorseCode.Encode.ContainsKey(c) && c != ';' && c != '}') sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>Divide il testo in pezzi di al massimo <paramref name="max"/> caratteri, tagliando sugli spazi quando si può.</summary>
        public static List<string> SplitMessage(string text, int max = MaxKeyerText)
        {
            var list = new List<string>();
            string t = text ?? "";
            while (t.Length > max)
            {
                int cut = t.LastIndexOf(' ', max - 1);
                if (cut <= 0) cut = max;
                else cut++;  // lo spazio resta in fondo al pezzo
                list.Add(t.Substring(0, cut));
                t = t.Substring(cut);
            }
            if (t.Trim().Length > 0) list.Add(t);
            return list;
        }

        /// <summary>
        /// Divide i byte in arrivo nelle risposte chiuse da «;». Restituisce le risposte complete (senza «;»)
        /// e lascia nel buffer l'eventuale pezzo non finito.
        /// </summary>
        public static List<string> Split(StringBuilder buffer, string incoming)
        {
            buffer.Append(incoming);
            var list = new List<string>();
            int start = 0;
            for (int i = 0; i < buffer.Length; i++)
            {
                if (buffer[i] != ';') continue;
                string r = buffer.ToString(start, i - start).Trim('\r', '\n', ' ', '\0');
                if (r.Length > 0) list.Add(r);
                start = i + 1;
            }
            buffer.Remove(0, start);
            if (buffer.Length > 256) buffer.Clear();   // rumore sulla linea
            return list;
        }
    }
}
