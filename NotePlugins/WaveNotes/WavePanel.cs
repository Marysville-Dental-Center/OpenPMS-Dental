// WaveNotes: the note window's row that records a visit and asks Wave for the draft.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using NotePlugins;
using OpenPmsDentalBusiness;

namespace WaveNotes
{
    /// <summary>The row of the note window that records a visit (or takes an audio file), sends it to Wave and hands the drafted note to the
    /// window (INotePanel). Nothing is saved to the chart here.</summary>
    internal sealed class WavePanel : FlowLayoutPanel, INotePanel
    {
        private readonly WaveSettings _settings;
        private readonly WaveConnection _connection;

        private readonly Patient _patient;
        private readonly long _userNum;
        private readonly Button _butRecord = NewButton("Record visit");
        private readonly Button _butFile = NewButton("Use audio file...");
        private readonly Button _butRetry = NewButton("Try again");
        private readonly Button _butTranscript = NewButton("What was said...");
        private readonly ProgressBar _level = new ProgressBar { Width = 90, Height = 14, Margin = new Padding(6, 9, 6, 3), Visible = false };
        private readonly Label _status = new Label { AutoSize = true, Margin = new Padding(6, 9, 3, 3), ForeColor = Color.DimGray };
        private readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer { Interval = 200 };
        private readonly CancellationTokenSource _cancel = new CancellationTokenSource();
        private VisitRecorder _recorder;
        private WaveAudio _audio;      // not turned into a note yet
        private bool _isOwnRecording;  // _audio is a file this plugin made, so it is deleted once the note is there
        private bool _isSending;
        private bool _hasHeardSound;
        private string _transcript;
        private bool _isDiscarded;

        /// <summary>Recording, sending, or holding a recording that is not a note yet.</summary>
        public bool IsBusy => _recorder != null || _isSending;
        public bool HasUnsentRecording => _recorder != null || (_audio != null && _isOwnRecording);

        Control INotePanel.Control => this;
        bool INotePanel.HasUnsavedWork => HasUnsentRecording;
        string INotePanel.DiscardQuestion => "Close without a note? The recording is deleted.";
        void INotePanel.OnShown() => OfferUnfinished();

        public event Action<string> NoteReady;
        public event Action BusyChanged;

        public WavePanel(Patient patient, long userNum, WaveSettings settings, WaveConnection connection)
        {
            _patient = patient;
            _userNum = userNum;
            _settings = settings;
            _connection = connection;
            Dock = DockStyle.Top;
            Height = 38;
            WrapContents = false;
            Padding = new Padding(6, 2, 6, 2);
            _butRetry.Visible = false;
            _butTranscript.Visible = false;
            _status.Text = "Wave writes a draft note from the conversation.";
            Controls.AddRange(new Control[] { _butRecord, _butFile, _butRetry, _butTranscript, _level, _status });
            _butRecord.Click += (s, e) => ToggleRecording();
            _butFile.Click += (s, e) => ChooseFile();
            _butRetry.Click += (s, e) => Send();
            _butTranscript.Click += (s, e) => ShowTranscript();
            _timer.Tick += (s, e) => ShowProgress();
        }

        private static Button NewButton(string text) => new Button { Text = text, AutoSize = true, Height = 26, Margin = new Padding(3) };

        /// <summary>Offers a recording that a log-off or a crash cut off. Called once the window is shown.</summary>
        public void OfferUnfinished()
        {
            VisitRecorder.DeleteOld(_settings.RecordingsFolderPath);
            string path = VisitRecorder.FindUnfinished(_settings.RecordingsFolderPath, _userNum, _patient.PatNum);
            if (path == null)
            {
                return;
            }
            DateTime made = File.GetCreationTime(path);
            DialogResult answer = MessageBox.Show(FindForm(),
                "A visit recording for " + _patient.GetNameFL() + " from " + made.ToString("g") + " was not turned into a note.\r\n\r\n"
                + "Send it to Wave now? No deletes the recording.", "Unfinished recording", MessageBoxButtons.YesNoCancel);
            if (answer == DialogResult.No)
            {
                VisitRecorder.TryDelete(path);
            }
            else if (answer == DialogResult.Yes)
            {
                SetOwnRecording(path);
                Send();
            }
        }

