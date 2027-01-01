// CLAIMS-MOVE-6 (docs/specs/claims-move-program.md, section 4.6): the ERA windows' writers with the claims area served by the OpenPMS API that are
// not routed inside the program's data classes: a transaction's note (Edit Transaction, the ERA window's close) and the ERAs' missing summaries.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using ApiFieldsChangedException=OpenPmsDentalBusiness.Api.Rows.ApiFieldsChangedException;

namespace OpenPmsDentalBusiness {
	///<summary>What the typing in the ERA window's note was begun from, on the window's thread.</summary>
	public sealed class EraNoteBegun {
		private string _note="";
		///<summary>Sent by this window without an answer: it may be stored, and is no colleague's then.</summary>
		private readonly List<string> _listUnanswered=new List<string>();

		///<summary>The window has this one now as it is stored: loaded, saved, or a colleague's that the user has seen.</summary>
		public void Take(string? note) {
			_note=note??"";
			_listUnanswered.Clear();
		}

		public void NoteUnanswered(string note) {
			_listUnanswered.Add(note);
		}

		///<summary>Whether the window has another note to save. After a save without an answer always: which one is stored is not known.</summary>
		public bool IsChanged(string? noteInWindow) {
			return _listUnanswered.Count>0 || !ClaimsEraRouted.IsSameNote(noteInWindow,_note);
		}

		///<summary>Whether nobody else wrote the stored one since.</summary>
		public bool IsOwn(string? noteStored) {
			return ClaimsEraRouted.IsSameNote(noteStored,_note) || _listUnanswered.Exists(x => ClaimsEraRouted.IsSameNote(noteStored,x));
		}
	}

	public static class ClaimsEraRouted {
		///<summary>With the claims area served, the transaction's note saved through updateEtransNote (with isEraWindowClosed, also what the ERA
		///window's close writes: the acknowledgement code, the ERA's summary, the security log); true then. False when not served: the program's own
		///writes run. Throws ApiException when the API refuses.</summary>
		public static bool SaveNote(Etrans etrans,bool isEraWindowClosed,string? eTag=null) {
			if(!ApiClaims.IsClaimsAreaServed()) {
				return false;
			}
			ApiClaims.UpdateEtransNote(etrans.EtransNum,etrans.Note,isEraWindowClosed,eTag);
			return true;
		}

		///<summary>The ERA window closes. note: null when it was not changed in the window: then none is sent, and one that somebody else has written since the window loaded its own stays. Else as SaveEraNote.
		///False when the claims area is not served: the program's own writes run.</summary>
		public static bool CloseEraWindow(long etransNum,string? note,EraNoteBegun eraNoteBegun) {
			if(!ApiClaims.IsClaimsAreaServed()) {
				return false;
			}
			if(note!=null) {
				SaveEraNote(etransNum,note,eraNoteBegun,isEraWindowClosed:true);
				return true;
			}
			//The API asks for the note also when only the closing is to be logged: it gets the one that is stored, never the window's older one. Once the oldest service this program works with takes
			//EraWindowClosed alone (the specification has it so, without Note and If-Match), that one request comes in here for the two.
			try {
				SendStoredNote(etransNum);
			}
			catch(ApiPreconditionFailedException) {//written by somebody else between the two requests
				SendStoredNote(etransNum);
			}
			return true;
		}

		///<summary>Whether a note says the same: a text box can have other line ends than what is stored.</summary>
		public static bool IsSameNote(string? note,string? noteOther) {
			return (note??"").Replace("\r","")==(noteOther??"").Replace("\r","");
		}

		private static void SendStoredNote(long etransNum) {
			(string noteStored,string eTag)=ApiClaims.GetEtransNote(etransNum);
			ApiClaims.UpdateEtransNote(etransNum,noteStored,isEraWindowClosed:true,eTag);
		}

		///<summary>Saves the note that was changed in the ERA window. Throws ApiFieldsChangedException when somebody else has written another one than what the change was begun from.</summary>
		private static void SaveEraNote(long etransNum,string note,EraNoteBegun eraNoteBegun,bool isEraWindowClosed) {
			(string noteStored,string eTag)=ApiClaims.GetEtransNote(etransNum);
			if(!eraNoteBegun.IsOwn(noteStored) && !IsSameNote(noteStored,note)) {
				throw new ApiFieldsChangedException(ApiOperations.UpdateEtransNote,"note",new[] { KeyValuePair.Create("Note",(JsonNode?)JsonValue.Create(noteStored)) },() => eraNoteBegun.Take(noteStored));
			}
			try {
				ApiClaims.UpdateEtransNote(etransNum,note,isEraWindowClosed,eTag);
			}
			catch(ApiException ex) when(ex.IsMaybeDone) {
				eraNoteBegun.NoteUnanswered(note);
				throw;
			}
			eraNoteBegun.Take(note);
		}

