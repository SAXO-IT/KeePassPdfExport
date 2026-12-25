// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

#if LINUX
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using PdfSharp.Fonts;

namespace KeePassPdfExport
{
    /// <summary>
    /// Schriften über fontconfig. PDFsharp kann nur TrueType-Umrisse einbetten; andere
    /// Schriften (CFF, Bitmap, farbige Emoji, Sammlungen) werden übersprungen.
    /// </summary>
    internal static class FontCatalog
    {
        private const string FilePrefix = "file:";
        private const string BoldSuffix = "|bold";

        private sealed class Face
        {
            public string Path;
            public bool SimulateBold;
            public IntPtr CharSet;
        }

        private static readonly object Sync = new object();
        private static readonly Dictionary<string, List<Face>> Sorted =
            new Dictionary<string, List<Face>>(StringComparer.OrdinalIgnoreCase);
        private static bool _initialized;

        public static void Initialize()
        {
            lock (Sync)
            {
                if (_initialized) return;
                if (NativeMethods.FcInit() == 0)
                    throw new InvalidOperationException("fontconfig konnte nicht initialisiert werden.");
                if (GlobalFontSettings.FontResolver == null)
                    GlobalFontSettings.FontResolver = new Resolver();
                _initialized = true;
            }
        }

        /// <summary>
        /// Schriften, die alle Zeichen enthalten, die beste zuerst. Kommt die gewünschte
        /// Familie infrage, steht sie selbst am Anfang.
        /// </summary>
        public static IEnumerable<string> FindFamilies(string family, bool bold, int[] codePoints)
        {
            List<Face> faces = GetFaces(family, bold);
            for (int i = 0; i < faces.Count; ++i)
            {
                if (!CoversAll(faces[i], codePoints)) continue;
                yield return (i == 0) ? family
                    : FilePrefix + faces[i].Path + (faces[i].SimulateBold ? BoldSuffix : string.Empty);
            }
        }

        private static bool CoversAll(Face face, int[] codePoints)
        {
            foreach (int cp in codePoints)
                if (NativeMethods.FcCharSetHasChar(face.CharSet, (uint)cp) == 0) return false;
            return true;
        }

        private static List<Face> GetFaces(string family, bool bold)
        {
            string key = family + (bold ? BoldSuffix : string.Empty);
            lock (Sync)
            {
                List<Face> faces;
                if (Sorted.TryGetValue(key, out faces)) return faces;
                faces = Query(family, bold);
                if (faces.Count == 0)
                    throw new InvalidOperationException("Es ist keine TrueType-Schrift installiert. " +
                        "Bitte zum Beispiel die Liberation-Schriften installieren.");
                Sorted[key] = faces;
                return faces;
            }
        }

        private static List<Face> Query(string family, bool bold)
        {
            List<Face> result = new List<Face>();
            IntPtr pattern = NativeMethods.FcPatternCreate();
            try
            {
                NativeMethods.FcPatternAddString(pattern, "family", Utf8(family));
                NativeMethods.FcPatternAddInteger(pattern, "weight", bold ? 200 : 80);
                NativeMethods.FcPatternAddInteger(pattern, "slant", 0);
                NativeMethods.FcConfigSubstitute(IntPtr.Zero, pattern, 0);
                NativeMethods.FcDefaultSubstitute(pattern);

                int status;
                // Die Ergebnisse bleiben für die Laufzeit von KeePass bestehen, weil die
                // Zeichentabellen darin weiter gebraucht werden.
                IntPtr set = NativeMethods.FcFontSort(IntPtr.Zero, pattern, 0, IntPtr.Zero, out status);
                if (set == IntPtr.Zero) return result;

                int count = Marshal.ReadInt32(set);
                IntPtr fonts = Marshal.ReadIntPtr(set, 8);
                HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < count; ++i)
                {
                    Face face = Read(Marshal.ReadIntPtr(fonts, i * IntPtr.Size), bold);
                    if (face != null && seen.Add(face.Path)) result.Add(face);
                }
            }
            finally
            {
                NativeMethods.FcPatternDestroy(pattern);
            }
            return result;
        }