        private bool ConfirmConsent(string question)
        {
            return MessageBox.Show(FindForm(),
                question + "\r\n\r\nThe audio is sent to Wave (wave.co). Do not use this with real patients until the practice has a signed "
                + "Business Associate Agreement with Wave.", "Patient: " + _patient.GetNameFL(), MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        private void ToggleRecording()
        {
            if (_recorder != null)
            {
                FinishRecording();
                return;
            }
            if (!VisitRecorder.HasMicrophone)
            {
                MessageBox.Show(FindForm(), "Windows does not find a microphone on this computer.", "Record visit");
                return;
            }
            if (!ConfirmConsent("Has everyone in the room agreed to be recorded?") || !DiscardUnsent())
            {
                return;
            }
            try
            {
                _recorder = new VisitRecorder(VisitRecorder.NewFilePath(_settings.RecordingsFolderPath, _userNum, _patient.PatNum));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                ErrorLog.Write(e);
                MessageBox.Show(FindForm(), "Recording could not start.\r\n" + e.Message, "Record visit");
                return;
            }
            _hasHeardSound = false;
            _timer.Start();
            UpdateButtons();
            ShowProgress();
        }

        private void ShowProgress()
        {
            if (_recorder == null)
            {
                return;
            }
            int level = _recorder.TakeLevel();
            _hasHeardSound |= level >= 2;
            _level.Value = level;
            TimeSpan elapsed = _recorder.Elapsed;
            bool isQuiet = !_hasHeardSound && elapsed.TotalSeconds > 5;
            SetStatus("Recording " + elapsed.ToString(@"h\:mm\:ss") + (isQuiet ? "   No sound yet. Check the microphone." : ""), isWarning: true);
            if (_recorder.HasEnded || elapsed >= _settings.MaxRecordingLength)
            {
                FinishRecording();
            }
        }

        private void FinishRecording()
        {
            _timer.Stop();
            VisitRecorder recorder = _recorder;
            recorder.Dispose();
            _recorder = null;
            SetOwnRecording(recorder.FilePath);
            if (recorder.Error != null)
            {
                ErrorLog.Write(recorder.Error);
                UpdateButtons();
                SetStatus("Recording stopped by itself after " + recorder.Elapsed.ToString(@"h\:mm\:ss") + ".", isWarning: true);
                if (MessageBox.Show(FindForm(), "The recording stopped by itself after " + recorder.Elapsed.ToString(@"h\:mm\:ss") + ".\r\n"
                    + recorder.Error.Message + "\r\n\r\nSend what was recorded to Wave?", "Record visit", MessageBoxButtons.YesNo) != DialogResult.Yes)
                {
                    return; // kept: Try again sends it, closing the window asks about it
                }
            }
            Send();
        }

        private void ChooseFile()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Audio of the visit with " + _patient.GetNameFL();
                dialog.Filter = "Audio|*.wav;*.mp3;*.m4a;*.mp4;*.aac;*.flac;*.ogg;*.opus;*.webm";
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
                {
                    return;
                }
                string contentType = WaveClient.GetContentType(dialog.FileName);
                if (contentType == null)
                {
                    MessageBox.Show(FindForm(), "Wave does not accept this type of audio file.", "Use audio file");
                    return;
                }
                if (!ConfirmConsent("Is this the recording of " + _patient.GetNameFL() + "'s visit, made with everyone's agreement?\r\n"
                    + Path.GetFileName(dialog.FileName)) || !DiscardUnsent())
                {
                    return;
                }
                _audio = new WaveAudio
                {
                    FilePath = dialog.FileName, ContentType = contentType, Key = Guid.NewGuid().ToString("N"),
                    RecordedAtUtc = File.GetLastWriteTimeUtc(dialog.FileName)
                };
                _isOwnRecording = false;
            }
            Send();
        }

        private void SetOwnRecording(string path)
        {
            _isOwnRecording = true;
            _audio = new WaveAudio
            {
                FilePath = path, ContentType = "audio/wav", Key = Path.GetFileNameWithoutExtension(path).Split('_')[2],
                RecordedAtUtc = File.GetCreationTimeUtc(path)
            };
        }

