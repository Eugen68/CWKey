// HF-Sun-SDR — decodificatore e keyer CW per SunSDR2 DX via TCI
// Copyright (C) 2026 IZ0JNY
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using HfSunSdr.Rig;
using PortAudioSharp;

namespace HfSunSdr.App
{
    /// <summary>
    /// Ingresso da una scheda audio del PC con PortAudio (Windows, Linux, macOS): per il FTDX10 il «USB Audio CODEC»
    /// della radio. Mono (canale sinistro se la scheda è stereo), 48 kHz se la scheda li accetta.
    /// </summary>
    public sealed class SoundCard : IAudioSource
    {
        /// <summary>Nome con cui il FTDX10 (e le altre Yaesu recenti) si presenta al PC.</summary>
        public const string YaesuCodec = "USB Audio CODEC";

        private static readonly object InitLock = new();
        private static bool _init;

        private readonly int _device;
        private readonly int _channels;
        private readonly int _rate;
        private PortAudioSharp.Stream? _stream;
        private float[] _mono = new float[4096];
        // il delegato deve restare vivo finché PortAudio lo chiama
        private readonly PortAudioSharp.Stream.Callback _callback;

        public event Action<float[], int, int>? Samples;
        public string Name { get; }

        private SoundCard(int device, string name, int channels, int rate)
        {
            _device = device; Name = name; _channels = channels; _rate = rate;
            _callback = OnAudio;
        }

        private static void Init()
        {
            lock (InitLock)
            {
                if (_init) return;
                PortAudio.Initialize();
                _init = true;
            }
        }

        /// <summary>Schede con ingressi: indice e nome.</summary>
        public static List<(int index, string name)> Inputs()
        {
            var list = new List<(int, string)>();
            try
            {
                Init();
                for (int i = 0; i < PortAudio.DeviceCount; i++)
                {
                    var d = PortAudio.GetDeviceInfo(i);
                    if (d.maxInputChannels > 0) list.Add((i, d.name));
                }
            }
            catch { }
            return list;
        }

        /// <summary>Nomi delle schede con ingressi, senza doppioni (per la scelta nelle impostazioni).</summary>
        public static List<string> InputNames()
        {
            var names = new List<string>();
            foreach (var (_, n) in Inputs()) if (!names.Contains(n)) names.Add(n);
            return names;
        }

        /// <summary>
        /// Apre la scheda che contiene <paramref name="wanted"/> nel nome (vuoto: la prima «USB Audio CODEC»).
        /// Null se non c'è.
        /// </summary>
        public static SoundCard? Open(string wanted)
        {
            Init();
            string key = string.IsNullOrWhiteSpace(wanted) ? YaesuCodec : wanted.Trim();
            int found = -1;
            // prima il nome uguale, poi quello che lo contiene
            foreach (var (i, n) in Inputs()) if (string.Equals(n, key, StringComparison.OrdinalIgnoreCase)) { found = i; break; }
            if (found < 0) foreach (var (i, n) in Inputs()) if (n.Contains(key, StringComparison.OrdinalIgnoreCase)) { found = i; break; }
            if (found < 0) return null;
            var info = PortAudio.GetDeviceInfo(found);
            int ch = Math.Clamp(info.maxInputChannels, 1, 2);
            var sc = new SoundCard(found, info.name, ch, 48000);
            try { sc.OpenStream(48000, info.defaultLowInputLatency); }
            catch
            {
                // la scheda non accetta 48 kHz: la sua frequenza (il ricevitore si adatta)
                sc = new SoundCard(found, info.name, ch, (int)info.defaultSampleRate);
                sc.OpenStream(info.defaultSampleRate, info.defaultLowInputLatency);
            }
            return sc;
        }

        private void OpenStream(double rate, double latency)
        {
            var p = new StreamParameters
            {
                device = _device,
                channelCount = _channels,
                sampleFormat = SampleFormat.Float32,
                suggestedLatency = latency,
                hostApiSpecificStreamInfo = IntPtr.Zero,
            };
            _stream = new PortAudioSharp.Stream(p, null, rate, 0, StreamFlags.ClipOff, _callback, IntPtr.Zero);
        }

        private StreamCallbackResult OnAudio(IntPtr input, IntPtr output, uint frames, ref StreamCallbackTimeInfo time, StreamCallbackFlags flags, IntPtr user)
        {
            try
            {
                int n = (int)frames;
                if (input == IntPtr.Zero || n <= 0) return StreamCallbackResult.Continue;
                if (_mono.Length < n * _channels) _mono = new float[n * _channels * 2];
                Marshal.Copy(input, _mono, 0, n * _channels);
                if (_channels > 1)
                    for (int i = 0; i < n; i++) _mono[i] = _mono[i * _channels];   // canale sinistro
                Samples?.Invoke(_mono, n, _rate);
            }
            catch { }
            return StreamCallbackResult.Continue;
        }

        public void Start() => _stream?.Start();

        public void Stop()
        {
            try { _stream?.Stop(); } catch { }
        }

        public void Dispose()
        {
            Stop();
            try { _stream?.Dispose(); } catch { }
            _stream = null;
        }
    }
}
