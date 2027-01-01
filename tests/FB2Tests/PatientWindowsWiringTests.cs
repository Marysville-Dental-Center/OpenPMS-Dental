// FB-2d-1 (docs/specs/fb2d-windows-beside-the-program.md, sections 5 and 7): the callers, read from the source. The module callers open
// Perio Chart and Lab Case beside the program through PatientWindows; callers inside another blocking window, or that wait for the result,
// still block; the main window asks before it changes patient and before a log off or close.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FB2Tests {
	[TestClass]
	public class PatientWindowsWiringTests {
		private static string ReadSource(params string[] arrayParts) {
			DirectoryInfo? directoryInfo=new DirectoryInfo(AppContext.BaseDirectory);
			while(directoryInfo!=null && !File.Exists(Path.Combine(directoryInfo.FullName,"OpenDental.Local.slnf"))) {
				directoryInfo=directoryInfo.Parent;
			}
			Assert.IsNotNull(directoryInfo,"the repository root (OpenDental.Local.slnf) above the test's folder");
			return File.ReadAllText(Path.Combine(directoryInfo!.FullName,Path.Combine(arrayParts)));
		}

		///<summary>The body of the method that starts with signature, up to the next method at the same indent.</summary>
		private static string GetMethod(string source,string signature) {
			int start=source.IndexOf(signature,StringComparison.Ordinal);
			Assert.IsTrue(start>=0,signature);
			int end=source.IndexOf("\n\t\tprivate ",start+signature.Length,StringComparison.Ordinal);
			int endPublic=source.IndexOf("\n\t\tpublic ",start+signature.Length,StringComparison.Ordinal);
			if(end<0 || (endPublic>=0 && endPublic<end)) {
				end=endPublic;
			}
			return end<0 ? source.Substring(start) : source.Substring(start,end-start);
		}

		[TestMethod]
		public void Chart_PerioAndLabCase_BesideTheProgram() {
			string source=ReadSource("OpenPmsDental","Main Modules","ControlChart.cs");
			StringAssert.Contains(GetMethod(source,"private void Tool_Perio_Click()"),"BesideProgramWindows.ShowPerio(");
			StringAssert.Contains(GetMethod(source,"private void Tool_LabCase_Click()"),"BesideProgramWindows.ShowLabCase(");
			StringAssert.Contains(source,"case ProgNotesRowType.LabCase:");
			Assert.AreEqual(9,CountOf(source,"BesideProgramWindows.Show"),"Perio, a new lab case, a lab case's row; FB-2d-2: Edit Patient, two commlogs; FB-2d-3: a procedure's row, two appointments");
		}

		[TestMethod]
		public void TreatmentPlan_NewLabCase_BesideTheProgram() {
			string source=ReadSource("OpenPmsDental","Main Modules","ControlTreat.cs");
			Assert.AreEqual(1,CountOf(source,"BesideProgramWindows.ShowLabCase("));
		}

		[TestMethod]
		public void LabCaseLists_StillBlock() {
			//The Lab Cases list and Lab Case Select are blocking windows themselves, and Lab Case Select uses the result.
			StringAssert.Contains(ReadSource("OpenPmsDental","Forms","FormLabCases.cs"),"formLabCaseEdit.ShowDialog()");
			StringAssert.Contains(ReadSource("OpenPmsDental","Forms","FormLabCaseSelect.cs"),"formLabCaseEdit.ShowDialog()");
		}

		[TestMethod]
		public void MainWindow_AsksBeforePatientChangeAndLogOff() {
			string source=ReadSource("OpenPmsDental","Main Modules","FormOpenDental.cs");
			StringAssert.Contains(GetMethod(source,"private bool TrySetPatient(long patNum)"),"PatientWindows_TryLeave(patNum)");
			StringAssert.Contains(GetMethod(source,"private void menuPatient_Click("),"PatientWindows_TryLeave(patNumNew)");
			StringAssert.Contains(GetMethod(source,"public bool CloseOpenForms("),"PatientWindows_TryCloseAll()");
			StringAssert.Contains(source,"PatientWindows_Start();");
			foreach(string method in new[] { "private bool TrySetPatient(long patNum)","private void Contr_PatientSelected(","private void RefreshCurrentModule(bool" }) {//READS-HELD: nobody, and not one under the title of the other
				StringAssert.Contains(GetMethod(source,method),"PatientChoice.Show(");
			}
			foreach(string method in new[] { "private void menuPatient_Click(","private void GotoModule_ModuleSelected(ModuleEventArgs e)","private void TaskGoTo(" }) {
				StringAssert.Contains(GetMethod(source,method),"ChoosePatNum(");
				Assert.IsFalse(GetMethod(source,method).Contains("PatNumCur=",StringComparison.Ordinal),method);
			}
		}

		private static int CountOf(string source,string text) {
			int count=0;
			int index=source.IndexOf(text,StringComparison.Ordinal);
			while(index>=0) {
				count++;
				index=source.IndexOf(text,index+text.Length,StringComparison.Ordinal);
			}
			return count;
		}
	}
}
