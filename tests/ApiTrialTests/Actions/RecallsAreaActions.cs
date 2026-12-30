// The recalls that staff change by hand, the recall types and Recall Sync (docs/port-notes/SP-RECALL.md); what follows a procedure or an appointment is in RecallsActions.
// The business methods still write a recall and a recall type directly. What they no longer do without the API is Open Dental's code of the last version of this program that had it (the commit
// before 06bd03a74): Recalls.UpdateStatus (now UpdateStatuses), Recalls.UpdateDefaultIntervalForPatients, Recalls.DeleteAllOfType, FormRecallsPat.butPerio_Click and the two checks of DatabaseMaintenances.
// The lines of the audit trail have the API's words, as the port note says.
/*=============================================================================================================
Open Dental GPL license Copyright (C) 2003  Jordan Sparks, DMD.  http://www.open-dent.com,  www.docsparks.com
See header in FormOpenDental.cs for complete text.  Redistributions must retain this text.
===============================================================================================================*/
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Crud;
using static ApiTrialTests.Actions.RecallsActions;
using static ApiTrialTests.WindowParts;
using Recall=OpenPmsDentalBusiness.Recall;
using RecallType=OpenPmsDentalBusiness.RecallType;
using RecallTrigger=OpenPmsDentalBusiness.RecallTrigger;
using Interval=OpenPmsDentalBusiness.Interval;

namespace ApiTrialTests.Actions {
	public static class RecallsAreaActions {
		private const string MANUAL="Trial manual type";

