# Pubblicazione su GitHub

## Descrizione del repository

Testo per il campo **Description**:

> Client desktop Windows per esplorare server OPC UA, leggere e scrivere tag ed esportare snapshot CSV/JSON. C#, WPF, tema scuro e installer x64.

Nome suggerito: `opc-ua-tag-explorer`.

Topic suggeriti: `opc-ua`, `opcua-client`, `wpf`, `csharp`, `dotnet`, `windows`, `industrial-automation`.

Visibilità: **Public**. Licenza del codice originale: **tutti i diritti riservati**. Non scegliere un modello di licenza open source durante la creazione del repository.

## Caricamento

Creare un repository GitHub vuoto, senza aggiungere README o licenza dal sito. Dalla cartella locale, dopo il commit iniziale, collegarlo e caricarlo:

```powershell
git remote add origin https://github.com/UTENTE/opc-ua-tag-explorer.git
git push -u origin main
```

Sostituire `UTENTE` con il proprio account o organizzazione. Il caricamento avviene tramite Git: gli output locali esclusi da `.gitignore` non fanno parte della pubblicazione.

## Release 1.1.0

Creare una release con tag `v1.1.0`, titolo **OPC UA Tag Explorer 1.1.0** e descrizione:

> Client OPC UA per Windows x64 con interfaccia in italiano e tema scuro. Esplorazione dei nodi, lettura manuale o periodica, scrittura con conferma ed esportazione del tag selezionato in CSV/JSON. Installazione per utente con runtime .NET incluso. Destinato a sviluppo e diagnostica su reti fidate; vedere nel README le impostazioni attuali di connessione e certificati.

Allegare il setup e `SHA256SUMS.txt` dalla cartella `installer`; facoltativamente allegare lo ZIP portabile in `artifacts`. Lo screenshot è già incorporato nel README. Per le versioni successive è preferibile distribuire i nuovi binari tramite Releases, evitando di accumularli nella cronologia dei sorgenti.
