# Installer Windows

Il file [OPC-UA-Tag-Explorer-1.1.0-win-x64-Setup.exe](OPC-UA-Tag-Explorer-1.1.0-win-x64-Setup.exe) installa OPC UA Tag Explorer per l'utente corrente in `%LOCALAPPDATA%\Programs\OpcTagExplorer`. Il runtime .NET 8 è incluso. Il collegamento nel menu Start viene creato automaticamente; quello sul desktop è facoltativo.

Il setup non è firmato digitalmente. Verificare l'integrità del download confrontando l'hash SHA-256 con [SHA256SUMS.txt](SHA256SUMS.txt).

```powershell
Get-FileHash .\OPC-UA-Tag-Explorer-1.1.0-win-x64-Setup.exe -Algorithm SHA256
```

## Ricreare i pacchetti

Requisiti: Windows, SDK .NET 10 (C# 14; target applicativo .NET 8) e [Inno Setup 7](https://jrsoftware.org/isdl.php). Il progetto usa un file di lock per le dipendenze NuGet.

Dalla radice del repository:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\installer\build.ps1
```

Se il compilatore Inno Setup non viene trovato automaticamente:

```powershell
.\installer\build.ps1 -IsccPath 'C:\Program Files\Inno Setup 7\ISCC.exe'
```

Per generare soltanto la versione portabile, senza Inno Setup:

```powershell
.\installer\build.ps1 -PortableOnly
```

Output:

- `installer/OPC-UA-Tag-Explorer-<versione>-win-x64-Setup.exe`: installer con disinstallazione.
- `installer/SHA256SUMS.txt`: hash del setup.
- `artifacts/OPC-UA-Tag-Explorer-<versione>-win-x64-portable.zip`: pacchetto portabile, escluso da Git.
- `artifacts/publish/`: applicazione e avvisi di licenza, senza simboli di debug.

La versione è letta da `OpcTagExplorer.csproj`. I pacchetti non includono certificati, credenziali o dati di connessione. Per una nuova versione, aggiornare il numero nel progetto e i collegamenti nei README. È possibile allegare setup e ZIP a una GitHub Release; il setup della prima versione è incluso anche in questa cartella.

## Installazione automatica

```powershell
.\OPC-UA-Tag-Explorer-1.1.0-win-x64-Setup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART
```

Per disinstallare usare le impostazioni di Windows. I certificati in `%LOCALAPPDATA%\OpcTagExplorer` sono dati dell'utente e vengono conservati.
