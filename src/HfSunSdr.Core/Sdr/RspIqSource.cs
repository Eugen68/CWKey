// HF-Sun-SDR — decodificatore e keyer CW per SunSDR2 DX via TCI
// Copyright (C) 2026 IZ0JNY
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using HfSunSdr.Rig;

namespace HfSunSdr.Sdr
{
    /// <summary>Impostazioni del ricevitore SDRplay.</summary>
    public sealed record RspOptions
    {
        /// <summary>Stato LNA (0 = massimo guadagno; RSP1A in HF 0…6).</summary>
        public int Lna { get; init; } = 3;
        /// <summary>Riduzione di guadagno IF in dB (20…59).</summary>
        public int GainReductionDb { get; init; } = 40;
        /// <summary>AGC della API (50 Hz) invece del guadagno fisso.</summary>
        public bool Agc { get; init; }
        /// <summary>Correzione del quarzo in ppm.</summary>
        public double Ppm { get; init; }
        /// <summary>Filtri notch per le stazioni AM/FM broadcast (RSP1A/RSP1B).</summary>
        public bool BroadcastNotch { get; init; }
        /// <summary>Numero di serie del ricevitore (vuoto = il primo trovato).</summary>
        public string Serial { get; init; } = "";
    }

    /// <summary>
    /// IQ direttamente da un ricevitore SDRplay (RSP1A e gli altri RSP) con la SDRplay API 3.x, senza SDRuno né cavo
    /// audio virtuale. Il ricevitore lavora a 3,072 o 6,144 MHz, la API divide per 32 (96 o 192 kHz) e per 48 kHz
    /// qui si divide ancora per 2. La frequenza si cambia con <see cref="Tune"/>.
    /// </summary>
    public sealed unsafe class RspIqSource : ITunableIqSource
    {
        private readonly object _lock = new();
        private readonly int _outRate;
        private readonly int _apiRate;
        private readonly HalfbandDecimator? _half;
        private RspOptions _opt;
        private readonly SdrPlayApi.StreamCallback _streamCb;
        private readonly SdrPlayApi.EventCallback _eventCb;
        private readonly SdrPlayApi.StreamCallback _streamBCb;
        private SdrPlayApi.DeviceT* _device;
        private IntPtr _dev;
        private SdrPlayApi.DeviceParamsT* _params;
        private bool _selected, _running;

        /// <summary>
        /// La SDRplay API si apre una volta sola e resta aperta finché il programma lavora: chiuderla (sdrplay_api_Close)
        /// e riaprirla subito dopo, come succede a ogni nuovo collegamento con la radio, manda la API 3.08 in
        /// AccessViolation (non intercettabile, il programma si chiude). Aperture e rilasci passano uno alla volta.
        /// </summary>
        private static readonly object ApiLock = new();
        private static bool _apiOpen;
        /// <summary>Il servizio è caduto mentre la API era aperta: alla prossima apertura la si riapre.</summary>
        private static bool _apiStale;

        private static Exception ServiceDown() => new InvalidOperationException(Lang.T(
            "SDRplay API Service fermo e non si avvia (Servizi di Windows › SDRplay API Service › Avvia)",
            "SDRplay API Service is stopped and does not start (Windows Services › SDRplay API Service › Start)"));
        private static float _apiVersion;
        private float[] _buf = new float[8192];

        public event Action<float[], int, int>? Iq;
        public event Action<string>? Log;
        /// <summary>
        /// Dopo l'avvio: (riga breve per l'operatore, dettaglio dei parametri per il file di registro). I valori sono
        /// quelli che il ricevitore usa davvero, non quelli di prima dell'avvio.
        /// </summary>
        public event Action<string, string>? Started;
        public string Name { get; private set; } = "SDRplay";
        public long CenterHz { get; private set; }
        public float ApiVersion { get; private set; }
        /// <summary>API più nuova della 3.15: si usa, ma solo se i valori letti hanno senso (<see cref="LayoutLooksRight"/>).</summary>
        public bool UntestedApi { get; private set; }
        public int HwVer { get; private set; }
        public string Serial { get; private set; } = "";
        public long Samples { get; private set; }
        /// <summary>All'apertura il servizio della SDRplay API era fermo ed è stato avviato da qui.</summary>
        public bool StartedService { get; private set; }

