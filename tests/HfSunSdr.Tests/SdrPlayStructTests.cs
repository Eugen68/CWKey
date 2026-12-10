using System;
using System.Runtime.InteropServices;
using HfSunSdr.Sdr;
using Xunit;
using static HfSunSdr.Sdr.SdrPlayApi;

namespace HfSunSdr.Tests
{
    /// <summary>
    /// Le strutture della SDRplay API dichiarate in C# devono avere le stesse posizioni degli header ufficiali
    /// (3.07…3.15, x64). I numeri qui sotto vengono dagli header, non dal codice: se uno cambia, il ricevitore
    /// riceverebbe valori nei posti sbagliati.
    /// </summary>
    public unsafe class SdrPlayStructTests
    {
        private static int Off<T>(string field) => (int)Marshal.OffsetOf<T>(field);

        [Fact]
        public void DeviceT_come_in_sdrplay_api_h()
        {
            Assert.Equal(96, sizeof(DeviceT));
            Assert.Equal(64, Off<DeviceT>(nameof(DeviceT.hwVer)));
            Assert.Equal(68, Off<DeviceT>(nameof(DeviceT.tuner)));
            Assert.Equal(72, Off<DeviceT>(nameof(DeviceT.rspDuoMode)));
            Assert.Equal(76, Off<DeviceT>(nameof(DeviceT.valid)));
            Assert.Equal(80, Off<DeviceT>(nameof(DeviceT.rspDuoSampleFreq)));
            Assert.Equal(88, Off<DeviceT>(nameof(DeviceT.dev)));
            Assert.Equal(8, Off<DeviceParamsT>(nameof(DeviceParamsT.rxChannelA)));
        }

        [Fact]
        public void DevParamsT_come_in_sdrplay_api_dev_h()
        {
            Assert.Equal(0, Off<DevParamsT>(nameof(DevParamsT.ppm)));
            Assert.Equal(8, Off<DevParamsT>(nameof(DevParamsT.fsFreq)));      // fsFreq.fsHz
            Assert.Equal(24, Off<DevParamsT>(nameof(DevParamsT.syncUpdate)));
            Assert.Equal(32, Off<DevParamsT>(nameof(DevParamsT.resetFlags)));
            Assert.Equal(36, Off<DevParamsT>(nameof(DevParamsT.mode)));
            Assert.Equal(40, Off<DevParamsT>(nameof(DevParamsT.samplesPerPkt)));
            Assert.Equal(44, Off<DevParamsT>(nameof(DevParamsT.rsp1aParams)));  // rfNotchEnable 44, rfDabNotchEnable 45
        }

        [Fact]
        public void RxChannelParamsT_come_in_sdrplay_api_tuner_e_control_h()
        {
            var rx = default(RxChannelParamsT);
            byte* b = (byte*)&rx;
            Assert.Equal(0, (int)((byte*)&rx.tunerParams.bwType - b));
            Assert.Equal(4, (int)((byte*)&rx.tunerParams.ifType - b));
            Assert.Equal(8, (int)((byte*)&rx.tunerParams.loMode - b));
            Assert.Equal(12, (int)((byte*)&rx.tunerParams.gain.gRdB - b));
            Assert.Equal(16, (int)(&rx.tunerParams.gain.LNAstate - b));
            Assert.Equal(20, (int)((byte*)&rx.tunerParams.gain.minGr - b));
            Assert.Equal(40, (int)((byte*)&rx.tunerParams.rfFreq.rfHz - b));
            Assert.Equal(72, sizeof(TunerParamsT));
            Assert.Equal(72, (int)(&rx.ctrlParams.dcOffset.DCenable - b));
            Assert.Equal(73, (int)(&rx.ctrlParams.dcOffset.IQenable - b));
            Assert.Equal(74, (int)(&rx.ctrlParams.decimation.enable - b));
            Assert.Equal(75, (int)(&rx.ctrlParams.decimation.decimationFactor - b));
            Assert.Equal(76, (int)(&rx.ctrlParams.decimation.wideBandSignal - b));
            Assert.Equal(80, (int)((byte*)&rx.ctrlParams.agc.enable - b));
            Assert.Equal(84, (int)((byte*)&rx.ctrlParams.agc.setPoint_dBfs - b));
        }

        [Theory]
        [InlineData(3.06f, false, false)]
        [InlineData(3.07f, true, false)]
        [InlineData(3.08f, true, false)]
        [InlineData(3.15f, true, false)]
        [InlineData(3.16f, true, true)]
        [InlineData(4.00f, false, true)]
        public void Versioni_della_API(float ver, bool usable, bool untested)
        {
            Assert.Equal(usable, VersionUsable(ver, out bool u));
            Assert.Equal(untested, u);
        }

        [Fact]
        public void Numero_di_serie()
        {
            var d = default(DeviceT);
            var sn = "2232009398"u8;
            for (int i = 0; i < sn.Length; i++) d.SerNo[i] = sn[i];
            Assert.Equal("2232009398", SerialOf(&d));
        }
    }
}
