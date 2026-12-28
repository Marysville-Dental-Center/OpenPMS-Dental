// FB-2d (docs/specs/fb2d-windows-beside-the-program.md, section 4): an existing window shown beside the program. The window keeps its own
// code; this adapter gives PatientWindows what it asks (unsaved edits, save and close, close) through delegates the caller supplies, and
// shows the window as an ordinary one: its title with the patient, in the taskbar, not owned by the main window, centred on it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;

namespace OpenPmsDental {
	///<summary>A window shown beside the program, as PatientWindows sees it.</summary>
	public sealed class PatientWindowOfForm:IPatientWindow {
		private readonly Form _form;
		private readonly Func<bool> _funcHasUnsavedChanges;
		private readonly Func<bool> _funcSaveAndClose;
		private readonly Action _actionCloseWithoutSaving;

		public long PatNum { get; }
		public string WindowKind { get; }
		public long RecordNum { get; }
		public string WindowName { get; }
		///<summary>READS-APPT: of a window that is filled after it is shown, asked when it is needed; null for one whose name is known.</summary>
		public Func<string>? FuncGetPatientName { get; set; }
		private readonly string _patientName;
		public string PatientName => FuncGetPatientName==null ? _patientName : FuncGetPatientName();

		///<summary>funcHasUnsavedChanges: whether closing now loses edits. funcSaveAndClose: the window's own Save (every check), then close;
		///false when refused. actionCloseWithoutSaving: the window's own Cancel or close.</summary>
		public PatientWindowOfForm(Form form,long patNum,string windowKind,long recordNum,string windowName,string patientName,
			Func<bool> funcHasUnsavedChanges,Func<bool> funcSaveAndClose,Action actionCloseWithoutSaving)
		{
			_form=form;
			PatNum=patNum;
			WindowKind=windowKind;
			RecordNum=recordNum;
			WindowName=windowName;
			_patientName=patientName;
			_funcHasUnsavedChanges=funcHasUnsavedChanges;
			_funcSaveAndClose=funcSaveAndClose;
			_actionCloseWithoutSaving=actionCloseWithoutSaving;
		}

		public bool HasUnsavedChanges => !IsClosed && _funcHasUnsavedChanges();

		public bool IsClosed => _form.IsDisposed || _form.Disposing;

		public bool SaveAndClose() {
			if(IsClosed) {
				return true;
			}
			return _funcSaveAndClose() || IsClosed;
		}

		public void CloseWithoutSaving() {
			if(!IsClosed) {
				_actionCloseWithoutSaving();
			}
		}

		public void BringForward() {
			if(IsClosed) {
				return;
			}
			if(_form.WindowState==FormWindowState.Minimized) {
				_form.WindowState=FormWindowState.Normal;
			}
			_form.BringToFront();
			_form.Activate();
		}

		///<summary>Rules 1 and 2: shows form beside the program, titled "<its title> - <patient>", in the taskbar, not owned by formMain (an
		///owned window would stay above it), centred on formMain's screen area. Registers it with patientWindows and drops it when it closes.
		///When the record already has a window, brings that forward instead, disposes form and returns false. isClosedOnDialogResult (FB-2d-2): the
		///window was written to be blocking and ends by setting DialogResult, which closes only a blocking window; it is closed once it set one
		///and is no longer busy (no window of its own open over it).
		///isPatientInTitle: the window's own title already names the patient (Edit Appointment), so it is not added again.</summary>
		public static bool Show(PatientWindows patientWindows,Form? formMain,PatientWindowOfForm patientWindow,bool isClosedOnDialogResult=false,
			bool isPatientInTitle=false)
		{
			Form form=patientWindow._form;
			if(patientWindows.TryBringForward(patientWindow.WindowKind,patientWindow.RecordNum)) {
				form.Dispose();
				return false;
			}
			//After the window's own Load (which may translate its title): the patient's name never goes through translation.
			if(!isPatientInTitle) {
				form.Load+=(sender,e) => form.Text=form.Text+" - "+patientWindow.PatientName;
			}
			form.ShowInTaskbar=true;
			if(formMain!=null && !formMain.IsDisposed) {
				form.StartPosition=FormStartPosition.Manual;
				Rectangle rectangleMain=formMain.WindowState==FormWindowState.Minimized ? Screen.FromControl(formMain).WorkingArea : formMain.Bounds;
				form.Location=new Point(rectangleMain.Left+Math.Max(0,(rectangleMain.Width-form.Width)/2),
					rectangleMain.Top+Math.Max(0,(rectangleMain.Height-form.Height)/2));
			}
			if(isClosedOnDialogResult) {
				CloseOnDialogResult(form);
			}
			patientWindows.Add(patientWindow);
			form.Show();
			return true;
		}

		///<summary>Closes form after it set DialogResult (its OK, Save, Cancel or Delete), at the first idle moment while it is enabled: a message
		///or window it opened disables it, and its own handler runs to the end before the program is idle.</summary>
		private static void CloseOnDialogResult(Form form) {
			EventHandler eventHandlerIdle=(sender,e) => {
				if(!form.IsDisposed && !form.Disposing && form.Visible && form.Enabled && form.DialogResult!=DialogResult.None) {
					form.Close();
					if(!form.IsDisposed && form.Visible) {
						form.DialogResult=DialogResult.None;//its closing was cancelled: it stays open, as a blocking window would
					}
				}
			};
			Application.Idle+=eventHandlerIdle;
			form.Disposed+=(sender,e) => Application.Idle-=eventHandlerIdle;
		}
	}
}
