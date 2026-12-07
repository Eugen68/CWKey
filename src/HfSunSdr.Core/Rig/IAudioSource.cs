// HF-Sun-SDR — decodificatore e keyer CW per SunSDR2 DX via TCI
// Copyright (C) 2026 IZ0JNY
// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace HfSunSdr.Rig
{
    /// <summary>
    /// Audio da una scheda audio del PC (per le radio senza audio in rete, come il FTDX10 con il suo «USB Audio CODEC»).
    /// L'interfaccia sta nel motore; la cattura vera è nel programma (PortAudio).
    /// </summary>
    public interface IAudioSource : IDisposable
    {
        /// <summary>Campioni mono -1..1, quanti, frequenza di campionamento.</summary>
        event Action<float[], int, int>? Samples;
        /// <summary>Nome della scheda aperta.</summary>
        string Name { get; }
        void Start();
        void Stop();
    }

    /// <summary>
    /// IQ da una scheda audio stereo (sinistro = I, destro = Q): per esempio un SDR sul tap RF della radio,
    /// con il suo programma (HDSDR, SDR Console, SDR#) che manda l'IQ in un cavo audio virtuale.
    /// </summary>
    public interface IIqSource : IDisposable
    {
        /// <summary>Campioni I/Q alternati, coppie, frequenza di campionamento.</summary>
        event Action<float[], int, int>? Iq;
        string Name { get; }
        void Start();
        void Stop();
    }

    /// <summary>
    /// Sorgente IQ che il programma stesso accorda (un ricevitore SDRplay aperto direttamente): il centro lo decide
    /// chi la usa, seguendo la radio.
    /// </summary>
    public interface ITunableIqSource : IIqSource
    {
        /// <summary>Frequenza centrale attuale in Hz.</summary>
        long CenterHz { get; }
        /// <summary>Frequenza di campionamento dell'IQ.</summary>
        int SampleRate { get; }
        void Tune(long hz);
    }
}
