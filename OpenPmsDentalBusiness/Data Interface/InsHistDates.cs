using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>Insurance History with two dates per row (Open Dental 25.1) that can be edited or removed one by one (25.2). A date is an Existing
	///Other (EO) or Completed (C) procedure that is history for the row (InsHistCategory.IsMatch) and has an InsHist or Received claimproc on the
	///subscriber's plan, the same procedures the single date of 24.3 came from. Dates from completed procedures are read-only; only EO procedures are
	///changed or deleted. From Open Dental 26.1 the rows are code groups marked Show In History (InsHistCategories, package M2-HIST), and a new date
	///uses the row's History Proc Code; before, they were the ten InsHist*Codes preferences.</summary>
	public class InsHistDates {
		///<summary>How many dates the Insurance History window and the Family module show per row.</summary>
		public const int DATES_PER_CATEGORY=2;

		///<summary>The patient's EO and C procedures that have an InsHist or Received claimproc on the inssub, the procedures Insurance History is
		///built from. listClaimProcs gets those claimprocs.</summary>
		public static List<Procedure> GetProcsForInsSub(long patNum,long insSubNum,out List<ClaimProc> listClaimProcs) {
			Meth.NoCheckMiddleTierRole();
			List<Procedure> listProcedures=Procedures.GetProcsByStatusForPat(patNum,ProcStat.EO,ProcStat.C);
			List<ClaimProc> listClaimProcsAll=ClaimProcs.GetForProcs(listProcedures.Select(x => x.ProcNum).ToList());
			listClaimProcs=listClaimProcsAll.FindAll(x => x.InsSubNum==insSubNum && x.Status.In(ClaimProcStatus.InsHist,ClaimProcStatus.Received));
			List<long> listProcNums=listClaimProcs.Select(x => x.ProcNum).Distinct().ToList();
			return listProcedures.FindAll(x => listProcNums.Contains(x.ProcNum));
		}

		///<summary>What the Insurance History window shows in the rows of listInsHistCategories for the inssub.</summary>
		public static InsHistShown GetShown(long patNum,long insSubNum,List<InsHistCategory> listInsHistCategories) {
			Meth.NoCheckMiddleTierRole();
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.InsuranceSetup) && Api.Procs.ProceduresArea.IsOn()) {//READS-INS, piece 5; only with the area's saves: a save that writes the database needs the rows whole
				return Api.Procs.InsuranceHistoryApi.GetShown(patNum,insSubNum,listInsHistCategories);
			}
			InsHistShown insHistShown=new InsHistShown();
			List<Procedure> listProcedures=GetProcsForInsSub(patNum,insSubNum,out insHistShown.ListClaimProcs);
			for(int i=0;i<listInsHistCategories.Count;i++) {
				insHistShown.DictProceduresByRow[listInsHistCategories[i].Key]=GetMostRecentProcs(listProcedures,listInsHistCategories[i]);
				if(!InsHistCategories.HasValidHistProcCode(listInsHistCategories[i])) {
					insHistShown.HashSetRowsWithoutCode.Add(listInsHistCategories[i].Key);
				}
			}
			return insHistShown;
		}

		///<summary>The procedures behind the dates of one row, most recent first, at most DATES_PER_CATEGORY. listProcedures are the procedures of one
		///inssub (GetProcsForInsSub). A procedure counts when it is history for the row (InsHistCategory.IsMatch: its code is one of the group's codes or
		///the History Proc Code, and for a quadrant row its surface names the quadrant). A completed procedure comes before an EO procedure on the same
		///day. funcGetProcCode turns a CodeNum into its ProcCode; null uses the procedure code cache.</summary>
		public static List<Procedure> GetMostRecentProcs(List<Procedure> listProcedures,InsHistCategory insHistCategory,
			Func<long,string> funcGetProcCode=null)
		{
			Meth.NoCheckMiddleTierRole();
			return InsHistCategories.GetProcs(listProcedures,insHistCategory,funcGetProcCode)
				.OrderByDescending(x => x.ProcDate.Date)
				.ThenBy(x => x.ProcStatus==ProcStat.C ? 0 : 1)
				.ThenByDescending(x => x.ProcNum)
				.Take(DATES_PER_CATEGORY)
				.ToList();
		}

		///<summary>The dates of one row for the Family module's insurance grid: the most recent date, then the previous one, for example
		///"3/1/2026, 9/15/2025". Empty when the row has no history.</summary>
		public static string GetDatesText(List<Procedure> listProcedures,InsHistCategory insHistCategory,Func<long,string> funcGetProcCode=null) {
			Meth.NoCheckMiddleTierRole();
			return string.Join(", ",GetMostRecentProcs(listProcedures,insHistCategory,funcGetProcCode).Select(x => x.ProcDate.ToShortDateString()));
		}

		///<summary>What saving one row of the Insurance History window does. Returns an empty list when nothing changed. error is set, and nothing is
		///returned, when the row can not be saved: two dates on the same day. Boxes the user did not change are never checked, so history that already
		///holds two procedures on one day does not block the window.</summary>
		public static List<InsHistAction> GetActions(InsHistCategory insHistCategory,List<InsHistBox> listBoxes,out string error) {
			Meth.NoCheckMiddleTierRole();
			error="";
			List<InsHistAction> listActions=new List<InsHistAction>();
			if(!listBoxes.Any(x => x.IsChanged())) {
				return listActions;
			}
			List<DateTime> listDates=listBoxes.Select(x => x.GetDateSaved()).Where(x => x!=DateTime.MinValue).ToList();
			if(listDates.Count!=listDates.Distinct().Count()) {
				error=insHistCategory.Description+": "+Lans.g("InsHistDates","the two dates can't be the same.");
				return listActions;
			}
			for(int i=0;i<listBoxes.Count;i++) {
				InsHistBox insHistBox=listBoxes[i];
				if(!insHistBox.IsChanged()) {
					continue;
				}
				InsHistAction insHistAction=new InsHistAction();
				insHistAction.InsHistCategory=insHistCategory;
				insHistAction.Procedure=insHistBox.ProcedureLoaded;
				insHistAction.DateNew=insHistBox.DateEntered.Date;
				if(insHistBox.ProcedureLoaded==null) {
					insHistAction.ActionType=InsHistActionType.Insert;
				}
				else if(insHistBox.DateEntered==DateTime.MinValue) {
					insHistAction.ActionType=InsHistActionType.Remove;
				}
				else {
					insHistAction.ActionType=InsHistActionType.ChangeDate;
				}
				listActions.Add(insHistAction);
			}
			return listActions;
		}

		///<summary>The permission an action needs, and the date to check it with: ProcExistingEdit to change the date of an EO procedure and
		///ProcDelete, with its date restrictions, to remove one. Returns false for an action that needs no permission: a new date, as in 24.3.</summary>
		public static bool TryGetPermission(InsHistAction insHistAction,out EnumPermType enumPermType,out DateTime dateForPermCheck) {
			Meth.NoCheckMiddleTierRole();
			enumPermType=EnumPermType.None;
			dateForPermCheck=DateTime.MinValue;
			if(insHistAction.Procedure==null) {
				return false;
			}
			if(insHistAction.ActionType==InsHistActionType.ChangeDate) {
				enumPermType=EnumPermType.ProcExistingEdit;
			}
			else if(insHistAction.ActionType==InsHistActionType.Remove) {
				enumPermType=EnumPermType.ProcDelete;
			}
			else {
				return false;
			}
			dateForPermCheck=Procedures.GetDateForPermCheck(insHistAction.Procedure);
			return true;
		}

		///<summary>Saves the actions of the Insurance History window for the inssub. A new date creates an EO procedure with the row's History Proc Code
		///(and, for a quadrant row, the quadrant as its surface) and an InsHist claimproc; a changed date moves the EO procedure and its claimprocs; a
		///removed date deletes the EO procedure, which never touches completed procedures, claims or adjustments (Procedures.Delete refuses a procedure
		///that is attached to any). Both go through InsHistCategories.InsertOrUpdateProcedure, which the eligibility import also uses. listClaimProcs
		///are the claimprocs of the loaded procedures (GetProcsForInsSub). Edits are logged under ProcExistingEdit and removals under ProcDelete, with
		///the row. Recalls are synched once at the end. Returns a message for each action that could not be saved.</summary>
		public static List<string> ApplyActions(Patient patient,InsSub insSub,List<InsHistAction> listActions,List<ClaimProc> listClaimProcs) {
			Meth.NoCheckMiddleTierRole();
			if(Api.Procs.ProceduresArea.IsRouted()) {//MA-ROUTE-PROC: with the notes for dates the window does not show
				return Api.Procs.InsuranceHistoryApi.Save(patient.PatNum,insSub.InsSubNum,listActions);
			}
			List<string> listMessages=new List<string>();
			bool isChanged=false;
			for(int i=0;i<listActions.Count;i++) {
				InsHistAction insHistAction=listActions[i];
				string category=insHistAction.InsHistCategory.Description;
				if(insHistAction.ActionType==InsHistActionType.Insert) {
					InsHistSaveResult insHistSaveResult;
					try {
						insHistSaveResult=InsHistCategories.InsertOrUpdateProcedure(patient,insHistAction.InsHistCategory,insHistAction.DateNew,
							insSub.PlanNum,insSub.InsSubNum,null,new List<ClaimProc>(),doSynchRecalls:false);
					}
					catch(ClaimsAreaFailedException ex) {//CLAIMS-MOVE-12 (F7): the new procedure was deleted again; reported as "could not remove" is.
						listMessages.Add(category+": "+Lans.g("InsHistDates","could not save")+" "+insHistAction.DateNew.ToShortDateString()+". "+ex.GetUserText());
						continue;
					}
					if(insHistSaveResult==InsHistSaveResult.InvalidCode) {
						listMessages.Add(category+": "+Lans.g("InsHistDates","the code group of this row has no valid History Proc Code, so the date was not "
							+"saved. Set it in Setup, Chart, Code Groups."));
						continue;
					}
					isChanged=true;
					continue;
				}
				Procedure procedure=insHistAction.Procedure;
				string procCode=ProcedureCodes.GetStringProcCode(procedure.CodeNum,doThrowIfMissing:false);
				DateTime dateOld=procedure.ProcDate;
				if(insHistAction.ActionType==InsHistActionType.ChangeDate) {
					if(procedure.ProcStatus!=ProcStat.EO) {
						continue;//Completed procedures are never edited here.
					}
					List<ClaimProc> listClaimProcsForProc=listClaimProcs.FindAll(x => x.ProcNum==procedure.ProcNum);
					try {
						InsHistCategories.InsertOrUpdateProcedure(patient,insHistAction.InsHistCategory,insHistAction.DateNew,insSub.PlanNum,insSub.InsSubNum,
							procedure,listClaimProcsForProc,doSynchRecalls:false);
					}
					catch(ClaimsAreaFailedException ex) {//CLAIMS-MOVE-12 (F7): the procedure's date is saved (logged below); its claim procedures are not.
						listMessages.Add(category+": "+Lans.g("InsHistDates","the date was saved, but not on the insurance claim procedures")+". "+ex.GetUserText());
					}
					LogDateChanged(patient.PatNum,insHistAction.InsHistCategory,procedure,dateOld,insHistAction.DateNew);
					isChanged=true;
					continue;
				}
				//Remove
				if(procedure.ProcStatus!=ProcStat.EO) {
					continue;//Completed procedures are never deleted here.
				}
				try {
					Procedures.Delete(procedure.ProcNum);
				}
				catch(Exception ex) {
					listMessages.Add(category+": "+Lans.g("InsHistDates","could not remove")+" "+dateOld.ToShortDateString()+". "+ex.Message);
					continue;
				}
				SecurityLogs.MakeLogEntry(EnumPermType.ProcDelete,patient.PatNum,Lans.g("InsHistDates","Insurance History")+", "+category+": "
					+procCode+" "+Lans.g("InsHistDates","on")+" "+dateOld.ToShortDateString()+" "+Lans.g("InsHistDates","removed"));
				isChanged=true;
			}
			if(isChanged) {
				Recalls.Synch(patient.PatNum);//Removing or moving a date changes recall due dates, as adding one does.
			}
			return listMessages;
		}

		///<summary>The Audit Trail's line of a date moved, by the window or by an eligibility answer, as the OpenPMS API writes it: the row, the code and the dates; the line's own
		///columns have the patient's and the user's number.</summary>
		public static void LogDateChanged(long patNum,InsHistCategory insHistCategory,Procedure procedure,DateTime dateOld,DateTime dateNew) {
			Meth.NoCheckMiddleTierRole();
			SecurityLogs.MakeLogEntry(EnumPermType.ProcExistingEdit,patNum,Lans.g("InsHistDates","Insurance History")+", "+insHistCategory.Description+": "
				+ProcedureCodes.GetStringProcCode(procedure.CodeNum,doThrowIfMissing:false)+" "+Lans.g("InsHistDates","date changed from")+" "+dateOld.ToShortDateString()+" "
				+Lans.g("InsHistDates","to")+" "+dateNew.ToShortDateString());
		}

		///<summary>Notes for dates that were saved but that the row does not show after saving, because DATES_PER_CATEGORY more recent procedures are
		///on file (for example a new EO date older than two completed procedures). listProcedures are the inssub's procedures after saving
		///(GetProcsForInsSub).</summary>
		public static List<string> GetNotesForHiddenDates(List<InsHistAction> listActions,List<Procedure> listProcedures) {
			Meth.NoCheckMiddleTierRole();
			List<string> listNotes=new List<string>();
			List<InsHistAction> listActionsDated=listActions.FindAll(x => x.ActionType.In(InsHistActionType.Insert,InsHistActionType.ChangeDate));
			for(int i=0;i<listActionsDated.Count;i++) {
				InsHistAction insHistAction=listActionsDated[i];
				List<Procedure> listProceduresShown=GetMostRecentProcs(listProcedures,insHistAction.InsHistCategory);
				if(listProceduresShown.Any(x => x.ProcDate.Date==insHistAction.DateNew)) {
					continue;
				}
				listNotes.Add(insHistAction.InsHistCategory.Description+": "+insHistAction.DateNew.ToShortDateString()+" "
					+Lans.g("InsHistDates","was saved but isn't shown, because more recent procedures are on file."));
			}
			return listNotes;
		}
	}

	///<summary>What the Insurance History window shows. A row is named by InsHistCategory.Key.</summary>
	public class InsHistShown {
		///<summary>The procedures behind each row's dates (GetMostRecentProcs). Through the OpenPMS API they have only what the window works with and names in its save: PatNum, ProcNum, ProcStatus, CodeNum, Surf,
		///ProcDate and DateEntryC.</summary>
		public Dictionary<string,List<Procedure>> DictProceduresByRow=new Dictionary<string,List<Procedure>>();
		///<summary>The rows without a valid History Proc Code: their dates show, but a new one can't be saved.</summary>
		public HashSet<string> HashSetRowsWithoutCode=new HashSet<string>();
		///<summary>The claimprocs of the procedures, for a save that writes the database; empty through the API.</summary>
		public List<ClaimProc> ListClaimProcs=new List<ClaimProc>();
		///<summary>The API's rows are not those that were asked for: the code groups changed since.</summary>
		public bool HasOtherRows;
		///<summary>The version of all of it, for the save; "" when it is not known.</summary>
		public string ETag="";
	}

	///<summary>One date box of the Insurance History window: the procedure it showed when the window loaded, and the date it holds now.</summary>
	public class InsHistBox {
		///<summary>The EO or C procedure the box showed when the window loaded. Null for an empty box.</summary>
		public Procedure ProcedureLoaded;
		///<summary>The date in the box now. MinValue when the box is blank.</summary>
		public DateTime DateEntered=DateTime.MinValue;

		///<summary>The date the box showed when the window loaded. MinValue for an empty box, and for a procedure without a valid date (shown blank,
		///as 24.3 showed it as "No History").</summary>
		public DateTime GetDateLoaded() {
			if(ProcedureLoaded==null || ProcedureLoaded.ProcDate.Year<1880) {
				return DateTime.MinValue;
			}
			return ProcedureLoaded.ProcDate.Date;
		}

		///<summary>Dates from completed procedures (and any status other than EO) can't be changed here; they are edited in the Chart.</summary>
		public bool IsReadOnly() {
			return ProcedureLoaded!=null && ProcedureLoaded.ProcStatus!=ProcStat.EO;
		}

		///<summary>True when the user changed the date of a box that can be changed.</summary>
		public bool IsChanged() {
			return !IsReadOnly() && DateEntered.Date!=GetDateLoaded();
		}

		///<summary>The date this box stands for once the window is saved. MinValue for a box that ends up blank.</summary>
		public DateTime GetDateSaved() {
			if(IsReadOnly()) {
				return GetDateLoaded();
			}
			return DateEntered.Date;
		}
	}

	public enum InsHistActionType {
		///<summary>A date entered in an empty box: a new EO procedure and InsHist claimproc.</summary>
		Insert,
		///<summary>A new date for an EO procedure.</summary>
		ChangeDate,
		///<summary>An EO procedure whose date was removed: the procedure is deleted.</summary>
		Remove,
	}

	///<summary>One change that saving the Insurance History window makes.</summary>
	public class InsHistAction {
		///<summary>The row (code group, and quadrant for a Perio Four Quadrants group) the date belongs to.</summary>
		public InsHistCategory InsHistCategory;
		public InsHistActionType ActionType;
		///<summary>The EO procedure that is changed or removed. Null for Insert.</summary>
		public Procedure Procedure;
		///<summary>The new date for Insert and ChangeDate. MinValue for Remove.</summary>
		public DateTime DateNew;
	}
}