		///<summary>G16: the identifier a claim picked by hand takes from the ERA claim, as FormEtrans835Edit.ClaimSelectionHelper sets it (its
		///tracking number, when not empty or 0); null otherwise.</summary>
		public static string? GetClaimIdentifierPicked(string? claimTrackingNumber) {
			if(string.IsNullOrEmpty(claimTrackingNumber) || claimTrackingNumber=="0") {
				return null;
			}
			return claimTrackingNumber;
		}

		///<summary>G19: the ERA window's Auto Process through autoProcessEra. The window's note, when it was changed there, is saved first
		///(updateEtransNote), since the API builds the ERA's note from the stored one. Throws ApiException (409 with the program's words), and as SaveEraNote.</summary>
		public static AutoProcessEraResponse AutoProcess(long etransNum,string noteInWindow,EraNoteBegun eraNoteBegun) {
			if(eraNoteBegun.IsChanged(noteInWindow)) {
				SaveEraNote(etransNum,noteInWindow??"",eraNoteBegun,isEraWindowClosed:false);
			}
			return ApiClaims.AutoProcessEra(etransNum);
		}

		///<summary>G19: autoProcessEra's answer as the program's EraAutomationResult, for its message (EraAutomationResult.CreateMessage): the claims
		///posted, the payment finalized when the API made one, its error, and each claim left under the patient's name, as the program
		///lists it: a claim that was not posted with the API's reason, a claim of the ERA that matches none by the name the payer gave. Which claims were
		///split by themselves is only in the note, a line for each that the API wrote above noteBefore. funcGetPatient: a claim's patient, for tests.</summary>
		public static EraAutomationResult MakeAutomationResult(AutoProcessEraResponse autoProcessEraResponse,X835? x835,string noteBefore="",
			Func<long,Patient?>? funcGetPatient=null)
		{
			EraAutomationResult eraAutomationResult=new EraAutomationResult();
			eraAutomationResult.X835Cur=x835;
			eraAutomationResult.CountClaimsProcessed=autoProcessEraResponse.Posted.Count;
			eraAutomationResult.IsPaymentFinalized=(autoProcessEraResponse.ClaimPaymentNum??0)>0;
			eraAutomationResult.PaymentFinalizationError=autoProcessEraResponse.PaymentFinalizationError??"";
			eraAutomationResult.ListAutoSplitNotes.AddRange(GetAutoSplitNotes(autoProcessEraResponse.Note??"",noteBefore));
			foreach(AutoProcessEraResponseLeftItem leftItem in autoProcessEraResponse.Left.Where(x => !string.IsNullOrWhiteSpace(x.Reason))) {
				AddClaimLeft(eraAutomationResult,leftItem,x835,funcGetPatient??GetPatientOfClaim);
			}
			return eraAutomationResult;
		}

		private static void AddClaimLeft(EraAutomationResult eraAutomationResult,AutoProcessEraResponseLeftItem leftItem,X835? x835,Func<long,Patient?> funcGetPatient) {
			long claimNum=leftItem.ClaimNum??0;
			Patient? patient=claimNum==0 ? null : funcGetPatient(claimNum);
			if(patient!=null) {
				eraAutomationResult.AddClaimError(patient,leftItem.Reason);
				return;
			}
			string name=x835?.ListClaimsPaid.FirstOrDefault(x => x.ClpSegmentIndex==leftItem.ClpSegmentIndex)?.PatientName?.GetShown()??"";
			if(claimNum==0 && name!="") {
				eraAutomationResult.ListPatNamesWithoutClaimMatch.Add(name);
				return;
			}
			eraAutomationResult.ListClaimErrors.Add(name=="" ? leftItem.Reason : name+"\r\n"+leftItem.Reason);
		}

		private static Patient? GetPatientOfClaim(long claimNum) {
			return Patients.GetPat(Claims.GetClaim(claimNum)?.PatNum??0);
		}

		///<summary>The note's lines about claims split by themselves (EraAutoSplit's words), without those of an earlier run.</summary>
		private static IEnumerable<string> GetAutoSplitNotes(string note,string noteBefore) {
			string[] arrayLines=note.Split('\n').Select(x => x.TrimEnd('\r')).ToArray();
			int countBefore=noteBefore.Trim()=="" ? 0 : noteBefore.Split('\n').Length;
			return arrayLines.Take(Math.Max(0,arrayLines.Length-countBefore)).Where(x => x.StartsWith("Auto split: ",StringComparison.Ordinal));
		}

