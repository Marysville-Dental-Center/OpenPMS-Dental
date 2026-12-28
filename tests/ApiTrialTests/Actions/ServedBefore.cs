// What only the API writes in every build, as the program wrote it before (docs/specs/api-trial.md, 4.6): the direct side does it, so that the values are compared too.
// The rules are Open Dental's code, of the last version of this program that had them (the commit before 06bd03a74): Patients.UpdateRecalls, Recalls.Synch,
// Recalls.SynchScheduledApptFull; and the fork's own RecallProphyPerioSwitch of the same commit.
/*=============================================================================================================
Open Dental GPL license Copyright (C) 2003  Jordan Sparks, DMD.  http://www.open-dent.com,  www.docsparks.com
See header in FormOpenDental.cs for complete text.  Redistributions must retain this text.
===============================================================================================================*/
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Crud;
using Recall=OpenPmsDentalBusiness.Recall;

namespace ApiTrialTests.Actions {
	public static class ServedBefore {
		///<summary>A patient saved with a status that has no recalls. sender: "Edit Patient Window".</summary>
		public static void DisableRecalls(Patient patient,string sender) {
			if(!PatientCalls.IsDirect() || patient.PatStatus!=PatientStatus.Archived && patient.PatStatus!=PatientStatus.Deceased && patient.PatStatus!=PatientStatus.Inactive
				&& patient.PatStatus!=PatientStatus.NonPatient && patient.PatStatus!=PatientStatus.Prospective)
			{
				return;
			}
			foreach(Recall recall in RecallCrud.SelectMany("SELECT * FROM recall WHERE PatNum="+POut.Long(patient.PatNum))) {
				if(recall.IsDisabled && recall.DateDue.Year<=1880) {
					continue;
				}
				recall.IsDisabled=true;
				recall.DateDue=DateTime.MinValue;
				RecallCrud.Update(recall);
				SecurityLogs.MakeLogEntry(EnumPermType.RecallEdit,patient.PatNum,"Recall disabled from the "+sender+".");
			}
		}

		#region Recalls after a procedure or an appointment
		///<summary>What the API does after a write the recalls depend on (synchRecalls): the recalls that the completed procedures call for, their dates, the switch of Prophy and Perio when the
		///practice turned it on, then the scheduled dates. Call it at the end of an action that completes, changes or deletes a completed procedure. The program called the scheduled dates by
		///themselves, after the rule or not at all; the API always does them after it (docs/port-notes/SP-RECALL.md). isForAll: Recall Sync of Recall Types, which never switches Prophy and Perio.</summary>
		public static void SynchRecalls(long patNum,bool isForAll=false) {
			if(!PatientCalls.IsDirect()) {
				return;
			}
			SynchByProcedures(patNum,isForAll);
			if(isForAll) {
				return;//with their scheduled dates
			}
			SynchRecallsScheduled(patNum);
		}

		///<summary>The dates the recalls are scheduled for (synchRecallsScheduled), which the program set by themselves after an appointment was deleted, unscheduled or completed.</summary>
		public static void SynchRecallsScheduled(long patNum) {
			if(!PatientCalls.IsDirect() || Patients.GetPat(patNum).PatStatus==PatientStatus.Archived) {
				return;
			}
			DataCore.NonQ("UPDATE recall SET DateScheduled="+POut.Date(DateTime.MinValue)+" WHERE PatNum="+POut.Long(patNum));
			foreach((long recallTypeNum,DateTime dateScheduled) in GetDatesScheduled(patNum)) {
				DataCore.NonQ("UPDATE recall SET DateScheduled="+POut.Date(dateScheduled)+" WHERE RecallTypeNum="+POut.Long(recallTypeNum)+" AND PatNum="+POut.Long(patNum));
			}
		}

