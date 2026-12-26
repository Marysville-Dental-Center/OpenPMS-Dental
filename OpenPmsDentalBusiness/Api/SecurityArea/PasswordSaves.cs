// MA-ROUTE-SECURITY (docs/specs/api-security-practice.md, 4.1 and 4.2): a user's own new password, and the stored form of an unchanged one renewed at sign-in, through the OpenPMS API's
// setUserodPasswordHash. Only the salted hash is ever sent, never a password; neither is in a log, an exception's text, or kept to be sent again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.SecurityArea {
	public static class PasswordSaves {
		private const string REASON_OWN="Own";
		private const string REASON_UPGRADE="Upgrade";
		private static readonly object _lock=new object();
		///<summary>The present password of the user who typed it last, in the form new passwords are stored in; until they are signed in (SendRenewal).</summary>
		private static (long userNum,PasswordContainer passwordContainer)? _renewal;

		///<summary>Tests only: opens the session that a new password is sent in, in place of ApiConnection.OpenAgain.</summary>
		public static Func<ApiAuthMethod,ApiSession>? FuncOpenAgainOverride { get; set; }
		///<summary>Tests only: runs what is sent in the background.</summary>
		public static Action<Action>? ActionRunInBackgroundOverride { get; set; }

		#region One's own password
		///<summary>Stores the signed-in user's new password; they need not change it again. The caller has checked the present one, or signed the user in just now: that is what apiAuthMethod says,
		///and what the API asks of a session of the last ten minutes. So a new session is opened first, and the program goes on with it. Throws ApiException with the old password still stored.
		///</summary>
		public static void SetOwn(Userod userod,PasswordContainer passwordContainer,bool isPasswordStrong,ApiAuthMethod apiAuthMethod) {
			if(Security.CurUser==null || Security.CurUser.UserNum!=userod.UserNum) {
				throw new InvalidOperationException("Only the signed-in user's own password is saved here.");
			}
			JsonObject jsonObjectBody=new JsonObject { [nameof(SetUserodPasswordHashRequest.PasswordHash)]=passwordContainer.ToString(),
				[nameof(SetUserodPasswordHashRequest.IsStrong)]=isPasswordStrong,[nameof(SetUserodPasswordHashRequest.Reason)]=REASON_OWN };
			SecurityCalls.CheckUsable();//a session that the API ended before its time is not replaced here either
			try {
				SecurityCalls.Send(() => FuncOpenAgainOverride!=null ? FuncOpenAgainOverride(apiAuthMethod) : ApiConnection.OpenAgain(apiAuthMethod),MakeCall(userod.UserNum,jsonObjectBody));
			}
			catch(ApiUnavailableException ex) when(ex.MayHaveReachedApi && IsStored(userod.UserNum,passwordContainer)) {
				ApiLog.Write("MA-ROUTE-SECURITY: the answer to setUserodPasswordHash was lost; the password is stored.");
			}
			lock(_lock) {
				_renewal=null;//of the password that was just replaced
			}
		}

		///<summary>Before a save that has the signed-in user's own new password with other parts of them (Edit User): the API wants a session opened a moment ago by somebody who knows the present one,
		///which the window has just checked.</summary>
		public static void OpenSessionOfOwn() {
			SecurityCalls.CheckUsable();
			if(FuncOpenAgainOverride!=null) {
				FuncOpenAgainOverride(GetAuthMethodOfOwn());
				return;
			}
			if(SecurityCalls.FuncAnswerOverride!=null) {
				return;
			}
			ApiConnection.OpenAgain(GetAuthMethodOfOwn());
		}

		///<summary>How the signed-in user has shown who they are when they choose a new password: with the present one, which the window asked for. Somebody without a stored password has none to show:
		///for them it is how they signed in.</summary>
		public static ApiAuthMethod GetAuthMethodOfOwn() {
			return Security.CurUser!=null && Authentication.IsNoPassword(Security.CurUser.Password) ? ApiConnection.GetAuthMethod(Security.CurUser) : ApiAuthMethod.Password;
		}

		private static bool IsStored(long userNum,PasswordContainer passwordContainer) {
			try {
				return Userods.GetUserNoCache(userNum)?.Password==passwordContainer.ToString();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//a database message can quote values
				ApiLog.Write("MA-ROUTE-SECURITY: it could not be looked up whether the password is stored: "+ex.GetType().Name);
				return false;
			}
		}

		///<summary>The refusals of the password that was typed.</summary>
		private static readonly string[] _arrayCodesAboutPassword={ "password_blank","password_not_strong","password_is_user_name" };

		///<summary>Whether a refusal is about the password that was typed, so that another one can be tried at once. Every other failure must not keep the user from signing in.</summary>
		public static bool IsAboutPassword(ApiException apiException) {
			return apiException.Status==422 && Array.IndexOf(_arrayCodesAboutPassword,apiException.Code)>=0;
		}

		///<summary>What a user reads when the password they had to change at sign-in was not stored: they are signed in with the old one.</summary>
		public static string GetTextNotChanged(ApiException apiException) {
			if(apiException.Status==0) {
				return Lans.g("FormLogOn","Your password must be changed, but the OpenPMS API is not answering. You will be asked again at your next log on.");
			}
			return Lans.g("FormLogOn","Your password was not changed:")+" "+(apiException.UserDetail!="" ? apiException.UserDetail : apiException.Message)+"\r\n"
				+Lans.g("FormLogOn","You will be asked again at your next log on.");
		}
		#endregion One's own password

		#region An older stored form renewed
		///<summary>After a password was checked and is right: its hash in the form of new ones. It is sent once its user is signed in, for only they may (a signature asks for a password too).
		///</summary>
		public static void KeepRenewal(long userNum,PasswordContainer passwordContainer) {
			lock(_lock) {
				_renewal=(userNum,passwordContainer);
			}
		}

		///<summary>At each sign-in, and at nothing else: sends what KeepRenewal has of this user, in the background. Never throws, never waits, and says nothing to the user; when it
		///fails, the old form stays, which works, and the next sign-in tries again.</summary>
		public static void SendRenewal(long userNumSignedIn) {
			(long userNum,PasswordContainer passwordContainer)? renewal;
			lock(_lock) {
				renewal=_renewal;
				_renewal=null;
			}
			if(renewal==null || renewal.Value.userNum!=userNumSignedIn || !SecurityCalls.IsOnForPasswords()) {
				return;
			}
			long generationSignIn=ApiConnection.GetGenerationSignIn();
			void Send() {
				try {
					SecurityCalls.CheckUsable();
					ApiCall apiCall=MakeCall(renewal!.Value.userNum,new JsonObject { [nameof(SetUserodPasswordHashRequest.PasswordHash)]=renewal.Value.passwordContainer.ToString(),
						[nameof(SetUserodPasswordHashRequest.Reason)]=REASON_UPGRADE });
					apiCall.IsBackground=true;
					SecurityCalls.Send(() => ApiRows.FuncGetSessionOverride!=null ? ApiRows.FuncGetSessionOverride() : ApiConnection.GetSession(generationSignIn),apiCall);
				}
				catch(ApiException ex) {
					ApiLog.Write("MA-ROUTE-SECURITY: the stored form of a password was not renewed; the next sign-in tries again: "+ex.ToLogLine());
				}
			}
			if(ActionRunInBackgroundOverride!=null) {
				ActionRunInBackgroundOverride(Send);
				return;
			}
			BackgroundSaves.Shared.Run(Send);
		}
		#endregion An older stored form renewed

		private static ApiCall MakeCall(long userNum,JsonObject jsonObjectBody) {
			return new ApiCall(ApiOperations.SetUserodPasswordHash) { PathValues=SetupListCalls.Path("UserNum",userNum),Body=jsonObjectBody };
		}
	}
}
