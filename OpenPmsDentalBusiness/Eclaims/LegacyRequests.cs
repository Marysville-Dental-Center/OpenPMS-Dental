// LEGACY-SEND, slice LS-4 (docs/specs/legacy-claims-sending.md, section 6.6): a request of the program's own connections that is no claim's send, at a practice whose claims the OpenPMS API keeps:
// begun before it goes, for the batch number, and finished with the answer, of which the API writes the rows the program wrote (beginLegacyRequest, finishLegacyRequest). A claim's validation at
// ClaimConnect or XConnect here; the eligibility request (Eligibility270) comes with slice LS-5. A request holds no claim, and asking twice does no harm: one that is never finished ends by itself.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using CodeBase;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness.Eclaims {
	public static class LegacyRequests {
		public const string KindClaimValidation="ClaimValidation";
		public const string TypeClaimConnect="ClaimConnect";
		public const string TypeXConnect="XConnect";
		public const string ResultAnswered="Answered";
		public const string ResultFailed="Failed";

		///<summary>Whether the requests are recorded through the API: the program sends and the API keeps the claims. Then the program writes no row of them. Throws ODException when that could
		///not be read.</summary>
		public static bool IsUsed() {
			try {
				return ApiClaims.IsProgramSendingForApi();
			}
			catch(ApiAreaUnavailableException ex) {
				throw new ODException(ex.Message,ex);
			}
		}

		///<summary>Before a claim's validation goes to its clearinghouse. Throws ODException with the API's words: without it there is no number, and the claim could not be sent either.</summary>
		public static LegacyRequest BeginValidation(long hqClearinghouseNum,long claimNum,bool isNumberNeeded) {
			try {
				return LegacySender.MakeApi(isBackground:false).BeginRequest(new BeginLegacyRequestRequest { Kind=KindClaimValidation,ClearinghouseNum=hqClearinghouseNum,ComputerName=ODEnvironment.MachineName,
					ClaimNum=claimNum,NeedsBatchNumber=isNumberNeeded ? (bool?)null : false });
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: beginLegacyRequest for claim "+claimNum.ToString(System.Globalization.CultureInfo.InvariantCulture)+" failed: "+ex.ToLogLine());
				throw new ODException(ClaimsAreaRouted.GetPlainText(ex),ex);
			}
		}

		///<summary>The validation's answer, or that none came (response null). requestText: what was asked, for a type that keeps it (XConnect); null else. Never throws ApiException: a failure to
		///record must not hide the validation's result.</summary>
		public static LegacyRequest? FinishValidation(long legacyRequestNum,string type,string? requestText,string? response) {
			FinishLegacyRequestRequest finishLegacyRequestRequest=new FinishLegacyRequestRequest { Result=response==null ? ResultFailed : ResultAnswered,RequestType=type,
				MessageText=LegacyFinish.GetText(requestText),ResponseText=response };
			try {
				return LegacySender.MakeApi(isBackground:false).FinishRequest(legacyRequestNum,finishLegacyRequestRequest);
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: finishLegacyRequest for request "+legacyRequestNum.ToString(System.Globalization.CultureInfo.InvariantCulture)+" failed: "+ex.ToLogLine());
				return null;
			}
		}
	}
}
