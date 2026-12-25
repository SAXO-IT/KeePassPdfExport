// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using KeePass.App;
using KeePass.Forms;
using KeePass.Plugins;
using KeePass.UI;
using KeePassLib;

namespace KeePassPdfExport
{
    /// <summary>
    /// Einstiegspunkt des Plugins: Menüs, Symbolleiste und Ablauf des Exports.
    /// </summary>
    public sealed class KeePassPdfExportExt : Plugin
    {
        private const string ExportText = "Als PDF exportieren...";
        private const string GroupToolTip = "Aktuelle Gruppe als PDF exportieren";
        private const string EntriesToolTip = "Ausgewählte Einträge als PDF exportieren";

        private IPluginHost _host;
        private PdfExportSettings _settings;
        private bool _busy;

        // KeePass fragt Menüeinträge mehrfach ab (Hauptmenü und Kontextmenü), daher Listen.
        private readonly List<ToolStripItem> _settingsItems = new List<ToolStripItem>();
        private readonly List<ToolStripItem> _groupItems = new List<ToolStripItem>();
        private readonly List<ToolStripItem> _entryItems = new List<ToolStripItem>();

        private ToolStrip _toolStrip;
        private readonly List<ToolStripItem> _toolbarItems = new List<ToolStripItem>();
        private readonly List<Image> _images = new List<Image>();
        private Image _pluginIcon;
        private Image _groupIcon;
        private Image _entriesIcon;

        public override string UpdateUrl { get { return AppInfo.UpdateUrl; } }

        public override Image SmallIcon { get { return _pluginIcon; } }

        public override bool Initialize(IPluginHost host)
        {
            if (host == null) return false;
            _host = host;
            PluginDependencyResolver.Install();
            _settings = PdfExportSettingsStore.Load();

            Size size = new Size(DpiUtil.ScaleIntX(16), DpiUtil.ScaleIntY(16));
            _pluginIcon = Keep(ToolbarIconFactory.CreatePdfIcon(size));
            _groupIcon = Keep(ToolbarIconFactory.CreateGroupPdfIcon(size));
            _entriesIcon = Keep(ToolbarIconFactory.CreateEntriesPdfIcon(size));

            InstallToolbarButtons();
            _host.MainWindow.UIStateUpdated += OnUIStateUpdated;
            return true;
        }

        public override void Terminate()
        {
            if (_host == null) return;
            _host.MainWindow.UIStateUpdated -= OnUIStateUpdated;

            foreach (ToolStripItem item in _toolbarItems)
            {
                if (_toolStrip != null) _toolStrip.Items.Remove(item);
                item.Image = null;
                item.Dispose();
            }
            _toolbarItems.Clear();
            _toolStrip = null;

            foreach (List<ToolStripItem> items in new List<ToolStripItem>[] { _settingsItems, _groupItems, _entryItems })
            {
                foreach (ToolStripItem item in items) item.Image = null;
                items.Clear();
            }
            foreach (Image image in _images) image.Dispose();
            _images.Clear();
            _pluginIcon = _groupIcon = _entriesIcon = null;

            PluginDependencyResolver.Uninstall();
            _host = null;
        }

        public override ToolStripMenuItem GetMenuItem(PluginMenuType t)
        {
            switch (t)
            {
                case PluginMenuType.Main:
                    ToolStripMenuItem main = new ToolStripMenuItem(AppInfo.Name, _pluginIcon);
                    ToolStripMenuItem settings = new ToolStripMenuItem("Einstellungen...", null, OnSettings);
                    main.DropDownItems.Add(settings);
                    _settingsItems.Add(settings);
                    return main;

                case PluginMenuType.Group:
                    return Track(new ToolStripMenuItem(ExportText, _groupIcon, OnGroupExportPdf), _groupItems);

                case PluginMenuType.Entry:
                    return Track(new ToolStripMenuItem(ExportText, _entriesIcon, OnEntryExportPdf), _entryItems);

                default:
                    return null;
            }
        }

        private Image Keep(Image image)
        {
            _images.Add(image);
            return image;
        }

