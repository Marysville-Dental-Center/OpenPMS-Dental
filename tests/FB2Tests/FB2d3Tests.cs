// FB-2d-3 (docs/specs/fb2d-windows-beside-the-program.md, sections 3, 5, 7 and 8): Edit Procedure, Edit Appointment and Payment beside the
// program. From the source: the module callers open them beside the program; making a procedure or an appointment, prepayments, income
// transfers and Transworld payments still block. On the scratch database (Fb2Db): Edit Appointment's save-time check of an appointment moved
// elsewhere, and each window opened beside the program (shown briefly, its own Load runs): its title names the patient, nothing is unsaved
// until the user edits, Yes saves and No closes. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class FB2d3WiringTests {
		private static string Read(params string[] arrayParts) {
			return File.ReadAllText(Fb2Db.FindRepoFile(Path.Combine(arrayParts)));
		}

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

		private static int Count(string source,string text) {
			int count=0;
			for(int index=source.IndexOf(text,StringComparison.Ordinal);index>=0;index=source.IndexOf(text,index+text.Length,StringComparison.Ordinal)) {
				count++;
			}
			return count;
		}

		[TestMethod]
		public void Account_ProcedureAndPayment_BesideTheProgram() {
			string source=Read("OpenPmsDental","Main Modules","ControlAccount.cs");
			string doubleClick=GetMethod(source,"private void gridAccount_CellDoubleClick(");
			StringAssert.Contains(doubleClick,"BesideProgramWindows.ShowProcEdit(");
			StringAssert.Contains(doubleClick,"ShowPaymentBeside(payment);");
			StringAssert.Contains(GetMethod(source,"private void GridTpSplits_CellDoubleClick("),"ShowPaymentBeside(payment);");
			string pay=GetMethod(source,"private void toolBarButPay_Click(");
			StringAssert.Contains(pay,"if(PatientWindowsOpen!=null && !isPrePay && !isIncomeTransfer && !isTsiPayment) {");
			StringAssert.Contains(pay,"formPayment.ShowDialog();","a prepayment, an income transfer and a Transworld payment still block");
			string serviceDate=Read("OpenPmsDental","Main Modules","ControlAccount.ServiceDateView.cs");
			StringAssert.Contains(serviceDate,"BesideProgramWindows.ShowProcEdit(");
			StringAssert.Contains(serviceDate,"ShowPaymentBeside(payment);");
			//A new procedure (sales tax, a repeat charge) uses the result: still blocking.
			StringAssert.Contains(Read("OpenPmsDental","Main Modules","ControlAccount.SalesTax.cs"),"formProcEdit.ShowDialog()");
		}

		[TestMethod]
		public void ChartTreatAppt_ProcedureAndAppointment_BesideTheProgram_NewOnesStillBlock() {
			string chart=Read("OpenPmsDental","Main Modules","ControlChart.cs");
			Assert.AreEqual(1,Count(chart,"BesideProgramWindows.ShowProcEdit("),"a procedure's row in Progress Notes");
			Assert.AreEqual(2,Count(chart,"BesideProgramWindows.ShowApptEdit("),"an appointment's row, a planned appointment");
			StringAssert.Contains(chart,"if(PatientWindowsOpen!=null && !Programs.UsingEcwTightOrFullMode()) {");
			Assert.IsTrue(Count(chart,"formProcEdit.ShowDialog()")>=4,"new procedures in the Chart still block");
			StringAssert.Contains(GetMethod(Read("OpenPmsDental","Main Modules","ControlTreat.cs"),"private void gridMain_CellDoubleClick("),
				"BesideProgramWindows.ShowProcEdit(");
			string appt=Read("OpenPmsDental","Main Modules","ControlAppt.cs");
			StringAssert.Contains(GetMethod(appt,"private void contrApptPanel_ApptDoubleClicked("),"BesideProgramWindows.ShowApptEdit(");
			Assert.AreEqual(1,Count(appt,"BesideProgramWindows.ShowApptEdit("),"making an appointment still blocks");
			StringAssert.Contains(Read("OpenPmsDental","Main Modules","FormOpenDentalPatientWindows.cs"),"controlAppt.PatientWindowsOpen=_patientWindows;");
		}

		[TestMethod]
		public void ApptEdit_SaveChecksThePlaceFirst() {
			string source=Read("OpenPmsDental","Forms","FormApptEdit.cs");
			string save=GetMethod(source,"private void butSave_Click(");
			Assert.IsTrue(save.IndexOf("BesideProgram_IsPlaceUnchangedElsewhere()",StringComparison.Ordinal)<save.IndexOf("UpdateListAndDB(",StringComparison.Ordinal));
			Assert.AreEqual(2,Count(source,"BesideProgram_KeepPlace();"),"at opening and after the window's own save");
		}
	}

	[TestClass]
	public class FB2d3WindowTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		[TestInitialize]
		public void Init() {
			Fb2Db.Begin();
		}

		[TestMethod]
		public void ApptEditCheck_RefusesOnlyAnAppointmentMovedSinceOpening() {
			Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Appt"+Suffix());
			Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(3).AddHours(9),opNum:1,provNum:1);
			ApptPlace apptPlaceKept=ApptPlace.Of(Appointments.GetOneApt(appointment.AptNum));
			Assert.IsNull(ApptEditCheck.GetRefusal(appointment.AptNum,apptPlaceKept,x => x),"unchanged");
			Assert.IsNull(ApptEditCheck.GetRefusal(appointment.AptNum,null,x => x),"no place kept (a new appointment)");
			Fb2Db.Execute("UPDATE appointment SET Note='a note' WHERE AptNum="+appointment.AptNum);
			Assert.IsNull(ApptEditCheck.GetRefusal(appointment.AptNum,apptPlaceKept,x => x),"another field: not a move");
			Fb2Db.Execute("UPDATE appointment SET AptDateTime=AptDateTime+INTERVAL 30 MINUTE WHERE AptNum="+appointment.AptNum);
			Assert.AreEqual(ApptEditCheck.TEXT_CHANGED,ApptEditCheck.GetRefusal(appointment.AptNum,apptPlaceKept,x => x),"dragged to another time");
			apptPlaceKept=ApptPlace.Of(Appointments.GetOneApt(appointment.AptNum));
			Fb2Db.Execute("UPDATE appointment SET Op=Op+1 WHERE AptNum="+appointment.AptNum);
			Assert.IsNotNull(ApptEditCheck.GetRefusal(appointment.AptNum,apptPlaceKept,x => x),"another operatory");
			apptPlaceKept=ApptPlace.Of(Appointments.GetOneApt(appointment.AptNum));
			Fb2Db.Execute("UPDATE appointment SET AptStatus="+(int)ApptStatus.Broken+" WHERE AptNum="+appointment.AptNum);
			Assert.IsNotNull(ApptEditCheck.GetRefusal(appointment.AptNum,apptPlaceKept,x => x),"broken");
			Fb2Db.Execute("DELETE FROM appointment WHERE AptNum="+appointment.AptNum);
			Assert.IsNull(ApptEditCheck.GetRefusal(appointment.AptNum,apptPlaceKept,x => x),"deleted: the window's own checks say so");
		}

		[TestMethod]
		[Timeout(180000)]
		public void ProcEdit_BesideTheProgram_EditAsks_YesSaves() {
			Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Proc"+Suffix());
			Procedure procedure=ProcedureT.CreateProcedure(patient,"D0120",ProcStat.TP,"",62);
			RunWindow(patient,patientWindows => {
				List<bool> listClosedSaved=new List<bool>();
				BesideProgramWindows.ShowProcEdit(patientWindows,null,Procedures.GetOneProc(procedure.ProcNum,true),patient,
					Patients.GetFamily(patient.PatNum),null,isSaved => listClosedSaved.Add(isSaved));
				BesideProgramWindows.ShowProcEdit(patientWindows,null,Procedures.GetOneProc(procedure.ProcNum,true),patient,
					Patients.GetFamily(patient.PatNum),null,isSaved => listClosedSaved.Add(isSaved));
				Settle();
				IPatientWindow patientWindow=patientWindows.GetOpen().Single();
				Assert.AreEqual(BesideProgramWindows.KIND_PROCEDURE,patientWindow.WindowKind);
				Form form=GetForm(patientWindow);
				StringAssert.EndsWith(form.Text," - "+patient.GetNameLF());
				Assert.IsFalse(patientWindow.HasUnsavedChanges,"nothing typed yet");
				FindControl(form,"textNotes").Text="Sample note.";
				Assert.IsTrue(patientWindow.HasUnsavedChanges,"typed");
				Assert.IsTrue(patientWindow.SaveAndClose(),"Yes saves");
				Settle();
				Assert.IsTrue(patientWindow.IsClosed);
				StringAssert.Contains(Procedures.GetOneProc(procedure.ProcNum,true).Note,"Sample note.");
				CollectionAssert.AreEqual(new List<bool> { true },listClosedSaved);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ApptEdit_BesideTheProgram_NothingUnsaved_NoCloses() {
			Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Appt"+Suffix());
			Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(3).AddHours(9),opNum:1,provNum:1);
			//The scratch database requires a procedure on a scheduled appointment (closing says so otherwise).
			Procedure procedure=ProcedureT.CreateProcedure(patient,"D0120",ProcStat.TP,"",62);
			Fb2Db.Execute("UPDATE procedurelog SET AptNum="+appointment.AptNum+" WHERE ProcNum="+procedure.ProcNum);
			RunWindow(patient,patientWindows => {
				List<bool> listClosedSaved=new List<bool>();
				BesideProgramWindows.ShowApptEdit(patientWindows,null,appointment.AptNum,isSaved => listClosedSaved.Add(isSaved));
				Settle();
				IPatientWindow patientWindow=patientWindows.GetOpen().Single();
				Assert.AreEqual(BesideProgramWindows.KIND_APPOINTMENT,patientWindow.WindowKind);
				Assert.AreEqual(appointment.AptNum,patientWindow.RecordNum);
				Form form=GetForm(patientWindow);
				StringAssert.Contains(form.Text,patient.FName,"its own title names the patient");
				Assert.IsFalse(form.Text.EndsWith(" - "+patient.GetNameLF()),"not named twice");
				Assert.IsFalse(form.Modal);
				Assert.IsFalse(patientWindow.HasUnsavedChanges,"nothing typed yet");
				Assert.IsNotNull(typeof(FormApptEdit).GetField("ActionReopen",FLAGS)!.GetValue(form),"offers to open it again after a refused save");
				patientWindow.CloseWithoutSaving();
				Settle();
				Assert.IsTrue(patientWindow.IsClosed);
				CollectionAssert.AreEqual(new List<bool> { false },listClosedSaved);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void Payment_BesideTheProgram_NothingUnsaved_NoCloses() {
			Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Pay"+Suffix());
			Payment payment=PaymentT.MakePayment(patient.PatNum,25);
			RunWindow(patient,patientWindows => {
				List<bool> listClosedSaved=new List<bool>();
				BesideProgramWindows.ShowPayment(patientWindows,null,patient,Patients.GetFamily(patient.PatNum),Payments.GetPayment(payment.PayNum),
					isNew:false,isSaved => listClosedSaved.Add(isSaved));
				Settle();
				IPatientWindow patientWindow=patientWindows.GetOpen().Single();
				Assert.AreEqual(BesideProgramWindows.KIND_PAYMENT,patientWindow.WindowKind);
				Form form=GetForm(patientWindow);
				StringAssert.EndsWith(form.Text," - "+patient.GetNameLF());
				Assert.IsFalse(patientWindow.HasUnsavedChanges,"nothing typed yet");
				patientWindow.CloseWithoutSaving();
				Settle();
				Assert.IsTrue(patientWindow.IsClosed);
				Assert.IsNotNull(Payments.GetPayment(payment.PayNum),"an existing payment stays");
				CollectionAssert.AreEqual(new List<bool> { false },listClosedSaved);
			});
		}

		#region Helpers
		private static void RunWindow(Patient patient,Action<PatientWindows> action) {
			StaRunner.Run(() => {
				Fb2Db.Connect();
				Fb2Db.LogInWith(Enum.GetValues(typeof(EnumPermType)).Cast<EnumPermType>().Where(x => !GroupPermissions.IsReserved(x)).ToArray());
				bool isUnitTestBefore=ODBuild.IsUnitTest;
				ODBuild.IsUnitTest=true;
				FormOpenDental.PatNumCur=patient.PatNum;
				PatientWindows patientWindows=new PatientWindows();
				try {
					action(patientWindows);
				}
				finally {
					patientWindows.CloseAllWithoutSaving();
					FormOpenDental.PatNumCur=0;
					ODBuild.IsUnitTest=isUnitTestBefore;
				}
			});
		}

		private static string Suffix() {
			return Guid.NewGuid().ToString("N").Substring(0,5);
		}

		private static void Settle() {
			for(int i=0;i<10;i++) {
				Application.DoEvents();
				Application.RaiseIdle(EventArgs.Empty);//the program's message loop raises it when idle; a test has no loop
			}
		}

		private static Form GetForm(IPatientWindow patientWindow) {
			return (Form)typeof(PatientWindowOfForm).GetField("_form",FLAGS)!.GetValue(patientWindow)!;
		}

		private static Control FindControl(Control control,string name) {
			Control? controlFound=control.Controls.Find(name,true).FirstOrDefault();
			Assert.IsNotNull(controlFound,name);
			return controlFound!;
		}
		#endregion Helpers
	}
}
