<a href="https://github.com/IZ0JNY/CWKey/releases/latest"><img src="docs/images/cwkey-banner.png" alt="Download CWKey 1.0" width="100%"></a>

**[⬇ Download CWKey 1.0](https://github.com/IZ0JNY/CWKey/releases/latest)**

# HF-Sun-SDR · CWKey

*English: CWKey (formerly SunKey) is a lightweight CW decoder, skimmer and keyer for SunSDR via TCI, for FlexRadio 6000/8000 series via the SmartSDR API and for the Yaesu FTDX10 via USB CAT (decoder and keyer; skimmer with an SDR on the RF tap sending IQ through a virtual audio cable), for Windows, Linux and macOS, with an Italian/English interface. See the [English manual](docs/MANUAL.md).*

Decodificatore, skimmer e keyer CW per **SunSDR2 DX** (e le altre radio con **ExpertSDR3**), collegato alla radio con il **TCI**, e per i **FlexRadio serie 6000 e 8000** (FLEX-6400/6500/6600/6700, FLEX-8400/8600, Aurora) con l'**API di SmartSDR** v3/v4: niente cavi audio, niente schede virtuali. La radio si sceglie in ⚙ › Radio. Prima si chiamava **SunKey**. Scritto in C# con .NET 8 e Avalonia, per Windows, Linux e macOS.

### FlexRadio (API SmartSDR)

- Indirizzo vuoto: la radio si trova in rete dal pacchetto di discovery (UDP 4992); comandi e stati su TCP 4992.
- CWKey si lega (`client bind`) alla postazione di SmartSDR o Maestro aperta e segue la slice con la TX, oppure la slice A…H scelta.
- Audio per il decodificatore: flusso `dax_rx` in rete (VITA-49, float32 a 24 kHz) sul canale DAX della slice o su quello scelto; non serve il programma DAX.
- Keyer: **CWX** della radio (`cwx send`, eco dei caratteri da `cwx sent=`); il break-in va acceso in SmartSDR. Pitch CW letto da `transmit pitch=`.
- Skimmer: flusso `dax_iq` del panorama della slice a 48/96/192 kHz. Spot e 599 sul panorama di SmartSDR (`spot add`). L'XIT/split è l'XIT della slice (±99,999 kHz).
- Il ritardo PTT → CW è il TX Delay di SmartSDR e CWKey non lo cambia.
- Provato su un FLEX-8600. Su Windows, con la rete impostata come «Pubblica», il firewall può bloccare audio e IQ in arrivo dalla radio: aggiungi CWKey alle app consentite (Rete privata e pubblica).

### Yaesu FTDX10 (CAT sul cavo USB)

- Un solo cavo USB tra radio e PC: il FTDX10 si presenta come due porte COM (CP2105: **Enhanced** e **Standard**) e una scheda audio **USB Audio CODEC**. In ⚙ › Radio scegli «Yaesu FTDX10», la porta CAT (Enhanced) e la stessa velocità del menu della radio **CAT RATE**.
- **OmniRig** (Windows): in ⚙ › Radio › CAT scegli «OmniRig Rig1» o «Rig2» invece della porta COM. OmniRig tiene la porta della radio e la divide con CW Skimmer, SDRuno, il log e CWKey (FTDX10 → OmniRig → CW Skimmer / SDRuno / CWKey). Frequenza, modo, split, TX e pitch arrivano dalle proprietà di OmniRig; velocità e memoria del keyer e XIT passano alla radio con i comandi CAT di OmniRig (SendCustomCommand). La manipolazione DTR/RTS resta sulla porta Standard, che OmniRig non usa.
- Frequenza, modo (CW-U/CW-L), split, TX, velocità del keyer (KS) e pitch CW (KP) si leggono dalla radio ogni 200 ms; il clic sulla cascata e l'XIT/split muovono VFO A e VFO B.
- Audio per il decodificatore dalla scheda USB della radio (PortAudio, Windows, Linux e macOS); si può scegliere un'altra scheda in ⚙.
- Trasmissione CW a scelta: **keyer della radio** via CAT (il testo va nella memoria del keyer a pezzi di 50 caratteri e parte con KY; il break-in della radio va acceso) oppure **DTR/RTS** della porta Standard: CWKey fa il tempo dei segni; **KEY** su DTR o RTS e **PTT** a scelta via CAT (TX1), sull'altra linea della stessa porta (DTR o RTS) o nessuno (solo break-in), con il ritardo PTT → CW. Sulla radio le stesse linee nei menu della porta USB.
- Le porte COM compaiono con il loro nome (Windows: «Silicon Labs Dual CP2105 … Enhanced / Standard COM Port»; Linux: da /dev/serial/by-id), e la Enhanced è proposta da sola per il CAT.
- **Skimmer con un SDR sul tap RF**: il FTDX10 non manda IQ al PC, ma se un SDR è collegato al tap RF della radio, il suo programma (HDSDR, SDR Console, SDR#…) manda l'IQ stereo in un cavo audio virtuale (VAC, VB-Cable) come per CW Skimmer. In ⚙ › Radio scegli quella scheda in «IQ dell'SDR» e scrivi il **centro dell'SDR** (il LO, per esempio 14040 kHz; 0 = uguale al VFO A se il programma dell'SDR resta centrato sulla radio) e un'eventuale correzione in Hz. Larghezza 48/96/192 kHz e «Spettro rovesciato» sono quelli dello skimmer. Se cambi banda sulla radio ma non sull'SDR, CWKey lo segnala.
- **SDRplay diretto (RSP1A, RSP1B, RSPdx…)**: in «IQ dell'SDR» scegli «SDRplay RSP diretto». CWKey apre il ricevitore con la **SDRplay API 3.x** (installata con SDRuno o a parte; la libreria non è dentro CWKey), senza SDRuno né cavo audio virtuale, e lo **accorda da solo** sulla frequenza del FTDX10: resta fermo mentre giri la manopola dentro la banda dello skimmer e si sposta quando ne esci o cambi banda. In ⚙: LNA, riduzione di guadagno, AGC, correzione in ppm e notch broadcast. Il ricevitore può essere aperto da un solo programma per volta (SDRuno chiuso). Prova sul ricevitore: `sunkey-cli rsp-test --freq 14040000` mostra i valori letti dalla API, i campioni al secondo, il livello e quello che lo skimmer decodifica.
- Non ci sono spot sul panorama della radio.
- Funziona con lo stesso CAT anche su FTDX101D/MP e FT-710 (non provato). *Da provare sulla radio: i comandi KM/KY del keyer.*

<p>
<img src="docs/images/skimmer.png" width="420" alt="Skimmer con le frecce dei 599">
<img src="docs/images/decodifica.png" width="420" alt="Decodifica sul pitch">
</p>

<!-- cwkey-donate -->
---

### ☕ Offrimi un caffè / Buy me a coffee

CWKey è gratuito per tutti. Però, se lo usi, ti piace e vuoi contribuire allo sviluppo e alle ore spese per realizzarlo, è apprezzata una quota anche simbolica con PayPal.  
*CWKey is free for everyone. But if you use it, like it and want to contribute to its development and to the hours spent making it, even a token amount via PayPal is appreciated.*

[![PayPal 5 €](https://img.shields.io/badge/PayPal-5%20%E2%82%AC-8a949c?logo=paypal&logoColor=white)](https://paypal.me/IZ0JNY/5EUR) [![PayPal 10 €](https://img.shields.io/badge/PayPal-10%20%E2%82%AC-b5952f?logo=paypal&logoColor=white)](https://paypal.me/IZ0JNY/10EUR) [![PayPal 25 €](https://img.shields.io/badge/PayPal-25%20%E2%82%AC-b87333?logo=paypal&logoColor=white)](https://paypal.me/IZ0JNY/25EUR) [![PayPal 50 €](https://img.shields.io/badge/PayPal-50%20%E2%82%AC-c9a227?logo=paypal&logoColor=white)](https://paypal.me/IZ0JNY/50EUR) [![PayPal Offerta libera · Any amount](https://img.shields.io/badge/PayPal-Offerta%20libera%20%C2%B7%20Any%20amount-5f6b78?logo=paypal&logoColor=white)](https://paypal.me/IZ0JNY)

---

## Cosa fa

- **Decodifica con la rete neurale DeepCW** (modello «narrow» di [e04/deepcw-engine](https://github.com/e04/deepcw-engine), licenza MIT, dentro il programma con ONNX Runtime): guarda solo 37 Hz attorno al segnale, regge rumore, QSB e stazioni forti vicine; il testo arriva con circa 2 s di ritardo. Resta anche il decodificatore classico (immediato, misura la velocità), selezionabile in ⚙.
- **Pitch preso dalla radio**: il TCI non ha un comando per il pitch, quindi il programma lo ricava dal filtro di ricezione di ExpertSDR3 (RX_FILTER_BAND se è in Hz audio, altrimenti il centro della banda del filtro visto nell'audio) e **si aggancia al segnale più vicino** al pitch, entro ±70 Hz, non al più forte: una stazione forte accanto non ruba più la decodifica.
- **Cascata orizzontale** come DeepCW: il tempo scorre verso destra, la frequenza è in verticale, sotto compaiono le lettere allineate ai segni che le hanno prodotte (grigie finché DeepCW non è sicuro, poi bianche). Rotella: velocità della cascata (3–20 s visibili); Ctrl + rotella: intensità; cursore ☀ o Maiusc + rotella: bianco dei segnali forti (a zero i picchi restano verdi e non abbagliano). Il bordo sotto la cascata si trascina per allargarla.
- **Schermi grandi ad alta risoluzione**: zoom di tutta l'interfaccia con Ctrl + «+», Ctrl + «−» e Ctrl + 0, oppure in ⚙ (100–250 %); in automatico si ingrandisce sui monitor molto larghi in punti logici (per esempio 4K al 100 %).
- **Rapporto linea/punto e peso adattivi** nel decodificatore classico: oltre alla velocità misura a parte punti, linee e pause tra gli elementi, così regge linee da 2:1 a 4:1 (bug, mano, keyer con peso) e il peso del keyer, che allunga i segni e accorcia le pause. In alto compaiono velocità e rapporto (per esempio «24 WPM 2,8:1»). DeepCW si adatta da solo: nelle prove da 2:1 a 4:1 e con peso da −30 % a +40 % sbaglia meno del 3 %.
- **In ricezione la radio non si tocca**: il pitch si legge da ExpertSDR3 e non si cambia; è il decodificatore che insegue la stazione (±100 Hz attorno al pitch) e si adatta da solo. L'**autocentratura (AFC)**, che invece sposta il VFO A per rimettere il segnale sul pitch, è spenta di base e si accende col tasto AFC. Un clic su una traccia della cascata porta la radio su quel segnale.
- **Testo subito**: DeepCW mostra in grigio quello che sta sentendo (ultimi 2 s, aggiornato ogni 250 ms) e lo conferma in bianco appena è sicuro.
- **● Rec**: salva l'ultimo minuto di audio in un WAV (Documenti › CWKey), per riprovare un caso difficile con `sunkey-cli deepcw file.wav`.
- **Skimmer** su tutta la banda del flusso IQ (48, 96 o 192 kHz): una FFT ogni 5 ms divide la banda in righe da 47 Hz, trova i segnali sopra il rumore e dà a ognuno il suo decodificatore. Elenco con frequenza, nominativo, velocità e testo; doppio clic porta la radio sul segnale e apre la decodifica, con in cima il testo che lo skimmer aveva già decodificato su quella frequenza (lo skimmer resta acceso dietro e l'elenco non si perde). **I 48 segnali più forti** (numero regolabile in ⚙) sono decodificati anche con **DeepCW**: ogni segnale viene estratto dal flusso IQ (conversione, CIC e FIR fino a 3200 Hz) e passato alla rete neurale; i calcoli si dividono sui core del PC.
- **Funzione 599** per i pile-up in split: dove lo skimmer decodifica un 599 o un 5NN mette una **freccia rossa (l'ultimo)** e una **arancione (il penultimo)**, sulla striscia della banda e nell'elenco. Lì il DX sta ascoltando. Clic sinistro sulla striscia: ascolto (VFO A); clic destro: frequenza di trasmissione in split (VFO B, attiva lo split). Con «Spot su ExpertSDR» le frecce compaiono anche sul panorama della radio come spot «599-1» e «599-2».
- **Trasmissione CW** con il keyer di ExpertSDR3 (`CW_MACROS`): scheda **Macro** con 16 messaggi tutti modificabili: F1–F8 e un secondo banco con **Maiusc + F1…F8** (tenendo premuto Maiusc i tasti mostrano il secondo banco; Maiusc + clic lo trasmette), variabili `{MYCALL}` `{CALL}` `{RST}` `{NR}` `{NAME}`, abbreviazioni unite `|SK|` `|KN|`, `>` e `<` per alzare o abbassare la velocità di 2 WPM da quel punto (come in N1MM), riga per scrivere a mano (Invio), **Esc** ferma subito. **Log QSO** (tasto o Ctrl + Invio): il QSO va a **Log4OM** via UDP con lo stesso protocollo di WSJT-X e JTDX (messaggio «Logged ADIF»), quindi basta la connessione UDP in ingresso che si usa già per JTDX (tipo JT_MESSAGE, porta 2237); in ⚙ si può scegliere anche l'ADIF in testo per una connessione ADIF_MESSAGE e si aggiunge anche a `Documenti\CWKey\cwkey.adi`, importabile in qualunque log. **✕ Pulisci** (o Ctrl + Canc) svuota lo schermo di decodifica. **XIT** in alto a sinistra, dopo frequenza e modo: split di trasmissione di al massimo ±50 Hz per entrare nei pileup (clic accende/spegne, rotella ±10 Hz, Maiusc + rotella ±1 Hz, clic destro cambia il segno; usa l'XIT di ExpertSDR3 e segue il VFO). **Ritardo PTT → CW** impostabile in ⚙ (30 ms di partenza), per dare tempo ai relè di amplificatore e antenna. I caratteri trasmessi scorrono sotto in arancione, in sincrono con l'aria (`CW_MON`); clic destro sulla riga la cancella.
- **Finestra piccola** da mettere sopra ExpertSDR3: sempre in primo piano (📌) e **sfondo trasparente regolabile** (◐: clic per i passi, rotella per regolare fine). Il testo resta pieno, sotto si vedono cascata e segnali di ExpertSDR3.
- **Nominativi sulla cascata**: quelli decodificati in verde e quelli del **DX cluster** in azzurro (◆), alla loro frequenza; anche sulla striscia di banda dello skimmer. Pulsante **Cluster** sì/no sopra il testo. Il cluster arriva da Log4OM: attiva il suo «Cluster server» interno e scrivi la porta in ⚙ › DX cluster (di partenza `127.0.0.1:7373`); va bene anche un qualunque DX cluster telnet, il login è il tuo nominativo. Il nominativo scritto a mano va anche nella casella di **Log4OM** (messaggio «Status» di WSJT-X, sulla stessa connessione UDP del Log QSO).
- **Spot ai programmi di log**: server Telnet su `localhost:7300` in formato DX cluster («DX de IZ0JNY-#: …»), per N1MM+, Log4OM, DXLab e simili. Idea presa da SDC di UT4LW.

## Velocità

Misure con `sunkey-cli bench-skimmer` su un core di un Xeon a 2,1 GHz (stazioni sintetiche con rumore, 14–44 WPM):

| Banda IQ | Stazioni | SNR (500 Hz) | Decodificate | CPU |
|---|---|---|---|---|
| 48 kHz | 30 | 10 dB | 30 su 30 | 5 % di un core |
| 192 kHz | 150 | 10 dB | 150 su 150 | 4 % di un core |
| 192 kHz | 400 | 6 dB | 400 su 400 | 4,8 % di un core |

Con DeepCW (`--deep 48`, 20 s di segnale, SNR 3 dB): a 96 kHz 40 stazioni su 40 con il nominativo giusto contro 0 su 40 del solo decodificatore classico; a SNR 0 dB 38 su 40. Costo: circa lo 0,6 % di un core per segnale con DeepCW (48 segnali a 192 kHz: 34 % di un core, diviso sui core).

Il motore (cartella `src/HfSunSdr.Core`) è separato dall'interfaccia, senza allocazioni nel ciclo dell'audio: se un giorno servisse, si può riscrivere in C++ o Rust senza toccare il resto.

Qualità del decodificatore singolo, `sunkey-cli bench-hard` (25 WPM, manipolazione a mano, errore sui caratteri, SNR in 500 Hz):

| Segnale | Classico | DeepCW |
|---|---|---|
| SNR 3 dB | 9 % | 0 % |
| SNR 0 dB | 100 % | 0,6 % |
| SNR −3 dB | 100 % | 14 % |
| QSB di 20 dB | 83 % | 0 % |
| stazione 30 dB più forte a 150 Hz | 95 % | 23 % |
| pitch sbagliato di 20 Hz | 4 % | 0 % |

Classico e DeepCW insieme usano lo 0,9 % di un core.

## Scaricare e installare

Dalla pagina [Releases](https://github.com/IZ0JNY/CWKey/releases/latest):

- **Manuale** con tutte le schermate: [italiano](docs/MANUALE.md) ([PDF](docs/CWKey-Manuale.pdf)) · [English](docs/MANUAL.md) ([PDF](docs/CWKey-Manual.pdf)).
- **Windows 10/11 (64 bit)**: `CWKey-Setup.exe` è l'installer con la scelta della lingua (italiano o inglese). Windows avvisa che non è firmato: «Ulteriori informazioni» › «Esegui comunque».
- **Linux (x86_64)**: `CWKey-x86_64.AppImage`. Rendilo eseguibile (`chmod +x CWKey-x86_64.AppImage`) e avvialo con un doppio clic.
- **macOS**: `CWKey-macOS-AppleSilicon.zip` (M1/M2/M3/M4) o `CWKey-macOS-Intel.zip`. Scompatta e trascina «CWKey» in Applicazioni. Il programma non è firmato da Apple: al primo avvio clic destro › «Apri» › «Apri»; se macOS dice che è danneggiato, dal Terminale `xattr -cr "/Applications/CWKey.app"`.

ExpertSDR3 gira solo su Windows: su Linux e macOS si indica in ⚙ l'indirizzo del PC Windows con la radio (TCI in rete).

## Come si usa

1. In ExpertSDR3 attiva il server TCI (Opzioni › TCI, porta di solito **40001**).
2. Avvia **CWKey**. Si collega da solo a `127.0.0.1:40001`; indirizzo e porta si cambiano in ⚙.
3. Metti la radio in CW. **Decodifica**: il testo del segnale sul pitch. **Skimmer**: tutta la banda. **Macro**: i tuoi messaggi.
4. In ⚙ imposta il tuo nominativo e la larghezza di banda dello skimmer. Il pitch lo prende dalla radio; se non lo riconosce, impostalo uguale a quello di ExpertSDR3.
5. **Database dei nominativi**: metti `SCP.DB` (o `MASTER.SCP`) accanto al programma, oppure scegli il file in ⚙. Lo skimmer preferisce i nominativi noti e corregge quelli sbagliati di un solo punto o linea.

6. **Doppio clic su un nominativo** nel testo decodificato: se il prefisso è in `cty.dat` (lo stesso di N1MM+, Log4OM e WSJT-X, una copia è dentro il programma) va nella casella del nominativo e in Log4OM; se non è un nominativo valido viene scartato con un avviso in rosso in alto. Un `cty.dat` più recente accanto al programma ha la precedenza.
7. **Cambio di frequenza**: girando la manopola o cambiando banda (da 300 Hz in su, a manopola ferma) lo schermo di decodifica si pulisce; se vai su un segnale che lo skimmer stava già seguendo riparte dal testo dello skimmer. Si spegne in ⚙.
8. **©** in alto: autori, licenza e «Controlla aggiornamenti». All'avvio CWKey guarda da solo su GitHub se c'è una versione nuova e mostra un tasto verde **⬆** che scarica il file per il tuo sistema (si spegne in ⚙ › Aggiornamenti).

Per provare senza radio: `sunkey-cli simulate` fa da ExpertSDR3 finto su `127.0.0.1:40001`, con audio e flusso IQ pieni di stazioni CW.

## Strumenti a riga di comando

```
sunkey-cli decode registrazione.wav [--pitch 600]        decodifica un file WAV
sunkey-cli synth prova.wav "CQ DE IZ0JNY K" --wpm 25 --snr 6 --jitter 0.1
sunkey-cli simulate [--port 40001]                      radio finta TCI
sunkey-cli deepcw registrazione.wav [--pitch 600]        decodifica un file WAV con DeepCW
sunkey-cli bench                                        qualità del decodificatore classico
sunkey-cli bench-hard                                   classico e DeepCW su segnali difficili
sunkey-cli scp SCP.DB IZ0JNY K3LE                       prova il database dei nominativi
sunkey-cli bench-skimmer --rate 192000 --stations 400   velocità dello skimmer
```

## Compilare

```
dotnet test                                                   # 102 test, anche con la radio simulata
dotnet publish src/HfSunSdr.App -c Release -r win-x64         # eseguibile unico per Windows
```

La compilazione automatica su GitHub (Actions) prepara a ogni modifica l'installer per Windows, l'AppImage per Linux (`packaging/linux`) e le app per macOS Apple Silicon e Intel (`packaging/macos`).

## Riferimenti

- Specifica ufficiale TCI 2.1 di Expert Electronics: https://github.com/ExpertSDR3/TCI. Dalla specifica: i caratteri riservati nelle macro si sostituiscono (`:`→`^`, `,`→`~`, `;`→`*`), `RX_SENSORS` sostituisce `RX_SMETER`, audio a 8/12/24/48 kHz, intestazione dei flussi di 64 byte.
- DeepCW di e04 (MIT): modello e riferimento Python da cui viene il porting in C#. Articolo di IZ5FSA su ARI Scandicci: https://www.ariscandicci.it/wordpress/39988/
- Parte del codice viene da [IP-TRX-CTRL](https://github.com/ic8tem/IP-TRX-CTRL) di IC8TEM (collegamento TCI, decodificatore, cascata, macro), adattato a un programma locale solo CW. Dettagli in `THIRD-PARTY-NOTICES.txt`.

## Autori e licenza

Sviluppato da **IZ0JNY**, con **IC8TEM** (Costantino Cerrotta) come co-sviluppatore.

GNU General Public License v3.0 o successiva (file `LICENSE`). Copyright (C) 2026 IZ0JNY; parti Copyright (C) 2026 Costantino Cerrotta IC8TEM. Uso radioamatoriale, senza alcuna garanzia.
