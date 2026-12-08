// HF-Sun-SDR — decodificatore e keyer CW per SunSDR2 DX via TCI
// Copyright (C) 2026 IZ0JNY
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace HfSunSdr.Logging
{
    /// <summary>Un QSO da registrare.</summary>
    public sealed class Qso
    {
        public string Call { get; set; } = "";
        public DateTime StartUtc { get; set; } = DateTime.UtcNow;
        public DateTime EndUtc { get; set; } = DateTime.UtcNow;
        /// <summary>Frequenza di ricezione in Hz.</summary>
        public long FrequencyHz { get; set; }
        /// <summary>Frequenza di trasmissione in Hz se diversa (split); 0 = uguale.</summary>
        public long TxFrequencyHz { get; set; }
        public string Mode { get; set; } = "CW";
        public string RstSent { get; set; } = "599";
        public string RstRcvd { get; set; } = "599";
        public string Name { get; set; } = "";
        public string Comment { get; set; } = "";
        public string StationCall { get; set; } = "";
        public string SerialSent { get; set; } = "";
    }

    /// <summary>
    /// Record ADIF (ADIF 3) e invio a un programma di log: via UDP (Log4OM: Connessioni › UDP in ingresso,
    /// tipo «ADIF message») e in coda a un file .adi che qualunque log sa importare.
    /// </summary>
    public static class Adif
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string Band(long hz)
        {
            double m = hz / 1e6;
            return m switch
            {
                >= 1.8 and <= 2.0 => "160m",
                >= 3.5 and <= 4.0 => "80m",
                >= 5.06 and <= 5.45 => "60m",
                >= 7.0 and <= 7.3 => "40m",
                >= 10.1 and <= 10.15 => "30m",
                >= 14.0 and <= 14.35 => "20m",
                >= 18.068 and <= 18.168 => "17m",
                >= 21.0 and <= 21.45 => "15m",
                >= 24.89 and <= 24.99 => "12m",
                >= 28.0 and <= 29.7 => "10m",
                >= 50 and <= 54 => "6m",
                _ => "",
            };
        }

        private static void Field(StringBuilder sb, string name, string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            value = value.Trim();
            // la lunghezza in ADIF è in byte (UTF-8 per i campi con accenti)
            sb.Append('<').Append(name).Append(':').Append(Encoding.UTF8.GetByteCount(value).ToString(Inv)).Append('>').Append(value).Append(' ');
        }

        /// <summary>Un record ADIF che finisce con &lt;EOR&gt;.</summary>
        public static string Record(Qso q)
        {
            var sb = new StringBuilder();
            Field(sb, "CALL", q.Call.ToUpperInvariant());
            Field(sb, "QSO_DATE", q.StartUtc.ToString("yyyyMMdd", Inv));
            Field(sb, "TIME_ON", q.StartUtc.ToString("HHmmss", Inv));
            Field(sb, "QSO_DATE_OFF", q.EndUtc.ToString("yyyyMMdd", Inv));
            Field(sb, "TIME_OFF", q.EndUtc.ToString("HHmmss", Inv));
            long tx = q.TxFrequencyHz > 0 ? q.TxFrequencyHz : q.FrequencyHz;
            Field(sb, "BAND", Band(tx));
            Field(sb, "FREQ", (tx / 1e6).ToString("0.000000", Inv));
            if (q.TxFrequencyHz > 0 && q.TxFrequencyHz != q.FrequencyHz)
            {
                Field(sb, "BAND_RX", Band(q.FrequencyHz));
                Field(sb, "FREQ_RX", (q.FrequencyHz / 1e6).ToString("0.000000", Inv));
            }
            Field(sb, "MODE", q.Mode);
            Field(sb, "RST_SENT", q.RstSent);
            Field(sb, "RST_RCVD", q.RstRcvd);
            Field(sb, "STX_STRING", q.SerialSent);
            Field(sb, "NAME", q.Name);
            Field(sb, "COMMENT", q.Comment);
            Field(sb, "STATION_CALLSIGN", q.StationCall.ToUpperInvariant());
            Field(sb, "OPERATOR", q.StationCall.ToUpperInvariant());
            sb.Append("<EOR>");
            return sb.ToString();
        }

        public static readonly string Header = $"{Brand.ProgramId} log\n<ADIF_VER:5>3.1.4 <PROGRAMID:{Brand.ProgramId.Length}>{Brand.ProgramId} <EOH>\n";

        /// <summary>Manda il record via UDP (un datagramma per QSO).</summary>
        public static async Task SendUdpAsync(string record, string host, int port)
        {
            using var udp = new UdpClient();
            byte[] b = Encoding.UTF8.GetBytes(record);
            await udp.SendAsync(b, b.Length, host, port);
        }

        /// <summary>Aggiunge il record in fondo al file (con l'intestazione se il file è nuovo).</summary>
        public static void AppendToFile(string record, string path)
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            bool isNew = !File.Exists(path) || new FileInfo(path).Length == 0;
            File.AppendAllText(path, (isNew ? Header : "") + record + "\n", new UTF8Encoding(false));
        }
    }
}
