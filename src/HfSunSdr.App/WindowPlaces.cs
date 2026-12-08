// HF-Sun-SDR — decodificatore CW per SunSDR (TCI)
// Posizione e dimensioni di ogni finestra, salvate appena cambiano (windows.json accanto a settings.json).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using HfSunSdr.Settings;

namespace HfSunSdr.App
{
    /// <summary>
    /// Ricorda dove l'operatore ha messo ogni finestra e quanto l'ha fatta grande. Il file è separato da
    /// settings.json, così «Annulla» nelle impostazioni non butta via la posizione della finestra.
    /// </summary>
    public static class WindowPlaces
    {
        /// <summary>X e Y in pixel dello schermo (come Window.Position), larghezza e altezza in unità di Avalonia.</summary>
        public sealed class Place
        {
            public int X { get; set; }
            public int Y { get; set; }
            public double W { get; set; }
            public double H { get; set; }
        }

        private static Dictionary<string, Place>? _all;
        private static string _allPath = "";   // il file da cui viene _all (cambia quando si sceglie la sessione)
        private static DispatcherTimer? _saveTimer;

        private static string FilePath => Path.Combine(Path.GetDirectoryName(AppSettings.SettingsFile) ?? AppSettings.Folder, "windows.json");

        private static Dictionary<string, Place> All
        {
            get
            {
                string path = FilePath;
                if (_all != null && path == _allPath) return _all;
                if (_all != null) SaveNow();
                _all = null; _allPath = path;
                try
                {
                    if (File.Exists(path))
                        _all = JsonSerializer.Deserialize<Dictionary<string, Place>>(File.ReadAllText(path));
                }
                catch { }
                return _all ??= new Dictionary<string, Place>();
            }
        }

        /// <summary>Posizione salvata della finestra (null se non c'è ancora).</summary>
        public static Place? Get(string key) => All.TryGetValue(key, out var p) ? p : null;

        /// <summary>
        /// Rimette la finestra dove era e da qui in avanti salva ogni spostamento o ridimensionamento.
        /// Vero se è stata ripresa anche l'altezza (la finestra non deve più crescere da sola).
        /// </summary>
        public static bool Remember(Window w, string key)
        {
            bool sizeRestored = false;
            // -32000: Windows mette lì le finestre ridotte a icona; un posto così non si riprende
            if (Get(key) is { } p && !Minimized(p.X, p.Y))
            {
                if (p.W >= 200) w.Width = p.W;
                if (p.H >= 150 && w.SizeToContent == SizeToContent.Manual) { w.Height = p.H; sizeRestored = true; }
                w.WindowStartupLocation = WindowStartupLocation.Manual;
                w.Position = new PixelPoint(p.X, p.Y);
            }

            bool ready = false;
            w.Opened += (_, _) =>
            {
                // dopo le altre Opened (la finestra delle impostazioni cresce lì): tutta dentro lo schermo
                Dispatcher.UIThread.Post(() => { KeepOnScreen(w); ready = true; }, DispatcherPriority.Background);
            };
            void Changed() { if (ready && w.WindowState == WindowState.Normal) Store(w, key); }
            w.PositionChanged += (_, _) => Changed();
            w.PropertyChanged += (_, e) => { if (e.Property == Window.ClientSizeProperty) Changed(); };
            w.Closing += (_, _) => { if (ready && w.WindowState == WindowState.Normal) Store(w, key); SaveNow(); };
            return sizeRestored;
        }

        private static void Store(Window w, string key)
        {
            var size = w.ClientSize;
            if (size.Width < 50 || size.Height < 50 || Minimized(w.Position.X, w.Position.Y)) return;
            All[key] = new Place { X = w.Position.X, Y = w.Position.Y, W = Math.Round(size.Width), H = Math.Round(size.Height) };
            // mezzo secondo dopo l'ultimo movimento: un trascinamento non scrive il file cento volte
            _saveTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) => SaveNow());
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        /// <summary>Posizione di una finestra ridotta a icona (Windows la sposta a -32000, -32000).</summary>
        private static bool Minimized(int x, int y) => x <= -10000 || y <= -10000;

        private static void SaveNow()
        {
            _saveTimer?.Stop();
            if (_all == null || _allPath.Length == 0) return;
            try
            {
                string tmp = _allPath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(_all, new JsonSerializerOptions { WriteIndented = true }));
                File.Move(tmp, _allPath, true);
            }
            catch { }
        }

        /// <summary>
        /// La finestra deve stare tutta nell'area utile di uno schermo (sopra la barra delle applicazioni):
        /// se è più alta o più larga la si accorcia, se esce da un lato la si sposta dentro.
        /// </summary>
        public static void KeepOnScreen(Window w)
        {
            var screens = w.Screens;
            if (screens == null) return;
            var all = screens.All;
            if (all.Count == 0) return;
            var pos = w.Position;
            // lo schermo su cui sta il centro della finestra (o il principale, se la finestra è finita fuori da tutti)
            double scale0 = w.RenderScaling;
            var centre = new PixelPoint(pos.X + (int)(w.Bounds.Width * scale0 / 2), pos.Y + (int)(w.Bounds.Height * scale0 / 2));
            var sc = all.FirstOrDefault(s => s.WorkingArea.Contains(centre)) ?? screens.ScreenFromWindow(w) ?? screens.Primary ?? all[0];
            var area = sc.WorkingArea;
            double scale = sc.Scaling > 0 ? sc.Scaling : 1;

            const double margin = 8;
            double maxW = area.Width / scale - margin, maxH = area.Height / scale - margin - 32;   // 32: barra del titolo
            if (w.Bounds.Width > maxW) { w.SizeToContent = SizeToContent.Manual; w.Width = maxW; }
            if (w.Bounds.Height > maxH) { w.SizeToContent = SizeToContent.Manual; w.Height = maxH; }

            int wPx = (int)(Math.Min(w.Bounds.Width, maxW) * scale), hPx = (int)((Math.Min(w.Bounds.Height, maxH) + 32) * scale);
            int x = Math.Clamp(pos.X, area.X, Math.Max(area.X, area.Right - wPx));
            int y = Math.Clamp(pos.Y, area.Y, Math.Max(area.Y, area.Bottom - hPx));
            if (x != pos.X || y != pos.Y) w.Position = new PixelPoint(x, y);
        }
    }
}
