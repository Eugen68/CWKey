// HF-Sun-SDR — decodificatore e keyer CW per SunSDR2 DX via TCI
// Copyright (C) 2026 IZ0JNY
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.IO.Ports;
using System.Text;

namespace HfSunSdr.Yaesu
{
    /// <summary>Canale CAT verso la radio (la porta seriale; nei test una radio finta).</summary>
    public interface ICatLink : IDisposable
    {
        /// <summary>Testo ricevuto dalla radio, a pezzi come arriva.</summary>
        event Action<string>? Received;
        void Write(string command);
        /// <summary>Cosa controllare quando la radio non risponde.</summary>
        string NoReplyHint => Lang.T("controlla porta e «CAT RATE»", "check the port and \"CAT RATE\"");
    }

    /// <summary>Come passa in trasmissione la radio quando il CW è manipolato con DTR/RTS.</summary>
    public enum PttMode
    {
        /// <summary>Comando CAT TX1/TX0.</summary>
        Cat = 0,
        /// <summary>Linea DTR della porta di manipolazione.</summary>
        Dtr = 1,
        /// <summary>Linea RTS della porta di manipolazione.</summary>
        Rts = 2,
        /// <summary>Nessun PTT: ci pensa il break-in della radio.</summary>
        None = 3,
    }

    /// <summary>Linea che manipola il CW (DTR o RTS di una porta seriale), con l'eventuale PTT sull'altra linea.</summary>
    public interface IKeyLine : IDisposable
    {
        void SetKey(bool down);
        /// <summary>Il PTT è su una linea di questa porta (non via CAT).</summary>
        bool HasPtt => false;
        void SetPtt(bool on) { }
    }

    /// <summary>
    /// Porta CAT su seriale (sul FTDX10 la «Enhanced COM Port» del cavo USB). 8 bit, nessuna parità, 2 bit di stop
    /// come vuole Yaesu (la radio accetta anche 1); RTS alto perché la radio con «CAT RTS» acceso lo controlla.
    /// </summary>
    public sealed class SerialCatLink : ICatLink
    {
        private readonly SerialPort _port;
        private readonly object _writeLock = new();
        public event Action<string>? Received;
        public string PortName => _port.PortName;

        public SerialCatLink(string port, int baud)
        {
            _port = new SerialPort(port, baud, Parity.None, 8, StopBits.Two)
            {
                Handshake = Handshake.None,
                Encoding = Encoding.ASCII,
                DtrEnable = false,
                RtsEnable = true,
                ReadTimeout = 500,
                WriteTimeout = 1000,
            };
            _port.DataReceived += (_, _) =>
            {
                try
                {
                    string s = _port.ReadExisting();
                    if (s.Length > 0) Received?.Invoke(s);
                }
                catch { }
            };
            _port.Open();
        }

        public void Write(string command)
        {
            lock (_writeLock) _port.Write(command);
        }

        public void Dispose()
        {
            try { _port.Close(); } catch { }
            _port.Dispose();
        }

        /// <summary>Porte seriali del PC, in ordine.</summary>
        public static string[] Ports()
        {
            try { var p = SerialPort.GetPortNames(); Array.Sort(p, StringComparer.OrdinalIgnoreCase); return p; }
            catch { return Array.Empty<string>(); }
        }
    }

    /// <summary>
    /// Manipolazione con DTR o RTS di una porta seriale (sul FTDX10 la «Standard COM Port», con i menu della radio
    /// per KEYING e PTT sulle stesse linee); il PTT può stare sull'altra linea della stessa porta.
    /// </summary>
    public sealed class SerialKeyLine : IKeyLine
    {
        private readonly SerialPort _port;
        private readonly bool _rts;
        private readonly PttMode _ptt;
        public string PortName => _port.PortName;
        public bool HasPtt => _ptt is PttMode.Dtr or PttMode.Rts;

        public SerialKeyLine(string port, bool useRts, PttMode ptt = PttMode.Cat)
        {
            if ((ptt == PttMode.Rts && useRts) || (ptt == PttMode.Dtr && !useRts))
                throw new ArgumentException(Lang.T("KEY e PTT non possono stare sulla stessa linea", "KEY and PTT cannot share the same line"));
            _rts = useRts;
            _ptt = ptt;
            _port = new SerialPort(port, 9600, Parity.None, 8, StopBits.One) { Handshake = Handshake.None, DtrEnable = false, RtsEnable = false };
            _port.Open();
        }

        public void SetKey(bool down)
        {
            if (_rts) _port.RtsEnable = down; else _port.DtrEnable = down;
        }

        public void SetPtt(bool on)
        {
            if (_ptt == PttMode.Rts) _port.RtsEnable = on;
            else if (_ptt == PttMode.Dtr) _port.DtrEnable = on;
        }

        public void Dispose()
        {
            try { SetKey(false); } catch { }
            try { SetPtt(false); } catch { }
            try { _port.Close(); } catch { }
            _port.Dispose();
        }
    }
}
