// FB-2d-1 (docs/specs/fb2d-windows-beside-the-program.md, sections 4 and 7): PatientWindows' rules with stand-in windows, no window or
// database: one window per record; a patient change closes the other patient's windows, asking about unsaved edits (Yes saves, No discards,
// Cancel stops the switch, a refused save stops it); after a change made elsewhere there is no Cancel and nothing unsaved is lost; log off.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;

namespace FB2Tests {
	[TestClass]
	public class PatientWindowsTests {
		private sealed class StandInWindow:IPatientWindow {
			public long PatNum { get; set; }
			public string WindowKind { get; set; }="Lab Case";
			public long RecordNum { get; set; }
			public string WindowName => "the lab case";
			public string PatientName => "Sampleton, Alex";
			public bool HasUnsavedChanges { get; set; }
			public bool IsClosed { get; private set; }
			public bool IsSaveRefused;
			public bool IsSaved;
			public int CountBroughtForward;

			public bool SaveAndClose() {
				if(IsSaveRefused) {
					return false;
				}
				IsSaved=true;
				IsClosed=true;
				return true;
			}

			public void CloseWithoutSaving() {
				IsClosed=true;
			}

			public void BringForward() {
				CountBroughtForward++;
			}
		}

		private static PatientWindowAnswer Always(PatientWindowAnswer answer,List<IPatientWindow> listAsked,IPatientWindow patientWindow) {
			listAsked.Add(patientWindow);
			return answer;
		}

		[TestMethod]
		public void OneWindowPerRecord_SecondOpenBringsTheFirstForward() {
			PatientWindows patientWindows=new PatientWindows();
			StandInWindow windowFirst=new StandInWindow { PatNum=1,RecordNum=10 };
			Assert.IsTrue(patientWindows.Add(windowFirst));
			Assert.IsFalse(patientWindows.Add(new StandInWindow { PatNum=1,RecordNum=10 }),"the same record twice");
			Assert.IsTrue(patientWindows.Add(new StandInWindow { PatNum=1,RecordNum=11 }),"another record of the same patient");
			Assert.IsTrue(patientWindows.Add(new StandInWindow { PatNum=1,RecordNum=10,WindowKind="Perio Chart" }),"another kind");
			Assert.IsTrue(patientWindows.TryBringForward("Lab Case",10));
			Assert.AreEqual(1,windowFirst.CountBroughtForward);
			Assert.IsFalse(patientWindows.TryBringForward("Lab Case",99));
		}

		[TestMethod]
		public void PatientChange_ClosesOnlyTheOtherPatientsWindows_AsksOnlyAboutUnsaved() {
			PatientWindows patientWindows=new PatientWindows();
			StandInWindow windowOtherSaved=new StandInWindow { PatNum=1,RecordNum=10 };
			StandInWindow windowOtherUnsaved=new StandInWindow { PatNum=1,RecordNum=11,HasUnsavedChanges=true };
			StandInWindow windowNewPatient=new StandInWindow { PatNum=2,RecordNum=12,HasUnsavedChanges=true };
			patientWindows.Add(windowOtherSaved);
			patientWindows.Add(windowOtherUnsaved);
			patientWindows.Add(windowNewPatient);
			List<IPatientWindow> listAsked=new List<IPatientWindow>();
			Assert.IsTrue(patientWindows.TryLeavePatient(2,true,(w,c) => Always(PatientWindowAnswer.Yes,listAsked,w)));
			CollectionAssert.AreEqual(new List<IPatientWindow> { windowOtherUnsaved },listAsked);
			Assert.IsTrue(windowOtherSaved.IsClosed);
			Assert.IsTrue(windowOtherUnsaved.IsSaved);
			Assert.IsFalse(windowNewPatient.IsClosed,"the new patient's own window stays");
			Assert.AreEqual(1,patientWindows.GetOpen().Count);
		}

