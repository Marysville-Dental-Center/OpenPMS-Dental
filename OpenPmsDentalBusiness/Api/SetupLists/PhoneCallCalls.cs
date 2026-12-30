// READS-L1 (docs/port-notes/READS-L1.md, "What the program does when the server makes these calls"): DentalTek dials a number because the OpenPMS API asks it to. This computer gets no token.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Text.Json.Serialization;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	public enum PhoneCallOutcome {
		///<summary>The user's own phone rings.</summary>
		Placed,
		///<summary>DentalTek said no.</summary>
		Refused,
		///<summary>Nobody knows: a phone may have rung. Only a person dials again.</summary>
		Unknown,
		///<summary>DentalTek was not asked.</summary>
		NotSent,
		///<summary>No token is stored: DentalTek knows the caller by the Windows user, so this computer dials.</summary>
		ByWindowsUser,
		///<summary>The vendor's program on this computer has the token ("premise"), so this computer dials.</summary>
		ByLocalToken,
	}

	public sealed class PhoneCallRequest {
		[JsonRequired]
		[JsonPropertyName("PhoneNumber")]
		public string PhoneNumber { get; set; }="";
	}

	public sealed class PhoneCallAnswer {
		[JsonPropertyName("Result")]
		public string? Result { get; set; }
	}

	public static class PhoneCallCalls {
		public const string CodeByWindowsUser="dialed_by_windows_user";
		public const string CodeByLocalToken="dialed_with_local_token";
		public const string CodeUnreachable="link_unreachable";
		///<summary>The server waits 10 seconds for DentalTek.</summary>
		public static readonly TimeSpan Timeout=TimeSpan.FromSeconds(20);

		//FALLBACK until callPhoneNumber is in the generated client: the operation written by hand, with its request and answer above.
		public static ApiOperation CallPhoneNumber { get; }=new ApiOperation("callPhoneNumber","POST","/programs/{ProgramNum}/PhoneCall","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,
			permission:"",typeRequest:typeof(PhoneCallRequest),typeResponse:typeof(PhoneCallAnswer),personal:new[] { "PhoneNumber" },isNeverRepeated:true);

		///<summary>One click, one key. Asks once, whatever comes of it. Not on the window's thread. text: why nothing was sent, for the user, else "". Throws nothing of the API's; the log has no number.</summary>
		public static PhoneCallOutcome Call(long programNum,string phoneNumber,string idempotencyKey,out string text) {
			text="";
			try {
				string? result=SetupListCalls.Send<PhoneCallAnswer>(new ApiCall(CallPhoneNumber) { PathValues=SetupListCalls.Path("ProgramNum",programNum),IdempotencyKey=idempotencyKey,Timeout=Timeout,
					Body=new PhoneCallRequest { PhoneNumber=phoneNumber } }).Value!.Result;
				return result=="Placed" ? PhoneCallOutcome.Placed : result=="Refused" ? PhoneCallOutcome.Refused : PhoneCallOutcome.Unknown;
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code==CodeByWindowsUser) {
				return PhoneCallOutcome.ByWindowsUser;
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code==CodeByLocalToken) {
				return PhoneCallOutcome.ByLocalToken;
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-L1: a call through program link "+programNum+": "+ex.ToLogLine());
				if(ex.Code!=CodeUnreachable && (ex.IsMaybeDone || (ex.Status>=200 && ex.Status<300))) {//the last: an answer that can't be read
					return PhoneCallOutcome.Unknown;
				}
				text=SetupListRefusal.GetText(ex);
				return PhoneCallOutcome.NotSent;
			}
		}
	}
}