		///<summary>By type of recall, the next appointment with one of its procedures.</summary>
		private static Dictionary<long,DateTime> GetDatesScheduled(long patNum) {
			return DataCore.GetTable("SELECT recalltrigger.RecallTypeNum,MIN(DATE(appointment.AptDateTime)) AS AptDateTime FROM procedurelog "
				+"INNER JOIN recalltrigger ON procedurelog.CodeNum=recalltrigger.CodeNum "
				+"INNER JOIN appointment ON appointment.AptNum=procedurelog.AptNum AND appointment.PatNum="+POut.Long(patNum)+" "
				+"AND appointment.AptStatus="+POut.Int((int)ApptStatus.Scheduled)+" AND appointment.AptDateTime > CURDATE() "//early this morning
				+"WHERE procedurelog.PatNum="+POut.Long(patNum)+" GROUP BY recalltrigger.RecallTypeNum")
				.Rows.Cast<DataRow>().ToDictionary(x => PIn.Long(x["RecallTypeNum"].ToString()),x => PIn.Date(x["AptDateTime"].ToString()));
		}

		private static void SynchByProcedures(long patNum,bool isForAll) {
			if(Patients.GetPat(patNum).PatStatus!=PatientStatus.Patient) {//do not calculate recall if patient is not an active patient.
				return;
			}
			long typeProphy=PrefC.GetLong(PrefName.RecallTypeSpecialProphy);
			long typePerio=PrefC.GetLong(PrefName.RecallTypeSpecialPerio);
			List<RecallType> listTypesActive=RecallTypes.GetActive();
			List<Recall> listRecalls=RecallCrud.SelectMany("SELECT * FROM recall WHERE PatNum="+POut.Long(patNum));
			string logPerioCreated=isForAll ? "" : SwitchProphyPerio(patNum,typeProphy,typePerio,listRecalls);
			bool isPerio=logPerioCreated!="" || listRecalls.Any(x => x.RecallTypeNum==typePerio);
			//remove types from the list which do not apply to this patient.
			List<RecallType> listTypes=new List<RecallType>(listTypesActive);
			int idxNotApplied=listTypes.FindIndex(x => x.RecallTypeNum==(isPerio ? typeProphy : typePerio));
			if(idxNotApplied>=0) {
				listTypes.RemoveAt(idxNotApplied);
			}
			//get previous dates for all types at once. Because of the inner join, this will not include recall types with no trigger.
			Dictionary<long,DateTime> dictionaryDates=DataCore.GetTable("SELECT RecallTypeNum,MAX(ProcDate) procDate_ FROM procedurelog,recalltrigger WHERE PatNum="+POut.Long(patNum)
				+" AND procedurelog.CodeNum=recalltrigger.CodeNum AND RecallTypeNum IN ("+string.Join(",",listTypesActive.Select(x => POut.Long(x.RecallTypeNum)).DefaultIfEmpty("0"))+") "
				+"AND ProcStatus IN ("+POut.Int((int)ProcStat.C)+","+POut.Int((int)ProcStat.EC)+","+POut.Int((int)ProcStat.EO)+") GROUP BY RecallTypeNum")
				.Rows.Cast<DataRow>().ToDictionary(x => PIn.Long(x["RecallTypeNum"].ToString()),x => PIn.Date(x["procDate_"].ToString()));
			if(dictionaryDates.Count==0 && !isForAll) {//This patient has no trigger procedures, so do not add/update their recalls.
				return;
			}
			Dictionary<long,DateTime>? dictionaryScheduled=isForAll ? GetDatesScheduled(patNum) : null;//otherwise they follow by themselves
			//The patient could have both perio and prophy: the newer one counts for either.
			DateTime datePrevSpecial=dictionaryDates.Where(x => x.Key==typeProphy || x.Key==typePerio).Select(x => x.Value).DefaultIfEmpty(DateTime.MinValue).Max();
			foreach(RecallType recallType in listTypes) {
				bool isSpecial=recallType.RecallTypeNum==typeProphy || recallType.RecallTypeNum==typePerio;
				DateTime datePrev=isSpecial ? datePrevSpecial : dictionaryDates.GetValueOrDefault(recallType.RecallTypeNum);
				Recall? recall=listRecalls.FirstOrDefault(x => x.RecallTypeNum==recallType.RecallTypeNum);
				if(recall!=null) {
					UpdateBySync(recall,datePrev,dictionaryScheduled);
				}
				else if(isSpecial || datePrev.Year>1880) {//for other types, if date is not minVal, then add a recall
					recall=new Recall { RecallTypeNum=recallType.RecallTypeNum,PatNum=patNum,DatePrevious=datePrev,RecallInterval=recallType.DefaultInterval };
					recall.DateDueCalc=datePrev.Year<1880 ? DateTime.MinValue : datePrev+recall.RecallInterval;
					recall.DateDue=recall.DateDueCalc;
					if(dictionaryScheduled!=null) {
						recall.DateScheduled=dictionaryScheduled.GetValueOrDefault(recall.RecallTypeNum);
					}
					RecallCrud.Insert(recall);
					LogSync(patNum,"Recall added by Recall Sync",isForAll);
					if(logPerioCreated!="" && recall.RecallTypeNum==typePerio) {
						Log(patNum,logPerioCreated);
					}
				}
			}
		}