		public static readonly TrialAction[] Actions=new[] {
			#region The recalls of a patient
			new TrialAction("A recall is changed in Edit Recall",x => ArrangeRecall(x),x => EditRecall(x,GetRecall(x),false,form => {
				Type(form,"textDateDue",DateTime.Today.AddDays(45).ToShortDateString());
				Type(form,"textMonths","4");
				Type(form,"textNote","Mornings only.\r\nBring the form.");
				Get<OpenPmsDental.UI.CheckBox>(form,"checkASAP").Checked=true;
			})) { Permission=EnumPermType.FamilyModule },
			new TrialAction("The note of an old recall is changed in Edit Recall",x => x.Keys["patient"]=GetRecall(x).PatNum,x => EditRecall(x,GetRecall(x),false,form => Type(form,"textNote","Another note"))) {
				Permission=EnumPermType.FamilyModule,KindsOf="recall",RowsLeftOut={ { 7000302,"its patient is gone, so nobody can open it" } } },
			new TrialAction("A recall is disabled until a day and a balance",x => ArrangeRecall(x),x => EditRecall(x,GetRecall(x),false,form => {
				Type(form,"textDisableDate",DateTime.Today.AddDays(90).ToShortDateString());
				Type(form,"textBalance","25.50");
			})) { Permission=EnumPermType.FamilyModule },
			new TrialAction("A recall is disabled",x => ArrangeRecall(x),x => EditRecall(x,GetRecall(x),false,form => {
				Get<OpenPmsDental.UI.CheckBox>(form,"checkIsDisabled").Checked=true;
				Press(form,"checkIsDisabled_Click");
			})) { Permission=EnumPermType.FamilyModule },
			new TrialAction("A recall of a type without triggers is added",x => {
				ArrangeCleaning(x);
				ArrangeManualType(x);
			},x => EditRecall(x,new Recall { PatNum=x.Keys["patient"],RecallInterval=new Interval(0,0,6,0) },true,form => {
				Get<OpenPmsDental.UI.ComboBox>(form,"comboType").SelectedIndex=RecallTypes.GetDeepCopy().FindIndex(y => y.RecallTypeNum==x.Keys["recalltype"]);
				Press(form,"comboType_SelectionChangeCommitted");
			})) { Permission=EnumPermType.FamilyModule },
			new TrialAction("A recall is deleted",x => ArrangeRecall(x),x => EditRecall(x,GetRecall(x),false,form => { },"butDelete_Click")) { Permission=EnumPermType.FamilyModule },
			new TrialAction("Set Perio in Recalls for Patient",x => ArrangeRecall(x),SetPerio) { Permission=EnumPermType.FamilyModule },
			new TrialAction("Set Prophy in Recalls for Patient",x => ArrangeRecall(x,RecallTypes.PerioType),SetPerio) { Permission=EnumPermType.FamilyModule },
			new TrialAction("Set Perio for a patient without a recall",x => ArrangeCleaning(x,""),SetPerio) { Permission=EnumPermType.FamilyModule },
			new TrialAction("The Recall List sets a status",x => ArrangeRecall(x),x => SetStatus(x,GetStatus(1))) { Permission=EnumPermType.AppointmentsModule },
			new TrialAction("A text went out for a recall that was e-mailed",x => {
				SetStatusPreferences();
				ArrangeRecall(x,0,recall => recall.RecallStatus=GetStatus(0));
			},x => SetStatus(x,GetStatus(1))) { Permission=EnumPermType.AppointmentsModule },
			new TrialAction("A text failed for a recall that was e-mailed",x => {
				SetStatusPreferences();
				ArrangeRecall(x,0,recall => recall.RecallStatus=GetStatus(0));
			},x => SetStatus(x,0)) { Permission=EnumPermType.AppointmentsModule,ChangesNothing="the e-mail did go out, so its status stays" },
			new TrialAction("The ASAP List takes a recall off",x => ArrangeRecall(x,0,recall => recall.Priority=RecallPriority.ASAP),x => {
				Recall recall=GetRecall(x);
				recall.Priority=RecallPriority.Normal;
				Recalls.Update(recall);
				Log(recall.PatNum,"Recall edited from the API.");
			}) { Permission=EnumPermType.AppointmentsModule },
			//With Patients through the API every status is saved there with its recalls (the actions of Patients), so the program asks for this operation only in a build without that area.
			new TrialAction("The recalls of a patient who left are disabled",x => ArrangeRecall(x),x => ApplyStatus(x,PatientStatus.Patient,PatientStatus.Inactive)) { Permission=EnumPermType.PatientEdit },
			new TrialAction("The recalls of a patient who came back are enabled",x => ArrangeRecall(x,0,recall => {
				recall.IsDisabled=true;
				recall.DateDue=DateTime.MinValue;
			}),x => ApplyStatus(x,PatientStatus.Inactive,PatientStatus.Patient)) { Permission=EnumPermType.PatientEdit },
			new TrialAction("The note of an old recall is changed",x => { },x => {
				Recall recall=GetRecall(x);
				x.Keys["patient"]=recall.PatNum;
				recall.Note="Another note";
				Recalls.Update(recall);
				Log(recall.PatNum,"Recall edited from the API.");
			}) { Permission=EnumPermType.FamilyModule,KindsOf="recall",User=TrialUser.Administrator },
			#endregion The recalls of a patient

			#region Recall types
			Setup("A recall type is added",x => ArrangeTypes(false),x => EditType(x,new RecallType { IsNew=true },form => {
				Type(form,"textDescription","Trial fluoride");
				Type(form,"textMonths","6");
				Type(form,"textPattern","/X/");
				AddTrigger(form,"D1206");
				AddTrigger(form,"D1208");
			})),
			Setup("The interval of a recall type is changed, for the patients too",x => {
				ArrangeRecall(x);
				x.Keys["byhand"]=AddRecallOf(x,recall => recall.DateDue=DateTime.Today.AddDays(12));
				x.Keys["other"]=AddRecallOf(x,recall => recall.RecallInterval=new Interval(0,0,3,0));
			},x => EditType(x,GetType(RecallTypes.ProphyType),form => Type(form,"textMonths","5"))),
			Setup("A trigger is taken from a recall type",x => ArrangeTypes(false),x => EditType(x,GetType(RecallTypes.ProphyType),form => {
				List<RecallTrigger> listRecallTriggers=Get<List<RecallTrigger>>(form,"_listRecallTriggers");
				listRecallTriggers.RemoveAt(0);
				AddTrigger(form,"D1120");
				Press(form,"FillTriggers");
			})),
			Setup("All recalls of a type without triggers are deleted",x => {
				ArrangeCleaning(x);
				ArrangeManualType(x);
				AddRecall(x,x.Keys["recalltype"],30);
				AddRecall(x,x.Keys["recalltype"],60);
			},x => EditType(x,GetType(x.Keys["recalltype"]),form => { },"butDelete_Click")),
			Setup("The automatic switch between Prophy and Perio is turned on",x => ArrangeTypes(false),x => {
				if(PatientCalls.IsDirect()) {
					x.Say("Was",PIn.Bool(ForkSettings.GetCachedOrDefault(RecallProphyPerioSwitch.KEY_NAME,"0")));
					ForkSettings.Save(new List<ForkSetting> { new ForkSetting { SettingKey=RecallProphyPerioSwitch.KEY_NAME,SettingValue="1" } },EnumPermType.Setup,"");
					return;
				}
				x.Say("Was",ApiRecalls.GetSwitchProphyPerio());
				ApiRecalls.SaveSwitchProphyPerio(true);
			}),
			#endregion Recall types

			#region Recall Sync and Database Maintenance
			Setup("Recall Sync for all patients",x => ArrangeCleaning(x),SynchAll),
			Setup("Recalls whose recall type is gone",x => {
				ArrangeRecall(x);
				DataCore.NonQ("UPDATE recall SET RecallTypeNum=6999999 WHERE RecallNum="+POut.Long(x.Keys["recall"]));
			},x => Repair(x,DatabaseMaintenances.RecallsWithInvalidRecallType,DatabaseMaintenances.GetLogRecallsWithInvalidRecallType,FixTypes)),
			Setup("Recall triggers whose procedure code is gone",x => {
				ArrangeTypes(false);
				RecallTriggerCrud.Insert(new RecallTrigger { RecallTypeNum=RecallTypes.ProphyType,CodeNum=6999999 });
			},x => Repair(x,DatabaseMaintenances.RecallTriggerDeleteBadCodeNum,DatabaseMaintenances.GetLogRecallTriggerDeleteBadCodeNum,FixTriggers)),
			#endregion Recall Sync and Database Maintenance
		};

