// FB-2d (docs/specs/fb2d-windows-beside-the-program.md, sections 4 and 7): windows that open beside the program instead of blocking it.
// The registry of the open windows (kind, record, patient): one window per record, and the question asked before the main window changes
// patient, logs off or closes. No window or database code here, so the rules are tested with stand-ins (FB2Tests, PatientWindowsTests).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDental {
	///<summary>A window open beside the program, for one patient's record (FB-2d, section 7).</summary>
	public interface IPatientWindow {
		///<summary>The patient the window belongs to.</summary>
		long PatNum { get; }
		///<summary>What the window shows, the same for every record of its kind ("Perio Chart", "Lab Case").</summary>
		string WindowKind { get; }
		///<summary>The record: the patient for a window of one per patient (Perio Chart), else the record's primary key.</summary>
		long RecordNum { get; }
		///<summary>The name the question uses: the window's title without its patient ("Perio Chart", "Lab Case").</summary>
		string WindowName { get; }
		///<summary>The patient's name, as the question names them.</summary>
		string PatientName { get; }
		///<summary>True when closing now would lose edits: the question is asked only then.</summary>
		bool HasUnsavedChanges { get; }
		///<summary>True once the window was closed or disposed.</summary>
		bool IsClosed { get; }
		///<summary>Saves with every check the window's own Save makes, then closes. False when a check refused: the window stays open.</summary>
		bool SaveAndClose();
		///<summary>Closes without saving the unsaved edits (a window that always saves on close, such as Perio Chart, still does).</summary>
		void CloseWithoutSaving();
		///<summary>Restores the window when minimised and brings it to the front.</summary>
		void BringForward();
	}

	///<summary>The answer to "Save changes to <window> for <patient> before ...?".</summary>
	public enum PatientWindowAnswer {
		Yes,
		No,
		Cancel,
	}

	///<summary>The open windows beside the program. One instance, owned by the main window (FormOpenDental) and given to the modules that open
	///windows; used on the UI thread only.</summary>
	public sealed class PatientWindows {
		private readonly List<IPatientWindow> _listWindows=new List<IPatientWindow>();
		///<summary>True while questions are being asked: a second patient change meanwhile is not asked about again.</summary>
		private bool _isAsking;
		///<summary>The last number given to a new record, which has no key yet (FB-2d-2: several new commlogs may be open).</summary>
		private long _recordNumNewLast;

		///<summary>A record number for a window of a record that has no key yet: negative, never the same twice, so each new record gets its own
		///window (one window per record still holds for saved ones).</summary>
		public long GetRecordNumForNew() {
			_recordNumNewLast--;
			return _recordNumNewLast;
		}

		///<summary>The open windows, oldest first, closed ones dropped.</summary>
		public List<IPatientWindow> GetOpen() {
			_listWindows.RemoveAll(x => x.IsClosed);
			return _listWindows.ToList();
		}

		///<summary>The open window of the record, or null.</summary>
		public IPatientWindow? Find(string windowKind,long recordNum) {
			return GetOpen().FirstOrDefault(x => x.WindowKind==windowKind && x.RecordNum==recordNum);
		}

		///<summary>Rule 3, one window per record: brings the record's open window forward and returns true; false when it has none.</summary>
		public bool TryBringForward(string windowKind,long recordNum) {
			IPatientWindow? patientWindow=Find(windowKind,recordNum);
			if(patientWindow==null) {
				return false;
			}
			patientWindow.BringForward();
			return true;
		}

		///<summary>Adds a window just opened. A second window of the same record is refused (the caller brings the first forward instead).</summary>
		public bool Add(IPatientWindow patientWindow) {
			if(Find(patientWindow.WindowKind,patientWindow.RecordNum)!=null) {
				return false;
			}
			_listWindows.Add(patientWindow);
			return true;
		}

		///<summary>Rule 5: before the main window changes to patNumNew, every window of another patient closes. A window with unsaved edits asks
		///first (funcAsk): Yes saves and closes, a refused save keeping it open and stopping the switch; No closes without saving; Cancel keeps it
		///and stops the switch. canCancel false (the patient already changed, or a forced change): the question has no Cancel, and a refused
		///save keeps that window open without stopping anything. True when the switch may go on.</summary>
		public bool TryLeavePatient(long patNumNew,bool canCancel,Func<IPatientWindow,bool,PatientWindowAnswer> funcAsk) {
			return TryClose(GetOpen().FindAll(x => x.PatNum!=patNumNew),canCancel,funcAsk);
		}

		///<summary>Rule 6: log off, switching user or closing the program. Every window closes, asking as in TryLeavePatient. True when all
		///closed; false when the user chose Cancel or a save was refused.</summary>
		public bool TryCloseAll(bool canCancel,Func<IPatientWindow,bool,PatientWindowAnswer> funcAsk) {
			return TryClose(GetOpen(),canCancel,funcAsk);
		}

		///<summary>A forced log off or close: every window closes without a question; unsaved edits are not saved.</summary>
		public void CloseAllWithoutSaving() {
			List<IPatientWindow> listWindows=GetOpen();
			for(int i=0;i<listWindows.Count;i++) {
				listWindows[i].CloseWithoutSaving();
			}
			_listWindows.RemoveAll(x => x.IsClosed);
		}

		private bool TryClose(List<IPatientWindow> listWindows,bool canCancel,Func<IPatientWindow,bool,PatientWindowAnswer> funcAsk) {
			if(_isAsking) {
				return !canCancel || listWindows.Count==0;
			}
			_isAsking=true;
			try {
				//The windows without unsaved edits close only once every question was answered: a Cancel leaves everything as it was.
				List<IPatientWindow> listQuiet=new List<IPatientWindow>();
				bool isAllClosed=true;
				for(int i=0;i<listWindows.Count;i++) {
					IPatientWindow patientWindow=listWindows[i];
					if(patientWindow.IsClosed) {
						continue;
					}
					if(!patientWindow.HasUnsavedChanges) {
						listQuiet.Add(patientWindow);
						continue;
					}
					patientWindow.BringForward();
					PatientWindowAnswer answer=funcAsk(patientWindow,canCancel);
					if(answer==PatientWindowAnswer.Cancel) {
						if(canCancel) {
							return false;
						}
						isAllClosed=false;//No Cancel was offered: never lose the edits, keep the window.
						continue;
					}
					if(answer==PatientWindowAnswer.Yes) {
						if(!patientWindow.SaveAndClose()) {
							if(canCancel) {
								return false;
							}
							isAllClosed=false;
						}
						continue;
					}
					patientWindow.CloseWithoutSaving();
				}
				for(int i=0;i<listQuiet.Count;i++) {
					listQuiet[i].CloseWithoutSaving();
				}
				return isAllClosed || !canCancel;
			}
			finally {
				_isAsking=false;
				_listWindows.RemoveAll(x => x.IsClosed);
			}
		}

		///<summary>The question's text (4.5): "Save changes to Lab Case for Sampleton, Alex before switching patients?"; isLogOff: "before
		///closing?".</summary>
		public static string GetQuestion(IPatientWindow patientWindow,bool isLogOff,Func<string,string> funcTranslate) {
			return funcTranslate("Save changes to")+" "+patientWindow.WindowName+" "+funcTranslate("for")+" "+patientWindow.PatientName+" "
				+(isLogOff ? funcTranslate("before closing?") : funcTranslate("before switching patients?"));
		}
	}
}
