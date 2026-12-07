// HF-Sun-SDR — decodificatore e keyer CW per SunSDR2 DX via TCI
// Copyright (C) 2026 IZ0JNY
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace HfSunSdr.Yaesu
{
    /// <summary>Una porta seriale con il nome che le dà il sistema (per esempio «Silicon Labs Dual CP2105 … Enhanced COM Port»).</summary>
    public sealed record ComPortInfo(string Port, string Description)
    {
        /// <summary>Porta CAT del FTDX10 (prima interfaccia del CP2105).</summary>
        public bool IsEnhanced => Description.Contains("Enhanced", StringComparison.OrdinalIgnoreCase);
        /// <summary>Porta di manipolazione del FTDX10 (seconda interfaccia del CP2105).</summary>
        public bool IsStandard => Description.Contains("Standard", StringComparison.OrdinalIgnoreCase);
        public string Label => Description.Length == 0 ? Port : $"{Port} – {Description}";
        public override string ToString() => Label;
    }

    /// <summary>Porte seriali del PC con il loro nome: Windows da WMI, Linux da /dev/serial/by-id.</summary>
    public static class ComPorts
    {
        public static List<ComPortInfo> List()
        {
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (OperatingSystem.IsWindows()) FromWmi(names);
                else if (OperatingSystem.IsLinux()) FromById(names);
            }
            catch { }
            var list = new List<ComPortInfo>();
            foreach (var p in SerialCatLink.Ports())
                list.Add(new ComPortInfo(p, names.TryGetValue(p, out var d) ? d : ""));
            return list;
        }

        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        private static void FromWmi(Dictionary<string, string> names)
        {
            using var q = new System.Management.ManagementObjectSearcher("SELECT Name FROM Win32_PnPEntity WHERE Name LIKE '%(COM%'");
            foreach (var o in q.Get())
            {
                string? n = o["Name"] as string;
                if (n == null) continue;
                var m = Regex.Match(n, @"^(.*?)\s*\((COM\d+)\)\s*$");
                if (m.Success) names[m.Groups[2].Value] = m.Groups[1].Value.Trim();
            }
        }

        /// <summary>
        /// Linux: i collegamenti in /dev/serial/by-id hanno il nome del dispositivo e l'interfaccia (if00, if01).
        /// Sul CP2105 l'interfaccia 0 è la Enhanced e la 1 la Standard, come i nomi dati dal driver di Windows.
        /// </summary>
        public static void FromById(Dictionary<string, string> names, string dir = "/dev/serial/by-id")
        {
            if (!Directory.Exists(dir)) return;
            foreach (var link in Directory.GetFiles(dir))
            {
                string target;
                try { target = Path.GetFullPath(Path.Combine(dir, new FileInfo(link).LinkTarget ?? "")); }
                catch { continue; }
                names[target] = Describe(Path.GetFileName(link));
            }
        }

        /// <summary>Nome leggibile da un nome di /dev/serial/by-id, per esempio «usb-Silicon_Labs_CP2105_…-if01-port0».</summary>
        public static string Describe(string byId)
        {
            // il numero di serie in fondo (lettere e cifre, almeno una cifra) non serve
            var m = Regex.Match(byId, @"^usb-(.*?)(?:_(?=[0-9A-Za-z]*\d)[0-9A-Za-z]{6,})?-if(\d+)(?:-port\d+)?$");
            if (!m.Success) return byId;
            string dev = m.Groups[1].Value.Replace('_', ' ');
            int itf = int.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
            if (dev.Contains("CP2105", StringComparison.OrdinalIgnoreCase))
                return $"{dev} {(itf == 0 ? "Enhanced COM Port" : "Standard COM Port")}";
            return $"{dev} (if{itf:00})";
        }
    }
}
