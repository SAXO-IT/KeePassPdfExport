// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using KeePassLib;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace KeePassPdfExport.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        // Aufruf ohne Parameter: alle Prüfungen.
        //   --samples ORDNER   zusätzlich Beispiel-PDFs (und unter Windows das HTML) ablegen
        //   --webview DATEI    nur Windows: vollständigen Weg über WebView2 prüfen
        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                if (args.Length == 2 && args[0] == "--webview") return WebViewCheck.Run(args[1]);
                if (args.Length == 4 && args[0] == "--brand") return Brand(args[1], args[2], args[3]);

                Otp();
                Templates();
                Settings();
                Names();
                Passwords();
                Geometry();
                Collecting();
                Layout();
                Files();
                Pdf((args.Length == 2 && args[0] == "--samples") ? args[1] : null);
            }
            catch (Exception ex)
            {
                Console.WriteLine("FEHLER: " + ex);
                return 1;
            }
            Console.WriteLine(_passed + " Prüfungen bestanden, " + _failed + " fehlgeschlagen.");
            return (_failed == 0) ? 0 : 1;
        }

        internal static void Check(string name, bool ok, string detail = null)
        {
            if (ok) { ++_passed; return; }
            ++_failed;
            Console.WriteLine("FEHLER: " + name + (detail != null ? " [" + detail + "]" : string.Empty));
        }

        private static void Equal(string name, string expected, string actual)
        {
            Check(name, string.Equals(expected, actual, StringComparison.Ordinal), "erwartet '" + expected + "', erhalten '" + actual + "'");
        }

        private static OtpActivation Read(params string[] fields)
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            for (int i = 0; i < fields.Length; i += 2) d[fields[i]] = fields[i + 1];
            return OtpReader.TryRead(delegate(string name)
            {
                string value;
                return d.TryGetValue(name, out value) ? value : string.Empty;
            }, "Titel & Co", "user@example.org");
        }

        private static string Uri(params string[] fields)
        {
            OtpActivation otp = Read(fields);
            return (otp != null) ? otp.Uri : "(kein TOTP)";
        }

        private static void Otp()
        {
            const string key = SampleData.Key20;
            const string prefix = "otpauth://totp/Titel%20%26%20Co:user%40example.org?secret=";
            const string issuer = "&issuer=Titel%20%26%20Co";
            string standard = prefix + key + issuer + "&algorithm=SHA1&digits=6&period=30";

            Equal("nativ Base32", standard, Uri("TimeOtp-Secret-Base32", key));
            Equal("nativ UTF-8", standard, Uri("TimeOtp-Secret", "12345678901234567890"));
            Equal("nativ Hex", standard, Uri("TimeOtp-Secret-Hex", "3132333435363738393031323334353637383930"));
            Equal("nativ Base64", standard, Uri("TimeOtp-Secret-Base64", "MTIzNDU2Nzg5MDEyMzQ1Njc4OTA="));
            Equal("nativ mit Parametern", prefix + key + issuer + "&algorithm=SHA256&digits=8&period=60",
                Uri("TimeOtp-Secret-Base32", key, "TimeOtp-Algorithm", "HMAC-SHA-256", "TimeOtp-Length", "8", "TimeOtp-Period", "60"));
            Equal("nativ ungültige Länge", "(kein TOTP)", Uri("TimeOtp-Secret-Base32", key, "TimeOtp-Length", "12"));

            string uri = "otpauth://totp/ACME:bob?secret=" + key + "&issuer=ACME";
            Equal("URI bleibt erhalten", uri, Uri("otp", uri));
            Equal("URI mit Leerzeichen im Schlüssel", prefix.Replace("Titel%20%26%20Co", "ACME") + key + "&issuer=ACME&algorithm=SHA1&digits=6&period=30",
                Uri("otp", "otpauth://totp/ACME:bob?secret=GEZD%20GNBV%20GY3T%20QOJQ%20GEZD%20GNBV%20GY3T%20QOJQ&issuer=ACME"));
            Equal("reiner Schlüssel", standard, Uri("otp", "gezd gnbv gy3t qojq gezd gnbv gy3t qojq"));
            Equal("reiner Schlüssel mit Padding", "JBSWY3DPEE", Read("otp", "JBSWY3DPEE======").Key);
            Equal("KeeOtp", prefix + key + issuer + "&algorithm=SHA512&digits=8&period=60",
                Uri("otp", "key=" + key + "&step=60&size=8&type=Totp&otpHashMode=Sha512"));
            Equal("KeeOtp2 Base64", key, Read("otp", "key=MTIzNDU2Nzg5MDEyMzQ1Njc4OTA%3d&encoding=Base64").Key);

            // Nichts davon darf als gewöhnlicher TOTP-Code ausgegeben werden.
            Equal("otpauth HOTP", "(kein TOTP)", Uri("otp", "otpauth://hotp/A:b?secret=" + key + "&counter=1"));
            Equal("KeeOtp HOTP", "(kein TOTP)", Uri("otp", "key=" + key + "&type=Hotp&counter=5"));
            Equal("Steam KeePassXC", "(kein TOTP)", Uri("otp", "otpauth://totp/Steam:g?secret=" + key + "&encoder=steam"));
            Equal("Steam KeeOtp2", "(kein TOTP)", Uri("otp", "key=" + key + "&type=Steam"));
            Equal("MD5", "(kein TOTP)", Uri("otp", "otpauth://totp/A?secret=" + key + "&algorithm=MD5"));
            Equal("URI ohne Schlüssel", "(kein TOTP)", Uri("otp", "otpauth://totp/A?issuer=B"));
            Equal("Unsinn", "(kein TOTP)", Uri("otp", "siehe Tresor!"));
            Equal("leer", "(kein TOTP)", Uri());
            Equal("defektes otp-Feld verdeckt native Daten nicht", standard,
                Uri("otp", "otpauth://totp/A?issuer=B", "TimeOtp-Secret-Base32", key));

            OtpActivation same = Read("otp", uri, "TimeOtp-Secret-Base32", key);
            Equal("gleicher Schlüssel: URI", uri, same.Uri);
            Check("gleicher Schlüssel: beide Felder abgedeckt", same.UsesField("otp") && same.UsesField("TimeOtp-Secret-Base32"));
            OtpActivation differs = Read("otp", "JBSWY3DPEHPK3PXP", "TimeOtp-Secret-Base32", key);
            Check("anderer Schlüssel bleibt sichtbar", differs.Key == key && !differs.UsesField("otp"));
            Check("zu langer Text ergibt keinen QR-Code", OtpReader.TryRead(
                n => (n == "TimeOtp-Secret-Base32") ? key : string.Empty, new string('T', 3000), "u") == null);
        }

        private static void Templates()
        {
            PdfExportSettings s = SampleData.CreateBrandedSettings();
            PdfExportDocumentContext c = SampleData.CreateContext();
            Equal("Platzhalter", "Seite 2/9 25.12.2026 18:05", PdfTemplateEngine.Expand("Seite {Page}/{Pages} {Date} {time}", s, c, 2, 9));
            Equal("keine doppelte Ersetzung", "Firma {Page}", PdfTemplateEngine.Expand("{Title}", s, c, 2, 9));
            Equal("unbekannter Platzhalter", "{Foo}", PdfTemplateEngine.Expand("{Foo}", s, c, 1, 1));
            Equal("leer", string.Empty, PdfTemplateEngine.Expand(null, s, c, 1, 1));
        }

        private static void Settings()
        {
            PdfExportSettings s = new PdfExportSettings { PaperFormat = "a5", Orientation = "quer", HeaderHeightMm = double.NaN };
            s.Normalize();
            Check("Normalisierung", s.PaperFormat == "A5" && s.Orientation == "Auto" && s.HeaderHeightMm == 18 && s.FontName == "Arial");
            PdfExportSettings clone = s.Clone();
            clone.CompanyName = "X";
            Check("Kopie ist unabhängig", s.CompanyName != "X");
        }

        private static void Names()
        {
            Equal("Dateiname", "a_b_c_.pdf", KeePassPdfExportExt.CreateFileName(" a/b:c? "));
            Equal("Dateiname leer", "KeePass-Export.pdf", KeePassPdfExportExt.CreateFileName(null));
            Equal("Dateiname nur Punkte", "KeePass-Export.pdf", KeePassPdfExportExt.CreateFileName("..."));
            Check("Dateiname gekürzt", KeePassPdfExportExt.CreateFileName(new string('x', 119) + "🔑🔑").Length == 123);
        }

        private static void Passwords()
        {
            Check("AES-256 mit Euro", PdfPasswordPromptForm.CheckPassword("Käse€", false) == null);
            Check("AES-256 zu lang", PdfPasswordPromptForm.CheckPassword(new string('ä', 64), false) != null);
            Check("AES-128 mit Umlaut", PdfPasswordPromptForm.CheckPassword("Käse", true) == null);
            Check("AES-128 mit Euro", PdfPasswordPromptForm.CheckPassword("Käse€", true) != null);
            Check("AES-128 zu lang", PdfPasswordPromptForm.CheckPassword(new string('a', 33), true) != null);
        }

        private static void Geometry()
        {
            PdfExportSettings s = PdfExportSettings.CreateDefault();
            s.ShowPageNumbers = s.FooterEnabled = false;
            s.PaperFormat = "A4";
            PageGeometry p = PageGeometry.Create(null, s);
            Check("A4 hoch", Math.Abs(p.Width - 8.2677) < 0.001 && Math.Abs(p.MarginLeft - 0.4724) < 0.001);
            s.Orientation = "Landscape";
            Check("A4 quer", PageGeometry.Create(null, s).Width > 11.6);
            s.Orientation = "Auto";
            s.PaperFormat = "Auto";
            p = PageGeometry.Create(new PdfPageSetup { PageWidthInches = 5, PageHeightInches = 7, Landscape = true, MarginLeftInches = 1 }, s);
            Check("Systemeinstellung", p.Width == 7 && p.Height == 5 && p.MarginLeft == 1);
            s.PaperFormat = "A5";
            s.Orientation = "Landscape";
            s.UseCustomPageMargins = true;
            s.PageMarginTopMm = s.PageMarginBottomMm = 50;
            bool rejected = false;
            try { PageGeometry.Create(null, s); }
            catch (InvalidOperationException) { rejected = true; }
            Check("kein Platz für Inhalt wird gemeldet", rejected);
        }

        private static void Collecting()
        {
            PwDatabase db = SampleData.Create();
            List<ExportEntry> all = EntryCollector.FromGroup(db.RootGroup, db);
            Check("Anzahl ohne Papierkorb", all.Count == 6, all.Count.ToString());
            Check("Papierkorb ausgelassen", all.Find(e => e.Title == "GeloeschterEintrag") == null);
            PwGroup bin = db.RootGroup.FindGroup(db.RecycleBinUuid, true);
            Check("Papierkorb auf Wunsch", EntryCollector.FromGroup(bin, db).Count == 1);

            ExportEntry shop = all.Find(e => e.Title == "Webshop");
            Equal("Kennwort unverändert", "  Rand!<b>&\"'{TAB}  ", shop.Password);
            Equal("Gruppenpfad", "Firma / Server", shop.GroupPath);
            Equal("Ortszeit", new DateTime(2026, 7, 1, 10, 0, 0, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy HH:mm"), shop.Created);
            Check("OTP erkannt", shop.Otp != null && shop.Otp.Key == SampleData.Key20);
            Check("eigene Felder", shop.CustomFields.Exists(f => f.Key == "password") &&
                shop.CustomFields.Exists(f => f.Key == "Kundennummer") && shop.CustomFields.Count == 2);

            ExportEntry reference = all.Find(e => e.Title == "Verweis");
            Equal("Verweis Kennwort", shop.Password, reference.Password);
            Equal("Verweis Benutzer", shop.UserName, reference.UserName);
            Equal("anderer Platzhalter", "{TITLE} bleibt stehen", reference.CustomFields[0].Value);
            ExportEntry hotp = all.Find(e => e.Title == "HOTP");
            Check("HOTP als Klartextfeld", hotp.Otp == null && hotp.CustomFields.Count == 1);

            PwEntry[] selected = { FindEntry(db, "Verweis"), FindEntry(db, "Webshop") };
            List<ExportEntry> some = EntryCollector.FromEntries(selected, db);
            Equal("Pfad bei Auswahl", "Firma / Server / Web <intern> & Test", some[0].GroupPath);
        }

        internal static PwEntry FindEntry(PwDatabase db, string title)
        {
            foreach (PwEntry entry in db.RootGroup.GetEntries(true))
                if (entry.Strings.ReadSafe(PwDefs.TitleField) == title) return entry;
            return null;
        }

        private static void Layout()
        {
            using (XGraphics measure = DirectPdfRenderer.CreateMeasureContext())
            {
                TextStyle style = new TextStyle(measure, "Arial", 10, false);
                double w = TextLayout.Fit("Wort", style, 1000).Width;
                Check("Breite messbar", w > 10 && w < 40, w.ToString());
                double space = TextLayout.Fit("a b", style, 1000).Width - TextLayout.Fit("ab", style, 1000).Width;
                Check("Leerzeichen hat Breite", space > 1, space.ToString());
                Check("Umbruch am Leerzeichen", TextLayout.Wrap("Wort Wort Wort", style, w + 1).Count == 3);
                Check("langes Wort getrennt", TextLayout.Wrap(new string('W', 100), style, 100).Count > 5);
                Check("Absätze", TextLayout.Wrap("a\r\n\r\nb", style, 100).Count == 3);
                Check("Kürzung", TextLayout.Fit(new string('W', 100), style, 50).Width <= 50);
                // U+FDD0 ist in Unicode dauerhaft unbelegt, keine Schrift enthält dafür ein Zeichen.
                Check("unbekanntes Zeichen ausgeschrieben", TextLayout.Fit("\uFDD0", style, 1000).Width > 30);
            }
        }

        private static void Files()
        {
            string dir = Path.Combine(Path.GetTempPath(), "kppdf-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string path = Path.Combine(dir, "Über.pdf");
                FileOutput.WriteAtomic(path, new byte[] { 1 });
                FileOutput.WriteAtomic(path, new byte[] { 2, 3 });
                Check("Überschreiben", File.ReadAllBytes(path).Length == 2);
                Check("keine Reste", Directory.GetFiles(dir).Length == 1 && Directory.GetFiles(dir, ".*").Length <= 1);
                bool failed = false;
                try { FileOutput.WriteAtomic(Path.Combine(dir, "fehlt", "x.pdf"), new byte[1]); }
                catch (DirectoryNotFoundException) { failed = true; }
                Check("fehlender Ordner", failed);
            }
            finally { Directory.Delete(dir, true); }
        }

        private static void Pdf(string sampleDir)
        {
            PwDatabase db = SampleData.Create();
            List<ExportEntry> entries = EntryCollector.FromGroup(db.RootGroup, db);
            PdfExportDocumentContext context = SampleData.CreateContext();

            foreach (string mode in new string[] { "offen", "AES128", "AES256" })
            {
                PdfExportSettings s = SampleData.CreateBrandedSettings();
                string password = null;
                if (mode != "offen")
                {
                    s.PasswordProtectionEnabled = true;
                    s.EncryptionMode = mode;
                    password = "Käse123";
                }
                byte[] pdf = DirectPdfRenderer.Render(entries, s, context, PageGeometry.Create(null, s), password);
                Check(mode + ": PDF erzeugt", pdf.Length > 10000);
                using (MemoryStream ms = new MemoryStream(pdf))
                using (PdfDocument doc = (password != null) ? PdfReader.Open(ms, password, PdfDocumentOpenMode.Modify) : PdfReader.Open(ms))
                    Check(mode + ": Seitenzahl", doc.PageCount >= 4 && doc.PageCount <= 8, doc.PageCount.ToString());
                if (password != null)
                {
                    bool locked = false;
                    try { using (MemoryStream ms = new MemoryStream(pdf)) PdfReader.Open(ms); }
                    catch (PdfReaderException) { locked = true; }
                    Check(mode + ": ohne Kennwort nicht lesbar", locked);
                    Check(mode + ": kein Klartext", Encoding.ASCII.GetString(pdf).IndexOf("Musterdatenbank", StringComparison.Ordinal) < 0);
                }
                if (sampleDir != null) File.WriteAllBytes(Path.Combine(sampleDir, "direkt-" + mode + ".pdf"), pdf);
            }

            PdfExportSettings plain = PdfExportSettings.CreateDefault();
            plain.PaperFormat = "A4";
            plain.Orientation = "Landscape";
            byte[] landscape = DirectPdfRenderer.Render(entries.GetRange(0, 1), plain, context, PageGeometry.Create(null, plain), null);
            Check("leere Auswahl", DirectPdfRenderer.Render(new List<ExportEntry>(), plain, context, PageGeometry.Create(null, plain), null).Length > 0);
            if (sampleDir != null)
            {
                File.WriteAllBytes(Path.Combine(sampleDir, "direkt-quer.pdf"), landscape);
                WebViewCheck.WriteHtml(sampleDir, entries, context);
            }
        }

        /// <summary>--brand EIN.pdf AUS.pdf portrait|landscape: nur Kopf-/Fußzeile ergänzen.</summary>
        private static int Brand(string input, string output, string orientation)
        {
            PdfExportSettings s = SampleData.CreateBrandedSettings();
            s.Orientation = orientation;
            s.Normalize();
            File.WriteAllBytes(output, PdfBrandingRenderer.Apply(File.ReadAllBytes(input), s,
                SampleData.CreateContext(), PageGeometry.Create(null, s), null));
            return 0;
        }
    }
}
