// Adds the ticked items of an exam to the patient's chart (SCRIBE-2; docs/specs/scribing.md, 7.1; docs/port-notes/SCRIBE-2.md): each as the Chart module's own buttons
// enter it, through the same business methods (ToothInitials.SetValue for a missing tooth; ChartModules.AddProcHelper and AddProcSetCompleteHelper for a procedure of
// status EO, EC or Cn), one after another. One that fails stays in the list with its reason, and the others are saved. Dictated treatment (SCRIBE-4;
// docs/port-notes/SCRIBE-4.md) goes the same way: planned as the Chart enters it, and completed last, through the Chart's own Set Complete (ProcStatusChange).
// What was said is patient data: it goes into a finding's procedure note and into the lines for the visit's note, never into a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Speech.Charting {
	///<summary>What ObservationSaver.Save did.</summary>
	public sealed partial class ObservationSaveResult {
		internal readonly List<long> ListProcNumsAdded=new List<long>();
		internal readonly List<string> ListTeethMissing=new List<string>();
		internal readonly List<string> ListLines=new List<string>();
		internal readonly List<string> ListWarningTexts=new List<string>();
		internal readonly List<long> ListProcNumsTreatmentPlanned=new List<long>();
		internal readonly List<long> ListProcNumsSetComplete=new List<long>();
		internal readonly List<ObservationNoteLine> ListLinesOfVisits=new List<ObservationNoteLine>();

		///<summary>Why nothing was tried, to be shown; "" otherwise.</summary>
		public string Error { get; internal set; }="";
		public int CountSaved { get; internal set; }
		///<summary>They are still in the list, each with its SaveError.</summary>
		public int CountFailed { get; internal set; }

		///<summary>The new procedures, for the window to show or select.</summary>
		public IReadOnlyList<long> ListProcNums {
			get {
				return ListProcNumsAdded;
			}
		}

		///<summary>The teeth now marked missing.</summary>
		public IReadOnlyList<string> ListTeeth {
			get {
				return ListTeethMissing;
			}
		}

		///<summary>A line for each finding, and for dictated treatment of which something was said, for the visit's note: the window appends them to it (the note is not touched here).</summary>
		public IReadOnlyList<string> ListNoteLines {
			get {
				return ListLines;
			}
		}

		///<summary>Added, but something after it failed (the recall's dates, for one): tell the user.</summary>
		public IReadOnlyList<string> ListWarnings {
			get {
				return ListWarningTexts;
			}
		}
	}

	///<summary>See the head of this file.</summary>
	public sealed partial class ObservationSaver {
		private readonly long _provNum;
		private readonly DateTime _date;
		private readonly ToothNumberingNomenclature _numbering;
		private readonly IProcStatusChangeUi? _iProcStatusChangeUi;
		private readonly IReadOnlyList<long> _listTreatPlanNums;

		///<summary>provNum is the provider speaking (the microphone's), the provider of every item. date is the day of the entries, today; an item dictated on another day is entered
		///with that one (ObservationItem.DateOther). iProcStatusChangeUi is the Chart's side of Set Complete (ChartProcStatusUi), needed for treatment said to be done. listTreatPlanNums: the treatment plans selected in the
		///Chart while it charts into them (TP Charting), for planned treatment; the active one without them.</summary>
		public ObservationSaver(long provNum,DateTime date,ToothNumberingNomenclature numbering,IProcStatusChangeUi? iProcStatusChangeUi=null,IReadOnlyList<long>? listTreatPlanNums=null) {
			_provNum=provNum;
			_date=date;
			_numbering=numbering;
			_iProcStatusChangeUi=iProcStatusChangeUi;
			_listTreatPlanNums=listTreatPlanNums??Array.Empty<long>();
		}

		///<summary>Adds the items that are ticked now: missing teeth first, then existing work, then findings, as they depend on each other, then planned treatment, and completed
		///treatment last. The chart is read again before: an item with a mark that was not there when the user saw it is not added, and neither is one that ticks itself only
		///then. The same holds under the prompts of a completed procedure: each is added only while it is still in the list, ticked, and as it was. A press while one is at work
		///adds nothing.</summary>
		public ObservationSaveResult Save(ObservationItems observationItems) {
			Meth.NoCheckMiddleTierRole();
			if(observationItems.IsSaving) {//a prompt of a completed procedure is open, and the button was pressed again
				return new ObservationSaveResult { Error=Lans.g("Dictation","They are being added already.") };
			}
			if(_iProcStatusChangeUi==null && observationItems.ListItems.Any(x => x.IsTicked && x.IsSetComplete)) {
				throw new InvalidOperationException("Setting procedures complete needs the Chart's side of it.");
			}
			observationItems.IsSaving=true;
			try {
				return SaveTicked(observationItems);
			}
			finally {
				observationItems.IsSaving=false;
			}
		}

		private ObservationSaveResult SaveTicked(ObservationItems observationItems) {
			ObservationSaveResult result=new ObservationSaveResult();
			Provider? provider=Providers.GetFirstOrDefault(x => x.ProvNum==_provNum);
			if(_provNum==0 || provider==null || provider.IsHidden) {
				result.Error=Lans.g("Dictation","Choose the provider who dictated the exam.");
				return result;
			}
			PatientData patientData=new PatientData();
			patientData.SetPatNum(observationItems.PatNum);
			if(ProcedureSaves.IsLeftToApi(Api.ApiArea.Clinical)) {//READS-CLINICAL: the API works out fees and estimates, and nothing here asks for the coverage
				patientData.FillIfNeeded(EnumPdTable.Patient,EnumPdTable.Appointment,EnumPdTable.Procedure,EnumPdTable.ToothInitial);
			}
			else {//in one call: the coverage is found by the patients of the same call
				patientData.FillIfNeeded(EnumPdTable.Patient,EnumPdTable.Appointment,EnumPdTable.Procedure,EnumPdTable.ToothInitial,
					EnumPdTable.InsSub,EnumPdTable.InsPlan,EnumPdTable.PatPlan,EnumPdTable.Benefit,EnumPdTable.ClaimProcHist);
			}
			if(patientData.Patient==null) {
				result.Error=Lans.g("Dictation","Patient not found.");
				return result;
			}
			//As they are now, with the planned procedure each completes: another code or another planned procedure is not what the user saw.
			Dictionary<int,string> dictTicked=observationItems.ListItems.Where(x => x.IsTicked).ToDictionary(x => x.Id,x => x.GetSaveKey());
			observationItems.SetChartFacts(ChartFacts.FromPatientData(patientData));
			foreach(ObservationItem item in observationItems.ListItems.Where(x => dictTicked.TryGetValue(x.Id,out string? key) && (!x.IsTicked || x.GetSaveKey()!=key)).ToList()) {
				observationItems.SetSaveError(item.Id,Lans.g("Dictation","The chart has changed. Look at this line again."));
				result.CountFailed++;
			}
			//Copies: a prompt lets the user change the list, and what is saved and told of it afterwards is the line as it was.
			List<ObservationItem> listItems=observationItems.ListItems.Where(x => x.IsTicked && dictTicked.ContainsKey(x.Id)).OrderBy(x => x.SaveStep).ThenBy(x => x.Id)
				.Select(x => x.Copy()).ToList();
			ProcedureEntry? procedureEntry=null;
			foreach(ObservationItem item in listItems) {
				if(!IsStillWanted(observationItems,item)) {
					SetNotWanted(observationItems,item,result);
					continue;
				}
				Procedure? procedure=null;
				if(item.IsSetComplete) {
					if(!SetComplete(item,patientData,result,() => IsStillWanted(observationItems,item),out string error)) {
						if(observationItems.ListItems.Any(x => x.Id==item.Id)) {//else it was removed meanwhile, which is no failure
							observationItems.SetSaveError(item.Id,error);
							result.CountFailed++;
						}
						continue;
					}
					TakeSaved(observationItems,item,item.ProcNumPlanned,result);
					continue;
				}
				bool isLineTheApis=false;
				try {
					if(item.Kind==ConditionKind.MissingTooth) {
						isLineTheApis=Api.Clinical.ToothSaves.SetMissingDictated(observationItems.PatNum,item.ToothNum);
						result.ListTeethMissing.Add(item.ToothNum);
					}
					else if(!item.IsNoteOnly) {
						procedureEntry??=new ProcedureEntry(patientData,listItems.Where(x => x.CodeNum!=0).Select(x => x.CodeNum),_provNum);
						procedure=ObservationItems.CreateProcedure(item,ProcedureCodes.GetProcCode(item.CodeNum));
						procedureEntry.Add(procedure,item.GetProcStatus(),_provNum,item.DateOther??_date,item.Kind==ConditionKind.Finding ? item.Spoken.Words : "",
							item.Kind==ConditionKind.PlannedTreatment ? item.PriorityDefNum : 0,item.Kind==ConditionKind.PlannedTreatment ? item.PrognosisDefNum : 0,_listTreatPlanNums);
						result.ListProcNumsAdded.Add(procedure.ProcNum);
						if(item.Kind==ConditionKind.PlannedTreatment) {
							result.ListProcNumsTreatmentPlanned.Add(procedure.ProcNum);
						}
					}
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					//The type only: a database message can quote what was said.
					ODException.SwallowAnyException(() => Logger.WriteLine("Adding a dictated item to the chart failed: "+ex.GetType().Name,"Dictation"));
					if(procedure==null || procedure.ProcNum==0) {
						observationItems.SetSaveError(item.Id,ex is ODException ? ProcedureCalls.GetTextShown(ex)
							: ex is Api.ApiException apiException ? ProcedureCalls.GetUserText(apiException) : Lans.g("Dictation","It could not be saved. Try again."));
						result.CountFailed++;
						continue;
					}
					//It is on the chart: left in the list it would be added twice.
					result.ListProcNumsAdded.Add(procedure.ProcNum);
					if(item.Kind==ConditionKind.PlannedTreatment) {
						result.ListProcNumsTreatmentPlanned.Add(procedure.ProcNum);
					}
					result.ListWarningTexts.Add(GetPlace(item)+": "+Lans.g("Dictation","added, but what follows an entry was not finished. Open the procedure and save it."));
				}
				TakeSaved(observationItems,item,procedure?.ProcNum??0,result,isLineTheApis);
				if(item.IsMarkMissingToo) {
					MarkMissingToo(item,observationItems.PatNum,result);
				}
			}
			if(!ProceduresArea.IsOn() && (result.ListProcNumsAdded.Count>0 || result.ListProcNumsSetComplete.Count>0)) {
				ODException.SwallowAnyException(() => Signalods.SetInvalid(InvalidType.BillingList));//what was saved is still to be told
			}
			return result;
		}

		///<summary>The implant or pontic is on the chart; its tooth, as Missing/Primary's button marks it.</summary>
		private void MarkMissingToo(ObservationItem item,long patNum,ObservationSaveResult result) {
			bool isLineTheApis;
			try {
				isLineTheApis=Api.Clinical.ToothSaves.SetMissingDictated(patNum,item.ToothNum);
				result.ListTeethMissing.Add(item.ToothNum);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ODException.SwallowAnyException(() => Logger.WriteLine("Marking a dictated tooth missing failed: "+ex.GetType().Name,"Dictation"));
				result.ListWarningTexts.Add(GetPlace(item)+": "+Lans.g("Dictation","added, but the tooth could not be marked missing. Mark it in Missing/Primary."));
				return;
			}
			if(isLineTheApis) {
				return;
			}
			ODException.SwallowAnyException(() => SecurityLogs.MakeLogEntry(EnumPermType.ProcEdit,patNum,GetPlace(item)+", "+Lans.g("Dictation","marked missing")+", "
				+Lans.g("Dictation","entered from dictation.")));
		}

		///<summary>Under a prompt of a completed procedure the user can remove a line, untick it or change it, and what is said meanwhile can correct it.</summary>
		private static bool IsStillWanted(ObservationItems observationItems,ObservationItem item) {
			ObservationItem? itemNow=observationItems.ListItems.FirstOrDefault(x => x.Id==item.Id);
			return itemNow!=null && itemNow.IsTicked && itemNow.GetSaveKey()==item.GetSaveKey();
		}

		///<summary>One that was removed or unticked is what the user wants; one that changed otherwise is to be looked at.</summary>
		private static void SetNotWanted(ObservationItems observationItems,ObservationItem item,ObservationSaveResult result) {
			ObservationItem? itemNow=observationItems.ListItems.FirstOrDefault(x => x.Id==item.Id);
			if(itemNow==null || itemNow.IsUntickedByHand) {
				return;
			}
			observationItems.SetSaveError(item.Id,TextChangedMeanwhile);
			result.CountFailed++;
		}

		private static string TextChangedMeanwhile {
			get {
				return Lans.g("Dictation","This line was changed while others were added. Look at it again.");
			}
		}

		///<summary>It is on the chart: out of the list before anything else, so that nothing that fails here can have it added twice, or lose what was saved.</summary>
		private void TakeSaved(ObservationItems observationItems,ObservationItem item,long procNum,ObservationSaveResult result,bool isLineTheApis=false) {
			observationItems.SetSaved(item);
			result.CountSaved++;
			try {
				AddNoteLine(result,item,procNum);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				string place="";
				ODException.SwallowAnyException(() => place=GetPlace(item)+": ");
				result.ListWarningTexts.Add(place+Lans.g("Dictation","added, but its line for the visit's note could not be made."));
			}
			if(isLineTheApis || (procNum>0 && ProceduresArea.IsOn())) {
				return;//MA-ROUTE-PROC: the API wrote the line of a procedure with it, or of a missing tooth
			}
			ODException.SwallowAnyException(() => SecurityLogs.MakeLogEntry(EnumPermType.ProcEdit,observationItems.PatNum,GetLogText(item)));
		}

		///<summary>The line of the visit's note for a finding: "#19 O: watch nineteen, incipient caries on the occlusal". Of dictated treatment, what was said of it, or "".</summary>
		public static string GetNoteLine(ObservationItem item,ToothNumberingNomenclature numbering) {
			if(item.IsDraftedTreatment) {
				return GetTreatmentNoteLine(item,numbering);
			}
			string place=item.ToothNum=="" ? (item.Area=="" ? "" : item.Area+": ")
				: "#"+Tooth.Display(item.ToothNum,numbering)+(item.Surfaces=="" ? "" : " "+Tooth.SurfTidyFromDbToDisplay(item.Surfaces,item.ToothNum))+": ";
			string note=item.Draft==null ? "" : item.Draft.Note.Trim();//a dictated finding of which more was said
			return place+item.Spoken.Words+(note=="" || item.Spoken.Words.Contains(note,StringComparison.OrdinalIgnoreCase) ? "" : "; "+note);
		}

		private string GetPlace(ObservationItem item) {
			if(item.IsDraftedTreatment) {
				return GetTreatmentPlace(item,_numbering);
			}
			return item.ToothNum=="" ? (item.Area=="" ? Lans.g("Dictation","Mouth") : item.Area) : "#"+Tooth.Display(item.ToothNum,_numbering);
		}

		///<summary>Code, place and status; never what was said.</summary>
		private string GetLogText(ObservationItem item) {
			if(item.IsDraftedTreatment) {
				return GetPlace(item)+", "+ProcedureCodes.GetStringProcCode(item.ProcedurePlanned?.CodeNum??item.CodeNum)+", "+item.GetProcStatus()+", "
					+Lans.g("Dictation","entered from dictation.");
			}
			string what=item.Kind==ConditionKind.MissingTooth ? Lans.g("Dictation","marked missing")
				: (item.CodeNum==0 ? Lans.g("Dictation","finding for the note") : ProcedureCodes.GetStringProcCode(item.CodeNum)+", "+item.GetProcStatus());
			return GetPlace(item)+(item.Surfaces=="" || item.ToothNum=="" ? "" : " "+Tooth.SurfTidyFromDbToDisplay(item.Surfaces,item.ToothNum))+", "+what+", "
				+Lans.g("Dictation","entered from dictation.");
		}

		///<summary>Enters procedures as the Chart does without its edit window (ControlChart.AddQuick), with what is read once for all of them.</summary>
		private sealed class ProcedureEntry {
			private readonly PatientData _patientData;
			private readonly List<Fee> _listFees=new List<Fee>();
			private readonly List<SubstitutionLink> _listSubstitutionLinks=new List<SubstitutionLink>();
			///<summary>READS-TP: the fee and what else nobody said are the OpenPMS API's to fill in, so nothing is read for them.</summary>
			private readonly bool _isLeftToApi=ProcedureSaves.IsLeftToApi(Api.ApiArea.Clinical);

			public ProcedureEntry(PatientData patientData,IEnumerable<long> codeNums,long provNum) {
				_patientData=patientData;
				if(_isLeftToApi) {
					return;
				}
				List<ProcedureCode> listProcedureCodes=codeNums.Distinct().Select(x => ProcedureCodes.GetProcCode(x)).ToList();
				_listSubstitutionLinks=SubstitutionLinks.GetAllForPlans(patientData.ListInsPlans);
				long discountPlanNum=DiscountPlanSubs.GetDiscountPlanNumForPat(patientData.PatNum);
				_listFees=Fees.GetListFromObjects(listProcedureCodes,null,//no proc, so medical code won't have changed
					new List<long> { provNum },patientData.Patient.PriProv,patientData.Patient.SecProv,patientData.Patient.FeeSched,patientData.ListInsPlans,
					new List<long> { patientData.Patient.ClinicNum },patientData.ListAppointments,_listSubstitutionLinks,discountPlanNum);
				if(!ProceduresArea.IsOn() && listProcedureCodes.Any(x => !ProcAddHelper.IsBrokenApptCode(x.ProcCode))) {
					Procedures.SetDateFirstVisit(DateTime.Today,1,patientData.Patient);
				}
			}

			public void Add(Procedure procedure,ProcStat procStat,long provNum,DateTime date,string note,long priorityNum,long prognosisNum,IReadOnlyList<long> listTreatPlanNums) {
				if(ProcedureCodes.AreAnyProcCodesHidden(procedure.CodeNum)) {
					throw new ODException(Lans.g("Dictation","The code is in a hidden category."));
				}
				if(!ChartModules.IsToothSelectionValidForTxArea(procedure)) {
					throw new ODException(Lans.g("Dictation","The code does not take what was said."));
				}
				procedure.DateTP=date;
				if(note!="") {
					procedure.UserNum=Security.CurUser.UserNum;
				}
				if(ProceduresArea.IsOn()) {
					AddRouted(procedure,procStat,provNum,note,priorityNum,prognosisNum,listTreatPlanNums);
					return;
				}
				List<ClaimProc> listClaimProcs=new List<ClaimProc>();
				List<ClaimProcHist> listClaimProcHistsLoop=new List<ClaimProcHist>();
				if(!ChartModules.AddProcHelper(procedure,_listFees,_patientData,procStat,null,new List<TreatPlan>(),_listSubstitutionLinks,priorityNum,
					listTreatPlanNums.ToList(),ref listClaimProcs,ref listClaimProcHistsLoop,diagnosisNum:0,prognosisNum:prognosisNum,provNum:provNum,note:note))
				{
					throw new ODException(Lans.g("Dictation","It could not be saved. Try again."));
				}
				ChartModules.AddProcSetCompleteHelper(procedure);
			}

			///<summary>MA-ROUTE-PROC: one item through the OpenPMS API, by itself, so that each line is saved or refused alone. An auto code's suggestion is not taken: the
			///code is what was said, as in the program.</summary>
			private void AddRouted(Procedure procedure,ProcStat procStat,long provNum,string note,long priorityNum,long prognosisNum,IReadOnlyList<long> listTreatPlanNums) {
				if(_isLeftToApi) {
					procedure.PatNum=_patientData.PatNum;
					procedure.ProcStatus=procStat;
					if(procStat!=ProcStat.EO) {
						procedure.ProcDate=procedure.DateTP;
					}
					procedure.Priority=priorityNum;
					procedure.Prognosis=prognosisNum;
					procedure.ProvNum=provNum;
					if(procStat!=ProcStat.C && procStat!=ProcStat.TP) {
						procedure.Note=note;
					}
				}
				else if(!ChartModules.SetFieldsForEntry(procedure,_listFees,_patientData,procStat,priorityNum,diagnosisNum:0,prognosisNum:prognosisNum,provNum:provNum,note:note)) {
					throw new ODException(Lans.g("Dictation","It could not be saved. Try again."));
				}
				try {
					ProceduresArea.IsRouted();//throws when the API cannot be used
					ProcedureSaves.Add(_patientData.PatNum,new List<Procedure> { procedure },listTreatPlanNums.ToList(),null,ProcedureSources.Dictation,
						x => x.Code==ProcedureCalls.CodeAutoCode ? ProcedureCalls.No : x.Code==Api.Ledger.EnteredAgain.CodeEnteredAgain ? Api.Ledger.EnteredAgain.ChoiceSame//the window still has it from the save before
							: null,
						arrayColumnsTyped:_isLeftToApi ? ProcedureSaves.GetColumnsTyped(nameof(Procedure.ProvNum),nameof(Procedure.Prognosis)) : null);
				}
				catch(Api.ApiException ex) {
					throw new ODException(ProcedureCalls.GetPlainText(ex),ex);
				}
				_patientData.ListProcedures.Add(procedure);
			}
		}
	}
}
