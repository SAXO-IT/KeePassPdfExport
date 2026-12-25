// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
#if !LINUX
using System.Web.Script.Serialization;
using System.Windows.Forms;
using KeePassLib;
#endif

namespace KeePassPdfExport.Tests
{
    internal static class WebViewCheck
    {
#if LINUX
        public static int Run(string path)
        {
            Console.WriteLine("WebView2 gibt es nur unter Windows.");
            return 1;
        }

        public static void WriteHtml(string dir, List<ExportEntry> entries, PdfExportDocumentContext context)
        {
        }
#else
        /// <summary>Rendert die Beispieldaten so, wie es das Plugin unter Windows tut.</summary>
        public static int Run(string path)
        {
            if (!PdfRendererForm.IsRuntimeAvailable())
            {
                Console.WriteLine("Keine WebView2-Laufzeit installiert.");
                return 1;
            }

            PwDatabase db = SampleData.Create();
            List<ExportEntry> entries = EntryCollector.FromGroup(db.RootGroup, db);
            PdfExportSettings settings = SampleData.CreateBrandedSettings();
            PdfExportDocumentContext context = SampleData.CreateContext();
            PageGeometry page = PageGeometry.Create(null, settings);
            Exception error = null;

            using (Form host = new Form { ShowInTaskbar = false, Opacity = 0 })
            {
                host.Shown += async delegate
                {
                    try
                    {
                        byte[] raw;
                        using (PdfRendererForm renderer = new PdfRendererForm())
                            raw = await renderer.RenderAsync(ModernHtmlExporter.BuildHtml(entries, settings, context.Title), page);
                        File.WriteAllBytes(path, PdfBrandingRenderer.Apply(raw, settings, context, page, null));
                    }
                    catch (Exception ex) { error = ex; }
                    host.Close();
                };
                Application.Run(host);
            }

            if (error != null)
            {
                Console.WriteLine("FEHLER: " + error);
                return 1;
            }
            Console.WriteLine("WebView2: " + new FileInfo(path).Length + " Bytes geschrieben.");
            return 0;
        }

        public static void WriteHtml(string dir, List<ExportEntry> entries, PdfExportDocumentContext context)
        {
            PdfExportSettings settings = SampleData.CreateBrandedSettings();
            File.WriteAllText(Path.Combine(dir, "webview.html"),
                ModernHtmlExporter.BuildHtml(entries, settings, context.Title), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(dir, "webview-optionen.json"), new JavaScriptSerializer().Serialize(
                PdfRendererForm.BuildPrintOptions(PageGeometry.Create(null, settings))));
        }
#endif
    }
}