		///<summary>A recall that is there: a new previous date clears its status and note, and its due date follows unless a person set one.</summary>
		private static void UpdateBySync(Recall recall,DateTime datePrev,Dictionary<long,DateTime>? dictionaryScheduled) {
			Recall recallOld=recall.Copy();
			if(!recall.IsDisabled && recall.DisableUntilBalance==0 && recall.DisableUntilDate.Year<1880
				&& datePrev.Year>1880//this protects recalls that were manually added as part of a conversion
				&& datePrev!=recall.DatePrevious)
			{
				recall.RecallStatus=0;
				recall.Note="";
				recall.DateDue=recall.DateDueCalc;//now it is allowed to be changed in the steps below
			}
			if(datePrev.Year<1880) {
				recall.DatePrevious=DateTime.MinValue;
				if(recall.DateDue==recall.DateDueCalc) {//user did not enter a DateDue
					recall.DateDue=DateTime.MinValue;
				}
				recall.DateDueCalc=DateTime.MinValue;
			}
			else {
				recall.DatePrevious=datePrev;
				if(recall.IsDisabled) {
					recall.DateDue=DateTime.MinValue;//DateDue is always blank
				}
				else if(recall.DateDue==recall.DateDueCalc || recall.DateDue.Year<1880) {//user did not enter a DateDue, or it was blank
					recall.DateDue=recall.DatePrevious+recall.RecallInterval;
				}
				recall.DateDueCalc=recall.DatePrevious+recall.RecallInterval;
			}
			if(dictionaryScheduled!=null) {
				recall.DateScheduled=dictionaryScheduled.GetValueOrDefault(recall.RecallTypeNum);
			}
			if(RecallCrud.Update(recall,recallOld)) {
				LogSync(recall.PatNum,"Recall updated by Recall Sync",dictionaryScheduled!=null);
			}
		}

