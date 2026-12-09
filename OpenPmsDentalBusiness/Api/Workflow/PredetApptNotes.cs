// PREDET-3 (docs/specs/predetermination-decision.md, section 5): what the appointment window says about the predeterminations of the procedures on
// the appointment, from the OpenPMS API's states: when the answer is expected, that a visit booked before then has the patient's portion as an
// estimate, the payer's figures once answered, and a warning when the payer's estimate lapses before the visit. Kept out of the window so it is
// testable without one. The program files no task; the API's follow-up job does.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>The appointment window's predetermination note: its lines, the warnings first (drawn in the warning colour).</summary>
	public sealed class PredetApptNote {
		public List<string> ListLines { get; }=new List<string>();
		///<summary>How many of the first lines are warnings.</summary>
		public int CountWarningLines { get; set; }

		public bool IsWarning {
			get {
				return CountWarningLines>0;
			}
		}

		public bool IsEmpty {
			get {
				return ListLines.Count==0;
			}
		}

		public string Text {
			get {
				return string.Join("\r\n",ListLines);
			}
		}
	}

	public static class PredetApptNotes {
		///<summary>The note for an appointment on dateAppt (null for a planned or unscheduled appointment, which has no day yet) holding the procedures
		///listed (their codes and the API's states, a state null when the API has none). One line per kind, the warnings first (the window shows
		///two lines):
		///- Sent, the visit before the latest expected date: "Predetermination expected about 12/13: the patient's portion is an estimate until then."
		///  (the design's sentence, said once however many are out); else "Predetermination sent 12/06, expected about 12/13."
		///- Answered: "Predetermination answered for D2740: the plan pays $820, the patient $430."
		///- Answered and lapsing before the visit, or Lapsed: a warning naming the codes and the date, and how to ask again: "Estimate for D2740 lapses
		///  6/12/2027, before this visit: tick it again in Treatment Plan."</summary>
		public static PredetApptNote GetNote(DateTime? dateAppt,IEnumerable<(string ProcCode,WorkflowPredetermination? State)> listProcs,CultureInfo culture) {
			PredetApptNote predetApptNote=new PredetApptNote();
			List<string> listInfo=new List<string>();
			List<(string ProcCode,WorkflowPredetermination State)> listStates=listProcs.Where(x => x.State!=null)
				.Select(x => (x.ProcCode,x.State!)).ToList();
			DateOnly? dateOnlyAppt=dateAppt==null || dateAppt.Value.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(dateAppt.Value);
			//Sent: when the answer is expected.
			List<WorkflowPredetermination> listSent=listStates.Where(x => x.State.State==PredetLogic.STATE_SENT).Select(x => x.State).ToList();
			if(listSent.Count>0) {
				DateOnly? dateExpected=listSent.Where(x => x.DateExpected!=null).Select(x => x.DateExpected).Max();
				DateOnly? dateSent=listSent.Where(x => x.DateSent!=null).Select(x => x.DateSent).Min();
				if(dateExpected!=null && dateOnlyAppt!=null && dateOnlyAppt.Value<dateExpected.Value) {
					listInfo.Add("Predetermination expected about "+PredetLogic.FormatMonthDay(dateExpected.Value,culture)
						+": the patient's portion is an estimate until then.");
				}
				else if(dateExpected!=null) {
					listInfo.Add("Predetermination sent"+(dateSent==null ? "" : " "+PredetLogic.FormatMonthDay(dateSent.Value,culture))
						+", expected about "+PredetLogic.FormatMonthDay(dateExpected.Value,culture)+".");
				}
				else {
					listInfo.Add("Predetermination sent"+(dateSent==null ? "" : " "+PredetLogic.FormatMonthDay(dateSent.Value,culture))
						+", not answered yet.");
				}
			}
			//Answered: the payer's figures; a warning when the estimate lapses before the visit.
			List<string> listLapsing=new List<string>();
			DateOnly? dateLapsesFirst=null;
			foreach((string ProcCode,WorkflowPredetermination State) item in listStates.Where(x => x.State.State==PredetLogic.STATE_ANSWERED)) {
				listInfo.Add("Predetermination answered for "+item.ProcCode+": the plan pays "+PredetLogic.FormatMoney(item.State.PlanPays,culture)
					+", the patient "+PredetLogic.FormatMoney(item.State.PatientPays,culture)+".");
				if(item.State.DateLapses!=null && dateOnlyAppt!=null && dateOnlyAppt.Value>item.State.DateLapses.Value) {
					listLapsing.Add(item.ProcCode);
					if(dateLapsesFirst==null || item.State.DateLapses.Value<dateLapsesFirst.Value) {
						dateLapsesFirst=item.State.DateLapses.Value;
					}
				}
			}
			if(listLapsing.Count>0) {
				//Short enough for one line of the window's note, so the figures still show under it.
				predetApptNote.ListLines.Add("Estimate for "+string.Join(", ",listLapsing)+" lapses "+PredetLogic.FormatDate(dateLapsesFirst!.Value,culture)
					+", before this visit: tick it again in Treatment Plan.");
				predetApptNote.CountWarningLines++;
			}
			List<string> listLapsed=listStates.Where(x => x.State.State==PredetLogic.STATE_LAPSED).Select(x => x.ProcCode).ToList();
			if(listLapsed.Count>0) {
				predetApptNote.ListLines.Add("Estimate for "+string.Join(", ",listLapsed)+" has lapsed: tick it again in Treatment Plan.");
				predetApptNote.CountWarningLines++;
			}
			predetApptNote.ListLines.AddRange(listInfo);
			return predetApptNote;
		}
	}
}