		///<summary>G19: the ERA's status the API answered (X835Status by name), or what the result says when it answered none or another.</summary>
		public static X835Status GetStatus(AutoProcessEraResponse autoProcessEraResponse,EraAutomationResult eraAutomationResult) {
			if(Enum.TryParse(autoProcessEraResponse.Status,ignoreCase:false,out X835Status x835Status) && Enum.IsDefined(typeof(X835Status),x835Status)) {
				return x835Status;
			}
			return eraAutomationResult.Status;
		}

		///<summary>G17: the ERA window's Batch through finalizeEraPayment with Partial (the program's EtransL.FinalizeBatchPayment before its windows):
		///its question asked through funcAsk; the partial payment read back (null with errorText "" when the question was answered No or cancelled,
		///or with the API's words when it refused).</summary>
		public static ClaimPayment? FinalizeBatchPartial(long etransNum,Func<ApiQuestion,string?> funcAsk,Func<long,ClaimPayment?> funcReadClaimPayment,
			out string errorText)
		{
			errorText="";
			FinalizeEraPaymentResponse? finalizeEraPaymentResponse;
			try {
				finalizeEraPaymentResponse=ApiClaims.FinalizeEraPaymentPartial(etransNum,funcAsk);
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code==CodeCancelled) {
				return null;//No to the question: nothing made, as the program.
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: finalizeEraPayment (Partial) for etrans "+etransNum.ToString(CultureInfo.InvariantCulture)+" refused: "+ex.ToLogLine());
				errorText=ClaimsAreaRouted.GetUserText(ex);
				return null;
			}
			if(finalizeEraPaymentResponse==null) {
				return null;
			}
			ClaimPayment? claimPayment=funcReadClaimPayment(finalizeEraPaymentResponse.ClaimPaymentNum);
			if(claimPayment==null) {
				errorText=GetTextPaymentMade(null);
			}
			return claimPayment;
		}

		///<summary>Batch has made the payment, and its windows cannot be opened from the ERA: where it is finished. claimPayment: null when it could not be read.</summary>
		public static string GetTextPaymentMade(ClaimPayment? claimPayment) {
			return string.Format(Lans.g("ClaimsEraRouted","The insurance payment{0} was made and is marked as partial. Finish it in the Manage Module, Batch Ins: it is in the list of insurance payments."),
				claimPayment==null ? "" : " "+Lans.g("ClaimsEraRouted","of")+" "+claimPayment.CheckAmt.ToStringNetFx("n",CultureInfo.CurrentCulture));
		}

		///<summary>The problem code of a question answered No where No makes nothing (previewEraClaim, finalizeEraPayment's detach_era_preauths).</summary>
		public const string CodeCancelled="cancelled";

		///<summary>CLAIMS-MOVE G25: the automatically processed ERAs report's Process Unsent Claims of the Next Insurance with the claims area
		///served: applyNextInsuranceClaims for the claim matched to the ERA's claim; the question about the next insurance's claims asked through
		///funcAsk (the program's asker by default) and a Print answer's claims printed (ClaimsNextInsurance.SendAsking). False with errorText "" when
		///the question was cancelled, with the API's words when refused: nothing written.</summary>
		public static bool ApplyNextInsuranceClaims(long etransNum,int clpSegmentIndex,long claimNum,out string errorText,
			Func<ApiQuestion,string?>? funcAsk=null)
		{
			errorText="";
			try {
				return ClaimsNextInsurance.SendAsking(funcAskUsed => ApiClaims.ApplyNextInsuranceClaims(etransNum,clpSegmentIndex,claimNum,funcAskUsed),
					funcAsk)!=null;
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: applyNextInsuranceClaims for claim "+claimNum.ToString(CultureInfo.InvariantCulture)+" of ERA "
					+etransNum.ToString(CultureInfo.InvariantCulture)+" refused: "+ex.ToLogLine());
				errorText=ClaimsAreaRouted.GetUserText(ex);
				return false;
			}
		}

		///<summary>EtransL.AddMissingEtrans835s with the claims area served: addMissingEraSummaries makes them; true then (a refusal is logged: the
		///list shows the ERAs without the summaries the API could not make). False when not served.</summary>
		public static bool AddMissingSummaries(DateTime dateFrom,DateTime dateTo) {
			try {
				if(!ApiClaims.IsClaimsAreaServed()) {
					return false;
				}
				int countMade=ApiClaims.AddMissingEraSummaries(dateFrom,dateTo);
				if(countMade>0) {
					ApiLog.Write("CLAIMS-MOVE: addMissingEraSummaries made "+countMade.ToString(CultureInfo.InvariantCulture)+" ERA summaries.");
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: addMissingEraSummaries refused: "+ex.ToLogLine());
			}
			return true;
		}
	}
}
