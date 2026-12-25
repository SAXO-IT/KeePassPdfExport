// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Text;
using KeePassLib;
using KeePassLib.Keys;
using KeePassLib.Security;
using KeePassLib.Serialization;

namespace KeePassPdfExport.Tests
{
    /// <summary>Erfundene Einträge, die typische und schwierige Fälle abdecken.</summary>
    internal static class SampleData
    {
        public const string Key20 = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ"; // RFC 6238

        public static PwDatabase Create()
        {
            PwDatabase db = new PwDatabase();
            CompositeKey key = new CompositeKey();
            key.AddUserKey(new KcpPassword("test"));
            db.New(new IOConnectionInfo { Path = "Muster.kdbx" }, key);
            db.Name = "Musterdatenbank";
            db.RootGroup.Name = "Firma";

            PwGroup server = AddGroup(db.RootGroup, "Server");
            PwGroup web = AddGroup(server, "Web <intern> & Test");

            PwEntry shop = Add(server, "Webshop", "admin@example.org", "  Rand!<b>&\"'{TAB}  ",
                "https://shop.example.org/admin?a=1&b=2", "Erste Zeile\r\nZweite Zeile mit ÄÖÜß €\r\n\r\nNach Leerzeile");
            shop.CreationTime = new DateTime(2026, 7, 1, 10, 0, 0, DateTimeKind.Utc);
            shop.LastModificationTime = new DateTime(2026, 1, 1, 23, 30, 0, DateTimeKind.Utc);
            Set(shop, "TimeOtp-Secret-Base32", Key20);
            Set(shop, "Kundennummer", "4711");
            Set(shop, "password", "eigenes Feld in Kleinschreibung");

            PwEntry reference = Add(web, "Verweis", "{REF:U@I:" + shop.Uuid.ToHexString() + "}",
                "{REF:P@I:" + shop.Uuid.ToHexString() + "}", string.Empty, string.Empty);
            Set(reference, "Platzhalter", "{TITLE} bleibt stehen");

            Add(web, "Schriften", "Кирилл Ελληνικά", "漢字 🔑 Pa\tss", string.Empty, "Emoji: 🎉, Zeichen: ✓ → ∞");
            PwEntry hotp = Add(web, "HOTP", "zaehler", "geheim", string.Empty, string.Empty);
            Set(hotp, "otp", "otpauth://hotp/A:b?secret=" + Key20 + "&counter=1");
            Add(web, "LangesWort" + new string('W', 90), new string('m', 120), new string('x', 200), string.Empty, string.Empty);

            StringBuilder notes = new StringBuilder();
            for (int i = 1; i <= 140; ++i) notes.Append("Notizzeile ").Append(i).Append("\r\n");
            Set(Add(web, "Lange Notiz", "nutzer", "pw", string.Empty, notes.ToString()), "TimeOtp-Secret-Base32", Key20);

            db.RecycleBinEnabled = true;
            PwGroup bin = AddGroup(db.RootGroup, "Papierkorb");
            db.RecycleBinUuid = bin.Uuid;
            Add(bin, "GeloeschterEintrag", "alt", "alt", string.Empty, string.Empty);
            return db;
        }

        public static PwGroup AddGroup(PwGroup parent, string name)
        {
            PwGroup group = new PwGroup(true, true, name, PwIcon.Folder);
            parent.AddGroup(group, true);
            return group;
        }

        public static PwEntry Add(PwGroup group, string title, string user, string password, string url, string notes)
        {
            PwEntry entry = new PwEntry(true, true);
            Set(entry, PwDefs.TitleField, title);
            Set(entry, PwDefs.UserNameField, user);
            Set(entry, PwDefs.PasswordField, password);
            Set(entry, PwDefs.UrlField, url);
            Set(entry, PwDefs.NotesField, notes);
            group.AddEntry(entry, true);
            return entry;
        }

        public static void Set(PwEntry entry, string name, string value)
        {
            entry.Strings.Set(name, new ProtectedString(true, value));
        }

        public static PdfExportSettings CreateBrandedSettings()
        {
            PdfExportSettings s = PdfExportSettings.CreateDefault();
            s.PaperFormat = "A4";
            s.HeaderEnabled = true;
            s.CompanyName = "Muster & Söhne GmbH";
            s.CompanyWebsite = "www.example.org";
            s.CompanyEmail = "info@example.org";
            s.CompanyPhone = "+49 000 123456";
            s.HeaderText = "{Database} / {Group}";
            s.FooterEnabled = true;
            s.FooterText = "Erstellt am {Date} um {Time}\r\n{Title}";
            s.FooterLine = true;
            s.FooterHeightMm = 14;
            s.WatermarkEnabled = true;
            s.Normalize();
            return s;
        }

        public static PdfExportDocumentContext CreateContext()
        {
            return new PdfExportDocumentContext
            {
                DatabaseName = "Musterdatenbank",
                GroupName = "Firma",
                Title = "Firma {Page}",
                CreatedLocal = new DateTime(2026, 12, 25, 18, 5, 0)
            };
        }
    }
}