        // stato del sovraccarico del ricevitore che lavora (statico: c'è un solo SDRplay aperto per volta)
        private static int _runningCount;
        /// <summary>Un ricevitore SDRplay sta mandando l'IQ.</summary>
        public static bool AnyRunning => Volatile.Read(ref _runningCount) > 0;
        /// <summary>Il ricevitore è in sovraccarico adesso (dalla API: «rilevato» finché non arriva «corretto»).</summary>
        public static bool Overloaded { get; private set; }
        private static long _overloadCount;
        /// <summary>Sovraccarichi rilevati dall'avvio del programma (per l'LNA automatico).</summary>
        public static long OverloadCount => Interlocked.Read(ref _overloadCount);
        /// <summary>Ultimo sovraccarico (rilevato o appena finito), UTC; MinValue se mai.</summary>
        public static DateTime LastOverloadUtc { get; private set; } = DateTime.MinValue;

        /// <param name="rate">Frequenza dell'IQ: 48000, 96000 o 192000.</param>
        public RspIqSource(int rate, long centerHz, RspOptions? options = null)
        {
            _opt = options ?? new RspOptions();
            _outRate = rate >= 192000 ? 192000 : rate >= 96000 ? 96000 : 48000;
            _apiRate = _outRate == 48000 ? 96000 : _outRate;
            if (_outRate == 48000) _half = new HalfbandDecimator();
            CenterHz = centerHz;
            _streamCb = OnStream;
            _streamBCb = (_, _, _, _, _, _) => { };
            _eventCb = OnEvent;
            Open();
        }

        public int SampleRate => _outRate;

        private void Open()
        {
            lock (ApiLock) OpenLocked();
        }