		private static TrialAction Setup(string name,Action<TrialContext> arrange,Action<TrialContext> act) {
			return new TrialAction(name,arrange,act) { Permission=EnumPermType.Setup,User=TrialUser.Administrator };
		}

		#region Rows
		///<summary>A patient whose cleaning was a while ago, and its recall. recallTypeNum: 0 for Prophy.</summary>
		private static void ArrangeRecall(TrialContext trialContext,long recallTypeNum=0,Action<Recall>? change=null) {
			ArrangeCleaning(trialContext,"");
			AddCompleted(trialContext,CLEANING,100);
			AddRecall(trialContext,recallTypeNum==0 ? RecallTypes.ProphyType : recallTypeNum,100,change);
		}

		private static long AddRecallOf(TrialContext trialContext,Action<Recall> change) {
			long patNum=trialContext.Keys["patient"];
			long recallNum=trialContext.Keys["recall"];
			trialContext.Keys["patient"]=Rows.NewPatient("Another","Chris").PatNum;
			AddRecall(trialContext,RecallTypes.ProphyType,100,change);
			long recallNumNew=trialContext.Keys["recall"];
			trialContext.Keys["patient"]=patNum;
			trialContext.Keys["recall"]=recallNum;
			return recallNumNew;
		}

		private static void ArrangeManualType(TrialContext trialContext) {
			trialContext.Keys["recalltype"]=RecallTypeCrud.Insert(new RecallType { Description=MANUAL,DefaultInterval=new Interval(0,0,2,0),TimePattern="",Procedures="" });
			RecallTypes.RefreshCache();
		}

		private static long GetStatus(int index) {
			return Defs.GetDefsForCategory(DefCat.RecallUnschedStatus,true)[index].DefNum;
		}

		private static void SetStatusPreferences() {
			Prefs.UpdateLong(PrefName.RecallStatusEmailed,GetStatus(0));
			Prefs.UpdateLong(PrefName.RecallStatusTexted,GetStatus(1));
			Prefs.UpdateLong(PrefName.RecallStatusEmailedTexted,GetStatus(2));
			Prefs.RefreshCache();
		}

