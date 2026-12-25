// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;
using KeePass.UI;

namespace KeePassPdfExport
{
    internal sealed class PdfExportSettingsForm : Form
    {
        private const string EncryptionAes256Text = "AES-256 (PDF 2.0)";
        private const string EncryptionAes128Text = "AES-128 (PDF 1.6 – kompatibler)";

#if LINUX
        private const string AutomaticText = "Automatisch";
#else
        private const string AutomaticText = "Automatisch (Drucker und Seiteneinrichtung)";
#endif

        private readonly TextBox _company = new TextBox();
        private readonly ComboBox _companyFontName = new ComboBox();
        private readonly NumericUpDown _companyFontSize = NewNumber(7, 30, 1, 12);

        private readonly CheckBox _headerEnabled = new CheckBox();
        private readonly TextBox _website = new TextBox();
        private readonly TextBox _email = new TextBox();
        private readonly TextBox _phone = new TextBox();
        private readonly TextBox _logoPath = new TextBox();
        private readonly TextBox _headerText = new TextBox();
        private readonly CheckBox _headerLine = new CheckBox();
        private readonly NumericUpDown _headerHeight = NewNumber(8, 70, 1, 18);
        private readonly NumericUpDown _logoHeight = NewNumber(4, 50, 1, 11);
        private readonly NumericUpDown _headerFontSize = NewNumber(6, 24, 1, 9);

        private readonly CheckBox _footerEnabled = new CheckBox();
        private readonly TextBox _footerText = new TextBox();
        private readonly CheckBox _pageNumbers = new CheckBox();
        private readonly CheckBox _footerLine = new CheckBox();
        private readonly NumericUpDown _footerHeight = NewNumber(6, 30, 1, 10);
        private readonly NumericUpDown _footerFontSize = NewNumber(6, 18, 1, 8);

        private readonly ComboBox _fontName = new ComboBox();
        private readonly NumericUpDown _userNameFontSize = NewNumber(6, 24, 1, 9.3M);
        private readonly NumericUpDown _passwordFontSize = NewNumber(6, 24, 1, 9.3M);

        // Anzeigetext und gespeicherter Wert
        private static readonly string[,] PaperFormats =
        {
            { AutomaticText, "Auto" }, { "A4", "A4" }, { "A5", "A5" }, { "A3", "A3" },
            { "US Letter", "Letter" }, { "US Legal", "Legal" }
        };
        private static readonly string[,] Orientations =
        {
            { AutomaticText, "Auto" }, { "Hochformat", "Portrait" }, { "Querformat", "Landscape" }
        };
        private readonly ComboBox _paperFormat = new ComboBox();
        private readonly ComboBox _orientation = new ComboBox();
        private readonly CheckBox _confirmMasterKey = new CheckBox();
        private readonly CheckBox _customPageMargins = new CheckBox();
        private readonly NumericUpDown _pageMarginTop = NewNumber(0, 50, 1, 10);
        private readonly NumericUpDown _pageMarginBottom = NewNumber(0, 50, 1, 10);
        private readonly NumericUpDown _pageMarginLeft = NewNumber(0, 50, 1, 12);
        private readonly NumericUpDown _pageMarginRight = NewNumber(0, 50, 1, 12);

        private readonly CheckBox _watermarkEnabled = new CheckBox();
        private readonly TextBox _watermarkText = new TextBox();
        private readonly NumericUpDown _watermarkFontSize = NewNumber(18, 120, 1, 48);
        private readonly NumericUpDown _watermarkOpacity = NewNumber(3, 60, 0, 12);

        private readonly CheckBox _passwordProtection = new CheckBox();
        private readonly CheckBox _openAfterSave = new CheckBox();
        private readonly ComboBox _encryptionMode = new ComboBox();

        private readonly PictureBox _logoPreview = new PictureBox();
        private readonly Button _ok = new Button();
        private readonly Font _bold = new Font(SystemFonts.MessageBoxFont, FontStyle.Bold);
        private PdfExportSettings _result;

        public PdfExportSettings ResultSettings { get { return _result; } }

