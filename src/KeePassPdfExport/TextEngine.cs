// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PdfSharp.Drawing;

namespace KeePassPdfExport
{
    /// <summary>Schrift in einer Größe samt Ersatzschriften für fehlende Zeichen.</summary>
    internal sealed class TextStyle
    {
        internal struct Glyph
        {
            public string Text;
            public XFont Font;
            public double Width;
            public bool IsSpace;
        }

        private readonly XGraphics _measure;
        private readonly string _family;
        private readonly bool _bold;
        private readonly Dictionary<string, Glyph> _glyphs = new Dictionary<string, Glyph>(StringComparer.Ordinal);
        private readonly Dictionary<string, XFont> _fonts = new Dictionary<string, XFont>(StringComparer.Ordinal);

        public TextStyle(XGraphics measure, string family, double size, bool bold)
        {
            FontCatalog.Initialize();
            _measure = measure;
            _bold = bold;
            Size = size;

            Primary = CreateFont(family);
            _family = family;
            if (Primary == null)
            {
                _family = "Arial";
                Primary = CreateFont(_family);
                if (Primary == null)
                    throw new InvalidOperationException("Die Schrift '" + family + "' kann nicht verwendet werden.");
            }

            XFontMetrics metrics = Primary.Metrics;
            double scale = size / metrics.UnitsPerEm;
            Ascent = metrics.Ascent * scale;
            Descent = Math.Abs(metrics.Descent) * scale;
        }

        public XFont Primary { get; private set; }
        public double Size { get; private set; }
        public double Ascent { get; private set; }
        public double Descent { get; private set; }

        /// <summary>Abstand der Grundlinie von der Oberkante einer Zeile mit der angegebenen Höhe.</summary>
        public double Baseline(double lineHeight)
        {
            return (lineHeight - Ascent - Descent) / 2.0 + Ascent;
        }

        public IEnumerable<Glyph> Split(string text)
        {
            TextElementEnumerator e = StringInfo.GetTextElementEnumerator(text);
            while (e.MoveNext())
            {
                string element = e.GetTextElement();
                Glyph glyph;
                if (!_glyphs.TryGetValue(element, out glyph))
                {
                    glyph = Create(element);
                    _glyphs[element] = glyph;
                }
                if (glyph.Text.Length > 0) yield return glyph;
            }
        }

        private Glyph Create(string element)
        {
            int[] codePoints = ToCodePoints(ref element);
            XFont font = null;
            foreach (string family in FontCatalog.FindFamilies(_family, _bold, codePoints))
            {
                font = GetFont(family);
                if (font != null) break;
            }
            if (font == null)
            {
                // Kein Zeichen stillschweigend verlieren: Codepunkte ausschreiben.
                StringBuilder sb = new StringBuilder();
                foreach (int cp in codePoints)
                    sb.Append("[U+").Append(cp.ToString("X4", CultureInfo.InvariantCulture)).Append(']');
                element = sb.ToString();
                font = Primary;
            }

            return new Glyph
            {
                Text = element,
                Font = font,
                Width = (element.Length == 0) ? 0 : _measure.MeasureString(element, font).Width,
                IsSpace = element == " "
            };
        }

        private static int[] ToCodePoints(ref string element)
        {
            if (element == "\t") element = "    ";
            List<int> result = new List<int>();
            StringBuilder visible = new StringBuilder();
            for (int i = 0; i < element.Length; ++i)
            {
                if (char.IsHighSurrogate(element[i]) && i + 1 < element.Length && char.IsLowSurrogate(element[i + 1]))
                {
                    result.Add(char.ConvertToUtf32(element[i], element[i + 1]));
                    visible.Append(element, i, 2);
                    ++i;
                    continue;
                }
                // Unsichtbare Steuerzeichen für Textfluss und Zeichenvarianten haben kein Schriftbild.
                UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(element[i]);
                if (category == UnicodeCategory.Format || (element[i] >= '\uFE00' && element[i] <= '\uFE0F')) continue;
                result.Add(element[i]);
                visible.Append(element[i]);
            }
            element = visible.ToString();
            return result.ToArray();
        }

