// BUGS-ACCESS (docs/port-notes/BUGS-ACCESS.md): what the log-on window and the main window decide when a user signs in, outside of the windows so
// that it is tested without them: a badge, and the password a user must change at log-on.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public enum BadgeLogOnStatus {
		///<summary>One user has the badge and may sign in with it, once the domain says that their Windows account is active (CheckBadgeAsync). See Userod.</summary>
		Found,
		///<summary>No shown user has the badge.</summary>
		NotFound,
		///<summary>More than one shown user answers to the badge: nobody is signed in.</summary>
		SeveralUsers,
		///<summary>The user is locked by failed log on attempts.</summary>
		LockedOut,
		///<summary>A shown user has only the end of the number: nobody is signed in until the whole number is entered.</summary>
		NumberNotWhole,
		///<summary>Where a badge only picks the name (SecurityBadgesRequirePassword): the user has no password yet. Not said of a user who signs in with Windows, nor while eClinicalWorks keeps the passwords.</summary>
		NoPassword,
		///<summary>Once people sign in with Windows accounts only (DomainLogin.IsWindowsAccountsOnly): the user is linked to none of the practice's domain (owner, 2026-12-27).</summary>
		NoWindowsAccount,
		///<summary>The user's Windows account is switched off, expired, locked or gone, and the badge with it.</summary>
		WindowsAccountNotActive,
		///<summary>The domain did not say whether the account is active: a badge is never let through unasked.</summary>
		NoAnswer,
	}

	///<summary>What the log-on window gets back for a badge.</summary>
	public sealed class BadgeLogOnResult {
		public BadgeLogOnStatus Status;
		///<summary>Set when Status is Found.</summary>
		public Userod? Userod;
		///<summary>With Found: the user is linked to a Windows account of the practice's domain, and signs in only when the domain says that it is active.</summary>
		public bool IsDomainAsked;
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
		///<summary>How long a swiped badge waits for the domain. Somebody stands at the computer: after this they are told to sign in another way, however long Windows itself would go on trying.</summary>
		public static readonly TimeSpan TimeForDirectory=TimeSpan.FromSeconds(10);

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
			return DomainLogin.IsSwitchedOn() && DomainLogin.IsLinked(userod.DomainUser);
		}

		///<summary>What somebody is told whose badge signs them in nowhere, because no password is stored for them; the same when the OpenPMS API refuses their session (badge_needs_password).</summary>
		public static string GetTextBadgeNeedsPassword() {
			Meth.NoCheckMiddleTierRole();
			return Lans.g("Userods","This user has no password yet and cannot log on with a badge. Ask your security admin for a password.");
		}

		///<summary>The user a swiped badge signs in (SIGNIN-1; docs/specs/api-reads.md, 8.4): what CheckBadge says, and then, at every swipe, what the domain says of the Windows account they are linked to: only
		///an active one signs in. Who is linked to none is not asked about, and signs in as before until people sign in with Windows accounts only. Runs in the background as a whole, so that no window waits. timeForDirectory: TimeForDirectory but in tests.</summary>
		public static async Task<BadgeLogOnResult> CheckBadgeAsync(string badgeNumber,TimeSpan? timeForDirectory=null) {
			Meth.NoCheckMiddleTierRole();
			BadgeLogOnResult badgeLogOnResult=await System.Threading.Tasks.Task.Run(() => CheckBadge(badgeNumber)).ConfigureAwait(false);
			if(badgeLogOnResult.Status!=BadgeLogOnStatus.Found || !badgeLogOnResult.IsDomainAsked) {
				return badgeLogOnResult;
			}
			string accountName=DomainLogin.GetAccountName(badgeLogOnResult.Userod!.DomainUser);
			Task<DirectoryAccountState> taskState=System.Threading.Tasks.Task.Run(() => WindowsAccountCheck.GetState(DomainLogin.GetDirectory(),SignInSource.Get().GetDomainSettings().LdapPath,accountName));//never fails
			bool isAnswered=await System.Threading.Tasks.Task.WhenAny(taskState,System.Threading.Tasks.Task.Delay(timeForDirectory??TimeForDirectory)).ConfigureAwait(false)==taskState;
			switch(isAnswered ? await taskState.ConfigureAwait(false) : DirectoryAccountState.NoAnswer) {
				case DirectoryAccountState.Active:
					return badgeLogOnResult;
				case DirectoryAccountState.Off:
				case DirectoryAccountState.Missing:
					return new BadgeLogOnResult { Status=BadgeLogOnStatus.WindowsAccountNotActive,
						Message=Lans.g("FormLogOn","The Windows account of this badge's user is switched off, has expired or no longer exists, so the badge doesn't work. "
							+"Whoever looks after the practice's Windows accounts can help.") };
				case DirectoryAccountState.LockedOut:
					return new BadgeLogOnResult { Status=BadgeLogOnStatus.WindowsAccountNotActive,
						Message=Lans.g("FormLogOn","The Windows account of this badge's user is locked in Windows, so the badge doesn't work. "
							+"Wait until Windows unlocks it, or ask whoever looks after the practice's Windows accounts.") };
				default:
					return new BadgeLogOnResult { Status=BadgeLogOnStatus.NoAnswer,
						Message=DomainLogin.IsWindowsAccountsOnly
							? Lans.g("FormLogOn","The Windows domain can't be reached, so no badge can be checked now. Try your Windows account and its password.")
							: Lans.g("FormLogOn","The Windows domain can't be reached, so no badge can be checked now. Log on with your user name and password.") };
			}
		}

		///<summary>What somebody is told whose badge needs a Windows account that signs in; the same when the OpenPMS API refuses their session for it.</summary>
		public static string GetTextBadgeNeedsWindowsAccount() {
			Meth.NoCheckMiddleTierRole();
			return Lans.g("Userods","A badge works only for a user who is linked to a Windows account, while logging on with Windows accounts is turned on. Ask your security admin to check both.");
		}

		///<summary>What the database says of a badge: its user, who is shown and not locked, and is the only one with that number (GetBadgeCompared). One who is
		///linked to no Windows account of the practice's domain needs a password, or eClinicalWorks (tight or full mode) that keeps the passwords, and has no badge any more once people sign in with Windows
		///accounts only. isNameOnly: the badge only picks the name, and a password is typed (SecurityBadgesRequirePassword): nobody is signed in by it, and the domain is not asked. badgeNumber: the digits as the
		///reader sent.</summary>
		public static BadgeLogOnResult CheckBadge(string badgeNumber,bool isNameOnly=false) {
			Meth.NoCheckMiddleTierRole();
			ISignInSource signInSource=SignInSource.Get();
			SignInBadge signInBadge;
			try {
				signInBadge=signInSource.FindBadge(badgeNumber);
			}
			catch(Api.ApiException ex) {
				return new BadgeLogOnResult { Status=BadgeLogOnStatus.NoAnswer,Message=Api.SignInFromApi.GetText(ex) };
			}
			if(signInBadge.Userod==null) {
				if(signInBadge.Outcome==SignInBadgeOutcome.EndOnly) {
					return new BadgeLogOnResult { Status=BadgeLogOnStatus.NumberNotWhole,
						Message=DomainLogin.IsWindowsAccountsOnly
							? Lans.g("FormLogOn","The whole number of this badge has not been entered yet. Sign in with your Windows password, and ask your security admin to enter it: "
								+"in Edit User, click in the Badge ID box and swipe the card.")
							: Lans.g("FormLogOn","The whole number of this badge has not been entered yet. Log on with your password, and ask your security admin to enter it: "
								+"in Edit User, click in the Badge ID box and swipe the card.") };
				}
				if(signInBadge.Outcome==SignInBadgeOutcome.Several) {
					return new BadgeLogOnResult { Status=BadgeLogOnStatus.SeveralUsers,
						Message=DomainLogin.IsWindowsAccountsOnly
							? Lans.g("FormLogOn","More than one user has this badge number. Sign in with your Windows password, and ask your security admin to give each user their own.")
							: Lans.g("FormLogOn","More than one user has this badge number. Log on with a password, and ask your security admin to give each user their own.") };
				}
				return new BadgeLogOnResult { Status=BadgeLogOnStatus.NotFound };
			}
			Userod userod=signInBadge.Userod;
			if(signInSource.IsLockedOut(userod)) {
				return new BadgeLogOnResult { Status=BadgeLogOnStatus.LockedOut,
					Message=Lans.g("Userods","Account has been locked due to failed log in attempts."
						+"\r\nCall your security admin to unlock your account or wait at least 5 minutes.") };
			}
			if(!isNameOnly && DomainLogin.IsEnabled() && DomainLogin.IsOfPracticeDomain(userod.DomainUser)) {
				return new BadgeLogOnResult { Status=BadgeLogOnStatus.Found,Userod=userod,IsDomainAsked=true };
			}
			if(!isNameOnly && DomainLogin.IsWindowsAccountsOnly) {
				return new BadgeLogOnResult { Status=BadgeLogOnStatus.NoWindowsAccount,
					Message=GetTextBadgeNeedsWindowsAccount() };
			}
			if(Authentication.IsNoPassword(userod.Password) && !HasWindowsSignIn(userod) && !Programs.UsingEcwTightOrFullMode()) {
				return new BadgeLogOnResult { Status=BadgeLogOnStatus.NoPassword,Message=GetTextBadgeNeedsPassword() };
			}
			return new BadgeLogOnResult { Status=BadgeLogOnStatus.Found,Userod=userod };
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
