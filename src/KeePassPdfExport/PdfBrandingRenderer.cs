// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.IO;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace KeePassPdfExport
{
    /// <summary>Kopf- und Fußzeile, Logo, Seitenzahlen, Wasserzeichen und Verschlüsselung.</summary>
    internal static class PdfBrandingRenderer
    {
        private const double PointsPerMm = 72.0 / 25.4;
        private const double MinimumSideInsetMm = 7.0;

        /// <summary>Ergänzt ein fertig gesetztes PDF (Ausgabe von WebView2).</summary>
        public static byte[] Apply(byte[] sourcePdf, PdfExportSettings settings,
            PdfExportDocumentContext context, PageGeometry geometry, string password)
        {
            if (sourcePdf == null || sourcePdf.Length == 0)
                throw new ArgumentException("PDF-Daten sind leer.", "sourcePdf");

            using (MemoryStream input = new MemoryStream(sourcePdf, false))
            using (PdfDocument document = PdfReader.Open(input, PdfDocumentOpenMode.Modify))
                return Finish(document, settings, context, geometry, password);
        }

        /// <summary>Zeichnet die Zusätze auf alle Seiten, verschlüsselt und speichert.</summary>
        public static byte[] Finish(PdfDocument document, PdfExportSettings settings,
            PdfExportDocumentContext context, PageGeometry geometry, string password)
        {
            if (!string.IsNullOrWhiteSpace(context.Title))
            {
                document.Info.Title = context.Title.Trim();
                ShowTitleInViewer(document);
            }

            using (XGraphics measure = DirectPdfRenderer.CreateMeasureContext())
            using (XImage logo = LoadLogo(settings))
            {
                Styles styles = new Styles(measure, settings);
                int totalPages = document.PageCount;
                for (int i = 0; i < totalPages; ++i)
                    DrawPage(document.Pages[i], settings, context, geometry, styles, logo, i + 1, totalPages);
            }

            ApplyPasswordProtection(document, settings, password);

            using (MemoryStream output = new MemoryStream())
            {
                document.Save(output, false);
                return output.ToArray();
            }
        }

        /// <summary>PDF-Programme zeigen damit den Titel statt des Dateinamens in der Titelleiste.</summary>
        private static void ShowTitleInViewer(PdfDocument document)
        {
            // Nicht über PdfDocument.ViewerPreferences: PDFsharp scheitert dort an Dokumenten,
            // die wie die von Chromium bereits solche Vorgaben enthalten.
            const string key = "/ViewerPreferences";
            PdfDictionary catalog = document.Internals.Catalog;
            PdfDictionary preferences = catalog.Elements.GetDictionary(key);
            if (preferences == null)
            {
                preferences = new PdfDictionary(document);
                catalog.Elements[key] = preferences;
            }
            preferences.Elements.SetBoolean("/DisplayDocTitle", true);
        }

        private sealed class Styles
        {
            public readonly TextStyle Company;
            public readonly TextStyle Header;
            public readonly TextStyle Footer;
            public readonly TextStyle Watermark;

            public Styles(XGraphics measure, PdfExportSettings settings)
            {
                Company = new TextStyle(measure, settings.CompanyFontName, settings.CompanyFontSizePt, false);
                Header = new TextStyle(measure, settings.FontName, settings.HeaderFontSizePt, false);
                Footer = new TextStyle(measure, settings.FontName, settings.FooterFontSizePt, false);
                Watermark = new TextStyle(measure, settings.FontName, settings.WatermarkFontSizePt, true);
            }
        }

        private static XImage LoadLogo(PdfExportSettings settings)
        {
            if (!settings.HeaderEnabled || string.IsNullOrWhiteSpace(settings.LogoPath)) return null;
            if (!File.Exists(settings.LogoPath))
                throw new InvalidOperationException("Die konfigurierte Logo-Datei wurde nicht gefunden:\r\n" + settings.LogoPath);
            try
            {
#if LINUX
                // PDFsharp liest ohne GDI+ nur einen Teil der Bildformate, System.Drawing alle angebotenen.
                using (System.Drawing.Image image = System.Drawing.Image.FromFile(settings.LogoPath))
                using (System.Drawing.Bitmap bitmap = new System.Drawing.Bitmap(image.Width, image.Height,
                    System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                {
                    if (image.HorizontalResolution > 0 && image.VerticalResolution > 0)
                        bitmap.SetResolution(image.HorizontalResolution, image.VerticalResolution);
                    using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(bitmap))
                        g.DrawImage(image, new System.Drawing.Rectangle(0, 0, image.Width, image.Height));
                    MemoryStream png = new MemoryStream();
                    bitmap.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                    png.Position = 0;
                    return XImage.FromStream(png);
                }
#else
                return XImage.FromFile(settings.LogoPath);
#endif
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("Die Logo-Datei kann nicht gelesen werden:\r\n" +
                    settings.LogoPath + "\r\n" + ex.Message, ex);
            }
        }

        public static double RequiredTopMarginInches(PdfExportSettings settings)
        {
            return settings.HeaderEnabled ? GetEffectiveHeaderHeightMm(settings) / 25.4 : 0.0;
        }

        public static double RequiredBottomMarginInches(PdfExportSettings settings)
        {
            return (settings.FooterEnabled || settings.ShowPageNumbers) ? settings.FooterHeightMm / 25.4 : 0.0;
        }

        private static void ApplyPasswordProtection(PdfDocument document,
            PdfExportSettings settings, string password)
        {
            if (!settings.PasswordProtectionEnabled) return;
            if (string.IsNullOrEmpty(password))
                throw new InvalidOperationException("Der Kennwortschutz ist aktiviert, aber es wurde kein PDF-Kennwort angegeben.");

            // Ohne eigenes Besitzerkennwort gilt das Benutzerkennwort für beides.
            document.SecuritySettings.UserPassword = password;
            if (settings.EncryptionMode == "AES128")
                document.SecurityHandler.SetEncryptionToV4UsingAES();
            else
                document.SecurityHandler.SetEncryptionToV5();
        }

        private static void DrawPage(PdfPage page, PdfExportSettings settings,
            PdfExportDocumentContext context, PageGeometry geometry, Styles styles, XImage logo,
            int pageNumber, int totalPages)
        {
            double width = page.Width.Point;
            double height = page.Height.Point;
            double left = GetSideInset(settings, geometry.MarginLeft);
            double right = GetSideInset(settings, geometry.MarginRight);

            // Alles liegt über der fertig gesetzten Seite, das Wasserzeichen zuletzt:
            // So kann es kein Eintragsblock verdecken.
            using (XGraphics gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append, XGraphicsUnit.Point))
            {
                XBrush brush = XBrushes.DimGray;
                XPen linePen = new XPen(XColors.LightGray, 0.6);

                if (settings.HeaderEnabled)
                    DrawHeader(gfx, width, left, right, settings, context, logo, styles, brush, linePen, pageNumber, totalPages);
                if (settings.FooterEnabled || settings.ShowPageNumbers)
                    DrawFooter(gfx, width, height, left, right, settings, context, styles.Footer, brush, linePen, pageNumber, totalPages);
                if (settings.WatermarkEnabled)
                    DrawWatermark(gfx, width, height, settings, context, styles.Watermark, pageNumber, totalPages);
            }
        }

        private static void DrawHeader(XGraphics gfx, double pageWidth, double left, double right,
            PdfExportSettings settings, PdfExportDocumentContext context, XImage logo,
            Styles styles, XBrush brush, XPen linePen, int pageNumber, int totalPages)
        {
            double areaHeight = GetEffectiveHeaderHeightMm(settings) * PointsPerMm;
            double areaTop = settings.UseCustomPageMargins ? settings.PageMarginTopMm * PointsPerMm : 0.0;
            double top = settings.UseCustomPageMargins ? areaTop : 3.0 * PointsPerMm;
            double bottom = Math.Max(top + 4.0 * PointsPerMm, areaTop + areaHeight - 2.5 * PointsPerMm);
            double textLeft = left;

            if (logo != null)
            {
                double maxH = Math.Min(settings.LogoMaxHeightMm * PointsPerMm, Math.Max(1, bottom - top - 1));
                double maxW = Math.Min(pageWidth * 0.32, Math.Max(1, pageWidth - left - right));
                double factor = Math.Min(1.0, Math.Min(maxW / logo.PointWidth, maxH / logo.PointHeight));
                double w = logo.PointWidth * factor;
                double h = logo.PointHeight * factor;
                gfx.DrawImage(logo, left, top, w, h);
                textLeft = left + w + 4.0 * PointsPerMm;
            }

            double textRight = pageWidth - right;
            double textWidth = Math.Max(0, textRight - textLeft);
            double y = top;

            if (!string.IsNullOrWhiteSpace(settings.CompanyName))
                y = DrawRight(gfx, settings.CompanyName, styles.Company, brush, textRight, textWidth, y, 1.25);

            List<string> contacts = GetContactLines(settings);
            double contactLineHeight = GetLineHeight(styles.Header, 1.25);
            foreach (string contact in contacts)
            {
                if (y + contactLineHeight > bottom) break;
                y = DrawRight(gfx, contact, styles.Header, brush, textRight, textWidth, y, 1.25);
            }

            string text = PdfTemplateEngine.Expand(settings.HeaderText, settings, context, pageNumber, totalPages);
            if (!string.IsNullOrWhiteSpace(text) && y < bottom)
            {
                if (!string.IsNullOrWhiteSpace(settings.CompanyName) || contacts.Count > 0)
                    y += 1.0 * PointsPerMm;

                double lineHeight = GetLineHeight(styles.Header, 1.35);
                foreach (string line in SplitLines(text))
                {
                    if (y + lineHeight > bottom + 0.1) break;
                    y = DrawRight(gfx, line, styles.Header, brush, textRight, textWidth, y, 1.35);
                }
            }

            if (settings.HeaderLine)
            {
                double line = areaTop + areaHeight - 1.5 * PointsPerMm;
                gfx.DrawLine(linePen, left, line, textRight, line);
            }
        }

        private static void DrawFooter(XGraphics gfx, double pageWidth, double pageHeight,
            double left, double right, PdfExportSettings settings, PdfExportDocumentContext context,
            TextStyle style, XBrush brush, XPen linePen, int pageNumber, int totalPages)
        {
            double areaHeight = settings.FooterHeightMm * PointsPerMm;
            double areaBottom = pageHeight - (settings.UseCustomPageMargins ? settings.PageMarginBottomMm * PointsPerMm : 0.0);
            double top = areaBottom - areaHeight;
            double contentTop = top + 2.0 * PointsPerMm;
            double contentBottom = contentTop + Math.Max(1, areaHeight - 4.0 * PointsPerMm);
            double lineHeight = GetLineHeight(style, 1.35);

            // "Eigene Fußzeile" steuert nur Text und Linie. Seitenzahlen sind davon unabhängig.
            if (settings.FooterEnabled && settings.FooterLine)
                gfx.DrawLine(linePen, left, top + 1.0 * PointsPerMm, pageWidth - right, top + 1.0 * PointsPerMm);

            double available = Math.Max(0, pageWidth - left - right);
            if (settings.ShowPageNumbers)
            {
                TextLine number = TextLayout.Fit("Seite " + pageNumber + " von " + totalPages, style, available);
                number.Draw(gfx, brush, pageWidth - right - number.Width, contentTop + style.Baseline(lineHeight));
                available -= number.Width + 8.0;
            }

            if (!settings.FooterEnabled) return;
            string text = PdfTemplateEngine.Expand(settings.FooterText, settings, context, pageNumber, totalPages);
            if (string.IsNullOrWhiteSpace(text)) return;

            double y = contentTop;
            foreach (string line in SplitLines(text))
            {
                // Die erste Zeile immer ausgeben, auch wenn die Fußzeile sehr niedrig eingestellt ist.
                if (y > contentTop && y + lineHeight > contentBottom + 0.1) break;
                TextLayout.Fit(line, style, available).Draw(gfx, brush, left, y + style.Baseline(lineHeight));
                y += lineHeight;
            }
        }

        private static void DrawWatermark(XGraphics gfx, double width, double height,
            PdfExportSettings settings, PdfExportDocumentContext context, TextStyle style, int pageNumber, int totalPages)
        {
            const double angle = 35.0;
            string text = PdfTemplateEngine.Expand(settings.WatermarkText, settings, context, pageNumber, totalPages);
            if (string.IsNullOrWhiteSpace(text)) return;

            TextLine line = TextLayout.Fit(text, style, double.MaxValue);
            int alpha = (int)Math.Round(255.0 * settings.WatermarkOpacityPercent / 100.0);
            XBrush brush = new XSolidBrush(XColor.FromArgb(alpha, 110, 110, 110));

            // Lange Texte so weit verkleinern, dass sie auf der Diagonalen ganz auf die Seite passen.
            double radians = angle * Math.PI / 180.0;
            double room = 0.85 * Math.Min(width / Math.Cos(radians), height / Math.Sin(radians));
            double scale = Math.Min(1.0, room / Math.Max(1.0, line.Width));

            XGraphicsState state = gfx.Save();
            gfx.TranslateTransform(width / 2.0, height / 2.0);
            gfx.RotateTransform(-angle);
            gfx.ScaleTransform(scale, scale);
            line.Draw(gfx, brush, -line.Width / 2.0, style.Baseline(0));
            gfx.Restore(state);
        }

        private static double DrawRight(XGraphics gfx, string text, TextStyle style, XBrush brush,
            double right, double maxWidth, double y, double lineFactor)
        {
            double lineHeight = GetLineHeight(style, lineFactor);
            TextLine line = TextLayout.Fit(text, style, maxWidth);
            line.Draw(gfx, brush, right - line.Width, y + style.Baseline(lineHeight));
            return y + lineHeight;
        }

        private static List<string> GetContactLines(PdfExportSettings settings)
        {
            List<string> lines = new List<string>();
            foreach (string value in new string[] { settings.CompanyWebsite, settings.CompanyEmail, settings.CompanyPhone })
                if (!string.IsNullOrWhiteSpace(value)) lines.Add(value.Trim());
            return lines;
        }

        private static double GetEffectiveHeaderHeightMm(PdfExportSettings settings)
        {
            double points = 3.0 * PointsPerMm; // Abstand oben

            bool company = !string.IsNullOrWhiteSpace(settings.CompanyName);
            if (company) points += Math.Max(settings.CompanyFontSizePt * 1.25, 8.0);

            int contacts = GetContactLines(settings).Count;
            points += contacts * Math.Max(settings.HeaderFontSizePt * 1.25, 8.0);

            if (!string.IsNullOrWhiteSpace(settings.HeaderText))
            {
                if (company || contacts > 0) points += 1.0 * PointsPerMm;
                points += SplitLines(settings.HeaderText).Length * Math.Max(settings.HeaderFontSizePt * 1.35, 8.0);
            }

            points += 4.0 * PointsPerMm; // Abstand unten und Trennlinie

            double logoHeightMm = !string.IsNullOrWhiteSpace(settings.LogoPath) ? settings.LogoMaxHeightMm + 5.5 : 0.0;
            return Math.Max(settings.HeaderHeightMm, Math.Max(points / PointsPerMm, logoHeightMm));
        }

        private static string[] SplitLines(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd('\n').Split('\n');
        }

        private static double GetLineHeight(TextStyle style, double factor)
        {
            return Math.Max(style.Size * factor, 8.0);
        }

        private static double GetSideInset(PdfExportSettings settings, double marginInches)
        {
            double mm = marginInches * 25.4;
            if (!settings.UseCustomPageMargins) mm = Math.Max(mm, MinimumSideInsetMm);
            return mm * PointsPerMm;
        }
    }
}
