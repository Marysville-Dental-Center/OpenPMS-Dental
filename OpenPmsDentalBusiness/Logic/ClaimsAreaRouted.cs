// CLAIMS-MOVE-3 (docs/specs/claims-move-program.md, sections 4.5 to 4.7): the batch writers of the claims area with the area served by the
// OpenPMS API: each calls its operation for the whole selection and reads back what the window shows, so the window stays as it is; with the
// area not served the program's own code runs, unchanged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	///<summary>CLAIMS-MOVE-4: what createClaimsFromProcedures made, read back from the database: the claims in the API's order, what the program
	///would have shown afterwards without asking, whether staff cancelled a question, and the refusal's text for staff ("" when none).</summary>
	public sealed class ClaimsRoutedCreate {
		public List<Claim> ListClaims { get; }=new List<Claim>();
		public List<string> ListMessages { get; }=new List<string>();
		public bool IsCancelled { get; set; }
		public string ErrorText { get; set; }="";
		///<summary>NAMES-API: the refusal's words with its records by number (ClaimsAreaRouted.GetPlainText), for an exception or a log: ErrorText may
		///name a patient.</summary>
		public string ErrorTextPlain { get; set; }="";
		///<summary>Why the request made no claim; null when it was answered.</summary>
		public ApiException? Failure { get; set; }
		///<summary>CLAIMS-MOVE-13 follow-up (Q3, OpenPMS-Dental-API 15880a3): a refusal after claims were made (Step Others: the tertiary refused
		///after the secondary), in the program's words, with its heading ("Tertiary Claim Error"); empty when nothing was refused.</summary>
		public string PartialErrorText { get; set; }="";
		public string PartialErrorTitle { get; set; }="";
		///<summary>SEAT-DATE-1 (docs/specs/seat-date-claims.md, section 4; ClaimCreateResult.SeatHeldClaimNums): the claims of ListClaims made held
		///until their procedures' seat; empty when none was.</summary>
		public List<long> ListSeatHeldClaimNums { get; }=new List<long>();
	}

	public static class ClaimsAreaRouted {
		///<summary>Tests only: reads a claim instead of the database (Claims.GetClaim).</summary>
		public static Func<long,Claim?>? FuncReadClaimOverride { get; set; }

		public static Claim? ReadClaim(long claimNum) {
			return FuncReadClaimOverride!=null ? FuncReadClaimOverride(claimNum) : Claims.GetClaim(claimNum);
		}

		///<summary>A refusal of the API in staff's words, for a message box: its message, and the program's words of a claim not made
		///(ApiException.UserDetail) when they say more, with the records it names by their names. It may name a patient: shown only, never put in an
		///exception's message, a log or a file (GetPlainText).</summary>
		public static string GetUserText(ApiException apiException) {
			return GetUserText(apiException,RecordNameReader.ReadAsSeen);
		}

		///<summary>The same of ex, in which apiException was found (ApiException.FindIn): an exception that the program made of a refusal has the program's own words for staff.</summary>
		public static string GetUserText(Exception ex,ApiException apiException) {
			return ex is ApiException || ex is ClaimsAreaFailedException ? GetUserText(apiException) : ex.Message;
		}

		///<summary>NAMES-API: the refusal's words as the API sent them, its records by number only (no patient data, the API's rule for its texts): for
		///an exception's message, which a crash report and the logs write, and for any log.</summary>
		public static string GetPlainText(ApiException apiException) {
			if(Api.Ledger.MoneySaves.IsMaybeUnfinished(apiException)) {
				return Api.Ledger.MoneySaves.GetText(apiException);
			}
			return apiException.UserDetail=="" || apiException.UserDetail==apiException.Message
				? apiException.Message
				: apiException.Message+"\r\n"+apiException.UserDetail;
		}

		///<summary>A question of the API in staff's words, for a message box: the records that it names by number, by their names. Shown only, never logged.</summary>
		public static string GetQuestionText(ApiQuestion apiQuestion) {
			return apiQuestion.References.Count==0 ? apiQuestion.Text
				: RecordNameText.Render(apiQuestion.Text,apiQuestion.References,RecordNameText.ReadNames(apiQuestion.References,RecordNameReader.ReadAsSeen),isShort:false).Text;
		}

		///<summary>GetUserText, with the names the OpenPMS API gave (Problem.references[].name) and the rest read through funcReadNames
		///(RecordNameReader.ReadAsSeen; a test's own).</summary>
		public static string GetUserText(ApiException apiException,Func<IEnumerable<(RecordKind kind,long num)>,RecordNameBook> funcReadNames) {
			return GetUserText(apiException,funcReadNames,isFieldErrorsListed:true);
		}

		///<summary>GetUserText without "What was not valid:", for a caller that lists the field errors' reasons in its own words (a batch send's
		///reason for each claim, ClaimsSendRouted.GetRefusalText), so that no reason shows twice.</summary>
		internal static string GetUserTextFieldErrorsApart(ApiException apiException) {
			return GetUserText(apiException,RecordNameReader.ReadAsSeen,isFieldErrorsListed:false);
		}

		private static string GetUserText(ApiException apiException,Func<IEnumerable<(RecordKind kind,long num)>,RecordNameBook> funcReadNames,
			bool isFieldErrorsListed)
		{
			string text=GetPlainText(apiException);
			string fieldLines=isFieldErrorsListed ? GetFieldErrorLines(apiException) : "";//FB-4h: what the API found not valid
			if(apiException.References.Count==0) {
				return text+fieldLines;
			}
			//NAMES (record-names.md, sections 6 and 8): the records it names by number, by their names; the numbers after, for support
			RecordNameBook recordNameBook=RecordNameText.ReadNames(apiException.References,funcReadNames);
			string numbers=RecordNameText.GetNumbersLine(apiException.References,recordNameBook);
			return RecordNameText.Render(text,apiException.References,recordNameBook,isShort:false).Text+fieldLines+(numbers=="" ? "" : "\r\n"+numbers);
		}

		///<summary>FB-4h (fb4-revisions.md, section 11; owner, 2026-12-19: Edit Claim's "The request is not valid" needs more): the API's field errors
		///for staff, after "What was not valid:", one line each: the field in words (GetFieldWords) and the API's reason; the first five, then how
		///many more. "" when there are none.</summary>
		public static string GetFieldErrorLines(ApiException apiException) {
			const int countShown=5;
			if(apiException.FieldErrors.Count==0) {
				return "";
			}
			StringBuilder stringBuilder=new StringBuilder();
			stringBuilder.Append("\r\n").Append(Lans.g("ClaimsAreaRouted","What was not valid:"));
			foreach(ApiFieldError apiFieldError in apiException.FieldErrors.Take(countShown)) {
				stringBuilder.Append("\r\n- ").Append(GetFieldWords(apiFieldError.Field));
				if(apiFieldError.Message!="") {
					stringBuilder.Append(": ").Append(apiFieldError.Message);
				}
			}
			if(apiException.FieldErrors.Count>countShown) {
				stringBuilder.Append("\r\n").Append(Lans.g("ClaimsAreaRouted","and")+" "+(apiException.FieldErrors.Count-countShown).ToString(CultureInfo.InvariantCulture)
					+" "+Lans.g("ClaimsAreaRouted","more"));
			}
			return stringBuilder.ToString();
		}

		///<summary>FB-4h: an API field path in words: its parts joined by " > ", a row index counted from 1 ("Procedures[0]": "Procedure 1"), a part
		///ending in Num read as "... number" ("AptNum": "Appointment number"; "Apt" and "Proc" spelled out), a capitalised name split into words
		///("DateService": "Date service").</summary>
		public static string GetFieldWords(string field) {
			List<string> listParts=new List<string>();
			foreach(string part in (field??"").Split(new[] { '.' },StringSplitOptions.RemoveEmptyEntries)) {
				Match match=Regex.Match(part,@"^([A-Za-z_][A-Za-z0-9_]*)\[(\d{1,6})\]$");
				if(match.Success) {
					string name=match.Groups[1].Value;
					if(name.Length>3 && name.EndsWith("s",StringComparison.Ordinal)) {
						name=name.Substring(0,name.Length-1);//a list's row: Procedures[0] is "Procedure 1"
					}
					listParts.Add(GetNameWords(name)+" "+(int.Parse(match.Groups[2].Value,CultureInfo.InvariantCulture)+1).ToString(CultureInfo.InvariantCulture));
					continue;
				}
				listParts.Add(GetNameWords(part));
			}
			return listParts.Count==0 ? field??"" : string.Join(" > ",listParts);
		}

		private static string GetNameWords(string name) {
			bool isNum=name.Length>3 && name.EndsWith("Num",StringComparison.Ordinal);
			string stem=isNum ? name.Substring(0,name.Length-3) : name;
			if(stem=="Apt") {
				stem="Appointment";
			}
			else if(stem=="Proc") {
				stem="Procedure";
			}
			string words=Regex.Replace(stem,"(?<=[a-z0-9])(?=[A-Z])"," ").Replace("_"," ").Trim();
			if(words.Length>1) {
				words=words.Substring(0,1)+words.Substring(1).ToLowerInvariant();
			}
			return isNum ? words+" number" : words;
		}

		///<summary>CLAIMS-MOVE-4: the program's claim creation through createClaimsFromProcedures, its questions asked through funcAsk; the claims it
		///made read back. A refusal is logged with its code and given back in staff's words, never thrown. isReadBack false: for who only counts them,
		///the claims have nothing but their number and patient.</summary>
		public static ClaimsRoutedCreate CreateClaims(CreateClaimsFromProceduresRequest createClaimsFromProceduresRequest,Func<ApiQuestion,string?> funcAsk,
			string? idempotencyKey=null,bool isReadBack=true)
		{
			ClaimsRoutedCreate claimsRoutedCreate=new ClaimsRoutedCreate();
			ClaimCreateResult? claimCreateResult;
			try {
				claimCreateResult=ApiClaims.CreateClaimsFromProcedures(createClaimsFromProceduresRequest,funcAsk,idempotencyKey);
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: createClaimsFromProcedures ("+(createClaimsFromProceduresRequest.Source??ApiClaims.SourceAccount)+", "
					+createClaimsFromProceduresRequest.ClaimType+") for patient "+createClaimsFromProceduresRequest.PatNum.ToString(System.Globalization.CultureInfo.InvariantCulture)
					+" made no claim: "+ex.ToLogLine());
				claimsRoutedCreate.ErrorText=GetUserText(ex);
				claimsRoutedCreate.ErrorTextPlain=GetPlainText(ex);
				claimsRoutedCreate.Failure=ex;
				return claimsRoutedCreate;
			}
			if(claimCreateResult==null) {
				claimsRoutedCreate.IsCancelled=true;
				return claimsRoutedCreate;
			}
			foreach(Api.Claim claimApi in claimCreateResult.Claims) {
				Claim? claim=!(claimApi.ClaimNum>0) ? null
					: isReadBack ? ReadClaim(claimApi.ClaimNum.Value) : new Claim { ClaimNum=claimApi.ClaimNum.Value,PatNum=createClaimsFromProceduresRequest.PatNum };
				if(claim!=null) {
					claimsRoutedCreate.ListClaims.Add(claim);
				}
			}
			//SEAT-DATE-1: the held ones among them, in the answer's order
			claimsRoutedCreate.ListSeatHeldClaimNums.AddRange((claimCreateResult.SeatHeldClaimNums??new List<long>()).Where(x => x>0
				&& claimsRoutedCreate.ListClaims.Any(y => y.ClaimNum==x)).Distinct());
			claimsRoutedCreate.ListMessages.AddRange((claimCreateResult.Messages??new List<string>()).Where(x => !string.IsNullOrWhiteSpace(x)));
			if(!string.IsNullOrWhiteSpace(claimCreateResult.ErrorText)) {
				claimsRoutedCreate.PartialErrorText=claimCreateResult.ErrorText!;
				claimsRoutedCreate.PartialErrorTitle=claimCreateResult.ErrorTitle??"";
				ApiLog.Write("CLAIMS-MOVE: createClaimsFromProcedures for patient "
					+createClaimsFromProceduresRequest.PatNum.ToString(System.Globalization.CultureInfo.InvariantCulture)+" made "
					+claimsRoutedCreate.ListClaims.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)+" claim(s), then refused one.");
			}
			return claimsRoutedCreate;
		}

		///<summary>CreateClaims for a request that may ask the next insurance question (createClaimsFromProcedures with Step Others): a Print
		///answer's claims printed by the program once the claims are made (ClaimsNextInsurance.SendAsking), none when a question was cancelled or the
		///request refused.</summary>
		public static ClaimsRoutedCreate CreateClaimsAsking(CreateClaimsFromProceduresRequest createClaimsFromProceduresRequest,
			Func<ApiQuestion,string?> funcAsk,Action<IReadOnlyList<long>>? actionPrint=null)
		{
			ClaimsRoutedCreate? claimsRoutedCreate=null;
			ClaimsNextInsurance.SendAsking(funcAskUsed => {
				claimsRoutedCreate=CreateClaims(createClaimsFromProceduresRequest,funcAskUsed);
				return claimsRoutedCreate.IsCancelled || claimsRoutedCreate.ErrorText!="" ? null : claimsRoutedCreate;
			},funcAsk,actionPrint);
			return claimsRoutedCreate!;
		}

		///<summary>Tests only: reads a claim's tracking entries of one type instead of the database (ClaimTrackings.RefreshForClaim).</summary>
		public static Func<ClaimTrackingType,long,List<ClaimTracking>>? FuncReadTrackingsOverride { get; set; }

		private static List<ClaimTracking> ReadTrackings(ClaimTrackingType claimTrackingType,long claimNum) {
			return FuncReadTrackingsOverride!=null ? FuncReadTrackingsOverride(claimTrackingType,claimNum)
				: ClaimTrackings.RefreshForClaim(claimTrackingType,claimNum);
		}

		///<summary>ClaimTrackings.Assign through assignClaimTrackings: the claims' ClaimUser entries as the database holds them after it, as Assign
		///returns them.</summary>
		public static List<ClaimTracking> AssignClaimTrackings(List<long> listClaimNums,long assignUserNum) {
			ApiClaims.AssignClaimTrackings(listClaimNums,assignUserNum);
			return listClaimNums.Distinct().SelectMany(x => ReadTrackings(ClaimTrackingType.ClaimUser,x)).ToList();
		}

		///<summary>The custom tracking window's new entries through updateClaimsCustomTracking: the claims' CustomTracking set in memory as the window
		///sets it, and each claim's newest StatusHistory entry read back, in the claims' order (null where none).</summary>
		public static List<ClaimTracking?> UpdateClaimsCustomTracking(List<Claim> listClaims,string note,long trackingDefNum,long trackingErrorDefNum) {
			ApiClaims.UpdateClaimsCustomTracking(listClaims.Select(x => x.ClaimNum).ToList(),note,trackingDefNum,trackingErrorDefNum);
			List<ClaimTracking?> listClaimTrackings=new List<ClaimTracking?>();
			for(int i=0;i<listClaims.Count;i++) {
				listClaims[i].CustomTracking=trackingDefNum;
				listClaimTrackings.Add(ReadTrackings(ClaimTrackingType.StatusHistory,listClaims[i].ClaimNum).OrderByDescending(x => x.ClaimTrackingNum)
					.FirstOrDefault());
			}
			return listClaimTrackings;
		}

		///<summary>Ins Pay Fix's list of the claims it leaves because they are dated after today (unless the preferences allow future payments), as the
		///window words it: "\r\n{patNumLabel} {PatNum}, {DateService}" per claim, in the list's order; claims gone are skipped.</summary>
		public static string GetInsPayFixFutureDatedText(List<ClaimPaySplit> listClaimPaySplits,DateTime dateNow,Func<long,Claim?> funcGetClaim,
			bool isFutureAllowed,string patNumLabel)
		{
			if(isFutureAllowed) {
				return "";
			}
			string text="";
			for(int i=0;i<listClaimPaySplits.Count;i++) {
				Claim? claim=funcGetClaim(listClaimPaySplits[i].ClaimNum);
				if(claim==null || claim.DateReceived.Date<=dateNow) {
					continue;
				}
				text+="\r\n"+patNumLabel+" "+claim.PatNum+", "+claim.DateService.ToShortDateString();
			}
			return text;
		}

		///<summary>The automatically processed ERAs' Acknowledge: the summaries not yet approved, approved through acknowledgeEras with the area served,
		///else each saved by the program as before; set approved in memory either way. Returns whether any was not yet approved.</summary>
		public static bool AcknowledgeEras(List<Etrans835> listEtrans835s) {
			List<Etrans835> listEtrans835sToApprove=listEtrans835s.FindAll(x => !x.IsApproved);
			if(listEtrans835sToApprove.Count==0) {
				return false;
			}
			if(ApiClaims.IsClaimsAreaServed()) {
				ApiClaims.AcknowledgeEras(listEtrans835sToApprove.Select(x => x.EtransNum).ToList());
				listEtrans835sToApprove.ForEach(x => x.IsApproved=true);
				return true;
			}
			for(int i=0;i<listEtrans835sToApprove.Count;i++) {
				Etrans835 etrans835Old=listEtrans835sToApprove[i].Copy();
				listEtrans835sToApprove[i].IsApproved=true;
				Etrans835s.Update(listEtrans835sToApprove[i],etrans835Old);
			}
			return true;
		}
	}
}
