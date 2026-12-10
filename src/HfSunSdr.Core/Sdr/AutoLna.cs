// HF-Sun-SDR — decodificatore CW per SunSDR (TCI)
// LNA automatico dell'SDRplay: sale di una tacca quando il ricevitore va spesso in sovraccarico, torna giù dopo
// qualche minuto di calma, mai sotto il valore scelto dall'operatore.

using System;
using System.Collections.Generic;

namespace HfSunSdr.Sdr
{
    /// <summary>
    /// Decide quante tacche di LNA aggiungere (<see cref="Extra"/>) a quella scelta a mano per la banda:
    /// <list type="bullet">
    /// <item>su: <see cref="EventsToStep"/> sovraccarichi in <see cref="Window"/>, oppure un sovraccarico che dura più di
    /// <see cref="Persist"/>; poi si aspetta <see cref="Hold"/> prima di un'altra tacca;</item>
    /// <item>giù: nessun sovraccarico per <see cref="Quiet"/>, una tacca per volta, fino al valore scelto a mano.</item>
    /// </list>
    /// Non tocca il ricevitore: chi la usa applica il nuovo LNA quando <see cref="Update"/> restituisce vero.
    /// </summary>
    public sealed class AutoLna
    {
        public TimeSpan Window { get; init; } = TimeSpan.FromSeconds(60);
        public int EventsToStep { get; init; } = 3;
        public TimeSpan Persist { get; init; } = TimeSpan.FromSeconds(2);
        public TimeSpan Hold { get; init; } = TimeSpan.FromSeconds(10);
        public TimeSpan Quiet { get; init; } = TimeSpan.FromMinutes(5);

        /// <summary>Tacche aggiunte adesso al valore scelto a mano (0 = nessuna).</summary>
        public int Extra { get; private set; }

        private readonly Queue<DateTime> _events = new();
        private long _lastCount = -1;
        private DateTime _lastStep = DateTime.MinValue, _lastEvent = DateTime.MinValue, _overSince = DateTime.MinValue;

        /// <summary>Si ricomincia da capo (LNA cambiato a mano, cambio di banda, ricevitore riaperto).</summary>
        public void Reset()
        {
            Extra = 0;
            _events.Clear();
            _lastStep = DateTime.MinValue;
            _overSince = DateTime.MinValue;
        }

        /// <param name="now">Adesso (UTC).</param>
        /// <param name="overloadCount">Quanti sovraccarichi il ricevitore ha segnalato finora (cresce sempre).</param>
        /// <param name="overloadedNow">Il ricevitore è in sovraccarico in questo momento.</param>
        /// <param name="baseLna">LNA scelto a mano per la banda.</param>
        /// <param name="maxLna">LNA più alto possibile su questo ricevitore e frequenza.</param>
        /// <returns>Vero se <see cref="Extra"/> è cambiato.</returns>
        public bool Update(DateTime now, long overloadCount, bool overloadedNow, int baseLna, int maxLna)
        {
            if (_lastCount < 0 || overloadCount < _lastCount) _lastCount = overloadCount;   // primo giro o contatore azzerato
            for (long i = _lastCount; i < overloadCount; i++) _events.Enqueue(now);
            if (overloadCount > _lastCount) _lastEvent = now;
            _lastCount = overloadCount;
            while (_events.Count > 0 && now - _events.Peek() > Window) _events.Dequeue();

            if (overloadedNow) { if (_overSince == DateTime.MinValue) _overSince = now; _lastEvent = now; }
            else _overSince = DateTime.MinValue;

            // non oltre il massimo (anche se il massimo è sceso, per esempio con un'altra banda)
            int room = Math.Max(0, maxLna - baseLna);
            if (Extra > room) { Extra = room; _lastStep = now; return true; }

            bool tooMuch = _events.Count >= EventsToStep || (_overSince != DateTime.MinValue && now - _overSince >= Persist);
            if (tooMuch && Extra < room && now - _lastStep >= Hold)
            {
                Extra++;
                _lastStep = now;
                _events.Clear();
                _overSince = DateTime.MinValue;
                return true;
            }
            if (Extra > 0 && !overloadedNow && now - _lastEvent >= Quiet && now - _lastStep >= Quiet)
            {
                Extra--;
                _lastStep = now;
                return true;
            }
            return false;
        }
    }
}
