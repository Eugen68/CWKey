using HfSunSdr.Settings;
using Xunit;

namespace HfSunSdr.Tests
{
    public class RspBandGainTests
    {
        [Fact]
        public void Prima_banda_prende_i_valori_di_adesso()
        {
            var s = new AppSettings { RspLna = 2, RspGainReduction = 40 };
            Assert.False(s.RspSwitchBand("40m"));
            Assert.Equal("40m", s.RspBand);
            Assert.Equal(new[] { 2, 40 }, s.RspBandGain["40m"]);
        }

        [Fact]
        public void Ogni_banda_ricorda_il_suo_guadagno()
        {
            var s = new AppSettings { RspLna = 2, RspGainReduction = 40 };
            s.RspSwitchBand("40m");
            s.RspLna = 4; s.RspRememberBand();          // 40 m forte: LNA 4
            Assert.False(s.RspSwitchBand("20m"));        // 20 m nuova: parte da quelli di adesso
            Assert.Equal(4, s.RspLna);
            s.RspLna = 1; s.RspGainReduction = 35; s.RspRememberBand();
            Assert.True(s.RspSwitchBand("40m"));         // di nuovo 40 m: LNA 4, 40 dB
            Assert.Equal(4, s.RspLna);
            Assert.Equal(40, s.RspGainReduction);
            Assert.True(s.RspSwitchBand("20m"));         // e 20 m: LNA 1, 35 dB
            Assert.Equal(1, s.RspLna);
            Assert.Equal(35, s.RspGainReduction);
        }

        [Fact]
        public void Fuori_banda_o_stessa_banda_niente()
        {
            var s = new AppSettings { RspLna = 3 };
            Assert.False(s.RspSwitchBand(""));
            Assert.Equal("", s.RspBand);
            s.RspSwitchBand("80m");
            Assert.False(s.RspSwitchBand("80m"));
            Assert.Single(s.RspBandGain);
        }
    }
}
