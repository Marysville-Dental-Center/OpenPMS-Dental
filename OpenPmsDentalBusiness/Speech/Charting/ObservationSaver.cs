// Adds the ticked items of an exam to the patient's chart (SCRIBE-2; docs/specs/scribing.md, 7.1; docs/port-notes/SCRIBE-2.md): each as the Chart module's own buttons
// enter it, through the same business methods (ToothInitials.SetValue for a missing tooth; ChartModules.AddProcHelper and AddProcSetCompleteHelper for a procedure of
// status EO, EC or Cn), one after another. One that fails stays in the list with its reason, and the others are saved.
// What was said is patient data: it goes into a finding's procedure note and into the lines for the visit's note, never into a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Speech.Charting {
	///<summary>What ObservationSaver.Save did.</summary>
	public sealed class ObservationSaveResult {
		internal readonly List<long> ListProcNumsAdded=new List<long>();
		internal readonly List<string> ListTeethMissing=new List<string>();
		internal readonly List<string> ListLines=new List<string>();
		internal readonly List<string> ListWarningTexts=new List<string>();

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

		///<summary>A line for each finding, for the visit's note: the window appends them to it (the note is not touched here).</summary>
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
	public sealed class ObservationSaver {
		private readonly long _provNum;
		private readonly DateTime _date;
		private readonly ToothNumberingNomenclature _numbering;

		///<summary>provNum is the provider speaking (the microphone's), the provider of every item. date is the Chart's date for new entries, today when its box is
		///empty.</summary>
		public ObservationSaver(long provNum,DateTime date,ToothNumberingNomenclature numbering) {
			_provNum=provNum;
			_date=date;
			_numbering=numbering;
		}

		///<summary>Adds the ticked items: missing teeth first, then existing work, then findings, as they depend on each other. The chart is read again before: an item with a mark
		///that was not there when the user saw it is not added.</summary>
		public ObservationSaveResult Save(ObservationItems observationItems) {
			Meth.NoCheckMiddleTierRole();
			ObservationSaveResult result=new ObservationSaveResult();
			Provider? provider=Providers.GetFirstOrDefault(x => x.ProvNum==_provNum);
			if(_provNum==0 || provider==null || provider.IsHidden) {
				result.Error=Lans.g("Dictation","Choose the provider who dictated the exam.");
				return result;
			}
			PatientData patientData=new PatientData();
			patientData.SetPatNum(observationItems.PatNum);
			patientData.FillIfNeeded(EnumPdTable.Patient,EnumPdTable.InsSub,EnumPdTable.InsPlan,EnumPdTable.PatPlan,EnumPdTable.Benefit,EnumPdTable.ClaimProcHist,
				EnumPdTable.Appointment,EnumPdTable.Procedure,EnumPdTable.ToothInitial);
			if(patientData.Patient==null) {
				result.Error=Lans.g("Dictation","Patient not found.");
				return result;
			}
			List<int> listIdsTicked=observationItems.ListItems.Where(x => x.IsTicked).Select(x => x.Id).ToList();
			observationItems.SetChartFacts(ChartFacts.FromPatientData(patientData));
			foreach(ObservationItem item in observationItems.ListItems.Where(x => listIdsTicked.Contains(x.Id) && !x.IsTicked).ToList()) {
				observationItems.SetSaveError(item.Id,Lans.g("Dictation","The chart has changed. Look at this line again."));
				result.CountFailed++;
			}
			List<ObservationItem> listItems=observationItems.ListItems.Where(x => x.IsTicked).OrderBy(x => (int)x.Kind).ThenBy(x => x.Id).ToList();
			ProcedureEntry? procedureEntry=null;
			foreach(ObservationItem item in listItems) {
				Procedure? procedure=null;
				try {
					if(item.Kind==ConditionKind.MissingTooth) {
						ToothInitials.SetValue(observationItems.PatNum,item.ToothNum,ToothInitialType.Missing);
						result.ListTeethMissing.Add(item.ToothNum);
					}
					else if(!item.IsNoteOnly) {
						procedureEntry??=new ProcedureEntry(patientData,listItems.Where(x => x.CodeNum!=0).Select(x => x.CodeNum),_provNum);
						procedure=ObservationItems.CreateProcedure(item,ProcedureCodes.GetProcCode(item.CodeNum));
						procedureEntry.Add(procedure,item.GetProcStatus(),_provNum,_date,item.Kind==ConditionKind.Finding ? item.Spoken.Words : "");
						result.ListProcNumsAdded.Add(procedure.ProcNum);
					}
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					//The type only: a database message can quote what was said.
					ODException.SwallowAnyException(() => Logger.WriteLine("Adding a dictated item to the chart failed: "+ex.GetType().Name,"Dictation"));
					if(procedure==null || procedure.ProcNum==0) {
						observationItems.SetSaveError(item.Id,ex is ODException ? ex.Message : Lans.g("Dictation","It could not be saved. Try again."));
						result.CountFailed++;
						continue;
					}
					//It is on the chart: left in the list it would be added twice.
					result.ListProcNumsAdded.Add(procedure.ProcNum);
					result.ListWarningTexts.Add(GetPlace(item)+": "+Lans.g("Dictation","added, but what follows an entry was not finished. Open the procedure and save it."));
				}
				if(item.Kind==ConditionKind.Finding) {
					result.ListLines.Add(GetNoteLine(item,_numbering));
				}
				ODException.SwallowAnyException(() => SecurityLogs.MakeLogEntry(EnumPermType.ProcEdit,observationItems.PatNum,GetLogText(item)));
				observationItems.SetSaved(item.Id);
				result.CountSaved++;
			}
			if(result.ListProcNumsAdded.Count>0) {
				Signalods.SetInvalid(InvalidType.BillingList);
			}
			return result;
		}

		///<summary>The line of the visit's note for a finding: "#19 O: watch nineteen, incipient caries on the occlusal".</summary>
		public static string GetNoteLine(ObservationItem item,ToothNumberingNomenclature numbering) {
			string place=item.ToothNum=="" ? (item.Area=="" ? "" : item.Area+": ")
				: "#"+Tooth.Display(item.ToothNum,numbering)+(item.Surfaces=="" ? "" : " "+Tooth.SurfTidyFromDbToDisplay(item.Surfaces,item.ToothNum))+": ";
			return place+item.Spoken.Words;
		}

		private string GetPlace(ObservationItem item) {
			return item.ToothNum=="" ? (item.Area=="" ? Lans.g("Dictation","Mouth") : item.Area) : "#"+Tooth.Display(item.ToothNum,_numbering);
		}

		///<summary>Code, place and status; never what was said.</summary>
		private string GetLogText(ObservationItem item) {
			string what=item.Kind==ConditionKind.MissingTooth ? Lans.g("Dictation","marked missing")
				: (item.CodeNum==0 ? Lans.g("Dictation","finding for the note") : ProcedureCodes.GetStringProcCode(item.CodeNum)+", "+item.GetProcStatus());
			return GetPlace(item)+(item.Surfaces=="" || item.ToothNum=="" ? "" : " "+Tooth.SurfTidyFromDbToDisplay(item.Surfaces,item.ToothNum))+", "+what+", "
				+Lans.g("Dictation","entered from dictation.");
		}

		///<summary>Enters procedures as the Chart does without its edit window (ControlChart.AddQuick), with what is read once for all of them.</summary>
		private sealed class ProcedureEntry {
			private readonly PatientData _patientData;
			private readonly List<Fee> _listFees;
			private readonly List<SubstitutionLink> _listSubstitutionLinks;

			public ProcedureEntry(PatientData patientData,IEnumerable<long> codeNums,long provNum) {
				_patientData=patientData;
				List<ProcedureCode> listProcedureCodes=codeNums.Distinct().Select(x => ProcedureCodes.GetProcCode(x)).ToList();
				_listSubstitutionLinks=SubstitutionLinks.GetAllForPlans(patientData.ListInsPlans);
				long discountPlanNum=DiscountPlanSubs.GetDiscountPlanNumForPat(patientData.PatNum);
				_listFees=Fees.GetListFromObjects(listProcedureCodes,null,//no proc, so medical code won't have changed
					new List<long> { provNum },patientData.Patient.PriProv,patientData.Patient.SecProv,patientData.Patient.FeeSched,patientData.ListInsPlans,
					new List<long> { patientData.Patient.ClinicNum },patientData.ListAppointments,_listSubstitutionLinks,discountPlanNum);
				if(listProcedureCodes.Any(x => !ProcAddHelper.IsBrokenApptCode(x.ProcCode))) {
					Procedures.SetDateFirstVisit(DateTime.Today,1,patientData.Patient);
				}
			}

			public void Add(Procedure procedure,ProcStat procStat,long provNum,DateTime date,string note) {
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
				List<ClaimProc> listClaimProcs=new List<ClaimProc>();
				List<ClaimProcHist> listClaimProcHistsLoop=new List<ClaimProcHist>();
				if(!ChartModules.AddProcHelper(procedure,_listFees,_patientData,procStat,null,new List<TreatPlan>(),_listSubstitutionLinks,0,new List<long>(),ref listClaimProcs,
					ref listClaimProcHistsLoop,diagnosisNum:0,prognosisNum:0,provNum:provNum,note:note))
				{
					throw new ODException(Lans.g("Dictation","It could not be saved. Try again."));
				}
				ChartModules.AddProcSetCompleteHelper(procedure);
			}
		}
	}
}
