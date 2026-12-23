// ANS-ACCESS (docs/port-notes/ANS-ACCESS.md): a central user changes a start password here, where it is kept, before anything else.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace CentralManager {
	public static class CentralPasswordReset {
		///<summary>For Security.CurUser, whose password was just checked. False when the user cancelled: the caller signs nobody in.</summary>
		public static bool Run() {
			string passwordTyped="";
			PasswordResetStatus passwordResetStatus=UserLogOn.ResetPasswordIfRequired(Security.CurUser,() => {
				using FormCentralUserPasswordEdit formCentralUserPasswordEdit=new FormCentralUserPasswordEdit(isCreate:false,Security.CurUser.UserName);
				formCentralUserPasswordEdit.IsInSecurityWindow=true;//the old one is not asked for again
				if(formCentralUserPasswordEdit.ShowDialog()!=DialogResult.OK) {
					return null;
				}
				passwordTyped=formCentralUserPasswordEdit.PasswordTyped;
				return new NewPassword { Container=formCentralUserPasswordEdit.LoginDetails,IsStrong=formCentralUserPasswordEdit.IsPassWordStrong,Typed=passwordTyped };
			},out string message,isCentralManager:true);
			if(passwordResetStatus==PasswordResetStatus.Changed) {
				Security.PasswordTyped=passwordTyped;//for the Middle Tier, before the next call
				AccessLog.PasswordChanged(Security.CurUser.UserName);
				Security.CurUser=Userods.GetUserNoCache(Security.CurUser.UserNum);
				Cache.Refresh(InvalidType.Security);
			}
			if(passwordResetStatus==PasswordResetStatus.NotSaved) {
				OpenPmsDental.MessageBox.Show(message);
			}
			return passwordResetStatus!=PasswordResetStatus.Cancelled;
		}
	}
}