        private XFont GetFont(string family)
        {
            XFont font;
            if (!_fonts.TryGetValue(family, out font))
            {
                font = (family == _family) ? Primary : CreateFont(family);
                _fonts[family] = font;
            }
            return font;
        }

        private XFont CreateFont(string family)
        {
            try
            {
                XFont font = new XFont(family, Size, _bold ? XFontStyleEx.Bold : XFontStyleEx.Regular);
                _measure.MeasureString("x", font); // erzwingt das Laden der Schriftdatei
                return font;
            }
            catch (Exception ex)
            {
                if (ex is OutOfMemoryException) throw;
                return null; // von PDFsharp nicht lesbare Schrift
            }
        }
    }

    internal sealed class TextLine
    {
        private readonly List<KeyValuePair<string, XFont>> _runs = new List<KeyValuePair<string, XFont>>();
        private readonly List<double> _widths = new List<double>();

        public double Width { get; private set; }

        public TextLine(List<TextStyle.Glyph> glyphs, int start, int end)
        {
            while (end > start && glyphs[end - 1].IsSpace) --end;

            StringBuilder run = new StringBuilder();
            double runWidth = 0;
            for (int i = start; i < end; ++i)
            {
                run.Append(glyphs[i].Text);
                runWidth += glyphs[i].Width;
                Width += glyphs[i].Width;
                if (i + 1 < end && glyphs[i + 1].Font == glyphs[i].Font) continue;
                _runs.Add(new KeyValuePair<string, XFont>(run.ToString(), glyphs[i].Font));
                _widths.Add(runWidth);
                run.Length = 0;
                runWidth = 0;
            }
        }

        public void Draw(XGraphics gfx, XBrush brush, double x, double baseline)
        {
            for (int i = 0; i < _runs.Count; ++i)
            {
                gfx.DrawString(_runs[i].Key, _runs[i].Value, brush, new XPoint(x, baseline));
                x += _widths[i];
            }
        }
    }

    internal static class TextLayout
    {
        /// <summary>
        /// Umbruch an Leerzeichen; Wörter, die allein nicht in die Zeile passen, werden an
        /// beliebiger Stelle getrennt. Es wird kein Trennzeichen eingefügt.
        /// </summary>
        public static List<TextLine> Wrap(string text, TextStyle style, double maxWidth)
        {
            List<TextLine> lines = new List<TextLine>();
            string normalized = (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
            foreach (string paragraph in normalized.Split('\n'))
            {
                List<TextStyle.Glyph> glyphs = new List<TextStyle.Glyph>(style.Split(paragraph));
                int start = 0;
                int breakAt = 0;
                double width = 0;
                for (int i = 0; i < glyphs.Count; ++i)
                {
                    if (!glyphs[i].IsSpace && i > start && width + glyphs[i].Width > maxWidth + 0.01)
                    {
                        int end = (breakAt > start) ? breakAt : i;
                        lines.Add(new TextLine(glyphs, start, end));
                        start = end;
                        width = 0;
                        for (int j = start; j < i; ++j) width += glyphs[j].Width;
                    }
                    width += glyphs[i].Width;
                    if (glyphs[i].IsSpace) breakAt = i + 1;
                }
                lines.Add(new TextLine(glyphs, start, glyphs.Count));
            }
            return lines;
        }

        /// <summary>Eine einzelne Zeile, bei Platzmangel mit Auslassungspunkten gekürzt.</summary>
        public static TextLine Fit(string text, TextStyle style, double maxWidth)
        {
            List<TextStyle.Glyph> glyphs = new List<TextStyle.Glyph>(
                style.Split((text ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ')));
            double width = 0;
            foreach (TextStyle.Glyph glyph in glyphs) width += glyph.Width;
            if (width > maxWidth)
            {
                List<TextStyle.Glyph> dots = new List<TextStyle.Glyph>(style.Split("…"));
                double limit = maxWidth - dots[0].Width;
                while (glyphs.Count > 0 && width > limit)
                {
                    width -= glyphs[glyphs.Count - 1].Width;
                    glyphs.RemoveAt(glyphs.Count - 1);
                }
                glyphs.AddRange(dots);
            }
            return new TextLine(glyphs, 0, glyphs.Count);
        }
    }
}