		///<summary>With the setting on: a completed procedure newer than the patient's one Prophy or Perio recall switches it to the type the procedure belongs to. Returns the line of the audit
		///trail for a first recall that is to be Perio instead of Prophy, else "".</summary>
		private static string SwitchProphyPerio(long patNum,long typeProphy,long typePerio,List<Recall> listRecalls) {
			if(!PIn.Bool(ForkSettings.GetCachedOrDefault(RecallProphyPerioSwitch.KEY_NAME,"0")) || typeProphy==0 || typePerio==0 || typeProphy==typePerio) {
				return "";
			}
			List<long> listCodesProphy=RecallTriggers.GetForType(typeProphy).Select(x => x.CodeNum).Distinct().ToList();
			List<long> listCodesPerio=RecallTriggers.GetForType(typePerio).Select(x => x.CodeNum).Distinct().ToList();
			List<Recall> listSpecial=listRecalls.FindAll(x => x.RecallTypeNum==typeProphy || x.RecallTypeNum==typePerio);
			Recall? recall=listSpecial.FirstOrDefault();
			if(listCodesProphy.Count==0 || listCodesPerio.Count==0 || listSpecial.Count>1 || recall!=null && recall.IsDisabled) {
				return "";
			}
			List<(long CodeNum,DateTime Date)> listProcs=DataCore.GetTable("SELECT CodeNum,ProcDate FROM procedurelog WHERE PatNum="+POut.Long(patNum)
				+" AND CodeNum IN ("+string.Join(",",listCodesProphy.Union(listCodesPerio).Select(x => POut.Long(x)))+") "
				+"AND ProcStatus IN ("+POut.Int((int)ProcStat.C)+","+POut.Int((int)ProcStat.EC)+","+POut.Int((int)ProcStat.EO)+")")
				.Rows.Cast<DataRow>().Select(x => (PIn.Long(x["CodeNum"].ToString()),PIn.Date(x["ProcDate"].ToString()).Date)).Where(x => x.Item2.Year>1880).ToList();
			DateTime dateNewest=listProcs.Select(x => x.Date).DefaultIfEmpty(DateTime.MinValue).Max();
			if(dateNewest.Year<=1880 || recall!=null && recall.DatePrevious.Year>1880 && dateNewest<=recall.DatePrevious.Date) {
				return "";
			}
			List<long> listCodes=listProcs.FindAll(x => x.Date==dateNewest).Select(x => x.CodeNum).Distinct().ToList();
			List<long> listOnlyProphy=listCodes.FindAll(x => listCodesProphy.Contains(x) && !listCodesPerio.Contains(x));
			List<long> listOnlyPerio=listCodes.FindAll(x => listCodesPerio.Contains(x) && !listCodesProphy.Contains(x));
			if(listOnlyProphy.Count>0==listOnlyPerio.Count>0) {//both kinds, or only codes that trigger both types
				return "";
			}
			bool isToPerio=listOnlyPerio.Count>0;
			string when=" ("+string.Join(", ",(isToPerio ? listOnlyPerio : listOnlyProphy).Select(x => ProcedureCodes.GetStringProcCode(x)))+" completed on "+dateNewest.ToShortDateString()+").";
			if(recall==null) {
				return isToPerio ? "Perio recall added instead of Prophy by Recall Sync, automatic Prophy and Perio switch"+when : "";
			}
			long typeTo=isToPerio ? typePerio : typeProphy;
			if(recall.RecallTypeNum==typeTo) {
				return "";
			}
			Recall recallOld=recall.Copy();
			recall.RecallTypeNum=typeTo;
			recall.RecallInterval=RecallTypes.GetInterval(typeTo);
			RecallCrud.Update(recall,recallOld);
			Log(patNum,"Recall changed from "+(isToPerio ? "Prophy to Perio" : "Perio to Prophy")+" by Recall Sync, automatic Prophy and Perio switch"+when);
			return "";
		}

		///<summary>Recall Sync is a job of the API, so its lines have no user and the API's name for the computer; the program had no line for an added recall (docs/port-notes/SP-RECALL.md).</summary>
		private static void LogSync(long patNum,string text,bool isForAll) {
			if(!isForAll) {
				Log(patNum,text+".");
				return;
			}
			SecurityLog securityLog=SecurityLogs.MakeLogEntryNoInsert(EnumPermType.RecallEdit,patNum,text+" for all patients.",0,LogSources.API,"OpenPMS API");
			securityLog.UserNum=0;
			SecurityLogs.MakeLogEntry(securityLog);
		}

		private static void Log(long patNum,string text) {
			SecurityLogs.MakeLogEntry(EnumPermType.RecallEdit,patNum,text);
		}
		#endregion Recalls after a procedure or an appointment

		///<summary>The balance of each patient of the family, which the program stores when it shows their account.</summary>
		public static void ShowAccount(long patNum) {
			AccountModules.GetAll(patNum,DateTime.MinValue,DateTime.MinValue,false,false,false,false,false,false);
		}
	}
}
