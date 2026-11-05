# OPC UA Tag Explorer

Autore: **Antonio Scotto** · Versione 1.1.0

Client desktop per Windows per esplorare i nodi di un server **OPC UA**, leggere i valori dei tag e salvare uno snapshot in CSV o JSON. Sviluppato in C# con WPF e .NET 8, con interfaccia in italiano e tema scuro.

![Interfaccia di OPC UA Tag Explorer](docs/screenshots/opc-ua-tag-explorer.jpg)

*Schermata reale dell'applicazione all'avvio, senza connessione a un impianto.*

## Download e installazione

L'installer per Windows x64 è nella cartella [installer](installer/README.md):

**[Scarica OPC UA Tag Explorer 1.1.0 — Setup Windows x64](installer/OPC-UA-Tag-Explorer-1.1.0-win-x64-Setup.exe)**

Su GitHub aprire il file e scegliere **Download raw file**. Eseguire il setup e seguire la procedura: installa l'app per l'utente corrente e crea il collegamento nel menu Start. Non richiede privilegi di amministratore né l'installazione separata del runtime .NET.

Requisiti: Windows 10/11 a 64 bit e accesso di rete a un server OPC UA. Il pacchetto non include un server OPC UA. Per disinstallare usare **Impostazioni → App → App installate**.

## Funzionalità

- Connessione anonima a un endpoint `opc.tcp://`, per esempio `opc.tcp://localhost:4840`.
- Esplorazione progressiva dell'albero a partire dalla cartella Objects.
- Ricerca per nome nei rami già caricati.
- Visualizzazione di nome, NodeId, tipo, accesso, valore, qualità e timestamp.
- Lettura manuale o aggiornamento automatico ogni secondo.
- Copia negli appunti di valori e metadati.
- Scrittura con conferma sui tag che dichiarano il bit `CurrentWrite` in `AccessLevel`; l'autorizzazione effettiva è verificata dal server.
- Esportazione del **solo nodo selezionato** in CSV o JSON.
- Pannelli ridimensionabili e tema scuro.

## Primo utilizzo

1. Inserire l'endpoint del server e premere **Connetti**.
2. Espandere i rami in **Tag disponibili** per caricarne i nodi.
3. Selezionare una variabile per leggerne valore e metadati.
4. Attivare **Aggiorna ogni secondo** per ripetere la lettura, oppure usare **Leggi**.
5. Usare **Esporta CSV** o **Esporta JSON** per salvare lo snapshot visualizzato.

La ricerca riguarda i rami già aperti, non esegue una scansione completa del server. L'aggiornamento periodico usa letture ripetute, non sottoscrizioni OPC UA. Per scrivere un numero decimale usare il punto; per i booleani usare `true` o `false`. La scrittura è pensata per valori scalari semplici, non per array o strutture.

## Connessione e certificati

Questa versione è destinata a sviluppo e diagnostica su reti fidate: seleziona un endpoint senza richiedere la sicurezza del trasporto, usa una sessione anonima e accetta automaticamente i certificati del server. Non espone impostazioni per credenziali, policy di sicurezza o gestione esplicita della fiducia.

Per ambienti di produzione occorre prima implementare la validazione dei certificati, la selezione delle policy e l'autenticazione richieste dall'impianto. Verificare sempre il tag e le condizioni operative prima di confermare una scrittura.

Il certificato del client viene generato localmente alla prima connessione in `%LOCALAPPDATA%\OpcTagExplorer\pki\own`. Nessun certificato privato è incluso nel repository o nell'installer. La disinstallazione conserva questi dati utente; per rimuoverli eliminare manualmente `%LOCALAPPDATA%\OpcTagExplorer` dopo aver chiuso l'app.

## Compilazione dai sorgenti

Servono Windows e l’SDK .NET 10 (C# 14), mantenendo il target applicativo `net8.0-windows`.

```powershell
dotnet restore .\OpcTagExplorer.csproj --locked-mode
dotnet build .\OpcTagExplorer.csproj -c Release --no-restore
dotnet run --project .\OpcTagExplorer.csproj
```

Per creare il pacchetto portabile e l'installer vedere [installer/README.md](installer/README.md). I certificati, le cartelle di lavoro e gli output intermedi sono esclusi da Git.

## Struttura

| Percorso | Contenuto |
| --- | --- |
| `MainWindow.xaml` / `MainWindow.xaml.cs` | Interfaccia e collegamento al modello della vista |
| `ViewModels/` / `Models/` | Stato dell'interfaccia e modelli dei tag |
| `Services/` | Operazioni OPC UA, esportazione e interazioni utente |
| `Infrastructure/` / `Views/` | Comandi, notifiche e finestre di dialogo |
| `Themes/Dark.xaml` | Stili WPF |
| `installer/` | Setup pronto all'uso, script e istruzioni per ricrearlo |
| `docs/screenshots/` | Screenshot dell'applicazione |
| `docs/licenses/` | Licenze delle dipendenze redistribuite |

## Struttura MVVM

Per generare direttamente una nuova cartella portable e il relativo ZIP in `artifacts`:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Export-Portable.ps1
```

Lo script usa una cartella di compilazione separata, include il runtime .NET e supporta `-OutputDirectory` e `-NoZip`.

- `Models`: nodi, risultati di lettura e dati esportati.
- `ViewModels`: stato della UI, comandi, selezione, ricerca e caricamento dell'albero.
- `Services`: client OPC UA, esportazione e interazioni con finestre/appunti.
- `Infrastructure`: notifiche di proprietà, comandi sincroni/asincroni e tema della barra del titolo.
- `Views`: popup riutilizzabile per errori e conferme.
- `MainWindow.xaml`: interfaccia con binding; il code-behind inoltra gli eventi dell'albero e gestisce il ciclo di vita della finestra.
- `Themes/Dark.xaml`: colori e stili condivisi.

Il ViewModel riceve `IOpcUaClient` e `IUserInteraction` nel costruttore. Non servono framework MVVM o contenitori DI aggiuntivi. Le operazioni sul client sono serializzate; le risposte di una selezione precedente non aggiornano il tag corrente.

## Verifica

```powershell
dotnet run --project .\tests\OpcTagExplorer.Checks\OpcTagExplorer.Checks.csproj --configuration Release
```

I controlli usano un client simulato e verificano ricerca, comandi, permessi, conferma/annullamento della scrittura, cambio selezione durante una lettura, recupero dopo errore di navigazione, esportazione, risorse del tema e ciclo di vita delle finestre WPF. Non richiedono un server OPC UA. Se una versione è aperta e blocca la compilazione, usare un percorso separato:

```powershell
dotnet run --project .\tests\OpcTagExplorer.Checks\OpcTagExplorer.Checks.csproj --configuration Release -p:BaseOutputPath=artifacts/check-build/
```


## Licenza

**Tutti i diritti riservati.** La disponibilità pubblica dei sorgenti non costituisce una licenza open source. Vedere [LICENSE](LICENSE). Le dipendenze mantengono le proprie licenze: [avvisi di terze parti](THIRD-PARTY-NOTICES.md).
