// CWKey — lista dei sostenitori aggiornabile senza ricompilare
// Copyright (C) 2026 IZ0JNY
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace HfSunSdr.Update
{
    /// <summary>
    /// Sostenitori: la lista si legge dal file donors.txt del repository (un nome per riga, righe con # ignorate).
    /// All'avvio CWKey lo scarica e ne tiene una copia nella cartella delle impostazioni; senza rete usa la copia,
    /// e alla prima volta senza copia la lista scritta nel programma.
    /// </summary>
    public static class Donors
    {
        public const string Url = "https://raw.githubusercontent.com/" + UpdateCheck.UpstreamRepo + "/HEAD/donors.txt";
        public static readonly string[] BuiltIn = { "Antonio I0NUM", "Claudio IK0ZIO", "Jabi EA2ARU", "Franco I1FQH" };

        private static string[]? _list;
        /// <summary>Lista attuale (copia salvata o lista interna).</summary>
        public static string[] List => _list ??= Parse(ReadCache()) ?? BuiltIn;

        /// <summary>La lista è cambiata dopo il download.</summary>
        public static event Action? Changed;

        private static string CachePath => Path.Combine(Settings.AppSettings.Folder, "donors.txt");

        private static string? ReadCache()
        {
            try { return File.Exists(CachePath) ? File.ReadAllText(CachePath) : null; } catch { return null; }
        }

        /// <summary>Righe valide del file; null se il file è vuoto o non sembra una lista.</summary>
        public static string[]? Parse(string? text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > 20000 || text.TrimStart().StartsWith("<")) return null;
            var r = new List<string>();
            foreach (var raw in text.Split('\n'))
            {
                string l = raw.Trim();
                if (l.Length == 0 || l.StartsWith("#")) continue;
                if (l.Length > 60) l = l[..60];
                r.Add(l);
                if (r.Count >= 300) break;
            }
            return r.Count == 0 ? null : r.ToArray();
        }

        /// <summary>Scarica donors.txt; se è valido lo salva e aggiorna la lista.</summary>
        public static async Task RefreshAsync(CancellationToken ct = default)
        {
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
                http.DefaultRequestHeaders.UserAgent.ParseAdd(Brand.Name);
                string text = await http.GetStringAsync(Url, ct).ConfigureAwait(false);
                var list = Parse(text);
                if (list == null) return;
                try { File.WriteAllText(CachePath, text); } catch { }
                bool same = _list != null && string.Join("\n", _list) == string.Join("\n", list);
                _list = list;
                if (!same) Changed?.Invoke();
            }
            catch { }
        }
    }
}