		[TestMethod]
		public void PatientChange_No_ClosesWithoutSaving() {
			PatientWindows patientWindows=new PatientWindows();
			StandInWindow window=new StandInWindow { PatNum=1,RecordNum=10,HasUnsavedChanges=true };
			patientWindows.Add(window);
			Assert.IsTrue(patientWindows.TryLeavePatient(2,true,(w,c) => PatientWindowAnswer.No));
			Assert.IsTrue(window.IsClosed);
			Assert.IsFalse(window.IsSaved);
		}

		[TestMethod]
		public void PatientChange_Cancel_KeepsEveryWindowAndStopsTheSwitch() {
			PatientWindows patientWindows=new PatientWindows();
			StandInWindow windowQuiet=new StandInWindow { PatNum=1,RecordNum=10 };
			StandInWindow windowUnsaved=new StandInWindow { PatNum=1,RecordNum=11,HasUnsavedChanges=true };
			patientWindows.Add(windowQuiet);
			patientWindows.Add(windowUnsaved);
			Assert.IsFalse(patientWindows.TryLeavePatient(2,true,(w,c) => PatientWindowAnswer.Cancel));
			Assert.IsFalse(windowQuiet.IsClosed,"nothing closes when the switch is cancelled");
			Assert.IsFalse(windowUnsaved.IsClosed);
		}

		[TestMethod]
		public void PatientChange_RefusedSave_StopsTheSwitch() {
			PatientWindows patientWindows=new PatientWindows();
			StandInWindow window=new StandInWindow { PatNum=1,RecordNum=10,HasUnsavedChanges=true,IsSaveRefused=true };
			patientWindows.Add(window);
			Assert.IsFalse(patientWindows.TryLeavePatient(2,true,(w,c) => PatientWindowAnswer.Yes));
			Assert.IsFalse(window.IsClosed);
		}

		[TestMethod]
		public void PatientChangedElsewhere_NoCancel_NothingUnsavedLost() {
			PatientWindows patientWindows=new PatientWindows();
			StandInWindow windowRefused=new StandInWindow { PatNum=1,RecordNum=10,HasUnsavedChanges=true,IsSaveRefused=true };
			StandInWindow windowCancelled=new StandInWindow { PatNum=1,RecordNum=11,HasUnsavedChanges=true };
			patientWindows.Add(windowRefused);
			patientWindows.Add(windowCancelled);
			bool isCancelOffered=true;
			Assert.IsTrue(patientWindows.TryLeavePatient(2,false,(w,c) => {
				isCancelOffered=c;
				return w==windowRefused ? PatientWindowAnswer.Yes : PatientWindowAnswer.Cancel;
			}));
			Assert.IsFalse(isCancelOffered,"no Cancel when the patient already changed");
			Assert.IsFalse(windowRefused.IsClosed,"a refused save keeps the window");
			Assert.IsFalse(windowCancelled.IsClosed,"never closed without its edits being saved or discarded by the user");
		}

		[TestMethod]
		public void LogOff_ClosesEveryWindow_CancelStops() {
			PatientWindows patientWindows=new PatientWindows();
			StandInWindow windowA=new StandInWindow { PatNum=1,RecordNum=10 };
			StandInWindow windowB=new StandInWindow { PatNum=2,RecordNum=11,HasUnsavedChanges=true };
			patientWindows.Add(windowA);
			patientWindows.Add(windowB);
			Assert.IsFalse(patientWindows.TryCloseAll(true,(w,c) => PatientWindowAnswer.Cancel));
			Assert.IsFalse(windowA.IsClosed);
			Assert.IsTrue(patientWindows.TryCloseAll(true,(w,c) => PatientWindowAnswer.Yes));
			Assert.IsTrue(windowA.IsClosed);
			Assert.IsTrue(windowB.IsSaved);
			Assert.AreEqual(0,patientWindows.GetOpen().Count);
		}

		[TestMethod]
		public void Question_NamesTheWindowAndThePatient() {
			StandInWindow window=new StandInWindow { PatNum=1,RecordNum=10 };
			Assert.AreEqual("Save changes to the lab case for Sampleton, Alex before switching patients?",
				PatientWindows.GetQuestion(window,false,x => x));
			Assert.AreEqual("Save changes to the lab case for Sampleton, Alex before closing?",PatientWindows.GetQuestion(window,true,x => x));
		}
	}
}
