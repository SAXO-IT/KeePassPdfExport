// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using KeePass.UI;

namespace KeePassPdfExport
{
    internal sealed class PdfPasswordPromptForm : Form
    {
        private readonly TextBox _password = new TextBox();
        private readonly TextBox _confirm = new TextBox();
        private readonly CheckBox _show = new CheckBox();
        private readonly Button _ok = new Button();
        private readonly bool _aes128;
        private string _resultPassword;

        public string ResultPassword { get { return _resultPassword; } }

        public PdfPasswordPromptForm(string encryptionMode)
        {
            _aes128 = string.Equals(encryptionMode, "AES128", StringComparison.OrdinalIgnoreCase);

            // Alle Maße werden mit Dpi.* selbst umgerechnet. Die automatische Skalierung von
            // .NET vervielfacht hier die Zeilenhöhen (bei 200 % auf Millionen Pixel).
            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None;
            Text = "PDF-Kennwort";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = Dpi.Size(460, 325);
            Font = SystemFonts.MessageBoxFont;

            // Keep the action bar in a completely separate, fixed row. The
            // upper content area may grow and scroll, but it can never occupy
            // the row that contains the three buttons. This is deliberately
            // more defensive than relying on a chain of AutoSize rows, which
            // can become taller than the available client area with Windows
            // text/DPI scaling.
            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0),
                Padding = new Padding(0),
                GrowStyle = TableLayoutPanelGrowStyle.FixedSize
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Dpi.Y(58)));
            Controls.Add(root);

            Panel contentHost = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Margin = new Padding(0),
                Padding = Dpi.Padding(16, 14, 16, 8)
            };
            root.Controls.Add(contentHost, 0, 0);

            // Stack labels and text boxes vertically instead of putting the
            // labels into a narrow fixed-width column. This avoids wrapping of
            // "Kennwort wiederholen" and remains stable with large fonts.
            TableLayoutPanel content = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 7,
                Margin = new Padding(0),
                Padding = new Padding(0),
                GrowStyle = TableLayoutPanelGrowStyle.FixedSize
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int i = 0; i < content.RowCount; ++i)
                content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            contentHost.Controls.Add(content);

            Label intro = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Top,
                Margin = Dpi.Padding(0, 0, 0, 12),
                Text = "Diese PDF wird mit " + (_aes128 ? "AES-128" : "AES-256") +
                       " verschlüsselt. Das Kennwort wird nicht gespeichert."
            };
            content.Controls.Add(intro, 0, 0);

            Label l1 = new Label
            {
                Text = "Kennwort",
                AutoSize = true,
                Dock = DockStyle.Top,
                Margin = Dpi.Padding(0, 0, 0, 3)
            };
            content.Controls.Add(l1, 0, 1);

            ConfigurePasswordBox(_password);
            _password.Margin = Dpi.Padding(0, 0, 0, 10);
            content.Controls.Add(_password, 0, 2);

            Label l2 = new Label
            {
                Text = "Kennwort wiederholen",
                AutoSize = true,
                Dock = DockStyle.Top,
                Margin = Dpi.Padding(0, 0, 0, 3)
            };
            content.Controls.Add(l2, 0, 3);

            ConfigurePasswordBox(_confirm);
            _confirm.Margin = Dpi.Padding(0, 0, 0, 10);
            content.Controls.Add(_confirm, 0, 4);

            // The checkbox has its own full-width row and does not share any
            // parent container with the action bar.
            _show.Text = "Kennwort anzeigen";
            _show.AutoSize = true;
            _show.Dock = DockStyle.Top;
            _show.Margin = Dpi.Padding(0, 0, 0, 10);
            _show.CheckedChanged += delegate
            {
                _password.UseSystemPasswordChar = !_show.Checked;
                _confirm.UseSystemPasswordChar = !_show.Checked;
            };
            content.Controls.Add(_show, 0, 5);

            Label hint = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Top,
                Margin = new Padding(0),
                Text = "Hinweis: Ohne dieses Kennwort kann die erzeugte Datei nicht geöffnet werden."
            };
            content.Controls.Add(hint, 0, 6);

            Panel actionHost = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0),
                Padding = Dpi.Padding(16, 10, 16, 14)
            };
            root.Controls.Add(actionHost, 0, 1);

            TableLayoutPanel buttons = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                Margin = new Padding(0),
                Padding = new Padding(0),
                GrowStyle = TableLayoutPanelGrowStyle.FixedSize
            };
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333F));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.334F));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333F));
            buttons.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            actionHost.Controls.Add(buttons);

            Button cancel = CreateActionButton("Abbrechen", DialogResult.Cancel);
            cancel.Margin = Dpi.Padding(0, 0, 8, 0);

            Button noPassword = CreateActionButton("Ohne Kennwort", DialogResult.Ignore);
            noPassword.Margin = Dpi.Padding(4, 0, 4, 0);

            _ok.Text = "Verschlüsseln";
            _ok.AutoSize = false;
            _ok.Dock = DockStyle.Fill;
            _ok.Margin = Dpi.Padding(8, 0, 0, 0);
            _ok.Click += OnOk;

            buttons.Controls.Add(cancel, 0, 0);
            buttons.Controls.Add(noPassword, 1, 0);
            buttons.Controls.Add(_ok, 2, 0);

            AcceptButton = _ok;
            CancelButton = cancel;
            Shown += delegate { _password.Focus(); };
            Load += delegate { GlobalWindowManager.AddWindow(this); };
            FormClosed += delegate { GlobalWindowManager.RemoveWindow(this); };
            ResumeLayout(false);
            PerformLayout();
        }

        private static Button CreateActionButton(string text, DialogResult result)
        {
            return new Button
            {
                Text = text,
                DialogResult = result,
                AutoSize = false,
                Dock = DockStyle.Fill
            };
        }

        private static void ConfigurePasswordBox(TextBox box)
        {
            box.UseSystemPasswordChar = true;
            box.Dock = DockStyle.Top;
        }

        private void OnOk(object sender, EventArgs e)
        {
            if (_password.Text.Length == 0)
            {
                MessageBox.Show(this, "Bitte ein Kennwort eingeben.", AppInfo.Name,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _password.Focus();
                return;
            }

            string problem = CheckPassword(_password.Text, _aes128);
            if (problem != null)
            {
                MessageBox.Show(this, problem, AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _password.Focus();
                return;
            }

            if (!string.Equals(_password.Text, _confirm.Text, StringComparison.Ordinal))
            {
                MessageBox.Show(this, "Die beiden Kennwörter stimmen nicht überein.", AppInfo.Name,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _confirm.Focus();
                _confirm.SelectAll();
                return;
            }

            _resultPassword = _password.Text;
            DialogResult = DialogResult.OK;
            Close();
        }

        /// <summary>
        /// Das PDF-Format begrenzt Kennwörter. Ohne diese Prüfung ließe sich die Datei in manchen
        /// Programmen nicht mehr öffnen, oder überzählige Zeichen blieben wirkungslos.
        /// </summary>
        internal static string CheckPassword(string password, bool aes128)
        {
            if (!aes128)
                return (Encoding.UTF8.GetByteCount(password) > 127)
                    ? "Das Kennwort ist zu lang. PDF erlaubt bei AES-256 höchstens 127 Bytes (Umlaute zählen doppelt)."
                    : null;

            if (password.Length > 32)
                return "Bei AES-128 wertet PDF nur 32 Zeichen aus. Bitte ein kürzeres Kennwort oder AES-256 verwenden.";
            foreach (char c in password)
                if (c > '\u00FF' || (c >= '\u0080' && c < '\u00A1'))
                    return "Das Zeichen „" + c + "“ ist bei AES-128 nicht möglich. Bitte ein anderes Kennwort oder AES-256 verwenden.";
            return null;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _password.Clear();
                _confirm.Clear();
                _resultPassword = null;
            }
            base.Dispose(disposing);
        }
    }
}
