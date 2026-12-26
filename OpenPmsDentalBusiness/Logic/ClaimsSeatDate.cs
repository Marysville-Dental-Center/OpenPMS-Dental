// SEAT-DATE-1 and SEAT-DATE-2 (docs/specs/seat-date-claims.md, sections 2 to 4 and 9): the program's part of a prosthetic claim dated on the seat,
// kept out of the windows so it is tested without them. Edit Claim's strip (its two lines while the claim waits, the one line once it was released),
// the status lock (the claim's stored status, kept by every save while it waits) and its words, Date on Seat's list of the patient's completed seat procedures, the calls of Keep Waiting, Send on Prep Date and Date on
// Seat (each with the ETag Edit Claim's save answered, or read now from a list) and their refusals in the API's words; Claims to Send's Waiting for
// Seat rows; New Claim's claims opened in turn. Shown only when the API serves the feature ClaimSeatDate with the claims area (section 7).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	///<summary>What Edit Claim shows of a claim's seat hold.</summary>
	public enum SeatHoldShown {
		///<summary>No strip: the claim's procedures were never held, or the API sends no SeatHold.</summary>
		None,
		///<summary>The strip with its two lines and three buttons; the status locked at the claim's stored one (U, or H for a claim behind it).</summary>
		Waiting,
		///<summary>One line, no buttons: the claim was dated on the seat or sent on the preparation date.</summary>
		Released,
	}

	///<summary>Edit Claim's strip for a claim's seat hold: its lines, already in staff's words.</summary>
	public sealed class SeatHoldStrip {
		public SeatHoldShown Shown;
		///<summary>Waiting: "Waiting for the seat: ...". Released: the released line.</summary>
		public string Line1="";
		///<summary>Waiting: "It is sent by itself once the seat code is completed."; "" otherwise.</summary>
		public string Line2="";
		///<summary>The hold's seat codes (Date on Seat lists the procedures with one of them).</summary>
		public List<string> ListSeatCodes=new List<string>();
	}

	///<summary>A completed seat procedure Date on Seat offers (the practice database's, newest first).</summary>
	public sealed class SeatProcedureRow {
		public long ProcNum;
		public DateTime ProcDate;
		public string ProcCode="";
		public string Teeth="";
		public string Provider="";
	}

	///<summary>A row of Claims to Send's Waiting for Seat.</summary>
	public sealed class SeatHoldRow {
		public long HoldNum;
		public long ClaimNum;
		public long PatNum;
		public string PatientName="";
		public DateTime DatePrepared;
		///<summary>The group and the teeth ("Bridges, 4-6").</summary>
		public string What="";
		///<summary>The seat appointment's date, or "not booked".</summary>
		public string SeatBooked="";
		public int DaysWaiting;
		///<summary>The open alert's title, "" when none is open.</summary>
		public string Alert="";
	}

	///<summary>A claim's seat hold as getClaim read it (Hold null: never held, or an API without the feature).</summary>
	public sealed class SeatHoldRead {
		public ClaimSeatHold? Hold;
		///<summary>The claim's status as getClaim read it with the hold (its stored status: what the lock shows and every save keeps while it
		///waits); "" when the answer had none.</summary>
		public string ClaimStatus="";
	}

	///<summary>The outcome of a seat button: done, or refused with the API's words ("" when staff stopped).</summary>
	public sealed class SeatHoldCallResult {
		public bool IsDone;
		public string ErrorText="";
	}

	public static class ClaimsSeatDate {
		#region Texts
		public const string TextWaiting="Waiting for the seat:";
		public const string TextPrepared="prepared";
		public const string TextSeatBooked="seat booked";
		public const string TextNoSeatBooked="no seat booked";
		public const string TextAllTeeth="all teeth";
		public const string TextOnTeeth="on";
		public const string TextSentByItself="It is sent by itself once the seat code is completed.";
		public const string TextDatedOnSeat="Dated on the seat";
		public const string TextPreparedParen="prepared";
		public const string TextSentOnPrepDate="Sent on the preparation date";
		public const string TextReleasedBy="released by";
		///<summary>The status list's tooltip while the claim waits (the owner, question 5: "Refuse; use Send on Prep Date").</summary>
		public const string TextStatusLocked="Waiting for the seat: the status stays as it is until the claim is released. Use Send on Prep Date to send it now.";
		public const string TextAskPrepDate="Send this claim dated on the preparation day? The payer may deny it until the work is delivered.";
		public const string TextNoSeatProcedure="No seat procedure of";
		public const string TextNoSeatProcedureEnd="is completed for this patient. Complete the seat code in the Chart first.";
		public const string TextNotBooked="not booked";
		public const string TextAlertNotBooked="No seat booked";
		public const string TextAlertSeatMissed="Seat appointment missed";
		public const string TextSelectHold="Please select a claim first.";
		public const string TextMore="more";
		public const string TextAnd="and";
		///<summary>Waiting for Seat's line over the grid.</summary>
		public const string TextViewInfo="Each claim here waits for its procedures' seat: the OpenPMS API dates it on the seat and sends it once the seat code "
			+"is completed. Keep Waiting when the patient will come back later; Send on Prep Date sends it now, dated on the preparation day. Open shows "
			+"the claim (double-click).";
		///<summary>At most this many seat codes are named in the strip; the rest are counted.</summary>
		public const int SeatCodesNamedMax=4;
		#endregion Texts

		#region The strip
		///<summary>What Edit Claim shows for the claim's hold (claimSeatHold null: nothing). listClaimProcNums, the procedures on the claim: the strip
		///shows while the hold waits for one of them (null: any); the released line when a release named the claim. listProceduresHeld are the held
		///procedures (their teeth, read as the claim's grid shows them, in nomenclature); funcUserName names a release's user.</summary>
		public static SeatHoldStrip GetStrip(ClaimSeatHold? claimSeatHold,long claimNum,IReadOnlyCollection<long>? listClaimProcNums,
			IReadOnlyList<Procedure> listProceduresHeld,ToothNumberingNomenclature nomenclature,Func<long,string> funcUserName,Func<string,string> funcTranslate)
		{
			SeatHoldStrip seatHoldStrip=new SeatHoldStrip();
			if(claimSeatHold==null) {
				return seatHoldStrip;
			}
			seatHoldStrip.ListSeatCodes=(claimSeatHold.SeatCodes??new List<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim())
				.Distinct(StringComparer.Ordinal).ToList();
			bool isWaiting=string.Equals(claimSeatHold.State,ApiClaims.SeatHoldWaiting,StringComparison.Ordinal)
				&& (listClaimProcNums==null || (claimSeatHold.ProcNums??new List<long>()).Any(x => listClaimProcNums.Contains(x)));
			if(isWaiting) {
				seatHoldStrip.Shown=SeatHoldShown.Waiting;
				seatHoldStrip.Line1=GetWaitingLine(claimSeatHold,listProceduresHeld,nomenclature,funcTranslate);
				seatHoldStrip.Line2=funcTranslate(TextSentByItself);
				return seatHoldStrip;
			}
			ClaimSeatHoldReleasedItem? released=(claimSeatHold.Released??new List<ClaimSeatHoldReleasedItem>())
				.LastOrDefault(x => x.ClaimNums!=null && x.ClaimNums.Contains(claimNum)
					&& (x.On==ApiClaims.ReleaseOnSeat || x.On==ApiClaims.ReleaseOnPrepDate));
			if(released==null) {
				return seatHoldStrip;
			}
			seatHoldStrip.Shown=SeatHoldShown.Released;
			seatHoldStrip.Line1=GetReleasedLine(claimSeatHold,released,funcUserName,funcTranslate);
			return seatHoldStrip;
		}

		///<summary>"Waiting for the seat: {group}, {seat codes} on {teeth}, prepared {date}; {seat booked {date} | no seat booked}."</summary>
		public static string GetWaitingLine(ClaimSeatHold claimSeatHold,IReadOnlyList<Procedure> listProceduresHeld,ToothNumberingNomenclature nomenclature,
			Func<string,string> funcTranslate)
		{
			List<string> listCodes=(claimSeatHold.SeatCodes??new List<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim())
				.Distinct(StringComparer.Ordinal).ToList();
			string text=funcTranslate(TextWaiting)+" ";
			if(!string.IsNullOrWhiteSpace(claimSeatHold.Group)) {
				text+=claimSeatHold.Group!.Trim()+", ";
			}
			text+=GetCodesText(listCodes,funcTranslate);
			string teeth=GetTeethText(listProceduresHeld,nomenclature,funcTranslate);
			if(teeth!="") {
				text+=" "+funcTranslate(TextOnTeeth)+" "+teeth;
			}
			text+=", "+funcTranslate(TextPrepared)+" "+ToDateText(claimSeatHold.PrepDate)+"; ";
			if(claimSeatHold.SeatBooked!=null) {
				text+=funcTranslate(TextSeatBooked)+" "+PracticeClock.FromApi(claimSeatHold.SeatBooked.AptDateTime).ToShortDateString();
			}
			else {
				text+=funcTranslate(TextNoSeatBooked);
			}
			return text+".";
		}

		///<summary>The seat codes named, at most SeatCodesNamedMax of them and the rest counted ("N4118, N4119 and 3 more").</summary>
		public static string GetCodesText(IReadOnlyList<string> listCodes,Func<string,string> funcTranslate) {
			if(listCodes.Count<=SeatCodesNamedMax) {
				return string.Join(", ",listCodes);
			}
			return string.Join(", ",listCodes.Take(SeatCodesNamedMax))+" "+funcTranslate(TextAnd)+" "
				+(listCodes.Count-SeatCodesNamedMax).ToString(CultureInfo.CurrentCulture)+" "+funcTranslate(TextMore);
		}

		///<summary>The held procedures' teeth as the claim's grid shows them (a tooth, or a bridge's range as "4-6"); "all teeth" for a procedure with
		///none; "" for no procedure.</summary>
		public static string GetTeethText(IReadOnlyList<Procedure> listProcedures,ToothNumberingNomenclature nomenclature,Func<string,string> funcTranslate) {
			List<string> listTeeth=new List<string>();
			bool hasNoTooth=false;
			foreach(Procedure procedure in listProcedures) {
				List<string> listProcTeeth=new List<string>();
				if(!string.IsNullOrWhiteSpace(procedure.ToothNum)) {
					listProcTeeth.Add(procedure.ToothNum.Trim());
				}
				if(!string.IsNullOrWhiteSpace(procedure.ToothRange)) {
					listProcTeeth.AddRange(procedure.ToothRange.Split(',').Select(x => x.Trim()).Where(x => x!=""));
				}
				if(listProcTeeth.Count==0) {
					hasNoTooth=true;
				}
				listTeeth.AddRange(listProcTeeth.Where(x => Tooth.IsValidDB(x)));
			}
			string text=Tooth.DisplayRange(string.Join(",",listTeeth.Distinct(StringComparer.Ordinal)),nomenclature);
			if(hasNoTooth) {
				text=text=="" ? funcTranslate(TextAllTeeth) : text+", "+funcTranslate(TextAllTeeth);
			}
			return text;
		}

		///<summary>"Dated on the seat {seat date} (prepared {date})." or "Sent on the preparation date {date}, released by {user}."</summary>
		public static string GetReleasedLine(ClaimSeatHold claimSeatHold,ClaimSeatHoldReleasedItem released,Func<long,string> funcUserName,
			Func<string,string> funcTranslate)
		{
			if(released.On==ApiClaims.ReleaseOnSeat) {
				string seatDate=released.SeatDate==null ? "" : ToDateText(released.SeatDate.Value);
				return funcTranslate(TextDatedOnSeat)+(seatDate=="" ? "" : " "+seatDate)+" ("+funcTranslate(TextPreparedParen)+" "
					+ToDateText(claimSeatHold.PrepDate)+").";
			}
			string user=released.UserNum==null || released.UserNum<=0 ? "" : funcUserName(released.UserNum.Value);
			return funcTranslate(TextSentOnPrepDate)+" "+ToDateText(claimSeatHold.PrepDate)
				+(string.IsNullOrWhiteSpace(user) ? "" : ", "+funcTranslate(TextReleasedBy)+" "+user)+".";
		}

		private static string ToDateText(DateOnly date) {
			return date.ToDateTime(TimeOnly.MinValue).ToShortDateString();
		}
		#endregion The strip

		#region The status lock
		///<summary>The status a waiting claim keeps (OpenPMS-Dental-API 909310e: saveClaimEdit refuses any ClaimStatus but the stored one, 409
		///claim_seat_held, whatever it is: U for the primary, H for a claim behind it): the status getClaim answered with the hold, when it is one of
		///the program's (untrusted input), else the status the window read from the practice database; "" when neither is.</summary>
		public static string GetStatusStored(string? claimStatusApi,string? claimStatusWindow) {
			foreach(string? claimStatus in new[] { claimStatusApi,claimStatusWindow }) {
				if(IsClaimStatus(claimStatus)) {
					return claimStatus!;
				}
			}
			return "";
		}

		///<summary>The status Edit Claim's save sends: the locked status while the claim waits (null: not locked, the window's own).</summary>
		public static string GetStatusToSave(string claimStatusWindow,string? claimStatusLocked) {
			return string.IsNullOrEmpty(claimStatusLocked) ? claimStatusWindow : claimStatusLocked!;
		}

		///<summary>True for a claim status letter of the program's (U, H, W, P, S, R, I).</summary>
		public static bool IsClaimStatus(string? claimStatus) {
			return !string.IsNullOrEmpty(claimStatus)
				&& Enum.GetValues(typeof(ClaimStatus)).Cast<ClaimStatus>().Any(x => x.GetDescription(true)==claimStatus);
		}
		#endregion The status lock

		#region Date on Seat
		///<summary>The patient's completed procedures with one of the seat codes, newest first (date, code, teeth, provider), from the procedures the
		///window read from the practice database. funcProcCode gives a procedure's code, funcProvider its provider's abbreviation.</summary>
		public static List<SeatProcedureRow> GetSeatProcedures(IEnumerable<Procedure> listProceduresPatient,IReadOnlyCollection<string> listSeatCodes,
			Func<long,string> funcProcCode,Func<long,string> funcProvider,ToothNumberingNomenclature nomenclature,Func<string,string> funcTranslate)
		{
			HashSet<string> hashSetCodes=new HashSet<string>(listSeatCodes,StringComparer.OrdinalIgnoreCase);
			List<SeatProcedureRow> listRows=new List<SeatProcedureRow>();
			foreach(Procedure procedure in listProceduresPatient) {
				if(procedure.ProcStatus!=ProcStat.C) {
					continue;
				}
				string procCode=funcProcCode(procedure.CodeNum);
				if(!hashSetCodes.Contains(procCode)) {
					continue;
				}
				listRows.Add(new SeatProcedureRow { ProcNum=procedure.ProcNum,ProcDate=procedure.ProcDate,ProcCode=procCode,
					Teeth=GetTeethText(new List<Procedure> { procedure },nomenclature,funcTranslate),Provider=funcProvider(procedure.ProvNum) });
			}
			return listRows.OrderByDescending(x => x.ProcDate).ThenByDescending(x => x.ProcNum).ToList();
		}

		///<summary>"No seat procedure of {codes} is completed for this patient. Complete the seat code in the Chart first."</summary>
		public static string GetNoSeatProcedureText(IReadOnlyList<string> listSeatCodes,Func<string,string> funcTranslate) {
			return funcTranslate(TextNoSeatProcedure)+" "+GetCodesText(listSeatCodes,funcTranslate)+" "+funcTranslate(TextNoSeatProcedureEnd);
		}
		#endregion Date on Seat

		#region The calls
		///<summary>Edit Claim's read of the claim's hold (getClaim), off the UI thread. Throws ApiException (ApiEventRefresh logs it and keeps the window
		///as it is).</summary>
		public static SeatHoldRead ReadHold(long claimNum) {
			Api.Claim? claimApi=ApiClaims.GetClaimRead(claimNum).Value;
			return new SeatHoldRead { Hold=claimApi?.SeatHold,ClaimStatus=claimApi?.ClaimStatus??"" };
		}

		///<summary>Keep Waiting: waitClaimSeatHold with eTag. Refusals in the API's words (412 as every claims write); each logged with the claim's number.
		///</summary>
		public static SeatHoldCallResult KeepWaiting(long claimNum,string eTag) {
			return Call("waitClaimSeatHold",claimNum,() => ApiClaims.WaitClaimSeatHold(claimNum,eTag));
		}

		///<summary>Send on Prep Date (on ReleaseOnPrepDate) or Date on Seat (ReleaseOnSeat with the seat procedure chosen): releaseClaimSeatHold with eTag.
		///</summary>
		public static SeatHoldCallResult Release(long claimNum,string eTag,string on,long? seatProcNum=null) {
			return Call("releaseClaimSeatHold ("+on+")",claimNum,() => ApiClaims.ReleaseClaimSeatHold(claimNum,eTag,on,seatProcNum));
		}

		///<summary>Claims to Send's Keep Waiting and Send on Prep Date: the claim's ETag read now (no window saved it), then the call.</summary>
		public static SeatHoldCallResult CallFromList(long claimNum,string? on) {
			string eTag;
			try {
				eTag=ApiClaims.ReadClaimETag(claimNum);
			}
			catch(ApiException ex) {
				ApiLog.Write("SEAT-DATE: getClaim for claim "+claimNum.ToString(CultureInfo.InvariantCulture)+" failed: "+ex.ToLogLine());
				return new SeatHoldCallResult { ErrorText=GetRefusalText(ex) };
			}
			return on==null ? KeepWaiting(claimNum,eTag) : Release(claimNum,eTag,on);
		}

		private static SeatHoldCallResult Call(string what,long claimNum,Action action) {
			try {
				action();
			}
			catch(ApiException ex) {
				ApiLog.Write("SEAT-DATE: "+what+" for claim "+claimNum.ToString(CultureInfo.InvariantCulture)+" refused: "+ex.ToLogLine());
				return new SeatHoldCallResult { ErrorText=GetRefusalText(ex) };
			}
			ApiLog.Write("SEAT-DATE: "+what+" for claim "+claimNum.ToString(CultureInfo.InvariantCulture)+" done.");
			return new SeatHoldCallResult { IsDone=true };
		}

		///<summary>A refusal of a seat call in staff's words: 412 as every claims write ("This claim was changed on another computer..."); the rest in
		///the API's words with the records it names (seat_not_completed, claim_not_held, claim_in_edit, claim_seat_held). May name a patient: shown only.
		///</summary>
		public static string GetRefusalText(ApiException apiException) {
			return GetRefusalText(apiException,RecordNameReader.ReadAsSeen);
		}

		///<summary>GetRefusalText with the names not given by the API read through funcReadNames (a test's own), and the field errors after, as Send
		///Claims shows them (ClaimsSendRouted.GetRefusalText).</summary>
		public static string GetRefusalText(ApiException apiException,Func<IEnumerable<(RecordKind kind,long num)>,RecordNameBook> funcReadNames) {
			if(apiException.Status==412) {
				return ApiPreconditionFailedException.GetUserMessage("claim");
			}
			string text=ClaimsAreaRouted.GetUserText(apiException,funcReadNames);
			foreach(ApiFieldError apiFieldError in apiException.FieldErrors) {
				if(!string.IsNullOrWhiteSpace(apiFieldError.Message)) {
					text+="\r\n"+apiFieldError.Message;
				}
			}
			return text;
		}
		#endregion The calls

		#region Claims to Send
		///<summary>Waiting for Seat's rows from listClaimSeatHolds' items (the holds waiting), oldest preparation first as the API lists them. The patients'
		///names come from the items' References (OpenPMS-Dental-API 909310e: the API's name, or the patient by its kind alone when it withheld the name,
		///GetPatientNameFromApi); funcPatientNames (the practice database) names only the patients of the items whose References neither name nor
		///withhold them (an older API). The held procedures come from funcReadProcedures (the practice database); dateToday counts the days waiting from
		///WaitFrom (else the preparation). The names are shown only, never logged or stored.</summary>
		public static List<SeatHoldRow> GetRows(IEnumerable<ClaimSeatHoldListItem> listItems,Func<List<long>,Dictionary<long,string>> funcPatientNames,
			Func<List<long>,List<Procedure>> funcReadProcedures,DateTime dateToday,ToothNumberingNomenclature nomenclature,Func<string,string> funcTranslate)
		{
			List<ClaimSeatHoldListItem> listItemsWaiting=listItems.Where(x => x?.Hold!=null && x.ClaimNum>0
				&& string.Equals(x.Hold.State,ApiClaims.SeatHoldWaiting,StringComparison.Ordinal)).ToList();
			Dictionary<ClaimSeatHoldListItem,string> dictNamesApi=new Dictionary<ClaimSeatHoldListItem,string>();
			foreach(ClaimSeatHoldListItem item in listItemsWaiting) {
				string? nameApi=GetPatientNameFromApi(item);
				if(nameApi!=null) {
					dictNamesApi[item]=nameApi;
				}
			}
			List<long> listPatNumsToRead=listItemsWaiting.Where(x => !dictNamesApi.ContainsKey(x)).Select(x => x.PatNum).Distinct().ToList();
			Dictionary<long,string> dictNames=listPatNumsToRead.Count==0 ? new Dictionary<long,string>() : funcPatientNames(listPatNumsToRead);
			List<long> listProcNums=listItemsWaiting.SelectMany(x => x.Hold.ProcNums??new List<long>()).Distinct().ToList();
			List<Procedure> listProcedures=listProcNums.Count==0 ? new List<Procedure>() : funcReadProcedures(listProcNums);
			List<SeatHoldRow> listRows=new List<SeatHoldRow>();
			foreach(ClaimSeatHoldListItem item in listItemsWaiting) {
				ClaimSeatHold hold=item.Hold;
				List<Procedure> listHeld=listProcedures.Where(x => (hold.ProcNums??new List<long>()).Contains(x.ProcNum)).ToList();
				string teeth=GetTeethText(listHeld,nomenclature,funcTranslate);
				string what=string.IsNullOrWhiteSpace(hold.Group) ? teeth : hold.Group!.Trim()+(teeth=="" ? "" : ", "+teeth);
				DateOnly dateFrom=hold.WaitFrom??hold.PrepDate;
				listRows.Add(new SeatHoldRow { HoldNum=hold.HoldNum,ClaimNum=item.ClaimNum,PatNum=item.PatNum,
					PatientName=dictNamesApi.TryGetValue(item,out string? nameApi) ? nameApi : (dictNames.TryGetValue(item.PatNum,out string? name) ? name : ""),
					DatePrepared=hold.PrepDate.ToDateTime(TimeOnly.MinValue),What=what,
					SeatBooked=hold.SeatBooked==null ? funcTranslate(TextNotBooked) : PracticeClock.FromApi(hold.SeatBooked.AptDateTime).ToShortDateString(),
					DaysWaiting=Math.Max(0,(int)(dateToday.Date-dateFrom.ToDateTime(TimeOnly.MinValue)).TotalDays),
					Alert=GetAlertTitle(item.Alert,funcTranslate) });
			}
			return listRows;
		}

		///<summary>The hold's patient as the item's References name it (OpenPMS-Dental-API 909310e: RecordReference Patient, Text "patient {PatNum}"),
		///read as every reference of the API is (RecordNameText.FromApi: untrusted input) and named as an alert's reference is (RecordNames.GetFromApi):
		///the API's Name, or the record by its kind alone ("the patient") when the API withheld it, the program then reading no name of its own. Null
		///when the References neither name nor withhold the hold's patient (an older API, an implementation that does not name records).</summary>
		public static string? GetPatientNameFromApi(ClaimSeatHoldListItem item) {
			if(item.References==null || item.PatNum<=0) {
				return null;
			}
			string text="patient "+item.PatNum.ToString(CultureInfo.InvariantCulture)+"\nclaim "+item.ClaimNum.ToString(CultureInfo.InvariantCulture);
			List<RecordReference> listReferences=RecordNameText.FromApi(item.References.Select(x => ((string?)x.Kind,x.Num,(string?)x.Text,x.Name,x.Withheld)),
				text);
			RecordReference? recordReference=listReferences.FirstOrDefault(x => x.Kind==RecordKind.Patient && x.Num==item.PatNum && x.IsWithheld)
				??listReferences.FirstOrDefault(x => x.Kind==RecordKind.Patient && x.Num==item.PatNum);
			return recordReference==null ? null : RecordNames.GetFromApi(recordReference)?.Short;
		}

		///<summary>The open alert's title in the program's words: not booked, or the seat appointment missed; "" for none.</summary>
		public static string GetAlertTitle(string? alert,Func<string,string> funcTranslate) {
			if(alert==ApiClaims.SeatAlertNotBooked) {
				return funcTranslate(TextAlertNotBooked);
			}
			if(alert==ApiClaims.SeatAlertSeatMissed) {
				return funcTranslate(TextAlertSeatMissed);
			}
			return "";
		}
		#endregion Claims to Send

		#region New Claim
		///<summary>Section 4: New Claim's claims opened in turn in Edit Claim, in the answer's order; funcEditOk opens one (each as new) and says whether
		///staff pressed OK (Cancel cancels that claim only, and the next one still opens). Returns the first claim saved, which takes the unearned
		///payment's allocation and is the lead claim of Step Others; null when none was saved (no Others call).</summary>
		public static Claim? EditInTurn(IEnumerable<Claim> listClaims,Func<Claim,bool> funcEditOk) {
			Claim? claimFirstSaved=null;
			foreach(Claim claim in listClaims) {
				if(funcEditOk(claim) && claimFirstSaved==null) {
					claimFirstSaved=claim;
				}
			}
			return claimFirstSaved;
		}
		#endregion New Claim
	}
}
