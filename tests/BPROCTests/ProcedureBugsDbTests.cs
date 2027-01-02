// The procedures' bugs of docs/specs/api-procedures.md, section 9, against a scratch database (BUGS-PROCS): the first visit date, the fee question
// that wrote, multi-visit claims, deletes, planned appointments, orthodontic cases, screenings, HL7 tooth ranges and maintenance. Synthetic data
// only (made-up Z codes and names).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.HL7;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class ProcedureBugsDbTests {
		///<summary>The Chart's side of a status change, which asks and shows nothing here.</summary>
		private class QuietUi : IProcStatusChangeUi {
			public void Show(string text) { }
			public bool AskYesNo(string text) => true;
			public void Changing(Procedure procedureNew,Procedure procedureOld) { }
			public void Completed(List<string> listProcCodes,long patNum) { }
		}

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		[TestCleanup]
		public void TestCleanup() {
			PrefT.RevertPrefChanges();
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
		}

		private static Patient NewPatient(string suffix) {
			return PatientT.CreatePatient(suffix:suffix,lName:"Sample",fName:"Jane");
		}

		private static void SetComplete(Patient patient,DateTime dateEntered,params Procedure[] arrayProcedures) {
			ChangeStatus(patient,dateEntered,ProcStat.C,arrayProcedures);
		}

		private static void ChangeStatus(Patient patient,DateTime dateEntered,ProcStat procStat,params Procedure[] arrayProcedures) {
			PatientData patientData=new PatientData();
			patientData.PatNum=patient.PatNum;
			patientData.FillIfNeeded(EnumPdTable.Patient,EnumPdTable.InsPlan,EnumPdTable.InsSub,EnumPdTable.PatPlan,EnumPdTable.Benefit,EnumPdTable.ClaimProcHist);
			ProcStatusChange.Change(patientData,arrayProcedures.Select(x => x.ProcNum).ToList(),procStat,dateEntered,new QuietUi());
		}

		private static DateTime GetDateFirstVisit(Patient patient) => Patients.GetPat(patient.PatNum).DateFirstVisit;

		private static List<SecurityLog> GetLogs(long patNum) {
			return OpenPmsDentalBusiness.Crud.SecurityLogCrud.SelectMany("SELECT * FROM securitylog WHERE PatNum="+POut.Long(patNum));
		}

		#region First visit date and deleted appointments
		///<summary>Procedures 1: Set Complete in the Chart, by the date the procedure is completed on (it was planned long before).</summary>
		[TestMethod]
		public void SetCompleteInChart_SetsTheFirstVisitDate_NotForABrokenAppointment() {
			Patient patient=NewPatient("First");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7301",ProcStat.TP,"",50,procDate:DateTime.Today.AddDays(-40));
			SetComplete(patient,DateTime.Today.AddDays(-1),procedure);
			Assert.AreEqual(DateTime.Today.AddDays(-1),GetDateFirstVisit(patient));
			Patient patientBroken=NewPatient("Broken");
			Procedure procedureBroken=ProcedureT.CreateProcedure(patientBroken,"D9986",ProcStat.TP,"",0);
			SetComplete(patientBroken,DateTime.Today,procedureBroken);
			Assert.AreEqual(DateTime.MinValue,GetDateFirstVisit(patientBroken));
		}

		///<summary>Procedures 5.</summary>
		[TestMethod]
		public void SetCompleteInChart_AppointmentDeletedMeanwhile_IsLikeNone() {
			Patient patient=NewPatient("NoApt");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7301",ProcStat.TP,"",50,aptNum:987654321);
			SetComplete(patient,DateTime.Today,procedure);
			Procedure procedureDb=Procedures.GetOneProc(procedure.ProcNum,false);
			Assert.AreEqual(ProcStat.C,procedureDb.ProcStatus);
			Assert.AreEqual(DateTime.Today,procedureDb.ProcDate.Date);
			Assert.AreEqual(0,procedureDb.AptNum);
		}

		///<summary>Procedures 43: a completed procedure of an appointment goes back to planned, with its date as it was.</summary>
		[TestMethod]
		public void StatusChangeInChart_OfACompletedOne_NamesNoDateThatIsTheSame() {
			Patient patient=NewPatient("SameDate");
			Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(-2).AddHours(10),0,patient.PriProv);
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7301",ProcStat.C,"",50,procDate:DateTime.Today.AddDays(-2),aptNum:appointment.AptNum);
			ChangeStatus(patient,DateTime.Today,ProcStat.TP,procedure);
			Procedure procedureDb=Procedures.GetOneProc(procedure.ProcNum,false);
			Assert.AreEqual(ProcStat.TP,procedureDb.ProcStatus);
			Assert.AreEqual(DateTime.Today.AddDays(-2),procedureDb.ProcDate);
			SecurityLog securityLog=GetLogs(patient.PatNum).Single(x => x.PermType==EnumPermType.ProcCompleteEdit);
			Assert.IsFalse(securityLog.LogText.Contains("ProcDate changed"),securityLog.LogText);
		}
		#endregion

		#region Edit Procedure
		private static List<string> EditProcedure(Patient patient,Procedure procedure,Action<OpenPmsDental.FormProcEdit> action) {
			return WindowRig.Run(() => {
				using OpenPmsDental.FormProcEdit formProcEdit=new OpenPmsDental.FormProcEdit(Procedures.GetOneProc(procedure.ProcNum,true),
					Patients.GetPat(patient.PatNum),Patients.GetFamily(patient.PatNum));
				Assert.AreNotEqual(IntPtr.Zero,formProcEdit.Handle);
				WindowRig.Call(formProcEdit,"FormProcInfo_Load");
				action(formProcEdit);
			});
		}

		private static void PickComplete(OpenPmsDental.FormProcEdit formProcEdit) {
			dynamic comboProcStatus=WindowRig.Get<object>(formProcEdit,"comboProcStatus");
			comboProcStatus.SetSelectedEnum(ProcStat.C);
			WindowRig.Call(formProcEdit,"comboProcStatus_SelectionChangeCommitted");
		}

		///<summary>PARITY (docs/port-notes/MA-ROUTE-PROC.md, 9): Do Not Bill to Ins is saved as it is clicked, and Cancel puts it back: the procedure's mark, its estimate and what
		///insurance is to pay.</summary>
		[TestMethod]
		public void EditProcedure_DoNotBillToIns_ThenCancel_IsAsItWas() {
			Patient patient=NewPatient("NoBill");
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Example Carrier");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7309",ProcStat.TP,"",100,provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			BenefitT.CreatePercentForProc(insuranceInfo.PriInsPlan.PlanNum,procedure.CodeNum,80);
			ProcedureT.ComputeEstimates(patient,insuranceInfo.ListPatPlans,insuranceInfo.ListInsPlans,insuranceInfo.ListInsSubs,
				Benefits.Refresh(insuranceInfo.ListPatPlans,insuranceInfo.ListInsSubs));
			Assert.AreEqual(80,ClaimProcs.RefreshForProc(procedure.ProcNum).Single().InsEstTotal);
			void Click(OpenPmsDental.FormProcEdit formProcEdit) {
				dynamic checkNoBillIns=WindowRig.Get<object>(formProcEdit,"checkNoBillIns");
				checkNoBillIns.CheckState=System.Windows.Forms.CheckState.Checked;
				WindowRig.Call(formProcEdit,"checkNoBillIns_Click");
				Assert.IsTrue(ClaimProcs.RefreshForProc(procedure.ProcNum).Single().NoBillIns,"Saved as it is clicked.");
			}
			EditProcedure(patient,procedure,formProcEdit => {
				Click(formProcEdit);
				formProcEdit.DialogResult=System.Windows.Forms.DialogResult.Cancel;
				WindowRig.CallWith(formProcEdit,"FormProcEdit_FormClosing",new System.Windows.Forms.FormClosingEventArgs(System.Windows.Forms.CloseReason.UserClosing,false));
			});
			ClaimProc claimProc=ClaimProcs.RefreshForProc(procedure.ProcNum).Single();
			Assert.IsFalse(claimProc.NoBillIns);
			Assert.AreEqual(80,claimProc.InsEstTotal);
			Assert.IsFalse(Procedures.GetOneProc(procedure.ProcNum,false).NoBillIns);
			List<string> listLogs=GetLogs(patient.PatNum).Where(x => x.LogText.Contains("Do Not Bill to Ins")).OrderBy(x => x.SecurityLogNum).Select(x => x.LogText).ToList();
			Assert.AreEqual(2,listLogs.Count);
			StringAssert.Contains(listLogs[1],"changed from checked to unchecked (the window was cancelled)");
			EditProcedure(patient,procedure,formProcEdit => {
				Click(formProcEdit);
				formProcEdit.DialogResult=System.Windows.Forms.DialogResult.OK;
				WindowRig.CallWith(formProcEdit,"FormProcEdit_FormClosing",new System.Windows.Forms.FormClosingEventArgs(System.Windows.Forms.CloseReason.UserClosing,false));
			});
			Assert.IsTrue(Procedures.GetOneProc(procedure.ProcNum,false).NoBillIns,"Saved, it stays.");
		}

		///<summary>Procedures 42: a priority, a prognosis or a billing type that was hidden since showed as none, and Save of anything else took it away. What the save through the API sends
		///is what differs from the procedure as it was opened, so it asks nothing about them either.</summary>
		[TestMethod]
		[DataRow(ProcStat.TP)]
		[DataRow(ProcStat.C)]
		public void EditProcedure_KeepsValuesThatWereHiddenSince(ProcStat procStat) {
			string tag=Guid.NewGuid().ToString("N").Substring(0,6);
			Def defPriority=DefT.CreateDefinition(DefCat.TxPriorities,"Next year "+tag,isHidden:true);
			Def defPrognosis=DefT.CreateDefinition(DefCat.Prognosis,"Guarded "+tag,isHidden:true);
			Def defOne=DefT.CreateDefinition(DefCat.BillingTypes,"First "+tag,isHidden:true);
			Def defTwo=DefT.CreateDefinition(DefCat.BillingTypes,"Second "+tag,isHidden:true);
			Cache.Refresh(InvalidType.Defs);
			Patient patient=NewPatient("Hidden");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7311",procStat,"",50,provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			Procedure procedureOld=procedure.Copy();
			procedure.Priority=defPriority.DefNum;
			procedure.Prognosis=defPrognosis.DefNum;
			procedure.BillingTypeOne=defOne.DefNum;
			procedure.BillingTypeTwo=defTwo.DefNum;
			procedure.Prosthesis="";//its code is none
			Procedures.Update(procedure,procedureOld);
			EditProcedure(patient,procedure,formProcEdit => {
				string Shown(string combo) {
					return WindowRig.Get<string>(WindowRig.Get<object>(formProcEdit,combo),"_overrideText");
				}
				Assert.AreEqual(defPriority.ItemName+" (hidden)",Shown("comboPriority"));
				Assert.AreEqual(defPrognosis.ItemName+" (hidden)",Shown("comboPrognosis"));
				Assert.AreEqual(defOne.ItemName+" (hidden)",Shown("comboBillingTypeOne"));
				Assert.AreEqual(defTwo.ItemName+" (hidden)",Shown("comboBillingTypeTwo"));
				WindowRig.Get<System.Windows.Forms.Control>(formProcEdit,"textBillingNote").Text="Changed";
				WindowRig.Call(formProcEdit,"SaveAndClose");
				Assert.AreEqual(System.Windows.Forms.DialogResult.OK,formProcEdit.DialogResult);
				Procedure procedureWindow=WindowRig.Get<Procedure>(formProcEdit,"_procedure");
				Procedure procedureOpened=WindowRig.Get<Procedure>(formProcEdit,"_procedureOld");
				Assert.AreEqual("BillingNote",string.Join(",",OpenPmsDentalBusiness.Api.Rows.ApiRowTable.GetDbFields(typeof(Procedure))
					.Where(x => !Equals(x.GetValue(procedureWindow)??"",x.GetValue(procedureOpened)??"")).Select(x => x.Name)));
			});
			Procedure procedureStored=Procedures.GetOneProc(procedure.ProcNum,true);
			Assert.AreEqual("Changed",procedureStored.BillingNote);
			Assert.AreEqual((defPriority.DefNum,defPrognosis.DefNum,defOne.DefNum,defTwo.DefNum),
				(procedureStored.Priority,procedureStored.Prognosis,procedureStored.BillingTypeOne,procedureStored.BillingTypeTwo));
			Def defOther=DefT.CreateDefinition(DefCat.TxPriorities,"Now "+tag);
			Cache.Refresh(InvalidType.Defs);
			EditProcedure(patient,procedure,formProcEdit => {
				WindowRig.Get<OpenPmsDental.UI.ComboBox>(formProcEdit,"comboPriority").SetSelectedDefNum(defOther.DefNum);
				WindowRig.Get<OpenPmsDental.UI.ComboBox>(formProcEdit,"comboPrognosis").SelectedIndex=0;
				WindowRig.Call(formProcEdit,"SaveAndClose");
			});
			procedureStored=Procedures.GetOneProc(procedure.ProcNum,true);
			Assert.AreEqual((defOther.DefNum,0L,defOne.DefNum),(procedureStored.Priority,procedureStored.Prognosis,procedureStored.BillingTypeOne),"Another one, and none, chosen.");
		}

		///<summary>Procedures 33: Cancel of a new procedure deletes the adjustments made in its window, not one that was there before and was put on it.</summary>
		[TestMethod]
		public void EditProcedure_New_AddExistingAdj_ThenCancel_PutsTheAdjustmentBack() {
			Patient patient=NewPatient("Adj");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7310",ProcStat.C,"",100,provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			Adjustment adjustmentBefore=AdjustmentT.MakeAdjustment(patient.PatNum,-20,adjDate:DateTime.Today.AddDays(-30));
			EditProcedure(patient,procedure,formProcEdit => {
				formProcEdit.IsNew=true;
				System.Reflection.MethodInfo methodInfo=typeof(OpenPmsDental.FormProcEdit).GetMethod("ExistingAdj_Attach",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
				methodInfo.Invoke(formProcEdit,new object[] { Adjustments.GetOne(adjustmentBefore.AdjNum) });
				WindowRig.Get<dynamic>(formProcEdit,"_loadData").ArrAdjustments=Adjustments.GetForProcs(new List<long> { procedure.ProcNum }).ToArray();
				typeof(OpenPmsDental.FormProcEdit).GetMethod("FillAdj",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(formProcEdit,null);
				Assert.AreEqual(procedure.ProcNum,Adjustments.GetOne(adjustmentBefore.AdjNum).ProcNum,"On the procedure at once.");
				formProcEdit.DialogResult=System.Windows.Forms.DialogResult.Cancel;
				WindowRig.CallWith(formProcEdit,"FormProcEdit_FormClosing",new System.Windows.Forms.FormClosingEventArgs(System.Windows.Forms.CloseReason.UserClosing,false));
			});
			Adjustment adjustment=Adjustments.GetOne(adjustmentBefore.AdjNum);
			Assert.IsNotNull(adjustment,"It was there before the procedure.");
			Assert.AreEqual(0,adjustment.ProcNum);
			Assert.AreEqual(adjustmentBefore.ProcDate,adjustment.ProcDate);
			Assert.AreEqual(-20,adjustment.AdjAmt);
		}

		private const string FIELD_SAVE_ADJ="_actionSaveExistingAdj";

		///<summary>A new procedure with an adjustment of the account put on it, then Cancel, and the Chart's delete of the procedure. Returns what was said; textDelete: why the procedure was not deleted.</summary>
		private static List<string> AttachThenCancel(Patient patient,Procedure procedure,Adjustment adjustment,Action<Adjustment,Adjustment> actionSave,Action<Adjustment,Adjustment> actionPutBack,out string textDelete,
			Action<FormProcEdit>? actionBetween=null)
		{
			List<string> listMessages=EditProcedure(patient,procedure,formProcEdit => {
				formProcEdit.IsNew=true;
				WindowRig.Set(formProcEdit,FIELD_SAVE_ADJ,actionSave);
				WindowRig.CallThis(formProcEdit,"ExistingAdj_Attach",Adjustments.GetOne(adjustment.AdjNum));
				actionBetween?.Invoke(formProcEdit);
				WindowRig.Call(formProcEdit,"RefreshAdj");
				WindowRig.Set(formProcEdit,FIELD_SAVE_ADJ,actionPutBack);
				formProcEdit.DialogResult=System.Windows.Forms.DialogResult.Cancel;
				WindowRig.CallWith(formProcEdit,"FormProcEdit_FormClosing",new System.Windows.Forms.FormClosingEventArgs(System.Windows.Forms.CloseReason.UserClosing,false));
			});
			textDelete="";
			try {
				Procedures.Delete(procedure.ProcNum);//as the Chart does after Cancel
			}
			catch(Exception ex) {
				textDelete=ex.Message;
			}
			return listMessages;
		}

		private static double GetBalance(Patient patient) {
			Ledgers.ComputeAging(patient.PatNum,DateTime.Today);
			return Patients.GetPat(patient.PatNum).BalTotal;
		}

		///<summary>LOST-CHANGES: the adjustment was put on the new procedure and the answer never came, or it was refused. Cancel never deletes it, and never an adjustment that somebody else put on the procedure
		///meanwhile; the one that came with the procedure and the one made in the window go.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void EditProcedure_New_AddExistingAdj_WithoutAnAnswerOrRefused_ThenCancel_DeletesNothingOfTheAccount(bool isDone) {
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;//the account and its aging are in this database, as the API would keep them
			try {
				Patient patient=NewPatient("AdjLost");
				Adjustment adjustmentBefore=AdjustmentT.MakeAdjustment(patient.PatNum,-20,adjDate:DateTime.Today.AddDays(-30),procDate:DateTime.Today.AddDays(-30),adjNote:"Before");
				Adjustment adjustmentOther=AdjustmentT.MakeAdjustment(patient.PatNum,-7,adjDate:DateTime.Today.AddDays(-20),procDate:DateTime.Today.AddDays(-20));
				double balance=GetBalance(patient);
				Assert.AreEqual(-27,balance);
				Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7310",ProcStat.C,"",100,provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
				Adjustment adjustmentOfPlan=AdjustmentT.MakeAdjustment(patient.PatNum,-3,procNum:procedure.ProcNum);
				Adjustment adjustmentMade=null!;
				List<string> listMessages=AttachThenCancel(patient,procedure,adjustmentBefore,(adjustment,adjustmentOld) => {
					if(isDone) {
						Adjustments.UpdateChanged(adjustment,adjustmentOld);
					}
					throw new OpenPmsDentalBusiness.Api.ApiUnavailableException("updateAdjustment","The OpenPMS API is not answering.");
				},Adjustments.UpdateChanged,out string textDelete,formProcEdit => {
					adjustmentMade=AdjustmentT.MakeAdjustment(patient.PatNum,-5,procNum:procedure.ProcNum);
					WindowRig.CallThis(formProcEdit,"ExistingAdj_Made",adjustmentMade);
					Adjustment adjustmentMoved=Adjustments.GetOne(adjustmentOther.AdjNum);//on another computer
					adjustmentMoved.ProcNum=procedure.ProcNum;
					Adjustments.Update(adjustmentMoved);
				});
				Assert.AreEqual(1,listMessages.Count,string.Join("\n",listMessages));
				Adjustment adjustmentAfter=Adjustments.GetOne(adjustmentBefore.AdjNum);
				Assert.IsNotNull(adjustmentAfter,"It was on the account before.");
				Assert.AreEqual((0L,adjustmentBefore.ProcDate,-20.0,"Before"),(adjustmentAfter.ProcNum,adjustmentAfter.ProcDate,adjustmentAfter.AdjAmt,adjustmentAfter.AdjNote));
				Assert.IsNotNull(Adjustments.GetOne(adjustmentOther.AdjNum),"Somebody else put it there.");
				Assert.IsNull(Adjustments.GetOne(adjustmentMade.AdjNum));
				Assert.IsNull(Adjustments.GetOne(adjustmentOfPlan.AdjNum));
				Assert.AreNotEqual("",textDelete,"The procedure stays for the other one's sake, and it is said.");
				adjustmentOther=Adjustments.GetOne(adjustmentOther.AdjNum);
				adjustmentOther.ProcNum=0;
				Adjustments.Update(adjustmentOther);
				Procedures.Delete(procedure.ProcNum);
				Assert.AreEqual(balance,GetBalance(patient));
			}
			finally {
				OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=null;
			}
		}

		///<summary>The same when the network is away as it is put back: nothing is deleted, and it is said.</summary>
		[TestMethod]
		public void EditProcedure_New_AddExistingAdj_ThenCancelWithoutAnAnswer_IsSaid() {
			Patient patient=NewPatient("AdjAway");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7310",ProcStat.C,"",100,provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			Adjustment adjustmentBefore=AdjustmentT.MakeAdjustment(patient.PatNum,-20,adjDate:new DateTime(2026,12,1));
			List<string> listMessages=AttachThenCancel(patient,procedure,adjustmentBefore,Adjustments.UpdateChanged,
				(adjustment,adjustmentOld) => throw new OpenPmsDentalBusiness.Api.ApiUnavailableException("updateAdjustment","The OpenPMS API is not answering."),out string textDelete);
			StringAssert.Contains(listMessages.Single(),"The adjustment of "+new DateTime(2026,12,1).ToShortDateString()+", "+(-20.0).ToStringNetFx("c")+", may still be on this procedure");
			Adjustment adjustmentAfter=Adjustments.GetOne(adjustmentBefore.AdjNum);
			Assert.IsNotNull(adjustmentAfter);
			Assert.AreEqual((procedure.ProcNum,-20.0),(adjustmentAfter.ProcNum,adjustmentAfter.AdjAmt));
			Assert.AreNotEqual("",textDelete,"The procedure stays with it.");
			Assert.AreEqual(ProcStat.C,Procedures.GetOneProc(procedure.ProcNum,false).ProcStatus);
		}

		///<summary>Procedures 4: Complete is picked and the window is cancelled, then saved.</summary>
		[TestMethod]
		public void EditProcedure_PickComplete_SetsTheFirstVisitOnlyWhenSaved() {
			PrefT.UpdateBool(PrefName.AllowSettingProcsComplete,true);
			Patient patient=NewPatient("Pick");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7302",ProcStat.TP,"",50,provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			EditProcedure(patient,procedure,PickComplete);
			Assert.AreEqual(DateTime.MinValue,GetDateFirstVisit(patient),"Cancelled.");
			EditProcedure(patient,procedure,formProcEdit => {
				PickComplete(formProcEdit);
				WindowRig.Call(formProcEdit,"SaveAndClose");
				Assert.AreEqual(System.Windows.Forms.DialogResult.OK,formProcEdit.DialogResult);
			});
			Assert.AreEqual(ProcStat.C,Procedures.GetOneProc(procedure.ProcNum,false).ProcStatus);
			Assert.AreEqual(DateTime.Today,GetDateFirstVisit(patient));
		}

		///<summary>Procedures 3: a tooth range code without a tooth is refused before anything is written.</summary>
		[TestMethod]
		public void EditProcedure_RefusedSave_WritesNothing() {
			ProcedureCodeT.CreateProcCode("Z7303",treatmentArea:TreatmentArea.ToothRange);
			Patient patient=NewPatient("Range");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7303",ProcStat.C,"",50,provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			ClaimProc claimProc=ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,0,0,procDate:DateTime.Today,cps:ClaimProcStatus.Estimate);
			List<string> listMessages=EditProcedure(patient,procedure,formProcEdit => {
				WindowRig.Get<System.Windows.Forms.Control>(formProcEdit,"textDate").Text=DateTime.Today.AddDays(-3).ToShortDateString();
				WindowRig.Call(formProcEdit,"SaveAndClose");
				Assert.AreNotEqual(System.Windows.Forms.DialogResult.OK,formProcEdit.DialogResult);
			});
			StringAssert.Contains(string.Join("|",listMessages),"Must pick at least 1 tooth");
			Assert.AreEqual(DateTime.Today,ClaimProcs.RefreshForProc(procedure.ProcNum).Single(x => x.ClaimProcNum==claimProc.ClaimProcNum).ProcDate.Date);
			Assert.AreEqual(DateTime.Today,Procedures.GetOneProc(procedure.ProcNum,false).ProcDate.Date);
		}
		#endregion

		#region Ortho cases
		///<summary>Procedures 2: asking whether the fee changes links nothing; the save does, and sets the case's fee.</summary>
		[TestMethod]
		public void ShouldFeesChange_ReadsOnly() {
			PrefT.UpdateString(PrefName.OrthoBandingCodes,"Z7310");
			PrefT.UpdateString(PrefName.OrthoVisitCodes,"Z7311");
			PrefT.UpdateString(PrefName.OrthoDebondCodes,"Z7312");
			PrefT.UpdateInt(PrefName.ProcFeeUpdatePrompt,2);
			Patient patient=NewPatient("OrthoFee");
			Procedure procedureBanding=ProcedureT.CreateProcedure(patient,"Z7310",ProcStat.C,"",0);
			long orthoCaseNum=OrthoCaseT.CreateOrthoCase(patient.PatNum,2000,1200,0,800,DateTime.Today,false,DateTime.Today.AddMonths(12),1000,400,60,procedureBanding);
			Procedure procedureOld=ProcedureT.CreateProcedure(patient,"Z7311",ProcStat.TP,"",75);
			Procedure procedure=procedureOld.Copy();
			procedure.ProcStatus=ProcStat.C;
			string promptText="";
			Procedures.ShouldFeesChange(new List<Procedure> { procedure.Copy() },new List<Procedure> { procedureOld.Copy() },ref promptText,new ProcFeeHelper(patient.PatNum));
			Assert.IsNull(OrthoProcLinks.GetByProcNum(procedure.ProcNum));
			OrthoCaseProcedureLinker.CreateOrUpdateOrthoProcLink(procedureOld,procedure);
			Assert.AreEqual(orthoCaseNum,OrthoProcLinks.GetByProcNum(procedure.ProcNum).OrthoCaseNum);
			Assert.AreEqual(60,procedure.ProcFee);
		}

		///<summary>Procedures 11.</summary>
		[TestMethod]
		public void UpdateDatesByLinkedProc_PlannedDebondOnAnAppointment_LeavesTheBandingDate() {
			Patient patient=NewPatient("Debond");
			Procedure procedureBanding=ProcedureT.CreateProcedure(patient,"Z7310",ProcStat.C,"",0);
			long orthoCaseNum=OrthoCaseT.CreateOrthoCase(patient.PatNum,2000,1200,0,800,DateTime.Today,false,DateTime.Today.AddMonths(12),1000,400,60,procedureBanding);
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7312",ProcStat.TP,"",0,procDate:DateTime.Today.AddDays(9),aptNum:123456789);
			OrthoProcLink orthoProcLink=new OrthoProcLink { OrthoCaseNum=orthoCaseNum,ProcNum=procedure.ProcNum,ProcLinkType=OrthoProcType.Debond };
			OrthoCases.UpdateDatesByLinkedProc(orthoProcLink,procedure);
			OrthoCase orthoCase=OrthoCases.GetOne(orthoCaseNum);
			Assert.AreEqual(DateTime.Today,orthoCase.BandingDate);
			Assert.AreEqual(DateTime.Today.AddDays(9),orthoCase.DebondDate);
		}

		///<summary>Procedures 12, plans 16: the key of a schedule is not the case's.</summary>
		[TestMethod]
		public void GetForOrthoCase_FollowsTheLink() {
			List<OrthoSchedule> listOrthoSchedules=new List<OrthoSchedule> { new OrthoSchedule { OrthoScheduleNum=7 },new OrthoSchedule { OrthoScheduleNum=9 } };
			List<OrthoPlanLink> listOrthoPlanLinks=new List<OrthoPlanLink> {
				new OrthoPlanLink { OrthoCaseNum=7,LinkType=OrthoPlanLinkType.PatPayPlan,FKey=7 },
				new OrthoPlanLink { OrthoCaseNum=7,LinkType=OrthoPlanLinkType.OrthoSchedule,FKey=9 },
				new OrthoPlanLink { OrthoCaseNum=8,LinkType=OrthoPlanLinkType.OrthoSchedule,FKey=7 },
			};
			Assert.AreEqual(9,OrthoSchedules.GetForOrthoCase(7,listOrthoPlanLinks,listOrthoSchedules).OrthoScheduleNum);
			Assert.AreEqual(7,OrthoSchedules.GetForOrthoCase(8,listOrthoPlanLinks,listOrthoSchedules).OrthoScheduleNum);
			Assert.IsNull(OrthoSchedules.GetForOrthoCase(9,listOrthoPlanLinks,listOrthoSchedules));
		}

		///<summary>Procedures 18.</summary>
		[TestMethod]
		public void DeleteOrthoCase_WithoutItsSchedule_DeletesTheRest() {
			Patient patient=NewPatient("OrthoDel");
			Procedure procedureBanding=ProcedureT.CreateProcedure(patient,"Z7310",ProcStat.C,"",0);
			long orthoCaseNum=OrthoCaseT.CreateOrthoCase(patient.PatNum,2000,1200,0,800,DateTime.Today,false,DateTime.Today.AddMonths(12),1000,400,60,procedureBanding);
			OrthoPlanLink orthoPlanLink=OrthoPlanLinks.GetOneForOrthoCaseByType(orthoCaseNum,OrthoPlanLinkType.OrthoSchedule);
			OpenPmsDentalBusiness.Crud.OrthoScheduleCrud.Delete(orthoPlanLink.FKey);
			OrthoCases.Delete(orthoCaseNum);
			Assert.IsNull(OrthoCases.GetOne(orthoCaseNum));
			Assert.IsNull(OrthoPlanLinks.GetOneForOrthoCaseByType(orthoCaseNum,OrthoPlanLinkType.OrthoSchedule));
			Assert.AreEqual(0,OrthoProcLinks.GetManyByOrthoCase(orthoCaseNum).Count);
		}
		#endregion

		#region Repeating charges and the teeth of a range
		///<summary>Procedures 32: the manual charge of a repeating charge whose code belongs to an orthodontic case is linked to the case, with its fee.</summary>
		[TestMethod]
		public void ManualRepeatingCharge_OfAnOrthodonticCode_IsOnItsCase() {
			PrefT.UpdateString(PrefName.OrthoBandingCodes,"Z7310");
			PrefT.UpdateString(PrefName.OrthoVisitCodes,"Z7311");
			PrefT.UpdateString(PrefName.OrthoDebondCodes,"Z7312");
			ProcedureCodeT.CreateProcCode("Z7311");
			Patient patient=NewPatient("OrthoRepeat");
			Procedure procedureBanding=ProcedureT.CreateProcedure(patient,"Z7310",ProcStat.C,"",0);
			long orthoCaseNum=OrthoCaseT.CreateOrthoCase(patient.PatNum,2000,1200,0,800,DateTime.Today,false,DateTime.Today.AddMonths(12),1000,400,60,procedureBanding);
			RepeatCharge repeatCharge=new RepeatCharge { PatNum=patient.PatNum,ProcCode="Z7311",ChargeAmt=75,DateStart=DateTime.Today,IsEnabled=true };
			repeatCharge.RepeatChargeNum=RepeatCharges.Insert(repeatCharge);
			Procedure procedure=RepeatCharges.AddManualCharge(repeatCharge);
			Assert.AreEqual(orthoCaseNum,OrthoProcLinks.GetByProcNum(procedure.ProcNum).OrthoCaseNum);
			Assert.AreEqual((ProcStat.C,60d),(Procedures.GetOneProc(procedure.ProcNum,false).ProcStatus,Procedures.GetOneProc(procedure.ProcNum,false).ProcFee));
			//Any other code: the charge as it is, on no case.
			ProcedureCodeT.CreateProcCode("Z7313");
			repeatCharge=new RepeatCharge { PatNum=patient.PatNum,ProcCode="Z7313",ChargeAmt=75,DateStart=DateTime.Today,IsEnabled=true };
			repeatCharge.RepeatChargeNum=RepeatCharges.Insert(repeatCharge);
			procedure=RepeatCharges.AddManualCharge(repeatCharge);
			Assert.IsNull(OrthoProcLinks.GetByProcNum(procedure.ProcNum));
			Assert.AreEqual(75,Procedures.GetOneProc(procedure.ProcNum,false).ProcFee);
		}

		///<summary>Procedures 31: the Audit Trail's line of a completed procedure that was changed names every tooth of its range, of both jaws.</summary>
		[TestMethod]
		public void EditProcedure_ALineOfAToothRange_NamesEveryTooth() {
			ProcedureCodeT.CreateProcCode("Z7303",treatmentArea:TreatmentArea.ToothRange);
			Patient patient=NewPatient("RangeLog");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7303",ProcStat.C,"",50,provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			Procedure procedureOld=procedure.Copy();
			procedure.ToothRange="2,3,19";
			Procedures.Update(procedure,procedureOld);
			EditProcedure(patient,procedure,formProcEdit => {
				WindowRig.Get<System.Windows.Forms.Control>(formProcEdit,"textProcFee").Text="65";
				WindowRig.Call(formProcEdit,"SaveAndClose");
				Assert.AreEqual(System.Windows.Forms.DialogResult.OK,formProcEdit.DialogResult);
			});
			SecurityLog securityLog=GetLogs(patient.PatNum).Single(x => x.PermType==EnumPermType.ProcCompleteEdit);
			StringAssert.Contains(securityLog.LogText,"Teeth: 2,3,19, Fee: 65.00");
		}
		#endregion

		#region Multi-visit groups
		private static Claim NewClaim(Patient patient,Procedure procedure,string claimType) {
			Claim claim=new Claim { PatNum=patient.PatNum,ClaimType=claimType,ClaimStatus="W",DateService=DateTime.Today,DateSent=DateTime.Today };
			Claims.Insert(claim);
			ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,0,0,cps:claimType=="PreAuth" ? ClaimProcStatus.Preauth : ClaimProcStatus.NotReceived,
				claimNum:claim.ClaimNum);
			return claim;
		}

		///<summary>Procedures 20.</summary>
		[TestMethod]
		public void CreateGroup_ClaimsWaitOnlyForAGroupInProcess_NeverPreauthorizations() {
			Patient patient=NewPatient("Multi");
			Procedure procedurePrep=ProcedureT.CreateProcedure(patient,"Z7320",ProcStat.C,"3",500);
			Procedure procedureSeat=ProcedureT.CreateProcedure(patient,"Z7321",ProcStat.C,"3",0);
			Claim claim=NewClaim(patient,procedurePrep,"P");
			ProcMultiVisits.CreateGroup(new List<Procedure> { procedurePrep,procedureSeat });
			Assert.AreEqual("W",Claims.GetClaim(claim.ClaimNum).ClaimStatus,"All complete: nothing is in process.");
			Procedure procedurePlanned=ProcedureT.CreateProcedure(patient,"Z7320",ProcStat.TP,"4",500);
			Procedure procedurePlanned2=ProcedureT.CreateProcedure(patient,"Z7321",ProcStat.TP,"4",0);
			Claim claimPreauth=NewClaim(patient,procedurePlanned,"PreAuth");
			ProcMultiVisits.CreateGroup(new List<Procedure> { procedurePlanned,procedurePlanned2 });
			Assert.AreEqual("W",Claims.GetClaim(claimPreauth.ClaimNum).ClaimStatus,"All planned.");
			Procedure procedureDone=ProcedureT.CreateProcedure(patient,"Z7320",ProcStat.C,"5",500);
			Procedure procedureToCome=ProcedureT.CreateProcedure(patient,"Z7321",ProcStat.TP,"5",0);
			Claim claimDone=NewClaim(patient,procedureDone,"P");
			Claim claimPreauthToCome=NewClaim(patient,procedureToCome,"PreAuth");
			ProcMultiVisits.CreateGroup(new List<Procedure> { procedureDone,procedureToCome });
			Assert.AreEqual("I",Claims.GetClaim(claimDone.ClaimNum).ClaimStatus,"In process: the claim waits, as before.");
			Assert.AreEqual("W",Claims.GetClaim(claimPreauthToCome.ClaimNum).ClaimStatus,"A preauthorization is sent before the visit.");
		}

		///<summary>Procedures 25: taking a procedure out of a group leaves an unsent preauthorization as it is, also beside a primary claim, where it became
		///Hold Until Pri Received.</summary>
		[TestMethod]
		public void Ungroup_ClaimsFollowTheirProcedures_PreauthorizationsStay() {
			Patient patient=NewPatient("Ungroup");
			Procedure procedureDone=ProcedureT.CreateProcedure(patient,"Z7320",ProcStat.C,"6",500);
			Procedure procedureToCome=ProcedureT.CreateProcedure(patient,"Z7321",ProcStat.TP,"6",0);
			ProcMultiVisits.CreateGroup(new List<Procedure> { procedureDone,procedureToCome });
			Claim claim=NewClaim(patient,procedureDone,"P");
			Claim claimPreauth=NewClaim(patient,procedureDone,"PreAuth");
			ProcMultiVisits.UpdateClaimsAfterUngroup(new List<long> { procedureDone.ProcNum,procedureToCome.ProcNum });
			Assert.AreEqual("I",Claims.GetClaim(claim.ClaimNum).ClaimStatus,"Still in a group with a visit to come.");
			Assert.AreEqual("W",Claims.GetClaim(claimPreauth.ClaimNum).ClaimStatus,"In a group.");
			foreach(ProcMultiVisit procMultiVisit in ProcMultiVisits.GetGroupsForProcsFromDb(procedureDone.ProcNum)) {
				ProcMultiVisits.Delete(procMultiVisit.ProcMultiVisitNum);
			}
			ProcMultiVisits.RefreshCache();
			ProcMultiVisits.UpdateClaimsAfterUngroup(new List<long> { procedureDone.ProcNum,procedureToCome.ProcNum });
			Assert.AreEqual("W",Claims.GetClaim(claim.ClaimNum).ClaimStatus,"No visit to come any more.");
			Assert.AreEqual("W",Claims.GetClaim(claimPreauth.ClaimNum).ClaimStatus,"Never held behind the primary claim.");
		}
		#endregion

		#region Appointments
		///<summary>Procedures 7: the sales tax of an appointment set complete, from its procedures as they are stored now.</summary>
		[TestMethod]
		public void AfterApptSetComplete_TaxesTheProceduresAsStored() {
			PrefT.UpdateBool(PrefName.SalesTaxDoAutomate,true);
			PrefT.UpdateDouble(PrefName.SalesTaxPercentage,10);
			Def def=DefT.CreateDefinition(DefCat.AdjTypes,"Sales tax, synthetic","+");
			PrefT.UpdateLong(PrefName.SalesTaxAdjustmentType,def.DefNum);
			Patient patient=NewPatient("Tax");
			Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(-2),0,patient.PriProv);
			ProcedureCodeT.CreateProcCode("Z7333",isTaxed:true);
			Procedure procedurePlanned=ProcedureT.CreateProcedure(patient,"Z7333",ProcStat.TP,"",100,procDate:DateTime.Today.AddDays(-60),aptNum:appointment.AptNum);
			Procedure procedure=procedurePlanned.Copy();
			procedure.ProcStatus=ProcStat.C;
			procedure.ProcDate=DateTime.Today.AddDays(-2);
			Procedures.Update(procedure,procedurePlanned);
			Procedures.AfterApptSetComplete(appointment.AptNum);
			Adjustment adjustment=Adjustments.GetForProc(procedure.ProcNum,Adjustments.Refresh(patient.PatNum)).Cast<Adjustment>().Single();
			Assert.AreEqual(DateTime.Today.AddDays(-2),adjustment.ProcDate);
		}

		///<summary>Procedures 17: a procedure on a scheduled and a planned appointment.</summary>
		[TestMethod]
		public void UpdateProcDescriptionForAppt_RefreshesBothAppointments() {
			ProcedureCodeT.CreateProcCode("Z7332",abbrDesc:"New332");
			Patient patient=NewPatient("Both");
			Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(3),0,patient.PriProv);
			Appointment appointmentPlanned=AppointmentT.CreateAppointment(patient.PatNum,DateTime.MinValue,0,patient.PriProv,aptStatus:ApptStatus.Planned);
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7332",ProcStat.TP,"",100,aptNum:appointment.AptNum,plannedAptNum:appointmentPlanned.AptNum);
			Appointments.UpdateProcDescriptionForAppt(procedure,procedure.Copy());
			StringAssert.Contains(Appointments.GetOneApt(appointment.AptNum).ProcDescript,"New332");
			StringAssert.Contains(Appointments.GetOneApt(appointmentPlanned.AptNum).ProcDescript,"New332");
		}

		///<summary>Procedures 19: only the planned appointments that hold nothing any more, after the deletes.</summary>
		[TestMethod]
		public void DeletePlannedApptsLeftEmpty_KeepsOneWhoseProcedureStayed() {
			Patient patient=NewPatient("Planned");
			Appointment appointmentKept=AppointmentT.CreateAppointment(patient.PatNum,DateTime.MinValue,0,patient.PriProv,aptStatus:ApptStatus.Planned);
			Appointment appointmentEmpty=AppointmentT.CreateAppointment(patient.PatNum,DateTime.MinValue,0,patient.PriProv,aptStatus:ApptStatus.Planned,procDescript:"Crown332");
			ProcedureT.CreateProcedure(patient,"Z7330",ProcStat.TP,"",100,plannedAptNum:appointmentKept.AptNum);
			Procedure procedureDeleted=ProcedureT.CreateProcedure(patient,"Z7330",ProcStat.TP,"",100,plannedAptNum:appointmentEmpty.AptNum);
			List<Appointment> listAppointments=new List<Appointment> { Appointments.GetOneApt(appointmentKept.AptNum),Appointments.GetOneApt(appointmentEmpty.AptNum) };
			Procedures.Delete(procedureDeleted.ProcNum);
			Appointments.DeletePlannedApptsLeftEmpty(listAppointments,0,patient.PatNum);
			Assert.IsNotNull(Appointments.GetOneApt(appointmentKept.AptNum));
			Assert.IsNull(Appointments.GetOneApt(appointmentEmpty.AptNum));
			Assert.IsTrue(GetLogs(patient.PatNum).Any(x => x.PermType==EnumPermType.AppointmentEdit && x.LogText.Contains("Crown332")),"The log names what was on it.");
		}
		#endregion

		#region Deletes
		///<summary>Procedures 21: a refused delete keeps the lab fees.</summary>
		[TestMethod]
		public void DeleteInCanada_Refused_KeepsTheLabFees() {
			Patient patient=NewPatient("Lab");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7340",ProcStat.C,"",100);
			ProcedureCodeT.CreateProcCode("Z7341",isCanadianLab:true);
			Procedure procedureLab=ProcedureT.CreateProcedure(patient,"Z7341",ProcStat.C,"",40,procNumLab:procedure.ProcNum);
			Adjustments.Insert(new Adjustment { PatNum=patient.PatNum,ProcNum=procedure.ProcNum,AdjAmt=-5,AdjDate=DateTime.Today,ProcDate=DateTime.Today });
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-CA");
			Assert.ThrowsExactly<Exception>(() => Procedures.Delete(procedure.ProcNum));
			Procedure procedureLabDb=Procedures.GetOneProc(procedureLab.ProcNum,false);
			Assert.AreEqual(ProcStat.C,procedureLabDb.ProcStatus);
			Assert.AreEqual(procedure.ProcNum,procedureLabDb.ProcNumLab);
		}

		///<summary>Procedures 13: the procedures of an invalidated (deleted) group note are in no group note.</summary>
		[TestMethod]
		public void GroupLinks_OfADeletedNote_DoNotCount() {
			Patient patient=NewPatient("Group");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7350",ProcStat.C,"",100);
			Procedure procedureGroup=ProcedureT.CreateProcedure(patient,ProcedureCodes.GroupProcCode,ProcStat.EC,"",0);
			ProcGroupItems.Insert(new ProcGroupItem { ProcNum=procedure.ProcNum,GroupNum=procedureGroup.ProcNum });
			Assert.AreEqual(1,ProcGroupItems.Refresh(patient.PatNum).Count);
			Procedures.Delete(procedureGroup.ProcNum);
			Assert.AreEqual(0,ProcGroupItems.Refresh(patient.PatNum).Count);
			Assert.AreEqual(1,ProcGroupItems.GetForGroup(procedureGroup.ProcNum).Count,"Kept as a record.");
		}
		#endregion

		#region Screenings, HL7 and maintenance
		private static Sheet NewScreening(Patient patient,params SheetField[] arraySheetFields) {
			return new Sheet { PatNum=patient.PatNum,SheetFields=arraySheetFields.ToList() };
		}

		///<summary>Images 49: each anonymous person screened has a sheet of their own. One sheet was used for all, so each save wrote over the answers of the
		///person before, and every screening pointed at that sheet. The answers are still carried over to start with.</summary>
		[TestMethod]
		public void Screening_AnonymousPersons_EachHasTheirOwnSheet() {
			ScreenGroup screenGroup=new ScreenGroup { Description="School",SGDate=DateTime.Today,ProvName="" };
			ScreenGroups.Insert(screenGroup);
			int count=0;
			string carried="";
			WindowRig.Run(() => {
				using FormScreenGroupEdit formScreenGroupEdit=new FormScreenGroupEdit(screenGroup);
				WindowRig.Set(formScreenGroupEdit,"_listScreenPats",new List<ScreenPat>());
				WindowRig.Call(formScreenGroupEdit,"FillGrid");
				WindowRig.Call(formScreenGroupEdit,"AddAnonymousScreensForSheets");
			},form => {
				if(!(form is FormSheetFillEdit formSheetFillEdit) || count==2) {
					return false;//the third person: closed, nothing saved
				}
				count++;
				SheetField sheetField=formSheetFillEdit.SheetCur.SheetFields.Single(x => x.FieldName=="Comments");
				SheetField sheetFieldAge=formSheetFillEdit.SheetCur.SheetFields.Single(x => x.FieldName=="Age");
				if(count==2) {
					carried=sheetField.FieldValue+"|"+sheetFieldAge.FieldValue;
				}
				sheetField.FieldValue="Answer "+count;
				sheetFieldAge.FieldValue="9";
				WindowRig.CallWith(formSheetFillEdit,"butOK_Click",EventArgs.Empty);
				return true;
			});
			Assert.AreEqual(2,count);
			List<OpenPmsDentalBusiness.Screen> listScreens=Screens.GetScreensForGroup(screenGroup.ScreenGroupNum);
			Assert.AreEqual(2,listScreens.Count);
			Assert.AreEqual("|9",carried,"The age goes along, as the grade does, and nothing else of the person before (PARITY-WEB).");
			List<string> listAnswers=listScreens.Select(x => Sheets.GetSheet(x.SheetNum).SheetFields.Single(y => y.FieldName=="Comments").FieldValue).ToList();
			Assert.AreEqual("Answer 1, Answer 2",string.Join(", ",listAnswers));
			Assert.AreNotEqual(listScreens[0].SheetNum,listScreens[1].SheetNum);
		}

		///<summary>Procedures 15: a procedure made complete is logged as completed.</summary>
		[TestMethod]
		public void Screening_CompleteProcedure_IsLoggedAsCompleted() {
			ProcedureCodeT.CreateProcCode("Z7360");
			Patient patient=NewPatient("Screen");
			SheetField sheetField=new SheetField { FieldType=SheetFieldType.CheckBox,FieldName="Proc:Z7360",FieldValue="X" };
			SheetField sheetFieldOrig=new SheetField { FieldType=SheetFieldType.CheckBox,FieldName="Proc:Z7360",FieldValue="" };
			Screens.ProcessScreenChart(NewScreening(patient,sheetField),ScreenChartType.TP|ScreenChartType.C,patient.PriProv,0,new List<SheetField>(),
				new List<SheetField> { sheetFieldOrig });
			SecurityLog securityLog=GetLogs(patient.PatNum).Single(x => x.LogText.Contains("during screening"));
			Assert.AreEqual(EnumPermType.ProcComplCreate,securityLog.PermType);
			Assert.AreEqual("Z7360 set complete during screening.",securityLog.LogText);
		}

		///<summary>A screening of one patient with two procedures ticked, one sealant that is planned already on tooth 4, one new on tooth 5, and one planned on tooth 3
		///(surface D). Returns what the user is told.</summary>
		private static string ScreenWithEverything(Patient patient) {
			string valueOld="0;"+string.Join(";",Enumerable.Repeat("None,None,None",16));
			string valueNew="0;"+string.Join(";",Enumerable.Range(0,16).Select(x => x==2 || x==3 ? "None,None,S" : "None,None,None"));
			string valueNewPlanned="0;"+string.Join(";",Enumerable.Range(0,16).Select(x => x==1 ? "S,None,None" : "None,None,None"));
			SheetField Chart(string fieldName,string fieldValue) => new SheetField { FieldType=SheetFieldType.ScreenChart,FieldName=fieldName,FieldValue=fieldValue };
			SheetField Box(string fieldName,string fieldValue) => new SheetField { FieldType=SheetFieldType.CheckBox,FieldName=fieldName,FieldValue=fieldValue };
			return Screens.ProcessScreenChart(NewScreening(patient,Chart("ChartSealantTreatment",valueNewPlanned),Chart("ChartSealantComplete",valueNew),Box("AssessmentProc","X"),
				Box("Proc:Z7361","X")),ScreenChartType.TP|ScreenChartType.C,patient.PriProv,0,
				new List<SheetField> { Chart("ChartSealantTreatment",valueOld),Chart("ChartSealantComplete",valueOld) },
				new List<SheetField> { Box("AssessmentProc",""),Box("Proc:Z7361","") });
		}

		private static List<string> GetProcs(Patient patient) {
			return Procedures.Refresh(patient.PatNum).Select(x => ProcedureCodes.GetStringProcCode(x.CodeNum)+" "+x.ToothNum+" "+x.ProcStatus).OrderBy(x => x,StringComparer.Ordinal).ToList();
		}

		private static Patient NewScreeningPatient(string suffix) {
			ProcedureCodeT.CreateProcCode("Z7361");
			ProcedureCodeT.CreateProcCode("D0191");
			ProcedureCodeT.CreateProcCode("D1351");
			Patient patient=NewPatient(suffix);
			ProcedureT.CreateProcedure(patient,"D1351",ProcStat.TP,"4",40,surf:"O");
			return patient;
		}

		///<summary>ANS-ACCESS (owner, 2026-12-23): completing work from a screening needs the permission completing it in the Chart needs.</summary>
		[TestMethod]
		public void Screening_WithoutTheChartsPermission_CompletesNothing_AndSaysWhat() {
			Patient patient=NewScreeningPatient("NoPerm");
			Patient patientLimited=NewScreeningPatient("Limited");
			Userod userod=Security.CurUser;
			try {
				long userGroupNum=UserGroupT.CreateUserGroup("Synthetic screening");
				Security.CurUser=UserodT.CreateUser("",userGroupNumbers:new List<long> { userGroupNum });
				string text=ScreenWithEverything(patient);
				CollectionAssert.AreEqual(new[] { "D1351 3 TP","D1351 4 TP" },GetProcs(patient),"The planned sealants as always.");
				StringAssert.Contains(text,"The screening is saved, but these procedures were not entered in the chart.");
				StringAssert.Contains(text,"D1351 #4 O, D1351 #5 O, D0191, Z7361");
				StringAssert.Contains(text,"Not authorized");
				Assert.IsFalse(GetLogs(patient.PatNum).Any(x => x.PermType==EnumPermType.ProcComplCreate));
				//A date limit that today is past.
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.ProcComplCreate,NewerDate=DateTime.Today.AddDays(1) });
				GroupPermissions.RefreshCache();
				text=ScreenWithEverything(patientLimited);
				CollectionAssert.AreEqual(new[] { "D1351 3 TP","D1351 4 TP" },GetProcs(patientLimited));
				StringAssert.Contains(text,"Date limitation");
			}
			finally {
				Security.CurUser=userod;
			}
		}

		[TestMethod]
		public void Screening_WithTheChartsPermission_CompletesEverything() {
			Patient patient=NewScreeningPatient("Perm");
			Userod userod=Security.CurUser;
			try {
				long userGroupNum=UserGroupT.CreateUserGroup("Synthetic screening");
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.ProcComplCreate });
				GroupPermissions.RefreshCache();
				Security.CurUser=UserodT.CreateUser("",userGroupNumbers:new List<long> { userGroupNum });
				Assert.AreEqual("",ScreenWithEverything(patient));
				CollectionAssert.AreEqual(new[] { "D0191  C","D1351 3 TP","D1351 4 C","D1351 5 C","Z7361  C" },GetProcs(patient));
			}
			finally {
				Security.CurUser=userod;
			}
		}

		///<summary>A tick for a code that is not in the practice's list was left out without a word.</summary>
		[TestMethod]
		public void Screening_ACodeThatThePracticeDoesNotHave_IsNamed() {
			Patient patient=NewPatient("NoCode");
			SheetField Box(string fieldValue) => new SheetField { FieldType=SheetFieldType.CheckBox,FieldName="Proc:Z7399",FieldValue=fieldValue };
			string text=Screens.ProcessScreenChart(NewScreening(patient,Box("X")),ScreenChartType.C,patient.PriProv,0,new List<SheetField>(),new List<SheetField> { Box("") });
			StringAssert.EndsWith(text,"Enter them there:\r\nZ7399\r\nThe practice has no such procedure code.");
			Assert.AreEqual(0,Procedures.Refresh(patient.PatNum).Count);
		}

		///<summary>Procedures 15: a planned sealant completed by a screening gets the code's default note in the visit's group note.</summary>
		[TestMethod]
		public void Screening_PlannedSealantCompleted_GetsTheDefaultNote() {
			ProcedureCode procedureCode=ProcedureCodeT.CreateProcCode("D1351");
			string noteOld=procedureCode.DefaultNote;
			procedureCode.DefaultNote="Sealant placed, synthetic.";
			ProcedureCodes.Update(procedureCode);
			Cache.Refresh(InvalidType.ProcCodes);
			try {
				Patient patient=NewPatient("Sealant");
				Procedure procedure=ProcedureT.CreateProcedure(patient,"D1351",ProcStat.TP,"4",40,surf:"O");
				//One entry a tooth, in the chart's order; the third is tooth 4.
				string valueNew="0;"+string.Join(";",Enumerable.Range(0,16).Select(x => x==2 ? "None,None,S" : "None,None,None"));
				string valueOld="0;"+string.Join(";",Enumerable.Repeat("None,None,None",16));
				SheetField sheetField=new SheetField { FieldType=SheetFieldType.ScreenChart,FieldName="ChartSealantComplete",FieldValue=valueNew };
				SheetField sheetFieldOrig=new SheetField { FieldType=SheetFieldType.ScreenChart,FieldName="ChartSealantComplete",FieldValue=valueOld };
				Screens.ProcessScreenChart(NewScreening(patient,sheetField),ScreenChartType.C,patient.PriProv,0,new List<SheetField> { sheetFieldOrig,sheetFieldOrig },
					new List<SheetField>());
				Assert.AreEqual(ProcStat.C,Procedures.GetOneProc(procedure.ProcNum,false).ProcStatus);
				ProcGroupItem procGroupItem=ProcGroupItems.Refresh(patient.PatNum).Single(x => x.ProcNum==procedure.ProcNum);
				StringAssert.Contains(Procedures.GetOneProc(procGroupItem.GroupNum,true).Note,"Sealant placed, synthetic.");
			}
			finally {
				procedureCode.DefaultNote=noteOld;
				ProcedureCodes.Update(procedureCode);
				Cache.Refresh(InvalidType.ProcCodes);
			}
		}

		///<summary>Procedures 10.</summary>
		[TestMethod]
		public void Hl7ToothRange_PrimaryAndInvalidTeethAreRefused() {
			Assert.AreEqual("",MessageParser.TryParseToothRange("3,4,14",out string toothRange));
			Assert.AreEqual("3,4,14",toothRange);
			StringAssert.Contains(MessageParser.TryParseToothRange("3,A",out toothRange),"A is a primary tooth number");
			Assert.AreEqual("",toothRange);
			StringAssert.Contains(MessageParser.TryParseToothRange("3,99",out toothRange),"99 is invalid");
		}

		///<summary>Procedures 16.</summary>
		[TestMethod]
		public void MaintenanceToothNums_CheckRecordsNoFix() {
			Patient patient=NewPatient("Dbm");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7370",ProcStat.TP,"",10);
			DataCore.NonQ("UPDATE procedurelog SET ToothNum='99' WHERE ProcNum="+POut.Long(procedure.ProcNum));
			string command="SELECT COUNT(*) FROM dbmlog WHERE FKey="+POut.Long(procedure.ProcNum)+" AND MethodName='ProcedurelogToothNums'";
			DatabaseMaintenances.ProcedurelogToothNums(false,DbmMode.Check);
			Assert.AreEqual("0",DataCore.GetTable(command).Rows[0][0].ToString());
			DatabaseMaintenances.ProcedurelogToothNums(false,DbmMode.Fix);
			Assert.AreEqual("1",DataCore.GetTable(command).Rows[0][0].ToString());
			Assert.AreEqual("1",Procedures.GetOneProc(procedure.ProcNum,false).ToothNum);
		}
		#endregion
	}
}
