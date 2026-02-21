# MediaInfo - Media Metadata Editor

## Requisiti di Build
- Windows 10/11
- .NET 8 SDK: https://dotnet.microsoft.com/download/dotnet/8.0

## Compilazione rapida

```cmd
cd MediaInfo
dotnet nuget add source https://api.nuget.org/v3/index.json --name nuget.org
dotnet restore
dotnet build
dotnet run
```

## Pubblicazione come EXE singolo (nessuna installazione richiesta)

```cmd
cd MediaInfo
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

L'eseguibile finale si troverà in:
`MediaInfo\bin\Release\net8.0-windows\win-x64\publish\MediaInfo.exe`

Questo file funziona su qualsiasi PC Windows 10/11 x64 senza installare nulla.

---

## Funzionalità

### Formati supportati
- **Immagini**: JPG, JPEG, PNG, GIF, BMP, TIFF, TIF, WEBP
- **Audio**: MP3, FLAC, OGG, WAV, M4A, AAC, WMA
- **Video**: MP4, MKV, AVI, MOV, WMV, M4V

### Metadati
- **Immagini**: EXIF completo, IPTC, XMP, GPS
- **Audio**: Tutti i tag ID3 (titolo, artista, album, anno, traccia, disco, genere, commento, compositore, copyright, descrizione) + Copertina/Artwork
- **Video**: Tag MP4/MKV + Copertina/Artwork + info tecniche

### Interfaccia
- Si adatta automaticamente al tipo di file aperto
- Drag & drop o File > Apri
- Tema chiaro/scuro automatico (segue Windows)
- 5 lingue: Inglese, Italiano, Tedesco, Francese, Spagnolo

---

## Aggiungere una nuova lingua

In `Localization/Strings.cs`, nella funzione `AddLanguage()`, puoi aggiungere a runtime:

```csharp
Strings.AddLanguage("pt", "Português", new Dictionary<string, string>
{
    ["AppTitle"] = "MediaInfo",
    ["MenuFile"] = "_Arquivo",
    // ... copia tutte le chiavi dall'inglese e traduci
});
```

Oppure aggiungi direttamente un nuovo blocco nel dizionario `_translations` in `Strings.cs`.

---

## Struttura del progetto

```
MediaInfo/
├── MediaInfo.csproj          # Configurazione progetto
├── App.xaml / App.xaml.cs    # Entry point WPF
├── MainWindow.xaml           # Layout UI principale
├── MainWindow.xaml.cs        # Logica UI + gestione eventi
├── Localization/
│   └── Strings.cs            # Tutte le traduzioni (5 lingue)
├── Models/
│   └── MediaFile.cs          # Modello dati file media
└── Services/
    ├── MediaService.cs        # Lettura/scrittura metadati (TagLib + MetadataExtractor)
    └── ThemeService.cs        # Rilevamento tema Windows
```

## Librerie utilizzate
- **TagLibSharp** (MIT): Lettura/scrittura tag audio/video + artwork
- **MetadataExtractor** (Apache 2.0): Lettura EXIF/IPTC/XMP/GPS da immagini
- Entrambe scaricate automaticamente da NuGet al primo build (poi funziona offline)
