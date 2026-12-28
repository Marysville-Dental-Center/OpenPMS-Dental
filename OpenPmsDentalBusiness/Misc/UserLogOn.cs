// BUGS-ACCESS (docs/port-notes/BUGS-ACCESS.md): what the log-on window and the main window decide when a user signs in, outside of the windows so
// that it is tested without them: a badge, and the password a user must change at log-on.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public enum BadgeLogOnStatus {
		///<summary>One user has the badge and may sign in with it. See Userod.</summary>
		Found,
		///<summary>No shown user has the badge.</summary>
		NotFound,
		///<summary>More than one shown user answers to the badge: nobody is signed in.</summary>
		SeveralUsers,
		///<summary>The user is locked by failed log on attempts.</summary>
		LockedOut,
		///<summary>A shown user has only the end of the number: nobody is signed in until the whole number is entered.</summary>
		NumberNotWhole,
		///<summary>The user has no password yet: nobody is signed in until an administrator gives them one (owner, 2026-12-25). Not said of a user who signs in with Windows, nor while eClinicalWorks keeps the passwords.</summary>
		NoPassword,
	}

	///<summary>What the log-on window gets back for a badge.</summary>
	public sealed class BadgeLogOnResult {
		public BadgeLogOnStatus Status;
		///<summary>Set when Status is Found.</summary>
		public Userod? Userod;
		///<summary>Text for the user, or empty when there is nothing to say.</summary>
		public string Message="";
	}

	///<summary>A password as Change Password hands it over. Typed is what the user typed, which the Middle Tier needs until the program closes.</summary>
	public sealed class NewPassword {
		public PasswordContainer Container;
		public bool IsStrong;
		public string Typed="";
		///<summary>The window asked for the present password too, and it was right.</summary>
		public bool IsPresentPasswordChecked;
	}

	public enum PasswordResetStatus {
		///<summary>The user does not have to change their password.</summary>
		NotRequired,
		///<summary>The new password is stored and the user does not have to change it again.</summary>
		Changed,
		///<summary>The user closed the window: nothing is stored, and the user is not signed in.</summary>
		Cancelled,
		///<summary>The new password could not be stored: the old one stays, and so does the duty to change it at the next log-on.</summary>
		NotSaved,
		///<summary>A user of the Central Manager, whose password is changed there: not signed in here until then.</summary>
		ChangeInCentralManager,
		///<summary>A user without a stored password who signed in with a badge alone: nobody has shown who they are, so they choose none. Not signed in.</summary>
		SignInAnotherWay,
	}

	public static class UserLogOn {
		///<summary>Why a new password that was typed for this user name is refused, whatever else is asked of passwords; "" when it is not. The name itself is no password, compared without case and
		///without white space around either. For new ones only: never at sign-in, and never for a start password (StartPasswords), which nobody typed.</summary>
		public static string GetRefusalOfPassword(string password,string userName) {
			Meth.NoCheckMiddleTierRole();
			string passwordCompared=(password??"").Trim();
			if(passwordCompared=="" || !string.Equals(passwordCompared,(userName??"").Trim(),StringComparison.OrdinalIgnoreCase)) {
				return "";
			}
			return Lans.g("FormUserPassword","The password can't be the same as the user name. Choose another one.");
		}

		///<summary>Whether a password that must be changed at sign-in is asked for first (owner, 2026-12-25): after a badge alone nobody has shown that they know it. Not when none is stored.</summary>
		public static bool IsPresentPasswordAsked(Userod userod) {
			Meth.NoCheckMiddleTierRole();
			return Api.ApiConnection.GetAuthMethod(userod)==Api.ApiAuthMethod.Badge && !Authentication.IsNoPassword(userod.Password);
		}

		///<summary>Checks the present password of the signed-in user, before they choose a new one, as the log-on window would: a wrong one counts as a failed attempt, and after too many the user is
		///locked. "" when it is right, else the text for the user. Somebody without a stored password has none to show: only an empty box is right.</summary>
		public static string CheckPresentPassword(Userod userod,string passwordTyped,bool isAfterBadge) {
			Meth.NoCheckMiddleTierRole();
			string textWrong=Lans.g("FormUserPassword","Current password incorrect.")+(isAfterBadge ? "\r\n"+GetTextPasswordUnknown() : "");
			if(Authentication.IsNoPassword(userod.Password)) {
				return passwordTyped=="" ? "" : textWrong;
			}
			bool isEcw=Programs.UsingEcwTightOrFullMode() && userod.GetPasswordContainer().HashType==HashTypes.MD5_ECW;//Edit Provider stores the other form also then
			if(isEcw) {//as the log-on window
				passwordTyped=Authentication.HashPasswordMD5(passwordTyped,true);
			}
			try {
				if(Userods.CheckUserAndPassword(userod.UserName,passwordTyped,isEcw,hasExceptions:RemotingClient.MiddleTierRole!=MiddleTierRole.ClientMT)?.UserNum==userod.UserNum) {
					return "";
				}
			}
			catch(ODException ex) when(ex.ErrorCode==(int)ODException.ErrorCodes.CheckUserAndPasswordFailed) {
				//said below
			}
			catch(ApplicationException ex) {//locked
				return ex.Message;
			}
			return textWrong;
		}

		///<summary>What somebody does who signed in with a badge and doesn't know their password.</summary>
		public static string GetTextPasswordUnknown() {
			Meth.NoCheckMiddleTierRole();
			return Lans.g("FormUserPassword","If you don't know it, close this window without saving, which closes the program, and ask an administrator to give you a new one.");
		}

		///<summary>A badge number as it is compared: the whole number without the leading zeros the reader fills it up with. "" for no badge: a blank number, or one of
		///zeros only.</summary>
		public static string GetBadgeCompared(string? badgeNumber) {
			Meth.NoCheckMiddleTierRole();
			return (badgeNumber??"").Trim().TrimStart('0');
		}

		///<summary>Whether the user signs in with their Windows account, and so needs no password of this program: while domain login is on.</summary>
		private static bool HasWindowsSignIn(Userod userod) {
			return PrefC.GetBool(PrefName.DomainLoginEnabled) && DomainLogin.IsLinked(userod.DomainUser);
		}

		///<summary>What somebody is told whose badge signs them in nowhere, because no password is stored for them; the same when the OpenPMS API refuses their session (badge_needs_password).</summary>
		public static string GetTextBadgeNeedsPassword() {
			Meth.NoCheckMiddleTierRole();
			return Lans.g("Userods","This user has no password yet and cannot log on with a badge. Ask your security admin for a password.");
		}

		///<summary>The user a badge signs in: one who is shown and not locked, has a password, a Windows account or eClinicalWorks (tight or full mode) that keeps the passwords, and is the only one with that number (GetBadgeCompared). badgeNumber is all the digits the
		///reader sent.</summary>
		public static BadgeLogOnResult CheckBadge(string badgeNumber) {
			Meth.NoCheckMiddleTierRole();
			List<Userod> listUserods=Userods.GetUsersByBadgeId(badgeNumber);
			if(listUserods.Count==0) {
				if(Userods.HasUserWithEndOfBadgeId(badgeNumber)) {
					return new BadgeLogOnResult { Status=BadgeLogOnStatus.NumberNotWhole,
						Message=Lans.g("FormLogOn","The whole number of this badge has not been entered yet. Log on with your password, and ask your security admin to enter it: "
							+"in Edit User, click in the Badge ID box and swipe the card.") };
				}
				return new BadgeLogOnResult { Status=BadgeLogOnStatus.NotFound };
			}
			if(listUserods.Count>1) {
				return new BadgeLogOnResult { Status=BadgeLogOnStatus.SeveralUsers,
					Message=Lans.g("FormLogOn","More than one user has this badge number. Log on with a password, and ask your security admin to give each user their own.") };
			}
			if(Userods.IsLockedOut(listUserods[0],MiscData.GetNowDateTime())) {
				return new BadgeLogOnResult { Status=BadgeLogOnStatus.LockedOut,
					Message=Lans.g("Userods","Account has been locked due to failed log in attempts."
						+"\r\nCall your security admin to unlock your account or wait at least 5 minutes.") };
			}
			if(Authentication.IsNoPassword(listUserods[0].Password) && !HasWindowsSignIn(listUserods[0]) && !Programs.UsingEcwTightOrFullMode()) {
				return new BadgeLogOnResult { Status=BadgeLogOnStatus.NoPassword,Message=GetTextBadgeNeedsPassword() };
			}
			return new BadgeLogOnResult { Status=BadgeLogOnStatus.Found,Userod=listUserods[0] };
		}

		///<summary>Has the user choose a new password when an administrator asked for it, and stores it. funcAskNewPassword shows the window and returns null
		///when it was cancelled. message is set when the password could not be stored, or not here. isCentralManager: the Central Manager calls, in whose database
		///its users' passwords are kept. isAdminWithoutPassword: Userods.GetAdminWithoutPassword gave the user. They must choose a password whether or not somebody asked
		///for it, and only Changed logs them on. userod is Security.CurUser then, for the log.</summary>
		public static PasswordResetStatus ResetPasswordIfRequired(Userod userod,Func<NewPassword?> funcAskNewPassword,out string message,bool isCentralManager=false,
			bool isAdminWithoutPassword=false)
		{
			Meth.NoCheckMiddleTierRole();
			message="";
			if(!userod.IsPasswordResetRequired && !isAdminWithoutPassword) {
				return PasswordResetStatus.NotRequired;
			}
			if(userod.IsFromCentralManager && !isCentralManager) {
				message=Lans.g("FormLogOn","You must change your password first. Log on to the Central Manager to do it, and log on here once its users have been synced.");
				return PasswordResetStatus.ChangeInCentralManager;
			}
			if(!isAdminWithoutPassword && Authentication.IsNoPassword(userod.Password) && Api.ApiConnection.GetAuthMethod(userod)==Api.ApiAuthMethod.Badge) {
				message=HasWindowsSignIn(userod)
					? Lans.g("FormLogOn","You must choose a password first, and can't after a badge alone. Log on with your Windows account, or ask an administrator to give you a password.")
					: Lans.g("FormLogOn","You must choose a password first, and can't after a badge alone. Ask an administrator to give you a password.");
				return PasswordResetStatus.SignInAnotherWay;
			}
			NewPassword? newPassword=funcAskNewPassword();
			if(newPassword==null) {
				return PasswordResetStatus.Cancelled;
			}
			Api.ApiAuthMethod apiAuthMethod=Api.ApiConnection.GetAuthMethod(userod);
			if(newPassword.IsPresentPasswordChecked) {
				Api.ApiConnection.NoteSignIn(userod,Api.ApiAuthMethod.Password);//for the new password's own session: they have just shown it
			}
			try {
				if(isAdminWithoutPassword) {
					Userods.SetPasswordOfAdminWithoutPassword(userod,newPassword.Container,newPassword.IsStrong,isCentralManager);
				}
				else {
					Userods.UpdatePassword(userod,newPassword.Container,newPassword.IsStrong,includeCEMT:isCentralManager,isResetDone:true);
				}
			}
			catch(Api.ApiException ex) {//MA-ROUTE-SECURITY: the old password stays, and the user is signed in with it, whatever the reason
				message=Api.SecurityArea.PasswordSaves.GetTextNotChanged(ex);
				return PasswordResetStatus.NotSaved;
			}
			catch(Exception ex) {//Validation and database failures alike: the row is as it was. The text goes to the user, as for every other save of a user.
				message=ex.Message;
				return PasswordResetStatus.NotSaved;
			}
			finally {
				if(newPassword.IsPresentPasswordChecked) {
					Api.ApiConnection.NoteSignIn(userod,apiAuthMethod);//the sign-in was the badge's
				}
			}
			userod.IsPasswordResetRequired=false;
			Security.PasswordTyped=newPassword.Typed;//the Middle Tier checks it at the next call
			if(isAdminWithoutPassword) {
				AccessLog.AdminWithoutPasswordLoggedOn(userod.UserName);
			}
			else {
				AccessLog.PasswordChanged(userod.UserName);
			}
			return PasswordResetStatus.Changed;
		}
	}
}
