# Changelog

## 1.0.0

Erste öffentliche Version, für KeePass 2.60 bis 2.62 unter Windows und Linux.
Die folgenden Punkte beschreiben die Änderungen gegenüber dem letzten internen Stand.

### Neu

- Linux-Variante für KeePass mit Mono, als RPM für Fedora und AlmaLinux sowie als Archiv mit
  Installationsskript. Sie setzt das PDF ohne Browser und legt es nur für den Benutzer lesbar ab.
- Einstellungen für Papierformat und Ausrichtung.
- Option, vor jedem Export den Hauptschlüssel abzufragen.
- Fehlt unter Windows die WebView2-Laufzeit, übernimmt der eingebaute PDF-Satz den Export.
- Update-Prüfung über KeePass.

### Inhalt der PDF

- Kennwörter und Benutzernamen verlieren keine Leerzeichen am Anfang oder Ende mehr.
- Erstell- und Änderungsdatum stehen in Ortszeit statt in UTC.
- Feldverweise (`{REF:…}`) werden aufgelöst.
- Eigene Felder wie `password` oder `title` in Kleinschreibung fehlen nicht mehr.
- Beim Export ausgewählter Einträge sind Gruppenpfad und Platzhalter `{Group}` gefüllt.
- Der Papierkorb wird nur noch exportiert, wenn er selbst ausgewählt ist.
- Ein langer Titel ohne Leerzeichen verkleinert nicht mehr das gesamte Dokument.
- Zu lange Texte in Kopf- und Fußzeile werden gekürzt, zu lange Wasserzeichen verkleinert.
- Ohne Standarddrucker gilt A4 statt US Letter, außer in den USA, Kanada und Mexiko.

### TOTP

- HOTP-, Steam- und MD5-Einträge ergeben keinen falschen TOTP-QR-Code mehr. Ihre Felder werden
  stattdessen ausgegeben.
- KeeOtp-Einträge behalten ihren Algorithmus (SHA-256, SHA-512) und ihre Schlüsselkodierung.
- Ungültige Werte für Stellenzahl oder Zeitraum werden nicht mehr stillschweigend ersetzt.
- Ein unbrauchbares Feld `otp` verdeckt nicht mehr die nativen KeePass-Felder. Diese haben Vorrang.
- Weichen beide Schlüssel voneinander ab, bleibt das Feld `otp` im PDF sichtbar.

### Sicherheit

- Während des Exports kann KeePass weder gesperrt noch geschlossen werden. Solange ein Dialog offen
  ist, wartet die automatische Sperre.
- PDF-Kennwörter, die das gewählte Verfahren nicht vollständig auswertet, werden abgelehnt
  (AES-128: höchstens 32 Zeichen, nur westeuropäische Zeichen; AES-256: höchstens 127 Bytes).
- Eine vorhandene Zieldatei bleibt erhalten, wenn das Speichern fehlschlägt.
- `System.Security.Cryptography.Pkcs.dll` 8.0.1 (GHSA-846f-f764-76mx) wird nicht mehr ausgeliefert,
  ebenso weitere ungenutzte Bibliotheken.

### Bedienung und Technik

- Der Menüpunkt unter „Extras“ heißt **KeePassPdfExport**, wie es die KeePass-Namensregeln verlangen.
- Die Dialoge passen sich jeder Bildschirmskalierung an und bleiben auf kleinen Bildschirmen bedienbar.
- Menüs und Symbolleiste werden nur noch bei Änderungen aktualisiert statt ständig im Leerlauf.
- Die Bibliotheken anderer Plugins werden nicht mehr versehentlich aus dem eigenen Ordner bedient.
- Ein beendeter WebView2-Prozess blockiert KeePass nicht mehr.
