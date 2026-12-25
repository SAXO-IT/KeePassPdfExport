// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace KeePassPdfExport
{
    internal sealed class PdfExportSettings
    {
        public bool HeaderEnabled { get; set; }
        public string CompanyName { get; set; }
        public string CompanyWebsite { get; set; }
        public string CompanyEmail { get; set; }
        public string CompanyPhone { get; set; }
        public string CompanyFontName { get; set; }
        public double CompanyFontSizePt { get; set; }
        public string LogoPath { get; set; }
        public string HeaderText { get; set; }
        public bool HeaderLine { get; set; }
        public double HeaderHeightMm { get; set; }
        public double LogoMaxHeightMm { get; set; }
        public double HeaderFontSizePt { get; set; }

        public bool FooterEnabled { get; set; }
        public string FooterText { get; set; }
        public bool ShowPageNumbers { get; set; }
        public bool FooterLine { get; set; }
        public double FooterHeightMm { get; set; }
        public double FooterFontSizePt { get; set; }

        // Common font for ordinary header text, contact data, footer, watermark and entry content.
        public string FontName { get; set; }

        // Username and password stay in Courier New Bold, but their point sizes are configurable.
        public double UserNameFontSizePt { get; set; }
        public double PasswordFontSizePt { get; set; }

        /// <summary>"Auto" (Systemeinstellung), "A3", "A4", "A5", "Letter" oder "Legal".</summary>
        public string PaperFormat { get; set; }

        /// <summary>"Auto" (Systemeinstellung), "Portrait" oder "Landscape".</summary>
        public string Orientation { get; set; }

        public bool UseCustomPageMargins { get; set; }
        public double PageMarginTopMm { get; set; }
        public double PageMarginBottomMm { get; set; }
        public double PageMarginLeftMm { get; set; }
        public double PageMarginRightMm { get; set; }

        public bool WatermarkEnabled { get; set; }
        public string WatermarkText { get; set; }
        public double WatermarkFontSizePt { get; set; }
        public int WatermarkOpacityPercent { get; set; }

        // The password itself is deliberately never stored. When enabled, the user
        // is asked for it for every export.
        public bool PasswordProtectionEnabled { get; set; }
        public string EncryptionMode { get; set; }

        public bool OpenAfterSave { get; set; }

        /// <summary>Hauptschlüssel vor jedem Export erneut abfragen, wie es KeePass beim eigenen Export tut.</summary>
        public bool ConfirmMasterKey { get; set; }

        public static PdfExportSettings CreateDefault()
        {
            return new PdfExportSettings
            {
                HeaderEnabled = false,
                CompanyName = string.Empty,
                CompanyWebsite = string.Empty,
                CompanyEmail = string.Empty,
                CompanyPhone = string.Empty,
                CompanyFontName = "Arial",
                CompanyFontSizePt = 12.0,
                LogoPath = string.Empty,
                HeaderText = "{Group}",
                HeaderLine = true,
                HeaderHeightMm = 18.0,
                LogoMaxHeightMm = 11.0,
                HeaderFontSizePt = 9.0,

                FooterEnabled = true,
                FooterText = string.Empty,
                ShowPageNumbers = true,
                FooterLine = false,
                FooterHeightMm = 10.0,
                FooterFontSizePt = 8.0,

                FontName = "Arial",
                UserNameFontSizePt = 9.3,
                PasswordFontSizePt = 9.3,

                PaperFormat = "Auto",
                Orientation = "Auto",
                UseCustomPageMargins = false,
                PageMarginTopMm = 10.0,
                PageMarginBottomMm = 10.0,
                PageMarginLeftMm = 12.0,
                PageMarginRightMm = 12.0,

                WatermarkEnabled = false,
                WatermarkText = "VERTRAULICH",
                WatermarkFontSizePt = 48.0,
                WatermarkOpacityPercent = 12,

                PasswordProtectionEnabled = false,
                EncryptionMode = "AES256",
                OpenAfterSave = false,
                ConfirmMasterKey = false
            };
        }

        public PdfExportSettings Clone()
        {
            // Alle Felder sind Werttypen oder unveränderliche Strings.
            return (PdfExportSettings)MemberwiseClone();
        }

        public void Normalize()
        {
            if (CompanyName == null) CompanyName = string.Empty;
            if (CompanyWebsite == null) CompanyWebsite = string.Empty;
            if (CompanyEmail == null) CompanyEmail = string.Empty;
            if (CompanyPhone == null) CompanyPhone = string.Empty;
            if (LogoPath == null) LogoPath = string.Empty;
            if (HeaderText == null) HeaderText = string.Empty;
            if (FooterText == null) FooterText = string.Empty;
            if (WatermarkText == null) WatermarkText = string.Empty;
            if (string.IsNullOrWhiteSpace(FontName)) FontName = "Arial";
            if (string.IsNullOrWhiteSpace(CompanyFontName)) CompanyFontName = FontName;

            // The company name has its own field and typography. Avoid a duplicate
            // leading {Company} token in the freely configurable header text.
            string header = HeaderText.Replace("\r\n", "\n").Replace('\r', '\n');
            if (string.Equals(header.Trim(), "{Company}", StringComparison.OrdinalIgnoreCase))
                HeaderText = string.Empty;
            else if (header.StartsWith("{Company}\n", StringComparison.OrdinalIgnoreCase))
                HeaderText = header.Substring("{Company}\n".Length).Replace("\n", "\r\n");

            if (!string.Equals(EncryptionMode, "AES128", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(EncryptionMode, "AES256", StringComparison.OrdinalIgnoreCase))
                EncryptionMode = "AES256";
            else
                EncryptionMode = EncryptionMode.ToUpperInvariant();

            PaperFormat = OneOf(PaperFormat, PaperFormats);
            Orientation = OneOf(Orientation, Orientations);

            HeaderHeightMm = Clamp(HeaderHeightMm, 8.0, 70.0, 18.0);
            FooterHeightMm = Clamp(FooterHeightMm, 6.0, 30.0, 10.0);

            // Configurations without explicit margin values receive practical
            // defaults when the custom-margin option is not active.
            if (!UseCustomPageMargins && PageMarginTopMm == 0.0 && PageMarginBottomMm == 0.0 &&
                PageMarginLeftMm == 0.0 && PageMarginRightMm == 0.0)
            {
                PageMarginTopMm = 10.0;
                PageMarginBottomMm = 10.0;
                PageMarginLeftMm = 12.0;
                PageMarginRightMm = 12.0;
            }
            LogoMaxHeightMm = Clamp(LogoMaxHeightMm, 4.0, 50.0, 11.0);
            CompanyFontSizePt = Clamp(CompanyFontSizePt, 7.0, 30.0, 12.0);
            HeaderFontSizePt = Clamp(HeaderFontSizePt, 6.0, 24.0, 9.0);
            FooterFontSizePt = Clamp(FooterFontSizePt, 6.0, 18.0, 8.0);
            UserNameFontSizePt = Clamp(UserNameFontSizePt, 6.0, 24.0, 9.3);
            PasswordFontSizePt = Clamp(PasswordFontSizePt, 6.0, 24.0, 9.3);
            PageMarginTopMm = Clamp(PageMarginTopMm, 0.0, 50.0, 10.0);
            PageMarginBottomMm = Clamp(PageMarginBottomMm, 0.0, 50.0, 10.0);
            PageMarginLeftMm = Clamp(PageMarginLeftMm, 0.0, 50.0, 12.0);
            PageMarginRightMm = Clamp(PageMarginRightMm, 0.0, 50.0, 12.0);
            WatermarkFontSizePt = Clamp(WatermarkFontSizePt, 18.0, 120.0, 48.0);
            if (WatermarkOpacityPercent < 3 || WatermarkOpacityPercent > 60)
                WatermarkOpacityPercent = 12;
        }

        private static readonly string[] PaperFormats = { "Auto", "A3", "A4", "A5", "Letter", "Legal" };
        private static readonly string[] Orientations = { "Auto", "Portrait", "Landscape" };

        private static string OneOf(string value, string[] allowed)
        {
            foreach (string candidate in allowed)
                if (string.Equals(value, candidate, StringComparison.OrdinalIgnoreCase)) return candidate;
            return allowed[0];
        }

        private static double Clamp(double value, double min, double max, double fallback)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < min || value > max)
                return fallback;
            return value;
        }
    }

    internal static class PdfExportSettingsStore
    {
        private static string SettingsDirectory
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "KeePassPdfExport");
            }
        }

        public static string SettingsPath
        {
            get { return Path.Combine(SettingsDirectory, "settings.json"); }
        }

        public static PdfExportSettings Load()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return PdfExportSettings.CreateDefault();
                string json = File.ReadAllText(SettingsPath, Encoding.UTF8);
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                PdfExportSettings settings = serializer.Deserialize<PdfExportSettings>(json);
                if (settings == null) settings = PdfExportSettings.CreateDefault();
                settings.Normalize();
                return settings;
            }
            catch
            {
                return PdfExportSettings.CreateDefault();
            }
        }

        public static void Save(PdfExportSettings settings)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            settings.Normalize();

            Directory.CreateDirectory(SettingsDirectory);
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            string json = serializer.Serialize(settings);
            FileOutput.WriteAtomic(SettingsPath, new UTF8Encoding(false).GetBytes(json));
        }
    }

    internal sealed class PdfExportDocumentContext
    {
        public string DatabaseName { get; set; }
        public string GroupName { get; set; }
        public string Title { get; set; }
        public DateTime CreatedLocal { get; set; }
    }

    internal static class PdfTemplateEngine
    {
        private static readonly Regex Token = new Regex(
            @"\{(Company|Website|Email|Phone|Database|Group|Title|Date|Time|Page|Pages)\}",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static string Expand(string template, PdfExportSettings settings,
            PdfExportDocumentContext context, int page, int pages)
        {
            if (string.IsNullOrEmpty(template)) return string.Empty;
            DateTime created = (context != null && context.CreatedLocal != default(DateTime))
                ? context.CreatedLocal : DateTime.Now;

            // Ein einziger Durchlauf: Platzhalter in eingesetzten Werten (etwa einem Eintragstitel)
            // werden nicht noch einmal ersetzt.
            return Token.Replace(template, delegate(Match match)
            {
                switch (match.Groups[1].Value.ToUpperInvariant())
                {
                    case "COMPANY": return settings.CompanyName ?? string.Empty;
                    case "WEBSITE": return settings.CompanyWebsite ?? string.Empty;
                    case "EMAIL": return settings.CompanyEmail ?? string.Empty;
                    case "PHONE": return settings.CompanyPhone ?? string.Empty;
                    case "DATABASE": return (context != null) ? (context.DatabaseName ?? string.Empty) : string.Empty;
                    case "GROUP": return (context != null) ? (context.GroupName ?? string.Empty) : string.Empty;
                    case "TITLE": return (context != null) ? (context.Title ?? string.Empty) : string.Empty;
                    case "DATE": return created.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
                    case "TIME": return created.ToString("HH:mm", CultureInfo.InvariantCulture);
                    case "PAGE": return page.ToString(CultureInfo.InvariantCulture);
                    default: return pages.ToString(CultureInfo.InvariantCulture); // {Pages}
                }
            });
        }
    }
}