        private static Face Read(IntPtr font, bool bold)
        {
            IntPtr text;
            if (NativeMethods.FcPatternGetString(font, "fontformat", 0, out text) != 0 ||
                Marshal.PtrToStringAnsi(text) != "TrueType") return null;
            if (NativeMethods.FcPatternGetString(font, "file", 0, out text) != 0) return null;
            string path = Marshal.PtrToStringAnsi(text); // Mono: UTF-8

            int value;
            if (NativeMethods.FcPatternGetInteger(font, "slant", 0, out value) == 0 && value != 0) return null;
            if (NativeMethods.FcPatternGetInteger(font, "width", 0, out value) == 0 && value != 100) return null;

            IntPtr charSet;
            if (NativeMethods.FcPatternGetCharSet(font, "charset", 0, out charSet) != 0) return null;

            int index = 0;
            NativeMethods.FcPatternGetInteger(font, "index", 0, out index);
            int variable = 0;
            NativeMethods.FcPatternGetBool(font, "variable", 0, out variable);
            // Bei variablen Schriften bettet PDFsharp nur die Grundform (normale Stärke) ein.
            bool isVariable = variable != 0 || (index >> 16) != 0;

            int weight = 80;
            NativeMethods.FcPatternGetInteger(font, "weight", 0, out weight);
            if (!bold && !isVariable && weight > 110) return null;

            if (!HasGlyphOutlines(path)) return null;
            return new Face
            {
                Path = path,
                CharSet = charSet,
                SimulateBold = bold && (isVariable || weight < 180)
            };
        }

        private static bool HasGlyphOutlines(string path)
        {
            try
            {
                using (BinaryReader reader = new BinaryReader(File.OpenRead(path)))
                {
                    byte[] head = reader.ReadBytes(12);
                    // 00 01 00 00 bzw. "true"; "ttcf" (Sammlung) und "OTTO" (CFF) sind nicht nutzbar.
                    bool trueType = head.Length == 12 && ((head[0] == 0 && head[1] == 1) || (head[0] == 't' && head[1] == 'r'));
                    if (!trueType) return false;
                    int tables = (head[4] << 8) | head[5];
                    for (int i = 0; i < tables; ++i)
                    {
                        byte[] entry = reader.ReadBytes(16);
                        if (entry.Length < 16) return false;
                        if (entry[0] == 'g' && entry[1] == 'l' && entry[2] == 'y' && entry[3] == 'f') return true;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return false;
        }

        private static byte[] Utf8(string value)
        {
            return System.Text.Encoding.UTF8.GetBytes((value ?? string.Empty) + "\0");
        }

        private sealed class Resolver : IFontResolver
        {
            public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic)
            {
                if (familyName.StartsWith(FilePrefix, StringComparison.Ordinal))
                {
                    string path = familyName.Substring(FilePrefix.Length);
                    bool simulate = path.EndsWith(BoldSuffix, StringComparison.Ordinal);
                    if (simulate) path = path.Substring(0, path.Length - BoldSuffix.Length);
                    return new FontResolverInfo(path, simulate, false);
                }

                Face face = GetFaces(familyName, isBold)[0];
                return new FontResolverInfo(face.Path, face.SimulateBold, isItalic);
            }

            public byte[] GetFont(string faceName)
            {
                return File.ReadAllBytes(faceName);
            }
        }

        private static class NativeMethods
        {
            private const string Lib = "libfontconfig.so.1";

            [DllImport(Lib)] public static extern int FcInit();
            [DllImport(Lib)] public static extern IntPtr FcPatternCreate();
            [DllImport(Lib)] public static extern void FcPatternDestroy(IntPtr p);
            [DllImport(Lib)] public static extern int FcPatternAddString(IntPtr p, string obj, byte[] value);
            [DllImport(Lib)] public static extern int FcPatternAddInteger(IntPtr p, string obj, int value);
            [DllImport(Lib)] public static extern int FcConfigSubstitute(IntPtr config, IntPtr p, int kind);
            [DllImport(Lib)] public static extern void FcDefaultSubstitute(IntPtr p);
            [DllImport(Lib)] public static extern IntPtr FcFontSort(IntPtr config, IntPtr p, int trim, IntPtr csp, out int result);
            [DllImport(Lib)] public static extern int FcPatternGetString(IntPtr p, string obj, int n, out IntPtr value);
            [DllImport(Lib)] public static extern int FcPatternGetInteger(IntPtr p, string obj, int n, out int value);
            [DllImport(Lib)] public static extern int FcPatternGetBool(IntPtr p, string obj, int n, out int value);
            [DllImport(Lib)] public static extern int FcPatternGetCharSet(IntPtr p, string obj, int n, out IntPtr value);
            [DllImport(Lib)] public static extern int FcCharSetHasChar(IntPtr set, uint ucs4);
        }
    }
}
#endif
