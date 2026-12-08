// HF-Sun-SDR — decodificatore e keyer CW per SunSDR2 DX via TCI
// Copyright (C) 2026 IZ0JNY
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace HfSunSdr.Logging
{
    /// <summary>
    /// Messaggi UDP nel protocollo di WSJT-X (quello che usano anche JTDX e MSHV): i programmi di log come Log4OM
    /// li ricevono con una connessione «JT_MESSAGE», di solito sulla porta 2237. Formato QDataStream di Qt,
    /// big-endian: magic 0xADBCCBDA, schema, tipo del messaggio, Id del programma, poi i campi.
    /// </summary>
    public static class WsjtxUdp
    {
        public const uint Magic = 0xADBCCBDA;
        public const uint Schema = 2;
        public const string Id = Brand.ProgramId;

        public enum Type : uint { Heartbeat = 0, Status = 1, QsoLogged = 5, LoggedAdif = 12 }

        private sealed class Writer
        {
            public readonly MemoryStream Ms = new();
            public void U32(uint v) { Span<byte> b = stackalloc byte[4]; System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(b, v); Ms.Write(b); }
            public void I64(long v) { Span<byte> b = stackalloc byte[8]; System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(b, v); Ms.Write(b); }
            public void U64(ulong v) { Span<byte> b = stackalloc byte[8]; System.Buffers.Binary.BinaryPrimitives.WriteUInt64BigEndian(b, v); Ms.Write(b); }
            public void U8(byte v) => Ms.WriteByte(v);
            public void Bool(bool v) => Ms.WriteByte(v ? (byte)1 : (byte)0);
            /// <summary>Stringa utf8 come QByteArray: lunghezza a 32 bit, poi i byte.</summary>
            public void Utf8(string? s)
            {
                byte[] b = Encoding.UTF8.GetBytes(s ?? "");
                U32((uint)b.Length);
                Ms.Write(b);
            }
            /// <summary>QDateTime: giorno giuliano (qint64), millisecondi dalla mezzanotte (quint32), 1 = UTC.</summary>
            public void DateTimeUtc(DateTime t)
            {
                t = t.ToUniversalTime();
                long jd = (long)(t.Date - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalDays + 2440588;
                I64(jd);
                U32((uint)t.TimeOfDay.TotalMilliseconds);
                U8(1);
            }
            public void Header(Type type) { U32(Magic); U32(Schema); U32((uint)type); Utf8(Id); }
        }

        public static byte[] Heartbeat(string version = "0.2")
        {
            var w = new Writer();
            w.Header(Type.Heartbeat);
            w.U32(3);           // schema massimo
            w.Utf8(version);
            w.Utf8("");
            return w.Ms.ToArray();
        }

        /// <summary>
        /// Messaggio 1 «Status»: frequenza, modo e nominativo del corrispondente. Log4OM (come con JTDX) copia il
        /// nominativo nella sua casella e cerca i dati della stazione.
        /// </summary>
        public static byte[] Status(long dialHz, string dxCall, string myCall, bool transmitting = false, string mode = "CW")
        {
            var w = new Writer();
            w.Header(Type.Status);
            w.U64((ulong)Math.Max(0, dialHz));
            w.Utf8(mode);
            w.Utf8((dxCall ?? "").ToUpperInvariant());
            w.Utf8("");                 // rapporto
            w.Utf8(mode);               // modo di trasmissione
            w.Bool(transmitting);       // TX abilitata
            w.Bool(transmitting);
            w.Bool(false);              // decodifica in corso
            w.U32(0); w.U32(0);         // Rx DF, Tx DF
            w.Utf8((myCall ?? "").ToUpperInvariant());
            w.Utf8("");                 // il mio locatore
            w.Utf8("");                 // locatore del corrispondente
            w.Bool(false);              // watchdog
            w.Utf8("");                 // sottomodo
            w.Bool(false);              // fast mode
            w.U8(0);                    // operazione speciale: nessuna
            w.U32(uint.MaxValue);       // tolleranza di frequenza: non indicata
            w.U32(uint.MaxValue);       // periodo T/R: non indicato
            w.Utf8(Brand.ProgramId);        // nome della configurazione
            w.Utf8("");                 // messaggio in trasmissione
            return w.Ms.ToArray();
        }

        /// <summary>Manda lo stato (nominativo del corrispondente, frequenza) al programma di log.</summary>
        public static async Task SendStatusAsync(string host, int port, long dialHz, string dxCall, string myCall, bool transmitting = false)
        {
            using var udp = new UdpClient();
            byte[] hb = Heartbeat();
            await udp.SendAsync(hb, hb.Length, host, port);
            byte[] m = Status(dialHz, dxCall, myCall, transmitting);
            await udp.SendAsync(m, m.Length, host, port);
        }

        /// <summary>Messaggio 12 «Logged ADIF»: il record ADIF completo, come lo manda WSJT-X dopo «Log QSO».</summary>
        public static byte[] LoggedAdif(Qso q)
        {
            var w = new Writer();
            w.Header(Type.LoggedAdif);
            w.Utf8($"\n<adif_ver:5>3.1.0\n<programid:{Brand.ProgramId.Length}>{Brand.ProgramId}\n<EOH>\n" + Adif.Record(q));
            return w.Ms.ToArray();
        }

        /// <summary>Messaggio 5 «QSO Logged»: i campi del QSO uno per uno.</summary>
        public static byte[] QsoLogged(Qso q)
        {
            var w = new Writer();
            w.Header(Type.QsoLogged);
            w.DateTimeUtc(q.EndUtc);
            w.Utf8(q.Call.ToUpperInvariant());
            w.Utf8("");                                                    // locatore del corrispondente
            w.U64((ulong)Math.Max(0, q.TxFrequencyHz > 0 ? q.TxFrequencyHz : q.FrequencyHz));
            w.Utf8(q.Mode);
            w.Utf8(q.RstSent);
            w.Utf8(q.RstRcvd);
            w.Utf8("");                                                    // potenza
            w.Utf8(q.Comment);
            w.Utf8(q.Name);
            w.DateTimeUtc(q.StartUtc);
            w.Utf8(q.StationCall.ToUpperInvariant());                      // operatore
            w.Utf8(q.StationCall.ToUpperInvariant());                      // il mio nominativo
            w.Utf8("");                                                    // il mio locatore
            w.Utf8(q.SerialSent);
            w.Utf8("");
            w.Utf8("");                                                    // propagazione
            return w.Ms.ToArray();
        }

        /// <summary>Manda heartbeat e il QSO (Logged ADIF o QSO Logged) all'indirizzo indicato.</summary>
        public static async Task SendAsync(Qso q, string host, int port, bool qsoLoggedMessage = false)
        {
            using var udp = new UdpClient();
            byte[] hb = Heartbeat();
            await udp.SendAsync(hb, hb.Length, host, port);
            byte[] m = qsoLoggedMessage ? QsoLogged(q) : LoggedAdif(q);
            await udp.SendAsync(m, m.Length, host, port);
        }
    }
}
