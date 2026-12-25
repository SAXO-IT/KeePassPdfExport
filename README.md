# KeePassPdfExport

PDF-Export für [KeePass 2.x](https://keepass.info/) unter Windows und Linux: Einträge und Gruppen
als übersichtliches Dokument, auf Wunsch mit Firmenlogo, Kopf- und Fußzeile, Wasserzeichen und
Kennwortschutz. TOTP-Einträge erhalten einen QR-Code zum erneuten Einrichten.

*PDF export plugin for KeePass 2.x on Windows and Linux. The user interface is in German.*

![Beispielseite mit erfundenen Daten](docs/beispiel.png)

> **Achtung:** Die PDF enthält Kennwörter und TOTP-Schlüssel im Klartext. Behandle sie wie die
> Zugangsdaten selbst und nutze für die Weitergabe den Kennwortschutz.

## Funktionen

- Export über das Menü von Gruppen und Einträgen oder zwei Schaltflächen in der Symbolleiste
- Titel, Benutzername, Kennwort, URL, Kommentare, Datumsangaben, eigene Felder und Gruppenpfad
- aufgelöste Feldverweise (`{REF:…}`)
- TOTP-Aktivierungs-QR-Code mit Schlüssel im Klartext
- Kopfzeile mit Logo und Firmendaten, Fußzeile, „Seite X von Y“, Wasserzeichen
- Papierformat, Ausrichtung, Seitenränder, Schriftart und Schriftgrößen einstellbar
- Kennwortschutz mit AES-256 (PDF 2.0) oder AES-128 (PDF 1.6)
- Einträge werden möglichst nicht über zwei Seiten getrennt

## Voraussetzungen

| | Windows | Linux |
|---|---|---|
| KeePass | ab 2.60 | ab 2.60 (getestet auch mit 2.57.1) |
| Laufzeit | .NET Framework 4.8, 64 Bit | Mono ab 6.12 |
| Sonstiges | [WebView2](https://developer.microsoft.com/microsoft-edge/webview2/) empfohlen | fontconfig, Liberation-Schriften |

WebView2 ist auf aktuellen Windows-Systemen vorinstalliert. Fehlt es, setzt das Plugin die PDF selbst.

## Installation

Die Dateien liegen unter [Releases](https://github.com/SAXO-IT/KeePassPdfExport/releases).

### Windows

1. KeePass beenden.
2. `KeePassPdfExport-1.0.0-windows.zip` entpacken.
3. Den Ordner `KeePassPdfExport` in den Unterordner `Plugins` von KeePass kopieren, zum Beispiel
   nach `C:\Program Files\KeePass Password Safe 2\Plugins`. Einen vorhandenen Ordner vorher löschen.
4. KeePass starten.

### Fedora und AlmaLinux

Das RPM setzt auf dem [KeePass-Paket von Fedora](https://packages.fedoraproject.org/pkgs/keepass/keepass/)
auf. Unter AlmaLinux kommt es aus EPEL:

```sh
sudo dnf install epel-release                  # nur AlmaLinux
sudo dnf config-manager --set-enabled crb      # nur AlmaLinux
sudo dnf install ./keepass-pdfexport-1.0.0-1.fc44.noarch.rpm
```

| System | KeePass | Paket |
|---|---|---|
| Fedora 44 | 2.62 | `…fc44.noarch.rpm` |
| AlmaLinux 10 | 2.60 | `…el10.noarch.rpm` |
| AlmaLinux 9 | 2.57.1 | `…el9.noarch.rpm` |

### Andere Distributionen

```sh
tar xzf KeePassPdfExport-1.0.0-linux.tar.gz
cd KeePassPdfExport-1.0.0-linux
sudo ./install.sh                 # oder: sudo ./install.sh /pfad/zu/KeePass
sudo ./install.sh --uninstall     # wieder entfernen
```

Benötigt werden die Liberation-Schriften (Debian/Ubuntu: `fonts-liberation`) und
`System.Web.Extensions` für Mono (Debian/Ubuntu: `libmono-system-web-extensions4.0-cil`).

## Bedienung

- **Exportieren:** Rechtsklick auf eine Gruppe oder auf Einträge → **Als PDF exportieren…**
- **Einstellen:** **Extras → KeePassPdfExport → Einstellungen…**

Eine Gruppe wird mit allen Untergruppen exportiert, der Papierkorb nur, wenn er selbst ausgewählt
ist. Es gelten die KeePass-Richtlinien für Export **und** Drucken. Verlangt die Druckrichtlinie den
Hauptschlüssel, wird er abgefragt; in den Einstellungen lässt sich das auch für jeden Export
einschalten.

Die Einstellungen liegen unter `%APPDATA%\KeePassPdfExport\settings.json` bzw.
`~/.config/KeePassPdfExport/settings.json`. Das PDF-Kennwort wird nie gespeichert.

### Platzhalter

In Kopfzeilentext, Fußzeilentext und Wasserzeichen:

| Platzhalter | Bedeutung |
|---|---|
| `{Company}` `{Website}` `{Email}` `{Phone}` | Firmendaten aus den Einstellungen |
| `{Database}` | Name der Datenbank |
| `{Group}` | exportierte Gruppe; bei Einträgen deren gemeinsame Gruppe |
| `{Title}` | Titel des Eintrags oder der Gruppe |
| `{Date}` `{Time}` | Zeitpunkt des Exports |
| `{Page}` `{Pages}` | Seite und Seitenzahl |

### Papier und Ränder

„Automatisch“ übernimmt unter Windows das Papierformat des Standarddruckers und die Ränder aus
**Seite einrichten**. Unter Linux ist es A4, in den USA, Kanada und Mexiko US Letter.

### TOTP

Erkannt werden die KeePass-Felder `TimeOtp-*` und das Feld `otp` mit einer `otpauth://totp`-Adresse,
im KeeOtp-Format oder mit reinem Base32-Schlüssel. HOTP und Steam lassen sich nicht als TOTP
übertragen; diese Felder erscheinen unverändert als Text.

## Unterschiede zwischen Windows und Linux

Unter Windows setzt Chromium (WebView2) die Seiten, unter Linux das Plugin selbst mit PDFsharp. Das
Layout ist nahezu gleich. Unter Linux gilt außerdem:

- Verwendet werden nur TrueType-Schriften. Für fehlende Zeichen springt eine andere installierte
  Schrift ein. Gibt es keine, steht der Codepunkt im Dokument, bei Emoji etwa `[U+1F511]`.
- Schriften mit Schreibrichtung von rechts nach links (Arabisch, Hebräisch) werden nicht richtig gesetzt.

## Selbst bauen

**Windows** (.NET SDK ab Version 8):

```powershell
.\build.ps1 -KeePassDir "C:\Pfad\zu\KeePass" -Test
```

**Linux** (`mono-devel`, `mono-winforms`, `mono-mvc`, `unzip`, `curl`):

```sh
./build-linux.sh --test
```

Das Ergebnis liegt unter `dist/`. Die DLL läuft nur ab der KeePass-Version, gegen die sie gebaut
wurde. Die veröffentlichte Windows-DLL ist deshalb gegen KeePass 2.57.1 gebaut.

Für eine neue Version sind `KeePassPdfExport.csproj`, `packaging/linux/AssemblyInfo.cs`,
`packaging/rpm/keepass-pdfexport.spec`, `CHANGELOG.md` und dieses Dokument anzupassen, und nach der
Veröffentlichung `VersionInfo.txt` für die Update-Prüfung. Wird auf GitHub ein Release mit einem Tag
wie `v1.0.0` angelegt, baut der Ablauf alle Pakete und hängt sie dort an.

## Lizenz

Copyright © 2026 Stefan Hartung

KeePassPdfExport steht unter der GNU General Public License, Version 3 oder später, siehe
[LICENSE.txt](LICENSE.txt). Für die Einbindung des WebView2 SDK gilt eine zusätzliche Erlaubnis nach
Abschnitt 7, siehe [NOTICE.txt](NOTICE.txt).

Mitgelieferte Bibliotheken stehen unter eigenen Lizenzen. Die Texte liegen im Ordner
[licenses](licenses) und jedem Paket bei:

| Bibliothek | Lizenz | Windows | Linux |
|---|---|---|---|
| [PDFsharp](https://github.com/empira/PDFsharp) | MIT | ja | ja |
| [BigGustave](licenses/BigGustave.txt) (in PDFsharp) | Unlicense | – | ja |
| [QRCoder](https://github.com/codebude/QRCoder) | MIT | ja | ja |
| [.NET-Bibliotheken](https://github.com/dotnet/runtime) | MIT | ja | ja |
| [Microsoft Edge WebView2 SDK](https://www.nuget.org/packages/Microsoft.Web.WebView2) | BSD-artig, nur kompiliert | ja | – |

KeePassPdfExport ist ein unabhängiges Projekt und nicht mit KeePass oder den genannten Herstellern
verbunden.
