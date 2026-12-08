using System;
using System.Runtime.InteropServices;
using HfSunSdr.Update;
using Xunit;

namespace HfSunSdr.Tests
{
    public class UpdateCheckTests
    {
        private const string Json = @"{""tag_name"":""v0.5.1"",""draft"":false,""html_url"":""https://github.com/IZ0JNY/HF-Sun-SDR/releases/tag/v0.5.1"",
            ""assets"":[{""name"":""SunKey.exe"",""browser_download_url"":""https://x/SunKey.exe""},
                        {""name"":""SunKey-x86_64.AppImage"",""browser_download_url"":""https://x/SunKey-x86_64.AppImage""},
                        {""name"":""SunKey-macOS-AppleSilicon.zip"",""browser_download_url"":""https://x/arm.zip""}]}";

        [Theory]
        [InlineData("v0.4.0", "0.4.0")]
        [InlineData("v0.3.2-beta", "0.3.2")]
        [InlineData("1.2", "1.2.0")]
        public void Legge_il_tag(string tag, string v) => Assert.Equal(Version.Parse(v), UpdateCheck.ParseTag(tag));

        [Fact]
        public void Versione_nuova_con_il_file_giusto()
        {
            var u = UpdateCheck.Parse(Json, new Version(0, 4, 0, 0), "SunKey-x86_64.AppImage");
            Assert.NotNull(u);
            Assert.Equal(new Version(0, 5, 1), u!.Version);
            Assert.Equal("https://x/SunKey-x86_64.AppImage", u.DownloadUrl);
        }

        [Fact]
        public void File_mancante_porta_alla_pagina()
        {
            var u = UpdateCheck.Parse(Json, new Version(0, 4, 0), "SunKey-macOS-Intel.zip");
            Assert.Equal("https://github.com/IZ0JNY/HF-Sun-SDR/releases/tag/v0.5.1", u!.DownloadUrl);
        }

        [Theory]
        [InlineData(0, 5, 1)]
        [InlineData(0, 6, 0)]
        public void Nessun_avviso_se_aggiornato(int a, int b, int c) => Assert.Null(UpdateCheck.Parse(Json, new Version(a, b, c), "SunKey.exe"));

        [Fact]
        public void File_per_sistema()
        {
            Assert.Equal($"{HfSunSdr.Brand.Name}-Setup.exe", UpdateCheck.AssetFor(OSPlatform.Windows, Architecture.X64));
            Assert.Equal($"{HfSunSdr.Brand.Name}-x86_64.AppImage", UpdateCheck.AssetFor(OSPlatform.Linux, Architecture.X64));
            Assert.Equal($"{HfSunSdr.Brand.Name}-macOS-AppleSilicon.zip", UpdateCheck.AssetFor(OSPlatform.OSX, Architecture.Arm64));
            Assert.Equal($"{HfSunSdr.Brand.Name}-macOS-Intel.zip", UpdateCheck.AssetFor(OSPlatform.OSX, Architecture.X64));
        }
    
        [Fact]
        public void File_con_la_versione_nel_nome()
        {
            Assert.True(UpdateCheck.IsAsset($"{HfSunSdr.Brand.Name}-Setup.exe", $"{HfSunSdr.Brand.Name}-Setup.exe"));
            Assert.True(UpdateCheck.IsAsset($"{HfSunSdr.Brand.Name}-1.0.1-Setup.exe", $"{HfSunSdr.Brand.Name}-Setup.exe"));
            Assert.True(UpdateCheck.IsAsset($"{HfSunSdr.Brand.Name}-1.1-macOS-AppleSilicon.zip", $"{HfSunSdr.Brand.Name}-macOS-AppleSilicon.zip"));
            Assert.True(UpdateCheck.IsAsset($"{HfSunSdr.Brand.Name}-1.1-x86_64.AppImage", $"{HfSunSdr.Brand.Name}-x86_64.AppImage"));
            Assert.False(UpdateCheck.IsAsset($"{HfSunSdr.Brand.Name}-1.1-macOS-Intel.zip", $"{HfSunSdr.Brand.Name}-macOS-AppleSilicon.zip"));
            Assert.False(UpdateCheck.IsAsset($"{HfSunSdr.Brand.Name}-Manual-ES.pdf", $"{HfSunSdr.Brand.Name}-Setup.exe"));
            Assert.False(UpdateCheck.IsAsset($"{HfSunSdr.Brand.Name}-beta-Setup.exe", $"{HfSunSdr.Brand.Name}-Setup.exe"));
        }
}
}
