// HF-Sun-SDR — decodificatore CW per SunSDR (TCI)
// Sovraccarico dell'SDRplay, come lo vede l'operatore: «OVL» nella finestra principale e una riga nelle impostazioni.

using System;
using Avalonia.Media;
using HfSunSdr.Sdr;

namespace HfSunSdr.App
{
    public static class RspOverload
    {
        /// <summary>«OVL» acceso: sovraccarico adesso o finito da meno di 3 secondi (così un colpo breve si vede).</summary>
        public static bool Show => RspIqSource.AnyRunning && (RspIqSource.Overloaded || (DateTime.UtcNow - RspIqSource.LastOverloadUtc).TotalSeconds < 3);

        /// <summary>Testo e colore della riga «SDRplay: sovraccarico» nelle impostazioni.</summary>
        public static (string text, IBrush color) Status()
        {
            if (!RspIqSource.AnyRunning)
                return (Lang.T("SDRplay non in funzione (accendi lo skimmer)", "SDRplay not running (turn the skimmer on)"), Brushes.Gray);
            if (RspIqSource.Overloaded)
                return (Lang.T("SOVRACCARICO adesso: aumenta la riduzione di guadagno o l'LNA", "OVERLOAD now: increase the gain reduction or LNA state"), Brushes.OrangeRed);
            var last = RspIqSource.LastOverloadUtc;
            if (last == DateTime.MinValue)
                return (Lang.T("Nessun sovraccarico", "No overload"), Brushes.LimeGreen);
            string at = last.ToLocalTime().ToString("HH:mm:ss");
            bool recent = (DateTime.UtcNow - last).TotalSeconds < 60;
            return (Lang.T($"Nessun sovraccarico adesso · l'ultimo alle {at}", $"No overload now · last one at {at}"), recent ? Brushes.Orange : Brushes.LightGray);
        }
    }
}
