// LEGACY-SEND, slice LS-4 (docs/specs/legacy-claims-sending.md, section 6.6): a request of the program's own connections that is no claim's send, at a practice whose claims the OpenPMS API keeps:
// begun before it goes, for the batch number, and finished with the answer, of which the API writes the rows the program wrote (beginLegacyRequest, finishLegacyRequest). A claim's validation at
// ClaimConnect or XConnect, and (slice LS-5) an eligibility request. A request holds no claim, and asking twice does no harm: one that is never finished ends by itself.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using CodeBase;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness.Eclaims {
	public static partial class LegacyRequests {
		public const string KindClaimValidation="ClaimValidation";
		public const string KindEligibility="Eligibility270";
		public const string TypeClaimConnect="ClaimConnect";
		public const string TypeXConnect="XConnect";
		public const string ResultAnswered="Answered";
		public const string ResultFailed="Failed";
		public const string TextNoFile="The OpenPMS API did not give the claim's file, so the claim could not be checked. Try again.";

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

		///<summary>Whether the API makes the claim's file for its validation. Throws ODException as IsUsed does.</summary>
		public static bool IsFileOfApi() {
			try {
				return IsUsed() && ApiClaims.IsMakingTheFiles();
			}
			catch(ApiException ex) {
				throw new ODException(ex.Message,ex);
			}
		}

		///<summary>Before a claim's validation goes to its clearinghouse. Throws ODException with the API's words: without it there is no number, and the claim could not be sent either.
		///isWithFile: the answer has the claim's file as the API makes it (ApiClaims.IsMakingTheFiles). The sign-in comes with it when IsWithSignIn (WithSignIn).</summary>
		public static LegacyRequest BeginValidation(long hqClearinghouseNum,long claimNum,bool isNumberNeeded,bool isWithFile=false) {
			LegacyRequest legacyRequest;
			bool isWithSignIn=IsWithSignIn();
			try {
				legacyRequest=LegacySender.MakeApi(isBackground:false).BeginRequest(new BeginLegacyRequestRequest { Kind=KindClaimValidation,WithSignIn=isWithSignIn ? (bool?)true : null,ClearinghouseNum=hqClearinghouseNum,
					ComputerName=ODEnvironment.MachineName,ClaimNum=claimNum,NeedsBatchNumber=isNumberNeeded ? (bool?)null : false,WithFiles=isWithFile ? (bool?)true : null });
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: beginLegacyRequest for claim "+claimNum.ToString(System.Globalization.CultureInfo.InvariantCulture)+" failed: "+ex.ToLogLine());
				throw new ODException(GetPlainRefusal(ex),ex);
			}
			if(isWithSignIn) {
				ThrowIfNoSignIn(legacyRequest);
			}
			if(isWithFile && (legacyRequest.Files==null || legacyRequest.Files.Count!=1 || string.IsNullOrWhiteSpace(legacyRequest.Files[0].Text))) {
				ApiLog.Write("LEGACY-SEND: request "+legacyRequest.LegacyRequestNum.ToString(System.Globalization.CultureInfo.InvariantCulture)+" came without the claim's file.");
				throw new ODException(Lans.g("Eclaims",TextNoFile));
			}
			return legacyRequest;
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

		#region Eligibility
		public const string TextNotRecorded="The payer answered, but the answer could not be recorded. Ask again. That does no harm.";

		///<summary>A 270 through one of the program's own connections (docs/specs/legacy-claims-sending.md, section 6.6): the API gives the number and writes the request's row, the answer's and the
		///note, as x270Controller.RequestBenefits writes them when the program owns the claims. funcMakeText: the 270 with that number; not asked when the API gives the sign-in (IsWithSignIn), for then it
		///writes the 270 too, of the plan as it stands in the window. funcAsk: what the connection answers to a 270 with this row, and its benefits page.
		///Returns the 270 read back with its answer, or null with error (an answer that is an error). Throws ApplicationException as RequestBenefits does.</summary>
		internal static Etrans? RequestBenefits(Clearinghouse clearinghouseClin,InsPlan insPlan,InsSub insSub,Carrier? carrier,long patNum,Func<Func<int>,string> funcMakeText,
			Func<Clearinghouse,string,(string response,string? html)> funcAsk,out string error)
		{
			error="";
			ILegacySendApi legacySendApi=LegacySender.MakeApi(isBackground:false);
			LegacyRequest? legacyRequest=null;
			BeginLegacyRequestRequest beginLegacyRequestRequest=new BeginLegacyRequestRequest { Kind=KindEligibility,ClearinghouseNum=clearinghouseClin.HqClearinghouseNum,
				ComputerName=ODEnvironment.MachineName,PatNum=patNum,PlanNum=insPlan.PlanNum,InsSubNum=insSub.InsSubNum };
			Clearinghouse clearinghouseSignedIn=clearinghouseClin;
			string x12message;
			if(IsWithSignIn()) {
				beginLegacyRequestRequest.WithFiles=true;
				beginLegacyRequestRequest.ClinicNum=clearinghouseClin.ClinicNum;
				beginLegacyRequestRequest.GroupNum=insPlan.GroupNum;
				beginLegacyRequestRequest.SubscriberID=insSub.SubscriberID;
				beginLegacyRequestRequest.CarrierNum=carrier?.CarrierNum;
				try {
					legacyRequest=BeginSignedIn(legacySendApi,clearinghouseClin,beginLegacyRequestRequest);
					x12message=GetText(legacyRequest);
				}
				catch(ODException ex) {
					throw new ApplicationException(ex.Message,ex);
				}
				clearinghouseSignedIn=WithSignIn(clearinghouseClin,legacyRequest);
			}
			else {
				x12message=funcMakeText(() => {
					try {
						legacyRequest=legacySendApi.BeginRequest(beginLegacyRequestRequest);
					}
					catch(ApiException ex) {
						ApiLog.Write("LEGACY-SEND: beginLegacyRequest for an eligibility request failed: "+ex.ToLogLine());
						throw new ApplicationException(ClaimsAreaRouted.GetPlainText(ex),ex);
					}
					return legacyRequest.BatchNumber??0;
				});
			}
			void Fail(string reason) {
				try {
					legacySendApi.FinishRequest(legacyRequest!.LegacyRequestNum,new FinishLegacyRequestRequest { Result=ResultFailed,Reason=LegacyFinish.GetReason(reason) });
				}
				catch(ApiException ex) {//the API ends it by itself
					ApiLog.Write("LEGACY-SEND: a failed eligibility request was not recorded: "+ex.ToLogLine());
				}
			}
			string x12response;
			string? html;
			try {
				(x12response,html)=funcAsk(clearinghouseSignedIn,x12message);
			}
			catch(Exception ex) {
				Fail(ex.GetType().Name);
				throw new ApplicationException(Lans.g("FormInsPlan","Connection Error:")+"\r\n"+ex.GetType().Name+"\r\n"+ex.Message);
			}
			if(!X12object.IsX12(x12response)) {//the connection's words: a login that is wrong, a service that is not contracted
				Fail("The answer is not X12.");
				throw new ApplicationException(Lans.g("FormInsPlan","Error:")+"\r\n"+x12response);
			}
			LegacyRequest legacyRequestDone;
			try {
				legacyRequestDone=legacySendApi.FinishRequest(legacyRequest!.LegacyRequestNum,new FinishLegacyRequestRequest { Result=ResultAnswered,MessageText=LegacyFinish.GetText(x12message),
					ResponseText=x12response,ResponseHtml=LegacyFinish.GetText(html) });
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: the answer to an eligibility request was not recorded: "+ex.ToLogLine());
				throw new ApplicationException(Lans.g("FormInsPlan",TextNotRecorded)+"\r\n"+ClaimsAreaRouted.GetPlainText(ex),ex);
			}
			return ClaimsLeftoversRouted.MakeEligibilityResult(patNum,insPlan,insSub,new RequestEligibilityResponse { EtransNum=legacyRequestDone.EtransNum??0,AckEtransNum=legacyRequestDone.AckEtransNum,
				AckEtype=legacyRequestDone.AckEtype,Error=legacyRequestDone.Error,Note=legacyRequestDone.Note,X12=x12response },out error);
		}
		#endregion Eligibility
	}
}
