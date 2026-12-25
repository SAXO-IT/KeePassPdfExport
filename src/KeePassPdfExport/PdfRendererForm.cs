// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

#if !LINUX
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace KeePassPdfExport
{
    internal sealed class PdfRendererForm : Form
    {
        private const string DocumentUri = "https://keepass-pdf.invalid/document";

        private readonly WebView2 _webView;
        private readonly List<Stream> _responseStreams = new List<Stream>();
        private byte[] _htmlBytes;

        public PdfRendererForm()
        {
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            Size = new Size(32, 32);
            Opacity = 0.01;

            _webView = new WebView2 { Dock = DockStyle.Fill };
            string dataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "KeePassPdfExport", "WebView2");

            _webView.CreationProperties = new CoreWebView2CreationProperties
            {
                UserDataFolder = dataFolder,
                IsInPrivateModeEnabled = true
            };
            Controls.Add(_webView);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        /// <summary>Prüft, ob eine WebView2-Laufzeit installiert ist.</summary>
        public static bool IsRuntimeAvailable()
        {
            try { return !string.IsNullOrEmpty(CoreWebView2Environment.GetAvailableBrowserVersionString()); }
            catch (WebView2RuntimeNotFoundException) { return false; }
        }

        /// <summary>Setzt das HTML mit Chromium und liefert das PDF ohne Kopf- und Fußzeile.</summary>
        public async Task<byte[]> RenderAsync(string html, PageGeometry page)
        {
            if (string.IsNullOrEmpty(html)) throw new ArgumentException("HTML ist leer.", "html");

            // The HTML is generated specifically for PDF output and remains
            // exclusively in memory until it is rendered by WebView2.
            _htmlBytes = Encoding.UTF8.GetBytes(html);

            // WebView2 needs a window handle, but the renderer never becomes visible to the user.
            Show();
            await _webView.EnsureCoreWebView2Async();

            CoreWebView2 core = _webView.CoreWebView2;
            Harden(core);
            core.AddWebResourceRequestedFilter(DocumentUri, CoreWebView2WebResourceContext.Document);
            core.WebResourceRequested += OnWebResourceRequested;

            // Bricht der Browserprozess weg, käme sonst nie eine Antwort und KeePass bliebe gesperrt.
            TaskCompletionSource<byte[]> failed = new TaskCompletionSource<byte[]>();
            core.ProcessFailed += delegate(object sender, CoreWebView2ProcessFailedEventArgs e)
            {
                if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited ||
                    e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited)
                    failed.TrySetException(new InvalidOperationException(
                        "Der WebView2-Prozess wurde unerwartet beendet (" + e.ProcessFailedKind + ")."));
            };

            try
            {
                return await await Task.WhenAny(NavigateAndPrintAsync(core, page), failed.Task);
            }
            finally
            {
                CleanupStreams();
                Hide();
            }
        }

        private static async Task<byte[]> NavigateAndPrintAsync(CoreWebView2 core, PageGeometry page)
        {
            await NavigateAndWaitAsync(core);

            // Chromium performs layout/pagination only. Branding is added afterwards
            // with PDFsharp, which gives us deterministic logo/text/page-count output.
            JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            string response = await core.CallDevToolsProtocolMethodAsync(
                "Page.printToPDF", json.Serialize(BuildPrintOptions(page)));

            Dictionary<string, object> result = json.Deserialize<Dictionary<string, object>>(response);
            object data;
            if (result == null || !result.TryGetValue("data", out data) || string.IsNullOrEmpty(data as string))
                throw new InvalidOperationException("WebView2 hat keine PDF-Daten zurückgegeben.");
            return Convert.FromBase64String((string)data);
        }

        internal static Dictionary<string, object> BuildPrintOptions(PageGeometry page)
        {
            return new Dictionary<string, object>
            {
                { "landscape", false }, // Breite und Höhe sind bereits passend gedreht.
                { "displayHeaderFooter", false },
                { "printBackground", true },
                { "scale", 1.0 },
                { "paperWidth", page.Width },
                { "paperHeight", page.Height },
                { "marginTop", page.MarginTop },
                { "marginBottom", page.MarginBottom },
                { "marginLeft", page.MarginLeft },
                { "marginRight", page.MarginRight },
                { "preferCSSPageSize", false }
            };
        }

        private void Harden(CoreWebView2 core)
        {
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;

            core.NavigationStarting += delegate(object sender, CoreWebView2NavigationStartingEventArgs e)
            {
                if (!string.Equals(e.Uri, DocumentUri, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(e.Uri, "about:blank", StringComparison.OrdinalIgnoreCase))
                    e.Cancel = true;
            };
            core.NewWindowRequested += delegate(object sender, CoreWebView2NewWindowRequestedEventArgs e)
            {
                e.Handled = true;
            };
        }

        private void OnWebResourceRequested(object sender, CoreWebView2WebResourceRequestedEventArgs e)
        {
            if (!string.Equals(e.Request.Uri, DocumentUri, StringComparison.OrdinalIgnoreCase)) return;

            MemoryStream content = new MemoryStream(_htmlBytes, false);
            _responseStreams.Add(content);
            e.Response = _webView.CoreWebView2.Environment.CreateWebResourceResponse(
                content, 200, "OK",
                "Content-Type: text/html; charset=utf-8\r\n" +
                "Cache-Control: no-store, no-cache, must-revalidate\r\n" +
                "Pragma: no-cache\r\n");
        }

        private static async Task NavigateAndWaitAsync(CoreWebView2 core)
        {
            TaskCompletionSource<bool> done = new TaskCompletionSource<bool>();
            EventHandler<CoreWebView2NavigationCompletedEventArgs> handler = null;
            handler = delegate(object sender, CoreWebView2NavigationCompletedEventArgs e)
            {
                core.NavigationCompleted -= handler;
                if (e.IsSuccess) done.TrySetResult(true);
                else done.TrySetException(new InvalidOperationException(
                    "WebView2 konnte die KeePass-Druckansicht nicht laden (" + e.WebErrorStatus + ")."));
            };

            core.NavigationCompleted += handler;
            core.Navigate(DocumentUri);
            await done.Task;
        }

        private void CleanupStreams()
        {
            foreach (Stream s in _responseStreams)
            {
                try { s.Dispose(); }
                catch { }
            }
            _responseStreams.Clear();
            _htmlBytes = null;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                CleanupStreams();
                if (_webView != null) _webView.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
#endif
