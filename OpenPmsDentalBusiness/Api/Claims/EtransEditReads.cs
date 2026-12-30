// READS-RD6 (docs/port-notes/READS-RD6.md, section 20): one transaction with its acknowledgement and both messages (getEtransEdit), as the windows opened from a history show it: Edit Transaction, a claim
// status response, and a benefit request with its answer. The rows are the program's; the messages are as they are stored, so a window masks what it shows of them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using DbEtrans=OpenPmsDentalBusiness.Etrans;

namespace OpenPmsDentalBusiness.Api.ClaimsArea {
	///<summary>Two are equal when they ask the same.</summary>
	public sealed class EtransEditQuestion:IApiScreenAsked,IEquatable<EtransEditQuestion> {
		public long EtransNum { get; }

		public EtransEditQuestion(long etransNum) {
			EtransNum=etransNum;
		}

		public ApiCall MakeCall() {
			return new ApiCall(ApiOperations.GetEtransEdit) { PathValues=new Dictionary<string,long> { [nameof(EtransNum)]=EtransNum } };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		///<summary>Whose claim it is the answer says (Covers).</summary>
		public ApiScreenScope ToScope() {
			return InsurancePaymentReads.MakeScope(Array.Empty<KeyValuePair<string,string>>(),EtransNum);
		}

		public bool Equals(EtransEditQuestion? other) {
			return other!=null && EtransNum==other.EtransNum;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as EtransEditQuestion);
		}

		public override int GetHashCode() {
			return EtransNum.GetHashCode();
		}
	}

	///<summary>A transaction and what was sent or received with it.</summary>
	public sealed class EtransText {
		///<summary>The caller's own to change.</summary>
		public DbEtrans Row { get; }
		///<summary>Whole, an X12 message with a line for each segment as EtransMessageTexts.GetMessageText gives it: a window masks what the user may not see. "" when there is none.</summary>
		public string MessageText { get; }
		public string ETag { get; }

		internal EtransText(DbEtrans etrans,string messageText,string eTag) {
			Row=etrans;
			MessageText=messageText;
			ETag=eTag;
		}
	}

	///<summary>An answer, made off the window's thread.</summary>
	public sealed class EtransEditRead:ClaimAnswer {
		public EtransEditQuestion Question { get; }
		public EtransText Etrans { get; }
		///<summary>Null: none, or it is gone.</summary>
		public EtransText? Ack { get; }
		///<summary>What names the claim. Null: the transaction is of none, or the claim is gone.</summary>
		public EtransEditClaim? Claim { get; }
		public bool IsClaimGone { get; }
		///<summary>What a payer's answer about benefits says of the subscriber's dates and the plan's group number. Null: it is none that can be read.</summary>
		public EtransBenefitAnswer? BenefitAnswer { get; }
		///<summary>It is a report with insurance payments that are not among the ERAs.</summary>
		public bool HasErasNotListed { get; }

		///<summary>Throws ApiException when something is missing or cannot be read.</summary>
		public EtransEditRead(EtransEditQuestion etransEditQuestion,JsonObject jsonObject):base(ApiOperations.GetEtransEdit) {
			Question=etransEditQuestion;
			Etrans=ReadText((Need(jsonObject,"Etrans") as JsonObject)??throw MakeInvalid("Etrans"));
			if(Etrans.Row.EtransNum!=etransEditQuestion.EtransNum) {
				throw MakeInvalid("Etrans");
			}
			JsonObject? jsonObjectAck=NeedOrNull(jsonObject,"Ack");
			Ack=jsonObjectAck==null ? null : ReadText(jsonObjectAck);
			JsonObject? jsonObjectClaim=NeedOrNull(jsonObject,"Claim");
			Claim=jsonObjectClaim==null ? null : ReadFacts<EtransEditClaim>(jsonObjectClaim,"Claim");
			JsonObject? jsonObjectBenefitAnswer=NeedOrNull(jsonObject,"BenefitAnswer");
			BenefitAnswer=jsonObjectBenefitAnswer==null ? null : ReadFacts<EtransBenefitAnswer>(jsonObjectBenefitAnswer,"BenefitAnswer");
			IsClaimGone=ReadFacts<bool>(Need(jsonObject,"IsClaimGone"),"IsClaimGone");
			HasErasNotListed=ReadFacts<bool>(Need(jsonObject,"HasErasNotListed"),"HasErasNotListed");
		}

		private EtransText ReadText(JsonObject jsonObject) {
			return new EtransText(ReadRow<DbEtrans>(jsonObject),EtransMessageTexts.TidyMessageTextX12(ReadFacts<string>(Need(jsonObject,"MessageText"),"MessageText")),ReadFacts<string>(Need(jsonObject,"ETag"),"ETag"));
		}
	}

	///<summary>For callers that wait for the answer, off the window's thread. Throws ApiException.</summary>
	public static class EtransEditReads {
		///<summary>Null: the transaction does not exist any more.</summary>
		public static EtransEditRead? Read(long etransNum) {
			EtransEditQuestion etransEditQuestion=new EtransEditQuestion(etransNum);
			try {
				return new EtransEditRead(etransEditQuestion,SetupLists.SetupListCalls.Send<JsonObject>(etransEditQuestion.MakeCall()).Value!);
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
		}

		///<summary>For a print, at the click and for nothing else: the API enters it in the Audit Trail before it answers, so the program writes no line of its own. The caller keeps nothing of it. Throws also when the transaction is gone, or when the
		///print can't be entered: nothing is printed then.</summary>
		public static EtransEditRead ReadForPrint(long etransNum) {
			EtransEditQuestion etransEditQuestion=new EtransEditQuestion(etransNum);
			ApiCall apiCall=new ApiCall(ApiOperations.GetEtransEdit) { PathValues=new Dictionary<string,long> { [nameof(EtransEditQuestion.EtransNum)]=etransNum },Query=new[] { KeyValuePair.Create("ForPrint","true") } };
			try {
				return new EtransEditRead(etransEditQuestion,SetupLists.SetupListCalls.Send<JsonObject>(apiCall).Value!);
			}
			catch(ApiException ex) when(ex.Status==404) {
				throw MakeGone();
			}
		}

		///<summary>For a caller to whom a transaction that is gone is a failure like any other.</summary>
		public static ApiException MakeGone() {
			return new ApiException(ApiOperations.GetEtransEdit.OperationId,404,"not_found","",TextGone);
		}

		public static string TextGone => Lans.g("EtransEditReads","This transaction could not be found, it was most likely deleted.");

		///<summary>The newest time that the claim was sent or printed. 0: never.</summary>
		public static long FindNewestSent(long claimNum) {
			return Eclaims.OpenPmsApiClaimDelivery.GetHistoryForClaims(new List<long> { claimNum }).OrderByDescending(x => x.DateTimeTrans).FirstOrDefault()?.EtransNum??0;
		}
	}
}
