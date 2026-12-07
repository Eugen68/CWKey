// HF-Sun-SDR — decodificatore e keyer CW per SunSDR2 DX via TCI
// Copyright (C) 2026 IZ0JNY
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using HfSunSdr.Morse;
using HfSunSdr.Settings;

namespace HfSunSdr.App
{
    /// <summary>Riga dell'elenco dello skimmer.</summary>
    public sealed class SkimmerRow : INotifyPropertyChanged
    {
        public int Id { get; init; }
        public long FrequencyHz { get; set; }
        private string _freq = "", _call = "", _wpm = "", _text = "", _m1 = "", _m2 = "";
        /// <summary>«▶1» se qui è stato decodificato l'ultimo 599.</summary>
        public string Mark1 { get => _m1; set => Set(ref _m1, value, nameof(Mark1)); }
        /// <summary>«▶2» se qui è stato decodificato il penultimo 599.</summary>
        public string Mark2 { get => _m2; set => Set(ref _m2, value, nameof(Mark2)); }
        public string Freq { get => _freq; set => Set(ref _freq, value, nameof(Freq)); }
        public string Call { get => _call; set => Set(ref _call, value, nameof(Call)); }
        public string Wpm { get => _wpm; set => Set(ref _wpm, value, nameof(Wpm)); }
        public string Text { get => _text; set => Set(ref _text, value, nameof(Text)); }
        /// <summary>Tutto il testo decodificato dallo skimmer per questo segnale (si riporta nella decodifica).</summary>
        public string FullText { get; set; } = "";
        public event PropertyChangedEventHandler? PropertyChanged;
        private void Set(ref string f, string v, string n)
        {
            if (f == v) return;
            f = v;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        }
    }

    /// <summary>
    /// Finestra principale, piccola: stato della radio, cascata e testo decodificato (oppure l'elenco dello
    /// skimmer), tasti F1–F8 delle macro, riga per scrivere e trasmettere.
    /// </summary>
    public sealed class MainWindow : Window
    {
        private readonly AppSettings _s;
        private readonly Engine _engine;
        private readonly HWaterfall _wf = new();
        private readonly Slider _white = new() { Minimum = 0, Maximum = 100, Width = 70, MinHeight = 0, Height = 20, Padding = new Thickness(0), Margin = new Thickness(0, -6, 0, -6), VerticalAlignment = VerticalAlignment.Center };
        private LayoutTransformControl? _zoomHost;
        private readonly TextBox _tx, _call;
        private readonly SelectableTextBlock _rx;
        private readonly ScrollViewer _rxScroll;
        private readonly Avalonia.Controls.Documents.Run _rxPending = new() { Foreground = new SolidColorBrush(Color.FromRgb(140, 150, 160)) };
        private readonly NumericUpDown _txWpm;
        private readonly TextBlock _status, _rxInfo, _echo;
        private readonly Border _dot;
        private readonly Button _link;
        private readonly ListBox _skimList;
        private readonly SolidColorBrush _textBrush = new(Colors.White);
        private readonly ProgressBar _level;
        private readonly ToggleButton _tabDecode, _tabSkim, _tabMacro, _pin;
        private readonly List<string> _sent599 = new();
        private readonly Panel _decodePanel, _skimPanel;
        private readonly MacroEditor _macroPanel;
        private readonly BandStrip _strip = new() { Height = 64 };
        private readonly List<(long hz, string call, DateTime utc)> _reports = new();
        private readonly Button[] _macroButtons = new Button[8];
        private bool _shiftBank;
        private readonly ObservableCollection<SkimmerRow> _rows = new();
        private readonly Dictionary<int, SkimmerRow> _rowById = new();
        private readonly Dictionary<int, string> _spotted = new();
        private readonly StringBuilder _rxText = new();
        private readonly StringBuilder _echoText = new();
        private readonly ToggleButton _xit;
        private bool _xitSent;
        private int _ticks;
        private int _sentWpm = -1;
        private DateTime _qsoStart = DateTime.UtcNow;
        private DateTime _callSentAt = DateTime.MaxValue, _statusAt = DateTime.MinValue;
        private string? _lastStatusCall;
        private long _lastStatusHz;

        private static readonly FontFamily Mono = new("Cascadia Mono, Consolas, Menlo, DejaVu Sans Mono, monospace");

        public MainWindow(AppSettings s)
        {
            _s = s;
            _engine = new Engine(s);
            Title = HfSunSdr.Brand.Name;
            Width = s.WinW; Height = s.WinH;
            try { using var ico = typeof(MainWindow).Assembly.GetManifestResourceStream("SunKey.icon.png"); if (ico != null) Icon = new WindowIcon(ico); } catch { }
            MinWidth = 400; MinHeight = 300;
            FontSize = 12;
            Topmost = s.Topmost;
            // sfondo regolabile in trasparenza: si appoggia sopra ExpertSDR3 e sotto si vedono cascata e segnali
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent, WindowTransparencyLevel.None };
            Background = Brushes.Transparent;
            Styles.Add(new Avalonia.Styling.Style(x => x.OfType<ListBoxItem>())
            {
                Setters = { new Avalonia.Styling.Setter(PaddingProperty, new Thickness(4, 1)), new Avalonia.Styling.Setter(MinHeightProperty, 0.0) }
            });
            if (!double.IsNaN(s.WinX) && !double.IsNaN(s.WinY)) { WindowStartupLocation = WindowStartupLocation.Manual; Position = new PixelPoint((int)s.WinX, (int)s.WinY); }

            // ---- riga di stato
            _dot = new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(5), Background = Brushes.Gray, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            _status = new TextBlock { Text = Lang.T($"{HfSunSdr.Brand.Link} non collegato", $"{HfSunSdr.Brand.Link} not connected"), VerticalAlignment = VerticalAlignment.Center, FontFamily = Mono, TextTrimming = TextTrimming.CharacterEllipsis };
            _rxInfo = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontFamily = Mono, Foreground = Brushes.LightGreen, Margin = new Thickness(6, 0) };
            _link = new Button { Padding = new Thickness(5, 0), FontSize = 10, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            _link.Click += (_, _) =>
            {
                if (_engine.Tci != null) { _engine.Disconnect(); _sent599.Clear(); _spotted.Clear(); }
                else _engine.Connect();
                UpdateLink();
            };
            _tabDecode = Seg(Lang.T("Decodifica", "Decode"), true);
            _tabSkim = Seg("Skimmer", false);
            _tabMacro = Seg("Macro", false);
            _tabDecode.Click += (_, _) => ShowTab(0);
            _tabSkim.Click += (_, _) => ShowTab(1);
            _tabMacro.Click += (_, _) => ShowTab(2);
            _pin = new ToggleButton { Content = "📌", IsChecked = s.Topmost, Padding = new Thickness(5, 1), FontSize = 11 };
            ToolTip.SetTip(_pin, Lang.T("Sempre in primo piano", "Always on top"));
            _pin.Click += (_, _) => { Topmost = _s.Topmost = _pin.IsChecked == true; };
            _opacity = new Button { Content = "◐", Padding = new Thickness(6, 1), FontSize = 12 };
            _opacity.Click += (_, _) => StepOpacity(-0.15, wrap: true);
            _opacity.PointerWheelChanged += (_, e) => { StepOpacity(e.Delta.Y > 0 ? 0.05 : -0.05, wrap: false); e.Handled = true; };
            var credits = new Button { Content = "©", Padding = new Thickness(6, 1), FontSize = 12 };
            ToolTip.SetTip(credits, Lang.T("Credits: autori, licenza e controllo degli aggiornamenti", "Credits: authors, license and update check"));
            credits.Click += async (_, _) => await new CreditsWindow().ShowDialog(this);
            // versione nuova su GitHub: tasto verde che porta al file da scaricare
            _update = new Button { IsVisible = false, Padding = new Thickness(6, 1), FontSize = 11, Background = new SolidColorBrush(Color.FromRgb(40, 110, 60)) };
            _update.Click += (_, _) => { if (_updateInfo != null) CreditsWindow.Open(this, _updateInfo.PageUrl); };
            var gear = new Button { Content = "⚙", Padding = new Thickness(6, 1), FontSize = 12 };
            ToolTip.SetTip(gear, Lang.T("Impostazioni", "Settings"));
            gear.Click += async (_, _) =>
            {
                var old = (_s.Radio, _s.TciHost, _s.TciPort, _s.Receiver, _s.FlexHost, _s.FlexPort, _s.FlexSlice, _s.DaxChannel, (_s.YaesuCatPort, _s.YaesuCatVia, _s.YaesuBaud, _s.YaesuKeyPort, _s.YaesuKeyRts, _s.YaesuPtt, _s.YaesuKeyerMemory, _s.YaesuAudio, _s.YaesuIqDevice, _s.YaesuSdrCenterHz, _s.YaesuSdrCalHz, (_s.RspLna, _s.RspGainReduction, _s.RspAgc, _s.RspPpm, _s.RspNotch)));
#if MB1
                var oldCat = (_s.CatEnabled, _s.CatPort, _s.CatBaud, _s.CatId, _s.CatAutoSend);
#endif
                string oldScp = _s.ScpPath, oldLang = _s.Language;
                int oldIq = _s.IqRate;
                if (await new SettingsWindow(_s).ShowDialog<bool>(this))
                {
                    ApplySettings();
                    _macroPanel.Reload();
                    ApplySpotPlaces();
                    if (old != (_s.Radio, _s.TciHost, _s.TciPort, _s.Receiver, _s.FlexHost, _s.FlexPort, _s.FlexSlice, _s.DaxChannel, (_s.YaesuCatPort, _s.YaesuCatVia, _s.YaesuBaud, _s.YaesuKeyPort, _s.YaesuKeyRts, _s.YaesuPtt, _s.YaesuKeyerMemory, _s.YaesuAudio, _s.YaesuIqDevice, _s.YaesuSdrCenterHz, _s.YaesuSdrCalHz, (_s.RspLna, _s.RspGainReduction, _s.RspAgc, _s.RspPpm, _s.RspNotch)))) { if (_engine.Tci != null) _engine.Connect(); }
                    // nuova larghezza di banda dello skimmer: subito, senza spegnerlo e riaccenderlo
                    else if (oldIq != _s.IqRate && _engine.SkimmerOn) _engine.SetSkimmer(true);
                    _engine.StartSpotServer();
#if MB1
            _engine.StartCat();
#endif
#if MB1
                    if (oldCat != (_s.CatEnabled, _s.CatPort, _s.CatBaud, _s.CatId, _s.CatAutoSend)) _engine.StartCat();
#endif
                    _engine.StartCluster(); _cluster.IsChecked = _s.ClusterOn;
                    if (oldScp != _s.ScpPath) _engine.LoadCalls();
                    if (oldLang != _s.Language) Flash(Lang.T($"Riavvia {HfSunSdr.Brand.Name} per la nuova lingua", $"Restart {HfSunSdr.Brand.Name} for the new language"), 8);
                    _s.Save();
                }
            };
            // piccolo split per i pileup: la trasmissione si sposta di pochi Hz (XIT della radio); clic accende e spegne,
            // rotella ±10 Hz (Maiusc + rotella ±1 Hz), clic destro inverte il segno
            _xit = new ToggleButton { IsChecked = s.XitOn, Padding = new Thickness(5, 1), FontSize = 11, FontFamily = Mono };
            ToolTip.SetTip(_xit, Lang.T("Split di pochi Hz per i pileup (XIT): clic accende/spegne, rotella ±10 Hz, Maiusc + rotella ±1 Hz, clic destro cambia il segno; al massimo ±50 Hz. Vale solo in trasmissione: in ricezione il decodificatore insegue la stazione da solo", "Split of a few Hz for pileups (XIT): click on/off, wheel ±10 Hz, Shift + wheel ±1 Hz, right-click flips the sign; at most ±50 Hz. Transmit only: in receive the decoder follows the station by itself"));
            UpdateXitLabel();
            _xit.Click += (_, _) => { _s.XitOn = _xit.IsChecked == true; ApplyXit(); };
            _xit.PointerWheelChanged += (_, e) =>
            {
                int step = (e.KeyModifiers & KeyModifiers.Shift) != 0 ? 1 : 10;
                double d = e.Delta.Y != 0 ? e.Delta.Y : e.Delta.X;
                _s.XitHz = Math.Clamp(_s.XitHz + (d > 0 ? step : -step), -AppSettings.MaxXitHz, AppSettings.MaxXitHz);
                e.Handled = true;
                ApplyXit();
            };
            _xit.PointerPressed += (_, e) =>
            {
                if (!e.GetCurrentPoint(_xit).Properties.IsRightButtonPressed) return;
                _s.XitHz = -_s.XitHz; e.Handled = true; ApplyXit();
            };
            var top = new DockPanel { Margin = new Thickness(6, 4, 6, 2) };
            var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3 };
            right.Children.AddRange(new Control[] { _update, _tabDecode, _tabSkim, _tabMacro, _opacity, _pin, credits, gear });
            DockPanel.SetDock(right, Dock.Right);
            top.Children.Add(right);
            var left = new DockPanel { ClipToBounds = true };
            DockPanel.SetDock(_link, Dock.Left);
            DockPanel.SetDock(_dot, Dock.Left);
            // la frequenza ha la precedenza: velocità e S/N si accorciano se manca spazio
            DockPanel.SetDock(_status, Dock.Left);
            DockPanel.SetDock(_xit, Dock.Left);
            _xit.Margin = new Thickness(6, 0, 0, 0);
            _xit.VerticalAlignment = VerticalAlignment.Center;
            _rxInfo.TextTrimming = TextTrimming.CharacterEllipsis;
            // in alto a sinistra: frequenza e modo, poi lo split di trasmissione, poi velocità e S/N
            left.Children.AddRange(new Control[] { _link, _dot, _status, _xit, _rxInfo });
            top.Children.Add(left);

