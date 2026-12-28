// The recalls area (docs/port-notes/SP-RECALL.md), which only the API writes in every build: the direct side does what the program did before (ServedBefore, RecallsServedBefore).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Crud;
using UnitTestsCore;

namespace ApiTrialTests.Actions {
	public static class RecallsActions {
		internal const string CLEANING="D1110";
		private const string PERIO="D4910";
		private const string XRAYS="D0274";

		public static readonly TrialAction[] Actions=new[] {
			#region After a procedure or an appointment
			Make("The first cleaning is completed",x => ArrangeCleaning(x),Synch),
			Make("A cleaning is completed, and the next one is scheduled",x => {
				ArrangeCleaning(x);
				AddAppointment(x,CLEANING,30);
			},Synch),
			Make("A newer cleaning is completed",x => {
				ArrangeCleaning(x);
				AddRecall(x,RecallTypes.ProphyType,200);
			},Synch),
			Make("A newer cleaning is completed, and the due date was set by hand",x => {
				ArrangeCleaning(x);
				AddRecall(x,RecallTypes.ProphyType,200,recall => recall.DateDue=DateTime.Today.AddDays(90));
			},Synch),
			Make("A cleaning is completed, and the recall is disabled",x => {
				ArrangeCleaning(x);
				AddRecall(x,RecallTypes.ProphyType,200,recall => recall.IsDisabled=true);
			},Synch),
			Make("A cleaning is completed, and the recall waits until a day",x => {
				ArrangeCleaning(x);
				AddRecall(x,RecallTypes.ProphyType,200,recall => recall.DisableUntilDate=DateTime.Today.AddDays(20));
			},Synch),
			Make("X-rays are completed that have a recall of their own",x => {
				ArrangeCleaning(x,XRAYS);
				AddRecall(x,RecallTypes.ProphyType,200);
			},Synch),
			Make("The cleaning of a recall was deleted, and the X-rays are left",x => {
				ArrangeCleaning(x,XRAYS);
				AddRecall(x,RecallTypes.ProphyType,10);
				AddRecall(x,GetTypeXrays(),5);
			},Synch),
			Make("Periodontal maintenance is completed, with the switch off",x => {
				ArrangeCleaning(x,PERIO);
				AddRecall(x,RecallTypes.ProphyType,200);
			},Synch),
			Make("Periodontal maintenance is completed, with the switch on",x => {
				ArrangeCleaning(x,PERIO,isSwitchOn:true);
				AddRecall(x,RecallTypes.ProphyType,200);
			},Synch),
			Make("The first recall is for periodontal maintenance, with the switch on",x => ArrangeCleaning(x,PERIO,isSwitchOn:true),Synch),
			Make("A cleaning is completed for a perio patient, with the switch on",x => {
				ArrangeCleaning(x,isSwitchOn:true);
				AddRecall(x,RecallTypes.PerioType,200);
			},Synch),
			new TrialAction("A cleaning is completed for a patient who has left",x => {
				ArrangeCleaning(x);
				DataCore.NonQ("UPDATE patient SET PatStatus="+POut.Int((int)PatientStatus.Inactive)+" WHERE PatNum="+POut.Long(x.Keys["patient"]));
			},x => {
				Synch(x);
				x.Say("Recalls",Recalls.GetList(x.Keys["patient"]).Count);
			}) { Permission=EnumPermType.FamilyModule,ChangesNothing="only active patients get recalls" },
			Make("An appointment for a cleaning is made",x => {
				ArrangeCleaning(x,"");
				AddRecall(x,RecallTypes.ProphyType,200);
				AddAppointment(x,CLEANING,30);
			},SynchScheduled),
			Make("The appointment for the cleaning is broken",x => {
				ArrangeCleaning(x,"");
				AddRecall(x,RecallTypes.ProphyType,200,recall => recall.DateScheduled=DateTime.Today.AddDays(30));
			},SynchScheduled),
			new TrialAction("The recalls of an old row's patient follow a change",x => {
				ArrangeTypes(false);
				x.Keys["patient"]=RecallCrud.SelectOne(x.Keys["recall"]).PatNum;
				AddCompleted(x,CLEANING);
			},x => {
				Synch(x);
				x.Say("Recalls",Recalls.GetList(x.Keys["patient"]).Count);
			}) { Permission=EnumPermType.FamilyModule,KindsOf="recall",ChangesNothing="the recall is of another type than the cleaning, or as it has to be",RowsLeftOut={ { 7000302,"its patient is gone, so nobody can open it" } } },
			#endregion After a procedure or an appointment
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two procedures are completed at once, each with its recall",x => {
				ArrangeCleaning(x);
				AddCompleted(x,XRAYS);
			},Synch,Synch,x => {
				foreach(IGrouping<long,Recall> recalls in Recalls.GetList(x.Keys["patient"]).GroupBy(y => y.RecallTypeNum).OrderBy(y => y.Key)) {
					x.Say("Recalls of "+RecallTypes.GetDescription(recalls.Key),recalls.Count()+", due "+recalls.First().DateDue.ToString("yyyy-MM-dd"));
				}
			}) { Permission=EnumPermType.FamilyModule },
		};

		private static TrialAction Make(string name,Action<TrialContext> arrange,Action<TrialContext> act) {
			return new TrialAction(name,arrange,act) { Permission=EnumPermType.FamilyModule };
		}

		///<summary>What follows each write of a completed procedure.</summary>
		internal static void Synch(TrialContext trialContext) {
			Recalls.SynchAsync(trialContext.Keys["patient"]).GetAwaiter().GetResult();//through the API it runs in the background
			ServedBefore.SynchRecalls(trialContext.Keys["patient"]);
		}

		///<summary>What follows a write of an appointment.</summary>
		private static void SynchScheduled(TrialContext trialContext) {
			Recalls.SynchScheduledApptFull(trialContext.Keys["patient"]);
			ServedBefore.SynchRecallsScheduled(trialContext.Keys["patient"]);
		}

		#region Rows
		///<summary>The triggers that a practice has: the start's own types have only codes that no practice completes. isSwitchOn: Setup, Recall Types, the automatic switch.</summary>
		public static void ArrangeTypes(bool isSwitchOn) {
			DataCore.NonQ("DELETE FROM recalltrigger WHERE NOT EXISTS (SELECT * FROM procedurecode WHERE procedurecode.CodeNum=recalltrigger.CodeNum)");//Edit Recall Type does not open with one
			AddTrigger(RecallTypes.ProphyType,CLEANING);
			AddTrigger(RecallTypes.PerioType,PERIO);
			AddTrigger(GetTypeXrays(),XRAYS);
			RecallTriggers.RefreshCache();
			DataCore.NonQ("DELETE FROM forksetting WHERE SettingKey='"+RecallProphyPerioSwitch.KEY_NAME+"'");
			if(isSwitchOn) {
				DataCore.NonQ("INSERT INTO forksetting (SettingKey,SettingValue) VALUES ('"+RecallProphyPerioSwitch.KEY_NAME+"','1')");
			}
			ForkSettings.GetTableFromCache(true);
		}

		private static long GetTypeXrays() {
			return RecallTypes.GetDeepCopy().Where(x => !RecallTypes.IsSpecialRecallType(x.RecallTypeNum) && x.DefaultInterval.ToInt()!=0).Min(x => x.RecallTypeNum);
		}

		private static void AddTrigger(long recallTypeNum,string procCode) {
			long codeNum=ProcedureCodes.GetCodeNum(procCode);
			if(DataCore.GetTable("SELECT RecallTriggerNum FROM recalltrigger WHERE RecallTypeNum="+POut.Long(recallTypeNum)+" AND CodeNum="+POut.Long(codeNum)).Rows.Count==0) {
				RecallTriggerCrud.Insert(new RecallTrigger { RecallTypeNum=recallTypeNum,CodeNum=codeNum });
			}
		}

		///<summary>A patient, and the procedure completed today; "" for none.</summary>
		internal static void ArrangeCleaning(TrialContext trialContext,string procCode=CLEANING,bool isSwitchOn=false) {
			ArrangeTypes(isSwitchOn);
			trialContext.Keys["patient"]=Rows.NewPatient().PatNum;
			if(procCode!="") {
				AddCompleted(trialContext,procCode);
			}
		}

		internal static void AddCompleted(TrialContext trialContext,string procCode,int daysAgo=0) {
			ProcedureT.CreateProcedure(Patients.GetPat(trialContext.Keys["patient"]),procCode,ProcStat.C,"",95,DateTime.Today.AddDays(-daysAgo));
		}

		///<summary>A recall as it was before, with a status and a note; daysAgo: its previous date.</summary>
		internal static void AddRecall(TrialContext trialContext,long recallTypeNum,int daysAgo,Action<Recall>? change=null) {
			DateTime dateDue=DateTime.Today.AddDays(-daysAgo).AddMonths(6);
			Recall recall=new Recall { PatNum=trialContext.Keys["patient"],RecallTypeNum=recallTypeNum,RecallInterval=new Interval(1,0,6,0),DatePrevious=DateTime.Today.AddDays(-daysAgo),
				DateDueCalc=dateDue,DateDue=dateDue,Note="Called twice.",RecallStatus=Defs.GetDefsForCategory(DefCat.RecallUnschedStatus,true).First().DefNum };
			change?.Invoke(recall);
			trialContext.Keys["recall"]=RecallCrud.Insert(recall);
		}

		private static void AddAppointment(TrialContext trialContext,string procCode,int inDays) {
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(inDays).AddHours(9),Rows.GetOperatory().OperatoryNum,patient.PriProv,clinicNum:Rows.CLINIC);
			Procedure procedure=ProcedureT.CreateProcedure(patient,procCode,ProcStat.TP,"",95);
			DataCore.NonQ("UPDATE procedurelog SET AptNum="+POut.Long(appointment.AptNum)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
			trialContext.Keys["appointment"]=appointment.AptNum;
		}
		#endregion Rows
	}
}
