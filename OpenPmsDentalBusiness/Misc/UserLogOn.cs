// BUGS-ACCESS (docs/port-notes/BUGS-ACCESS.md): what the log-on window and the main window decide when a user signs in, outside of the windows so
// that it is tested without them: a badge, and the password a user must change at log-on.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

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
	}

	public static class UserLogOn {
		///<summary>Whether the window for a password that must be changed at sign-in asks for the present one first (FormUserPassword, NewPassword.IsPresentPasswordChecked). Never today, as always.
		///After a badge nobody has shown that they know it, and the OpenPMS API then takes no new one (sign_in_again), so they are asked again at the next log on. If it is to be asked for after a
		///badge, this is the one place to say so.</summary>
		public static bool IsPresentPasswordAsked(Userod userod) {
			Meth.NoCheckMiddleTierRole();
			return false;
		}

		///<summary>A badge number as it is compared: the whole number without the leading zeros the reader fills it up with. "" for no badge: a blank number, or one of
		///zeros only.</summary>
		public static string GetBadgeCompared(string? badgeNumber) {
			Meth.NoCheckMiddleTierRole();
			return (badgeNumber??"").Trim().TrimStart('0');
		}

		///<summary>The user a badge signs in: one who is shown and not locked, and the only one with that number (GetBadgeCompared). badgeNumber is all the digits the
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
			if(userod.UserNumCEMT!=0 && !isCentralManager) {
				message=Lans.g("FormLogOn","You must change your password first. Log on to the Central Manager to do it, and log on here once its users have been synced.");
				return PasswordResetStatus.ChangeInCentralManager;
			}
			NewPassword? newPassword=funcAskNewPassword();
			if(newPassword==null) {
				return PasswordResetStatus.Cancelled;
			}
			if(newPassword.IsPresentPasswordChecked) {
				Api.ApiConnection.NoteSignIn(userod,Api.ApiAuthMethod.Password);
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
