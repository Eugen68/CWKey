using HfSunSdr.Morse;
using Xunit;

namespace HfSunSdr.Tests
{
    public class RstTests
    {
        [Theory]
        [InlineData("599")]
        [InlineData("5NN")]
        [InlineData("579")]
        [InlineData("57N")]
        [InlineData("559")]
        [InlineData("55N")]
        [InlineData("589")]
        [InlineData("449")]
        [InlineData("44N")]
        [InlineData("339")]
        [InlineData("598")]
        [InlineData("5NNN")]
        [InlineData("TU5NN")]
        [InlineData("UR599")]
        [InlineData("RST579")]
        [InlineData("tu5nn")]
        public void Rapporti_riconosciuti(string w) => Assert.True(Rst.IsReport(w));

        [Theory]
        [InlineData("")]
        [InlineData("001")]
        [InlineData("123")]
        [InlineData("596")]
        [InlineData("ENN")]
        [InlineData("59")]
        [InlineData("5999")]
        [InlineData("YO9VA")]
        [InlineData("TU")]
        [InlineData("CQ")]
        [InlineData("NNN")]
        public void Non_sono_rapporti(string w) => Assert.False(Rst.IsReport(w));

        [Fact]
        public void Nel_testo()
        {
            Assert.True(Rst.HasReport("YO9VA DE DL1ABC UR 57N 57N BK"));
            Assert.True(Rst.HasReport("TU5NN 001"));
            Assert.False(Rst.HasReport("CQ CQ DE YO9VA K"));
        }
    }
}
