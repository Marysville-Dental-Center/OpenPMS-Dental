// CLAIMS-MOVE-3 (docs/specs/claims-move-program.md, sections 4.5 to 4.7): the batch writers of the claims area with the area served by the
// OpenPMS API: each calls its operation for the whole selection and reads back what the window shows, so the window stays as it is; with the
// area not served the program's own code runs, unchanged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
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
		///<summary>CLAIMS-MOVE-13 follow-up (Q3, OpenPMS-Dental-API 15880a3): a refusal after claims were made (Step Others: the tertiary refused
		///after the secondary), in the program's words, with its heading ("Tertiary Claim Error"); empty when nothing was refused.</summary>
		public string PartialErrorText { get; set; }="";
		public string PartialErrorTitle { get; set; }="";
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

		///<summary>NAMES-API: the refusal's words as the API sent them, its records by number only (no patient data, the API's rule for its texts): for
		///an exception's message, which a crash report and the logs write, and for any log.</summary>
		public static string GetPlainText(ApiException apiException) {
			return apiException.UserDetail=="" || apiException.UserDetail==apiException.Message
				? apiException.Message
				: apiException.Message+"\r\n"+apiException.UserDetail;
		}

		///<summary>GetUserText, with the names the OpenPMS API gave (Problem.references[].name) and the rest read through funcReadNames
		///(RecordNameReader.ReadAsSeen; a test's own).</summary>
		public static string GetUserText(ApiException apiException,Func<IEnumerable<(RecordKind kind,long num)>,RecordNameBook> funcReadNames) {
			string text=GetPlainText(apiException);
			if(apiException.References.Count==0) {
				return text;
			}
			//NAMES (record-names.md, sections 6 and 8): the records it names by number, by their names; the numbers after, for support
			RecordNameBook recordNameBook=RecordNameText.ReadNames(apiException.References,funcReadNames);
			string numbers=RecordNameText.GetNumbersLine(apiException.References,recordNameBook);
			return RecordNameText.Render(text,apiException.References,recordNameBook,isShort:false).Text+(numbers=="" ? "" : "\r\n"+numbers);
		}

		///<summary>The problem's field errors under its title, one line each: "Claim.ClinicNum: a key, or null (invalid_key)", the field alone with its
		///code when the API gave no message; "" when it had none (as Setup's settings windows show them, ApiSettingsEditor.GetSaveProblem): for Edit
		///Claim's writes (ClaimsEditRouted), after GetUserText. The log names them by field and code only (ApiException.ToLogLine).</summary>
		public static string GetFieldErrorLines(ApiException apiException) {
			StringBuilder stringBuilder=new StringBuilder();
			foreach(ApiFieldError apiFieldError in apiException.FieldErrors) {
				stringBuilder.Append("\r\n"+apiFieldError.Field+(apiFieldError.Message=="" ? "" : ": "+apiFieldError.Message)
					+(apiFieldError.Code=="" ? "" : " ("+apiFieldError.Code+")"));
			}
			return stringBuilder.ToString();
		}

		///<summary>CLAIMS-MOVE-4: the program's claim creation through createClaimsFromProcedures, its questions asked through funcAsk; the claims it
		///made read back. A refusal is logged with its code and given back in staff's words, never thrown.</summary>
		public static ClaimsRoutedCreate CreateClaims(CreateClaimsFromProceduresRequest createClaimsFromProceduresRequest,Func<ApiQuestion,string?> funcAsk) {
			ClaimsRoutedCreate claimsRoutedCreate=new ClaimsRoutedCreate();
			ClaimCreateResult? claimCreateResult;
			try {
				claimCreateResult=ApiClaims.CreateClaimsFromProcedures(createClaimsFromProceduresRequest,funcAsk);
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: createClaimsFromProcedures ("+(createClaimsFromProceduresRequest.Source??ApiClaims.SourceAccount)+", "
					+createClaimsFromProceduresRequest.ClaimType+") for patient "+createClaimsFromProceduresRequest.PatNum.ToString(System.Globalization.CultureInfo.InvariantCulture)
					+" made no claim: "+ex.ToLogLine());
				claimsRoutedCreate.ErrorText=GetUserText(ex);
				claimsRoutedCreate.ErrorTextPlain=GetPlainText(ex);
				return claimsRoutedCreate;
			}
			if(claimCreateResult==null) {
				claimsRoutedCreate.IsCancelled=true;
				return claimsRoutedCreate;
			}
			foreach(Api.Claim claimApi in claimCreateResult.Claims) {
				Claim? claim=claimApi.ClaimNum>0 ? ReadClaim(claimApi.ClaimNum.Value) : null;
				if(claim!=null) {
					claimsRoutedCreate.ListClaims.Add(claim);
				}
			}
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
