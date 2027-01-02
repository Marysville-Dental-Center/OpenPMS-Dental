// CLAIMS-MOVE-4 (docs/specs/claims-move-program.md, sections 3, 4.2 and 6): making claims through createClaimsFromProcedures (Account's New Claim,
// Primary, Secondary, Medical and Other, Procedures Not Billed's New Claims, the Treatment Plan's and the Chart's preauthorizations), Edit Claim's
// Cancel of a new claim through cancelNewClaim, and the question loop every prompting operation of the area shares: the API answers 409
// question with the program's prompt, the caller asks staff and sends the same request again with the answer in Answers, by the question's code.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	///<summary>CLAIMS-MOVE-4: how a question of the API is asked (ApiClaims.GetQuestionButtons).</summary>
	public enum ApiQuestionButtons { Other,OkCancel,YesNo,YesNoCancel }

	public static partial class ApiClaims {
		///<summary>422: the claim was not made; the problem's detail carries the program's words (ApiException.UserDetail).</summary>
		public const string CodeClaimNotMade="claim_not_made";
		///<summary>The most questions one request may ask before the loop gives up (the program's own prompts are at most three per claim).</summary>
		public const int QuestionsMax=10;
		public const string SourceAccount="Account";
		public const string SourceTreatPlan="TreatPlan";
		public const string SourceProcNotBilled="ProcNotBilled";
		///<summary>G14 (OpenPMS-Dental-API 158811d): Step Lead makes the lead claim alone (the Account's New Claim before Edit Claim opens on it, the
		///Primary menu item); Others, after Edit Claim's OK on it (LeadClaimNum), makes the secondary and tertiary with their questions.</summary>
		public const string StepLead="Lead";
		public const string StepOthers="Others";

		#region The question loop
		///<summary>Sends a request of the area until the API answers it: each 409 question is asked through funcAsk (the chosen choice's value, or null
		///when staff cancel) and the request sent again with every answer so far (null before the first). Returns null when a question was cancelled.
		///A question asked again after its answer, more than QuestionsMax questions, or an answer that is not one of the question's choices is not
		///looped on: the ApiException is thrown, as every other refusal. Throws ApiException.</summary>
		public static T? SendAnswering<T>(Func<Dictionary<string,string>?,T> funcSend,Func<ApiQuestion,string?> funcAsk) where T:class {
			Dictionary<string,string>? dictAnswers=null;
			for(int i=0;;i++) {
				try {
					return funcSend(dictAnswers==null ? null : new Dictionary<string,string>(dictAnswers,StringComparer.Ordinal));
				}
				catch(ApiException ex) when(ex.Status==409 && ex.Code==CodeQuestion && ex.Question!=null) {
					if(i>=QuestionsMax || (dictAnswers!=null && dictAnswers.ContainsKey(ex.Question.Code))) {
						throw;
					}
					string? value=funcAsk(ex.Question);
					if(value==null) {
						return null;
					}
					if(!ex.Question.Choices.Any(x => x.value==value)) {
						throw;
					}
					dictAnswers??=new Dictionary<string,string>(StringComparer.Ordinal);
					dictAnswers[ex.Question.Code]=value;
				}
			}
		}

		///<summary>The message box buttons a question's choices are, by their labels (OK and Cancel, Yes and No, Yes, No and Cancel, in any order);
		///Other for any other choices, asked as a list.</summary>
		public static ApiQuestionButtons GetQuestionButtons(ApiQuestion apiQuestion) {
			List<string> listLabels=apiQuestion.Choices.Select(x => x.label.Trim().ToLowerInvariant()).OrderBy(x => x,StringComparer.Ordinal).ToList();
			if(listLabels.SequenceEqual(new[] { "cancel","ok" })) {
				return ApiQuestionButtons.OkCancel;
			}
			if(listLabels.SequenceEqual(new[] { "no","yes" })) {
				return ApiQuestionButtons.YesNo;
			}
			if(listLabels.SequenceEqual(new[] { "cancel","no","yes" })) {
				return ApiQuestionButtons.YesNoCancel;
			}
			return ApiQuestionButtons.Other;
		}

		///<summary>sendClaims and resendClaim ask it before a claim goes again whose newest delivery failed and may be with the payer. No is its default.</summary>
		public const string CodeMayBeWithPayer="may_be_with_payer";
		///<summary>Its choice that sends; the labels are sentences ("Send it anyway ...").</summary>
		public const string ChoiceYes="Yes";
		///<summary>409 of a send: the claim was sent before, or the API is still at it.</summary>
		public const string CodeAlreadySent="already_sent";
		///<summary>sendClaims: another sent it between the API's question and its send.</summary>
		public const string CodeSentMeanwhile="sent_meanwhile";
		///<summary>The questions that are prompts of the program's own windows and keep their default button, the first. The rest have a box of their own (ClaimsApiQuestionL.Ask).
		///</summary>
		private static readonly HashSet<string> _hashSetQuestionsOfTheProgram=new HashSet<string>(StringComparer.Ordinal) { "zero_fee_procedure","zero_fee_procedures",
			"zero_fee_procedures_secondary","zero_fee_procedures_tertiary","zero_fee_procedures_medical","zero_fee_procedures_other",
			"era_eob_totals","detach_era_preauths","save_allowed_fees" };

		///<summary>Whether the button that does nothing is the question's default (No, or Cancel): for one this version of the program does not know, for a claim that may be with the
		///payer, and for a payment of an ERA that was entered already. Enter pressed in passing then does no harm.</summary>
		public static bool IsQuestionDefaultNo(ApiQuestion apiQuestion) {
			return !_hashSetQuestionsOfTheProgram.Contains(apiQuestion.Code) && !apiQuestion.Code.StartsWith("medical_eob",StringComparison.Ordinal);
		}

		///<summary>The value of the question's choice with this label (case ignored); null for Cancel, which staff answer by stopping: nothing is sent.
		///</summary>
		public static string? GetChoiceValue(ApiQuestion apiQuestion,string label) {
			if(string.Equals(label,"cancel",StringComparison.OrdinalIgnoreCase)) {
				return null;
			}
			foreach((string label,string value) choice in apiQuestion.Choices) {
				if(string.Equals(choice.label.Trim(),label,StringComparison.OrdinalIgnoreCase)) {
					return choice.value;
				}
			}
			return null;
		}

		///<summary>An asker for a yes-or-no confirmation of the program's (funcConfirm shows the text, OK or Cancel): yes chooses the question's first
		///choice, which the API lists first as the program's OK; no cancels.</summary>
		public static Func<ApiQuestion,string?> MakeConfirmAsker(Func<string,bool> funcConfirm) {
			return apiQuestion => funcConfirm(apiQuestion.Text) ? apiQuestion.Choices[0].value : null;
		}
		#endregion The question loop

		#region Making claims
		///<summary>createClaimsFromProcedures: the claims made, in the order the program makes them, and what the program would have shown afterwards.
		///Null when staff cancelled one of its questions. Throws ApiException (422 claim_not_made with the program's words in UserDetail). idempotencyKey: only for a
		///request that is asked nothing back, so that it can be sent again after a lost answer. Null: the same pressed again as the next save after no answer came answers the claims that were made then.</summary>
		public static ClaimCreateResult? CreateClaimsFromProcedures(CreateClaimsFromProceduresRequest createClaimsFromProceduresRequest,
			Func<ApiQuestion,string?> funcAsk,string? idempotencyKey=null)
		{
			//The ortho case's row that shows no banding date says so.
			bool isWithoutBanding=createClaimsFromProceduresRequest.Source==SourceOrthoAuto && createClaimsFromProceduresRequest.OrthoDateBanding==null;
			return SendAnswering(dictAnswers => {
				createClaimsFromProceduresRequest.Answers=dictAnswers;
				ApiCall apiCall=new ApiCall(ApiOperations.CreateClaimsFromProcedures) { Body=createClaimsFromProceduresRequest,IdempotencyKey=idempotencyKey,
					NullFields=isWithoutBanding ? new[] { nameof(CreateClaimsFromProceduresRequest.OrthoDateBanding) } : null };
				return (idempotencyKey==null ? SendNew<ClaimCreateResult>(apiCall,x => x.Claims.Count==0 || x.Claims.Any(y => IsClaimStored(y.ClaimNum??0))) : Send<ClaimCreateResult>(apiCall)).Value ?? new ClaimCreateResult();
			},funcAsk);
		}

		///<summary>The request for the patient's procedures (the program's own selection, in its order, each once).
		///claimType is the program's (P, S, Med, Other, PreAuth); planNum, insSubNum and patRelat only for Other and PreAuth (0 and null leave them
		///out); source null is the Account's.</summary>
		public static CreateClaimsFromProceduresRequest MakeCreateRequest(long patNum,IEnumerable<long> listProcNums,string claimType,long planNum,
			long insSubNum,string? patRelat,string? source)
		{
			return new CreateClaimsFromProceduresRequest {
				PatNum=patNum,
				ProcNums=listProcNums.Where(x => x>0).Distinct().ToList(),
				ClaimType=claimType,
				PlanNum=planNum>0 ? planNum : (long?)null,
				InsSubNum=insSubNum>0 ? insSubNum : (long?)null,
				PatRelat=patRelat,
				Source=source,
			};
		}

		///<summary>G14: the request made the lead claim alone (Step Lead). isPrimaryMenu: the Primary menu item, which makes the dental primary only
		///(PickMedicalClaim false); else the API picks the medical claim as New Claim does (left out: true).</summary>
		public static CreateClaimsFromProceduresRequest SetStepLead(CreateClaimsFromProceduresRequest createClaimsFromProceduresRequest,bool isPrimaryMenu) {
			createClaimsFromProceduresRequest.Step=StepLead;
			createClaimsFromProceduresRequest.LeadClaimNum=null;
			createClaimsFromProceduresRequest.PickMedicalClaim=isPrimaryMenu ? false : (bool?)null;
			return createClaimsFromProceduresRequest;
		}

		///<summary>G14: the request for the later claims after Edit Claim's OK on the lead claim (Step Others, LeadClaimNum).</summary>
		public static CreateClaimsFromProceduresRequest SetStepOthers(CreateClaimsFromProceduresRequest createClaimsFromProceduresRequest,long leadClaimNum) {
			createClaimsFromProceduresRequest.Step=StepOthers;
			createClaimsFromProceduresRequest.LeadClaimNum=leadClaimNum;
			createClaimsFromProceduresRequest.PickMedicalClaim=null;
			createClaimsFromProceduresRequest.Answers=null;
			return createClaimsFromProceduresRequest;
		}

		///<summary>READS-SETUP: a preauthorization of the Treatment Plan module that nobody pressed a button for: the provider ticked its procedures. True when the API is told, and enters it in the
		///Audit Trail; false when its version doesn't take it, and the line is the caller's.</summary>
		public static bool SetTickedByProvider(CreateClaimsFromProceduresRequest createClaimsFromProceduresRequest) {
			if(!SecurityArea.AuditTrailMembers.AreTaken()) {
				return false;
			}
			createClaimsFromProceduresRequest.IsTickedByProvider=true;
			return true;
		}

		///<summary>CLAIMS-MOVE-13 (S18): Procedures Not Billed's group with a claim already (CreateClaimFromWrapper's hasPrimaryClaim,
		///hasSecondaryClaim, hasTertiaryClaim): each flag sent only when set, so a request without them is as before.</summary>
		public static CreateClaimsFromProceduresRequest SetHasClaims(CreateClaimsFromProceduresRequest createClaimsFromProceduresRequest,bool hasPrimaryClaim,
			bool hasSecondaryClaim,bool hasTertiaryClaim)
		{
			createClaimsFromProceduresRequest.HasPriClaim=hasPrimaryClaim ? true : (bool?)null;
			createClaimsFromProceduresRequest.HasSecClaim=hasSecondaryClaim ? true : (bool?)null;
			createClaimsFromProceduresRequest.HasTertiaryClaim=hasTertiaryClaim ? true : (bool?)null;
			return createClaimsFromProceduresRequest;
		}

		private static bool IsClaimStored(long claimNum) {
			try {
				return Send<Claim>(new ApiCall(ApiOperations.GetClaim) { PathValues=PathClaim(claimNum) }).Value!=null;
			}
			catch(ApiException ex) when(ex.Status==404) {
				return false;
			}
		}

		///<summary>cancelNewClaim with the claim's ETag read now (getClaim): Edit Claim's Cancel of a claim it made. Throws ApiException (409
		///payment_entered, 412 or 404 when another computer changed or deleted it).</summary>
		public static void CancelNewClaim(long claimNum) {
			Dictionary<string,long> dictPath=PathClaim(claimNum);
			ApiResponse<Claim> apiResponseRead=Send<Claim>(new ApiCall(ApiOperations.GetClaim) { PathValues=dictPath });
			Send<ApiEmpty>(new ApiCall(ApiOperations.CancelNewClaim) { PathValues=dictPath,IfMatch=apiResponseRead.ETag });
		}

		private static Dictionary<string,long> PathClaim(long claimNum) {
			return new Dictionary<string,long> { { "ClaimNum",claimNum } };
		}
		#endregion Making claims
	}
}
