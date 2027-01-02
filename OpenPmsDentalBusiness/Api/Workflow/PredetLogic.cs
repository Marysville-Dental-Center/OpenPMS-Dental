// PREDET-2 (docs/specs/predetermination-decision.md, sections 2 and 3): the rules of the Treatment Plan module's Predet column, kept out of the
// module so they are testable without a window or database: which procedures are candidates, what each cell shows (blank, ?, the two boxes, Sent,
// the payer's figures, Lapsed) from the OpenPMS API's state, what a click or Space decides, what the [PreAuth] marker, the Chart reminder and the
// appointment tag make of a decision, and which procedures the program puts in a preauthorization by itself. Section 7 (consistency audit F4): the
// one rule for which procedures need a predetermination (GetListing, GetNeeds), shared by the column, the marker, the reminder and the tag.
// Section 8 (consistency audit F7): a procedure that only treatment options the patient declined hold is the OpenPMS API's DeclinedOption (the rule
// is TreatPlanDeclines.GetDeclinedOnly, applied to the API's states by ApplyDeclinedOnly): no candidate, shown read-only, never made or sent.
// Patient data never goes to the log.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness.Api.Workflow {
	//The specification's Claim and ClaimProc (the claims move, OpenPMS-Dental-API 6631242) are generated into OpenPmsDentalBusiness.Api;
	//here the names mean the program's tables.
	using Claim=OpenPmsDentalBusiness.Claim;
	using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
	///<summary>What a Predet cell is (design section 2).</summary>
	public enum PredetCellKind {
		///<summary>Blank: not a candidate, not decided.</summary>
		None,
		///<summary>"?": a code the carrier or the practice lists, not decided yet.</summary>
		Candidate,
		///<summary>The provider said yes; the predetermination waits to go (the API's Waiting).</summary>
		Yes,
		///<summary>The provider said no (Declined).</summary>
		No,
		///<summary>In a sent preauthorization, not answered.</summary>
		Sent,
		///<summary>The payer's estimate is in.</summary>
		Answered,
		///<summary>The payer's estimate lapsed before the procedure was done.</summary>
		Lapsed,
		///<summary>The state could not be read (the API not answering, or not offering predeterminations).</summary>
		Unavailable,
		///<summary>Only treatment options the patient declined hold the procedure (the API's DeclinedOption, design section 8): read-only, never
		///sent, whatever the provider decided.</summary>
		DeclinedOption,
	}

	///<summary>One cell of the Predet column.</summary>
	public sealed class PredetCell {
		public PredetCellKind Kind { get; set; }
		public string Text { get; set; }="";
		///<summary>Shown on hover.</summary>
		public string ToolTip { get; set; }="";
		///<summary>Highlighted as the [PreAuth] flag is: a candidate not decided, a lapsed estimate.</summary>
		public bool IsHighlighted { get; set; }
		///<summary>A click or Space changes it (blank, ?, the two boxes, Lapsed); Sent and an answered estimate do not.</summary>
		public bool IsToggleable { get; set; }
	}

	///<summary>Which list names a procedure code for an insurance plan (design section 7).</summary>
	public enum PredetListing {
		///<summary>Neither the plan's carrier nor, for the primary plan, the practice lists it.</summary>
		None,
		///<summary>The plan's carrier lists it (carrier.PreAuthCodes), as Open Dental counts it.</summary>
		Carrier,
		///<summary>Only the practice's list (Setup > Predeterminations) names it, for the patient's primary plan.</summary>
		PracticeOnly,
	}

	///<summary>What the [PreAuth] marker, the Chart reminder and the appointment tag make of a procedure the carrier wants preauthorized.</summary>
	public enum PredetPreAuthNeed {
		///<summary>No decision: needed, as Open Dental shows it.</summary>
		Needed,
		///<summary>The provider said yes: shown as on its way.</summary>
		OnItsWay,
		///<summary>The provider said no, or it went out: no longer needed.</summary>
		NotNeeded,
	}

	public static class PredetLogic {
		///<summary>The display field's internal name (Setup > Display Fields, Treatment Plan).</summary>
		public const string DISPLAY_FIELD="Predet";
		///<summary>Its default width: "$1,250 / $1,430" in the grid's font at 100%.</summary>
		public const int COLUMN_WIDTH=92;
		public const string STATE_WAITING="Waiting";
		public const string STATE_DECLINED="Declined";
		public const string STATE_SENT="Sent";
		public const string STATE_ANSWERED="Answered";
		public const string STATE_LAPSED="Lapsed";
		///<summary>Only treatment options the patient declined hold the procedure (specification 0c97d67, design section 8).</summary>
		public const string STATE_DECLINED_OPTION="DeclinedOption";
		public const string DECISION_YES="Yes";
		public const string DECISION_NO="No";

		///<summary>The provider said yes and it is not sent yet: the program makes and sends it by itself. The API says Waiting also for a procedure in an
		///unsent preauthorization that somebody made by hand, with no decision: a person sends that one.</summary>
		public static bool IsToSend(WorkflowPredetermination? workflowPredetermination) {
			return workflowPredetermination?.State==STATE_WAITING && workflowPredetermination.Decision==DECISION_YES;
		}

		///<summary>The procedures to send (IsToSend) that the API's list of what is due leaves out: their preauthorization was reported as one that may have been sent
		///(MayHaveBeenSent), so only a person sends it again. None when the API doesn't offer that list (hashSetProcNumsDue null).</summary>
		public static List<long> GetMayHaveGone(List<WorkflowPredetermination> listStates,HashSet<long>? hashSetProcNumsDue) {
			if(hashSetProcNumsDue==null) {
				return new List<long>();
			}
			return listStates.Where(x => IsToSend(x) && !hashSetProcNumsDue.Contains(x.ProcNum)).Select(x => x.ProcNum).ToList();
		}
		///<summary>The two boxes (U+2611, U+2610).</summary>
		public const string TEXT_YES="☑";
		public const string TEXT_NO="☐";
		///<summary>The program sent it and nobody knows whether it arrived.</summary>
		public const string TEXT_IN_DOUBT="Sent?";
		///<summary>Ticked, and the job of the practice's server that sends it is paused.</summary>
		public const string TEXT_PAUSED="Paused";
		public const string TEXT_CANDIDATE="?";
		public const string TEXT_UNAVAILABLE="—";
		///<summary>The DeclinedOption cell's text, followed by the decline's month and day ("Declined 12/10"), as Sent is.</summary>
		public const string TEXT_DECLINED_OPTION="Declined";
		///<summary>The marker in front of the Description of a procedure the provider said yes to (design section 2, "shown as on its way").</summary>
		public const string MARKER_ON_ITS_WAY="[PreAuth on its way]";
		///<summary>The appointment tag for the same.</summary>
		public const string TAG_ON_ITS_WAY="PreAuth on its way";

		#region Candidates
		///<summary>True when the procedure code is in the carrier's list (carrier.PreAuthCodes) or the practice's (PredetSettings), as a code or in a
		///range. Neither decides: they only mark candidates.</summary>
		public static bool IsCandidateCode(string? procCode,string? carrierCodes,string? practiceCodes) {
			return GetListing(procCode,carrierCodes,practiceCodes,isPrimary:true)!=PredetListing.None;
		}

		///<summary>The one rule's first half (design section 7): which list names the procedure code for one insurance plan. The plan's carrier list
		///(carrierCodes) counts for every plan; the practice's list (practiceCodes) only for the patient's primary plan (isPrimary), as the program's
		///own predeterminations go to the primary plan only and a secondary one is made by hand. A code or a range; blank lists name nothing.</summary>
		public static PredetListing GetListing(string? procCode,string? carrierCodes,string? practiceCodes,bool isPrimary) {
			if(string.IsNullOrWhiteSpace(procCode)) {
				return PredetListing.None;
			}
			if(!string.IsNullOrWhiteSpace(carrierCodes) && ProcCodeRanges.Get(carrierCodes).Contains(procCode)) {
				return PredetListing.Carrier;
			}
			if(isPrimary && !string.IsNullOrWhiteSpace(practiceCodes) && ProcCodeRanges.Get(practiceCodes).Contains(procCode)) {
				return PredetListing.PracticeOnly;
			}
			return PredetListing.None;
		}

		///<summary>The plan whose carrier counts for the column: the patient's primary (Ordinal 1, else the lowest), as the program's own
		///predeterminations go to the primary plan only. Null when the patient has no plan.</summary>
		public static PatPlan? GetPrimary(IEnumerable<PatPlan>? listPatPlans,long patNum) {
			if(listPatPlans==null) {
				return null;
			}
			return listPatPlans.Where(x => x.PatNum==patNum).OrderBy(x => x.Ordinal).FirstOrDefault();
		}
		#endregion Candidates

		#region Cells
		///<summary>The cell for a procedure: from the API's state when it has one, else "?" for a candidate and blank otherwise. dateDeclinedOnly
		///(design section 8): when only options the patient declined hold the procedure, the latest of those declines (null otherwise): the
		///DeclinedOption cell shows it, and a lapsed estimate is then not asked for again. isInDoubt: the program sent it, and nobody knows whether it arrived
		///(PredetReasons.MAY_HAVE_BEEN_SENT); the API knows it as waiting. isSentByServer: PREDET-SERVER, the practice's server sends it, not this program; serverSending: how that is (PredetServerSending).</summary>
		public static PredetCell GetCell(bool isCandidate,WorkflowPredetermination? workflowPredetermination,CultureInfo culture,DateTime? dateDeclinedOnly=null,
			bool isInDoubt=false,bool isSentByServer=false,string? serverSending=null)
		{
			PredetCell predetCell=new PredetCell();
			string state=workflowPredetermination?.State??"";
			if(workflowPredetermination!=null && state==STATE_DECLINED_OPTION) {
				if(!isCandidate && string.IsNullOrEmpty(workflowPredetermination.Decision)) {
					predetCell.Kind=PredetCellKind.None;//Undecided and no candidate: blank, and nothing to decide on a declined option.
					return predetCell;
				}
				predetCell.Kind=PredetCellKind.DeclinedOption;
				predetCell.Text=TEXT_DECLINED_OPTION+(dateDeclinedOnly==null ? "" : " "+FormatMonthDay(DateOnly.FromDateTime(dateDeclinedOnly.Value),culture));
				predetCell.ToolTip=GetDeclinedOptionToolTip(workflowPredetermination,dateDeclinedOnly,culture);
				return predetCell;
			}
			if(workflowPredetermination==null || state=="") {
				if(!isCandidate) {
					predetCell.Kind=PredetCellKind.None;
					predetCell.IsToggleable=true;
					predetCell.ToolTip="Click to ask the payer for a predetermination of this procedure.";
					return predetCell;
				}
				predetCell.Kind=PredetCellKind.Candidate;
				predetCell.Text=TEXT_CANDIDATE;
				predetCell.IsHighlighted=true;
				predetCell.IsToggleable=true;
				predetCell.ToolTip="The patient's carrier or the practice lists this code for a predetermination. Click to ask for one, click again for none.";
				return predetCell;
			}
			switch(state) {
				case STATE_WAITING:
					predetCell.Kind=PredetCellKind.Yes;
					predetCell.Text=TEXT_YES;
					predetCell.IsToggleable=true;
					predetCell.ToolTip=IsToSend(workflowPredetermination) ? "A predetermination will be sent for this procedure. Click to send none."
						: "This procedure is in a preauthorization that was made by hand and is not sent yet: send it from Insurance Claims. Click to send none.";
					if(isSentByServer && IsToSend(workflowPredetermination)) {
						predetCell.ToolTip="A predetermination will be sent for this procedure: the practice's server sends it by itself, some minutes after the last tick. "
							+"If something stops it, Alerts say what. When that is done, take the tick away and set it again, or send it from Send Claims if it waits there. Click to send none.";
						if(serverSending==PredetServerSending.Paused) {
							predetCell.Text=TEXT_PAUSED;
							predetCell.IsHighlighted=true;
							predetCell.ToolTip="Waiting: the sending is turned off. Somebody paused the job of the practice's server that sends the predeterminations, so nothing is sent until it goes on. Click to send none.";
						}
						else if(serverSending==PredetServerSending.Failing) {
							predetCell.IsHighlighted=true;
							predetCell.ToolTip="A predetermination will be sent for this procedure, but the server's sending has a problem: see Alerts. Click to send none.";
						}
					}
					if(isInDoubt) {
						predetCell.Text=TEXT_IN_DOUBT;
						predetCell.IsHighlighted=true;
						predetCell.ToolTip="This predetermination may have been sent: nobody knows whether it arrived. Open PMS does not send it again by itself. "
							+"Ask the payer or the clearinghouse before you send it again. Click to send none.";
					}
					break;
				case STATE_DECLINED:
					predetCell.Kind=PredetCellKind.No;
					predetCell.Text=TEXT_NO;
					predetCell.IsToggleable=true;
					predetCell.ToolTip="No predetermination for this procedure. Click to ask for one.";
					break;
				case STATE_SENT:
					predetCell.Kind=PredetCellKind.Sent;
					predetCell.Text=workflowPredetermination.DateSent==null ? "Sent" : "Sent "+FormatMonthDay(workflowPredetermination.DateSent.Value,culture);
					predetCell.ToolTip=GetSentToolTip(workflowPredetermination,culture);
					break;
				case STATE_ANSWERED:
					predetCell.Kind=PredetCellKind.Answered;
					predetCell.Text=FormatMoney(workflowPredetermination.PlanPays,culture)+" / "+FormatMoney(workflowPredetermination.PatientPays,culture);
					predetCell.ToolTip=GetAnsweredToolTip(workflowPredetermination,culture);
					break;
				case STATE_LAPSED:
					predetCell.Kind=PredetCellKind.Lapsed;
					predetCell.Text="Lapsed";
					predetCell.ToolTip=workflowPredetermination.DateLapses==null ? "The payer's estimate lapsed."
						: "The payer's estimate lapsed on "+FormatDate(workflowPredetermination.DateLapses.Value,culture)+".";
					if(dateDeclinedOnly!=null) {
						//Section 8: sent before the patient chose, so it keeps its state; no new one for a declined option.
						predetCell.ToolTip+=" Only treatment options the patient declined hold this procedure, so no new predetermination is sent.";
						break;
					}
					predetCell.IsHighlighted=true;
					predetCell.IsToggleable=true;
					predetCell.ToolTip+=" Click to send a new predetermination.";
					break;
				default:
					//A state this version does not know (the specification adds values within v1): shown as read, never changed from here.
					predetCell.Kind=PredetCellKind.Unavailable;
					predetCell.Text=state;
					predetCell.ToolTip="This version of Open PMS does not know the predetermination state "+state+".";
					break;
			}
			return predetCell;
		}

		///<summary>The cell made read-only (a saved plan, a procedure no longer treatment planned, no Predetermination Decision permission): it no
		///longer toggles, its hover text loses the "Click ..." sentences and says why (reason, "" for none). A blank cell gets no hover text.</summary>
		public static PredetCell MakeReadOnly(PredetCell predetCell,string reason) {
			predetCell.IsToggleable=false;
			if(predetCell.Kind==PredetCellKind.None) {
				predetCell.ToolTip="";
				return predetCell;
			}
			List<string> listSentences=predetCell.ToolTip.Split(". ").Select(x => x.Trim()).Where(x => x!="" && !x.StartsWith("Click",StringComparison.Ordinal))
				.Select(x => x.EndsWith('.') ? x : x+".").ToList();
			if(!string.IsNullOrWhiteSpace(reason)) {
				listSentences.Add(reason.Trim());
			}
			predetCell.ToolTip=string.Join(" ",listSentences);
			return predetCell;
		}

		///<summary>The cell of a procedure when the states could not be read: the reason on hover.</summary>
		public static PredetCell GetUnavailableCell(string reason) {
			return new PredetCell { Kind=PredetCellKind.Unavailable,Text=TEXT_UNAVAILABLE,ToolTip=reason };
		}

		///<summary>The DeclinedOption cell's hover text (design section 8): when the patient declined the options that hold the procedure, that no
		///predetermination is sent, and when it counts again.</summary>
		public static string GetDeclinedOptionToolTip(WorkflowPredetermination workflowPredetermination,DateTime? dateDeclinedOnly,CultureInfo culture) {
			string text="The patient declined the treatment options that hold this procedure";
			if(dateDeclinedOnly!=null) {
				text+=" on "+FormatDate(DateOnly.FromDateTime(dateDeclinedOnly.Value),culture);
			}
			text+=", so no predetermination is sent for it. It counts again once a saved option the patient has not declined holds it";
			if(!string.IsNullOrEmpty(workflowPredetermination.Decision)) {
				text+=", with the provider's decision kept";
			}
			return text+".";
		}

		///<summary>The Sent cell's hover text: when it was sent (PREDET-3 adds when the answer is expected).</summary>
		public static string GetSentToolTip(WorkflowPredetermination workflowPredetermination,CultureInfo culture) {
			string text="Predetermination sent";
			if(workflowPredetermination.DateSent!=null) {
				text+=" on "+FormatDate(workflowPredetermination.DateSent.Value,culture);
			}
			if(workflowPredetermination.DateExpected!=null) {
				text+="; the answer is expected about "+FormatDate(workflowPredetermination.DateExpected.Value,culture);
			}
			text+=". A sent predetermination is not changed here: right-click it to withdraw it.";
			return text;
		}

		///<summary>The answered cell's hover text: the figures, the payer's notes, and when the estimate lapses.</summary>
		public static string GetAnsweredToolTip(WorkflowPredetermination workflowPredetermination,CultureInfo culture) {
			List<string> listLines=new List<string>();
			listLines.Add("The plan pays "+FormatMoney(workflowPredetermination.PlanPays,culture)+"; the patient pays "
				+FormatMoney(workflowPredetermination.PatientPays,culture)+".");
			if(!string.IsNullOrWhiteSpace(workflowPredetermination.PayerNotes)) {
				listLines.Add("Payer's notes: "+workflowPredetermination.PayerNotes!.Trim());
			}
			if(workflowPredetermination.DateLapses!=null) {
				listLines.Add("The estimate lapses on "+FormatDate(workflowPredetermination.DateLapses.Value,culture)+".");
			}
			return string.Join("\r\n",listLines);
		}

		///<summary>An amount as a person reads it: whole dollars without cents ("$820"), else with them ("$820.50"); "?" when none.</summary>
		public static string FormatMoney(decimal? amount,CultureInfo culture) {
			if(amount==null) {
				return "?";
			}
			if(decimal.Truncate(amount.Value)==amount.Value) {
				return amount.Value.ToString("C0",culture);
			}
			return amount.Value.ToString("C2",culture);
		}

		///<summary>A date as a person reads it (the culture's short date).</summary>
		public static string FormatDate(DateOnly date,CultureInfo culture) {
			return date.ToDateTime(TimeOnly.MinValue).ToString("d",culture);
		}

		///<summary>Month and day in the culture's order, two digits each, without the year: "12/06" in the United States, "06/12" in Canada (en-CA
		///dates run year first; its short date puts the month first, so "12-06").</summary>
		public static string FormatMonthDay(DateOnly date,CultureInfo culture) {
			string pattern=culture.DateTimeFormat.ShortDatePattern;
			string separator=culture.DateTimeFormat.DateSeparator;
			int indexMonth=pattern.IndexOf('M');
			int indexDay=pattern.IndexOf('d');
			string format=(indexDay>=0 && indexDay<indexMonth) ? "dd'"+separator+"'MM" : "MM'"+separator+"'dd";
			return date.ToDateTime(TimeOnly.MinValue).ToString(format,culture);
		}
		#endregion Cells

		#region Decisions
		///<summary>What a click on a cell decides: yes for a blank, ?, unticked or lapsed cell (a lapsed one sends a new predetermination), no for a
		///ticked one; null for one that does not change (Sent, an answered estimate, unavailable).</summary>
		public static string? GetDecisionForClick(PredetCellKind predetCellKind) {
			switch(predetCellKind) {
				case PredetCellKind.None:
				case PredetCellKind.Candidate:
				case PredetCellKind.No:
				case PredetCellKind.Lapsed:
					return DECISION_YES;
				case PredetCellKind.Yes:
					return DECISION_NO;
				default:
					return null;
			}
		}

		///<summary>What Space decides for the selected rows' cells, as one decision so several are decided at once: yes when any cell that can change
		///is not ticked, else (all ticked) no. Null when none can change.</summary>
		public static string? GetDecisionForSelection(IEnumerable<PredetCellKind> kinds) {
			List<PredetCellKind> listKinds=kinds.Where(x => GetDecisionForClick(x)!=null).ToList();
			if(listKinds.Count==0) {
				return null;
			}
			return listKinds.All(x => x==PredetCellKind.Yes) ? DECISION_NO : DECISION_YES;
		}

		///<summary>The procedures of the selection a decision applies to: those whose cell can change to it (a yes does not resend a ticked one, a
		///no only unticks ticked ones).</summary>
		public static List<long> GetProcNumsForDecision(IEnumerable<(long ProcNum,PredetCellKind Kind)> cells,string decision) {
			return cells.Where(x => GetDecisionForClick(x.Kind)==decision).Select(x => x.ProcNum).Distinct().ToList();
		}

		///<summary>What the [PreAuth] marker, the Chart reminder and the appointment tag make of the API's state of a procedure the carrier lists:
		///no decision is needed as before, yes is on its way, no (and any state past yes) is not needed; so is a procedure only declined options hold
		///(DeclinedOption, design section 8), whatever the provider decided.</summary>
		public static PredetPreAuthNeed GetPreAuthNeed(WorkflowPredetermination? workflowPredetermination) {
			string state=workflowPredetermination?.State??"";
			if(state=="") {
				return PredetPreAuthNeed.Needed;
			}
			if(state==STATE_WAITING) {
				return PredetPreAuthNeed.OnItsWay;
			}
			return PredetPreAuthNeed.NotNeeded;//Declined, Sent, Answered, Lapsed, DeclinedOption, and a state this version does not know.
		}

		///<summary>The API's state of a procedure with the one rule of design section 8 applied (the API's own rule, specification 0c97d67): when
		///only options the patient declined hold the procedure (isDeclinedOnly, from TreatPlanDeclines.GetDeclinedOnly), it is DeclinedOption,
		///undecided too (the API lists only decided procedures), unless its predetermination went out before the patient chose (Sent, Answered,
		///Lapsed keep their state). The decision is kept on the copy. Otherwise the API's state as read (null when it has none). Pure.</summary>
		public static WorkflowPredetermination? ApplyDeclinedOnly(WorkflowPredetermination? workflowPredetermination,long patNum,long procNum,bool isDeclinedOnly) {
			if(!isDeclinedOnly) {
				return workflowPredetermination;
			}
			string state=workflowPredetermination?.State??"";
			if(state==STATE_SENT || state==STATE_ANSWERED || state==STATE_LAPSED || state==STATE_DECLINED_OPTION) {
				return workflowPredetermination;
			}
			if(workflowPredetermination==null) {
				return new WorkflowPredetermination { PatNum=patNum,ProcNum=procNum,State=STATE_DECLINED_OPTION };
			}
			return new WorkflowPredetermination {
				PatNum=workflowPredetermination.PatNum,
				ProcNum=workflowPredetermination.ProcNum,
				ClaimNum=workflowPredetermination.ClaimNum,
				Decision=workflowPredetermination.Decision,
				DateTDecided=workflowPredetermination.DateTDecided,
				DecidedByUserNum=workflowPredetermination.DecidedByUserNum,
				State=STATE_DECLINED_OPTION,
			};
		}

		///<summary>The needs (the [PreAuth] marker's, the Chart reminder's) the decisions leave: with no states (the API not
		///answering) all of them, as Open Dental shows them; else those whose procedure is undecided, plus those on their way when
		///isOnItsWayKept.</summary>
		public static List<T> FilterNeeds<T>(List<T> listNeeds,Func<T,long> funcGetProcNum,PredetRead? predetRead,bool isOnItsWayKept) {
			if(predetRead==null || !predetRead.IsShown) {
				return listNeeds;
			}
			return listNeeds.FindAll(x => {
				PredetPreAuthNeed predetPreAuthNeed=GetPreAuthNeed(predetRead.Find(funcGetProcNum(x)));
				return predetPreAuthNeed==PredetPreAuthNeed.Needed || (isOnItsWayKept && predetPreAuthNeed==PredetPreAuthNeed.OnItsWay);
			});
		}

		///<summary>The one rule's second half (design section 7), for the [PreAuth] marker, the Chart reminder and the appointment tag: which of the
		///candidates (CarrierPreAuths.GetNeeds with the practice's list: the primary carrier's list and the practice's for the primary plan, every
		///other plan's carrier list for a predetermination made by hand) still need a preauthorization. Without the OpenPMS API's states (predetRead
		///null, or not shown) the ones a carrier lists, every plan: Open Dental's rule. With them, every candidate whose procedure is undecided, plus
		///those on their way when isOnItsWayKept; the decision is the procedure's, whichever plan's entry it is.</summary>
		public static List<PreAuthNeed> GetNeeds(List<PreAuthNeed>? listCandidates,PredetRead? predetRead,bool isOnItsWayKept) {
			if(listCandidates==null) {
				return new List<PreAuthNeed>();
			}
			if(predetRead==null || !predetRead.IsShown) {
				return listCandidates.FindAll(x => !x.IsPracticeListOnly);
			}
			return FilterNeeds(listCandidates,x => x.ProcNum,predetRead,isOnItsWayKept);
		}

		///<summary>The appointment table's list of the procedures that may need a preauthorization ("procNum:code,..."), as Appointments.FillPreAuthFlags
		///stores it for the tag: every candidate, the practice's list included (GetNeeds with the states decides).</summary>
		public static string FormatPreAuthProcs(IEnumerable<(long ProcNum,string ProcCode)> procs) {
			return string.Join(",",procs.Select(x => x.ProcNum.ToString(CultureInfo.InvariantCulture)+":"+x.ProcCode));
		}

		///<summary>That list read back; an entry that is not "number:code" is skipped.</summary>
		public static List<(long ProcNum,string ProcCode)> ParsePreAuthProcs(string? value) {
			List<(long ProcNum,string ProcCode)> listProcs=new List<(long ProcNum,string ProcCode)>();
			foreach(string entry in (value??"").Split(',',StringSplitOptions.RemoveEmptyEntries)) {
				int idx=entry.IndexOf(':');
				if(idx<=0 || !long.TryParse(entry.Substring(0,idx),NumberStyles.None,CultureInfo.InvariantCulture,out long procNum) || procNum<=0) {
					continue;
				}
				listProcs.Add((procNum,entry.Substring(idx+1)));
			}
			return listProcs;
		}

		///<summary>The appointment's tag from its procedures' decisions: tagNeeded and the codes still needing a preauthorization when any does;
		///TAG_ON_ITS_WAY and the codes on their way when all that remain are; ("","") when none needs one. funcFind: the procedure's state, null
		///when it has none.</summary>
		public static (string Tag,string Codes) GetApptTag(List<(long ProcNum,string ProcCode)> listProcs,Func<long,WorkflowPredetermination?> funcFind,
			string tagNeeded)
		{
			List<string> listCodesNeeded=new List<string>();
			List<string> listCodesOnItsWay=new List<string>();
			foreach((long ProcNum,string ProcCode) proc in listProcs) {
				switch(GetPreAuthNeed(funcFind(proc.ProcNum))) {
					case PredetPreAuthNeed.Needed:
						listCodesNeeded.Add(proc.ProcCode);
						break;
					case PredetPreAuthNeed.OnItsWay:
						listCodesOnItsWay.Add(proc.ProcCode);
						break;
				}
			}
			if(listCodesNeeded.Count>0) {
				return (tagNeeded,string.Join(",",listCodesNeeded.Distinct(StringComparer.OrdinalIgnoreCase)));
			}
			if(listCodesOnItsWay.Count>0) {
				return (TAG_ON_ITS_WAY,string.Join(",",listCodesOnItsWay.Distinct(StringComparer.OrdinalIgnoreCase)));
			}
			return ("","");
		}
		#endregion Decisions

		#region Preauthorizations the program makes
		///<summary>Which procedures the program puts in a new preauthorization and which waiting claims it sends (design section 3), for one patient:
		///each procedure the provider said yes to that is not sent yet (IsToSend; or the provider asked again after it lapsed, listProcNumsRenewed) that is still treatment planned and
		///in no unsent preauth claim of the primary plan goes into a new one; an unsent (W) preauth claim of the primary plan that holds such a procedure
		///is sent. Design section 8: a procedure only declined options hold (listProcNumsDeclinedOnly, TreatPlanDeclines.GetDeclinedOnly; the API says
		///DeclinedOption) is never put in one, sent, or reported, whatever the API's state or a renewal says. A procedure in a preauthorization that
		///staff hold back (Unsent, Hold, in process) is left alone: no second one is made, and a person sends that one. Pure.</summary>
		public static PredetPlan GetPlan(List<WorkflowPredetermination> listStates,IEnumerable<long> listProcNumsRenewed,List<Procedure> listProcedures,
			PatPlan? patPlanPrimary,long planNumPrimary,List<ClaimProc> listClaimProcs,List<Claim> listClaims,IEnumerable<long>? listProcNumsDeclinedOnly=null)
		{
			PredetPlan predetPlan=new PredetPlan();
			HashSet<long> hashSetWanted=new HashSet<long>(listStates.Where(IsToSend).Select(x => x.ProcNum));
			hashSetWanted.UnionWith(listProcNumsRenewed);
			if(listProcNumsDeclinedOnly!=null) {
				predetPlan.ListProcNumsDeclinedOnly=hashSetWanted.Intersect(listProcNumsDeclinedOnly).OrderBy(x => x).ToList();
				hashSetWanted.ExceptWith(predetPlan.ListProcNumsDeclinedOnly);
			}
			if(hashSetWanted.Count==0) {
				return predetPlan;
			}
			if(patPlanPrimary==null || planNumPrimary==0) {
				predetPlan.Reason="The patient has no insurance plan.";
				predetPlan.ReasonCode=PredetReasons.NO_INSURANCE;
				predetPlan.ListProcNumsBlocked=hashSetWanted.OrderBy(x => x).ToList();
				return predetPlan;
			}
			predetPlan.PatPlanNum=patPlanPrimary.PatPlanNum;
			predetPlan.InsSubNum=patPlanPrimary.InsSubNum;
			predetPlan.PlanNum=planNumPrimary;
			foreach(long procNum in hashSetWanted.OrderBy(x => x)) {
				Procedure? procedure=listProcedures.Find(x => x.ProcNum==procNum);
				if(procedure==null || !procedure.ProcStatus.In(ProcStat.TP,ProcStat.TPi) || procedure.ProcNumLab!=0) {
					continue;//No longer treatment planned: nothing to ask the payer.
				}
				//An unsent preauthorization of the primary plan that holds it: send that one, do not make a second.
				List<long> listClaimNums=listClaimProcs.Where(x => x.ProcNum==procNum && x.PlanNum==planNumPrimary && x.Status==ClaimProcStatus.Preauth && x.ClaimNum!=0)
					.Select(x => x.ClaimNum).Distinct().ToList();
				Claim? claimUnsent=listClaims.Where(x => listClaimNums.Contains(x.ClaimNum) && x.ClaimType=="PreAuth" && x.ClaimStatus=="W")
					.OrderByDescending(x => x.ClaimNum).FirstOrDefault();
				if(claimUnsent!=null) {
					if(!predetPlan.ListClaimNumsToSend.Contains(claimUnsent.ClaimNum)) {
						predetPlan.ListClaimNumsToSend.Add(claimUnsent.ClaimNum);
					}
					continue;
				}
				if(listClaims.Any(x => listClaimNums.Contains(x.ClaimNum) && x.ClaimType=="PreAuth" && x.ClaimStatus.In("U","H","I"))) {
					continue;//Held back by a person: theirs to send.
				}
				if(!listProcNumsRenewed.Contains(procNum) && IsAnsweredBesideAnotherPlans(listStates.Find(x => x.ProcNum==procNum),planNumPrimary,listClaimNums,listClaimProcs,listClaims)) {
					continue;
				}
				bool isInLiveClaim=listClaims.Any(x => listClaimNums.Contains(x.ClaimNum) && x.ClaimType=="PreAuth" && x.ClaimStatus.In("S","P"));
				if(isInLiveClaim && !listProcNumsRenewed.Contains(procNum)) {
					continue;//Sent meanwhile (another computer): the API's next read says Sent.
				}
				predetPlan.ListProcNumsToCreate.Add(procNum);
			}
			return predetPlan;
		}

		///<summary>The primary plan has answered, and a newer preauthorization of another plan waits. OpenPMS API 1.0 looks at the newest of any plan, so it says Waiting, and the primary plan would be asked a second time. Not when
		///the provider said yes again after the answer had lapsed. listClaimNums: the preauthorizations of the primary plan that hold the procedure.</summary>
		private static bool IsAnsweredBesideAnotherPlans(WorkflowPredetermination? state,long planNumPrimary,List<long> listClaimNums,List<ClaimProc> listClaimProcs,List<Claim> listClaims) {
			if(state==null || (state.ClaimNum??0)==0 || !listClaims.Any(x => listClaimNums.Contains(x.ClaimNum) && x.ClaimType=="PreAuth" && x.ClaimStatus=="R")) {
				return false;
			}
			if(state.DateLapses!=null && state.DateTDecided!=null && DateOnly.FromDateTime(PracticeClock.FromApi(state.DateTDecided))>state.DateLapses.Value) {
				return false;
			}
			return listClaimProcs.Any(x => x.ClaimNum==state.ClaimNum && x.ProcNum==state.ProcNum && x.PlanNum!=planNumPrimary);
		}

		///<summary>The quiet time in minutes from its stored value: 15 when missing or not a whole number from 1 to 240.</summary>
		public static int ParseQuietMinutes(string? value) {
			if(int.TryParse((value??"").Trim(),NumberStyles.Integer,CultureInfo.InvariantCulture,out int minutes)
				&& minutes>=QUIET_MINUTES_MIN && minutes<=QUIET_MINUTES_MAX)
			{
				return minutes;
			}
			return QUIET_MINUTES_DEFAULT;
		}

		public const int QUIET_MINUTES_DEFAULT=15;
		public const int QUIET_MINUTES_MIN=1;
		public const int QUIET_MINUTES_MAX=240;
		#endregion Preauthorizations the program makes
	}

	///<summary>What PredetLogic.GetPlan says to do for one patient.</summary>
	public sealed class PredetPlan {
		public long PatPlanNum { get; set; }
		public long InsSubNum { get; set; }
		public long PlanNum { get; set; }
		///<summary>Procedures that go into one new preauthorization of the primary plan.</summary>
		public List<long> ListProcNumsToCreate { get; set; }=new List<long>();
		///<summary>Unsent preauthorizations to send.</summary>
		public List<long> ListClaimNumsToSend { get; set; }=new List<long>();
		///<summary>Why nothing can be made for ListProcNumsBlocked ("" when the plan has no problem).</summary>
		public string Reason { get; set; }="";
		///<summary>Reason as the OpenPMS API's reason (PredetReasons, PREDET-4); "" when there is none.</summary>
		public string ReasonCode { get; set; }="";
		public List<long> ListProcNumsBlocked { get; set; }=new List<long>();
		///<summary>Procedures the API or the provider asked for that only declined options hold (design section 8): left out, not reported.</summary>
		public List<long> ListProcNumsDeclinedOnly { get; set; }=new List<long>();

		public bool IsEmpty {
			get {
				return ListProcNumsToCreate.Count==0 && ListClaimNumsToSend.Count==0 && Reason=="";
			}
		}
	}
}
