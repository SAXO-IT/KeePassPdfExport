// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

#if !LINUX
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;

namespace KeePassPdfExport
{
    /// <summary>
    /// Zeichenabdeckung der installierten Windows-Schriften. Gelesen wird die cmap-Tabelle,
    /// weil GDI für Zeichen oberhalb von U+FFFF keine Auskunft gibt.
    /// </summary>
    internal static class FontCatalog
    {
        private static readonly string[] Fallbacks =
        {
            "Arial", "Segoe UI", "Segoe UI Symbol", "Segoe UI Emoji", "Microsoft YaHei", "Yu Gothic",
            "MS Gothic", "Malgun Gothic", "Microsoft JhengHei", "SimSun", "Nirmala UI", "Leelawadee UI",
            "Ebrima", "Gadugi"
        };

        private static readonly object Sync = new object();
        private static readonly Dictionary<string, CharacterMap> Maps =
            new Dictionary<string, CharacterMap>(StringComparer.OrdinalIgnoreCase);

        public static void Initialize()
        {
        }

        /// <summary>Schriften, die alle Zeichen enthalten; die gewünschte Familie zuerst.</summary>
        public static IEnumerable<string> FindFamilies(string family, bool bold, int[] codePoints)
        {
            if (GetMap(family).CoversAll(codePoints)) yield return family;
            foreach (string candidate in Fallbacks)
                if (GetMap(candidate).CoversAll(codePoints)) yield return candidate;
        }

        private static CharacterMap GetMap(string family)
        {
            lock (Sync)
            {
                CharacterMap map;
                if (!Maps.TryGetValue(family, out map))
                {
                    map = new CharacterMap(ReadCmap(family));
                    Maps[family] = map;
                }
                return map;
            }
        }

        private static byte[] ReadCmap(string family)
        {
            const uint cmap = 0x70616D63; // "cmap", Little Endian
            const uint error = 0xFFFFFFFF;
            try
            {
                using (FontFamily installed = new FontFamily(family))
                {
                    FontStyle style = installed.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold;
                    using (Font font = new Font(installed, 12F, style))
                    {
                        IntPtr hdc = NativeMethods.CreateCompatibleDC(IntPtr.Zero);
                        IntPtr hfont = font.ToHfont();
                        try
                        {
                            NativeMethods.SelectObject(hdc, hfont);
                            uint size = NativeMethods.GetFontData(hdc, cmap, 0, null, 0);
                            if (size == error || size == 0) return null;
                            byte[] data = new byte[size];
                            return (NativeMethods.GetFontData(hdc, cmap, 0, data, size) == size) ? data : null;
                        }
                        finally
                        {
                            NativeMethods.DeleteDC(hdc);
                            NativeMethods.DeleteObject(hfont);
                        }
                    }
                }
            }
            catch (ArgumentException)
            {
                return null; // Schrift nicht installiert
            }
        }

        private static class NativeMethods
        {
            [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
            [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
            [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
            [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
            [DllImport("gdi32.dll")]
            public static extern uint GetFontData(IntPtr hdc, uint table, uint offset, byte[] buffer, uint length);
        }
    }

    /// <summary>Unicode-Zuordnung einer OpenType-Schrift (cmap-Formate 4 und 12).</summary>
    internal sealed class CharacterMap
    {
        private readonly byte[] _data;
        private readonly int _format4 = -1;
        private readonly int _format12 = -1;

        public CharacterMap(byte[] data)
        {
            _data = data ?? new byte[0];
            if (_data.Length < 4) return;
            int count = U16(2);
            for (int i = 0; i < count; ++i)
            {
                int record = 4 + i * 8;
                int platform = U16(record);
                int encoding = U16(record + 2);
                bool unicode = platform == 0 || (platform == 3 && (encoding == 1 || encoding == 10));
                if (!unicode) continue;
                int offset = (int)U32(record + 4);
                int format = U16(offset);
                if (format == 4) _format4 = offset;
                else if (format == 12) _format12 = offset;
            }
        }

        public bool CoversAll(int[] codePoints)
        {
            foreach (int cp in codePoints)
                if (!Covers(cp)) return false;
            return true;
        }

        private bool Covers(int cp)
        {
            if (_format12 >= 0)
            {
                uint groups = U32(_format12 + 12);
                for (uint i = 0; i < groups; ++i)
                {
                    int group = _format12 + 16 + (int)i * 12;
                    if (cp < U32(group)) break;
                    if (cp <= U32(group + 4)) return U32(group + 8) + (uint)cp - U32(group) != 0;
                }
            }
            if (_format4 < 0 || cp > 0xFFFF) return false;

            int twiceCount = U16(_format4 + 6);
            int ends = _format4 + 14;
            int starts = ends + twiceCount + 2;
            int deltas = starts + twiceCount;
            int rangeOffsets = deltas + twiceCount;
            for (int i = 0; i < twiceCount; i += 2)
            {
                if (cp > U16(ends + i)) continue;
                int start = U16(starts + i);
                if (cp < start) return false;
                int rangeOffset = U16(rangeOffsets + i);
                if (rangeOffset == 0) return ((cp + U16(deltas + i)) & 0xFFFF) != 0;
                return U16(rangeOffsets + i + rangeOffset + (cp - start) * 2) != 0;
            }
            return false;
        }

        private int U16(int offset)
        {
            return (offset >= 0 && offset + 1 < _data.Length) ? (_data[offset] << 8) | _data[offset + 1] : 0;
        }

        private uint U32(int offset)
        {
            return ((uint)U16(offset) << 16) | (uint)U16(offset + 2);
        }
    }
}
#endif