		private static Recall GetRecall(TrialContext trialContext) {
			return Recalls.GetRecall(trialContext.Keys["recall"]);
		}

		private static RecallType GetType(long recallTypeNum) {
			return RecallTypes.GetDeepCopy().Single(x => x.RecallTypeNum==recallTypeNum);
		}
		#endregion Rows

		#region As before
		///<summary>What the API writes in the audit trail with a recall's save.</summary>
		private static void Log(long patNum,string text) {
			if(PatientCalls.IsDirect()) {
				SecurityLogs.MakeLogEntry(EnumPermType.RecallEdit,patNum,text);
			}
		}

		private static void SetStatus(TrialContext trialContext,long newStatus) {
			Recalls.UpdateStatuses(new List<long> { trialContext.Keys["recall"] },newStatus);
			if(PatientCalls.IsDirect()) {
				UpdateStatus(GetRecall(trialContext),newStatus);
			}
			trialContext.Say("Status",Defs.GetName(DefCat.RecallUnschedStatus,GetRecall(trialContext).RecallStatus));
		}

		private static void UpdateStatus(Recall recall,long newStatus) {
			long statusEmailed=PrefC.GetLong(PrefName.RecallStatusEmailed);
			long statusTexted=PrefC.GetLong(PrefName.RecallStatusTexted);
			long statusTextedEmailed=PrefC.GetLong(PrefName.RecallStatusEmailedTexted);
			if(newStatus==recall.RecallStatus) {
				return;//No update required.
			}
			if(new[] { statusEmailed,statusTexted,statusTextedEmailed,0 }.Contains(newStatus)) {
				if(recall.RecallStatus==statusTextedEmailed || newStatus==0 && recall.RecallStatus==statusEmailed) {
					return;//Already both; or the text failed, but the e-mail was successful.
				}
				if(newStatus==statusEmailed && recall.RecallStatus==statusTexted || newStatus==statusTexted && recall.RecallStatus==statusEmailed) {
					newStatus=statusTextedEmailed;
				}
			}
			DataCore.NonQ("UPDATE recall SET RecallStatus="+POut.Long(newStatus)+" WHERE RecallNum="+POut.Long(recall.RecallNum));
		}

		///<summary>Patients.UpdateRecalls for a patient who is a patient again.</summary>
		private static void EnableRecalls(long patNum,string sender) {
			if(!PatientCalls.IsDirect()) {
				return;
			}
			foreach(Recall recall in RecallCrud.SelectMany("SELECT * FROM recall WHERE PatNum="+POut.Long(patNum))) {
				if(recall.IsDisabled) {
					recall.IsDisabled=false;
					RecallCrud.Update(recall);
					Log(patNum,"Recall re-enabled from the "+sender+".");
				}
			}
			ServedBefore.SynchRecalls(patNum);
		}

		private static int FixTypes(bool isFix,out int numFound) {
			List<long> listRecallTypeNums=DataCore.GetTable("SELECT recall.RecallTypeNum FROM recall LEFT JOIN recalltype ON recalltype.RecallTypeNum=recall.RecallTypeNum WHERE recalltype.RecallTypeNum IS NULL")
				.Rows.Cast<DataRow>().Select(x => PIn.Long(x[0].ToString())).ToList();
			numFound=listRecallTypeNums.Count;
			if(!isFix) {
				return 0;
			}
			listRecallTypeNums=listRecallTypeNums.Distinct().ToList();
			for(int i=0;i<listRecallTypeNums.Count;i++) {
				DataCore.NonQ("INSERT INTO recalltype (RecallTypeNum,Description,DefaultInterval,TimePattern,Procedures) VALUES ("+POut.Long(listRecallTypeNums[i])+",'Temporary Recall "+POut.Int(i+1)
					+"',0,'','')");
			}
			if(listRecallTypeNums.Count>0) {
				Signalods.SetInvalid(InvalidType.RecallTypes);
			}
			return listRecallTypeNums.Count;
		}

