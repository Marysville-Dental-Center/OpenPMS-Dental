// Two windows as FitGallery draws them, for the guides and for approval: the log-on window as it is once everybody signs in with a Windows account (state signin-list, docs/how-to/sign-in.md), and Print Preview while
// the printer is asked (state preview-waiting, docs/port-notes/SPEED.md). The window that says why a user gets no session (state session-refused). Fictional users; nothing is read from a database, a domain or a printer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of the log-on window and of Print Preview (FitGallery, after its sample content).</summary>
	public static class SignInGallery {
		public const string WINDOW_LOGON="OpenPmsDental.FormLogOn";
		public const string WINDOW_PREVIEW="OpenPmsDental.UI.FormPrintPreview";
		public const string WINDOW_LOST="OpenPmsDental.FormConnectionLost";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static bool IsState(string window,string state) {
			return (window==WINDOW_LOGON && state=="signin-list") || (window==WINDOW_PREVIEW && state=="preview-waiting")
				|| (window==WINDOW_LOST && (state=="session-refused" || state=="session-refused-before"));
		}

		private static T Get<T>(object owner,string field) where T:class {
			return owner.GetType().GetField(field,FLAGS)?.GetValue(owner) as T??throw new InvalidOperationException("No "+field+" in "+owner.GetType().Name);
		}

		private static IEnumerable<Control> GetAll(Control control) {
			return control.Controls.Cast<Control>().SelectMany(x => GetAll(x).Prepend(x));
		}

		public static void Prepare(Control root,string window,string state) {
			if(!IsState(window,state)) {
				return;
			}
			Form form=root as Form??root.FindForm()??throw new InvalidOperationException(window+" has no form.");
			if(window==WINDOW_PREVIEW) {
				form.GetType().GetMethod("LayoutToolBar",FLAGS)!.Invoke(form,null);
				object control=Get<object>(form,"printPreviewControl2");
				control.GetType().GetProperty("IsWaiting",FLAGS)!.SetValue(control,true);
				return;
			}
			if(window==WINDOW_LOST) {//the user whom Windows signed in gets no session; before, without a way for somebody else
				OpenPmsDentalBusiness.Api.ApiUserLockedException apiUserLockedException=new OpenPmsDentalBusiness.Api.ApiUserLockedException(new DateTimeOffset(2026,3,4,10,45,0,TimeSpan.Zero));
				Get<Control>(form,"labelErrMsg").Text=state=="session-refused" ? apiUserLockedException.MessageAtStart : apiUserLockedException.Message;
				((OpenPmsDental.FormConnectionLost)form).TextOther=state=="session-refused" ? "Log On as Somebody Else" : "";
				return;
			}
			OpenPmsDental.UI.ListBox listBox=Get<OpenPmsDental.UI.ListBox>(form,"listUser");
			listBox.Items.Clear();
			foreach(string userName in new[] { "Admin","AlexandriaM","Casey","Jordan","Pat","Robin","Sam","Taylor" }) {
				listBox.Items.Add(userName);
			}
			listBox.SelectedIndex=2;
			Get<Control>(form,"textUser").Visible=false;
			Get<Control>(form,"checkShowCEMTUsers").Visible=false;
			Get<Control>(form,"checkUseDomainLogin").Visible=true;//beside the list the account can always be typed (FormLogOn.IsDomainLoginOffered)
			//The window lays itself out again as it gets wider, which gives its parts the fonts of 100% back: FitGallery has scaled them already, as Windows does.
			List<(Control control,Font font)> listFonts=GetAll(form).Select(x => (x,x.Font)).ToList();
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => true;
			try {
				form.GetType().GetMethod("ShowWindowsAccountTexts",FLAGS)!.Invoke(form,null);
			}
			finally {
				DomainLogin.FuncIsWindowsAccountsOnlyOverride=null;
			}
			listFonts.ForEach(x => x.control.Font=x.font);
			Get<Control>(form,"labelScheduleCopy").Visible=false;
			Get<Control>(form,"butScheduleCopy").Visible=false;
		}
	}
}