        private ToolStripMenuItem Track(ToolStripMenuItem item, List<ToolStripItem> items)
        {
            items.Add(item);
            UpdateItemStates();
            return item;
        }

        private void InstallToolbarButtons()
        {
            Control[] found = _host.MainWindow.Controls.Find("m_toolMain", true);
            _toolStrip = (found.Length > 0) ? found[0] as ToolStrip : null;
            if (_toolStrip == null) return;

            ToolStripSeparator separator = new ToolStripSeparator { Name = "KeePassPdfExport_ToolbarSeparator" };
            ToolStripButton group = CreateToolbarButton("KeePassPdfExport_GroupToolbarButton", GroupToolTip,
                Keep(ToolbarIconFactory.CreateGroupPdfIcon(_toolStrip.ImageScalingSize)), OnGroupExportPdf);
            ToolStripButton entries = CreateToolbarButton("KeePassPdfExport_EntriesToolbarButton", EntriesToolTip,
                Keep(ToolbarIconFactory.CreateEntriesPdfIcon(_toolStrip.ImageScalingSize)), OnEntryExportPdf);
            _groupItems.Add(group);
            _entryItems.Add(entries);

            int index = _toolStrip.Items.IndexOfKey("m_tbSep3");
            if (index < 0) index = _toolStrip.Items.Count;
            foreach (ToolStripItem item in new ToolStripItem[] { separator, group, entries })
            {
                _toolbarItems.Add(item);
                _toolStrip.Items.Insert(index++, item);
            }
            UpdateItemStates();
        }

        private static ToolStripButton CreateToolbarButton(string name, string text, Image image, EventHandler onClick)
        {
            return new ToolStripButton(text, image, onClick, name)
            {
                DisplayStyle = ToolStripItemDisplayStyle.Image,
                ImageScaling = ToolStripItemImageScaling.None,
                ToolTipText = text,
                AccessibleName = text
            };
        }

        private void OnUIStateUpdated(object sender, EventArgs e)
        {
            UpdateItemStates();
        }

        private void UpdateItemStates()
        {
            if (_host == null) return;
            bool open = !_busy && _host.Database != null && _host.Database.IsOpen;
            SetEnabled(_settingsItems, !_busy);
            SetEnabled(_groupItems, open && _host.MainWindow.GetSelectedGroup() != null);
            SetEnabled(_entryItems, open && _host.MainWindow.GetSelectedEntriesCount() > 0);
        }

        private static void SetEnabled(List<ToolStripItem> items, bool enabled)
        {
            foreach (ToolStripItem item in items)
                if (item.Enabled != enabled) item.Enabled = enabled;
        }

        private void OnSettings(object sender, EventArgs e)
        {
            if (_host == null || _busy) return;
            using (PdfExportSettingsForm form = new PdfExportSettingsForm(_settings))
            {
                if (form.ShowDialog(_host.MainWindow) != DialogResult.OK) return;
                _settings = form.ResultSettings;
            }

            try
            {
                PdfExportSettingsStore.Save(_settings);
            }
            catch (Exception ex)
            {
                ShowMessage("Die Einstellungen gelten nur bis zum Beenden von KeePass, weil sie nicht gespeichert " +
                    "werden konnten:\r\n" + ex.Message, MessageBoxIcon.Warning);
            }
        }

        private async void OnGroupExportPdf(object sender, EventArgs e)
        {
            if (_host == null || _busy) return;
            PwGroup group = _host.MainWindow.GetSelectedGroup();
            if (group == null) return;

            PwDatabase database = _host.Database;
            await ExportAsync(database, () => EntryCollector.FromGroup(group, database),
                group.Name, group.Name, group.Name);
        }

