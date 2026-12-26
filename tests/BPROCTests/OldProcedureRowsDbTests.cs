// Edit Procedure on rows of earlier versions, found by the trial of the areas (docs/port-notes/API-TRIAL.md): a procedure of the clinic -1, and tooth ranges that are no plain
// list of teeth. Synthetic data only (made-up Z codes and names).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class OldProcedureRowsDbTests {
		private const string CODE_RANGE="Z7931";

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		[TestCleanup]
		public void TestCleanup() {
			PrefT.RevertPrefChanges();
			Clinics.RefreshCache();
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
		}

		///<summary>Edit Procedure as it opens, never seen. Returns the messages shown.</summary>
		private static List<string> EditProcedure(Procedure procedure,Action<FormProcEdit> action) {
			return WindowRig.Run(() => {
				using FormProcEdit formProcEdit=new FormProcEdit(Procedures.GetOneProc(procedure.ProcNum,true),Patients.GetPat(procedure.PatNum),Patients.GetFamily(procedure.PatNum));
				Assert.AreNotEqual(IntPtr.Zero,formProcEdit.Handle);
				WindowRig.Call(formProcEdit,"FormProcInfo_Load");
				action(formProcEdit);
			});
		}

		private static void Save(FormProcEdit formProcEdit) {
			WindowRig.Get<Control>(formProcEdit,"textProcFee").Text="77.70";
			WindowRig.Call(formProcEdit,"SaveAndClose");
			Assert.AreEqual(DialogResult.OK,formProcEdit.DialogResult);
		}

		///<summary>A row that takes the place of a deleted one in the file came first, whatever its number.</summary>
		[TestMethod]
		public void GetProcsForSingle_AreAsEntered() {
			Patient patient=PatientT.CreatePatient(suffix:"Order",lName:"Sample",fName:"Jane");
			ProcedureT.CreateProcedure(patient,"Z7932",ProcStat.TP,"",50);//makes the code first, so it has the lower number
			Procedure procedureDeleted=ProcedureT.CreateProcedure(patient,"Z7932",ProcStat.TP,"",50,aptNum:7331);
			Procedure procedureFirst=ProcedureT.CreateProcedure(patient,"Z7934",ProcStat.TP,"",50,aptNum:7331);
			DataCore.NonQ("DELETE FROM procedurelog WHERE ProcNum="+POut.Long(procedureDeleted.ProcNum));
			Procedure procedureSecond=ProcedureT.CreateProcedure(patient,"Z7932",ProcStat.TP,"",50,aptNum:7331);
			CollectionAssert.AreEqual(new[] { procedureFirst.ProcNum,procedureSecond.ProcNum },Procedures.GetProcsForSingle(7331,false).Select(x => x.ProcNum).ToArray());
		}

		#region The clinic -1
		private static Procedure NewProcedureOfNoClinic(out Clinic clinic) {
			PrefT.UpdateBool(PrefName.EasyNoClinics,false);
			clinic=ClinicT.CreateClinic("Example Clinic");
			Clinics.RefreshCache();
			Patient patient=PatientT.CreatePatient(suffix:"NoClinic",lName:"Sample",fName:"Jane");
			return ProcedureT.CreateProcedure(patient,"Z7930",ProcStat.TP,"",50,provNum:PrefC.GetLong(PrefName.PracticeDefaultProv),clinicNum:-1);
		}

		///<summary>It did not open. It shows no clinic, and a save of something else leaves the stored value.</summary>
		[TestMethod]
		public void ClinicMinusOne_Opens_ShowsNoClinic_AndIsKept() {
			Procedure procedure=NewProcedureOfNoClinic(out Clinic _);
			EditProcedure(procedure,formProcEdit => {
				Assert.IsTrue(WindowRig.Get<OpenPmsDental.UI.ComboBoxClinicPicker>(formProcEdit,"comboClinic").IsNothingSelected);
				Save(formProcEdit);
			});
			Procedure procedureDb=Procedures.GetOneProc(procedure.ProcNum,false);
			Assert.AreEqual(-1,procedureDb.ClinicNum);
			Assert.AreEqual(77.7,procedureDb.ProcFee);
		}

		[TestMethod]
		public void ClinicMinusOne_AChosenClinicIsSaved() {
			Procedure procedure=NewProcedureOfNoClinic(out Clinic clinic);
			EditProcedure(procedure,formProcEdit => {
				WindowRig.Get<OpenPmsDental.UI.ComboBoxClinicPicker>(formProcEdit,"comboClinic").ClinicNumSelected=clinic.ClinicNum;
				Save(formProcEdit);
			});
			Assert.AreEqual(clinic.ClinicNum,Procedures.GetOneProc(procedure.ProcNum,false).ClinicNum);
		}
		#endregion The clinic -1

		#region Tooth ranges
		private static Procedure NewProcedureOfRange(string toothRange) {
			ProcedureCodeT.CreateProcCode(CODE_RANGE,treatmentArea:TreatmentArea.ToothRange);
			Patient patient=PatientT.CreatePatient(suffix:"Range",lName:"Sample",fName:"Jane");
			return ProcedureT.CreateProcedure(patient,CODE_RANGE,ProcStat.TP,"",50,provNum:PrefC.GetLong(PrefName.PracticeDefaultProv),toothRange:toothRange);
		}

		private static string GetSelected(FormProcEdit formProcEdit) {
			return string.Join(",",new[] { "listBoxTeeth","listBoxTeeth2" }.SelectMany(x => WindowRig.Get<ListBox>(formProcEdit,x).SelectedItems.Cast<object>()));
		}

		///<summary>"1-4" and "33" broke the window. A save that leaves the teeth alone leaves the stored text, also one that names no tooth at all.</summary>
		[TestMethod]
		public void OldToothRange_Opens_ShowsItsTeeth_AndIsKeptWhileNobodyChangesThem() {
			foreach((string stored,string selected) in new[] { ("1-4","1,2,3,4"),("1,2,x,33","1,2"),("33",""),("332","3,32"),("112","") }) {
				Procedure procedure=NewProcedureOfRange(stored);
				List<string> listMessages=EditProcedure(procedure,formProcEdit => {
					Assert.AreEqual(selected,GetSelected(formProcEdit),stored);
					Save(formProcEdit);
				});
				Assert.AreEqual("",string.Join("|",listMessages),stored);
				Procedure procedureDb=Procedures.GetOneProc(procedure.ProcNum,false);
				Assert.AreEqual(stored,procedureDb.ToothRange);
				Assert.AreEqual(77.7,procedureDb.ProcFee,stored);
			}
		}

		///<summary>The Audit Trail's line names each tooth, as the API does; what names no tooth or has two readings is named as it is stored.</summary>
		[TestMethod]
		public void OldToothRange_IsNamedToothByToothInTheAuditTrail() {
			foreach((string? stored,string logged) in new[] { ((string?)null,""),(" ",""),(",",""),("2,3,14","2,3,14"),("1-4","1,2,3,4"),("20-18","18,19,20"),("A-C","A,B,C"),("332","3,32"),
				("1-4,2","1,2,3,4"),("1,2,x,33","1,2,x,33"),("112","112"),("A-5","A-5") })
			{
				Assert.AreEqual(logged,Procedures.GetTeethForLog(new Procedure { ToothRange=stored }),stored);
			}
		}

		[TestMethod]
		public void OldToothRange_IsWrittenAsTheTeethChosen_OnceSomebodyChangesThem() {
			Procedure procedure=NewProcedureOfRange("1,2,x,33");
			EditProcedure(procedure,formProcEdit => {
				WindowRig.Get<ListBox>(formProcEdit,"listBoxTeeth").SetSelected(4,true);
				Save(formProcEdit);
			});
			Assert.AreEqual("1,2,5",Procedures.GetOneProc(procedure.ProcNum,false).ToothRange);
			procedure=NewProcedureOfRange("33");
			EditProcedure(procedure,formProcEdit => {
				WindowRig.Get<ListBox>(formProcEdit,"listBoxTeeth2").SetSelected(0,true);
				Save(formProcEdit);
			});
			Assert.AreEqual("32",Procedures.GetOneProc(procedure.ProcNum,false).ToothRange);
		}

		///<summary>As before: a plain list is written in the order of the boxes.</summary>
		[TestMethod]
		public void PlainToothRange_IsAsBefore() {
			Procedure procedure=NewProcedureOfRange("18,3,C");
			EditProcedure(procedure,formProcEdit => {
				Assert.AreEqual("3,C,18",GetSelected(formProcEdit));
				Save(formProcEdit);
			});
			Assert.AreEqual("3,C,18",Procedures.GetOneProc(procedure.ProcNum,false).ToothRange);
		}
		#endregion Tooth ranges

		#region No procedure code
		///<summary>Nothing says whether it needs a tooth, surfaces or a range, so a save of something else leaves all three. They were emptied.</summary>
		[TestMethod]
		public void WithoutACode_ToothSurfacesAndRangeAreKept() {
			foreach(long codeNum in new[] { 0L,987654321L }) {//no code, and one that is gone
				Patient patient=PatientT.CreatePatient(suffix:"NoCode",lName:"Sample",fName:"Jane");
				Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7932",ProcStat.TP,"14",50,provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
				DataCore.NonQ("UPDATE procedurelog SET CodeNum="+POut.Long(codeNum)+",ToothNum='14',Surf='MO',ToothRange='1,2' WHERE ProcNum="+POut.Long(procedure.ProcNum));
				EditProcedure(procedure,Save);
				Procedure procedureDb=Procedures.GetOneProc(procedure.ProcNum,false);
				Assert.AreEqual("14/MO/1,2",procedureDb.ToothNum+"/"+procedureDb.Surf+"/"+procedureDb.ToothRange,"CodeNum "+codeNum);
				Assert.AreEqual(77.7,procedureDb.ProcFee);
			}
		}
		#endregion No procedure code

		#region The Billing List's signal
		///<summary>Cancel saves nothing, so other computers have nothing to read again. A save still tells them.</summary>
		[TestMethod]
		public void Cancel_DoesNotSignalTheBillingList() {
			Patient patient=PatientT.CreatePatient(suffix:"Cancel",lName:"Sample",fName:"Jane");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7933",ProcStat.TP,"",50,provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			long CountSignals() {
				return PIn.Long(DataCore.GetScalar("SELECT COUNT(*) FROM signalod WHERE IType="+POut.Int((int)InvalidType.BillingList)));
			}
			long countBefore=CountSignals();
			EditProcedure(procedure,formProcEdit => formProcEdit.Close());
			Assert.AreEqual(countBefore,CountSignals());
			EditProcedure(procedure,Save);
			Assert.AreEqual(countBefore+1,CountSignals());
		}
		#endregion The Billing List's signal
	}
}
