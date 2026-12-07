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

    /// <summary>Linea che manipola il CW (DTR o RTS di una porta seriale).</summary>
    public interface IKeyLine : IDisposable
    {
        void SetKey(bool down);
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
    /// Manipolazione con DTR o RTS di una porta seriale (sul FTDX10 la «Standard COM Port», con il menu
    /// «PC KEYING» della radio su DTR o RTS).
    /// </summary>
    public sealed class SerialKeyLine : IKeyLine
    {
        private readonly SerialPort _port;
        private readonly bool _rts;
        public string PortName => _port.PortName;

        public SerialKeyLine(string port, bool useRts)
        {
            _rts = useRts;
            _port = new SerialPort(port, 9600, Parity.None, 8, StopBits.One) { Handshake = Handshake.None, DtrEnable = false, RtsEnable = false };
            _port.Open();
        }

        public void SetKey(bool down)
        {
            if (_rts) _port.RtsEnable = down; else _port.DtrEnable = down;
        }

        public void Dispose()
        {
            try { SetKey(false); } catch { }
            try { _port.Close(); } catch { }
            _port.Dispose();
        }
    }
}