            // ---- decodifica
            // testo: definitivo in bianco, provvisorio (ultimi 2 s di DeepCW) in grigio subito dopo
            _rx = new SelectableTextBlock { TextWrapping = TextWrapping.Wrap, FontFamily = Mono, FontSize = 15, Padding = new Thickness(6, 4), Foreground = Brushes.White };
            _rx.Inlines!.Add(_rxPending);
            _rx.Tapped += (_, _) => PickScpCall();
            // doppio clic su una parola: se cty.dat la riconosce come nominativo va nella casella in basso (e a Log4OM)
            _rx.DoubleTapped += (_, _) => PickCall();
            ToolTip.SetTip(_rx, Lang.T("Doppio clic su un nominativo: se è valido (prefisso in cty.dat) va nella casella del nominativo e in Log4OM", "Double-click a callsign: if valid (prefix in cty.dat) it goes to the callsign box and to Log4OM"));
            _rxScroll = new ScrollViewer { Content = _rx, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            _level = new ProgressBar { Height = 3, MinHeight = 3, Minimum = 0, Maximum = 1, Margin = new Thickness(0, 1, 0, 0) };
            _wf.PitchHz = s.PitchHz;
            _wf.Intensity = s.Intensity;
            _wf.Seconds = s.WaterfallSeconds;
            _wf.White = s.WaterfallWhite;
            _white.Value = s.WaterfallWhite;
            _wf.ViewChanged += () => { _s.WaterfallSeconds = _wf.Seconds; _s.Intensity = _wf.Intensity; _s.WaterfallWhite = _wf.White; _white.Value = _wf.White; _dirty = true; };
            _white.PropertyChanged += (_, e) =>
            {
                if (e.Property != RangeBase.ValueProperty || Math.Abs(_white.Value - _wf.White) < 0.5) return;
                _wf.White = Math.Round(_white.Value); _s.WaterfallWhite = _wf.White; _dirty = true; _wf.InvalidateVisual();
            };
            ToolTip.SetTip(_white, Lang.T("Bianco dei segnali forti nella cascata: a sinistra i picchi restano verdi e non abbagliano, a destra arrivano al bianco (anche Maiusc + rotella sulla cascata)", "White of strong signals in the waterfall: to the left peaks stay green and do not dazzle, to the right they reach white (also Shift + wheel on the waterfall)"));
            _wf.FrequencyClicked += async hz =>
            {
                var t = _engine.Tci;
                if (t != null && t.Ready && t.IsCw && !t.Trx)
                {
                    // un clic su una traccia: la radio si sposta e il segnale cade sul pitch
                    double off = hz - _engine.Receiver.PitchHz;
                    _engine.Receiver.SetPitch(_engine.Receiver.PitchHz);
                    SelfQsy(); await t.SetFreqAAsync(t.FreqA + (long)Math.Round(t.IsCwLower ? -off : off));
                    _afcHold = DateTime.UtcNow.AddSeconds(2);
                    return;
                }
                // senza radio: si decodifica quel segnale (il pitch non si tocca più per 20 s)
                _s.PitchHz = Math.Clamp(hz, 200, 1500);
                _engine.Receiver.SetPitch(_s.PitchHz);
                _wf.PitchHz = _s.PitchHz;
                _manualPitchUntil = DateTime.UtcNow.AddSeconds(20);
            };
            ToolTip.SetTip(_wf, Lang.T("Clic su una traccia: la radio va su quel segnale e lo mette sul pitch. Rotella: velocità della cascata; Ctrl + rotella: intensità; Maiusc + rotella: bianco dei segnali forti. Il bordo sotto la cascata si trascina per allargarla. Le lettere compaiono sotto i segni che le hanno prodotte (grigie finché non sono sicure)", "Click a trace: the radio goes to that signal and puts it on the pitch. Wheel: waterfall speed; Ctrl + wheel: intensity; Shift + wheel: white of strong signals. Drag the edge below the waterfall to enlarge it. Letters appear under the marks that produced them (grey until they are certain)"));
            var clear = new Button { Content = Lang.T("✕ Pulisci", "✕ Clear"), Padding = new Thickness(6, 0), FontSize = 10, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 2, 0) };
            ToolTip.SetTip(clear, Lang.T("Pulisce lo schermo di decodifica: testo e lettere sotto la cascata (Ctrl + Canc)", "Clears the decode screen: text and letters under the waterfall (Ctrl + Del)"));
            clear.Click += (_, _) => ClearDecode();
            _afc = new ToggleButton { Content = "AFC", IsChecked = s.AutoCenter, Padding = new Thickness(6, 0), FontSize = 10, Opacity = 0.8 };
            ToolTip.SetTip(_afc, Lang.T("Autocentratura: la radio segue il segnale decodificato e lo tiene sul pitch", "Auto-centering: the radio follows the decoded signal and keeps it on the pitch"));
            _afc.Click += (_, _) => { _s.AutoCenter = _afc.IsChecked == true; _dirty = true; };
            _cluster = new ToggleButton { Content = "Cluster", IsChecked = s.ClusterOn, Padding = new Thickness(6, 0), FontSize = 10, Opacity = 0.8, Foreground = ClusterTextBrush };
            ToolTip.SetTip(_cluster, Lang.T("Cluster sì / no: nominativi del DX cluster (via Log4OM) sulla cascata in azzurro ◆, accanto a quelli decodificati in verde. Indirizzo e porta in ⚙", "Cluster on / off: DX cluster callsigns (via Log4OM) on the waterfall in light blue ◆, next to the decoded ones in green. Address and port in ⚙"));
            _cluster.Click += (_, _) => { _s.ClusterOn = _cluster.IsChecked == true; _dirty = true; _engine.StartCluster(); UpdateLabels(); };
            var rec = new Button { Content = "● Rec", Padding = new Thickness(6, 0), FontSize = 10, Opacity = 0.8, Foreground = Brushes.IndianRed };
            ToolTip.SetTip(rec, Lang.T($"Salva l'ultimo minuto di audio in un file WAV (Documenti › {HfSunSdr.Brand.Name}): mandalo se qualcosa non decodifica bene", $"Saves the last minute of audio to a WAV file (Documents › {HfSunSdr.Brand.Name}): send it if something does not decode well"));
            rec.Click += (_, _) => SaveRecording();
            var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 2, 0) };
            clear.Margin = new Thickness(0);
            var whiteLabel = new TextBlock { Text = "☀", FontSize = 11, Foreground = Brushes.Gray, VerticalAlignment = VerticalAlignment.Center };
            tools.Children.AddRange(new Control[] { whiteLabel, _white, _cluster, _afc, rec, clear });
            // cascata | bordo da trascinare | livello | testo
            var dp = new Grid { RowDefinitions = new RowDefinitions($"{s.WaterfallHeight.ToString(CultureInfo.InvariantCulture)},5,Auto,*") };
            var split = new GridSplitter { ResizeDirection = GridResizeDirection.Rows, Background = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), MinHeight = 5 };
            ToolTip.SetTip(split, Lang.T("Trascina per allargare o stringere la cascata", "Drag to enlarge or shrink the waterfall"));
            Grid.SetRow(_wf, 0); Grid.SetRow(split, 1); Grid.SetRow(_level, 2);
            dp.Children.Add(_wf);
            dp.Children.Add(split);
            dp.Children.Add(_level);
            dp.RowDefinitions[0].MinHeight = 60;
            dp.RowDefinitions[3].MinHeight = 40;
            split.DragCompleted += (_, _) => { _s.WaterfallHeight = Math.Round(dp.RowDefinitions[0].ActualHeight); _dirty = true; };
            // pulsanti su un rigo loro, sopra il testo: non lo coprono più
            var rxGrid = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
            Grid.SetRow(tools, 0); Grid.SetRow(_rxScroll, 1);
            tools.Margin = new Thickness(0, 2, 2, 1);
            rxGrid.Children.Add(tools);
            rxGrid.Children.Add(_rxScroll);
            Grid.SetRow(rxGrid, 3);
            dp.Children.Add(rxGrid);
            _decodePanel = dp;

            // ---- skimmer
            var list = _skimList = new ListBox { ItemsSource = _rows, FontFamily = Mono, FontSize = 12, Background = Brushes.Transparent };
            list.ItemTemplate = new FuncDataTemplate<SkimmerRow>((r, _) =>
            {
                var g = new Grid { ColumnDefinitions = new ColumnDefinitions("20,70,76,24,*") };
                g.Children.Add(Cell("Mark1", 0, BandStrip.LastBrush));
                g.Children.Add(Cell("Mark2", 0, BandStrip.PrevBrush));
                g.Children.Add(Cell("Freq", 1, Brushes.LightSkyBlue));
                g.Children.Add(Cell("Call", 2, Brushes.Gold));
                g.Children.Add(Cell("Wpm", 3, Brushes.Gray));
                g.Children.Add(Cell("Text", 4, _textBrush));
                return g;
            });
            list.DoubleTapped += (_, _) => { if (list.SelectedItem is SkimmerRow r) OpenFromSkimmer(r); };
            ToolTip.SetTip(list, Lang.T("Doppio clic: la radio va sul segnale e si passa alla decodifica, con il testo che lo skimmer aveva già decodificato", "Double-click: the radio goes to the signal and switches to Decode, with the text the skimmer had already decoded"));
            var skimInfo = new TextBlock { Name = "skimInfo", FontSize = 10, Foreground = Brushes.Gray, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0) };
            var skBar = new DockPanel { Margin = new Thickness(0, 0, 0, 2) };
            _skimOn = new ToggleButton { Content = Lang.T("Skimmer acceso", "Skimmer on"), IsChecked = true, FontSize = 10, Padding = new Thickness(6, 1) };
            ToolTip.SetTip(_skimOn, Lang.T("Lo skimmer continua a lavorare anche quando passi alla decodifica o alle macro (spot verdi e 599 compresi). Spegnilo qui se non ti serve", "The skimmer keeps working when you switch to Decode or Macros (green spots and 599s included). Turn it off here when you don't need it"));
            _skimOn.Click += (_, _) => SetSkimmerOn(_skimOn.IsChecked == true);
            DockPanel.SetDock(_skimOn, Dock.Right);
            skBar.Children.Add(_skimOn);
            skBar.Children.Add(skimInfo);
            var sp = new DockPanel { IsVisible = false };
            DockPanel.SetDock(skBar, Dock.Top);
            DockPanel.SetDock(_strip, Dock.Top);
            sp.Children.Add(skBar);
            sp.Children.Add(_strip);
            ToolTip.SetTip(_strip, Lang.T("Frecce: rossa = ultimo 599, arancione = penultimo. Clic: ascolto (VFO A). Clic destro: trasmissione in split (VFO B). Rotella: zoom", "Arrows: red = last 599, orange = the one before. Click: listen (VFO A). Right-click: transmit in split (VFO B). Wheel: zoom"));
            _strip.LeftClicked += async hz => { if (_engine.Tci != null) await _engine.Tci.SetFreqAAsync(hz); };
            _strip.RightClicked += async hz =>
            {
                if (_engine.Tci == null) return;
                // uno split scelto a mano sulla striscia prende il posto dell'XIT
                if (_s.XitOn) { _s.XitOn = false; _xitSplit = false; _xit.IsChecked = false; _dirty = true; }
                await _engine.Tci.SetFreqBAsync(hz);
                if (!_engine.Tci.Split) await _engine.Tci.SetSplitAsync(true);
            };
            sp.Children.Add(list);
            _skimPanel = sp;
            _skimInfo = skimInfo;

            // ---- trasmissione
            var macros = new UniformGrid { Columns = 4, Rows = 2, Margin = new Thickness(0, 3, 0, 0) };
            for (int i = 0; i < 8; i++)
            {
                int idx = i;
                var b = new Button { Padding = new Thickness(4, 1), FontSize = 11, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(1), HorizontalContentAlignment = HorizontalAlignment.Left };
                b.Click += (_, _) => SendMacro(_shiftBank ? idx + 8 : idx);
                b.AddHandler(PointerPressedEvent, (_, e) => SetShiftBank((e.KeyModifiers & KeyModifiers.Shift) != 0), Avalonia.Interactivity.RoutingStrategies.Tunnel);
                _macroButtons[i] = b;
                macros.Children.Add(b);
            }
            _tx = new TextBox { Watermark = Lang.T("Testo da trasmettere (Invio)", "Text to send (Enter)"), FontFamily = Mono, Padding = new Thickness(4, 2), MinHeight = 24 };
            _tx.KeyDown += (_, e) => { if (e.Key == Key.Enter) { SendText(_tx.Text ?? ""); _tx.Text = ""; e.Handled = true; } };
            _txWpm = new NumericUpDown { Minimum = 5, Maximum = 60, Value = s.TxWpm, Increment = 1, FormatString = "0", Width = 40, MinWidth = 40, MinHeight = 24, Padding = new Thickness(4, 0), ShowButtonSpinner = false, FontFamily = Mono, HorizontalContentAlignment = HorizontalAlignment.Center };
            ToolTip.SetTip(_txWpm, Lang.T("Velocità di trasmissione in WPM (rotella o frecce su e giù)", "Transmit speed in WPM (wheel or up/down arrows)"));
            _txWpm.ValueChanged += (_, _) => _s.TxWpm = (int)(_txWpm.Value ?? 22);
            _call = new TextBox { Watermark = Lang.T("Nominativo", "Callsign"), Text = s.Call, Width = 86, FontFamily = Mono, Padding = new Thickness(4, 2), MinHeight = 24 };
            _call.TextChanged += (_, _) =>
            {
                string c = (_call.Text ?? "").Trim().ToUpperInvariant();
                // un nominativo nuovo (non la correzione di quello scritto) fa partire l'ora d'inizio del QSO
                bool fresh = c.Length > 0 && (_s.Call.Length == 0 || (!c.StartsWith(_s.Call, StringComparison.Ordinal) && !_s.Call.StartsWith(c, StringComparison.Ordinal)));
                if (fresh) _qsoStart = DateTime.UtcNow;
                _s.Call = c;
                _callSentAt = DateTime.UtcNow.AddMilliseconds(400);   // a Log4OM appena si smette di scrivere
            };
            var log = new Button { Content = "Log QSO", Padding = new Thickness(8, 1), Background = new SolidColorBrush(Color.FromRgb(40, 100, 60)) };
            ToolTip.SetTip(log, Lang.T("Registra il QSO: lo manda in ADIF a Log4OM (UDP) e lo aggiunge al file .adi (Ctrl + Invio)", "Logs the QSO: sends it as ADIF to Log4OM (UDP) and appends it to the .adi file (Ctrl + Enter)"));
            log.Click += (_, _) => LogQso();
            var stop = new Button { Content = "Stop", Padding = new Thickness(8, 1), Background = new SolidColorBrush(Color.FromRgb(150, 40, 40)) };
            ToolTip.SetTip(stop, Lang.T("Ferma la trasmissione (Esc)", "Stops transmitting (Esc)"));
            stop.Click += (_, _) => StopTx();
            var txRow = new DockPanel { Margin = new Thickness(0, 3, 0, 0) };
            var txRight = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, Margin = new Thickness(3, 0, 0, 0) };
            var wpmLabel = new TextBlock { Text = "WPM", FontSize = 10, Foreground = Brushes.Gray, VerticalAlignment = VerticalAlignment.Center };
            txRight.Children.AddRange(new Control[] { _call, _txWpm, wpmLabel, log, stop });
            DockPanel.SetDock(txRight, Dock.Right);
            txRow.Children.Add(txRight);
            txRow.Children.Add(_tx);
            _echo = new TextBlock { FontFamily = Mono, FontSize = 11, Foreground = Brushes.Orange, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(2, 2, 0, 0), Text = " " };

            var bottom = new StackPanel { Margin = new Thickness(6, 0, 6, 6) };
            // la riga arancione con lo storico di ciò che è stato trasmesso: clic destro la cancella
            _echo.Background = Brushes.Transparent;
            ToolTip.SetTip(_echo, Lang.T("Testo trasmesso. Clic destro: cancella lo storico", "Transmitted text. Right-click: clears the history"));
            _echo.PointerPressed += (_, e) =>
            {
                if (!e.GetCurrentPoint(_echo).Properties.IsRightButtonPressed) return;
                _echoText.Clear(); _echo.Text = " "; e.Handled = true;
            };
            bottom.Children.AddRange(new Control[] { macros, txRow, _echo });

            var editor = new MacroEditor(_s) { IsVisible = false };
            editor.Changed += () => { RefreshMacros(); _dirty = true; };
            _macroPanel = editor;
            var center = new Grid { Margin = new Thickness(6, 0) };
            center.Children.Add(_decodePanel);
            center.Children.Add(_skimPanel);
            center.Children.Add(_macroPanel);

            var root = new DockPanel { Background = _rootBrush };
            DockPanel.SetDock(top, Dock.Top);
            DockPanel.SetDock(bottom, Dock.Bottom);
            root.Children.Add(top);
            root.Children.Add(bottom);
            root.Children.Add(center);
            // ingrandimento di tutta l'interfaccia (Ctrl + «+» / «−» / «0»), per gli schermi grandi ad alta risoluzione
            _zoomHost = new LayoutTransformControl { Child = root };
            Content = _zoomHost;
            Opened += (_, _) => ApplyZoom();

            _opacityValue = s.BackgroundOpacity;
            ApplyOpacity();
            ApplyLook();
            RefreshMacros();
            KeyDown += OnKey;
            AddHandler(KeyDownEvent, OnKeyTunnel, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            AddHandler(KeyUpEvent, (_, e) => { if (e.Key is Key.LeftShift or Key.RightShift) SetShiftBank(false); }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            Deactivated += (_, _) => SetShiftBank(false);

            var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(40), DispatcherPriority.Background, (_, _) => Tick());
            timer.Start();
            _engine.Connect();
            UpdateLink();
            _engine.StartSpotServer();
            _engine.StartCluster();
            _engine.LoadCalls();
            _engine.LoadCty();
            // aggiornamenti: all'avvio e poi ogni 2 ore finché SunKey è aperto
            DispatcherTimer.RunOnce(() => { if (_s.CheckUpdates) CheckForUpdate(); }, TimeSpan.FromSeconds(4));
            new DispatcherTimer(TimeSpan.FromHours(2), DispatcherPriority.Background, (_, _) => { if (_s.CheckUpdates) CheckForUpdate(); }).Start();
            if (_s.SkimmerOn) ShowTab(1);
            Closing += (_, _) =>
            {
                _s.WinX = Position.X; _s.WinY = Position.Y; _s.WinW = Width; _s.WinH = Height;
                _s.Save();
                _engine.Dispose();
            };
        }

        private readonly TextBlock _skimInfo;
        private ToggleButton? _skimOn;
        private readonly Button _opacity;
        private double _opacityValue;

        // clic: 100 → 85 → 70 → … → 25 % e di nuovo 100 %; rotella del mouse: passi del 5 %
        private void StepOpacity(double delta, bool wrap)
        {
            double v = Math.Round(_opacityValue + delta, 2);
            if (v < 0.15) v = wrap ? 1 : 0.15;
            _opacityValue = Math.Clamp(v, 0.15, 1);
            ApplyOpacity();
        }
        private readonly SolidColorBrush _rootBrush = new(Color.FromRgb(10, 14, 20));

        private void ApplyOpacity()
        {
            _s.BackgroundOpacity = _opacityValue;
            _rootBrush.Color = Color.FromArgb((byte)Math.Round(255 * _opacityValue), 10, 14, 20);
            _wf.BitmapOpacity = Math.Max(0.35, _opacityValue);
            ToolTip.SetTip(_opacity, Lang.T($"Sfondo opaco al {_opacityValue * 100:0} % (clic o rotella per la trasparenza)", $"Background {_opacityValue * 100:0} % opaque (click or wheel for transparency)"));
        }

        private static ToggleButton Seg(string text, bool on) => new() { Content = text, IsChecked = on, Padding = new Thickness(7, 1), FontSize = 11 };

        private static TextBlock Cell(string path, int col, IBrush brush)
        {
            var t = new TextBlock { Foreground = brush, TextTrimming = TextTrimming.CharacterEllipsis, [!TextBlock.TextProperty] = new Binding(path) };
            Grid.SetColumn(t, col);
            return t;
        }

        /// <summary>
        /// Doppio clic su un segnale dello skimmer: la radio va lì, si passa alla decodifica e nel testo compare
        /// prima quello che lo skimmer aveva già decodificato su quella frequenza.
        /// </summary>
        internal async void OpenFromSkimmer(SkimmerRow r)
        {
            if (r.FrequencyHz <= 0) return;
            if (!string.IsNullOrEmpty(r.Call)) _call!.Text = r.Call;
            // nella decodifica: prima il testo che lo skimmer aveva già decodificato su quella frequenza,
            // poi continua la decodifica dal vivo (lo skimmer resta acceso dietro, l'elenco non si perde)
            // con il cambio di frequenza lo schermo si pulisce (se l'opzione è accesa) e riparte dal testo dello skimmer
            if (_s.ClearOnQsy && Math.Abs((_engine.Tci?.FreqA ?? 0) - r.FrequencyHz) >= QsyMinHz) ClearDecode();
            CopyFromSkimmer(r.FrequencyHz, r.Call, r.FullText);
            ShowTab(0);
            _rxScroll.ScrollToEnd();
            if (_engine.Tci != null)
            {
                _afcHold = DateTime.UtcNow.AddSeconds(2);
                SelfQsy();
                await _engine.Tci.SetFreqAAsync(r.FrequencyHz);
            }
            }

        /// <summary>Aggiunge allo schermo di decodifica il testo che lo skimmer aveva già decodificato su quella frequenza.</summary>
        private void CopyFromSkimmer(long hz, string? call, string text)
        {
            string head = Lang.T($"[{Qrg(hz)}{(string.IsNullOrEmpty(call) ? "" : " " + call)} dallo skimmer]", $"[{Qrg(hz)}{(string.IsNullOrEmpty(call) ? "" : " " + call)} from the skimmer]");
            if (_rxText.Length > 0 && _rxText[^1] != '\n') _rxText.Append('\n');
            _rxText.Append(head).Append(' ').Append(text.Trim()).Append('\n');
            _rxPending.Text = "";
            RenderRx();
            _wf.ClearChars();
            _rxScroll.ScrollToEnd();
        }

        private void ShowTab(int tab)
        {
            _tabDecode.IsChecked = tab == 0;
            _tabSkim.IsChecked = tab == 1;
            _tabMacro.IsChecked = tab == 2;
            _decodePanel.IsVisible = tab == 0;
            _skimPanel.IsVisible = tab == 1;
            _macroPanel.IsVisible = tab == 2;
            // lo skimmer si accende aprendo la sua scheda e poi resta acceso anche nella decodifica e nelle macro:
            // l'elenco, gli spot verdi e i 599 continuano ad arrivare. Si spegne solo con il suo tasto.
            if (tab == 1 && !_engine.SkimmerOn) SetSkimmerOn(true);
        }

        private void SetSkimmerOn(bool on)
        {
            _s.SkimmerOn = on;
            _dirty = true;
            if (_engine.SkimmerOn != on) _engine.SetSkimmer(on);
            if (_skimOn != null) _skimOn.IsChecked = on;
            _tabSkim.Content = on ? Lang.T("Skimmer ●", "Skimmer ●") : "Skimmer";
        }

        private bool _dirty;

        private void ApplySettings()
        {
            var rx = _engine.Receiver;
            rx.AutoTrack = _s.AutoTrack;
            rx.UseDeep = _s.UseDeep;
            rx.SetWidth(_s.FilterHz);
            rx.SetPitch(_s.PitchHz);
            rx.Decoder.ThresholdFactor = _s.Threshold;
            rx.Decoder.FixedWpm = _s.FixedRxWpm;
            _wf.PitchHz = _s.PitchHz;
            _wf.Intensity = _s.Intensity;
            _wf.White = _s.WaterfallWhite; _white.Value = _s.WaterfallWhite;
            _wf.InvalidateVisual();
            ApplyZoom();
            _afc.IsChecked = _s.AutoCenter;
            if (_engine.Skimmer is { } sk) { sk.DetectDb = _s.SkimmerDetectDb; sk.Mirror = _s.SkimmerMirror; sk.MaxDeepChannels = _s.SkimmerDeepChannels; sk.DeepModel = _s.UseDeep ? _engine.Model : null; }
            ApplyLook();
            RefreshMacros();
        }

        /// <summary>Tasto Collega / Scollega: testo e suggerimento secondo lo stato.</summary>
        private void UpdateLink()
        {
            bool on = _engine.Tci != null;
            _link.Content = on ? Lang.T("Scollega", "Disconnect") : Lang.T("Collega", "Connect");
            ToolTip.SetTip(_link, on
                ? Lang.T($"Chiude il collegamento con {HfSunSdr.Brand.RadioApp} senza chiudere {HfSunSdr.Brand.Name}", $"Closes the link to {HfSunSdr.Brand.RadioApp} without closing {HfSunSdr.Brand.Name}")
                : Lang.T($"Si collega a {HfSunSdr.Brand.RadioApp} con le impostazioni di ⚙", $"Connects to {HfSunSdr.Brand.RadioApp} with the settings in ⚙"));
            _link.Foreground = on ? Brushes.LightGray : Brushes.LightGreen;
        }

        /// <summary>Carattere, dimensioni e colore del testo scelti in ⚙ › Aspetto.</summary>
        private void ApplyLook()
        {
            FontFamily f = Mono;
            if (!string.IsNullOrWhiteSpace(_s.TextFont)) { try { f = new FontFamily(_s.TextFont + ", " + Mono.Name); } catch { } }
            _rx.FontFamily = f;
            _rx.FontSize = Math.Clamp(_s.DecodeFontSize, 8, 48);
            _textBrush.Color = Color.FromUInt32(_s.TextColor | 0xFF000000u);
            _rx.Foreground = _textBrush;
            _skimList.FontFamily = f;
            _skimList.FontSize = Math.Clamp(_s.SkimFontSize, 8, 36);
            _tx.FontFamily = f;
            foreach (var b in _macroButtons)
            {
                if (b == null) continue;
                b.FontSize = Math.Clamp(_s.MacroFontSize, 8, 28);
                // i tasti restano col carattere dell'interfaccia finché non se ne sceglie uno
                if (string.IsNullOrWhiteSpace(_s.TextFont)) b.ClearValue(Button.FontFamilyProperty); else b.FontFamily = f;
            }
        }

        private void RefreshMacros()
        {
            // tenendo premuto Maiusc i tasti mostrano il secondo banco (Maiusc + F1…F8)
            for (int i = 0; i < 8; i++)
            {
                var m = _s.Macros[_shiftBank ? i + 8 : i];
                var other = _s.Macros[_shiftBank ? i : i + 8];
                string Label(CwMacro x) => x.Name.Replace("{MYCALL}", _s.MyCall, StringComparison.OrdinalIgnoreCase);
                _macroButtons[i].Content = $"{(_shiftBank ? "⇧" : "")}F{i + 1} {Label(m)}";
                _macroButtons[i].Foreground = _shiftBank ? Brushes.LightSkyBlue : Brushes.White;
                ToolTip.SetTip(_macroButtons[i], (string.IsNullOrWhiteSpace(m.Text) ? Lang.T("(vuota)", "(empty)") : m.Text) +
                    $"\n{(_shiftBank ? "" : "⇧")}F{i + 1} {Label(other)}: {(string.IsNullOrWhiteSpace(other.Text) ? Lang.T("(vuota)", "(empty)") : other.Text)}");
            }
        }

        private void SetShiftBank(bool on)
        {
            if (_shiftBank == on) return;
            _shiftBank = on;
            RefreshMacros();
        }

        // F1–F8 ed Esc funzionano anche con il cursore nella casella di testo
        private void OnKeyTunnel(object? sender, KeyEventArgs e)
        {
            if (e.Key is Key.LeftShift or Key.RightShift) SetShiftBank(true);
            if (e.Key >= Key.F1 && e.Key <= Key.F8) { SendMacro(e.Key - Key.F1 + ((e.KeyModifiers & KeyModifiers.Shift) != 0 ? 8 : 0)); e.Handled = true; }
            else if (e.Key == Key.Escape) { StopTx(); e.Handled = true; }
            else if ((e.KeyModifiers & KeyModifiers.Control) != 0 && e.Key == Key.Enter) { LogQso(); e.Handled = true; }
            else if ((e.KeyModifiers & KeyModifiers.Control) != 0 && e.Key == Key.Delete) { ClearDecode(); e.Handled = true; }
            else if ((e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0 && e.Key is Key.OemPlus or Key.Add) { StepZoom(1); e.Handled = true; }
            else if ((e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0 && e.Key is Key.OemMinus or Key.Subtract) { StepZoom(-1); e.Handled = true; }
            else if ((e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0 && e.Key is Key.D0 or Key.NumPad0) { StepZoom(0); e.Handled = true; }
        }

        private void OnKey(object? sender, KeyEventArgs e) { }

        /// <summary>Ingrandimento effettivo: quello scelto, o in automatico secondo la larghezza dello schermo.</summary>
        private double Zoom
        {
            get
            {
                if (_s.UiScale > 0) return _s.UiScale;
                // automatico: Windows scala già con i DPI; se lo schermo resta molto largo in punti logici
                // (4K al 100 %, 1440p al 100 % su un monitor grande) si ingrandisce un po'
                var sc = Screens.ScreenFromWindow(this) ?? Screens.Primary;
                if (sc == null) return 1;
                double logical = sc.Bounds.Width / sc.Scaling;
                return logical >= 3400 ? 1.75 : logical >= 2500 ? 1.4 : logical >= 1900 ? 1.15 : 1;
            }
        }

        internal void ApplyZoom()
        {
            if (_zoomHost == null) return;
            double z = Zoom;
            _zoomHost.LayoutTransform = Math.Abs(z - 1) < 0.01 ? null : new ScaleTransform(z, z);
        }

        private void StepZoom(int dir)
        {
            double z = dir == 0 ? 1 : Math.Clamp(Math.Round((Zoom + dir * 0.1) * 10) / 10, 0.8, 3);
            _s.UiScale = z; _dirty = true;
            ApplyZoom();
            _flash = $"Zoom {z * 100:0} %"; _flashUntil = DateTime.UtcNow.AddSeconds(3); _status.Text = _flash;
        }

        private void SendMacro(int i)
        {
            var m = _s.Macros[i];
            if (string.IsNullOrWhiteSpace(m.Text)) return;
            SendText(_s.Expand(m.Text));
            if (m.Text.Contains("{NR}", StringComparison.OrdinalIgnoreCase)) _s.Nr++;
        }

        private async void SendText(string text)
        {
            var t = _engine.Tci;
            text = text.Trim();
            if (t == null || text.Length == 0) return;
            if (!t.Ready) { Log(Lang.T("Radio non collegata: niente trasmissione", "Radio not connected: nothing sent")); return; }
            if (_sentWpm != _s.TxWpm || t.CwMacrosSpeed != _s.TxWpm)
            {
                await t.SetCwMacrosSpeedAsync(_s.TxWpm);
                _sentWpm = _s.TxWpm;
            }
            // ritardo tra PTT e CW (relè dell'amplificatore), mandato quando cambia o se la radio ne ha un altro
            if (t.CwMacrosDelay != _s.PttDelayMs) await t.SetCwMacrosDelayAsync(_s.PttDelayMs);
            // «>» e «<» come in N1MM: ±2 WPM da quel punto; il testo va a pezzi, ognuno quando il precedente è finito
            var parts = HfSunSdr.Morse.CwSpeed.Split(text, _s.TxWpm);
            if (parts.Count <= 1 || parts.TrueForAll(p => p.wpm == _s.TxWpm))
            {
                // dopo il testo c'è uno spazio: le macro di fila non si attaccano
                await t.SendCwAsync(string.Concat(parts.ConvertAll(p => p.text)).Trim() + " ");
                _engine.TxQueueEmpty = false;
                return;
            }
            _txSeq?.Cancel();
            var cts = _txSeq = new System.Threading.CancellationTokenSource();
            try
            {
                for (int i = 0; i < parts.Count && !cts.IsCancellationRequested; i++)
                {
                    var (seg, wpm) = parts[i];
                    if (t.CwMacrosSpeed != wpm) await t.SetCwMacrosSpeedAsync(wpm);
                    var done = new System.Threading.Tasks.TaskCompletionSource();
                    void Empty() => done.TrySetResult();
                    t.CwQueueEmpty += Empty;
                    try
                    {
                        await t.SendCwAsync(i == parts.Count - 1 ? seg.TrimEnd() + " " : seg);
                        _engine.TxQueueEmpty = false;
                        // al massimo il tempo del pezzo a quella velocità (50 punti per parola di 5 lettere) più un margine
                        double ms = seg.Length * 1200.0 / Math.Max(5, wpm) * 10 + 1500;
                        await System.Threading.Tasks.Task.WhenAny(done.Task, System.Threading.Tasks.Task.Delay((int)ms, cts.Token));
                    }
                    finally { t.CwQueueEmpty -= Empty; }
                }
            }
            catch (OperationCanceledException) { }
            finally
            {
                if (_sentWpm != t.CwMacrosSpeed) await t.SetCwMacrosSpeedAsync(_s.TxWpm);
                if (ReferenceEquals(_txSeq, cts)) _txSeq = null;
            }
        }
        private System.Threading.CancellationTokenSource? _txSeq;
        private void StopTx() { _txSeq?.Cancel(); _ = _engine.Tci?.StopCwAsync(); }

        /// <summary>Log QSO: finestra con i dati, poi ADIF a Log4OM via UDP e in coda al file .adi.</summary>
        private async void LogQso()
        {
            var t = _engine.Tci;
            long rx = t?.FreqA ?? 0;
            var q = new HfSunSdr.Logging.Qso
            {
                Call = _s.Call, StartUtc = _qsoStart, EndUtc = DateTime.UtcNow, FrequencyHz = rx,
                TxFrequencyHz = t != null && t.Split ? t.FreqB : 0, RstSent = _s.Rst, RstRcvd = "599", StationCall = _s.MyCall,
            };
            if (q.StartUtc > q.EndUtc || (q.EndUtc - q.StartUtc).TotalHours > 6) q.StartUtc = q.EndUtc;
            if (!await new QsoWindow(q).ShowDialog<bool>(this)) return;
            string rec = HfSunSdr.Logging.Adif.Record(q);
            string file = string.IsNullOrWhiteSpace(_s.LogFile)
                ? DefaultLogFile()
                : _s.LogFile;
            var parts = new List<string>();
            try { HfSunSdr.Logging.Adif.AppendToFile(rec, file); parts.Add("file"); }
            catch (Exception ex) { Log("File ADIF: " + ex.Message); }
            if (_s.LogUdpOn)
            {
                try
                {
                    // come JTDX (protocollo WSJT-X, connessione JT_MESSAGE di Log4OM) oppure ADIF in testo (ADIF_MESSAGE)
                    if (_s.LogFormat == 2) await HfSunSdr.Logging.Adif.SendUdpAsync(rec, _s.LogUdpHost, _s.LogUdpPort);
                    else await HfSunSdr.Logging.WsjtxUdp.SendAsync(q, _s.LogUdpHost, _s.LogUdpPort, qsoLoggedMessage: _s.LogFormat == 1);
                    parts.Add($"Log4OM (UDP {_s.LogUdpPort})");
                }
                catch (Exception ex) { Log(Lang.T("Invio UDP: ", "UDP send: ") + ex.Message); }
            }
            _flash = parts.Count > 0 ? Lang.T($"QSO con {q.Call} registrato: {string.Join(" e ", parts)}", $"QSO with {q.Call} logged: {string.Join(" and ", parts)}") : Lang.T($"QSO con {q.Call} NON registrato", $"QSO with {q.Call} NOT logged");
            _flashUntil = DateTime.UtcNow.AddSeconds(6); _status.Text = _flash;
            Log($"QSO {q.Call} {Qrg(q.FrequencyHz)} → {string.Join(", ", parts)}");
            _call!.Text = "";
        }

        private static readonly IBrush ScpBrush = new SolidColorBrush(Color.FromRgb(255, 165, 40));
        private string _rxShown = "";
        private readonly List<(int start, int end, string call)> _scpHits = new();

        /// <summary>
        /// Riscrive il testo decodificato: le parole che sono nominativi del database (MASTER.SCP, MASTER.DTA o
        /// SCP.DB) vanno in arancione; un clic su una di queste la copia nella casella del nominativo.
        /// </summary>
        private void RenderRx()
        {
            string text = _rxText.ToString();
            _rxShown = text;
            _scpHits.Clear();
            var inl = _rx.Inlines!;
            inl.Clear();
            var db = _engine.Calls;
            int last = 0;
            if (db != null)
            {
                static bool In(char c) => char.IsAsciiLetterOrDigit(c) || c == '/';
                int i = 0;
                while (i < text.Length)
                {
                    if (!In(text[i])) { i++; continue; }
                    int s = i;
                    while (i < text.Length && In(text[i])) i++;
                    string w = text[s..i].Trim('/');
                    if (w.Length < 3 || !w.Any(char.IsAsciiDigit) || !w.Any(char.IsAsciiLetter) || !db.Contains(w)) continue;
                    if (s > last) inl.Add(new Avalonia.Controls.Documents.Run(text[last..s]));
                    inl.Add(new Avalonia.Controls.Documents.Run(text[s..i]) { Foreground = ScpBrush, FontWeight = FontWeight.Bold });
                    _scpHits.Add((s, i, w));
                    last = i;
                }
            }
            if (last < text.Length) inl.Add(new Avalonia.Controls.Documents.Run(text[last..]));
            inl.Add(_rxPending);
        }

        /// <summary>Clic su un nominativo arancione (del database): si copia solo quello nella casella del nominativo.</summary>
        private void PickScpCall()
        {
            if (_rx.SelectionEnd != _rx.SelectionStart || _scpHits.Count == 0) return;
            int at = _rx.SelectionStart;
            foreach (var h in _scpHits)
                if (at >= h.start && at <= h.end)
                {
                    _call!.Text = h.call;
                    Flash(Lang.T($"✓ {h.call} (dal database nominativi)", $"✓ {h.call} (from the callsign database)"), 4);
                    return;
                }
        }

        /// <summary>La parola sotto il doppio clic, controllata con cty.dat: valida → casella del nominativo, altrimenti avviso.</summary>
        private void PickCall()
        {
            string text = _rxShown + (_rxPending.Text ?? "");
            int a = Math.Min(_rx.SelectionStart, _rx.SelectionEnd), b = Math.Max(_rx.SelectionStart, _rx.SelectionEnd);
            if (text.Length == 0 || a < 0 || a > text.Length) return;
            static bool In(char c) => char.IsAsciiLetterOrDigit(c) || c == '/';
            int i = Math.Min(a, text.Length - 1);
            if (!In(text[i]) && i > 0 && In(text[i - 1])) i--;
            if (!In(text[i])) return;
            int s = i, e = Math.Max(i, Math.Min(b, text.Length) - 1);
            while (s > 0 && In(text[s - 1])) s--;
            while (e + 1 < text.Length && In(text[e + 1])) e++;
            string word = text[s..(e + 1)].Trim('/');
            var cty = _engine.Cty;
            if (cty == null) { Flash(Lang.T("cty.dat non ancora caricato", "cty.dat not loaded yet"), 3); return; }
            var r = cty.Check(word);
            if (r.Valid)
            {
                _call!.Text = r.Call;
                Flash($"✓ {r.Call} · {r.Entity!.Name} ({r.Entity.Continent}, CQ {r.Entity.CqZone})", 5);
                Log(Lang.T($"Nominativo dal testo: {r.Call} ({r.Entity.Name})", $"Callsign from the text: {r.Call} ({r.Entity.Name})"));
            }
            else
            {
                Flash($"✗ {r.Call}: {r.Reason}", 5, error: true);
                Log(Lang.T($"«{r.Call}» non è un nominativo valido: {r.Reason}", $"\"{r.Call}\" is not a valid callsign: {r.Reason}"));
            }
            _rx.ClearSelection();
        }

        private void Flash(string text, double seconds, bool error = false)
        {
            _flash = text; _flashUntil = DateTime.UtcNow.AddSeconds(seconds); _status.Text = text;
            if (error) _status.Foreground = Brushes.OrangeRed; else _status.ClearValue(TextBlock.ForegroundProperty);
            _flashError = error;
        }

        /// <summary>Documenti › CWKey › cwkey.adi; il log delle versioni con i vecchi nomi (SunKey, HF-Sun-CW) continua dov'era.</summary>
        private static string DefaultLogFile()
        {
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string now = System.IO.Path.Combine(docs, HfSunSdr.Brand.DocsFolder, HfSunSdr.Brand.AdiFile), old = System.IO.Path.Combine(docs, "HF-Sun-CW", "hfsun-cw.adi");
            if (HfSunSdr.Brand.IsSideEdition) return now;
            if (System.IO.File.Exists(now)) return now;
            string sunkey = System.IO.Path.Combine(docs, "SunKey", "sunkey.adi");
            if (System.IO.File.Exists(sunkey)) return sunkey;
            return System.IO.File.Exists(old) ? old : now;
        }

        // pulizia dello schermo quando si cambia frequenza (non per i piccoli ritocchi e non per i nostri spostamenti)
        private long _qsyBase, _qsyPending;
        private DateTime _qsyAt, _selfQsyUntil;
        private const long QsyMinHz = 300;
        private void SelfQsy() => _selfQsyUntil = DateTime.UtcNow.AddSeconds(2);

        private void WatchQsy()
        {
            var t = _engine.Tci;
            long f = t?.Ready == true ? t.FreqA : 0;
            if (f <= 0) return;
            var now = DateTime.UtcNow;
            if (_qsyBase == 0 || now < _selfQsyUntil) { _qsyBase = f; _qsyPending = 0; return; }
            if (Math.Abs(f - _qsyBase) < QsyMinHz) { _qsyPending = 0; return; }
            // si aspetta che la manopola si fermi (0,8 s sulla stessa frequenza)
            if (f != _qsyPending) { _qsyPending = f; _qsyAt = now.AddMilliseconds(800); return; }
            if (now < _qsyAt) return;
            if (_s.ClearOnQsy)
            {
                if (_rxText.Length > 0) ClearDecode();
                // un segnale che lo skimmer stava già seguendo: si riparte dal suo testo
                var ch = _engine.SkimmerOn ? _engine.Skimmer?.Channels.Where(c => Math.Abs(c.FrequencyHz - f) <= 60 && c.CharCount >= 3)
                    .OrderBy(c => Math.Abs(c.FrequencyHz - f)).FirstOrDefault() : null;
                if (ch != null)
                {
                    string text = ch.Text.Trim();
                    CopyFromSkimmer(ch.FrequencyHz, Callsign.Find(text, _engine.Calls), text);
                }
                Log(Lang.T($"Nuova frequenza {Qrg(f)}: schermo pulito", $"New frequency {Qrg(f)}: screen cleared") + (ch != null ? Lang.T(", testo dallo skimmer", ", text from the skimmer") : ""));
            }
            _qsyBase = f; _qsyPending = 0;
        }

        private void UpdateXitLabel() => _xit.Content = $"XIT {_s.XitHz:+0;-0;0}";

        /// <summary>
        /// Manda lo spostamento di trasmissione alla radio. L'XIT di ExpertSDR3 via TCI non agisce su tutte le versioni,
        /// quindi si usa lo split vero: VFO B = VFO A ± pochi Hz e SPLIT acceso; il VFO B segue il VFO A (WatchXit).
        /// </summary>
        private async void ApplyXit(bool quiet = false)
        {
            UpdateXitLabel();
            _dirty = true;
            var t = _engine.Tci;
            if (t == null || !t.Ready || t.FreqA <= 0) return;
            if (t.Xit) await t.SetXitAsync(false, 0);   // niente XIT della radio insieme allo split
            if (_s.XitOn)
            {
                _xitBase = t.FreqA;
                await t.SetFreqBAsync(t.FreqA + _s.XitHz);
                if (!t.Split || !_xitSplit) await t.SetSplitAsync(true);
                _xitSplit = true;
            }
            else if (_xitSplit)
            {
                await t.SetSplitAsync(false);
                _xitSplit = false;
            }
            _xitSent = true;
            _xitAt = DateTime.UtcNow;
            if (quiet) return;
            Flash(_s.XitOn ? Lang.T($"XIT acceso: trasmetto a {_s.XitHz:+0;-0;0} Hz (split su VFO B)", $"XIT on: transmitting at {_s.XitHz:+0;-0;0} Hz (split on VFO B)") : Lang.T("XIT spento", "XIT off"), 3);
        }
        private long _xitBase;
        private bool _xitSplit;
        private DateTime _xitAt;

        /// <summary>Con l'XIT acceso il VFO B segue il VFO A; se lo split si spegne dalla radio, si spegne anche l'XIT.</summary>
        private void WatchXit(HfSunSdr.Rig.IRadio t)
        {
            if (!t.Ready) { _xitSent = false; return; }
            if (!_s.XitOn) return;
            if (!_xitSent) { ApplyXit(quiet: true); return; }
            if (t.FreqA > 0 && t.FreqA != _xitBase) { ApplyXit(quiet: true); return; }
            if (_xitSplit && !t.Split && (DateTime.UtcNow - _xitAt).TotalSeconds > 2)
            {
                _s.XitOn = false; _xitSplit = false; _xit.IsChecked = false; _dirty = true;
                Flash(Lang.T("Split spento dalla radio: XIT spento", "Split turned off on the radio: XIT off"), 3);
            }
        }

        /// <summary>
        /// Stato a Log4OM come fa JTDX (messaggio Status sulla stessa porta del Log QSO): il nominativo scritto
        /// qui compare nella casella di Log4OM. Si manda quando cambia il nominativo o la frequenza, e ogni 15 s.
        /// </summary>
        private async void SendLogStatus()
        {
            if (!_s.LogUdpOn || _s.LogFormat == 2) return;
            var now = DateTime.UtcNow;
            long hz = _engine.Tci?.Ready == true ? _engine.Tci.FreqA : 0;
            bool callDue = now >= _callSentAt;
            bool changed = _lastStatusCall != _s.Call && callDue || Math.Abs(hz - _lastStatusHz) >= 100;
            if (!changed && now - _statusAt < TimeSpan.FromSeconds(15)) return;
            if (_lastStatusCall != _s.Call && !callDue) return;   // si sta ancora scrivendo
            _callSentAt = DateTime.MaxValue;
            _lastStatusCall = _s.Call; _lastStatusHz = hz; _statusAt = now;
            try { await HfSunSdr.Logging.WsjtxUdp.SendStatusAsync(_s.LogUdpHost, _s.LogUdpPort, hz, _s.Call, _s.MyCall, _engine.Tci?.Trx == true); }
            catch (Exception ex) { Log(Lang.T("Stato a Log4OM: ", "Status to Log4OM: ") + ex.Message); }
        }

        private void ClearDecode() { _rxText.Clear(); _rxPending.Text = ""; RenderRx(); _wf.ClearChars(); }

        private void Log(string l) => _engine.LogLines.Enqueue($"{DateTime.Now:HH:mm:ss} {l}");

        private void Tick()
        {
            _ticks++;
            bool any = false;
            while (_engine.Rows.TryDequeue(out var row)) { _wf.Add(row.row, row.t); any = true; }
            while (_engine.DeepChars.TryDequeue(out var chars)) _wf.AddChars(chars);
            _wf.DecodeHz = _engine.Receiver.DecodeHz;
            if (_ticks % 25 == 0) AutoPitch();
            if (_ticks % 10 == 0) AutoCenter();
            if (_ticks % 5 == 0) SendLogStatus();
            if (_ticks % 5 == 1) WatchQsy();
            if (_ticks % 25 == 3) UpdateLabels();
            if (any && _decodePanel.IsVisible) _wf.InvalidateVisual();

            bool txt = false;
            while (_engine.RxText.TryDequeue(out var t)) { _rxText.Append(t); txt = true; }
            if (txt)
            {
                if (_rxText.Length > 6000) _rxText.Remove(0, _rxText.Length - 5000);
                RenderRx();
            }
            var pend = _engine.Pending;
            if (pend is { } pv && !ReferenceEquals(pv.chars, _lastPendingChars))
            {
                _lastPendingChars = pv.chars;
                _rxPending.Text = pv.text;
                _wf.SetPending(pv.chars);
                txt = true;
            }
            if (!_engine.DeepActive && _rxPending.Text?.Length > 0) _rxPending.Text = "";
            if (txt) _rxScroll.ScrollToEnd();
            bool echo = false;
            while (_engine.TxEcho.TryDequeue(out var c)) { _echoText.Append(c); echo = true; }
            if (echo)
            {
                if (_echoText.Length > 200) _echoText.Remove(0, _echoText.Length - 200);
                _echo.Text = "TX › " + _echoText;
            }
            _level.Value = _engine.Receiver.Decoder.Level;

            if (_dirty && _ticks % 50 == 0) { _dirty = false; _s.Save(); }
            while (_engine.Reports.TryDequeue(out var rep)) On599(rep.hz, rep.call);
            if (_ticks % 6 == 0) UpdateStatus();
            if (_ticks % 12 == 0 && (_skimPanel.IsVisible || _engine.SkimmerOn)) UpdateSkimmer();
        }

        private string? _lastLog;
        private DateTime _manualPitchUntil, _afcHold;
        private object? _lastPendingChars;
        private string _flash = "";
        private DateTime _flashUntil;
        private bool _flashError;
        private readonly ToggleButton _afc;
        private readonly ToggleButton _cluster;
        private readonly Button _update;
        private HfSunSdr.Update.UpdateInfo? _updateInfo;

        /// <summary>Controllo degli aggiornamenti su GitHub (in silenzio se la rete non risponde).</summary>
        private async void CheckForUpdate()
        {
            try
            {
                var u = await HfSunSdr.Update.UpdateCheck.CheckAsync(CreditsWindow.AppVersion);
                if (u == null) return;
                bool fresh = _updateInfo == null || _updateInfo.Version != u.Version;   // si avvisa una volta sola per versione
                _updateInfo = u;
                _update.Content = $"⬆ {u.Version.ToString(3)}";
                ToolTip.SetTip(_update, Lang.T($"È uscito {HfSunSdr.Brand.Name} {u.Version.ToString(3)}: clic per aprire la pagina della release e scegliere il file", $"{HfSunSdr.Brand.Name} {u.Version.ToString(3)} is out: click to open the release page and pick the file"));
                _update.IsVisible = true;
                if (!fresh) return;
                Flash(Lang.T($"Nuova versione {HfSunSdr.Brand.Name} {u.Version.ToString(3)}: clic su ⬆ in alto", $"New version {HfSunSdr.Brand.Name} {u.Version.ToString(3)}: click ⬆ at the top"), 8);
                Log(Lang.T($"Aggiornamento disponibile: {u.Tag} → {u.DownloadUrl}", $"Update available: {u.Tag} → {u.DownloadUrl}"));
            }
            catch (Exception ex) { Log(Lang.T("Controllo aggiornamenti non riuscito: ", "Update check failed: ") + ex.Message); }
        }
        private static readonly IBrush ClusterTextBrush = new SolidColorBrush(Color.FromRgb(90, 210, 255));
        private double _afcLast = double.NaN;
        private int _afcSame;

        /// <summary>
        /// Autocentratura: se il segnale decodificato sta fuori dal pitch di più di 8 Hz, in modo stabile per
        /// 0,8 s, la radio si sposta di quanto serve (VFO A); in CWL lo spostamento è al contrario.
        /// </summary>
        private async void AutoCenter()
        {
            var t = _engine.Tci;
            var rx = _engine.Receiver;
            if (!_s.AutoCenter || t == null || !t.Ready || !t.IsCw || t.Trx || DateTime.UtcNow < _afcHold) { _afcSame = 0; return; }
            double off = rx.DecodeHz - rx.PitchHz;
            if (Math.Abs(off) < 8 || rx.Decoder.SnrDb < 8) { _afcSame = 0; _afcLast = double.NaN; return; }
            _afcSame = !double.IsNaN(_afcLast) && Math.Abs(off - _afcLast) < 6 ? _afcSame + 1 : 0;
            _afcLast = off;
            if (_afcSame < 2) return;
            _afcSame = 0; _afcLast = double.NaN;
            _afcHold = DateTime.UtcNow.AddSeconds(1.5);
            rx.SetPitch(rx.PitchHz);   // il decodificatore torna sul pitch: il segnale ci arriva con la radio
            SelfQsy(); await t.SetFreqAAsync(t.FreqA + (long)Math.Round(t.IsCwLower ? -off : off));
        }

        private void SaveRecording()
        {
            try
            {
                var a = _engine.Receiver.LastAudio(60);
                if (a.Length < 8000) { Log(Lang.T("Niente da registrare: manca l'audio della radio", "Nothing to record: no audio from the radio")); return; }
                string dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), HfSunSdr.Brand.DocsFolder);
                System.IO.Directory.CreateDirectory(dir);
                long qrg = _engine.Tci?.FreqA ?? 0;
                string path = System.IO.Path.Combine(dir, $"rx-{DateTime.Now:yyyyMMdd-HHmmss}-{qrg / 1000.0:0.00}kHz-pitch{_engine.Receiver.PitchHz:0}.wav".Replace(',', '.'));
                HfSunSdr.Dsp.WavFile.WriteMono16(path, a, HfSunSdr.Dsp.CwReceiver.Rate);
                Log(Lang.T($"Registrato: {path}", $"Recorded: {path}"));
                _flash = Lang.T($"Salvato in Documenti › {HfSunSdr.Brand.Name}: ", $"Saved in Documents › {HfSunSdr.Brand.Name}: ") + System.IO.Path.GetFileName(path);
                _flashUntil = DateTime.UtcNow.AddSeconds(8);
                _status.Text = _flash;
            }
            catch (Exception ex) { Log(Lang.T("Registrazione non riuscita: ", "Recording failed: ") + ex.Message); }
        }

        /// <summary>Pitch preso dalla radio: si segue se cambia di almeno 8 Hz.</summary>
        private void AutoPitch()
        {
            if (!_s.AutoPitch || DateTime.UtcNow < _manualPitchUntil) return;
            var p = _engine.RadioPitch(out string src);
            if (p is not double hz || Math.Abs(hz - _engine.Receiver.PitchHz) < 8) return;
            _s.PitchHz = hz;
            _engine.Receiver.SetPitch(hz);
            _wf.PitchHz = hz;
            Log($"Pitch {hz:0} Hz ({src})");
            _dirty = true;
        }

        /// <summary>
        /// 599 sul panorama di ExpertSDR3: «599-NOMINATIVO» rosso per l'ultimo e arancione per il penultimo. I vecchi si
        /// tolgono; con l'opzione spenta si tolgono tutti.
        /// </summary>
        private void Send599Spots()
        {
            var t = _engine.Tci;
            if (t == null || !t.Ready) return;
            foreach (var old in _sent599) _ = t.SpotDeleteAsync(old);
            _sent599.Clear();
            if (!AppSettings.InExpert(_s.Where599)) return;
            for (int i = 0; i < _reports.Count; i++)
            {
                string label = "599-" + (string.IsNullOrEmpty(_reports[i].call) ? (i + 1).ToString(CultureInfo.InvariantCulture) : _reports[i].call);
                _ = t.SpotAsync(label, _reports[i].hz, i == 0 ? _s.Spot599LastColor : _s.Spot599PrevColor, i == 0 ? Lang.T("ultimo 599", "last 599") : Lang.T("penultimo 599", "previous 599"));
                _sent599.Add(label);
            }
        }

        /// <summary>Frecce del 599 nella striscia (se si vedono su SunKey) e spot su ExpertSDR3 (se scelto).</summary>
        private void Show599()
        {
            _strip.Reports.Clear();
            if (AppSettings.InSunKey(_s.Where599)) _strip.Reports.AddRange(_reports);
            _strip.InvalidateVisual();
            Send599Spots();
        }

        /// <summary>Dopo le impostazioni: toglie da ExpertSDR3 gli spot che non ci devono più stare e rimette il resto.</summary>
        private void ApplySpotPlaces()
        {
            if (!AppSettings.InExpert(_s.SpotsWhere) && _engine.Tci is { Ready: true } t)
                foreach (var call in _spotted.Values.Distinct()) _ = t.SpotDeleteAsync(call);
            _spotted.Clear();
            Show599();
            UpdateLabels();
        }

        /// <summary>Nuovo 599: diventa l'ultimo; il precedente diventa il penultimo (se su un'altra frequenza).</summary>
        private void On599(long hz, string call)
        {
            if (_reports.Count > 0 && Math.Abs(_reports[0].hz - hz) < 80) _reports[0] = (hz, call, DateTime.UtcNow);
            else
            {
                _reports.Insert(0, (hz, call, DateTime.UtcNow));
                if (_reports.Count > 2) _reports.RemoveAt(2);
            }
            Show599();
            _strip.InvalidateVisual();
        }

        private void UpdateStatus()
        {
            var t = _engine.Tci;
            while (_engine.LogLines.TryDequeue(out var l)) _lastLog = l;
            if (t == null)
            {
                if (DateTime.UtcNow < _flashUntil) _status.Text = _flash;
                else _status.Text = Lang.T("Radio scollegata (tasto Collega)", "Radio disconnected (Connect button)");
                _dot.Background = Brushes.Gray;
                ToolTip.SetTip(_dot, Lang.T("Scollegato", "Disconnected"));
                return;
            }
            var d = _engine.Receiver.Decoder;
            WatchXit(t);
            if (_flashError && DateTime.UtcNow >= _flashUntil) { _flashError = false; _status.ClearValue(TextBlock.ForegroundProperty); }
            if (DateTime.UtcNow < _flashUntil) _status.Text = _flash;
            else if (t.Ready)
            {
                string mode = t.Modulation.ToUpperInvariant();
                _status.Text = $"{Qrg(t.FreqA)} {mode}{(t.Split ? " SPLIT" : "")}{(t.Trx ? " TX" : "")}";
                ToolTip.SetTip(_status, $"{t.Device} via {t.LinkName} {t.Endpoint}" + (t.Split ? Lang.T($" · TX su {Qrg(t.FreqB)}", $" · TX on {Qrg(t.FreqB)}") : ""));
                _dot.Background = t.Trx ? Brushes.Red : t.IsCw ? Brushes.LimeGreen : Brushes.Orange;
                ToolTip.SetTip(_dot, t.IsCw ? Lang.T("Collegato, modo CW", "Connected, CW mode") : Lang.T("Collegato: per decodificare metti la radio in CW", "Connected: put the radio in CW to decode"));
            }
            else
            {
                _status.Text = t.Connected ? Lang.T($"{t.LinkName} collegato, attendo la radio", $"{t.LinkName} connected, waiting for the radio") : Lang.T($"{t.LinkName} {t.Endpoint} non raggiungibile", $"{t.LinkName} {t.Endpoint} not reachable");
                _dot.Background = t.Connected ? Brushes.Orange : Brushes.Gray;
                ToolTip.SetTip(_dot, _lastLog ?? t.Status);
            }
            // con un segnale: velocità, rapporto linea/punto misurato e S/N (il pitch passa nel suggerimento)
            string ratio = d.DashRatio.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',');
            _rxInfo.Text = d.SnrDb > 6 ? $"{d.Wpm:0} WPM {ratio}:1 {d.SnrDb:0} dB" : $"{_engine.Receiver.PitchHz:0} Hz";
            ToolTip.SetTip(_rxInfo, (_engine.DeepActive ? Lang.T("Decodifica DeepCW", "DeepCW decoding") : Lang.T("Decodifica classica", "Classic decoding")) + Lang.T($" · pitch {_engine.Receiver.PitchHz:0} Hz, segnale a {_engine.Receiver.DecodeHz:0} Hz · linea/punto {ratio}:1 (si adatta da 2:1 a 4:1), peso {d.Weight * 100:+0;-0;0} %", $" · pitch {_engine.Receiver.PitchHz:0} Hz, signal at {_engine.Receiver.DecodeHz:0} Hz · dash/dot {ratio}:1 (adapts from 2:1 to 4:1), weight {d.Weight * 100:+0;-0;0} %"));
        }

        /// <summary>
        /// Nominativi sulla cascata: quelli del cluster (se acceso) e quelli decodificati (skimmer e decodificatore
        /// principale), alla loro frequenza audio = pitch ± (frequenza − VFO A).
        /// </summary>
        private void UpdateLabels()
        {
            _wf.Labels.Clear();
            var tci = _engine.Tci;
            long dial = tci?.FreqA ?? 0;
            if (dial > 0)
            {
                double pitch = _engine.Receiver.PitchHz;
                int sign = tci!.IsCwLower ? -1 : 1;
                double Audio(long hz) => pitch + sign * (hz - dial);
                long span = (long)(HWaterfall.MaxHz - HWaterfall.MinHz);
                if (_s.ClusterOn && _engine.Cluster is { } cl)
                    foreach (var sp in cl.Spots(dial - span, dial + span))
                    {
                        double a = Audio(sp.FrequencyHz);
                        if (a >= HWaterfall.MinHz && a <= HWaterfall.MaxHz) _wf.Labels.Add((a, sp.Call, true));
                    }
                bool show = AppSettings.InSunKey(_s.SpotsWhere);
                if (_engine.Skimmer is { } sk)
                    foreach (var c in sk.Channels)
                    {
                        double a = Audio(c.FrequencyHz);
                        if (a < HWaterfall.MinHz || a > HWaterfall.MaxHz) continue;
                        if (show && Callsign.Find(c.Text, _engine.Calls) is { } call) _wf.Labels.Add((a, call, false));
                    }
            }
            // il decodificatore principale: l'ultimo nominativo nel testo recente, sul segnale che sta seguendo
            int n = Math.Min(_rxText.Length, 160);
            if (n > 0 && AppSettings.InSunKey(_s.SpotsWhere) && Callsign.Find(_rxText.ToString(_rxText.Length - n, n), _engine.Calls) is { } mine
                && !_wf.Labels.Any(l => !l.cluster && l.call == mine))
                _wf.Labels.Add((_engine.Receiver.DecodeHz, mine, false));
            if (_decodePanel.IsVisible) _wf.InvalidateVisual();
        }

        private void UpdateSkimmer()
        {
            var sk = _engine.Skimmer;
            if (sk == null) { _skimInfo.Text = _engine.Tci?.Ready == true ? Lang.T("attendo il flusso IQ…", "waiting for the IQ stream…") : Lang.T("radio non collegata", "radio not connected"); return; }
            var chans = sk.Channels;
            var seen = new HashSet<int>();
            foreach (var c in chans)
            {
                if (c.CharCount < 3) continue;   // niente righe per i segnali che non hanno ancora dato testo
                seen.Add(c.Id);
                if (!_rowById.TryGetValue(c.Id, out var r))
                {
                    r = new SkimmerRow { Id = c.Id };
                    _rowById[c.Id] = r;
                    int pos = 0;
                    while (pos < _rows.Count && _rows[pos].FrequencyHz < c.FrequencyHz) pos++;
                    _rows.Insert(pos, r);
                }
                r.FrequencyHz = c.FrequencyHz;
                r.Freq = Qrg(c.FrequencyHz);
                string text = c.Text.Trim();
                string? call = Callsign.Find(text, _engine.Calls);
                r.Call = call ?? "";
                r.Wpm = c.Wpm.ToString("0", CultureInfo.InvariantCulture);
                r.Text = text.Length > 60 ? text[^60..] : text;
                r.FullText = text;
                if (call != null) _engine.SpotServer?.Spot(c.FrequencyHz, call, c.SnrDb, c.Wpm, text.Contains("CQ"));
                if (call != null && AppSettings.InExpert(_s.SpotsWhere) && _engine.Tci?.Ready == true && (!_spotted.TryGetValue(c.Id, out var sc) || sc != call))
                {
                    // il nominativo si completa man mano (IK0A → IK0ABC): lo spot parziale si toglie
                    if (sc != null && !_spotted.Where(kv => kv.Key != c.Id).Any(kv => kv.Value == sc)) _ = _engine.Tci.SpotDeleteAsync(sc);
                    _spotted[c.Id] = call;
                    _ = _engine.Tci.SpotAsync(call, c.FrequencyHz, _s.SpotColor, $"{c.Wpm:0}WPM");
                }
            }
            for (int i = _rows.Count - 1; i >= 0; i--)
                if (!seen.Contains(_rows[i].Id)) { _rowById.Remove(_rows[i].Id); _spotted.Remove(_rows[i].Id); _rows.RemoveAt(i); }
            // frecce 599 nell'elenco e striscia della banda
            bool arrows = AppSettings.InSunKey(_s.Where599);
            foreach (var r in _rows)
            {
                r.Mark1 = arrows && _reports.Count > 0 && Math.Abs(_reports[0].hz - r.FrequencyHz) < 80 ? "▶" : "";
                r.Mark2 = arrows && r.Mark1 == "" && _reports.Count > 1 && Math.Abs(_reports[1].hz - r.FrequencyHz) < 80 ? "▶" : "";
            }
            _strip.Stations.Clear();
            foreach (var c in chans) _strip.Stations.Add((c.FrequencyHz, ""));
            _strip.ClusterSpots.Clear();
            if (_s.ClusterOn && _engine.Cluster is { } cl)
                foreach (var sp in cl.Spots(sk.CenterHz - sk.SampleRate / 2, sk.CenterHz + sk.SampleRate / 2)) _strip.ClusterSpots.Add((sp.FrequencyHz, sp.Call));
            if (_engine.LastSkimmerRow is { } row) _strip.SetSpectrum(row, sk.CenterHz, sk.SampleRate);
            if (_engine.Tci is { } tci) { _strip.VfoA = tci.FreqA; _strip.VfoB = tci.FreqB; _strip.Split = tci.Split; }
            _strip.InvalidateVisual();
            int logs = _engine.SpotServer?.ClientCount ?? 0;
            int deepN = sk.DeepChannelCount;
            _skimInfo.Text = Lang.T($"{_rows.Count} stazioni · {sk.SampleRate / 1000} kHz · {chans.Count} segnali", $"{_rows.Count} stations · {sk.SampleRate / 1000} kHz · {chans.Count} signals") + (deepN > 0 ? $" ({deepN} DeepCW)" : "") + (logs > 0 ? Lang.T($" · {logs} log collegati", $" · {logs} loggers connected") : "");
        }

        private static string Qrg(long hz) => hz <= 0 ? "—" : (hz / 1000.0).ToString("0.00", CultureInfo.InvariantCulture);
    }
}