        public PdfExportSettingsForm(PdfExportSettings settings)
        {
            // Alle Maße werden mit Dpi.* selbst umgerechnet. Die automatische Skalierung von
            // .NET vervielfacht hier die Zeilenhöhen (bei 200 % auf Millionen Pixel).
            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None;
            Text = AppInfo.Name + " – Einstellungen";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            MinimumSize = Dpi.Size(560, 400);
            ClientSize = Dpi.Size(720, 640);
            Font = SystemFonts.MessageBoxFont;

            ConfigureFontComboBoxes();
            ConfigureEncryptionComboBox();
            ConfigureChoice(_paperFormat, PaperFormats);
            ConfigureChoice(_orientation, Orientations);

            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = Dpi.Padding(12)
            };
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(root);

            Panel scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Margin = new Padding(0) };
            root.Controls.Add(scroll, 0, 0);

            TableLayoutPanel grid = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 3,
                Dock = DockStyle.Top,
                Padding = new Padding(0),
                Margin = new Padding(0)
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Dpi.X(230)));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Dpi.X(110)));
            scroll.Controls.Add(grid);

            AddSection(grid, "Allgemein", _bold);
            AddRow(grid, "Firmenname", _company, null);
            AddRow(grid, "Schriftart Firmenname", _companyFontName, null);
            AddRow(grid, "Schriftgröße Firmenname (pt)", _companyFontSize, null);
            AddRow(grid, "Standardschrift", _fontName, null);
            _openAfterSave.Text = "Nach dem Speichern öffnen";
            AddWideRow(grid, _openAfterSave);

            _confirmMasterKey.Text = "Vor jedem Export den Hauptschlüssel abfragen";
            AddWideRow(grid, _confirmMasterKey);

            AddSection(grid, "Inhaltslayout", _bold);
            AddRow(grid, "Schriftgröße Benutzername (pt)", _userNameFontSize, null);
            AddRow(grid, "Schriftgröße Kennwort (pt)", _passwordFontSize, null);
            Label contentFontInfo = new Label
            {
                AutoSize = true,
                MaximumSize = Dpi.Size(660, 0),
                Text = "Benutzername und Kennwort werden unabhängig von der Standardschrift immer in Courier New Bold ausgegeben. Hier kann ihre Schriftgröße getrennt eingestellt werden.",
                Padding = Dpi.Padding(0, 2, 0, 4)
            };
            AddWideRow(grid, contentFontInfo);

            AddSection(grid, "Papier und Seitenränder", _bold);
            AddRow(grid, "Papierformat", _paperFormat, null);
            AddRow(grid, "Ausrichtung", _orientation, null);
            _customPageMargins.Text = "Eigene Seitenränder verwenden";
            _customPageMargins.CheckedChanged += delegate { UpdatePageMarginControls(); };
            AddWideRow(grid, _customPageMargins);
            AddRow(grid, "Oben (mm)", _pageMarginTop, null);
            AddRow(grid, "Unten (mm)", _pageMarginBottom, null);
            AddRow(grid, "Links (mm)", _pageMarginLeft, null);
            AddRow(grid, "Rechts (mm)", _pageMarginRight, null);
            Label marginInfo = new Label
            {
                AutoSize = true,
                MaximumSize = Dpi.Size(660, 0),
                Text = "Die Seitenränder bestimmen den Abstand zum physischen Papierrand. " +
                       "Kopf- und Fußzeile werden innerhalb dieser Ränder platziert; für den eigentlichen Inhalt wird zusätzlich die jeweilige Kopf-/Fußzeilenhöhe reserviert.",
                Padding = Dpi.Padding(0, 2, 0, 4)
            };
            AddWideRow(grid, marginInfo);

            AddSection(grid, "Kopfzeile", _bold);
            _headerEnabled.Text = "Kopfzeile verwenden";
            AddWideRow(grid, _headerEnabled);

            AddRow(grid, "Webseite (optional)", _website, null);
            AddRow(grid, "E-Mail (optional)", _email, null);
            AddRow(grid, "Telefon (optional)", _phone, null);

            Button browse = new Button { Text = "Durchsuchen…", AutoSize = true, MinimumSize = Dpi.Size(0, 26) };
            browse.Click += OnBrowseLogo;
            AddRow(grid, "Firmenlogo", _logoPath, browse);

            _logoPreview.SizeMode = PictureBoxSizeMode.Zoom;
            _logoPreview.BorderStyle = BorderStyle.FixedSingle;
            _logoPreview.Height = Dpi.Y(70);
            _logoPreview.Dock = DockStyle.Fill;
            AddRow(grid, "Logo-Vorschau", _logoPreview, null);

            _headerText.Multiline = true;
            _headerText.Height = Dpi.Y(54);
            _headerText.ScrollBars = ScrollBars.Vertical;
            AddRow(grid, "Zusätzlicher Kopfzeilentext", _headerText, null);
            _headerLine.Text = "Trennlinie unter Kopfzeile";
            AddWideRow(grid, _headerLine);
            AddRow(grid, "Kopfzeilenhöhe min. (mm)", _headerHeight, null);
            AddRow(grid, "Logo max. Höhe (mm)", _logoHeight, null);
            AddRow(grid, "Schriftgröße Kopfzeilentext (pt)", _headerFontSize, null);

            Label headerInfo = new Label
            {
                AutoSize = true,
                MaximumSize = Dpi.Size(660, 0),
                Text = "Firmenname, Webseite, E-Mail und Telefon werden rechtsbündig übereinander ausgegeben. " +
                       "Reicht die eingestellte Mindesthöhe nicht aus, wird die Kopfzeile automatisch vergrößert.",
                Padding = Dpi.Padding(0, 2, 0, 4)
            };
            AddWideRow(grid, headerInfo);

            AddSection(grid, "Fußzeile", _bold);
            _footerEnabled.Text = "Eigene Fußzeile verwenden";
            AddWideRow(grid, _footerEnabled);
            _footerText.Multiline = true;
            _footerText.Height = Dpi.Y(46);
            AddRow(grid, "Eigener Fußzeilentext", _footerText, null);
            _pageNumbers.Text = "Seitenzahlen „Seite X von Y“ anzeigen (unabhängig von Fußzeile)";
            AddWideRow(grid, _pageNumbers);
            _footerLine.Text = "Trennlinie über eigener Fußzeile";
            AddWideRow(grid, _footerLine);
            AddRow(grid, "Fußzeilenhöhe (mm)", _footerHeight, null);
            AddRow(grid, "Schriftgröße Fußzeile (pt)", _footerFontSize, null);

            AddSection(grid, "Wasserzeichen", _bold);
            _watermarkEnabled.Text = "Wasserzeichen verwenden";
            AddWideRow(grid, _watermarkEnabled);
            AddRow(grid, "Text", _watermarkText, null);
            AddRow(grid, "Schriftgröße (pt)", _watermarkFontSize, null);
            AddRow(grid, "Deckkraft (%)", _watermarkOpacity, null);
            Label watermarkInfo = new Label
            {
                AutoSize = true,
                MaximumSize = Dpi.Size(660, 0),
                Text = "Das Wasserzeichen wird als Vordergrundebene über dem PDF-Inhalt gezeichnet und kann daher nicht von Eintrags-Boxen verdeckt werden.",
                Padding = Dpi.Padding(0, 2, 0, 4)
            };
            AddWideRow(grid, watermarkInfo);

            AddSection(grid, "PDF-Kennwortschutz", _bold);
            _passwordProtection.Text = "PDF beim Export mit Kennwort verschlüsseln";
            _passwordProtection.CheckedChanged += delegate { UpdateEncryptionControls(); };
            AddWideRow(grid, _passwordProtection);
            AddRow(grid, "Verschlüsselung", _encryptionMode, null);
            Label encryptionInfo = new Label
            {
                AutoSize = true,
                MaximumSize = Dpi.Size(660, 0),
                Text = "Das Kennwort wird bei jedem Export zweimal abgefragt und nicht gespeichert. " +
                       "AES-256 bietet die stärkere Verschlüsselung; AES-128 ist mit älteren PDF-Programmen kompatibler.",
                Padding = Dpi.Padding(0, 2, 0, 6)
            };
            AddWideRow(grid, encryptionInfo);

            Label placeholders = new Label
            {
                AutoSize = true,
                MaximumSize = Dpi.Size(660, 0),
                Margin = Dpi.Padding(3, 8, 3, 0),
                Text = "Platzhalter: {Company}, {Website}, {Email}, {Phone}, {Database}, {Group}, {Title}, {Date}, {Time}, {Page}, {Pages}. " +
                       "Zusätzlicher Kopf- und Fußzeilentext dürfen Zeilenumbrüche enthalten."
            };
            root.Controls.Add(placeholders, 0, 1);

            FlowLayoutPanel buttons = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                Dock = DockStyle.Fill,
                Padding = Dpi.Padding(0, 8, 0, 0)
            };
            root.Controls.Add(buttons, 0, 2);

            _ok.Text = "OK";
            _ok.AutoSize = true;
            _ok.MinimumSize = Dpi.Size(90, 27);
            _ok.Click += OnOk;
            Button cancel = new Button { Text = "Abbrechen", AutoSize = true, MinimumSize = Dpi.Size(90, 27), DialogResult = DialogResult.Cancel };
            Button defaults = new Button { Text = "Standardwerte", AutoSize = true, MinimumSize = Dpi.Size(90, 27) };
            defaults.Click += delegate { LoadSettings(PdfExportSettings.CreateDefault()); };
            buttons.Controls.Add(_ok);
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(defaults);

            AcceptButton = _ok;
            CancelButton = cancel;

            _logoPath.TextChanged += delegate { UpdateLogoPreview(); };
            LoadSettings(settings ?? PdfExportSettings.CreateDefault());

            Load += delegate
            {
                GlobalWindowManager.AddWindow(this);
                // Auf kleinen Bildschirmen müssen die Schaltflächen erreichbar bleiben.
                Rectangle area = Screen.FromControl(this).WorkingArea;
                if (Height > area.Height) SetBounds(Left, area.Top, Width, area.Height);
                if (Width > area.Width) SetBounds(area.Left, Top, area.Width, Height);
                if (Top < area.Top) Top = area.Top;
                if (Bottom > area.Bottom) Top = area.Bottom - Height;
            };
            FormClosed += delegate { GlobalWindowManager.RemoveWindow(this); };
            ResumeLayout(false);
            PerformLayout();
        }

        private void ConfigureFontComboBoxes()
        {
            List<string> names = new List<string>();
            try
            {
                using (InstalledFontCollection installed = new InstalledFontCollection())
                {
                    foreach (FontFamily family in installed.Families)
                    {
                        if (!string.IsNullOrWhiteSpace(family.Name)) names.Add(family.Name);
                    }
                }
            }
            catch { }

            names.Sort(StringComparer.CurrentCultureIgnoreCase);

            ConfigureFontComboBox(_fontName, names);
            ConfigureFontComboBox(_companyFontName, names);
        }

        private static void ConfigureFontComboBox(ComboBox combo, List<string> names)
        {
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.IntegralHeight = false;
            combo.DropDownHeight = Dpi.Y(300);
            combo.Items.AddRange(names.ToArray());
        }

        private static void ConfigureChoice(ComboBox combo, string[,] choices)
        {
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            for (int i = 0; i < choices.GetLength(0); ++i) combo.Items.Add(choices[i, 0]);
            combo.SelectedIndex = 0;
        }

        private static void SelectChoice(ComboBox combo, string[,] choices, string value)
        {
            for (int i = 0; i < choices.GetLength(0); ++i)
                if (choices[i, 1] == value) combo.SelectedIndex = i;
        }

        private void ConfigureEncryptionComboBox()
        {
            _encryptionMode.DropDownStyle = ComboBoxStyle.DropDownList;
            _encryptionMode.Items.Add(EncryptionAes256Text);
            _encryptionMode.Items.Add(EncryptionAes128Text);
            _encryptionMode.SelectedIndex = 0;
        }

        private static NumericUpDown NewNumber(decimal min, decimal max, int decimals, decimal value)
        {
            return new NumericUpDown
            {
                Minimum = min,
                Maximum = max,
                DecimalPlaces = decimals,
                Increment = (decimals > 0) ? 0.5M : 1M,
                Value = value,
                Width = Dpi.X(100)
            };
        }

        private static void AddSection(TableLayoutPanel grid, string text, Font bold)
        {
            Label label = new Label
            {
                Text = text,
                Font = bold,
                AutoSize = true,
                Padding = Dpi.Padding(0, 12, 0, 4)
            };
            int row = grid.RowCount++;
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.Controls.Add(label, 0, row);
            grid.SetColumnSpan(label, 3);
        }

        private static void AddRow(TableLayoutPanel grid, string labelText, Control control, Control trailing)
        {
            int row = grid.RowCount++;
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Label label = new Label
            {
                Text = labelText,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = Dpi.Padding(0, 6, 8, 6)
            };
            control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            control.Margin = Dpi.Padding(0, 3, 8, 3);
            grid.Controls.Add(label, 0, row);
            grid.Controls.Add(control, 1, row);
            if (trailing != null)
            {
                trailing.Anchor = AnchorStyles.Left;
                grid.Controls.Add(trailing, 2, row);
            }
        }

        private static void AddWideRow(TableLayoutPanel grid, Control control)
        {
            int row = grid.RowCount++;
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            control.AutoSize = true;
            control.Margin = Dpi.Padding(0, 4, 0, 4);
            grid.Controls.Add(control, 0, row);
            grid.SetColumnSpan(control, 3);
        }

        private void LoadSettings(PdfExportSettings s)
        {
            s = (s ?? PdfExportSettings.CreateDefault()).Clone();
            s.Normalize();
            _company.Text = s.CompanyName;
            SelectFont(_companyFontName, s.CompanyFontName);
            SetValue(_companyFontSize, s.CompanyFontSizePt);
            SelectFont(_fontName, s.FontName);
            SetValue(_userNameFontSize, s.UserNameFontSizePt);
            SetValue(_passwordFontSize, s.PasswordFontSizePt);

            SelectChoice(_paperFormat, PaperFormats, s.PaperFormat);
            SelectChoice(_orientation, Orientations, s.Orientation);
            _customPageMargins.Checked = s.UseCustomPageMargins;
            SetValue(_pageMarginTop, s.PageMarginTopMm);
            SetValue(_pageMarginBottom, s.PageMarginBottomMm);
            SetValue(_pageMarginLeft, s.PageMarginLeftMm);
            SetValue(_pageMarginRight, s.PageMarginRightMm);
            UpdatePageMarginControls();

            _headerEnabled.Checked = s.HeaderEnabled;
            _website.Text = s.CompanyWebsite;
            _email.Text = s.CompanyEmail;
            _phone.Text = s.CompanyPhone;
            _logoPath.Text = s.LogoPath;
            _headerText.Text = s.HeaderText;
            _headerLine.Checked = s.HeaderLine;
            SetValue(_headerHeight, s.HeaderHeightMm);
            SetValue(_logoHeight, s.LogoMaxHeightMm);
            SetValue(_headerFontSize, s.HeaderFontSizePt);

            _footerEnabled.Checked = s.FooterEnabled;
            _footerText.Text = s.FooterText;
            _pageNumbers.Checked = s.ShowPageNumbers;
            _footerLine.Checked = s.FooterLine;
            SetValue(_footerHeight, s.FooterHeightMm);
            SetValue(_footerFontSize, s.FooterFontSizePt);

            _watermarkEnabled.Checked = s.WatermarkEnabled;
            _watermarkText.Text = s.WatermarkText;
            SetValue(_watermarkFontSize, s.WatermarkFontSizePt);
            SetValue(_watermarkOpacity, s.WatermarkOpacityPercent);
            _passwordProtection.Checked = s.PasswordProtectionEnabled;
            _openAfterSave.Checked = s.OpenAfterSave;
            _confirmMasterKey.Checked = s.ConfirmMasterKey;
            _encryptionMode.SelectedIndex = string.Equals(s.EncryptionMode, "AES128", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            UpdateEncryptionControls();
            UpdateLogoPreview();
        }

        private static void SelectFont(ComboBox combo, string fontName)
        {
            // Eine nicht installierte Schrift bleibt gewählt; bei der Ausgabe gilt eine ähnliche.
            int index = combo.FindStringExact(fontName);
            if (index < 0) index = combo.Items.Add(fontName);
            combo.SelectedIndex = index;
        }

        private void UpdateEncryptionControls()
        {
            _encryptionMode.Enabled = _passwordProtection.Checked;
        }

        private void UpdatePageMarginControls()
        {
            bool enabled = _customPageMargins.Checked;
            _pageMarginTop.Enabled = enabled;
            _pageMarginBottom.Enabled = enabled;
            _pageMarginLeft.Enabled = enabled;
            _pageMarginRight.Enabled = enabled;
        }

        private static void SetValue(NumericUpDown control, double value)
        {
            decimal d = (decimal)value;
            if (d < control.Minimum) d = control.Minimum;
            if (d > control.Maximum) d = control.Maximum;
            control.Value = d;
        }

        private void OnBrowseLogo(object sender, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "Firmenlogo auswählen";
                dlg.Filter = "Bilddateien|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|Alle Dateien|*.*";
                if (!string.IsNullOrWhiteSpace(_logoPath.Text))
                {
                    try
                    {
                        string dir = Path.GetDirectoryName(_logoPath.Text);
                        if (Directory.Exists(dir)) dlg.InitialDirectory = dir;
                    }
                    catch { }
                }
                if (dlg.ShowDialog(this) == DialogResult.OK) _logoPath.Text = dlg.FileName;
            }
        }

        private void UpdateLogoPreview()
        {
            Image old = _logoPreview.Image;
            _logoPreview.Image = null;
            if (old != null) old.Dispose();

            string path = _logoPath.Text.Trim();
            if (path.Length == 0 || !File.Exists(path)) return;
            try
            {
                using (Image img = Image.FromFile(path))
                    _logoPreview.Image = new Bitmap(img);
            }
            catch { }
        }

        private void OnOk(object sender, EventArgs e)
        {
            string logo = _logoPath.Text.Trim();
            if (logo.Length > 0 && !File.Exists(logo))
            {
                MessageBox.Show(this, "Die angegebene Logo-Datei wurde nicht gefunden.",
                    AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string selectedFont = Convert.ToString(_fontName.SelectedItem);
            if (string.IsNullOrWhiteSpace(selectedFont)) selectedFont = "Arial";
            string selectedCompanyFont = Convert.ToString(_companyFontName.SelectedItem);
            if (string.IsNullOrWhiteSpace(selectedCompanyFont)) selectedCompanyFont = selectedFont;

            PdfExportSettings s = new PdfExportSettings
            {
                CompanyName = _company.Text.Trim(),
                CompanyWebsite = _website.Text.Trim(),
                CompanyEmail = _email.Text.Trim(),
                CompanyPhone = _phone.Text.Trim(),
                CompanyFontName = selectedCompanyFont,
                CompanyFontSizePt = (double)_companyFontSize.Value,
                HeaderEnabled = _headerEnabled.Checked,
                LogoPath = logo,
                HeaderText = _headerText.Text,
                HeaderLine = _headerLine.Checked,
                HeaderHeightMm = (double)_headerHeight.Value,
                LogoMaxHeightMm = (double)_logoHeight.Value,
                HeaderFontSizePt = (double)_headerFontSize.Value,
                FooterEnabled = _footerEnabled.Checked,
                FooterText = _footerText.Text,
                ShowPageNumbers = _pageNumbers.Checked,
                FooterLine = _footerLine.Checked,
                FooterHeightMm = (double)_footerHeight.Value,
                FooterFontSizePt = (double)_footerFontSize.Value,
                FontName = selectedFont,
                UserNameFontSizePt = (double)_userNameFontSize.Value,
                PasswordFontSizePt = (double)_passwordFontSize.Value,
                PaperFormat = PaperFormats[_paperFormat.SelectedIndex, 1],
                Orientation = Orientations[_orientation.SelectedIndex, 1],
                UseCustomPageMargins = _customPageMargins.Checked,
                PageMarginTopMm = (double)_pageMarginTop.Value,
                PageMarginBottomMm = (double)_pageMarginBottom.Value,
                PageMarginLeftMm = (double)_pageMarginLeft.Value,
                PageMarginRightMm = (double)_pageMarginRight.Value,
                WatermarkEnabled = _watermarkEnabled.Checked,
                WatermarkText = _watermarkText.Text,
                WatermarkFontSizePt = (double)_watermarkFontSize.Value,
                WatermarkOpacityPercent = (int)_watermarkOpacity.Value,
                PasswordProtectionEnabled = _passwordProtection.Checked,
                EncryptionMode = (_encryptionMode.SelectedIndex == 1) ? "AES128" : "AES256",
                OpenAfterSave = _openAfterSave.Checked,
                ConfirmMasterKey = _confirmMasterKey.Checked
            };
            s.Normalize();
            _result = s;
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _logoPreview.Image != null)
            {
                _logoPreview.Image.Dispose();
                _logoPreview.Image = null;
            }
            base.Dispose(disposing);
            if (disposing) _bold.Dispose();
        }
    }
}
