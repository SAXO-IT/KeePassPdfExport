// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Globalization;

namespace KeePassPdfExport
{
    /// <summary>Seitengröße und Inhaltsränder in Zoll, Ausrichtung bereits eingerechnet.</summary>
    internal sealed class PageGeometry
    {
        private const double MmPerInch = 25.4;
        private const double DefaultSideMarginMm = 12.0;
        private const double DefaultVerticalMarginMm = 10.0;

        public double Width { get; private set; }
        public double Height { get; private set; }
        public double MarginLeft { get; private set; }
        public double MarginRight { get; private set; }
        public double MarginTop { get; private set; }
        public double MarginBottom { get; private set; }

        public static PageGeometry Create(PdfPageSetup setup, PdfExportSettings settings)
        {
            setup = setup ?? new PdfPageSetup();

            double width, height;
            if (!TryGetPaper(settings.PaperFormat, out width, out height))
            {
                width = PositiveOr(setup.PageWidthInches, 0);
                height = PositiveOr(setup.PageHeightInches, 0);
                if (width <= 0 || height <= 0)
                    TryGetPaper(RegionUsesLetter() ? "Letter" : "A4", out width, out height);
            }

            bool landscape = (settings.Orientation == "Landscape") ||
                (settings.Orientation != "Portrait" && setup.Landscape.GetValueOrDefault());
            if (landscape != (width > height))
            {
                double swap = width;
                width = height;
                height = swap;
            }

            PageGeometry g = new PageGeometry { Width = width, Height = height };
            double header = PdfBrandingRenderer.RequiredTopMarginInches(settings);
            double footer = PdfBrandingRenderer.RequiredBottomMarginInches(settings);
            if (settings.UseCustomPageMargins)
            {
                g.MarginLeft = settings.PageMarginLeftMm / MmPerInch;
                g.MarginRight = settings.PageMarginRightMm / MmPerInch;
                g.MarginTop = settings.PageMarginTopMm / MmPerInch + header;
                g.MarginBottom = settings.PageMarginBottomMm / MmPerInch + footer;
            }
            else
            {
                g.MarginLeft = NonNegativeOr(setup.MarginLeftInches, DefaultSideMarginMm / MmPerInch);
                g.MarginRight = NonNegativeOr(setup.MarginRightInches, DefaultSideMarginMm / MmPerInch);
                g.MarginTop = Math.Max(header, NonNegativeOr(setup.MarginTopInches, DefaultVerticalMarginMm / MmPerInch));
                g.MarginBottom = Math.Max(footer, NonNegativeOr(setup.MarginBottomInches, DefaultVerticalMarginMm / MmPerInch));
            }

            if (g.Width - g.MarginLeft - g.MarginRight < 2.0 || g.Height - g.MarginTop - g.MarginBottom < 2.0)
                throw new InvalidOperationException("Seitenränder, Kopf- und Fußzeile lassen auf dem gewählten " +
                    "Papierformat zu wenig Platz für den Inhalt. Bitte die Einstellungen anpassen.");
            return g;
        }

        private static bool TryGetPaper(string format, out double width, out double height)
        {
            switch (format)
            {
                case "A3": width = 297 / MmPerInch; height = 420 / MmPerInch; return true;
                case "A4": width = 210 / MmPerInch; height = 297 / MmPerInch; return true;
                case "A5": width = 148 / MmPerInch; height = 210 / MmPerInch; return true;
                case "Letter": width = 8.5; height = 11.0; return true;
                case "Legal": width = 8.5; height = 14.0; return true;
                default: width = 0; height = 0; return false;
            }
        }

        private static bool RegionUsesLetter()
        {
            try
            {
                string region = RegionInfo.CurrentRegion.TwoLetterISORegionName;
                return region == "US" || region == "CA" || region == "MX";
            }
            catch (ArgumentException) { return false; }
        }

        private static double PositiveOr(double? value, double fallback)
        {
            return (value.HasValue && value.Value > 0) ? value.Value : fallback;
        }

        private static double NonNegativeOr(double? value, double fallback)
        {
            return (value.HasValue && value.Value >= 0) ? value.Value : fallback;
        }
    }

    /// <summary>Vom System übernommene Seiteneinstellungen; null bedeutet "nicht bekannt".</summary>
    internal sealed class PdfPageSetup
    {
        public double? PageWidthInches { get; set; }
        public double? PageHeightInches { get; set; }
        public double? MarginLeftInches { get; set; }
        public double? MarginRightInches { get; set; }
        public double? MarginTopInches { get; set; }
        public double? MarginBottomInches { get; set; }
        public bool? Landscape { get; set; }
    }
}
