// ANS-ACCESS (docs/port-notes/ANS-ACCESS.md): the window that shows start passwords, once, with its Copy All button.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public static class StartPasswordL {
		///<summary>Nothing for an empty list, nor once people sign in with Windows accounts only: nobody could use one.</summary>
		public static void Show(List<(string userName,string password)> listPasswords) {
			if(listPasswords.Count==0 || DomainLogin.IsWindowsAccountsOnly) {
				return;
			}
			using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(StartPasswords.GetText(listPasswords));
			msgBoxCopyPaste.Text=Lan.g("StartPasswords",listPasswords.Count==1 ? "Start Password" : "Start Passwords");
			msgBoxCopyPaste.ShowDialog();
		}

		public static void Show(string userName,string password) {
			Show(new List<(string,string)> { (userName,password) });
		}
	}
}
