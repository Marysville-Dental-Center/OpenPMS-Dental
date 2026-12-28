// SIGNIN-1 (docs/specs/windows-accounts-window.md): Security > Windows Accounts as FitGallery draws it, filled with fictional users and accounts (states winaccounts-list, winaccounts-look, winaccounts-asking,
// winaccounts-away), and the menu of Security with and without its entry (states winaccounts-securitybefore, winaccounts-securityafter: the entries are added here as FormSecurity.LayoutMenu adds them). Nothing is read from a database or a directory.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace UiRefreshTests {
	public static class WindowsAccountsGallery {
		public const string WINDOW="OpenPmsDental.FormWindowsAccounts";
		public const string WINDOW_SECURITY="OpenPmsDental.FormSecurity";
		private const string GUID="5f0c2a7e-1111-4c3b-9d2e-000000000001";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static bool IsState(string window,string state) {
			return (window==WINDOW || window==WINDOW_SECURITY) && state.StartsWith("winaccounts-",StringComparison.Ordinal);
		}

		public static void Prepare(Control root,string window,string state) {
			if(!IsState(window,state)) {
				return;
			}
			Form form=root as Form??root.FindForm()??throw new InvalidOperationException(window+" has no form.");
			if(window==WINDOW_SECURITY) {
				OpenPmsDental.UI.MenuOD menuOD=(OpenPmsDental.UI.MenuOD)form.GetType().GetField("menuMain",FLAGS)!.GetValue(form)!;
				menuOD.BeginUpdate();
				menuOD.Add(new OpenPmsDental.UI.MenuItemOD("Global Security Settings"));
				if(state=="winaccounts-securityafter") {
					menuOD.Add(new OpenPmsDental.UI.MenuItemOD("Windows Accounts"));
				}
				menuOD.EndUpdate();
				return;
			}
			WindowsAccountFacts? windowsAccountFacts=state=="winaccounts-asking" ? null : MakeFacts(state=="winaccounts-away");
			List<WindowsAccountRow> listRows=WindowsAccountList.Build(MakeUsers(),windowsAccountFacts,GUID,x => _dictNames.GetValueOrDefault(x.UserNum)??"",x => x.UserNum<=3);
			form.GetType().GetField("_windowsAccountFacts",FLAGS)!.SetValue(form,windowsAccountFacts);
			form.GetType().GetField("_listRows",FLAGS)!.SetValue(form,listRows);
			((Control)form.GetType().GetField("labelSummary",FLAGS)!.GetValue(form)!).Text=WindowsAccountList.GetSummary(listRows,windowsAccountFacts);
			((OpenPmsDental.UI.CheckBox)form.GetType().GetField("checkOnlyToLook",FLAGS)!.GetValue(form)!).Checked=state=="winaccounts-look";
			form.GetType().GetMethod("FillGrid",FLAGS)!.Invoke(form,null);
			OpenPmsDental.UI.GridOD gridOD=(OpenPmsDental.UI.GridOD)form.GetType().GetField("gridMain",FLAGS)!.GetValue(form)!;
			if(state=="winaccounts-list" || state=="winaccounts-look") {
				gridOD.SetSelected(gridOD.ListGridRows.FindIndex(x => ((WindowsAccountRow)x.Tag).Proposal!=null),true);
				form.GetType().GetMethod("EnableButtons",FLAGS)!.Invoke(form,null);
			}
		}

		private static readonly Dictionary<long,string> _dictNames=new Dictionary<long,string> { [1]="Jordan Smith",[2]="Alexandria Montgomery",[3]="Sam Sample",[4]="Pat Example",[5]="Casey Doe",
			[6]="Alex Rivera",[7]="Jamie Fictional",[8]="Robin Sample",[9]="Taylor Example" };

		private static List<Userod> MakeUsers() {
			Userod make(long userNum,string userName,string account="",bool isHidden=false,string guid=GUID) {
				return new Userod { UserNum=userNum,UserName=userName,DomainUser=account=="" ? "" : guid+"\\"+account,IsHidden=isHidden };
			}
			return new List<Userod> { make(1,"Admin","jsmith"),make(2,"AlexandriaM","amontgomery"),make(3,"Sam","ssample"),make(4,"Front1","frontdesk"),make(5,"Front2","frontdesk"),make(6,"arivera"),make(7,"Jamie"),
				make(8,"Robin","rsample"),make(9,"Taylor","texample",isHidden:true),make(10,"Billing"),make(11,"OnlineBooking"),make(12,"Hygiene1","hyg1"),make(13,"Hygiene2","hyg2"),
				make(14,"Hygiene3","hyg3",guid:"another") };
		}

		private static WindowsAccountFacts MakeFacts(bool isAway) {
			WindowsAccountFacts windowsAccountFacts=new WindowsAccountFacts();
			windowsAccountFacts.DictLastUsed[1]=new DateTime(2026,12,24,7,52,0);
			windowsAccountFacts.DictLastUsed[2]=new DateTime(2026,12,23,12,48,0);
			windowsAccountFacts.DictLastUsed[8]=new DateTime(2026,11,30,8,3,0);
			if(isAway) {
				windowsAccountFacts.Problem="The server is not operational.";
				return windowsAccountFacts;
			}
			windowsAccountFacts.ListAccounts=new (string account,string name,DirectoryAccountState state)[] { ("jsmith","Jordan Smith",DirectoryAccountState.Active),
				("amontgomery","Alexandria Montgomery",DirectoryAccountState.Active),("ssample","Sam Sample",DirectoryAccountState.Active),("frontdesk","Front Desk",DirectoryAccountState.Active),
				("arivera","Alex Rivera",DirectoryAccountState.Active),("jfictional","Jamie Fictional",DirectoryAccountState.Active),("rsample","Robin Sample",DirectoryAccountState.Off),
				("texample","Taylor Example",DirectoryAccountState.Off),("hyg1","Hygiene 1",DirectoryAccountState.LockedOut) }.Select(x => new DirectoryAccount(x.account,x.name,x.state)).ToList();
			return windowsAccountFacts;
		}
	}
}
