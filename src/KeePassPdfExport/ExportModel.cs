// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using KeePass.Util.Spr;
using KeePassLib;

namespace KeePassPdfExport
{
    /// <summary>Ein zu exportierender Eintrag, unabhängig von KeePass und vom Ausgabeformat.</summary>
    internal sealed class ExportEntry
    {
        public ExportEntry()
        {
            CustomFields = new List<KeyValuePair<string, string>>();
        }

        public string Title { get; set; }
        public string UserName { get; set; }
        public string Password { get; set; }
        public string Url { get; set; }
        public string Notes { get; set; }
        public string Created { get; set; }
        public string Modified { get; set; }
        public string GroupPath { get; set; }

        /// <summary>null, wenn der Eintrag keine nutzbaren TOTP-Daten enthält.</summary>
        public OtpActivation Otp { get; set; }

        public List<KeyValuePair<string, string>> CustomFields { get; private set; }
    }

    /// <summary>
    /// Liest KeePass-Einträge in das Exportmodell ein. Muss im UI-Thread laufen; danach
    /// greift der Export nicht mehr auf die Datenbank zu.
    /// </summary>
    internal static class EntryCollector
    {
        private const string PathSeparator = " / ";

        /// <summary>Alle Einträge einer Gruppe samt Untergruppen.</summary>
        public static List<ExportEntry> FromGroup(PwGroup group, PwDatabase database)
        {
            if (group == null) throw new ArgumentNullException("group");

            List<ExportEntry> result = new List<ExportEntry>();
            Collect(group, group.Name ?? string.Empty, database, GetSkippedRecycleBin(group, database), result);
            return result;
        }

        /// <summary>Einzeln ausgewählte Einträge, auch aus verschiedenen Gruppen (Suchergebnis).</summary>
        public static List<ExportEntry> FromEntries(IEnumerable<PwEntry> entries, PwDatabase database)
        {
            if (entries == null) throw new ArgumentNullException("entries");

            List<ExportEntry> result = new List<ExportEntry>();
            foreach (PwEntry entry in entries)
            {
                if (entry == null) continue;
                string path = (entry.ParentGroup != null)
                    ? entry.ParentGroup.GetFullPath(PathSeparator, true) : string.Empty;
                result.Add(Create(entry, path, database));
            }
            return result;
        }

        /// <summary>
        /// Gelöschte Einträge gehören nicht in ein PDF der ganzen Datenbank. Wird der
        /// Papierkorb oder eine Gruppe darin ausdrücklich ausgewählt, wird er exportiert.
        /// </summary>
        private static PwGroup GetSkippedRecycleBin(PwGroup source, PwDatabase database)
        {
            if (database == null || !database.RecycleBinEnabled || database.RootGroup == null) return null;
            PwGroup bin = database.RootGroup.FindGroup(database.RecycleBinUuid, true);
            if (bin == null || bin == source || source.IsContainedIn(bin)) return null;
            return bin;
        }

        private static void Collect(PwGroup group, string path, PwDatabase database,
            PwGroup skip, List<ExportEntry> result)
        {
            foreach (PwEntry entry in group.Entries)
                result.Add(Create(entry, path, database));

            foreach (PwGroup child in group.Groups)
            {
                if (child == skip) continue;
                string name = child.Name ?? string.Empty;
                Collect(child, string.IsNullOrWhiteSpace(path) ? name : (path + PathSeparator + name),
                    database, skip, result);
            }
        }

        private static ExportEntry Create(PwEntry entry, string groupPath, PwDatabase database)
        {
            ExportEntry result = new ExportEntry
            {
                Title = Read(entry, PwDefs.TitleField, database).Trim(),
                // Kennwort und Benutzername unverändert übernehmen: Leerzeichen am Rand gehören dazu.
                UserName = Read(entry, PwDefs.UserNameField, database),
                Password = Read(entry, PwDefs.PasswordField, database),
                Url = Read(entry, PwDefs.UrlField, database).Trim(),
                Notes = Read(entry, PwDefs.NotesField, database).Trim(),
                Created = FormatDate(entry.CreationTime),
                Modified = FormatDate(entry.LastModificationTime),
                GroupPath = groupPath ?? string.Empty,
                Otp = OtpReader.TryRead(name => entry.Strings.ReadSafe(name),
                    Read(entry, PwDefs.TitleField, database), Read(entry, PwDefs.UserNameField, database))
            };

            foreach (KeyValuePair<string, KeePassLib.Security.ProtectedString> pair in entry.Strings)
            {
                // KeePass unterscheidet Groß- und Kleinschreibung: "password" ist ein eigenes Feld.
                if (PwDefs.IsStandardField(pair.Key)) continue;
                if (result.Otp != null && result.Otp.UsesField(pair.Key)) continue;
                result.CustomFields.Add(new KeyValuePair<string, string>(pair.Key,
                    Read(entry, pair.Key, database)));
            }

            return result;
        }

        /// <summary>
        /// Liest ein Feld und löst Feldverweise ({REF:...}) auf. Andere Platzhalter bleiben
        /// stehen, damit Kennwörter mit geschweiften Klammern nicht verändert werden.
        /// </summary>
        private static string Read(PwEntry entry, string field, PwDatabase database)
        {
            string value = entry.Strings.ReadSafe(field);
            if (value.IndexOf("{REF:", StringComparison.OrdinalIgnoreCase) < 0) return value;
            return SprEngine.Compile(value, new SprContext(entry, database, SprCompileFlags.References)) ?? value;
        }

        private static string FormatDate(DateTime value)
        {
            // KeePass speichert UTC; angezeigt wird wie in KeePass die Ortszeit.
            if (value.Kind != DateTimeKind.Local)
                value = DateTime.SpecifyKind(value, DateTimeKind.Utc).ToLocalTime();
            return value.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
        }
    }
}