        private async void OnEntryExportPdf(object sender, EventArgs e)
        {
            if (_host == null || _busy) return;
            PwEntry[] entries = _host.MainWindow.GetSelectedEntries();
            if (entries == null || entries.Length == 0) return;

            string title = "Ausgewählte KeePass-Einträge";
            string fileName = "KeePass-Eintraege-" + DateTime.Now.ToString("yyyy-MM-dd");
            if (entries.Length == 1)
            {
                title = entries[0].Strings.ReadSafe(PwDefs.TitleField).Trim();
                if (title.Length == 0) title = "KeePass-Eintrag";
                fileName = title;
            }

            PwDatabase database = _host.Database;
            await ExportAsync(database, () => EntryCollector.FromEntries(entries, database),
                fileName, title, CommonGroupName(entries));
        }

        /// <summary>Wert für {Group}: gemeinsame Gruppe der Auswahl, sonst leer.</summary>
        private static string CommonGroupName(PwEntry[] entries)
        {
            PwGroup group = entries[0].ParentGroup;
            foreach (PwEntry entry in entries)
                if (entry.ParentGroup != group) return string.Empty;
            return (group != null) ? group.Name : string.Empty;
        }

        private async Task ExportAsync(PwDatabase database, Func<List<ExportEntry>> collect,
            string suggestedName, string title, string groupName)
        {
            if (database == null || !database.IsOpen) return;

            MainForm window = _host.MainWindow;
            bool blocked = false;
            string message = null;
            MessageBoxIcon icon = MessageBoxIcon.Information;
            _busy = true;
            UpdateItemStates();
            try
            {
                PdfExportSettings settings = _settings.Clone();
                if (!PolicyGuard.AllowPdfExport(database, settings.ConfirmMasterKey)) return;

                PageGeometry page = PageGeometry.Create(ReadPageSetup(), settings);

                string targetPath = SelectPdfPath(suggestedName);
                if (string.IsNullOrEmpty(targetPath)) return;

                string password = null;
                if (settings.PasswordProtectionEnabled)
                {
                    using (PdfPasswordPromptForm form = new PdfPasswordPromptForm(settings.EncryptionMode))
                    {
                        DialogResult result = form.ShowDialog(window);
                        if (result == DialogResult.Ignore) settings.PasswordProtectionEnabled = false; // nur dieser Export
                        else if (result == DialogResult.OK) password = form.ResultPassword;
                        else return;
                    }
                }

                // Ein Auslöser oder ein anderes Plugin kann die Datenbank inzwischen gesperrt haben.
                if (!database.IsOpen)
                    throw new InvalidOperationException("Die Datenbank wurde inzwischen gesperrt.");

                // Verhindert Sperren, Schließen und Ändern der Datenbank während des Exports.
                window.UIBlockInteraction(true);
                blocked = true;
                window.UseWaitCursor = true;

                PdfExportDocumentContext context = new PdfExportDocumentContext
                {
                    DatabaseName = GetDatabaseDisplayName(database),
                    GroupName = groupName ?? string.Empty,
                    Title = string.IsNullOrWhiteSpace(title) ? suggestedName : title,
                    CreatedLocal = DateTime.Now
                };

                byte[] pdf = await RenderAsync(collect(), settings, context, page, password);
                await Task.Run(() => FileOutput.WriteAtomic(targetPath, pdf));

                message = "PDF wurde erfolgreich erstellt:\r\n" + targetPath;
                if (settings.PasswordProtectionEnabled) message += "\r\n\r\nDie PDF ist kennwortgeschützt.";
                if (settings.OpenAfterSave)
                {
                    try
                    {
                        using (Process.Start(new ProcessStartInfo(targetPath) { UseShellExecute = true })) { }
                    }
                    catch (Exception ex)
                    {
                        icon = MessageBoxIcon.Warning;
                        message += "\r\n\r\nSie konnte aber nicht automatisch geöffnet werden:\r\n" + ex.Message;
                    }
                }
            }
            catch (Exception ex)
            {
                icon = MessageBoxIcon.Error;
                message = "Der PDF-Export ist fehlgeschlagen.\r\n\r\n" + DescribeError(ex);
            }
            finally
            {
                window.UseWaitCursor = false;
                if (blocked) window.UIBlockInteraction(false);
                _busy = false;
                UpdateItemStates();
            }

            if (message != null) ShowMessage(message, icon);
        }

#if LINUX
        private static PdfPageSetup ReadPageSetup()
        {
            return null; // KeePass hat unter Linux keine Seiteneinrichtung.
        }

