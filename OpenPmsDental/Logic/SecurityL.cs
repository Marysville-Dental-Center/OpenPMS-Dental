using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SecurityArea;

namespace OpenPmsDental {
	public class SecurityL {
		///<summary>Shows the window for a password that Security.CurUser must change at sign-in. After a badge alone their present one is asked for first. Null when it is cancelled.</summary>
		public static NewPassword AskNewPassword() {
			bool isPresentPasswordAsked=UserLogOn.IsPresentPasswordAsked(Security.CurUser);
			if(isPresentPasswordAsked) {
				MessageBox.Show(Lan.g("FormUserPassword","You signed in with your badge and must choose a new password. Type your current password first.")+"\r\n"+UserLogOn.GetTextPasswordUnknown());
			}
			using FormUserPassword formUserPassword=new FormUserPassword(false,Security.CurUser.UserName,isPasswordReset:!isPresentPasswordAsked);
			formUserPassword.IsAfterBadge=isPresentPasswordAsked;
			formUserPassword.ShowDialog();
			if(formUserPassword.DialogResult!=DialogResult.OK) {
				return null;
			}
			return new NewPassword { Container=formUserPassword.PasswordContainer_,IsStrong=formUserPassword.IsPasswordStrong,Typed=formUserPassword.PasswordTyped,
				IsPresentPasswordChecked=isPresentPasswordAsked };
		}

		///<summary>Tests only: types the present password in place of its window.</summary>
		public static Func<string> FuncPresentPasswordOverride;

		///<summary>For a new password typed in the window of a provider: whether it may be saved. When it is the signed-in user's own, their present one is asked for first (owner, 2026-12-25). False: they
		///did not type it, or not the right one, which was said.</summary>
		public static bool IsPresentPasswordShown(Userod userod) {
			if(userod==null || userod.UserNum==0 || userod.UserNum!=Security.CurUser.UserNum || Authentication.IsNoPassword(Security.CurUser.Password)) {
				return true;
			}
			string passwordTyped;
			if(FuncPresentPasswordOverride!=null) {
				passwordTyped=FuncPresentPasswordOverride();
			}
			else {
				InputBox inputBox=new InputBox(new InputBoxParam { InputBoxType_=InputBoxType.TextBox,IsPassswordCharStar=true,
					LabelText=Lan.g("FormUserPassword","This is your own password. Type your current one first.") });
				inputBox.SetTitle(Lan.g("FormUserPassword","Change Password"));
				inputBox.ShowDialog();
				if(inputBox.IsDialogCancel) {
					return false;
				}
				passwordTyped=inputBox.StringResult;
			}
			string message=UserLogOn.CheckPresentPassword(Security.CurUser,passwordTyped,isAfterBadge:false);
			if(message!="") {
				MessageBox.Show(message);
				return false;
			}
			return true;
		}

		///<summary>Called to change the password for Security.CurUser.
		///Returns true if password was changed successfully.
		///Set isForcedLogOff to force the program to log the user off if they cancel out of the Change Password window.  The user signs in then and must change a weak password: also true when the
		///OpenPMS API could not store the new one, since signing in never depends on it (MA-ROUTE-SECURITY); the old one stays, and they are asked again at the next log on.</summary>
		public static bool ChangePassword(bool isForcedLogOff,bool willRefreshSecurityCache=true) {
			//no security blocking because everyone is allowed to change their own password.
			if(Security.CurUser.IsFromCentralManager) {
				MsgBox.Show("FormOpenDental","Use the CEMT tool to change your password.");
				return false;
			}
			using FormUserPassword formUserPassword=new FormUserPassword(isCreate:false,Security.CurUser.UserName);
			formUserPassword.ShowDialog();
			if(formUserPassword.DialogResult==DialogResult.Cancel) {
				if(isForcedLogOff) {
					FormOpenDental formOpenDental=Application.OpenForms.OfType<FormOpenDental>().ToList()[0];//There always should be exactly 1.
					formOpenDental.LogOffNow(true);
				}
				return false;
			}
			bool isPasswordStrong=formUserPassword.IsPasswordStrong;
			try {
				Userods.UpdatePassword(Security.CurUser,formUserPassword.PasswordContainer_,isPasswordStrong);
			}
			catch(ApiException ex) {
				if(isForcedLogOff && !PasswordSaves.IsAboutPassword(ex)) {
					MessageBox.Show(PasswordSaves.GetTextNotChanged(ex));
					return true;
				}
				SecurityAreaL.ShowRefusal(ex);
				return false;
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
				return false;
			}
			AccessLog.PasswordChanged(Security.CurUser.UserName);
			Security.CurUser.PasswordIsStrong=formUserPassword.IsPasswordStrong;
			Security.CurUser.SetPassword(formUserPassword.PasswordContainer_);
			Security.PasswordTyped=formUserPassword.PasswordTyped;
			if(willRefreshSecurityCache) {
				DataValid.SetInvalid(InvalidType.Security);
			}
			return true;
		}

	}
}
