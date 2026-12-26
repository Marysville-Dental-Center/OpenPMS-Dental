// Note plug-ins: the note window bound to one patient, saved as a commlog or procedure note.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace NotePlugins
{
    /// <summary>
    /// The note window, bound to one patient: a large plain text box (a standard Win32 EDIT control, which dictation apps such as
    /// Wispr Flow type into reliably and which avoids ODtextBox's per-keystroke quick paste scan and spell-check repainting), then
    /// Save as Commlog or Save as Procedure Note. Quick paste expansion is applied once, on save, if enabled. A plug-in may add a
    /// panel above the text box (INotePanel) that fills it with a draft, as WaveNotes does with a recorded visit.
    /// </summary>
    internal class NoteForm : Form
    {
        private readonly Patient _patient;
        private readonly TextBox _textNote;
        private readonly RadioButton _radioCommlog;
        private readonly RadioButton _radioProc;
        private readonly ComboBox _comboCommType;
        private readonly ComboBox _comboProc;
        private readonly CheckBox _checkExpand;
        private readonly Label _labelStatus;
        private readonly List<Def> _listCommTypes;
        private readonly List<Procedure> _listProcs;
        private readonly Button _butSave;
        private readonly INotePanel _panel; // null when the plug-in adds none
        private readonly long _userNum = Security.CurUser.UserNum;
        private bool _isDiscarding;
        private bool _isForcedClose;

        public long PatNum => _patient.PatNum;
        public bool IsSaved { get; private set; }

        public NoteForm(Patient patient, long procNumSelected, INotePanel panel, NoteFormOptions options)
        {
            _patient = patient;
            Text = PluginInfo.WindowTitle + " - " + patient.GetNameFL();
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(900, 680);
            MinimumSize = new Size(640, 480);
            KeyPreview = true;
            Font = new Font("Segoe UI", 9f);

            Label labelPatient = new Label
            {
                Dock = DockStyle.Top,
                Height = 34,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                Text = patient.GetNameFL() + "   (PatNum " + patient.PatNum
                    + (patient.Birthdate.Year > 1880 ? ", DOB " + patient.Birthdate.ToShortDateString() : "") + ")",
                Padding = new Padding(8, 6, 8, 0)
            };
            Label labelHint = new Label
            {
                Dock = DockStyle.Top,
                Height = 36,
                ForeColor = Color.DimGray,
                Padding = new Padding(8, 2, 8, 0),
                Text = PluginInfo.Hint
            };
            _textNote = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                AcceptsReturn = true,
                AcceptsTab = false,
                ScrollBars = ScrollBars.Vertical,
                WordWrap = true,
                Font = new Font("Segoe UI", 12f),
                MaxLength = 0
            };
            _textNote.TextChanged += (s, e) => UpdateStatus();

            // ---- bottom panel
            TableLayoutPanel bottom = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 120,
                ColumnCount = 3,
                RowCount = 3,
                Padding = new Padding(8)
            };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230));
            for (int i = 0; i < 3; i++)
            {
                bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            }

            _radioCommlog = new RadioButton { Text = "Save as Commlog", AutoSize = true, Anchor = AnchorStyles.Left };
            _radioProc = new RadioButton { Text = "Save as Procedure Note", AutoSize = true, Anchor = AnchorStyles.Left };
            _comboCommType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            _comboProc = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            _checkExpand = new CheckBox { Text = "Expand ?abbreviations (Quick Paste)", AutoSize = true, Checked = options?.ExpandQuickPaste ?? true, Anchor = AnchorStyles.Left };
            _labelStatus = new Label { AutoSize = true, ForeColor = Color.DimGray, Anchor = AnchorStyles.Left };

            Button butSoap = new Button { Text = "Format as SOAP", Width = 110, Height = 26 };
            butSoap.Click += (s, e) => FormatSoap();
            _butSave = new Button { Text = "&Save", Width = 100, Height = 26 };
            _butSave.Click += (s, e) => Save();
            Button butCancel = new Button { Text = "Cancel", Width = 100, Height = 26 };
            butCancel.Click += (s, e) => Close(); // the window is not modal, so DialogResult would not close it

            FlowLayoutPanel flowButtons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0) };
            flowButtons.Controls.Add(butCancel);
            flowButtons.Controls.Add(_butSave);
            FlowLayoutPanel flowTools = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0) };
            flowTools.Controls.Add(butSoap);

            bottom.Controls.Add(_radioCommlog, 0, 0);
            bottom.Controls.Add(_comboCommType, 1, 0);
            bottom.Controls.Add(flowTools, 2, 0);
            bottom.Controls.Add(_radioProc, 0, 1);
            bottom.Controls.Add(_comboProc, 1, 1);
            bottom.Controls.Add(_checkExpand, 0, 2);
            bottom.Controls.Add(_labelStatus, 1, 2);
            bottom.Controls.Add(flowButtons, 2, 2);

            Controls.Add(_textNote);
            Controls.Add(bottom);
            if (panel != null)
            {
                _panel = panel;
                _panel.NoteReady += AddDraft;
                _panel.BusyChanged += () => _butSave.Enabled = !_panel.IsBusy;
                Controls.Add(_panel.Control);
            }
            Controls.Add(labelHint);
            Controls.Add(labelPatient);
            CancelButton = butCancel;

            // ---- data
            _listCommTypes = Defs.GetDefsForCategory(DefCat.CommLogTypes, isShort: true);
            long defaultType = Commlogs.GetTypeAuto(CommItemTypeAuto.MISC);
            foreach (Def def in _listCommTypes)
            {
                _comboCommType.Items.Add(def.ItemName);
            }
            int idxType = _listCommTypes.FindIndex(x => x.DefNum == defaultType);
            if (!string.IsNullOrWhiteSpace(options?.DefaultCommlogType))
            {
                int idxNamed = _listCommTypes.FindIndex(x => string.Equals(x.ItemName, options.DefaultCommlogType.Trim(), StringComparison.OrdinalIgnoreCase));
                if (idxNamed >= 0)
                {
                    idxType = idxNamed;
                }
            }
            if (_comboCommType.Items.Count > 0)
            {
                _comboCommType.SelectedIndex = idxType >= 0 ? idxType : 0;
            }

            _listProcs = Procedures.Refresh(patient.PatNum)
                .Where(x => x.ProcStatus == ProcStat.C || x.ProcStatus == ProcStat.TP || x.ProcStatus == ProcStat.TPi
                    || x.ProcStatus == ProcStat.EC || x.ProcStatus == ProcStat.EO)
                .OrderByDescending(x => x.ProcNum == procNumSelected)
                .ThenByDescending(x => x.ProcDate.Date == DateTime.Today)
                .ThenByDescending(x => x.ProcDate)
                .ToList();
            foreach (Procedure proc in _listProcs)
            {
                _comboProc.Items.Add(DescribeProc(proc));
            }
            if (_comboProc.Items.Count > 0)
            {
                _comboProc.SelectedIndex = 0;
            }
            else
            {
                _radioProc.Enabled = false;
                _comboProc.Enabled = false;
            }
            _radioProc.Checked = procNumSelected > 0 && _listProcs.Any(x => x.ProcNum == procNumSelected);
            _radioCommlog.Checked = !_radioProc.Checked;
            UpdateStatus();
            ODEvent.Fired += OnShutdown;
            Shown += (s, e) =>
            {
                _textNote.Focus(); // ready for a dictation hotkey immediately
                _panel?.OnShown();
            };
        }

        /// <summary>Raised by FormOpenDental.SaveWork before it closes the open windows. Tag is true for a forced
        /// close (inactivity log-off, shutdown): nobody is there to answer a question, so a recording is kept.</summary>
        private void OnShutdown(ODEventArgs e)
        {
            if (e.EventType == ODEventType.Shutdown && e.Tag is bool isForced && isForced)
            {
                _isForcedClose = true;
            }
        }

        protected override void Dispose(bool disposing)
        {
            ODEvent.Fired -= OnShutdown;
            base.Dispose(disposing);
        }

        private void AddDraft(string draft)
        {
            string existing = _textNote.Text.TrimEnd();
            _textNote.Text = existing.Length == 0 ? draft : existing + "\r\n\r\n" + draft;
        }

        private static string DescribeProc(Procedure proc)
        {
            ProcedureCode code = ProcedureCodes.GetProcCode(proc.CodeNum);
            string tooth = string.IsNullOrEmpty(proc.ToothNum) ? "" : " #" + proc.ToothNum + (string.IsNullOrEmpty(proc.Surf) ? "" : " " + proc.Surf);
            return proc.ProcDate.ToShortDateString() + "  " + proc.ProcStatus + "  " + code.ProcCode + tooth + "  " + code.Descript
                + (proc.IsLocked ? "  [locked: will append]" : "");
        }

        private void UpdateStatus()
        {
            int words = _textNote.Text.Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;
            _labelStatus.Text = words + " words";
        }

        private void FormatSoap()
        {
            string formatted = DictationText.FormatSoap(_textNote.Text, out bool changed);
            if (!changed)
            {
                MessageBox.Show(this, "No section cues found. Start sentences with Subjective, Objective, Assessment or Plan.", "Format as SOAP");
                return;
            }
            _textNote.Text = formatted;
        }

        private void Save()
        {
            // The window stays open while the program is used, so somebody else may have logged on meanwhile.
            if (Security.CurUser == null || Security.CurUser.UserNum != _userNum)
            {
                MessageBox.Show(this, "Another user is logged on now. Only the user who opened this window can save the note.", PluginInfo.WindowTitle);
                return;
            }
            string text = DictationText.Normalize(_textNote.Text);
            if (text.Length == 0)
            {
                MessageBox.Show(this, "The note is empty.", PluginInfo.WindowTitle);
                return;
            }
            bool isProc = _radioProc.Checked;
            if (_checkExpand.Checked)
            {
                text = DictationText.ExpandQuickPaste(text, isProc ? EnumQuickPasteType.Procedure : EnumQuickPasteType.CommLog);
            }
            bool ok;
            string error;
            if (isProc)
            {
                if (_comboProc.SelectedIndex < 0)
                {
                    MessageBox.Show(this, "Choose a procedure.", PluginInfo.WindowTitle);
                    return;
                }
                ok = NoteWriter.TryAppendProcNote(_listProcs[_comboProc.SelectedIndex].ProcNum, text, out error);
            }
            else
            {
                long commType = _comboCommType.SelectedIndex >= 0 ? _listCommTypes[_comboCommType.SelectedIndex].DefNum : 0;
                ok = NoteWriter.TrySaveCommlog(_patient.PatNum, commType, text, out error);
            }
            if (!ok)
            {
                if (!string.IsNullOrEmpty(error))
                {
                    MessageBox.Show(this, error, PluginInfo.WindowTitle);
                }
                return; // keep the window and the dictated text
            }
            IsSaved = true;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            bool hasRecording = _panel != null && (_panel.IsBusy || _panel.HasUnsavedWork);
            if (!_isForcedClose && !_isDiscarding && (hasRecording || (!IsSaved && _textNote.Text.Trim().Length > 0)))
            {
                string question = hasRecording ? _panel.DiscardQuestion : "Discard the text?";
                if (MessageBox.Show(this, question, PluginInfo.WindowTitle, MessageBoxButtons.OKCancel) != DialogResult.OK
                    || IsDisposed)
                {
                    e.Cancel = true;
                    return;
                }
                _isDiscarding = true;
                _panel?.Discard();
            }
            base.OnFormClosing(e);
        }
    }

    /// <summary>A plug-in's choices for a new note window, from its settings file.</summary>
    internal sealed class NoteFormOptions
    {
        /// <summary>The commlog type selected at first, by its name (Definitions, Commlog Types); blank or unknown: the automatic Misc type.</summary>
        public string DefaultCommlogType = "";

        /// <summary>Whether "Expand ?abbreviations (Quick Paste)" starts checked.</summary>
        public bool ExpandQuickPaste = true;
    }
}