        private static Task<byte[]> RenderAsync(List<ExportEntry> entries, PdfExportSettings settings,
            PdfExportDocumentContext context, PageGeometry page, string password)
        {
            return Task.Run(() => DirectPdfRenderer.Render(entries, settings, context, page, password));
        }
#else
        private static PdfPageSetup ReadPageSetup()
        {
            return LegacyPageSetupReader.ReadCurrent();
        }

        private static async Task<byte[]> RenderAsync(List<ExportEntry> entries, PdfExportSettings settings,
            PdfExportDocumentContext context, PageGeometry page, string password)
        {
            if (!PdfRendererForm.IsRuntimeAvailable())
                return await Task.Run(() => DirectPdfRenderer.Render(entries, settings, context, page, password));

            string html = ModernHtmlExporter.BuildHtml(entries, settings, context.Title);
            byte[] raw;
            using (PdfRendererForm renderer = new PdfRendererForm())
                raw = await renderer.RenderAsync(html, page);
            return await Task.Run(() => PdfBrandingRenderer.Apply(raw, settings, context, page, password));
        }
#endif

        private static string DescribeError(Exception ex)
        {
            // Nur fehlende Programmbibliotheken deuten auf eine unvollständige Installation hin.
            FileNotFoundException missing = ex as FileNotFoundException;
            if ((missing != null && missing.FileName != null && missing.FileName.Contains("Version=")) ||
                ex is FileLoadException || ex is DllNotFoundException || ex is TypeLoadException)
                return ex.Message + "\r\n\r\nPlugin-Verzeichnis: " + PluginDependencyResolver.PluginDirectory +
                    "\r\nBitte sicherstellen, dass alle mitgelieferten DLLs in diesem Ordner liegen.";
            return ex.Message;
        }

        private static string SelectPdfPath(string suggestedName)
        {
            SaveFileDialogEx dialog = UIUtil.CreateSaveFileDialog("KeePass als PDF exportieren",
                CreateFileName(suggestedName), "PDF-Dateien (*.pdf)|*.pdf", 1, "pdf", AppDefs.FileDialogContext.Export);
            using (dialog.FileDialog)
            {
                // Solange der Dialog angemeldet ist, schiebt KeePass die automatische Sperre auf.
                // Neuere KeePass-Versionen melden ihn selbst an; doppelt schadet nicht.
                GlobalWindowManager.AddDialog(dialog.FileDialog);
                try { return (dialog.ShowDialog() == DialogResult.OK) ? dialog.FileName : null; }
                finally { GlobalWindowManager.RemoveDialog(dialog.FileDialog); }
            }
        }

        internal static string CreateFileName(string raw)
        {
            string name = string.IsNullOrWhiteSpace(raw) ? "KeePass-Export" : raw.Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            // Unter Linux sind diese Zeichen erlaubt, auf Windows-Freigaben und USB-Sticks aber nicht.
            foreach (char c in "<>:\"/\\|?*") name = name.Replace(c, '_');
            if (name.Length > 120) name = name.Substring(0, char.IsHighSurrogate(name[119]) ? 119 : 120);
            name = name.TrimEnd(' ', '.');
            return ((name.Length == 0) ? "KeePass-Export" : name) + ".pdf";
        }

        private static string GetDatabaseDisplayName(PwDatabase database)
        {
            if (!string.IsNullOrWhiteSpace(database.Name)) return database.Name.Trim();
            return KeePassLib.Utility.UrlUtil.StripExtension(
                KeePassLib.Utility.UrlUtil.GetFileName(database.IOConnectionInfo.Path));
        }

        private void ShowMessage(string text, MessageBoxIcon icon)
        {
            MessageBox.Show((_host != null) ? _host.MainWindow : null, text, AppInfo.Name, MessageBoxButtons.OK, icon);
        }
    }
}