		private static int FixTriggers(bool isFix,out int numFound) {
			numFound=PIn.Int(DataCore.GetTable("SELECT COUNT(*) FROM recalltrigger WHERE NOT EXISTS (SELECT * FROM procedurecode WHERE procedurecode.CodeNum=recalltrigger.CodeNum)").Rows[0][0].ToString());
			if(!isFix) {
				return 0;
			}
			DataCore.NonQ("DELETE FROM recalltrigger WHERE NOT EXISTS (SELECT * FROM procedurecode WHERE procedurecode.CodeNum=recalltrigger.CodeNum)");
			if(numFound>0) {
				Signalods.SetInvalid(InvalidType.RecallTypes);
			}
			return numFound;
		}
		#endregion As before

		#region Clicks
		///<summary>What follows a new status that is saved already.</summary>
		private static void ApplyStatus(TrialContext trialContext,PatientStatus patientStatusOld,PatientStatus patientStatus) {
			const string sender="Family Module";
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			DataCore.NonQ("UPDATE patient SET PatStatus="+POut.Int((int)patientStatus)+" WHERE PatNum="+POut.Long(patient.PatNum));
			Patient patientOld=patient.Copy();
			patientOld.PatStatus=patientStatusOld;
			patient.PatStatus=patientStatus;
			Patients.UpdateRecalls(patient,patientOld,sender);
			if(patientStatus==PatientStatus.Patient) {
				EnableRecalls(patient.PatNum,sender);
			}
			else {
				ServedBefore.DisableRecalls(patient,sender);
			}
		}

		///<summary>Edit Recall, then the sync that Recalls for Patient asks for when it is closed.</summary>
		private static void EditRecall(TrialContext trialContext,Recall recall,bool isNew,Action<Form> action,string close="butSave_Click") {
			trialContext.Windows[nameof(FormRecallEdit)]=form => {
				action(form);
				Press(form,close);
			};
			using FormRecallEdit formRecallEdit=new FormRecallEdit { RecallCur=recall,IsNew=isNew };
			DialogResult dialogResult=formRecallEdit.ShowDialog();
			trialContext.Say("Closed with",dialogResult);
			if(dialogResult==DialogResult.OK) {
				Log(recall.PatNum,close=="butDelete_Click" ? "Recall deleted with type '"+RecallTypes.GetSpecialTypeStr(recall.RecallTypeNum)+"' and interval '"+recall.RecallInterval+"'"
					: isNew ? "Recall added from the API." : "Recall edited from the API.");
			}
			Synch(trialContext);
		}

		///<summary>The button Set Perio or Set Prophy.</summary>
		private static void SetPerio(TrialContext trialContext) {
			long patNum=trialContext.Keys["patient"];
			if(!PatientCalls.IsDirect()) {
				trialContext.Windows[nameof(FormRecallsPat)]=form => Press(form,"butPerio_Click");
				using FormRecallsPat formRecallsPat=new FormRecallsPat { PatNum=patNum };
				formRecallsPat.ShowDialog();
				return;
			}
			trialContext.Said.Add("Window: "+nameof(FormRecallsPat));
			ServedBefore.SynchRecalls(patNum);//as the window opens
			List<Recall> listRecalls=Recalls.GetList(patNum);
			bool isPerio=listRecalls.Any(x => x.RecallTypeNum==RecallTypes.PerioType);
			long typeNew=isPerio ? RecallTypes.ProphyType : RecallTypes.PerioType;
			Recall? recall=listRecalls.FirstOrDefault(x => x.RecallTypeNum==(isPerio ? RecallTypes.PerioType : RecallTypes.ProphyType));
			if(recall!=null) {
				recall.RecallTypeNum=typeNew;
				recall.RecallInterval=RecallTypes.GetInterval(typeNew);
				RecallCrud.Update(recall);
				Log(patNum,isPerio ? "Recall changed to Prophy." : "Recall changed to Perio.");
			}
			else {
				RecallCrud.Insert(new Recall { PatNum=patNum,RecallTypeNum=typeNew,RecallInterval=RecallTypes.GetInterval(typeNew) });
				Log(patNum,"Recall added from the API.");
			}
			ServedBefore.SynchRecalls(patNum);
		}

