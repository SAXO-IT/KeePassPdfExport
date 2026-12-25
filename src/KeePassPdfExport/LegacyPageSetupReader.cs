// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Drawing.Printing;
using System.Globalization;
using Microsoft.Win32;

namespace KeePassPdfExport
{
    internal static class LegacyPageSetupReader
    {
        private const string PageSetupKey = @"Software\Microsoft\Internet Explorer\PageSetup";

        /// <summary>
        /// KeePass' PrintForm uses WinForms WebBrowser.ShowPageSetupDialog().
        /// The legacy WebBrowser stores margins/orientation in the IE PageSetup key.
        /// Paper size comes from the current default printer's PageSettings. This only
        /// reads settings; it does not create a print job or display a printer dialog.
        /// </summary>
        public static PdfPageSetup ReadCurrent()
        {
            PdfPageSetup result = new PdfPageSetup();

            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(PageSetupKey, false))
                {
                    if (key != null)
                    {
                        result.MarginLeftInches = ReadDouble(key, "margin_left");
                        result.MarginRightInches = ReadDouble(key, "margin_right");
                        result.MarginTopInches = ReadDouble(key, "margin_top");
                        result.MarginBottomInches = ReadDouble(key, "margin_bottom");

                        object orientation = key.GetValue("orientation");
                        if (orientation != null)
                        {
                            string s = Convert.ToString(orientation, CultureInfo.InvariantCulture);
                            if (string.Equals(s, "2", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(s, "landscape", StringComparison.OrdinalIgnoreCase))
                                result.Landscape = true;
                            else if (string.Equals(s, "1", StringComparison.OrdinalIgnoreCase) ||
                                     string.Equals(s, "portrait", StringComparison.OrdinalIgnoreCase))
                                result.Landscape = false;
                        }
                    }
                }
            }
            catch
            {
                // WebView2 defaults remain in effect for unreadable values.
            }

            try
            {
                PrinterSettings ps = new PrinterSettings();
                if (ps.IsValid)
                {
                    PageSettings pg = ps.DefaultPageSettings;
                    if (pg != null)
                    {
                        PaperSize paper = pg.PaperSize;
                        if (paper != null && paper.Width > 0 && paper.Height > 0)
                        {
                            result.PageWidthInches = paper.Width / 100.0;
                            result.PageHeightInches = paper.Height / 100.0;
                        }

                        if (!result.Landscape.HasValue) result.Landscape = pg.Landscape;
                        Margins m = pg.Margins;
                        if (m != null)
                        {
                            if (!result.MarginLeftInches.HasValue) result.MarginLeftInches = m.Left / 100.0;
                            if (!result.MarginRightInches.HasValue) result.MarginRightInches = m.Right / 100.0;
                            if (!result.MarginTopInches.HasValue) result.MarginTopInches = m.Top / 100.0;
                            if (!result.MarginBottomInches.HasValue) result.MarginBottomInches = m.Bottom / 100.0;
                        }
                    }
                }
            }
            catch
            {
                // No usable default printer: keep WebView2 defaults.
            }

            return result;
        }

        private static double? ReadDouble(RegistryKey key, string name)
        {
            object raw = key.GetValue(name);
            if (raw == null) return null;

            string s = Convert.ToString(raw, CultureInfo.InvariantCulture);
            double value;
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= 0)
                return value;
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.CurrentCulture, out value) && value >= 0)
                return value;
            return null;
        }
    }
}
