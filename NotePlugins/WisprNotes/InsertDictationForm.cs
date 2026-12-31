// WisprNotes: the small dictation box of the Procedure window's note.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Drawing;
using System.Windows.Forms;
using NotePlugins;
using OpenPmsDentalBusiness;

namespace WisprNotes
{
    /// <summary>Compact dictation box used from FormProcEdit's note context menu. Returns text only;
    /// FormProcEdit performs the save, signature and history itself.</summary>
    internal class InsertDictationForm : Form
    {
        private readonly TextBox _textNote;
        private readonly CheckBox _checkExpand;

        public string DictatedText { get; private set; } = "";

        public InsertDictationForm(string patientName, bool expandQuickPaste)
        {
            Text = "Dictate into procedure note" + (string.IsNullOrEmpty(patientName) ? "" : " - " + patientName);
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(700, 420);
            MinimumSize = new Size(480, 300);
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9f);

            _textNote = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                AcceptsReturn = true,
                ScrollBars = ScrollBars.Vertical,
                Font = new Font("Segoe UI", 12f)
            };
            FlowLayoutPanel flow = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            Button butCancel = new Button { Text = "Cancel", Width = 90, DialogResult = DialogResult.Cancel };
            Button butOk = new Button { Text = "&Insert", Width = 90 };
            Button butSoap = new Button { Text = "Format as SOAP", Width = 110 };
            _checkExpand = new CheckBox { Text = "Expand ?abbreviations", AutoSize = true, Checked = expandQuickPaste, Margin = new Padding(3, 7, 12, 3) };
            butOk.Click += (s, e) =>
            {
                string text = DictationText.Normalize(_textNote.Text);
                if (_checkExpand.Checked)
                {
                    text = DictationText.ExpandQuickPaste(text, EnumQuickPasteType.Procedure);
                }
                DictatedText = text;
                DialogResult = DialogResult.OK;
            };
            butSoap.Click += (s, e) =>
            {
                string formatted = DictationText.FormatSoap(_textNote.Text, out bool changed);
                if (changed)
                {
                    _textNote.Text = formatted;
                }
            };
            flow.Controls.Add(butCancel);
            flow.Controls.Add(butOk);
            flow.Controls.Add(butSoap);
            flow.Controls.Add(_checkExpand);
            Controls.Add(_textNote);
            Controls.Add(flow);
            CancelButton = butCancel;
            Shown += (s, e) => _textNote.Focus();
        }
    }
}
