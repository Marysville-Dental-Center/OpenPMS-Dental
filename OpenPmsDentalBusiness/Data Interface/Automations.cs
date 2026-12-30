using CodeBase;
using OpenPmsDentalBusiness.SheetFramework;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Reflection;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class Automations {
		#region Cache Pattern

		private class AutomationCache : CacheListAbs<Automation> {
			protected override List<Automation> GetCacheFromDb() {
				string command="SELECT * FROM automation";
				return Crud.AutomationCrud.SelectMany(command);
			}
			protected override List<Automation> TableToList(DataTable table) {
				return Crud.AutomationCrud.TableToList(table);
			}
			protected override Automation Copy(Automation automation) {
				return automation.Copy();
			}
			protected override DataTable ListToTable(List<Automation> listAutomations) {
				return Crud.AutomationCrud.ListToTable(listAutomations,"Automation");
			}
			protected override void FillCacheIfNeeded() {
				Automations.GetTableFromCache(false);
			}
		}
		
		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static AutomationCache _automationCache=new AutomationCache();

		public static List<Automation> GetDeepCopy(bool isShort=false) {
			return _automationCache.GetDeepCopy(isShort);
		}

		public static Automation GetFirstOrDefault(Func<Automation,bool> match,bool isShort=false) {
			return _automationCache.GetFirstOrDefault(match,isShort);
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			_automationCache.FillCacheFromTable(table);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_automationCache.FillCacheFromTable(table);
				return table;
			}
			return _automationCache.GetTableFromCache(doRefreshCache);
		}

		public static void ClearCache() {
			_automationCache.ClearCache();
		}
		#endregion Cache Pattern

		///<summary></summary>
		public static long Insert(Automation automation) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				automation.AutomationNum=Meth.GetLong(MethodBase.GetCurrentMethod(),automation);
				return automation.AutomationNum;
			}
			Api.SetupLists.SetupListCalls.CheckDirect("automation");
			return Crud.AutomationCrud.Insert(automation);
		}

		///<summary></summary>
		public static void Update(Automation automation) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),automation);
				return;
			}
			Api.SetupLists.SetupListCalls.CheckDirect("automation");
			Crud.AutomationCrud.Update(automation);
		}

		///<summary>Saves an automation with its conditions, all at once when Edit Automation is saved. listOld is what the window loaded (empty for a new
		///automation); a condition without a key is new, and one that is in listOld alone was deleted. automationOld is the automation as loaded: a routed
		///save (MA-ROUTE-1) is refused when someone else changed it since; without it the automation itself is not compared.</summary>
		public static long SaveWithConditions(Automation automation,bool isNew,List<AutomationCondition> listNew,List<AutomationCondition> listOld,
			Automation automationOld=null)
		{
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				automation.AutomationNum=Meth.GetLong(MethodBase.GetCurrentMethod(),automation,isNew,listNew,listOld,automationOld);
				return automation.AutomationNum;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				if(!isNew && automationOld==null) {
					throw new ArgumentNullException(nameof(automationOld));
				}
				Api.SetupLists.ApiSetupRecords.SaveAutomation(automation,isNew ? null : automationOld,listNew,listOld);
				return automation.AutomationNum;
			}
			if(isNew) {
				Crud.AutomationCrud.Insert(automation);
			}
			else {
				Crud.AutomationCrud.Update(automation);
			}
			for(int i=0;i<listOld.Count;i++) {
				if(!listNew.Any(x => x.AutomationConditionNum==listOld[i].AutomationConditionNum)) {
					AutomationConditions.Delete(listOld[i].AutomationConditionNum);
				}
			}
			for(int i=0;i<listNew.Count;i++) {
				AutomationCondition automationConditionOld=listOld.Find(x => x.AutomationConditionNum==listNew[i].AutomationConditionNum);
				listNew[i].AutomationNum=automation.AutomationNum;
				if(automationConditionOld==null) {
					Crud.AutomationConditionCrud.Insert(listNew[i]);
				}
				else {
					Crud.AutomationConditionCrud.Update(listNew[i],automationConditionOld);
				}
			}
			return automation.AutomationNum;
		}

		///<summary></summary>
		public static void Delete(Automation automation) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),automation);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.SetupLists.ApiSetupRecords.DeleteAutomation(automation.AutomationNum);//with its conditions
				return;
			}
			string command="DELETE FROM automation" 
				+" WHERE AutomationNum = "+POut.Long(automation.AutomationNum);
 			Db.NonQ(command);
		}

		///<summary>READS-FORMS: false when the OpenPMS API gave no answer or refused: why is shown, and the automation goes on without this sheet.</summary>
		private static bool TryFill(Sheet sheet,Action<string> actionShowMsg) {
			try {
				if(Api.ImagesArea.FormFills.IsOfApi(sheet.SheetType)) {//on the window's thread
					Api.ImagesArea.FormFills.Fill(sheet,Api.ImagesArea.FormFills.MakeQuestion(sheet),Api.ImagesArea.FormFills.TimeoutOnWindow);
				}
				else {
					SheetFiller.FillFields(sheet);
				}
				return true;
			}
			catch(Api.ApiException ex) {
				actionShowMsg?.Invoke(Lans.g("FormOpenL","The form cannot be filled now.")+"\r\n"+ex.Message);
				return false;
			}
		}

		///<summary>Returns true if automation happened.</summary>
		public static bool Trigger<T>(
			EnumAutomationTrigger automationTrigger,
			List<string> listProcCodes,
			long patNum,
			Dictionary<long,Dictionary<long, DateTime>> dictionaryBlockedAutomations,
			Action<string> actionShowMsg,
			Func<string,string,bool> funcYesNoMsgPrompt,
			Action<Commlog> actionShowCommLog,
			Action<Sheet> actionShowSheetFillEdit,
			Func<List<Procedure>,Image> funcCreateToothChartImage,
			long aptNum=0,
			T triggerObj=default(T)) 
		{
			if(patNum==0) {//Could happen for OpenPatient trigger
				return false;
			}
			List<Automation> listAutomations=Automations.GetDeepCopy();
			bool didAutomationHappen=false;
			Api.Clinical.AutomationsAsked automationsAsked=Api.Clinical.AutomationsAsked.IsOn() ? new Api.Clinical.AutomationsAsked(patNum,automationTrigger,listProcCodes,triggerObj) : null;//PLAIN-READS
			for(int i=0;i<listAutomations.Count;i++) {
				if(!IsMet(listAutomations[i],automationTrigger,listProcCodes,patNum,triggerObj,automationsAsked)) {
					continue;
				}
				SheetDef sheetDef;
				Sheet sheet;
				Appointment appointmentNew;
				Appointment appointmentOld;
				switch(listAutomations[i].AutoAction) {
					case AutomationAction.CreateCommlog:
						#region CreateCommLog
						if(Plugins.HookMethod(null,"AutomationL.Trigger_CreateCommlog_start",patNum,aptNum,listAutomations[i].CommType,
							listAutomations[i].MessageContent,automationTrigger)) 
						{
							didAutomationHappen=true;
							continue;
						}
						Commlog commlog=new Commlog();
						commlog.PatNum=patNum;
						commlog.CommDateTime=DateTime.Now;
						commlog.CommType=listAutomations[i].CommType;
						commlog.Note=listAutomations[i].MessageContent;
						commlog.Mode_=CommItemMode.None;
						commlog.UserNum=Security.CurUser.UserNum;
						commlog.IsNew=true;
						actionShowCommLog.Invoke(commlog);
						didAutomationHappen=true;
						#endregion CreateCommLog
						continue;
					case AutomationAction.PopUp:
						#region Popup
						actionShowMsg?.Invoke(Lans.g(nameof(Automations),listAutomations[i].MessageContent));
						didAutomationHappen=true;
						#endregion Popup
						continue;
					case AutomationAction.PopUpThenDisable10Min:
						#region PopUpThenDisable10Min
						Plugins.HookAddCode(null,"AutomationL.Trigger_PopUpThenDisable10Min_begin",listAutomations[i],listProcCodes,patNum);
						long automationNum=listAutomations[i].AutomationNum;
						bool hasAutomationBlock=dictionaryBlockedAutomations.ContainsKey(automationNum);
						if(hasAutomationBlock && dictionaryBlockedAutomations[automationNum].ContainsKey(patNum)) {//Automation block exist for current patient.
							continue;
						}
						if(hasAutomationBlock){
							dictionaryBlockedAutomations[automationNum].Add(patNum,DateTime.Now.AddMinutes(10));//Disable for 10 minutes.
						}
						else {//Add automationNum to higher level dictionary .
							dictionaryBlockedAutomations.Add(automationNum,
								new Dictionary<long,DateTime>() 
								{ 
									{ patNum,DateTime.Now.AddMinutes(10) }//Disable for 10 minutes.
								});
						}
						actionShowMsg?.Invoke(listAutomations[i].MessageContent);
						didAutomationHappen=true;
						#endregion PopUpThenDisable10Min
						continue;
					case AutomationAction.PrintPatientLetter:
					case AutomationAction.ShowExamSheet:
					case AutomationAction.ShowConsentForm:
						#region Sheets
						sheetDef=SheetDefs.GetSheetDef(listAutomations[i].SheetDefNum);
						sheet=SheetUtil.CreateSheet(sheetDef,patNum);
						SheetParameter.SetParameter(sheet,"PatNum",patNum);
						if(!TryFill(sheet,actionShowMsg)) {
							didAutomationHappen=true;
							continue;
						}
						SheetUtil.CalculateHeights(sheet);
						actionShowSheetFillEdit.Invoke(sheet);
						automationsAsked?.NoteSheetShown();
						didAutomationHappen=true;
						#endregion Sheets
						continue;
					case AutomationAction.PrintReferralLetter:
						#region PrintReferralLetter
						long referralNum=automationsAsked?.GetReferralNum(listAutomations[i].AutomationNum)??RefAttaches.GetReferralNum(patNum);
						if(referralNum==0) {
							actionShowMsg?.Invoke(Lans.g(nameof(Automations),"This patient has no referral source entered."));
							didAutomationHappen=true;
							continue;
						}
						sheetDef=SheetDefs.GetSheetDef(listAutomations[i].SheetDefNum);
						sheet=SheetUtil.CreateSheet(sheetDef,patNum);
						SheetParameter.SetParameter(sheet,"PatNum",patNum);
						SheetParameter.SetParameter(sheet,"ReferralNum",referralNum);
						//Don't fill these params if the sheet doesn't use them.
						if(sheetDef.SheetFieldDefs.Any(x =>
							(x.FieldType==SheetFieldType.Grid && x.FieldName=="ReferralLetterProceduresCompleted")
							|| (x.FieldType==SheetFieldType.Special && x.FieldName=="toothChart")))
						{
							List<Procedure> listProcs=Procedures.GetCompletedForDateRange(DateTime.Today,DateTime.Today
								,listPatNums:new List<long>() { patNum }
								,includeNote:true
								,includeGroupNote:true
							);
							if(sheetDef.SheetFieldDefs.Any(x => x.FieldType==SheetFieldType.Grid && x.FieldName=="ReferralLetterProceduresCompleted")) {
								SheetParameter.SetParameter(sheet,"CompletedProcs",listProcs);
							}
							if(sheetDef.SheetFieldDefs.Any(x => x.FieldType==SheetFieldType.Special && x.FieldName=="toothChart")) {
								SheetParameter.SetParameter(sheet,"toothChartImg",funcCreateToothChartImage.Invoke(listProcs));
							}
						}
						if(!TryFill(sheet,actionShowMsg)) {
							didAutomationHappen=true;
							continue;
						}
						SheetUtil.CalculateHeights(sheet);
						actionShowSheetFillEdit.Invoke(sheet);
						automationsAsked?.NoteSheetShown();
						didAutomationHappen=true;
						#endregion PrintReferralLetter
						continue;
					case AutomationAction.SetApptASAP:
						#region SetApptASAP
						appointmentNew = Appointments.GetOneApt(aptNum);
						if(appointmentNew==null) {
							actionShowMsg?.Invoke(Lans.g(nameof(Automations),"Invalid appointment for automation."));
							didAutomationHappen=true;
							continue;
						}
						if(Api.AppointmentsArea.AppointmentCalls.IsOn()) {//MA-ROUTE-APPT
							try {
								Appointments.SetPriority(appointmentNew,ApptPriority.ASAP,Api.AppointmentsArea.AppointmentPriorityPlace.Automation,listAutomations[i].AutomationNum);
							}
							catch(Api.ApiException ex) {
								actionShowMsg?.Invoke(Api.Procs.ProcedureCalls.GetUserText(ex));
							}
							continue;
						}
						appointmentOld=appointmentNew.Copy();
						appointmentNew.Priority=ApptPriority.ASAP;
						Appointments.Update(appointmentNew,appointmentOld);//Appointments S-Class handles Signalods
						continue;
					case AutomationAction.SetApptType:
						appointmentNew=Appointments.GetOneApt(aptNum);
						if(appointmentNew==null) {
							actionShowMsg?.Invoke(Lans.g(nameof(Automations),"Invalid appointment for automation."));
							didAutomationHappen=true;
							continue;
						}
						if(Api.AppointmentsArea.AppointmentCalls.IsOn()) {//MA-ROUTE-APPT: with the type's color, length and missing procedures
							try {
								Api.AppointmentsArea.AppointmentCalls.IsRouted();//throws when the API cannot be used
								Api.AppointmentsArea.AppointmentSaves.SetType(appointmentNew,listAutomations[i].AppointmentTypeNum,listAutomations[i].AutomationNum);
							}
							catch(Api.ApiException ex) {
								actionShowMsg?.Invoke(Api.Procs.ProcedureCalls.GetUserText(ex));
							}
							continue;
						}
						appointmentOld=appointmentNew.Copy();
						appointmentNew.AppointmentTypeNum=listAutomations[i].AppointmentTypeNum;
						AppointmentType appointmentType=AppointmentTypes.GetFirstOrDefault(x => x.AppointmentTypeNum==appointmentNew.AppointmentTypeNum);
						if(appointmentType!=null) {
							appointmentNew.ColorOverride=appointmentType.AppointmentTypeColor;
							appointmentNew.Pattern=AppointmentTypes.GetTimePatternForAppointmentType(appointmentType);
							List<Procedure> listProcs=Appointments.ApptTypeMissingProcHelper(appointmentNew,appointmentType,
								Procedures.GetProcsForSingle(appointmentNew.AptNum,appointmentNew.AptStatus==ApptStatus.Planned));//only what it does not have yet
							Procedures.UpdateAptNums(listProcs.Select(x => x.ProcNum).ToList(),appointmentNew.AptNum,appointmentNew.AptStatus==ApptStatus.Planned);
							Appointments.SetProcDescript(appointmentNew);
						}
						Appointments.Update(appointmentNew,appointmentOld);//Appointments S-Class handles Signalods
						#endregion SetApptASAP
						continue;
					case AutomationAction.PatRestrictApptSchedTrue:
						#region PatRestrictApptSchedTrue
						if(!Security.IsAuthorized(EnumPermType.PatientApptRestrict,true)) {
							SecurityLogs.MakeLogEntry(EnumPermType.PatientApptRestrict,patNum,"Attempt to restrict patient scheduling was blocked due to lack of user permission.");
							continue;
						}
						SetSchedulingRestricted(patNum,() => PatRestrictions.Upsert(patNum,PatRestrict.ApptSchedule));
						didAutomationHappen=true;
						continue;
					case AutomationAction.PatRestrictApptSchedFalse:
						if(!Security.IsAuthorized(EnumPermType.PatientApptRestrict,true)) {
							SecurityLogs.MakeLogEntry(EnumPermType.PatientApptRestrict,patNum,"Attempt to allow patient scheduling was blocked due to lack of user permission.");
							continue;
						}
						SetSchedulingRestricted(patNum,() => PatRestrictions.RemovePatRestriction(patNum,PatRestrict.ApptSchedule));
						didAutomationHappen=true;
						#endregion PatRestrictApptSchedTrue
						continue;
					case AutomationAction.PrintRxInstruction:
						#region PrintRxInstruction
						List<RxPat> listRxPats=(List<RxPat>)(object)triggerObj;
						if(listRxPats==null) {
							//Got here via a pre-existing trigger that doesn't pass in triggerObj.  We now block creation of automation triggers that could get 
							//here via code that does not pass in triggerObj.
							continue;
						}
						//We go through each new Rx where the patient note isn't blank.
						//There should only usually be one new rx, but we'll loop just in case.
						List<RxPat> listRxPatsWithNotes = listRxPats.FindAll(x => !string.IsNullOrWhiteSpace(x.PatientInstruction));
						for(int j=0;j<listRxPatsWithNotes.Count;j++){
							//This logic is an exact copy of FormRxManage.butPrintSelect_Click()'s logic when 1 Rx is selected.  
							//If this is updated, that method needs to be updated as well.
							sheetDef=SheetDefs.GetSheetDef(listAutomations[i].SheetDefNum);
							sheet=SheetUtil.CreateSheet(sheetDef,patNum);
							SheetParameter.SetParameter(sheet,"RxNum",listRxPatsWithNotes[j].RxNum);
							if(!TryFill(sheet,actionShowMsg)) {
								didAutomationHappen=true;
								continue;
							}
							SheetUtil.CalculateHeights(sheet);
							actionShowSheetFillEdit.Invoke(sheet);
							automationsAsked?.NoteSheetShown();
							didAutomationHappen=true;
						}
						#endregion PrintRxInstruction
						continue;
					case AutomationAction.ChangePatStatus:
						#region ChangePatStatus
						if(Api.PatientsArea.PatientCalls.IsRouted()) {//MA-ROUTE-PAT: with the Audit Trail line and the recalls
							if(SetStatusThroughApi(patNum,listAutomations[i].PatStatus,actionShowMsg,funcYesNoMsgPrompt)) {
								didAutomationHappen=true;
							}
							continue;
						}
						Patient pat =Patients.GetPat(patNum);
						Patient patOld=pat.Copy();
						pat.PatStatus=listAutomations[i].PatStatus;
						//Don't allow changing status from Archived if this is a merged patient.
						if(patOld.PatStatus!=pat.PatStatus 
							&& patOld.PatStatus==PatientStatus.Archived 
							&& PatientLinks.WasPatientMerged(patOld.PatNum))
						{
							actionShowMsg?.Invoke(Lans.g(nameof(Automations),"Not allowed to change the status of a merged patient."));
							continue;
						}
						//UNIQUE-EMAIL: before the question about the appointments, so nothing is asked or deleted for a change the database refuses.
						string emailProblem=patOld.PatStatus==pat.PatStatus ? "" : PatientEmailRule.GetSaveProblem(pat.Email,pat.PatNum,pat.PatStatus);
						if(emailProblem!="") {
							actionShowMsg?.Invoke(emailProblem);
							continue;
						}
						List<long> listAptNumsToDelete=null;
						switch(pat.PatStatus) {
							case PatientStatus.Deceased:
								if(patOld.PatStatus==PatientStatus.Deceased) {
									break;
								}
								List<Appointment> listFutureAppts=Appointments.GetFutureSchedApts(pat.PatNum);
								if(listFutureAppts.Count<=0) {
									break;
								}
								if(!AskToDeleteFutureAppts(listFutureAppts.Select(x => x.AptDateTime).ToList(),funcYesNoMsgPrompt)) {
									continue;
								}
								listAptNumsToDelete=listFutureAppts.Select(x => x.AptNum).ToList();
								break;
						}
						if(Patients.Update(pat,patOld)) {
							SecurityLogs.MakeLogEntry(EnumPermType.PatientEdit,patNum,"Patient status changed from "+patOld.PatStatus.GetDescription()+
								" to "+listAutomations[i].PatStatus.GetDescription()+" through ChangePatStatus automation.");
						}
						Patients.DeleteConfirmedFutureAppts(patNum,listAptNumsToDelete);//after the save, as Edit Patient does
						//Re-activate or disable recalls depending on the the status that the patient is changing to. SP-RECALL: after the save, since the
						//OpenPMS API reads the status.
						Patients.UpdateRecalls(pat,patOld,"ChangePatStatus automation");
						didAutomationHappen=true;
						#endregion ChangePatStatus
						continue;
				}
			}
			return didAutomationHappen;
		}

		///<summary>Restricts the patient's scheduling, or takes that back, with its line in the Audit Trail: the OpenPMS API writes that itself.</summary>
		private static void SetSchedulingRestricted(long patNum,Action actionSave) {
			if(!Api.PatientsArea.PatientCalls.IsDirect()) {
				actionSave();
				return;
			}
			bool isRestrictedOld=PatRestrictions.IsRestricted(patNum,PatRestrict.ApptSchedule);
			actionSave();
			PatRestrictions.InsertPatRestrictApptChangeSecurityLog(patNum,isRestrictedOld,PatRestrictions.IsRestricted(patNum,PatRestrict.ApptSchedule));
		}

		private static bool AskToDeleteFutureAppts(List<DateTime> listAptDateTimes,Func<string,string,bool> funcYesNoMsgPrompt) {
			string apptDates=string.Join("\r\n",listAptDateTimes.Take(10).Select(x => x.ToString()));
			if(listAptDateTimes.Count>10) {
				apptDates+="(...)";
			}
			return funcYesNoMsgPrompt.Invoke(
				Lans.g("FormPatientEdit","This patient has scheduled appointments in the future")+":\r\n"+apptDates+"\r\n"
					+Lans.g("FormPatientEdit","Would you like to delete them and set the patient to Deceased?"),
				Lans.g("FormPatientEdit","Delete future appointments?"));
		}

		///<summary>The save itself refuses a merged patient and an e-mail address that is taken, so neither is read before. For a patient who died it asks about the appointments last, and names
		///them, so nothing is asked for a change that is refused. False when the status stays; a refusal is shown.</summary>
		private static bool SetStatusThroughApi(long patNum,PatientStatus patientStatus,Action<string> actionShowMsg,Func<string,string,bool> funcYesNoMsgPrompt) {
			List<long> listAptNumsToDelete=null;
			try {
				try {
					Api.PatientsArea.PatientSaves.SetStatus(patNum,patientStatus,Api.PatientsArea.PatientStatusReason.Automation);
				}
				catch(Api.ApiException ex) when(ex.Code==Api.PatientsArea.PatientEditRouted.CodeFutureAppointments) {
					List<(long AptNum,DateTime AptDateTime)> listFutureAppts=Patients.GetFutureAppts(patNum,ex);
					if(!AskToDeleteFutureAppts(listFutureAppts.Select(x => x.AptDateTime).ToList(),funcYesNoMsgPrompt)) {
						return false;
					}
					Api.PatientsArea.PatientSaves.SetStatus(patNum,patientStatus,Api.PatientsArea.PatientStatusReason.Automation,isDeletingFutureAppts:true);
					listAptNumsToDelete=listFutureAppts.Select(x => x.AptNum).ToList();
				}
				Patients.DeleteConfirmedFutureAppts(patNum,listAptNumsToDelete);
			}
			catch(Api.ApiException ex) {
				actionShowMsg?.Invoke(ex.Message);
				return false;
			}
			return true;
		}

		///<summary>Whether an automation is to happen: it is for this trigger, for one of these procedure codes where the trigger has any, and all of its conditions are met.
		///The OpenPMS API's cases are the program's: tests/ODOPTSTests/AutomationCases.json.</summary>
		///<param name="automationsAsked">PLAIN-READS: the OpenPMS API looks at the conditions; null: they are looked at here.</param>
		public static bool IsMet<T>(Automation automation,EnumAutomationTrigger automationTrigger,List<string> listProcCodes,long patNum,T triggerObj=default(T),
			Api.Clinical.AutomationsAsked automationsAsked=null)
		{
			if(automation.Autotrigger!=automationTrigger) {
				return false;
			}
			if(automationTrigger==EnumAutomationTrigger.ProcedureComplete || automationTrigger==EnumAutomationTrigger.ProcSchedule) {
				if(listProcCodes==null || listProcCodes.Count==0) {
					return false;//fail silently
				}
				List<string> listCodesOfAutomation=AutomationClinicMismatches.GetAutomationCodes(automation);
				if(listProcCodes.All(x => !listCodesOfAutomation.Contains(x))) {
					return false;
				}
			}
			List<AutomationCondition> listAutomationConditions=AutomationConditions.GetListByAutomationNum(automation.AutomationNum);
			if(automationsAsked!=null) {
				return automationsAsked.IsMet(automation,listAutomationConditions);
			}
			return listAutomationConditions.Count==0
				|| CheckAutomationConditions(listAutomationConditions,patNum,triggerObj,automation,automationTrigger,listProcCodes);
		}

		///<summary>automation, automationTrigger and listProcCodes are what fired; the 26.1 clinic mismatch condition needs them.</summary>
		private static bool CheckAutomationConditions<T>(List<AutomationCondition> listAutomationConditions,long patNum,T triggerObj=default(T),
			Automation automation=null,EnumAutomationTrigger? automationTrigger=null,List<string> listProcCodes=null)
		{
			//26.2: the Carriers Match conditions of one automation are ORed with each other (any one carrier is enough) and ANDed with the rest.
			List<AutomationCondition> listAutomationConditionsCarriers=listAutomationConditions.FindAll(x => x.CompareField==AutoCondField.CarriersMatch);
			if(listAutomationConditionsCarriers.Count>0
				&& !AutomationDoNotBillIns.IsConditionMet(automationTrigger,listAutomationConditionsCarriers,patNum))
			{
				return false;
			}
			//Make sure every condition returns true
			for(int i=0;i<listAutomationConditions.Count;i++) {
				switch(listAutomationConditions[i].CompareField) {
					case AutoCondField.NeedsSheet:
						if(!NeedsSheetComparison(listAutomationConditions[i],patNum)) {
							return false;
						}
						break;
					case AutoCondField.Problem:
						if(!ProblemComparison(listAutomationConditions[i],patNum))	{
							return false;
						}
						break;
					case AutoCondField.Medication:
						if(!MedicationComparison(listAutomationConditions[i],patNum))	{
							return false;
						}
						break;
					case AutoCondField.Allergy:
						if(!AllergyComparison(listAutomationConditions[i],patNum))	{
							return false;
						}
						break;
					case AutoCondField.Age:
						if(!AgeComparison(listAutomationConditions[i],patNum)) {
							return false;
						}
						break;
					case AutoCondField.Gender:
						if(!GenderComparison(listAutomationConditions[i],patNum)) {
							return false;
						}
						break;
					case AutoCondField.Labresult:
						if(!LabresultComparison(listAutomationConditions[i],patNum)) {
							return false;
						}
						break;
					case AutoCondField.InsuranceNotEffective:
						if(!InsuranceNotEffectiveComparison(listAutomationConditions[i],patNum)) {
							return false;
						}
						break;
					case AutoCondField.BillingType:
						if(!BillingTypeComparison(listAutomationConditions[i],patNum)) {
							return false;
						}
						break;
					case AutoCondField.IsProcRequired:
						//ONLY TO BE USED FOR RxCreate AUTOMATION TRIGGER
						if(!IsProcRequiredComparison(listAutomationConditions[i],patNum,triggerObj)) {
							return false;
						}
						break;
					case AutoCondField.IsControlled:
						//ONLY TO BE USED FOR RxCreate AUTOMATION TRIGGER
						if(!IsControlledComparison(listAutomationConditions[i],patNum,triggerObj)) {
							return false;
						}
						break;
					case AutoCondField.IsPatientInstructionPresent:
						//ONLY TO BE USED FOR RxCreate AUTOMATION TRIGGER
						if(!IsPatientInstructionPresent(listAutomationConditions[i],patNum,triggerObj)) {
							return false;
						}
						break;
					case AutoCondField.PlanNum:
						if(!PlanNumComparison(listAutomationConditions[i],patNum)) {
							return false;
						}
						break;
					case AutoCondField.ClaimContainsProcCode:
						//ONLY TO BE USED FOR CreateClaim AND OpenClaim AUTOMATION TRIGGERS
						if(!DoesClaimContainProcCode(listAutomationConditions[i],patNum,triggerObj)) {
							return false;
						}
						break;
					case AutoCondField.PatientProcedureClinicMismatch:
						//26.1. ONLY TO BE USED FOR ProcedureComplete AUTOMATION TRIGGER. False with clinics off.
						if(automationTrigger==null
							|| !AutomationClinicMismatches.IsConditionMet(automation,automationTrigger.Value,listProcCodes,patNum,triggerObj))
						{
							return false;
						}
						break;
					case AutoCondField.CarriersMatch:
						//26.2. ONLY TO BE USED FOR DoNotBillInsuranceCheck AUTOMATION TRIGGER. Evaluated above, all of them together (ORed).
						break;
					default:
						return false;//of a newer version: what this one cannot tell is not met
				}
			}
			return true;
		}

		#region Comparisons
		///<summary>Whether a text meets a condition; capitals play no part. A condition without a value is never met, nor is one with a comparison that a text doesn't have.</summary>
		private static bool IsMatch(AutomationCondition automationCondition,string text) {
			if(!HasTextComparison(automationCondition)) {
				return false;
			}
			if(automationCondition.Comparison==AutoCondComparison.Contains) {
				return (text??"").Contains(automationCondition.CompareString,StringComparison.OrdinalIgnoreCase);
			}
			return (text??"").Trim().Equals(automationCondition.CompareString.Trim(),StringComparison.OrdinalIgnoreCase);
		}

		private static bool HasTextComparison(AutomationCondition automationCondition) {
			return !string.IsNullOrWhiteSpace(automationCondition.CompareString)
				&& (automationCondition.Comparison==AutoCondComparison.Equals || automationCondition.Comparison==AutoCondComparison.Contains);
		}

		///<summary>True when the patient has no such sheet of today yet.</summary>
		private static bool NeedsSheetComparison(AutomationCondition automationCondition,long patNum) {
			return HasTextComparison(automationCondition) && !Sheets.GetForPatientForToday(patNum).Any(x => IsMatch(automationCondition,x.Description));
		}

		private static bool ProblemComparison(AutomationCondition automationCondition,long patNum) {
			return Diseases.Refresh(patNum,true).Any(x => IsMatch(automationCondition,DiseaseDefs.GetName(x.DiseaseDefNum)));//Includes hidden
		}

		private static bool MedicationComparison(AutomationCondition automationCondition,long patNum) {
			return Medications.GetMedicationsByPat(patNum).Any(x => IsMatch(automationCondition,x.MedName));
		}

		private static bool AllergyComparison(AutomationCondition automationCondition,long patNum) {
			return AllergyDefs.GetAllergyDefs(patNum,false).Any(x => IsMatch(automationCondition,x.Description));
		}

		private static bool AgeComparison(AutomationCondition automationCondition,long patNum) {
			Patient pat=Patients.GetPat(patNum);
			if(pat.AgeTold==null && pat.Birthdate.Year<1880) {
				return false;//no birth date: the age is not known, and not 0
			}
			int age=pat.Age;
			int ageTrigger=0;
			if(!int.TryParse(automationCondition.CompareString,out ageTrigger)){
				return false;//This is only possible due to an old bug that was fixed.
			}
			switch(automationCondition.Comparison) {
				case AutoCondComparison.Equals:
					return (age==ageTrigger);
				case AutoCondComparison.Contains:
					return (age.ToString().Contains(automationCondition.CompareString));
				case AutoCondComparison.GreaterThan:
					return (age>ageTrigger);
				case AutoCondComparison.LessThan:
					return (age<ageTrigger);
				default:
					return false;
			}
		}

		private static bool GenderComparison(AutomationCondition automationCondition,long patNum) {
			Patient pat=Patients.GetPat(patNum);
			return IsMatch(automationCondition,pat.Gender.ToString().Substring(0,1));
		}

		private static bool LabresultComparison(AutomationCondition automationCondition,long patNum) {
			return LabResults.GetAllForPatient(patNum).Any(x => IsMatch(automationCondition,x.TestName));
		}

		///<summary>Returns false if the insurance plan is effective.  True if today is outside of the insurance effective date range.</summary>
		private static bool InsuranceNotEffectiveComparison(AutomationCondition automationCondition,long patNum) {
			PatPlan patPlan=PatPlans.GetPatPlan(patNum,1);
			if(patPlan==null) {
				return false;
			}
			InsSub insSub=InsSubs.GetOne(patPlan.InsSubNum);
			if(insSub==null) {
				return false;
			}
			if(DateTime.Today>=insSub.DateEffective && (insSub.DateTerm.Year<1880 || DateTime.Today<=insSub.DateTerm)) {//without a last day it goes on
				return false;//Allen - Not not effective
			}
			return true;
		}

		///<summary>Returns true if the patient's billing type matches the autocondition billing type.</summary>
		private static bool BillingTypeComparison(AutomationCondition automationCondition,long patNum) {
			Patient patient=Patients.GetPat(patNum);
			Def defBillType=Defs.GetDef(DefCat.BillingTypes,patient.BillingType);
			if(defBillType==null) {
				return false;
			}
			return IsMatch(automationCondition,defBillType.ItemName);
		}

		///<summary>Returns true if the patient is a RxPat and if IsProcRequired is true</summary>
		///ONLY TO BE USED FOR RxCreate AUTOMATION TRIGGER
		private static bool IsProcRequiredComparison<T>(AutomationCondition automationCondition,long patNum,T triggerObj) {
			try {
				List<RxPat> listRxPats=(List<RxPat>)(object)triggerObj;
				return listRxPats.Any(x => x.IsProcRequired);
			}
			catch(Exception e) {
				e.DoNothing();
				return false;
			}
		}

		///<summary>Returns true if the patient is a RxPat and if IsControlled is true</summary>
		///ONLY TO BE USED FOR RxCreate AUTOMATION TRIGGER
		private static bool IsControlledComparison<T>(AutomationCondition automationCondition,long patNum,T triggerObj) {
			try {
				List<RxPat> listRxPats=(List<RxPat>)(object)triggerObj;
				return listRxPats.Any(x => x.IsControlled);
			}
			catch(Exception e) {
				e.DoNothing();
				return false;
			}
		}
		
		///<summary>Returns true if at least one RxPat has a patient letter filled out.</summary>
		private static bool IsPatientInstructionPresent<T>(AutomationCondition automationCondition,long patNum,T triggerObj) {
			try {
				List<RxPat> listRxPats=(List<RxPat>)(object)triggerObj;
				return listRxPats.Any(x => !String.IsNullOrWhiteSpace(x.PatientInstruction));
			}
			catch(Exception e) {
				e.DoNothing();
				return false;
			}
		}

		///<summary>Returns true if the patient's insurance plan ID matches the autocondition PlanNum.</summary>
		private static bool PlanNumComparison(AutomationCondition automationCondition,long patNum) {
			List<PatPlan> listPatPlans=PatPlans.Refresh(patNum);
			if(listPatPlans.Count==0) {
				return false;
			}
			List<InsSub> listInsSubs=InsSubs.GetMany(listPatPlans.Select(x => x.InsSubNum).ToList());
			return listInsSubs.Any(x => IsMatch(automationCondition,x.PlanNum.ToString()));
		}

		///<summary>Returns true if the claim contains the ProcCode supplied.</summary>
		//ONLY TO BE USED FOR CreateClaim AND OpenClaim AUTOMATION TRIGGERS
		private static bool DoesClaimContainProcCode<T>(AutomationCondition automationCondition,long patNum,T triggerObj) {
			try {
				List<ClaimProc> listClaimProcs=(List<ClaimProc>)(object)triggerObj;
				List<Procedure> listProcedures=Procedures.GetManyProc(listClaimProcs.Select(x => x.ProcNum).ToList(),includeNote:false);
				List<ProcedureCode> listProcedureCodesOnClaim=ProcedureCodes.GetCodesForCodeNums(listProcedures.Select(x => x.CodeNum).ToList());
				List<string> listProcCodes=listProcedureCodesOnClaim.Select(x => x.ProcCode).ToList();
				return listProcCodes.Contains(automationCondition.CompareString);
			}
			catch(Exception e) {
				e.DoNothing();
				return false;
			}
		}
		#endregion
	}



}