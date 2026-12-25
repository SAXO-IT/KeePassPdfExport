// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

#if !LINUX
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Text;

namespace KeePassPdfExport
{
    /// <summary>
    /// HTML-Darstellung für die Ausgabe mit WebView2. Sie wird nur im Arbeitsspeicher gehalten.
    /// Änderungen am Layout bitte auch in DirectPdfRenderer nachziehen.
    /// </summary>
    internal static class ModernHtmlExporter
    {
        // Das Dokument braucht weder Skripte noch externe Inhalte. Die Richtlinie verbietet
        // beides auch für den Fall, dass Eintragstext einmal nicht richtig maskiert würde.
        private const string ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'";

        // Kein Element darf breiter als die Seite werden: Chromium verkleinert sonst beim
        // Drucken das ganze Dokument. Deshalb überall overflow-wrap bzw. word-break.
        private const string StyleSheet = @"
html, body { margin: 0; padding: 0; }
body {
  font-family: @regularFont@;
  font-size: 9.3pt;
  line-height: 1.24;
  color: #000000;
  background: #ffffff;
}
.page { padding: 0 1px 0 0; }
.entry-row {
  width: 100%;
  margin: 0 0 7px 0;
  break-inside: avoid-page;
  page-break-inside: avoid;
}
.entry-layout {
  display: table;
  width: 100%;
  table-layout: fixed;
}
.entry-data-cell {
  display: table-cell;
  width: 66.666%;
  padding-right: 8px;
  vertical-align: top;
}
.entry-data {
  -webkit-box-decoration-break: clone;
  box-decoration-break: clone;
  background: #ffffff;
  border: 0.75pt solid #000000;
  padding: 7px 9px 6px 9px;
}
.entry-head {
  display: table;
  width: 100%;
  table-layout: fixed;
  padding-bottom: 5px;
  margin-bottom: 5px;
  border-bottom: 1.25pt solid #000000;
}
.entry-head-main, .entry-head-path { display: table-cell; vertical-align: bottom; }
.entry-head-main { width: 66%; padding-right: 8px; }
.entry-head-path {
  width: 34%;
  text-align: right;
  font-size: 7.8pt;
  font-weight: 400;
  color: #000000;
  word-break: break-word;
}
.title-label {
  display: block;
  margin-bottom: 1px;
  font-size: 7.2pt;
  line-height: 1;
  font-weight: 700;
  text-transform: uppercase;
  letter-spacing: 0.05em;
  color: #000000;
}
.entry-title {
  margin: 0;
  overflow-wrap: anywhere;
  font-size: 12pt;
  line-height: 1.12;
  font-weight: 700;
  color: #000000;
}
.field-row {
  display: table;
  width: 100%;
  table-layout: fixed;
  margin: 0;
  border-bottom: 0.35pt solid #b5b5b5;
}
.field-row:last-child { border-bottom: 0; }
.field-label, .field-value { display: table-cell; vertical-align: top; }
.field-label {
  width: 29mm;
  overflow-wrap: anywhere;
  padding: 3px 7px 3px 0;
  font-size: 8pt;
  line-height: 1.18;
  font-weight: 700;
  color: #000000;
}
.has-otp .field-label { width: 24mm; }
.field-value {
  padding: 3px 0;
  font-size: 9.3pt;
  line-height: 1.18;
  font-weight: 400;
  color: #000000;
  white-space: pre-wrap;
  word-break: break-word;
}
.field-value.mono {
  font-family: @monoFont@;
  font-weight: 700;
  letter-spacing: 0.01em;
}
.field-value.username { font-size: @userNameFontSize@pt; }
.field-value.password { font-size: @passwordFontSize@pt; }
.custom-heading {
  margin: 5px 0 0 0;
  padding: 4px 0 2px 0;
  border-top: 1pt solid #000000;
  font-size: 7.4pt;
  line-height: 1;
  font-weight: 700;
  text-transform: uppercase;
  letter-spacing: 0.05em;
  color: #000000;
}
.otp-panel {
  display: table-cell;
  width: 33.334%;
  box-sizing: border-box;
  vertical-align: top;
  text-align: center;
  padding: 0 1.5mm;
  color: #000000;
}
.otp-title {
  margin: 0 0 5px 0;
  font-size: 8pt;
  line-height: 1.15;
  font-weight: 700;
  color: #000000;
}
.otp-qr {
  width: 50mm;
  max-width: 100%;
  margin: 0 auto;
  text-align: center;
  overflow: visible;
}
.otp-qr svg {
  display: block;
  width: 100% !important;
  height: auto !important;
  max-width: none !important;
  overflow: visible !important;
}
.otp-key-label {
  margin: 5px 0 2px 0;
  font-size: 7.4pt;
  line-height: 1.1;
  font-weight: 700;
  color: #000000;
}
.otp-key-value {
  margin: 0 auto;
  max-width: 100%;
  font-family: @monoFont@;
  font-size: 7.2pt;
  line-height: 1.15;
  font-weight: 700;
  letter-spacing: 0.02em;
  color: #000000;
  overflow-wrap: anywhere;
  word-break: break-all;
}
.empty { color: #000000; font-style: italic; }
@media print {
  body { background: #ffffff; color: #000000; }
  .entry-row, .entry-layout, .entry-data, .otp-panel, .otp-qr { break-inside: avoid-page; page-break-inside: avoid; }
}
";

        public static string BuildHtml(IList<ExportEntry> entries, PdfExportSettings settings, string documentTitle)
        {
            string css = StyleSheet
                .Replace("@regularFont@", CssFont(settings.FontName, "Arial, sans-serif"))
                .Replace("@monoFont@", CssFont("Courier New", "Consolas, monospace"))
                .Replace("@userNameFontSize@", settings.UserNameFontSizePt.ToString("0.0#", CultureInfo.InvariantCulture))
                .Replace("@passwordFontSize@", settings.PasswordFontSizePt.ToString("0.0#", CultureInfo.InvariantCulture));

            StringBuilder sb = new StringBuilder(16384 + entries.Count * 2048);
            sb.Append("<!DOCTYPE html>\n<html lang=\"de\">\n<head>\n<meta charset=\"utf-8\" />\n");
            sb.Append("<meta http-equiv=\"Content-Security-Policy\" content=\"").Append(ContentSecurityPolicy).Append("\" />\n");
            sb.Append("<title>").Append(WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(documentTitle) ? AppInfo.Name : documentTitle.Trim())).Append("</title>\n");
            sb.Append("<style>").Append(css).Append("</style>\n</head>\n<body>\n<div class=\"page\">\n");

            if (entries.Count == 0)
                sb.Append("<div class=\"entry-row\"><div class=\"entry-data\"><div class=\"field-value empty\">Diese Auswahl enthält keine Einträge.</div></div></div>\n");
            foreach (ExportEntry entry in entries) AppendEntry(sb, entry);

            sb.Append("</div>\n</body>\n</html>\n");
            return sb.ToString();
        }

        private static void AppendEntry(StringBuilder sb, ExportEntry entry)
        {
            bool hasOtp = entry.Otp != null;
            sb.Append("<section class=\"entry-row").Append(hasOtp ? " has-otp" : string.Empty).Append("\">\n");
            if (hasOtp) sb.Append("<div class=\"entry-layout\">\n<div class=\"entry-data-cell\">\n");

            sb.Append("<div class=\"entry-data\">\n<div class=\"entry-head\">\n<div class=\"entry-head-main\">\n");
            sb.Append("<span class=\"title-label\">Titel</span>\n<h2 class=\"entry-title\">");
            AppendValue(sb, entry.Title, "Ohne Titel");
            sb.Append("</h2>\n</div>\n<div class=\"entry-head-path\">").Append(Html(entry.GroupPath)).Append("</div>\n</div>\n");

            AppendField(sb, "Benutzername", entry.UserName, " mono username");
            AppendField(sb, "Passwort", entry.Password, " mono password");
            AppendField(sb, "URL", entry.Url, string.Empty);
            AppendField(sb, "Kommentare", entry.Notes, string.Empty);
            AppendField(sb, "Erstelldatum", entry.Created, string.Empty);
            AppendField(sb, "Änderungsdatum", entry.Modified, string.Empty);

            if (entry.CustomFields.Count > 0)
            {
                sb.Append("<div class=\"custom-heading\">Benutzerdefinierte Felder</div>\n");
                foreach (KeyValuePair<string, string> field in entry.CustomFields)
                    AppendField(sb, field.Key, field.Value, string.Empty);
            }
            sb.Append("</div>\n");

            if (hasOtp)
            {
                sb.Append("</div>\n<aside class=\"otp-panel\">\n<div class=\"otp-title\">OTP-Aktivierungs-Code:</div>\n<div class=\"otp-qr\">");
                AppendQrCode(sb, entry.Otp.Modules);
                sb.Append("</div>\n<div class=\"otp-key-label\">OTP-Key:</div>\n<div class=\"otp-key-value\">");
                sb.Append(Html(entry.Otp.Key)).Append("</div>\n</aside>\n</div>\n");
            }
            sb.Append("</section>\n");
        }

        private static void AppendField(StringBuilder sb, string label, string value, string cssClasses)
        {
            sb.Append("<div class=\"field-row\"><div class=\"field-label\">").Append(Html(label));
            sb.Append("</div><div class=\"field-value").Append(cssClasses).Append("\">");
            AppendValue(sb, value, "—");
            sb.Append("</div></div>\n");
        }

        private static void AppendValue(StringBuilder sb, string value, string fallback)
        {
            if (string.IsNullOrEmpty(value)) sb.Append("<span class=\"empty\">").Append(Html(fallback)).Append("</span>");
            else sb.Append(Html(value));
        }

        /// <summary>
        /// SVG mit viewBox, damit der Code beliebig skaliert. Alle Module liegen in einem Pfad,
        /// sonst zeigen PDF-Betrachter feine Fugen zwischen den Rechtecken.
        /// </summary>
        private static void AppendQrCode(StringBuilder sb, bool[][] modules)
        {
            int size = modules.Length;
            sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 ").Append(size).Append(' ').Append(size);
            sb.Append("\"><path fill=\"#000000\" d=\"");
            for (int y = 0; y < size; ++y)
            {
                int x = 0;
                while (x < size)
                {
                    if (!modules[y][x]) { ++x; continue; }
                    int start = x;
                    while (x < size && modules[y][x]) ++x;
                    sb.Append('M').Append(start).Append(' ').Append(y).Append('h').Append(x - start)
                        .Append("v1h-").Append(x - start).Append('z');
                }
            }
            sb.Append("\"/></svg>");
        }

        private static string Html(string text)
        {
            return WebUtility.HtmlEncode(text ?? string.Empty)
                .Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "<br />");
        }

        private static string CssFont(string primary, string fallback)
        {
            StringBuilder name = new StringBuilder();
            foreach (char c in primary ?? string.Empty)
                if (char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' || c == '.' || c == '@') name.Append(c);
            return (name.Length == 0) ? fallback : "'" + name + "', " + fallback;
        }
    }
}
#endif
