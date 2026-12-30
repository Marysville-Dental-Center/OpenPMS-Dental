// Dictated treatment onto the chart (SCRIBE-4; docs/port-notes/SCRIBE-4.md): a planned procedure set complete as the Chart's Set Complete does it (ProcStatusChange), after it was
// read again; and the lines for the visit's note. The program keeps a visit's notes in its group note and shows a procedure's own note read only (FB-3), so what was said goes into
// those lines, never into a procedure's note. What was said is patient data: never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Speech.Charting {
	///<summary>A line for the group note of a visit.</summary>
	public sealed class ObservationNoteLine {
		public string Text { get; internal set; }="";
		///<summary>The visit: the procedure's date and clinic, as GroupNoteDefaultNotes finds its group note. A procedure of an earlier appointment has that date.</summary>
		public DateTime DateVisit { get; internal set; }
		public long ClinicNum { get; internal set; }
		///<summary>0 for a line without a procedure.</summary>
		public long ProcNum { get; internal set; }
		///<summary>The dictation it comes from, 0 for one said live.</summary>
		public long JobNum { get; internal set; }

		public override string ToString() {
			return nameof(ObservationNoteLine);
		}
	}

	public sealed partial class ObservationSaveResult {
		///<summary>Those of ListProcNums that are planned treatment: the Chart's preauthorization reminder and planned-appointment prompt are about them.</summary>
		public IReadOnlyList<long> ListProcNumsPlanned {
			get {
				return ListProcNumsTreatmentPlanned;
			}
		}

		///<summary>Planned procedures that are complete now. They are not among ListProcNums.</summary>
		public IReadOnlyList<long> ListProcNumsCompleted {
			get {
				return ListProcNumsSetComplete;
			}
		}

		///<summary>ListNoteLines, each with its visit.</summary>
		public IReadOnlyList<ObservationNoteLine> ListVisitLines {
			get {
				return ListLinesOfVisits;
			}
		}
	}

	public sealed partial class ObservationSaver {
		///<summary>Keeps what the change would show as the line's reason, and passes the rest on to the Chart.</summary>
		private sealed class ReasonUi:IProcStatusChangeUi {
			private readonly IProcStatusChangeUi _iProcStatusChangeUi;
			private readonly Func<bool> _funcIsStillWanted;
			public readonly List<string> ListReasons=new List<string>();

			public ReasonUi(IProcStatusChangeUi iProcStatusChangeUi,Func<bool> funcIsStillWanted) {
				_iProcStatusChangeUi=iProcStatusChangeUi;
				_funcIsStillWanted=funcIsStillWanted;
			}

			public void Show(string text) {
				ListReasons.Add(text);
			}

			public bool AskYesNo(string text) {
				return _iProcStatusChangeUi.AskYesNo(text);
			}

			public void Changing(Procedure procedureNew,Procedure procedureOld) {
				_iProcStatusChangeUi.Changing(procedureNew,procedureOld);
				if(!_funcIsStillWanted()) {
					throw new ODException(TextChangedMeanwhile);//right before it is saved
				}
			}

			public void Completed(List<string> listProcCodes,long patNum) {
				_iProcStatusChangeUi.Completed(listProcCodes,patNum);
			}
		}

		///<summary>Sets the planned procedure of the item complete, as the Chart does for one selected procedure. False, and nothing is changed, with the reason. True with a warning
		///when it is complete and something after it failed: tried again it would be done twice. funcIsStillWanted: the line is as it was, asked again after every prompt before the
		///change.</summary>
		private bool SetComplete(ObservationItem item,PatientData patientData,ObservationSaveResult result,Func<bool> funcIsStillWanted,out string error) {
			error="";
			ReasonUi reasonUi=new ReasonUi(_iProcStatusChangeUi!,funcIsStillWanted);
			Procedure procedureMatched=item.ProcedurePlanned!;
			string procCode=ProcedureCodes.GetStringProcCode(procedureMatched.CodeNum,doThrowIfMissing:false);
			try {
				//Read right before: another computer may have completed, changed or deleted it since the list was checked.
				Procedure? procedure=Procedures.GetOneProc(item.ProcNumPlanned,false);
				if(procedure==null || procedure.ProcNum==0 || procedure.PatNum!=patientData.PatNum || !IsAsMatched(procedure,procedureMatched)) {
					error=Lans.g("Dictation","The planned procedure was completed, changed or deleted meanwhile. Look at this line again.");
					return false;
				}
				//Dictated on another day it is completed with that day, by the Chart's rules for a typed date, and by the one it has for today: not with an appointment after it.
				DateTime date=item.DateOther??_date;
				Appointment? appointment=item.DateOther==null || procedure.AptNum==0 ? null : Appointments.GetOneApt(procedure.AptNum);
				if(appointment!=null && appointment.AptDateTime.Date>date.Date) {
					error=Lans.g("Dictation","Not allowed: the planned procedure is on the appointment of")+" "+appointment.AptDateTime.ToShortDateString()+", "
						+Lans.g("Dictation","after the day it was dictated. Choose today's date in More, Date, if it was done then.");
					return false;
				}
				//With the procedures before it in this list, as the Chart has read it again after each.
				if(!Api.Procs.ProcedureSaves.IsLeftToApi(Api.ApiArea.Clinical)) {
					patientData.ListClaimProcHists=ClaimProcs.GetPatientData(patientData.PatNum,patientData.ListBenefits,patientData.ListPatPlans,patientData.ListInsPlans,
						patientData.ListInsSubs);
				}
				if(!ProcStatusChange.CanChange(patientData,ProcStat.C,procedure.ProcNum,procCode,procedure.CodeNum,date,isCheckDb:true,isSilent:false,reasonUi)) {
					error=reasonUi.ListReasons.LastOrDefault()??Lans.g("Dictation","It could not be saved. Try again.");
					return false;
				}
				ProcStatusChange.Change(patientData,new List<long> { procedure.ProcNum },ProcStat.C,date,reasonUi,_provNum,isDictated:true);
				result.ListWarningTexts.AddRange(reasonUi.ListReasons.Select(x => GetPlace(item)+": "+x));
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				//The type only: a database message can quote what was said.
				ODException.SwallowAnyException(() => Logger.WriteLine("Setting a dictated procedure complete failed: "+ex.GetType().Name,"Dictation"));
				if(!IsComplete(item.ProcNumPlanned)) {
					error=ex is ODException ? Api.Procs.ProcedureCalls.GetTextShown(ex) : Lans.g("Dictation","It could not be saved. Try again.");
					return false;
				}
				result.ListWarningTexts.Add(GetPlace(item)+": "+Lans.g("Dictation","set complete, but what follows it was not finished. Open the procedure and save it."));
			}
			result.ListProcNumsSetComplete.Add(item.ProcNumPlanned);
			return true;
		}

		private static bool IsAsMatched(Procedure procedure,Procedure procedureMatched) {
			return (procedure.ProcStatus==ProcStat.TP || procedure.ProcStatus==ProcStat.TPi) && procedure.ProcStatus==procedureMatched.ProcStatus
				&& procedure.CodeNum==procedureMatched.CodeNum && (procedure.ToothNum??"")==(procedureMatched.ToothNum??"") && (procedure.Surf??"")==(procedureMatched.Surf??"")
				&& (procedure.ToothRange??"")==(procedureMatched.ToothRange??"") && procedure.AptNum==procedureMatched.AptNum
				&& procedure.ProcFeeTotal==procedureMatched.ProcFeeTotal;//what the line and the button said is charged
		}

		private static bool IsComplete(long procNum) {
			try {
				return Procedures.GetOneProc(procNum,false)?.ProcStatus==ProcStat.C;
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				return false;//The database does not answer. The next try reads the procedure before it does anything.
			}
		}

		///<summary>The item's line of its visit's note, when something was said that belongs in it.</summary>
		private void AddNoteLine(ObservationSaveResult result,ObservationItem item,long procNum) {
			string line=item.Kind==ConditionKind.Finding || item.IsDraftedTreatment ? GetNoteLine(item,_numbering) : "";
			if(line=="") {
				return;
			}
			ObservationNoteLine observationNoteLine=new ObservationNoteLine { Text=line,ProcNum=procNum,DateVisit=item.DateOther??_date,JobNum=item.JobNum };
			Procedure? procedure=null;
			ODException.SwallowAnyException(() => procedure=procNum==0 ? null : Procedures.GetOneProc(procNum,false));
			if(procedure!=null) {
				observationNoteLine.ClinicNum=procedure.ClinicNum;
				if(procedure.ProcDate.Year>1880) {
					observationNoteLine.DateVisit=procedure.ProcDate.Date;
				}
			}
			result.ListLines.Add(line);
			result.ListLinesOfVisits.Add(observationNoteLine);
		}

		///<summary>"#3 MO Z0002, completed: two carpules lidocaine with epi, shade A2"; "" when nothing was said beyond the procedure itself.</summary>
		private static string GetTreatmentNoteLine(ObservationItem item,ToothNumberingNomenclature numbering) {
			string text=string.Join("; ",new[] { item.Draft!.Words,item.Draft.Note }.Select(x => x.Trim().TrimEnd('.',';')).Where(x => x!="").Distinct(StringComparer.Ordinal));
			if(text=="") {
				return "";
			}
			string what;
			switch(item.GetProcStatus()) {
				case ProcStat.TP:
					what=Lans.g("Dictation","planned");
					break;
				case ProcStat.C:
					what=Lans.g("Dictation","completed");
					break;
				default:
					what=Lans.g("Dictation","existing");
					break;
			}
			return GetTreatmentPlace(item,numbering)+" "+ProcedureCodes.GetStringProcCode(item.ProcedurePlanned?.CodeNum??item.CodeNum)+", "+what+": "+text;
		}

		///<summary>"#3 MO", "UR", "#3, 4, 5", "Mouth". Of a planned procedure set complete, as it is planned.</summary>
		private static string GetTreatmentPlace(ObservationItem item,ToothNumberingNomenclature numbering) {
			Procedure procedure=item.IsSetComplete ? item.ProcedurePlanned! : ObservationItems.CreateProcedure(item,ProcedureCodes.GetProcCode(item.CodeNum));
			string place=ObservationItems.GetPlaceText(procedure,numbering);
			return place=="" ? Lans.g("Dictation","Mouth") : place;
		}
	}
}
