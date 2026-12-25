// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace KeePassPdfExport
{
    /// <summary>
    /// Setzt das Blocklayout direkt mit PDFsharp, ohne Browser und ohne Temporärdateien.
    /// Standard unter Linux; unter Windows Ersatz, wenn die WebView2-Laufzeit fehlt.
    /// Maße und Schriftgrößen entsprechen dem HTML-Layout in ModernHtmlExporter.
    /// </summary>
    internal sealed class DirectPdfRenderer
    {
        private const double Px = 0.75;
        private const double Mm = 72.0 / 25.4;

        private const double BoxBorder = 0.75;
        private const double PaddingX = 9 * Px;
        private const double PaddingTop = 7 * Px;
        private const double PaddingBottom = 6 * Px;
        private const double EntryGap = 7 * Px;
        private const double LineFactor = 1.18;

        private static readonly XBrush Black = XBrushes.Black;
        private static readonly XPen BoxPen = new XPen(XColors.Black, BoxBorder);
        private static readonly XPen HeadPen = new XPen(XColors.Black, 1.25);
        private static readonly XPen CustomPen = new XPen(XColors.Black, 1.0);
        private static readonly XPen RowPen = new XPen(XColor.FromArgb(0xB5, 0xB5, 0xB5), 0.35);

        /// <summary>Nicht teilbarer waagerechter Streifen eines Eintrags.</summary>
        private sealed class Slice
        {
            public double Height;
            public Action<XGraphics, double, double> Draw; // gfx, linke Kante, Oberkante
            public bool KeepWithNext;
        }

        private readonly PageGeometry _page;
        private readonly TextStyle _titleLabel;
        private readonly TextStyle _title;
        private readonly TextStyle _path;
        private readonly TextStyle _label;
        private readonly TextStyle _value;
        private readonly TextStyle _userName;
        private readonly TextStyle _password;
        private readonly TextStyle _customHeading;
        private readonly TextStyle _otpKey;

        private PdfDocument _document;
        private XGraphics _gfx;
        private double _y;

        private DirectPdfRenderer(PdfExportSettings settings, PageGeometry page, XGraphics measure)
        {
            _page = page;
            _titleLabel = new TextStyle(measure, settings.FontName, 7.2, true);
            _title = new TextStyle(measure, settings.FontName, 12, true);
            _path = new TextStyle(measure, settings.FontName, 7.8, false);
            _label = new TextStyle(measure, settings.FontName, 8, true);
            _value = new TextStyle(measure, settings.FontName, 9.3, false);
            _userName = new TextStyle(measure, "Courier New", settings.UserNameFontSizePt, true);
            _password = new TextStyle(measure, "Courier New", settings.PasswordFontSizePt, true);
            _customHeading = new TextStyle(measure, settings.FontName, 7.4, true);
            _otpKey = new TextStyle(measure, "Courier New", 7.2, true);
        }

        public static byte[] Render(IList<ExportEntry> entries, PdfExportSettings settings,
            PdfExportDocumentContext context, PageGeometry page, string password)
        {
            using (PdfDocument document = new PdfDocument())
            using (XGraphics measure = CreateMeasureContext())
            {
                document.Info.Creator = AppInfo.Name;
                new DirectPdfRenderer(settings, page, measure).Draw(document, entries);
                return PdfBrandingRenderer.Finish(document, settings, context, page, password);
            }
        }

        internal static XGraphics CreateMeasureContext()
        {
            return XGraphics.CreateMeasureContext(new XSize(2000, 2000), XGraphicsUnit.Point,
                XPageDirection.Downwards);
        }

        private double Left { get { return _page.MarginLeft * 72; } }
        private double Top { get { return _page.MarginTop * 72; } }
        private double Bottom { get { return (_page.Height - _page.MarginBottom) * 72; } }
        private double Width { get { return (_page.Width - _page.MarginLeft - _page.MarginRight) * 72; } }

        private void Draw(PdfDocument document, IList<ExportEntry> entries)
        {
            _document = document;
            try
            {
                NewPage();
                if (entries.Count == 0)
                    DrawEntry(new List<Slice> { TextSlice("Diese Auswahl enthält keine Einträge.") }, Width, null);
                foreach (ExportEntry entry in entries)
                    DrawEntry(entry);
            }
            finally
            {
                if (_gfx != null) _gfx.Dispose();
                _gfx = null;
            }
        }

        private void NewPage()
        {
            if (_gfx != null) _gfx.Dispose();
            PdfPage page = _document.AddPage();
            page.Width = XUnit.FromInch(_page.Width);
            page.Height = XUnit.FromInch(_page.Height);
            _gfx = XGraphics.FromPdfPage(page);
            _y = Top;
        }

        private void DrawEntry(ExportEntry entry)
        {
            double panelWidth = (entry.Otp != null) ? Width / 3.0 : 0;
            double boxWidth = (entry.Otp != null) ? Width - panelWidth - 8 * Px : Width;
            DrawEntry(BuildSlices(entry, boxWidth), boxWidth,
                (entry.Otp != null) ? BuildOtpPanel(entry.Otp, panelWidth) : null);
        }

        private void DrawEntry(List<Slice> slices, double boxWidth, Slice panel)
        {
            const double frame = PaddingTop + PaddingBottom + 2 * BoxBorder;
            double height = frame;
            foreach (Slice slice in slices) height += slice.Height;
            double needed = Math.Max(height, (panel != null) ? panel.Height : 0);

            // Zusammenhalten, wo es geht. Nur Einträge, die höher als eine Seite sind, werden geteilt.
            if (_y + needed > Bottom + 0.01 && _y > Top) NewPage();

            int index = 0;
            while (index < slices.Count)
            {
                double boxTop = _y;
                double y = boxTop + BoxBorder + PaddingTop;
                int first = index;
                while (index < slices.Count)
                {
                    double block = slices[index].Height;
                    if (slices[index].KeepWithNext && index + 1 < slices.Count) block += slices[index + 1].Height;
                    if (y + block + PaddingBottom + BoxBorder > Bottom + 0.01 && index > first) break;
                    slices[index].Draw(_gfx, Left + BoxBorder + PaddingX, y);
                    y += slices[index].Height;
                    ++index;
                }

                double boxBottom = y + PaddingBottom + BoxBorder;
                _gfx.DrawRectangle(BoxPen, Left + BoxBorder / 2, boxTop + BoxBorder / 2,
                    boxWidth - BoxBorder, boxBottom - boxTop - BoxBorder);

                if (first == 0 && panel != null)
                {
                    panel.Draw(_gfx, Left + Width - Width / 3.0, boxTop);
                    boxBottom = Math.Max(boxBottom, boxTop + panel.Height);
                }

                _y = boxBottom + EntryGap;
                if (index < slices.Count) NewPage();
            }
        }

        private List<Slice> BuildSlices(ExportEntry entry, double boxWidth)
        {
            double width = boxWidth - 2 * (BoxBorder + PaddingX);
            // Bei breit laufenden Schriften wächst die Spalte, damit die festen Beschriftungen passen.
            double labelWidth = Math.Max(((entry.Otp != null) ? 24 : 29) * Mm,
                Math.Min(width * 0.4, TextLayout.Fit("Änderungsdatum", _label, width).Width + 7 * Px + 0.1));
            List<Slice> slices = new List<Slice>();

            slices.Add(BuildHead(entry, width));
            AddField(slices, "Benutzername", entry.UserName, _userName, width, labelWidth, false);
            AddField(slices, "Passwort", entry.Password, _password, width, labelWidth, false);
            AddField(slices, "URL", entry.Url, _value, width, labelWidth, false);
            AddField(slices, "Kommentare", entry.Notes, _value, width, labelWidth, false);
            AddField(slices, "Erstelldatum", entry.Created, _value, width, labelWidth, false);
            AddField(slices, "Änderungsdatum", entry.Modified, _value, width, labelWidth, true);

            if (entry.CustomFields.Count > 0)
            {
                slices.Add(BuildCustomHeading(width));
                for (int i = 0; i < entry.CustomFields.Count; ++i)
                    AddField(slices, entry.CustomFields[i].Key, entry.CustomFields[i].Value, _value,
                        width, labelWidth, i == entry.CustomFields.Count - 1);
            }
            return slices;
        }

        private Slice BuildHead(ExportEntry entry, double width)
        {
            double titleWidth = width * 0.66 - 8 * Px;
            double pathWidth = width * 0.34;
            bool untitled = string.IsNullOrWhiteSpace(entry.Title);
            List<TextLine> title = TextLayout.Wrap(untitled ? "Ohne Titel" : entry.Title, _title, titleWidth);
            List<TextLine> path = TextLayout.Wrap(entry.GroupPath, _path, pathWidth);

            const double labelHeight = 7.2 + 1 * Px;
            const double titleLine = 12 * 1.12;
            const double pathLine = 7.8 * 1.24;
            double textHeight = Math.Max(labelHeight + title.Count * titleLine, path.Count * pathLine);
            double line = textHeight + 5 * Px + 1.25 / 2;

            return new Slice
            {
                Height = textHeight + 5 * Px + 1.25 + 5 * Px,
                KeepWithNext = true,
                Draw = delegate(XGraphics gfx, double x, double y)
                {
                    double t = y + textHeight - title.Count * titleLine;
                    TextLayout.Fit("TITEL", _titleLabel, titleWidth)
                        .Draw(gfx, Black, x, t - labelHeight + _titleLabel.Baseline(7.2));
                    DrawLines(gfx, title, _title, x, t, titleLine);

                    double p = y + textHeight - path.Count * pathLine;
                    foreach (TextLine pathText in path)
                    {
                        pathText.Draw(gfx, Black, x + width - pathText.Width, p + _path.Baseline(pathLine));
                        p += pathLine;
                    }
                    gfx.DrawLine(HeadPen, x, y + line, x + width, y + line);
                }
            };
        }

        private Slice BuildCustomHeading(double width)
        {
            const double offset = 5 * Px;
            const double lineHeight = 7.4;
            return new Slice
            {
                Height = offset + 1 + 4 * Px + lineHeight + 2 * Px,
                KeepWithNext = true,
                Draw = delegate(XGraphics gfx, double x, double y)
                {
                    gfx.DrawLine(CustomPen, x, y + offset + 0.5, x + width, y + offset + 0.5);
                    TextLayout.Fit("BENUTZERDEFINIERTE FELDER", _customHeading, width)
                        .Draw(gfx, Black, x, y + offset + 1 + 4 * Px + _customHeading.Baseline(lineHeight));
                }
            };
        }

        /// <summary>Ein Streifen je Textzeile, damit lange Notizen über Seiten laufen können.</summary>
        private void AddField(List<Slice> slices, string label, string value, TextStyle style,
            double width, double labelWidth, bool last)
        {
            const double padding = 3 * Px;
            double labelLine = _label.Size * LineFactor;
            double valueLine = style.Size * LineFactor;
            List<TextLine> labels = TextLayout.Wrap(label, _label, labelWidth - 7 * Px);
            List<TextLine> values = TextLayout.Wrap(string.IsNullOrEmpty(value) ? "—" : value, style, width - labelWidth);

            int labelSlots = (int)Math.Ceiling(labels.Count * labelLine / valueLine - 0.001);
            int slots = Math.Max(values.Count, labelSlots);
            for (int i = 0; i < slots; ++i)
            {
                int slot = i;
                double above = (slot == 0) ? padding : 0;
                double below = (slot == slots - 1) ? padding + (last ? 0 : 0.35) : 0;
                double height = above + valueLine + below;
                slices.Add(new Slice
                {
                    Height = height,
                    // Die Beschriftung bleibt bei ihrem Wert.
                    KeepWithNext = slot < labelSlots - 1,
                    Draw = delegate(XGraphics gfx, double x, double y)
                    {
                        if (slot == 0) DrawLines(gfx, labels, _label, x, y + padding, labelLine);
                        if (slot < values.Count)
                            values[slot].Draw(gfx, Black, x + labelWidth, y + above + style.Baseline(valueLine));
                        if (slot == slots - 1 && !last)
                            gfx.DrawLine(RowPen, x, y + height - 0.175, x + width, y + height - 0.175);
                    }
                });
            }
        }

        private Slice BuildOtpPanel(OtpActivation otp, double panelWidth)
        {
            double inner = panelWidth - 3 * Mm;
            double size = Math.Min(50 * Mm, inner);
            const double titleLine = 8 * 1.15;
            const double keyLabelLine = 7.4 * 1.1;
            const double keyLine = 7.2 * 1.15;
            List<TextLine> title = TextLayout.Wrap("OTP-Aktivierungs-Code:", _label, inner);
            List<TextLine> key = TextLayout.Wrap(otp.Key, _otpKey, inner);

            double qrTop = title.Count * titleLine + 5 * Px;
            double keyLabelTop = qrTop + size + 5 * Px;
            double keyTop = keyLabelTop + keyLabelLine + 2 * Px;

            return new Slice
            {
                Height = keyTop + key.Count * keyLine,
                Draw = delegate(XGraphics gfx, double x, double y)
                {
                    double center = x + panelWidth / 2;
                    DrawCentered(gfx, title, _label, center, y, titleLine);
                    DrawQrCode(gfx, otp.Modules, center - size / 2, y + qrTop, size);
                    DrawCentered(gfx, TextLayout.Wrap("OTP-Key:", _customHeading, inner), _customHeading,
                        center, y + keyLabelTop, keyLabelLine);
                    DrawCentered(gfx, key, _otpKey, center, y + keyTop, keyLine);
                }
            };
        }

        private static void DrawQrCode(XGraphics gfx, bool[][] modules, double x, double y, double size)
        {
            double module = size / modules.Length;
            // Alle Module in einem Pfad: Einzelne Rechtecke zeigen in PDF-Betrachtern feine Fugen.
            XGraphicsPath path = new XGraphicsPath { FillMode = XFillMode.Winding };
            for (int row = 0; row < modules.Length; ++row)
            {
                int column = 0;
                while (column < modules[row].Length)
                {
                    if (!modules[row][column]) { ++column; continue; }
                    int start = column;
                    while (column < modules[row].Length && modules[row][column]) ++column;
                    path.AddRectangle(x + start * module, y + row * module, (column - start) * module, module);
                }
            }
            gfx.DrawPath(Black, path);
        }

        private Slice TextSlice(string text)
        {
            double height = _value.Size * LineFactor;
            return new Slice
            {
                Height = height,
                Draw = delegate(XGraphics gfx, double x, double y)
                {
                    TextLayout.Fit(text, _value, Width - 2 * PaddingX).Draw(gfx, Black, x, y + _value.Baseline(height));
                }
            };
        }

        private static void DrawLines(XGraphics gfx, List<TextLine> lines, TextStyle style,
            double x, double y, double lineHeight)
        {
            foreach (TextLine line in lines)
            {
                line.Draw(gfx, Black, x, y + style.Baseline(lineHeight));
                y += lineHeight;
            }
        }

        private static void DrawCentered(XGraphics gfx, List<TextLine> lines, TextStyle style,
            double center, double y, double lineHeight)
        {
            foreach (TextLine line in lines)
            {
                line.Draw(gfx, Black, center - line.Width / 2, y + style.Baseline(lineHeight));
                y += lineHeight;
            }
        }
    }
}