		private static void AddTrigger(Form form,string procCode) {
			Get<List<RecallTrigger>>(form,"_listRecallTriggers").Add(new RecallTrigger { CodeNum=ProcedureCodes.GetCodeNum(procCode) });
		}

		private static void EditType(TrialContext trialContext,RecallType recallType,Action<Form> action,string close="butSave_Click") {
			Interval intervalOld=recallType.DefaultInterval;
			bool isNew=recallType.IsNew;
			trialContext.Windows[nameof(FormRecallTypeEdit)]=form => {
				action(form);
				Press(form,close);
			};
			using FormRecallTypeEdit formRecallTypeEdit=new FormRecallTypeEdit { RecallTypeCur=recallType };
			DialogResult dialogResult=formRecallTypeEdit.ShowDialog();
			trialContext.Say("Closed with",dialogResult);
			if(close=="butDelete_Click") {
				if(PatientCalls.IsDirect()) {
					Log(0,"Recall type deleted with description '"+recallType.Description+"'");
					DataCore.NonQ("DELETE FROM recall WHERE RecallTypeNum="+POut.Long(recallType.RecallTypeNum));
				}
				return;
			}
			if(dialogResult!=DialogResult.OK) {
				return;
			}
			Log(0,isNew ? "Recall type added '"+recallType.Description+"'" : "Recall type having description '"+recallType.Description+"' edited");
			if(PatientCalls.IsDirect() && !isNew && intervalOld!=recallType.DefaultInterval) {
				foreach(Recall recall in RecallCrud.SelectMany("SELECT * FROM recall WHERE IsDisabled=0 AND RecallTypeNum="+POut.Long(recallType.RecallTypeNum)
					+" AND RecallInterval="+POut.Int(intervalOld.ToInt())))
				{
					if(recall.DateDue==recall.DateDueCalc) {//else the user entered a DateDue
						recall.DateDue=recall.DatePrevious+recallType.DefaultInterval;
					}
					recall.DateDueCalc=recall.DatePrevious+recallType.DefaultInterval;
					recall.RecallInterval=recallType.DefaultInterval;
					RecallCrud.Update(recall);
					Log(recall.PatNum,"Recall interval updated to Recall Type default interval.");
				}
			}
			DataValid.SetInvalid(InvalidType.RecallTypes);//as Recall Types does when it is closed
		}

		private static void SynchAll(TrialContext trialContext) {
			if(PatientCalls.IsDirect()) {
				foreach(DataRow dataRow in DataCore.GetTable("SELECT DISTINCT patient.PatNum FROM patient INNER JOIN procedurelog ON procedurelog.PatNum=patient.PatNum AND ProcStatus IN (2,3,4) WHERE PatStatus=0 ORDER BY PatNum").Rows) {
					ServedBefore.SynchRecalls(PIn.Long(dataRow["PatNum"].ToString()),isForAll:true);
				}
				return;
			}
			RecallSynchProgress recallSynchProgress=Recalls.SynchAllPatients();
			DateTime dateTimeEnd=DateTime.Now.AddMinutes(2);
			while(RecallSynchFollower.IsActive(recallSynchProgress)) {
				if(DateTime.Now>dateTimeEnd) {
					throw new TimeoutException("Recall Sync did not end: "+recallSynchProgress.State);
				}
				System.Threading.Thread.Sleep(500);
				recallSynchProgress=ApiRecalls.GetSynchProgress();
			}
		}

		private delegate int FuncFix(bool isFix,out int numFound);

		private static void Repair(TrialContext trialContext,Func<bool,DbmMode,string> funcCheck,Func<bool,DbmMode,int,int,string> funcText,FuncFix funcFix) {
			foreach(DbmMode dbmMode in new[] { DbmMode.Check,DbmMode.Fix }) {
				string log;
				if(PatientCalls.IsDirect()) {
					int numChanged=funcFix(dbmMode==DbmMode.Fix,out int numFound);
					log=funcText(true,dbmMode,numFound,numChanged);
				}
				else {
					log=funcCheck(true,dbmMode);
				}
				trialContext.Say(dbmMode.ToString(),log);
			}
		}
		#endregion Clicks
	}
}
