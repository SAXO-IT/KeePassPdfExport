// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.IO;
using System.Runtime.InteropServices;

namespace KeePassPdfExport
{
    internal static class FileOutput
    {
        /// <summary>
        /// Schreibt zuerst eine Temporärdatei im Zielordner und tauscht sie dann aus. Schlägt
        /// etwas fehl, bleibt eine vorhandene Zieldatei unverändert. Unter Linux ist die Datei
        /// von Anfang an nur für den Benutzer lesbar.
        /// </summary>
        public static void WriteAtomic(string path, byte[] data)
        {
            if (data == null) throw new ArgumentNullException("data");
            string target = Path.GetFullPath(path);
            string temp = Path.Combine(Path.GetDirectoryName(target),
                ".kppdf-" + Guid.NewGuid().ToString("N") + ".tmp");

            try
            {
                using (FileStream stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    RestrictToOwner(temp);
                    stream.Write(data, 0, data.Length);
                    stream.Flush(true);
                }

                if (File.Exists(target)) Replace(temp, target);
                else File.Move(temp, target);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        private static void Replace(string temp, string target)
        {
            try
            {
                File.Replace(temp, target, null, true);
            }
            catch (IOException)
            {
                // Manche Netzlaufwerke beherrschen kein Replace.
                if (!File.Exists(temp)) throw;
                File.Copy(temp, target, true);
            }
            catch (PlatformNotSupportedException)
            {
                File.Copy(temp, target, true);
            }
        }

        private static void RestrictToOwner(string path)
        {
            if (Environment.OSVersion.Platform != PlatformID.Unix) return;
            // Auf Dateisystemen ohne Unix-Rechte (FAT, manche Freigaben) schlägt chmod fehl;
            // das ist kein Grund, den Export abzubrechen.
            NativeMethods.chmod(path, 0x180 /* 0600 */);
        }

        private static class NativeMethods
        {
            [DllImport("libc", SetLastError = true)]
            public static extern int chmod([MarshalAs(UnmanagedType.LPStr)] string path, uint mode);
        }
    }
}
