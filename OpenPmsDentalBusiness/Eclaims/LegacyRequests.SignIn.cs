// LEGACY-SEND (docs/specs/legacy-claims-sending.md, section 6.6): the one place where a connection of the program gets what it signs in with, while the OpenPMS API keeps the claims: with the begin of
// a send, or of a request of its own kind for what has no claim's file (reports, attachments, whether a claim needs any, the benefits page). It is read once for a run at a clearinghouse, laid over a
// copy of the clearinghouse's row that only the run holds, and gone with it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.VendorDirect.DentalXChange;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>What one run at a clearinghouse has. Held by that run alone.</summary>
	public sealed class LegacySignedIn {
		///<summary>The row for the clinic, with what the run signs in with.</summary>
		public Clearinghouse ClearinghouseClin { get; }
		///<summary>What the clearinghouse is told, as the API writes it, without a sign-in in it; null: the program writes it.</summary>
		public string? Text { get; }

		internal LegacySignedIn(Clearinghouse clearinghouseClin,string? text) {
			ClearinghouseClin=clearinghouseClin;
			Text=text;
		}
	}

	public static partial class LegacyRequests {
		public const string KindReportFetch="ReportFetch";
		public const string KindClaimAttachments="ClaimAttachments";
		public const string KindAttachmentCheck="AttachmentCheck";
		public const string KindBenefitsPage="BenefitsPage";
		///<summary>403: the client this program is registered as may not ask for it.</summary>
		public const string CodeClientNotTrusted="client_not_trusted_for_sign_in";
		public const string TextClientNotTrusted="The OpenPMS API does not let this computer's Open PMS sign in to the clearinghouse. Tell your administrator: in the OpenPMS API, this computer's client is not marked as the Open PMS program.";
		public const string TextNoSignIn="The OpenPMS API did not give what the clearinghouse asks for to sign in, so it was not contacted. Try again. If it happens again, tell your administrator.";

		public const string TextNoText="The OpenPMS API did not give the text for the clearinghouse, so it was not contacted. Try again.";

		///<summary>Tests only: in place of the switches.</summary>
		public static Func<bool>? FuncIsWithSignInForTests { get; set; }

		///<summary>Whether a connection signs in with what the API answers to its begin; false: with the clearinghouse's row, as before.
		///STAND-IN until beginLegacyRequest.WithSignIn is in the client (Api/LegacySignInStandIn.cs): then IsFileOfApi(), for whoever gives the sign-in makes the texts too. Throws ODException as IsUsed does.</summary>
		public static bool IsWithSignIn() {
			return FuncIsWithSignInForTests?.Invoke()??false;
		}

		///<summary>A new row: the clearinghouse for the clinic with the begin's connection and sign-in over it. The one that is given stays as it is: it may be the list in memory's. An answer without
		///them (nobody asked): a copy of the row.</summary>
		public static Clearinghouse WithSignIn(Clearinghouse clearinghouseClin,LegacyRequest legacyRequest) {
			return Lay(clearinghouseClin,legacyRequest.SignIn,legacyRequest.Connection);
		}

		///<summary>As for a request.</summary>
		public static Clearinghouse WithSignIn(Clearinghouse clearinghouseClin,LegacyClaimSend legacyClaimSend) {
			return Lay(clearinghouseClin,legacyClaimSend.SignIn,legacyClaimSend.Connection);
		}

		///<summary>One run at a clearinghouse that is neither a send, a validation nor a 270: begun, signed in, finished. func gets what it signs in with, for as many calls as the run has.
		///claimNum: 0 for a request of no claim. funcGetError: of a func that says so in its answer and does not throw, what went wrong; "" for nothing. isWithFile: the API writes what the clearinghouse is
		///told of the claim, with this narrative. Throws ODException in words for staff when the API does not begin it, and then the clearinghouse was not contacted; else what func throws.</summary>
		public static T RunSignedIn<T>(string kind,Clearinghouse clearinghouseClin,long claimNum,Func<LegacySignedIn,T> func,Func<T,string>? funcGetError=null,bool isBackground=false,
			bool isWithFile=false,string? narrative=null)
		{
			if(!IsWithSignIn()) {
				return func(new LegacySignedIn(clearinghouseClin,null));
			}
			ILegacySendApi legacySendApi=LegacySender.MakeApi(isBackground);
			LegacyRequest legacyRequest=BeginSignedIn(legacySendApi,clearinghouseClin,new BeginLegacyRequestRequest { Kind=kind,ClaimNum=claimNum==0 ? (long?)null : claimNum,
				ClinicNum=claimNum==0 ? clearinghouseClin.ClinicNum : (long?)null,WithFiles=isWithFile ? (bool?)true : null,Narrative=isWithFile ? narrative : null });
			bool isAnswered=false;
			try {
				T answer=func(new LegacySignedIn(WithSignIn(clearinghouseClin,legacyRequest),isWithFile ? GetText(legacyRequest) : null));
				isAnswered=string.IsNullOrEmpty(funcGetError?.Invoke(answer));
				return answer;
			}
			finally {
				try {
					legacySendApi.FinishRequest(legacyRequest.LegacyRequestNum,new FinishLegacyRequestRequest { Result=isAnswered ? ResultAnswered : ResultFailed });
				}
				catch(ApiException ex) {//the API ends it by itself; what the clearinghouse answered counts
					ApiLog.Write("LEGACY-SEND: finishLegacyRequest for request "+legacyRequest.LegacyRequestNum.ToString(CultureInfo.InvariantCulture)+" ("+kind+") failed: "+ex.ToLogLine());
				}
			}
		}

		///<summary>The one text of a request. Throws ODException without it.</summary>
		private static string GetText(LegacyRequest legacyRequest) {
			if(legacyRequest.Files==null || legacyRequest.Files.Count!=1 || string.IsNullOrWhiteSpace(legacyRequest.Files[0].Text)) {
				ApiLog.Write("LEGACY-SEND: request "+legacyRequest.LegacyRequestNum.ToString(CultureInfo.InvariantCulture)+" came without its text.");
				throw new ODException(Lans.g("Eclaims",TextNoText));
			}
			return legacyRequest.Files[0].Text;
		}

		///<summary>beginLegacyRequest with the sign-in, for a request whose kind and records are set. Throws ODException in words for staff.</summary>
		private static LegacyRequest BeginSignedIn(ILegacySendApi legacySendApi,Clearinghouse clearinghouseClin,BeginLegacyRequestRequest beginLegacyRequestRequest) {
			beginLegacyRequestRequest.ClearinghouseNum=GetHqClearinghouseNum(clearinghouseClin);
			beginLegacyRequestRequest.ComputerName=ODEnvironment.MachineName;
			beginLegacyRequestRequest.WithSignIn=true;
			LegacyRequest legacyRequest;
			try {
				legacyRequest=legacySendApi.BeginRequest(beginLegacyRequestRequest);
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: beginLegacyRequest ("+beginLegacyRequestRequest.Kind+") for clearinghouse "
					+beginLegacyRequestRequest.ClearinghouseNum.ToString(CultureInfo.InvariantCulture)+" failed: "+ex.ToLogLine());
				throw new ODException(GetRefusalText(ex),ex);
			}
			ThrowIfNoSignIn(legacyRequest);
			return legacyRequest;
		}

		///<summary>The connection's settings come with every sign-in, also of one that has only a folder.</summary>
		private static void ThrowIfNoSignIn(LegacyRequest legacyRequest) {
			if(legacyRequest.SignIn==null || legacyRequest.Connection==null) {
				ApiLog.Write("LEGACY-SEND: request "+legacyRequest.LegacyRequestNum.ToString(CultureInfo.InvariantCulture)+" came without its sign-in.");
				throw new ODException(Lans.g("Eclaims",TextNoSignIn));
			}
		}

		///<summary>A begin's refusal, for staff.</summary>
		internal static string GetRefusalText(ApiException apiException) {
			return apiException.Code==CodeClientNotTrusted ? Lans.g("Eclaims",TextClientNotTrusted) : ClaimsAreaRouted.GetPlainText(apiException);
		}

		///<summary>The practice's row, whose number the API knows the clearinghouse by.</summary>
		private static long GetHqClearinghouseNum(Clearinghouse clearinghouseClin) {
			return clearinghouseClin.HqClearinghouseNum!=0 ? clearinghouseClin.HqClearinghouseNum : clearinghouseClin.ClearinghouseNum;
		}

		private static Clearinghouse Lay(Clearinghouse clearinghouseClin,LegacySignIn? legacySignIn,LegacyConnection? legacyConnection) {
			Clearinghouse clearinghouse=clearinghouseClin.Copy();
			if(legacyConnection!=null) {
				clearinghouse.Description=legacyConnection.Description??"";
				clearinghouse.CommBridge=ReadName(legacyConnection.CommBridge,clearinghouse.CommBridge);
				clearinghouse.Eformat=ReadName(legacyConnection.Eformat,clearinghouse.Eformat);
				clearinghouse.ExportPath=legacyConnection.ExportPath??"";
				clearinghouse.ResponsePath=legacyConnection.ResponsePath??"";
				clearinghouse.ClientProgram=legacyConnection.ClientProgram??"";
				clearinghouse.ISA08=legacyConnection.ISA08??"";
				clearinghouse.ISA15=legacyConnection.ISA15??"";
				clearinghouse.IsClaimExportAllowed=legacyConnection.IsClaimExportAllowed??clearinghouse.IsClaimExportAllowed;
				clearinghouse.IsEraDownloadAllowed=ReadName(legacyConnection.IsEraDownloadAllowed,clearinghouse.IsEraDownloadAllowed);
				clearinghouse.IsAttachmentSendAllowed=legacyConnection.IsAttachmentSendAllowed??clearinghouse.IsAttachmentSendAllowed;
				clearinghouse.EnableXConnect=legacyConnection.EnableXConnect??false;
				clearinghouse.SetColumnsKnown(nameof(Clearinghouse.ClientProgram),nameof(Clearinghouse.EnableXConnect));
			}
			if(legacySignIn!=null) {//"" too is an answer: the practice has stored none
				clearinghouse.LoginID=legacySignIn.LoginID??"";
				clearinghouse.Password=legacySignIn.Password??"";
				clearinghouse.LocationID=legacySignIn.LocationID??"";
				clearinghouse.PartnerOfSignIn=new DxcPartnerIdentity(legacySignIn.Partner?.Client,legacySignIn.Partner?.ServiceID);
				clearinghouse.SetColumnsKnown(nameof(Clearinghouse.LoginID),nameof(Clearinghouse.Password),nameof(Clearinghouse.LocationID));
			}
			return clearinghouse;
		}

		///<summary>An enum by the API's name of it; the row's own value for one that is not told or not known here.</summary>
		private static T ReadName<T>(string? name,T valueOfRow) where T : struct,Enum {
			return Enum.TryParse(name,out T value) && Enum.IsDefined(typeof(T),value) ? value : valueOfRow;
		}
	}
}