        private bool DiscardUnsent()
        {
            if (_audio == null || !_isOwnRecording)
            {
                return true;
            }
            if (MessageBox.Show(FindForm(), "The last recording has not been turned into a note. Delete it?", "Record visit", MessageBoxButtons.OKCancel) != DialogResult.OK)
            {
                return false;
            }
            DeleteRecording();
            return true;
        }

        private async void Send()
        {
            _isSending = true;
            UpdateButtons();
            try
            {
                WaveNote note = await WaveClient.CreateNoteAsync(_connection, _audio, new Progress<string>(x => SetStatus(x, isWarning: false)), _cancel.Token);
                if (IsDisposed)
                {
                    return;
                }
                DeleteRecording(afterDraft: true);
                _transcript = DictationText.Normalize(note.Transcript);
                NoteReady?.Invoke(note.Summary.Length > 0 ? note.Summary : _transcript);
                SetStatus("Draft added. Check every line before saving.", isWarning: false);
            }
            catch (OperationCanceledException)
            {
                // the window was closed
            }
            catch (Exception e)
            {
                ErrorLog.Write(e);
                SetStatus(e is WaveException || e is IOException ? e.Message : "Something went wrong. See " + ErrorLog.PathForDisplay, isWarning: true);
            }
            finally
            {
                _isSending = false;
                if (_isDiscarded)
                {
                    DeleteRecording();
                }
                UpdateButtons();
            }
        }

        /// <param name="afterDraft">True once Wave has made the draft: DeleteRecordingAfterDraft=false keeps the file instead.</param>
        private void DeleteRecording(bool afterDraft = false)
        {
            if (_audio != null && _isOwnRecording)
            {
                if (!(afterDraft && !_settings.DeleteRecordingAfterDraft && VisitRecorder.TryKeep(_audio.FilePath)))
                {
                    VisitRecorder.TryDelete(_audio.FilePath);
                }
            }
            _audio = null;
        }

        /// <summary>The user chose to close the window without a note.</summary>
        public void Discard()
        {
            _cancel.Cancel();
            _timer.Stop();
            if (_recorder != null)
            {
                _recorder.Dispose();
                VisitRecorder.TryDelete(_recorder.FilePath);
                _recorder = null;
            }
            _isDiscarded = true;
            if (!_isSending) // else the file may still be open: Send deletes it when it ends
            {
                DeleteRecording();
            }
        }

        private void SetStatus(string text, bool isWarning)
        {
            if (IsDisposed)
            {
                return;
            }
            _status.ForeColor = isWarning ? Color.Firebrick : Color.DimGray;
            _status.Text = text;
        }

        private void UpdateButtons()
        {
            if (IsDisposed)
            {
                return;
            }
            bool isRecording = _recorder != null;
            _butRecord.Text = isRecording ? "Stop and write note" : "Record visit";
            _butRecord.Enabled = !_isSending;
            _butFile.Visible = !isRecording;
            _butFile.Enabled = !_isSending;
            _butRetry.Visible = !isRecording && !_isSending && _audio != null;
            _butTranscript.Visible = !isRecording && !_isSending && !string.IsNullOrEmpty(_transcript);
            _level.Visible = isRecording;
            BusyChanged?.Invoke();
        }

        private void ShowTranscript()
        {
            Form form = new Form
            {
                Text = "What was said - " + _patient.GetNameFL(), Size = new Size(620, 600), StartPosition = FormStartPosition.CenterParent,
                ShowInTaskbar = false, Font = new Font("Segoe UI", 9f)
            };
            TextBox text = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Color.White,
                Font = new Font("Segoe UI", 11f), Text = _transcript
            };
            form.Controls.Add(text);
            form.Shown += (s, e) => text.Select(0, 0);
            form.Show(FindForm());
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                // Closed without asking (log-off): the recording is completed and kept, and offered next time.
                _cancel.Cancel();
                _timer.Dispose();
                _recorder?.Dispose();
                _recorder = null;
            }
            base.Dispose(disposing);
        }
    }
}
