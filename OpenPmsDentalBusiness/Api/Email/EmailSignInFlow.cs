// OS-EMAIL (docs/specs/od-service-jobs-api.md, section 6; docs/specs/vendor-direct/google.md and microsoft-365.md): an address's Gmail or
// Microsoft 365 sign-in, held by the OpenPMS API. The API makes the authorization request (state, PKCE) and redeems the code; this program opens the
// system browser and catches the redirect with its loopback listener, then forwards state and code. Microsoft's device code is the fallback. No
// token ever reaches this computer. What an address's credential state reads like in Edit Email Address is here too.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;
using CodeBase.VendorDirect;

namespace OpenPmsDentalBusiness.Api.Email {
	///<summary>How a sign-in goes: the browser on this computer (the default), or Microsoft's device code (the Microsoft 365 program link's Sign-in
	///Method).</summary>
	public enum EmailSignInMethod {
		Browser,
		DeviceCode,
	}

	///<summary>A sign-in, run off the UI thread (ProgressWin). Throws ApiException for the API's refusals (wrong mailbox is 422 wrong_mailbox),
	///TimeoutException when the browser never redirected, OperationCanceledException when cancelled.</summary>
	public sealed class EmailSignInFlow {
		public const string StatusPending="Pending";
		public const string StatusSignedIn="SignedIn";
		public const string StatusFailed="Failed";
		public const string StatusExpired="Expired";
		private readonly EmailApiClient _emailApiClient;
		private readonly Action<string> _actionOpenBrowser;
		private readonly Action<string,string> _actionShowDeviceCode;
		private readonly TimeProvider _timeProvider;

		///<summary>actionOpenBrowser opens the authorization address in the system browser; actionShowDeviceCode shows the user code and where to enter
		///it (Microsoft's device code).</summary>
		public EmailSignInFlow(EmailApiClient emailApiClient,Action<string> actionOpenBrowser,Action<string,string> actionShowDeviceCode,TimeProvider? timeProvider=null) {
			_emailApiClient=emailApiClient;
			_actionOpenBrowser=actionOpenBrowser;
			_actionShowDeviceCode=actionShowDeviceCode;
			_timeProvider=timeProvider??TimeProvider.System;
		}

		///<summary>Tests only: how long the device code's poll waits between reads. Null: 5 seconds.</summary>
		public TimeSpan? PollIntervalOverride { get; set; }
		///<summary>Tests only: how long the browser may take. Null: LoopbackListener.DefaultTimeout.</summary>
		public TimeSpan? BrowserTimeoutOverride { get; set; }

		///<summary>The loopback host the redirect uses: 127.0.0.1, or localhost when the Microsoft client's Redirect URI is registered as
		///http://localhost (the program's default for Microsoft 365).</summary>
		public static string GetRedirectHost(OAuthType oAuthType,string microsoftRedirectUri) {
			if(oAuthType==OAuthType.Microsoft && (microsoftRedirectUri??"").Trim().StartsWith("http://localhost",StringComparison.OrdinalIgnoreCase)) {
				return "localhost";
			}
			return "127.0.0.1";
		}

		///<summary>Signs the address in. isDownloading asks for read access too. Returns the sign-in as the API answered at its end (SignedIn, or
		///Failed with Error).</summary>
		public async Task<EmailSignIn> RunAsync(long emailAddressNum,EmailSignInMethod emailSignInMethod,bool isDownloading,string redirectHost,
			CancellationToken cancellationToken)
		{
			if(emailSignInMethod==EmailSignInMethod.DeviceCode) {
				return await RunDeviceCodeAsync(emailAddressNum,isDownloading,cancellationToken).ConfigureAwait(false);
			}
			using LoopbackListener loopbackListener=new LoopbackListener(0,"/",redirectHost);
			loopbackListener.Start();
			EmailSignIn emailSignInStarted=_emailApiClient.StartSignIn(emailAddressNum,new EmailSignInRequest {
				Method=EmailSignInMethod.Browser.ToString(),
				RedirectUri=loopbackListener.RedirectUri,
				Download=isDownloading,
			});
			if(string.IsNullOrEmpty(emailSignInStarted.AuthorizeUrl) || !IsHttpsUrl(emailSignInStarted.AuthorizeUrl!)) {
				throw new ApiException(ApiOperations.StartEmailAddressSignIn.OperationId,200,"invalid_answer","",
					"The OpenPMS API did not give an address to sign in at.");
			}
			_actionOpenBrowser(emailSignInStarted.AuthorizeUrl!);
			OAuthRedirectResult oAuthRedirectResult=await loopbackListener.WaitForRedirectAsync(BrowserTimeoutOverride,cancellationToken).ConfigureAwait(false);
			string state=oAuthRedirectResult.State??"";
			string? error=oAuthRedirectResult.Error;
			if(error==null && !oAuthRedirectResult.HasCode) {
				error="no_code";
			}
			//The state is checked by the API against the address's pending sign-in (409 sign_in_not_pending): a redirect from another sign-in fails.
			return _emailApiClient.CompleteSignIn(emailAddressNum,state,error==null ? oAuthRedirectResult.Code : null,error);
		}

