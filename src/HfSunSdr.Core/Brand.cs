// HF-Sun-SDR — decodificatore e keyer CW per SunSDR2 DX via TCI
// Copyright (C) 2026 IZ0JNY
// SPDX-License-Identifier: GPL-3.0-or-later

namespace HfSunSdr
{
    /// <summary>
    /// Nome dell'edizione: CWKey (normale, prima si chiamava SunKey) o SunKeyMB1 (per il PC interno dell'Expert Electronics MB1),
    /// scelto alla compilazione con «-p:Edition=MB1». Tutto ciò che porta il nome del programma passa da qui.
    /// </summary>
    public static class Brand
    {
#if MB1
        public const string Name = "SunKeyMB1";
        public const bool IsMB1 = true;
        /// <summary>Le release di SunKeyMB1 hanno tag «mb1-v0.5.6», così non si mescolano a quelle di SunKey.</summary>
        public const string TagPrefix = "mb1-v";
        /// <summary>Impostazioni in %APPDATA%: cartella propria, SunKey e SunKeyMB1 possono stare sullo stesso PC.</summary>
        public const string SettingsFolder = "SunKeyMB1";
        public const string AdiFile = "sunkeymb1.adi";
#else
        public const string Name = "CWKey";
        public const bool IsMB1 = false;
        public const string TagPrefix = "v";
        /// <summary>Stessa cartella delle impostazioni di SunKey: chi aggiorna ritrova tutto.</summary>
        public const string SettingsFolder = "HF-Sun-SDR";
        public const string AdiFile = "cwkey.adi";
#endif
        /// <summary>Cartella in Documenti (registrazioni, log ADIF, MASTER.SCP scaricato).</summary>
        public const string DocsFolder = Name;
        /// <summary>Edizione con release proprie (tag con prefisso), che non sono la «latest» del repository.</summary>
        public const bool IsSideEdition = IsMB1;

        /// <summary>La radio scelta nelle impostazioni è un FlexRadio (API SmartSDR) invece di un SunSDR (TCI).</summary>
        public static volatile bool Flex;
        /// <summary>La radio scelta è una Yaesu FTDX10 (CAT sul cavo USB).</summary>
        public static volatile bool Yaesu;
        /// <summary>Il programma della radio su cui vanno gli spot: ExpertSDR3 o SmartSDR (con il FTDX10 la radio stessa).</summary>
        public static string RadioApp => Yaesu ? "FTDX10" : Flex ? "SmartSDR" : "ExpertSDR3";
        /// <summary>Il collegamento con la radio: TCI, l'API di SmartSDR o il CAT.</summary>
        public static string Link => Yaesu ? "CAT" : Flex ? "SmartSDR" : "TCI";
    }
}
