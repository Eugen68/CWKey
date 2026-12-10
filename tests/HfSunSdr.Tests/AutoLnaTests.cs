using System;
using HfSunSdr.Sdr;
using Xunit;

namespace HfSunSdr.Tests
{
    public class AutoLnaTests
    {
        private static readonly DateTime T0 = new(2026, 12, 10, 20, 0, 0, DateTimeKind.Utc);
        private static DateTime S(double seconds) => T0.AddSeconds(seconds);

        [Fact]
        public void Tre_sovraccarichi_in_un_minuto_alzano_di_una_tacca()
        {
            var a = new AutoLna();
            Assert.False(a.Update(S(0), 0, false, 3, 6));
            Assert.False(a.Update(S(5), 1, false, 3, 6));
            Assert.False(a.Update(S(20), 2, false, 3, 6));
            Assert.True(a.Update(S(40), 3, false, 3, 6));
            Assert.Equal(1, a.Extra);
        }

        [Fact]
        public void Sovraccarichi_sparsi_non_contano()
        {
            var a = new AutoLna();
            a.Update(S(0), 0, false, 3, 6);
            a.Update(S(1), 1, false, 3, 6);
            a.Update(S(50), 2, false, 3, 6);
            Assert.False(a.Update(S(120), 3, false, 3, 6));   // il primo è uscito dal minuto
            Assert.Equal(0, a.Extra);
        }

        [Fact]
        public void Sovraccarico_che_dura_alza_e_poi_aspetta()
        {
            var a = new AutoLna();
            a.Update(S(0), 0, false, 2, 6);
            Assert.False(a.Update(S(1), 1, true, 2, 6));
            Assert.True(a.Update(S(3.5), 1, true, 2, 6));    // più di 2 s
            Assert.Equal(1, a.Extra);
            Assert.False(a.Update(S(6), 1, true, 2, 6));     // 10 s di attesa prima di un'altra tacca
            Assert.True(a.Update(S(14), 1, true, 2, 6));
            Assert.Equal(2, a.Extra);
        }

        [Fact]
        public void Non_oltre_il_massimo()
        {
            var a = new AutoLna();
            a.Update(S(0), 0, false, 6, 6);
            Assert.False(a.Update(S(10), 5, true, 6, 6));
            Assert.Equal(0, a.Extra);
        }

        [Fact]
        public void Dopo_cinque_minuti_di_calma_torna_giu_una_tacca_per_volta()
        {
            var a = new AutoLna();
            a.Update(S(0), 0, false, 2, 6);
            a.Update(S(1), 3, false, 2, 6);                   // +1
            a.Update(S(20), 6, false, 2, 6);                  // +2
            Assert.Equal(2, a.Extra);
            Assert.False(a.Update(S(200), 6, false, 2, 6));
            Assert.True(a.Update(S(321), 6, false, 2, 6));    // 5 min dall'ultimo sovraccarico
            Assert.Equal(1, a.Extra);
            Assert.False(a.Update(S(400), 6, false, 2, 6));   // la tacca dopo, altri 5 min
            Assert.True(a.Update(S(622), 6, false, 2, 6));
            Assert.Equal(0, a.Extra);
            Assert.False(a.Update(S(2000), 6, false, 2, 6));  // mai sotto il valore scelto a mano
        }

        [Fact]
        public void Reset_torna_al_valore_a_mano()
        {
            var a = new AutoLna();
            a.Update(S(0), 0, false, 2, 6);
            a.Update(S(1), 3, false, 2, 6);
            Assert.Equal(1, a.Extra);
            a.Reset();
            Assert.Equal(0, a.Extra);
        }
    }
}
