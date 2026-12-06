// FB-2d-2 (docs/specs/fb2d-windows-beside-the-program.md, section 4): a WPF window of the program (a Frm, such as Commlog) shown beside the
// program, as PatientWindows sees it. The Frm keeps its own code; its frame is an ordinary window in the taskbar, not owned by the main window,
// titled "<its title> - <patient>" (the patient's name is added after the Frm's own Load, so it never passes through translation, and stays
// when the Frm changes its title, as Commlog's autosave does).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDental {
	public sealed class PatientWindowOfFrm:IPatientWindow {
		private readonly FrmODBase _frmODBase;
		private readonly Func<bool> _funcHasUnsavedChanges;
		private readonly Func<bool> _funcSaveAndClose;
		private readonly Action _actionCloseWithoutSaving;
		private bool _isClosed;

		public long PatNum { get; }
		public string WindowKind { get; }
		public long RecordNum { get; }
		public string WindowName { get; }
		public string PatientName { get; }

		public PatientWindowOfFrm(FrmODBase frmODBase,long patNum,string windowKind,long recordNum,string windowName,string patientName,
			Func<bool> funcHasUnsavedChanges,Func<bool> funcSaveAndClose,Action actionCloseWithoutSaving)
		{
			_frmODBase=frmODBase;
			PatNum=patNum;
			WindowKind=windowKind;
			RecordNum=recordNum;
			WindowName=windowName;
			PatientName=patientName;
			_funcHasUnsavedChanges=funcHasUnsavedChanges;
			_funcSaveAndClose=funcSaveAndClose;
			_actionCloseWithoutSaving=actionCloseWithoutSaving;
			_frmODBase.FormClosed+=(sender,e) => _isClosed=true;
		}

		public bool HasUnsavedChanges => !_isClosed && _funcHasUnsavedChanges();

		public bool IsClosed => _isClosed;

		public bool SaveAndClose() {
			if(_isClosed) {
				return true;
			}
			return _funcSaveAndClose() || _isClosed;
		}

		public void CloseWithoutSaving() {
			if(!_isClosed) {
				_actionCloseWithoutSaving();
			}
		}

		public void BringForward() {
			if(!_isClosed) {
				_frmODBase.BringForward();
			}
		}

		///<summary>Rules 1 and 2: shows the Frm beside the program and registers it. When the record already has a window, brings that forward
		///instead and returns false (the Frm is never shown).</summary>
		public static bool Show(PatientWindows patientWindows,PatientWindowOfFrm patientWindow) {
			if(patientWindows.TryBringForward(patientWindow.WindowKind,patientWindow.RecordNum)) {
				return false;
			}
			FrmODBase frmODBase=patientWindow._frmODBase;
			frmODBase.Load+=(sender,e) => frmODBase.TextSuffix=" - "+patientWindow.PatientName;
			patientWindows.Add(patientWindow);
			frmODBase.Show();
			return true;
		}
	}
}