        private void OpenLocked()
        {
            // la API era già aperta ma il servizio è caduto dopo (o è fermo adesso): la vecchia apertura parla con
            // un servizio che non c'è più. Si avvia il servizio, poi si chiude e si riapre la API, senza ApiVersion
            // (dopo una riapertura va in AccessViolation; la versione è già nota).
            if (_apiOpen && (_apiStale || SdrPlayService.IsStopped()))
            {
                if (SdrPlayService.IsStopped())
                {
                    StartedService = true;
                    if (!SdrPlayService.TryStart()) throw ServiceDown();
                }
                try { SdrPlayApi.sdrplay_api_Close(); } catch { }
                SdrPlayApi.Check(SdrPlayApi.sdrplay_api_Open(), "Open");
                _apiStale = false;
            }
            if (!_apiOpen)
            {
                try
                {
                    int e = SdrPlayApi.sdrplay_api_Open();
                    if (e != 0 && SdrPlayService.IsStopped())
                    {
                        // il servizio della API è fermo (di solito dopo che è caduto): lo si avvia e si riprova
                        StartedService = true;
                        if (!SdrPlayService.TryStart()) throw ServiceDown();
                        e = SdrPlayApi.sdrplay_api_Open();
                    }
                    SdrPlayApi.Check(e, "Open");
                }
                catch (DllNotFoundException)
                {
                    throw new InvalidOperationException(Lang.T("SDRplay API non trovata: installa «SDRplay API 3.x» (sdrplay.com)", "SDRplay API not found: install \"SDRplay API 3.x\" (sdrplay.com)"));
                }
                _apiOpen = true;
                SdrPlayApi.sdrplay_api_ApiVersion(out _apiVersion);
            }
            try
            {
                ApiVersion = _apiVersion;
                // le strutture sono quelle della 3.07…3.15: una API più vecchia o di un'altra serie non si usa
                bool usable = SdrPlayApi.VersionUsable(_apiVersion, out bool untested);
                if (_apiVersion > 0 && !usable)
                    throw new InvalidOperationException(Lang.T(
                        $"SDRplay API {_apiVersion:0.00} non adatta: serve la 3.07 o più nuova della serie 3.x (sdrplay.com)",
                        $"SDRplay API {_apiVersion:0.00} not suitable: 3.07 or newer of the 3.x series is needed (sdrplay.com)"));
                else UntestedApi = _apiVersion > 0 && untested;
                _device = (SdrPlayApi.DeviceT*)NativeMemory.AllocZeroed((nuint)(sizeof(SdrPlayApi.DeviceT) * 16));
                SdrPlayApi.sdrplay_api_LockDeviceApi();
                try
                {
                    // errore qui o alla scelta del ricevitore: forse la API parla ancora con un servizio caduto e
                    // riavviato da Windows; al prossimo tentativo la si riapre
                    int ge = SdrPlayApi.sdrplay_api_GetDevices(_device, out uint n, 16);
                    if (ge != 0) _apiStale = true;
                    SdrPlayApi.Check(ge, "GetDevices");
                    if (n == 0) throw new InvalidOperationException(Lang.T("nessun ricevitore SDRplay collegato (o è aperto da un altro programma, per esempio SDRuno)", "no SDRplay receiver connected (or it is open in another program, e.g. SDRuno)"));
                    int pick = 0;
                    for (int i = 0; i < n; i++)
                        if (_opt.Serial.Length > 0 && SdrPlayApi.SerialOf(_device + i) == _opt.Serial) pick = i;
                    if (pick != 0) _device[0] = _device[pick];
                    _device->tuner = SdrPlayApi.TunerA;
                    int se = SdrPlayApi.sdrplay_api_SelectDevice(_device);
                    if (se != 0) _apiStale = true;
                    SdrPlayApi.Check(se, "SelectDevice");
                    _selected = true;
                }
                finally { SdrPlayApi.sdrplay_api_UnlockDeviceApi(); }
                HwVer = _device->hwVer;
                Serial = SdrPlayApi.SerialOf(_device);
                Name = $"SDRplay {SdrPlayApi.Model(HwVer)} {Serial}".Trim();
                _dev = _device->dev;
                SdrPlayApi.Check(SdrPlayApi.sdrplay_api_GetDeviceParams(_dev, out IntPtr par), "GetDeviceParams");
                _params = (SdrPlayApi.DeviceParamsT*)par;
                if (_params == null) throw new InvalidOperationException("SDRplay: GetDeviceParams vuoto");
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private SdrPlayApi.DevParamsT* DevParams => _params == null ? null : _params->devParams;
        private SdrPlayApi.RxChannelParamsT* RxA => _params == null ? null : _params->rxChannelA;

        /// <summary>Valori letti dalla API prima di cambiarli: servono a controllare che le strutture combacino.</summary>
        /// <summary>Attenuazione dell'LNA dell'RSP1A sotto 60 MHz, in dB, per stato 0…6 (dati SDRplay).</summary>
        private static readonly int[] Rsp1aLnaHfDb = { 0, 6, 12, 18, 37, 42, 61 };

        /// <summary>Attenuazione in dB di uno stato LNA alla frequenza di adesso; −1 se non nota per questo modello.</summary>
        public int LnaDb(int lna) => HwVer is SdrPlayApi.Rsp1a or SdrPlayApi.Rsp1b && CenterHz < 60_000_000 && lna >= 0 && lna < Rsp1aLnaHfDb.Length ? Rsp1aLnaHfDb[lna] : -1;

        /// <summary>«LNA 5 (−42 dB) · riduzione di guadagno 40 dB · AGC spento»: quello che il ricevitore usa adesso.</summary>
        public string GainSummary()
        {
            var rx = RxA;
            if (rx == null) return "";
            int lna = rx->tunerParams.gain.LNAstate, gr = rx->tunerParams.gain.gRdB;
            bool agc = rx->ctrlParams.agc.enable != SdrPlayApi.AgcDisable;
            int db = LnaDb(lna);
            string lnaDb = db >= 0 ? $" (−{db} dB)" : "";
            return Lang.T($"SDRplay: LNA {lna}{lnaDb} · riduzione di guadagno {gr} dB · AGC {(agc ? "acceso" : "spento")}",
                          $"SDRplay: LNA {lna}{lnaDb} · gain reduction {gr} dB · AGC {(agc ? "on" : "off")}");
        }

        public string Describe()
        {
            var dp = DevParams; var rx = RxA;
            var sb = new StringBuilder();
            sb.AppendLine($"API {ApiVersion:0.00} (structs {SdrPlayApi.ApiMin:0.00}…{SdrPlayApi.ApiMaxKnown:0.00}{(UntestedApi ? ", newer API not tested: values checked" : "")}), {Name}, hwVer {HwVer}");
            if (dp != null) sb.AppendLine($"devParams: fsHz {dp->fsFreq.fsHz:0}  ppm {dp->ppm:0.00}  rfNotch {dp->rsp1aParams.rfNotchEnable}  dabNotch {dp->rsp1aParams.rfDabNotchEnable}");
            if (rx != null)
                sb.AppendLine($"rxChannelA: bwType {rx->tunerParams.bwType}  ifType {rx->tunerParams.ifType}  loMode {rx->tunerParams.loMode}  " +
                    $"gRdB {rx->tunerParams.gain.gRdB}  LNA {rx->tunerParams.gain.LNAstate}  rfHz {rx->tunerParams.rfFreq.rfHz:0}  " +
                    $"DC {rx->ctrlParams.dcOffset.DCenable}/{rx->ctrlParams.dcOffset.IQenable}  dec {rx->ctrlParams.decimation.enable}x{rx->ctrlParams.decimation.decimationFactor}  agc {rx->ctrlParams.agc.enable} {rx->ctrlParams.agc.setPoint_dBfs} dBfs");
            return sb.ToString().TrimEnd();
        }

        /// <summary>
        /// Controlla che i valori predefiniti letti abbiano senso (fs di qualche MHz, banda e frequenza plausibili):
        /// se no le strutture della API installata non sono quelle attese e non si scrive niente.
        /// </summary>
        public bool LayoutLooksRight(out string why)
        {
            var dp = DevParams; var rx = RxA;
            why = "";
            if (dp == null || rx == null) { why = "puntatori vuoti"; return false; }
            double fs = dp->fsFreq.fsHz;
            double rf = rx->tunerParams.rfFreq.rfHz;
            int bw = rx->tunerParams.bwType, ift = rx->tunerParams.ifType;
            int gr = rx->tunerParams.gain.gRdB;
            if (!(fs >= 1e6 && fs <= 11e6)) why += $" fsHz={fs}";
            if (!(rf >= 1e3 && rf <= 2.1e9)) why += $" rfHz={rf}";
            if (bw is not (200 or 300 or 600 or 1536 or 5000 or 6000 or 7000 or 8000)) why += $" bwType={bw}";
            if (ift is not (0 or 450 or 1620 or 2048)) why += $" ifType={ift}";
            if (gr is < 0 or > 80) why += $" gRdB={gr}";
            why = why.Trim();
            return why.Length == 0;
        }

        public void Start()
        {
            lock (_lock)
            {
                if (_running || _dev == IntPtr.Zero) return;
                if (!LayoutLooksRight(out var why))
                    throw new InvalidOperationException($"SDRplay API {ApiVersion:0.00}: strutture diverse da quelle attese ({why})");
                var dp = DevParams; var rx = RxA;
                dp->fsFreq.fsHz = _apiRate * 32.0;
                dp->ppm = _opt.Ppm;
                if (HwVer is SdrPlayApi.Rsp1a or SdrPlayApi.Rsp1b)
                {
                    dp->rsp1aParams.rfNotchEnable = (byte)(_opt.BroadcastNotch ? 1 : 0);
                    dp->rsp1aParams.rfDabNotchEnable = (byte)(_opt.BroadcastNotch ? 1 : 0);
                }
                rx->tunerParams.bwType = SdrPlayApi.BwType200k;
                rx->tunerParams.ifType = SdrPlayApi.IfZero;
                rx->tunerParams.rfFreq.rfHz = CenterHz;
                rx->tunerParams.gain.LNAstate = (byte)Math.Clamp(_opt.Lna, 0, 9);
                rx->tunerParams.gain.gRdB = Math.Clamp(_opt.GainReductionDb, 20, 59);
                rx->ctrlParams.dcOffset.DCenable = 1;
                rx->ctrlParams.dcOffset.IQenable = 1;
                rx->ctrlParams.decimation.enable = 1;
                rx->ctrlParams.decimation.decimationFactor = 32;
                rx->ctrlParams.decimation.wideBandSignal = 1;
                rx->ctrlParams.agc.enable = _opt.Agc ? SdrPlayApi.Agc50Hz : SdrPlayApi.AgcDisable;
                rx->ctrlParams.agc.setPoint_dBfs = -30;

                var cb = new SdrPlayApi.CallbackFns
                {
                    StreamACbFn = Marshal.GetFunctionPointerForDelegate(_streamCb),
                    StreamBCbFn = Marshal.GetFunctionPointerForDelegate(_streamBCb),
                    EventCbFn = Marshal.GetFunctionPointerForDelegate(_eventCb),
                };
                SdrPlayApi.Check(SdrPlayApi.sdrplay_api_Init(_dev, &cb, IntPtr.Zero), "Init");
                _running = true;
                Interlocked.Increment(ref _runningCount);
                Overloaded = false;
            }
            try { Started?.Invoke(GainSummary(), Describe()); } catch { }
        }

        public void Stop()
        {
            lock (_lock)
            {
                if (!_running) return;
                _running = false;
                Interlocked.Decrement(ref _runningCount);
                Overloaded = false;
                // servizio caduto: le chiamate alla API aspetterebbero decine di secondi una risposta che non arriva
                if (SdrPlayService.IsStopped()) _apiStale = true;
                else SdrPlayApi.sdrplay_api_Uninit(_dev);
            }
        }

        /// <summary>
        /// Stato LNA più alto per questo ricevitore alla frequenza di adesso (RSP1: 0…3; RSP1A/RSP1B sotto 60 MHz: 0…6,
        /// sopra 0…9; gli altri modelli: 0…9).
        /// </summary>
        public int MaxLna => HwVer switch
        {
            SdrPlayApi.Rsp1 => 3,
            SdrPlayApi.Rsp1a or SdrPlayApi.Rsp1b => CenterHz < 60_000_000 ? 6 : 9,
            _ => 9,
        };

        /// <summary>Impostazioni in uso (le ultime passate al costruttore o a <see cref="ApplyOptions"/>).</summary>
        public RspOptions Options => _opt;

        /// <summary>
        /// LNA, riduzione di guadagno, AGC, ppm e notch cambiati mentre il ricevitore lavora (sdrplay_api_Update),
        /// senza fermarlo: niente riapertura della radio né dell'IQ. Il numero di serie non si cambia qui.
        /// Restituisce la riga «SDRplay: LNA … · …» con i valori ora in uso (vuota se il ricevitore non è aperto).
        /// </summary>
        public string ApplyOptions(RspOptions o)
        {
            string summary;
            lock (_lock)
            {
                var old = _opt;
                _opt = o with { Serial = old.Serial };
                if (_dev == IntPtr.Zero) return "";
                var dp = DevParams; var rx = RxA;
                if (dp == null || rx == null) return "";
                int reason = 0;
                if (o.Lna != old.Lna || o.GainReductionDb != old.GainReductionDb)
                {
                    rx->tunerParams.gain.LNAstate = (byte)Math.Clamp(o.Lna, 0, 9);
                    rx->tunerParams.gain.gRdB = Math.Clamp(o.GainReductionDb, 20, 59);
                    reason |= SdrPlayApi.UpdateTunerGr;
                }
                if (o.Agc != old.Agc)
                {
                    rx->ctrlParams.agc.enable = o.Agc ? SdrPlayApi.Agc50Hz : SdrPlayApi.AgcDisable;
                    reason |= SdrPlayApi.UpdateCtrlAgc;
                    // AGC spento: si torna al guadagno scelto, non a quello lasciato dall'AGC
                    if (!o.Agc)
                    {
                        rx->tunerParams.gain.LNAstate = (byte)Math.Clamp(o.Lna, 0, 9);
                        rx->tunerParams.gain.gRdB = Math.Clamp(o.GainReductionDb, 20, 59);
                        reason |= SdrPlayApi.UpdateTunerGr;
                    }
                }
                if (o.Ppm != old.Ppm)
                {
                    dp->ppm = o.Ppm;
                    reason |= SdrPlayApi.UpdateDevPpm;
                }
                if (o.BroadcastNotch != old.BroadcastNotch && HwVer is SdrPlayApi.Rsp1a or SdrPlayApi.Rsp1b)
                {
                    dp->rsp1aParams.rfNotchEnable = (byte)(o.BroadcastNotch ? 1 : 0);
                    dp->rsp1aParams.rfDabNotchEnable = (byte)(o.BroadcastNotch ? 1 : 0);
                    reason |= SdrPlayApi.UpdateRsp1aRfNotch | SdrPlayApi.UpdateRsp1aDabNotch;
                }
                if (reason != 0 && _running)
                {
                    int e = SdrPlayApi.sdrplay_api_Update(_dev, SdrPlayApi.TunerA, reason, 0);
                    if (e != 0) throw new InvalidOperationException($"SDRplay Update: {SdrPlayApi.Error(e)}");
                    Overloaded = false;
                }
                summary = GainSummary();
            }
            return summary;
        }

        /// <summary>Sposta il ricevitore (anche mentre lavora).</summary>
        public void Tune(long hz)
        {
            if (hz <= 0) return;
            lock (_lock)
            {
                CenterHz = hz;
                if (_dev == IntPtr.Zero) return;
                RxA->tunerParams.rfFreq.rfHz = hz;
                if (_running)
                {
                    int e = SdrPlayApi.sdrplay_api_Update(_dev, SdrPlayApi.TunerA, SdrPlayApi.UpdateTunerFrf, 0);
                    if (e != 0) Note($"SDRplay: frequenza non cambiata ({SdrPlayApi.Error(e)})");
                }
            }
        }

        private void OnStream(short* xi, short* xq, IntPtr parameters, uint numSamples, uint reset, IntPtr context)
        {
            try
            {
                int n = (int)numSamples;
                if (n <= 0) return;
                if (reset != 0) _half?.Reset();
                if (_buf.Length < 2 * n) _buf = new float[4 * n];
                const float k = 1f / 32768f;
                for (int i = 0; i < n; i++) { _buf[2 * i] = xi[i] * k; _buf[2 * i + 1] = xq[i] * k; }
                if (_half != null) n = _half.Process(_buf, n);
                Samples += n;
                if (n > 0) Iq?.Invoke(_buf, n, _outRate);
            }
            catch (Exception ex) { Once(ref _streamError, "SDRplay stream", ex); }
        }

        private void OnEvent(int eventId, int tuner, IntPtr parameters, IntPtr context)
        {
            try
            {
                if (eventId == SdrPlayApi.EventPowerOverloadChange)
                {
                    // la API aspetta la conferma, poi continua
                    SdrPlayApi.sdrplay_api_Update(_dev, SdrPlayApi.TunerA, SdrPlayApi.UpdateCtrlOverloadMsgAck, 0);
                    // parametri dell'evento: il primo int dice 0 = sovraccarico rilevato, 1 = corretto
                    int kind = parameters != IntPtr.Zero ? Marshal.ReadInt32(parameters) : 0;
                    LastOverloadUtc = DateTime.UtcNow;
                    Overloaded = kind == 0;
                    if (kind != 0) return;
                    Interlocked.Increment(ref _overloadCount);
                    Note(Lang.T("SDRplay: segnale troppo forte (sovraccarico): aumenta la riduzione di guadagno o l'LNA", "SDRplay: signal too strong (overload): increase the gain reduction or LNA state"));
                }
                else if (eventId == SdrPlayApi.EventDeviceRemoved)
                    Note(Lang.T("SDRplay: ricevitore scollegato", "SDRplay: receiver unplugged"));
            }
            catch (Exception ex) { Once(ref _eventError, "SDRplay event", ex); }
        }

        private int _streamError, _eventError;

        /// <summary>Errore nelle chiamate della API (thread del ricevitore): scritto la prima volta, poi più.</summary>
        private void Once(ref int flag, string where, Exception ex)
        {
            if (Interlocked.Exchange(ref flag, 1) != 0) return;
            try { Log?.Invoke($"{where}: {ex.GetType().Name}: {ex.Message}"); } catch { }
        }

        private DateTime _lastNote;
        private void Note(string s)
        {
            if ((DateTime.UtcNow - _lastNote).TotalSeconds < 10) return;
            _lastNote = DateTime.UtcNow;
            try { Log?.Invoke(s); } catch { }
        }

        public void Dispose()
        {
            lock (ApiLock)
            {
            try { Stop(); } catch { }
            lock (_lock)
            {
                if (_selected && _device != null && SdrPlayService.IsStopped()) _apiStale = true;
                else if (_selected && _device != null)
                {
                    try
                    {
                        SdrPlayApi.sdrplay_api_LockDeviceApi();
                        int e = SdrPlayApi.sdrplay_api_ReleaseDevice(_device);
                        SdrPlayApi.sdrplay_api_UnlockDeviceApi();
                        // non rilasciato: al prossimo collegamento potrebbe risultare occupato
                        if (e != 0) try { Log?.Invoke($"SDRplay ReleaseDevice: {SdrPlayApi.Error(e)}"); } catch { }
                    }
                    catch (Exception ex) { try { Log?.Invoke($"SDRplay ReleaseDevice: {ex.Message}"); } catch { } }
                }
                _selected = false;
                // la API resta aperta (vedi ApiLock): si rilascia solo il ricevitore
                if (_device != null) { NativeMemory.Free(_device); _device = null; }
                _dev = IntPtr.Zero; _params = null;
            }
            }
        }
    }

    /// <summary>Divide per 2 un flusso IQ con un filtro a mezza banda (47 coefficienti, Blackman), senza ripiegare il rumore.</summary>
    public sealed class HalfbandDecimator
    {
        private static readonly float[] Taps = MakeTaps(47);
        private readonly float[] _hi = new float[Taps.Length * 2], _hq = new float[Taps.Length * 2];
        private int _pos;
        private bool _odd;

        private static float[] MakeTaps(int n)
        {
            var h = new float[n];
            int m = n / 2;
            double sum = 0;
            for (int i = 0; i < n; i++)
            {
                int k = i - m;
                double sinc = k == 0 ? 0.5 : Math.Sin(Math.PI * k / 2) / (Math.PI * k);
                double w = 0.42 - 0.5 * Math.Cos(2 * Math.PI * i / (n - 1)) + 0.08 * Math.Cos(4 * Math.PI * i / (n - 1));
                h[i] = (float)(sinc * w);
                sum += h[i];
            }
            for (int i = 0; i < n; i++) h[i] = (float)(h[i] / sum);
            return h;
        }

        public void Reset() { Array.Clear(_hi); Array.Clear(_hq); _pos = 0; _odd = false; }

        /// <summary>Filtra e dimezza sul posto: <paramref name="iq"/> ha <paramref name="pairs"/> coppie I/Q; restituisce le coppie rimaste.</summary>
        public int Process(float[] iq, int pairs)
        {
            int n = Taps.Length, outN = 0;
            for (int i = 0; i < pairs; i++)
            {
                // buffer circolare doppio: la finestra è sempre contigua
                _hi[_pos] = _hi[_pos + n] = iq[2 * i];
                _hq[_pos] = _hq[_pos + n] = iq[2 * i + 1];
                _pos = (_pos + 1) % n;
                _odd = !_odd;
                if (!_odd) continue;
                float si = 0, sq = 0;
                for (int k = 0; k < n; k++) { float t = Taps[k]; si += t * _hi[_pos + k]; sq += t * _hq[_pos + k]; }
                iq[2 * outN] = si; iq[2 * outN + 1] = sq;
                outN++;
            }
            return outN;
        }
    }
}
