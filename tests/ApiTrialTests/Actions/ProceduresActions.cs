// The procedures area (docs/specs/api-procedures.md; port note MA-ROUTE-PROC). First an ordinary day at the front desk, then the rest until every operation is called.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class ProceduresActions {
		private const string FILLING="D2392";
		private const string CROWN="D2740";
		private const string CLEANING="D1110";

		public static readonly TrialAction[] Actions=new[] {
			#region Treatment planned
			Make("The first treatment is planned",EnumPermType.None,Arrange,x => Plan(x,new ProcAddEntry { CodeNum=CodeNum(FILLING),ToothEntry="3",SurfEntry="MO" })),
			Make("Three teeth are added to the plan that is there",EnumPermType.None,ArrangePlanned,x => Plan(x,new ProcAddEntry { CodeNum=CodeNum(CROWN),ToothEntry="8,9" },
				new ProcAddEntry { CodeNum=CodeNum(FILLING),ToothEntry="14",SurfEntry="DO" })),
			#endregion Treatment planned

			#region The status, from the Chart
			Make("Set Complete in the Chart",EnumPermType.ProcComplCreate,ArrangePlanned,x => ChangeStatus(x,ProcStat.C,"procedurelog")),
			Make("Set Complete with insurance",EnumPermType.ProcComplCreate,ArrangeInsured,x => ChangeStatus(x,ProcStat.C,"procedurelog")),
			Make("Two are set complete at once",EnumPermType.ProcComplCreate,x => {
				ArrangePlanned(x);
				x.Keys["second"]=AddProcedure(x,CLEANING,"",ProcStat.TP,95);
			},x => ChangeStatus(x,ProcStat.C,"procedurelog","second")),
			Make("Set Existing Other",EnumPermType.None,ArrangePlanned,x => ChangeStatus(x,ProcStat.EO,"procedurelog")),
			Make("Set Existing Current",EnumPermType.None,ArrangePlanned,x => ChangeStatus(x,ProcStat.EC,"procedurelog")),
			MakeForOldRows("The status of an old row is changed",x => ChangeStatus(x,Procedures.GetOneProc(x.Keys["procedurelog"],false).ProcStatus==ProcStat.C ? ProcStat.EO : ProcStat.C,"procedurelog"),GetPatientGone("without a patient no chart shows it")),
			#endregion The status, from the Chart

			#region Edit Procedure
			Make("The claim note is written and the fee is changed",EnumPermType.None,ArrangePlanned,x => Edit(x,form => {
				Type(form,"textClaimNote","The old crown is broken.");//the note itself is typed in the Chart only
				Type(form,"textProcFee","1250.50");
			})),
			Make("Completed in Edit Procedure",EnumPermType.ProcComplCreate,ArrangePlanned,x => Edit(x,form => PickStatus(form,ProcStat.C))),
			Make("A completed one goes back to treatment planned",EnumPermType.ProcCompleteStatusEdit,ArrangeCompleted,x => Edit(x,form => PickStatus(form,ProcStat.TP))),
			new TrialAction("The claim note of one completed a month ago is changed",x => ArrangeCompleted(x,30),x => Edit(x,form => Type(form,"textClaimNote","A copy was sent."))) {
				Permission=EnumPermType.ProcCompleteNote,DaysAgo=30,ChangeBack=x => ChangeBack(x,"ClaimNote=''") },
			new TrialAction("The fee of one completed a month ago is changed",x => ArrangeCompleted(x,30),x => Edit(x,form => Type(form,"textProcFee","1150"))) {
				Permission=EnumPermType.ProcCompleteEdit,DaysAgo=30,ChangeBack=x => ChangeBack(x,"ProcFee=1200") },
			Make("A treatment planned one is deleted",EnumPermType.ProcDelete,ArrangePlanned,x => Edit(x,form => Press(form,"butDelete_Click"),false)),
			Make("A completed one is deleted",EnumPermType.ProcCompleteStatusEdit,ArrangeCompleted,x => Edit(x,form => Press(form,"butDelete_Click"),false)),
			Make("A cleaning is completed, and the recall moves",EnumPermType.ProcComplCreate,x => {
				Arrange(x);
				RecallRule.ArrangeTrigger();
				RecallRule.ArrangeDue(x.Keys["patient"]);
				x.Keys["procedurelog"]=AddProcedure(x,"D1110","",ProcStat.TP,95);
			},x => ChangeStatus(x,ProcStat.C,"procedurelog")),
			Make("A completed cleaning is deleted, and the recall moves back",EnumPermType.ProcCompleteStatusEdit,x => {
				Arrange(x);
				RecallRule.ArrangeTrigger();
				AddProcedure(x,"D1110","",ProcStat.C,95);
				string date=POut.Date(DateTime.Today.AddDays(-250));
				DataCore.NonQ("UPDATE procedurelog SET ProcDate="+date+",DateEntryC="+date+",DateComplete="+date+" WHERE PatNum="+POut.Long(x.Keys["patient"]));
				x.Keys["procedurelog"]=AddProcedure(x,"D1110","",ProcStat.C,95);
				ServedBefore.SynchRecalls(x.Keys["patient"]);
			},x => Edit(x,form => Press(form,"butDelete_Click"),false)),
			new TrialAction("Edit Procedure is cancelled",ArrangePlanned,x => Edit(x,form => Type(form,"textClaimNote","Not to be kept."),false)) { ChangesNothing="Cancel is pressed" },
			MakeForOldRows("The fee of an old row is changed",x => Edit(x,form => {
				try {
					//Another fee each time: one row is of several old kinds, and comes more than once.
					Type(form,"textProcFee",(Procedures.GetOneProc(x.Keys["procedurelog"],false).ProcFee+1.3).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture));
				}
				catch(ControlIsOffException) {
					x.Say("The fee cannot be typed, the claim note",true);
					Type(form,"textClaimNote",Get<Control>(form,"textClaimNote").Text+"A copy was sent. ");
				}
			}),
				new Dictionary<long,string>(GetPatientGone("without a patient no window opens it")) {
					{ 7000401,"a deleted procedure shows only in audit mode, where nothing opens" },
					{ 7001916,"a group note opens in a window of its own" },
				}),
			//Surfaces that a crown has not are left from another program or another code. On a claim nobody may change them, and to tidy them would be a change.
			new TrialAction("A crown on a claim has surfaces, and its claim note is changed",x => ArrangeOddSurface(x,"MO"),x => Edit(x,form => Type(form,"textClaimNote","A copy was sent."))) { User=TrialUser.Administrator },
			new TrialAction("A crown on a claim has surfaces in an odd order, and its claim note is changed",x => ArrangeOddSurface(x,"OMX"),x => Edit(x,form => Type(form,"textClaimNote","A copy was sent.")))
				{ User=TrialUser.Administrator },
			#endregion Edit Procedure
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two complete the same procedure",ArrangePlanned,Complete,Complete,x => {
				Procedure procedure=Procedures.GetOneProc(x.Keys["procedurelog"],false);
				x.Say("Status",procedure.ProcStatus);
				x.Say("Balance",Patients.GetPat(x.Keys["patient"]).EstBalance);
			}) { Permission=EnumPermType.ProcComplCreate },
		};

		#region Rows
		///<summary>The old rows whose patient is gone, each with why it is left out.</summary>
		private static Dictionary<long,string> GetPatientGone(string because) {
			return new long[] { 7000305,7003301,7003302 }.ToDictionary(x => x,x => because);
		}

		private static TrialAction Make(string name,EnumPermType permission,Action<TrialContext> arrange,Action<TrialContext> act) {
			return new TrialAction(name,arrange,act) { Permission=permission };
		}

		private static TrialAction MakeForOldRows(string name,Action<TrialContext> act,Dictionary<long,string>? dictLeftOut=null) {
			TrialAction trialAction=new TrialAction(name,x => {
				PrefT.UpdateBool(PrefName.AllowSettingProcsComplete,true);
				x.Keys["patient"]=Procedures.GetOneProc(x.Keys["procedurelog"],false).PatNum;
			},act) { KindsOf="procedurelog" };
			foreach(KeyValuePair<long,string> pair in dictLeftOut??new Dictionary<long,string>()) {
				trialAction.RowsLeftOut.Add(pair.Key,pair.Value);
			}
			return trialAction;
		}

		private static void Arrange(TrialContext trialContext) {
			PrefT.UpdateBool(PrefName.AllowSettingProcsComplete,true);
			trialContext.Keys["patient"]=Rows.NewPatient().PatNum;
		}

		private static void ArrangePlanned(TrialContext trialContext) {
			Arrange(trialContext);
			trialContext.Keys["procedurelog"]=AddProcedure(trialContext,CROWN,"3",ProcStat.TP,1200);
			TreatPlanT.CreateTreatPlan(trialContext.Keys["patient"],listProcedures:new List<Procedure> { Procedures.GetOneProc(trialContext.Keys["procedurelog"],false) });
		}

		private static void ArrangeOddSurface(TrialContext trialContext,string surf) {
			ClaimsWindows.ArrangeSent(trialContext);
			trialContext.Keys["procedurelog"]=trialContext.Keys["crown"];
			DataCore.NonQ("UPDATE procedurelog SET Surf='"+POut.String(surf)+"' WHERE ProcNum="+POut.Long(trialContext.Keys["crown"]));
		}

		private static void ArrangeCompleted(TrialContext trialContext) {
			Arrange(trialContext);
			trialContext.Keys["procedurelog"]=AddProcedure(trialContext,CROWN,"3",ProcStat.C,1200);
		}

		private static void ArrangeCompleted(TrialContext trialContext,int daysAgo) {
			ArrangeCompleted(trialContext);
			string date=POut.Date(DateTime.Today.AddDays(-daysAgo));
			DataCore.NonQ("UPDATE procedurelog SET ProcDate="+date+",DateEntryC="+date+",DateComplete="+date+" WHERE ProcNum="+POut.Long(trialContext.Keys["procedurelog"]));
		}

		private static void ChangeBack(TrialContext trialContext,string assignment) {
			DataCore.NonQ("UPDATE procedurelog SET "+assignment+" WHERE ProcNum="+POut.Long(trialContext.Keys["procedurelog"]));
		}

		private static void ArrangeInsured(TrialContext trialContext) {
			ArrangePlanned(trialContext);
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Example Carrier");
			BenefitT.CreatePercentForProc(insuranceInfo.PriInsPlan.PlanNum,CodeNum(CROWN),50);
			ProcedureT.ComputeEstimates(patient,insuranceInfo.ListPatPlans,insuranceInfo.ListInsPlans,insuranceInfo.ListInsSubs,
				Benefits.Refresh(insuranceInfo.ListPatPlans,insuranceInfo.ListInsSubs));
		}

		private static long AddProcedure(TrialContext trialContext,string procCode,string tooth,ProcStat procStat,double fee) {
			return ProcedureT.CreateProcedure(Patients.GetPat(trialContext.Keys["patient"]),procCode,procStat,tooth,fee).ProcNum;
		}

		private static long CodeNum(string procCode) {
			return ProcedureCodes.GetCodeNum(procCode);
		}
		#endregion Rows

		#region Clicks
		///<summary>Add Procedures of the Treatment Plan module.</summary>
		private static void Plan(TrialContext trialContext,params ProcAddEntry[] arrayEntries) {
			TreatPlan? treatPlan=TreatPlans.GetActiveForPat(trialContext.Keys["patient"]);
			ProcAddResult procAddResult=ProcAddHelper.AddToActivePlan(trialContext.Keys["patient"],treatPlan?.TreatPlanNum??0,arrayEntries.ToList(),0,DateTime.Today,x => {
				trialContext.Say("Asked",x.Text);
				return "Yes";
			});
			trialContext.Say("A new plan",procAddResult.IsTreatPlanCreated);
			procAddResult.ListProcedures.ForEach(x => trialContext.SayKey("Added","procedurelog",x.ProcNum));
		}

		///<summary>The Chart's right-click menu.</summary>
		private static void ChangeStatus(TrialContext trialContext,ProcStat procStat,params string[] arrayNames) {
			PatientData patientData=new PatientData();
			patientData.SetPatNum(trialContext.Keys["patient"]);
			patientData.FillIfNeeded(EnumPdTable.Patient,EnumPdTable.InsSub,EnumPdTable.InsPlan,EnumPdTable.PatPlan,EnumPdTable.Benefit,EnumPdTable.ClaimProc,EnumPdTable.ClaimProcHist,
				EnumPdTable.Appointment,EnumPdTable.Procedure);
			ChartProcStatusUi chartProcStatusUi=new ChartProcStatusUi(null);
			List<long> listProcNums=arrayNames.Select(x => trialContext.Keys[x]).ToList();
			foreach(long procNum in listProcNums) {
				Procedure procedure=Procedures.GetOneProc(procNum,false);
				if(!ProcStatusChange.CanChange(patientData,procStat,procNum,ProcedureCodes.GetStringProcCode(procedure.CodeNum,doThrowIfMissing:false),procedure.CodeNum,DateTime.Today,true,false,chartProcStatusUi)) {
					trialContext.Say("Can be changed",false);
					return;
				}
			}
			ProcStatusChange.Change(patientData,listProcNums,procStat,DateTime.Today,chartProcStatusUi);
		}

		///<summary>Edit Procedure, opened on the arranged procedure. isSaved: Save is pressed at the end; without it the window is closed.</summary>
		///<summary>Whoever comes second hears it: that it is complete already, or, when both had read it before, that it was changed on another computer. Which of the two is chance.</summary>
		private static void Complete(TrialContext trialContext) {
			bool isTold=false;
			try {
				ChangeStatus(trialContext,ProcStat.C,"procedurelog");
			}
			catch(CodeBase.ODException) {
				isTold=true;
			}
			if(isTold || trialContext.Said.Remove("Can be changed: False")) {
				trialContext.Said.Clear();
				trialContext.Say("Heard that somebody else was first",true);
			}
		}

		private static void Edit(TrialContext trialContext,Action<Form> action,bool isSaved=true) {
			trialContext.Windows[nameof(FormProcEdit)]=form => {
				action(form);
				if(isSaved) {
					Press(form,"butSave_Click");
				}
			};
			long patNum=trialContext.Keys["patient"];
			using FormProcEdit formProcEdit=new FormProcEdit(Procedures.GetOneProc(trialContext.Keys["procedurelog"],true),Patients.GetPat(patNum),Patients.GetFamily(patNum));
			trialContext.Say("Closed with",formProcEdit.ShowDialog());
		}

		private static void PickStatus(Form form,ProcStat procStat) {
			Get<OpenPmsDental.UI.ComboBox>(form,"comboProcStatus").SetSelectedEnum(procStat);
			Press(form,"comboProcStatus_SelectionChangeCommitted");
		}
		#endregion Clicks
	}
}