		private async Task<EmailSignIn> RunDeviceCodeAsync(long emailAddressNum,bool isDownloading,CancellationToken cancellationToken) {
			EmailSignIn emailSignIn=_emailApiClient.StartSignIn(emailAddressNum,new EmailSignInRequest {
				Method=EmailSignInMethod.DeviceCode.ToString(),
				Download=isDownloading,
			});
			if(string.IsNullOrEmpty(emailSignIn.UserCode) || string.IsNullOrEmpty(emailSignIn.VerificationUri) || !IsHttpsUrl(emailSignIn.VerificationUri!)) {
				throw new ApiException(ApiOperations.StartEmailAddressSignIn.OperationId,200,"invalid_answer","",
					"The OpenPMS API did not give a device code to sign in with.");
			}
			_actionShowDeviceCode(emailSignIn.UserCode!,emailSignIn.VerificationUri!);
			TimeSpan timeSpanPoll=PollIntervalOverride??TimeSpan.FromSeconds(5);
			while(emailSignIn.Status==StatusPending) {
				if(_timeProvider.GetUtcNow()>emailSignIn.ExpiresAt) {
					emailSignIn.Status=StatusExpired;
					break;
				}
				await System.Threading.Tasks.Task.Delay(timeSpanPoll,cancellationToken).ConfigureAwait(false);
				emailSignIn=_emailApiClient.GetSignIn(emailAddressNum);
			}
			return emailSignIn;
		}

		private static bool IsHttpsUrl(string url) {
			return Uri.TryCreate(url,UriKind.Absolute,out Uri? uri) && uri.Scheme==Uri.UriSchemeHttps;
		}

		///<summary>The words for a sign-in that did not end SignedIn.</summary>
		public static string GetFailureText(EmailSignIn emailSignIn) {
			if(emailSignIn.Status==StatusExpired) {
				return Lans.g("EmailSignIn","The sign-in took longer than 10 minutes and expired. Try again.");
			}
			if(emailSignIn.Error=="access_denied" || emailSignIn.Error=="cancelled") {
				return Lans.g("EmailSignIn","The sign-in was cancelled.");
			}
			return Lans.g("EmailSignIn","The sign-in did not complete.")+(string.IsNullOrEmpty(emailSignIn.Error) ? "" : " ("+emailSignIn.Error+")");
		}
	}

	///<summary>What Edit Email Address shows of an address's credential at the API (CredentialState, SignedInAs, LastReceiveError). The API never
	///returns a credential.</summary>
	public static class EmailCredentialText {
		public const string StateNone="None";
		public const string StateStored="Stored";
		public const string StateNeedsSignIn="NeedsSignIn";

		///<summary>For a password address.</summary>
		public static string GetPasswordText(EmailAddress? emailAddressApi) {
			switch(emailAddressApi?.CredentialState) {
				case StateStored:
					return Lans.g("EmailCredential","A password is stored.");
				case StateNeedsSignIn:
					return Lans.g("EmailCredential","Refused by the server.");
				default:
					return Lans.g("EmailCredential","No password is stored.");
			}
		}

		///<summary>For a Gmail or Microsoft 365 address.</summary>
		public static string GetSignInText(EmailAddress? emailAddressApi) {
			switch(emailAddressApi?.CredentialState) {
				case StateStored:
					string signedInAs=string.IsNullOrWhiteSpace(emailAddressApi.SignedInAs) ? (emailAddressApi.EmailUsername??"") : emailAddressApi.SignedInAs!;
					return Lans.g("EmailCredential","Signed in as")+" "+signedInAs;
				case StateNeedsSignIn:
					return Lans.g("EmailCredential","Needs sign-in: the stored sign-in was refused. Click Sign in.");
				default:
					return Lans.g("EmailCredential","Not signed in.");
			}
		}

		///<summary>The last download's error as the API keeps it (a code's sentence, never the server's text), or "".</summary>
		public static string GetReceiveText(EmailAddress? emailAddressApi) {
			if(emailAddressApi==null || string.IsNullOrWhiteSpace(emailAddressApi.LastReceiveError)) {
				return "";
			}
			return Lans.g("EmailCredential","Last download failed")+": "+emailAddressApi.LastReceiveError;
		}

		public static bool IsStored(EmailAddress? emailAddressApi) {
			return emailAddressApi?.CredentialState==StateStored;
		}
	}
}
