// SIGNIN-1 (docs/specs/windows-accounts-window.md): Security > Windows Accounts: every user with the Windows account they are linked to, whether it is active, when it was last used, and what somebody
// should look at. The rules, the texts and the saving are WindowsAccountList's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SecurityArea;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public partial class FormWindowsAccounts:FormODBase {
		private List<Userod> _listUserods=new List<Userod>();
		private List<WindowsAccountRow> _listRows=new List<WindowsAccountRow>();
		///<summary>Null until the domain has answered, or not.</summary>
		private WindowsAccountFacts? _windowsAccountFacts;
		private ScreenLoader<WindowsAccountFacts>? _screenLoader;

		public FormWindowsAccounts() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			FormClosed+=(sender,e) => _screenLoader?.Dispose();
		}

		///<summary>Opens the window for the menu of Security, whose permission is needed. Without domain login it says where that is turned on.</summary>
		public static void ShowFor(Form formParent) {
			if(!Security.IsAuthorized(EnumPermType.SecurityAdmin)) {
				return;
			}
			if(!DomainLogin.IsEnabled()) {
				MsgBox.Show(Lans.g("FormWindowsAccounts","Turn on domain login in Global Security Settings first, with the path of the practice's domain."));
				return;
			}
			using FormWindowsAccounts formWindowsAccounts=new FormWindowsAccounts();
			formWindowsAccounts.ShowDialog(formParent);
		}

		private void FormWindowsAccounts_Load(object? sender,EventArgs e) {
			_screenLoader=new ScreenLoader<WindowsAccountFacts>(SynchronizationContext.Current!);
			ReadList();
		}

		#region The list
		///<summary>Shows the users at once, and the rest when the domain has answered.</summary>
		private void ReadList() {
			if(!SecurityAreaL.TrySave(() => _listUserods=WindowsAccountList.GetUserods())) {
				return;//the OpenPMS API is away, which was said; what was shown stays
			}
			ShowRead(null);
			string ldapPath=PrefC.GetString(PrefName.DomainLoginPath);
			List<Userod> listUserods=_listUserods;
			_screenLoader?.Start(x => Task.Run(() => WindowsAccountList.ReadFacts(DomainLogin.GetDirectory(),ldapPath,listUserods),x),ShowRead,ex => {
				ApiLog.Write("SIGNIN-1: Windows Accounts could not be read: "+ex.GetType().Name);//a database message can quote values
				ShowRead(new WindowsAccountFacts { Problem=Lan.g(this,"The database could not be read.") });
			});
		}

		///<summary>windowsAccountFacts: null while the domain is being asked.</summary>
		private void ShowRead(WindowsAccountFacts? windowsAccountFacts) {
			_windowsAccountFacts=windowsAccountFacts;
			_listRows=WindowsAccountList.Build(_listUserods,windowsAccountFacts,DomainGuid.Get(),GetNameOfPerson,UserRules.IsAdmin);
			labelSummary.Text=WindowsAccountList.GetSummary(_listRows,windowsAccountFacts);
			FillGrid();
		}

		///<summary>First name first, as a domain usually has it.</summary>
		private static string GetNameOfPerson(Userod userod) {
			if(userod.EmployeeNum!=0) {
				return Employees.GetNameFL(userod.EmployeeNum);
			}
			Provider? provider=userod.ProvNum==0 ? null : Providers.GetProv(userod.ProvNum);
			return provider==null ? "" : (provider.FName+" "+provider.LName).Trim();
		}

		private void FillGrid() {
			List<long> listUserNumsSelected=GetSelected().ConvertAll(x => x.Userod.UserNum);
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			void addColumn(string text,int width,HorizontalAlignment horizontalAlignment=HorizontalAlignment.Left,GridSortingStrategy gridSortingStrategy=GridSortingStrategy.StringCompare) {
				gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,text),width,horizontalAlignment,gridSortingStrategy));
			}
			addColumn("User",120);
			addColumn("Name",150);
			addColumn("Admin",50,HorizontalAlignment.Center);
			addColumn("Windows Account",130);
			addColumn("In Windows",90);
			addColumn("Last Signed In with It",140,gridSortingStrategy:GridSortingStrategy.DateParse);
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"To Look At"),300) { IsWidthDynamic=true });
			gridMain.ListGridRows.Clear();
			foreach(WindowsAccountRow windowsAccountRow in _listRows) {
				if(checkOnlyToLook.Checked && !windowsAccountRow.IsMarked && windowsAccountRow.IsLinked) {
					continue;
				}
				GridRow row=new GridRow();
				row.Cells.Add(windowsAccountRow.Userod.UserName);
				row.Cells.Add(windowsAccountRow.Name);
				row.Cells.Add(windowsAccountRow.IsAdmin ? "X" : "");
				row.Cells.Add(windowsAccountRow.GetAccountText());
				row.Cells.Add(windowsAccountRow.GetStateText());
				row.Cells.Add(_windowsAccountFacts==null ? "" : windowsAccountRow.GetLastUsedText());
				row.Cells.Add(_windowsAccountFacts==null && !windowsAccountRow.IsLinked ? "" : windowsAccountRow.GetLookText());
				if(windowsAccountRow.IsMarked) {
					row.Cells[6].ColorBackG=UiTheme.WarningSubtle;
				}
				row.Tag=windowsAccountRow;
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
			for(int i=0;i<gridMain.ListGridRows.Count;i++) {
				if(listUserNumsSelected.Contains(((WindowsAccountRow)gridMain.ListGridRows[i].Tag).Userod.UserNum)) {
					gridMain.SetSelected(i,true);
				}
			}
			EnableButtons();
		}

		private List<WindowsAccountRow> GetSelected() {
			return gridMain.SelectedTags<WindowsAccountRow>();
		}

		private void EnableButtons() {
			List<WindowsAccountRow> listSelected=GetSelected();
			butLinkSame.Enabled=listSelected.Exists(x => x.Proposal!=null);
			butChoose.Enabled=listSelected.Count==1;
			butRemove.Enabled=listSelected.Count==1 && listSelected[0].IsLinked;
		}

		private void gridMain_SelectionCommitted(object? sender,EventArgs e) {
			EnableButtons();
		}

		private void checkOnlyToLook_Click(object? sender,EventArgs e) {
			FillGrid();
		}
		#endregion The list

		#region The buttons
		private void butLinkSame_Click(object? sender,EventArgs e) {
			List<WindowsAccountRow> listRows=GetSelected().FindAll(x => x.Proposal!=null);
			if(listRows.Count==0) {
				return;
			}
			string text=Lan.g(this,"Link these users to these Windows accounts?")+"\r\n\r\n"
				+string.Join("\r\n",listRows.Select(x => x.Userod.UserName+": "+x.Proposal!.AccountName+(x.Proposal.DisplayName=="" ? "" : " ("+x.Proposal.DisplayName+")")));
			if(!MsgBox.Show(MsgBoxButtons.YesNo,text)) {
				return;
			}
			SaveLinks(listRows.ConvertAll(x => (x,x.Proposal!.AccountName)));
		}

		private void butChoose_Click(object? sender,EventArgs e) {
			ChooseAccount();
		}

		private void gridMain_CellDoubleClick(object? sender,ODGridClickEventArgs e) {
			ChooseAccount();
		}

		private void ChooseAccount() {
			List<WindowsAccountRow> listSelected=GetSelected();
			if(listSelected.Count!=1) {
				return;
			}
			WindowsAccountRow windowsAccountRow=listSelected[0];
			using FormDomainUserPick formDomainUserPick=new FormDomainUserPick();
			if(formDomainUserPick.ShowDialog()!=DialogResult.OK || formDomainUserPick.SelectedDomainName==null) {
				return;
			}
			string accountName=formDomainUserPick.SelectedDomainName;
			if(accountName=="") {//None
				RemoveLink(windowsAccountRow);
				return;
			}
			List<string> listUserNames=WindowsAccountList.GetUserNamesOf(_listRows,windowsAccountRow,accountName);
			if(listUserNames.Count>0 && !MsgBox.Show(MsgBoxButtons.YesNo,accountName+" "+Lan.g(this,"is linked to another user too:")+" "+string.Join(", ",listUserNames)+"\r\n"
				+Lan.g(this,"Whoever uses this account can choose between these users when the program starts. Link it all the same?")))
			{
				return;
			}
			SaveLinks(new List<(WindowsAccountRow,string)> { (windowsAccountRow,accountName) });
		}

		private void butRemove_Click(object? sender,EventArgs e) {
			List<WindowsAccountRow> listSelected=GetSelected();
			if(listSelected.Count==1) {
				RemoveLink(listSelected[0]);
			}
		}

		private void RemoveLink(WindowsAccountRow windowsAccountRow) {
			if(!windowsAccountRow.IsLinked) {
				return;
			}
			string text=Lan.g(this,"Take the Windows account away from this user?")+"\r\n\r\n"+windowsAccountRow.Userod.UserName+": "+windowsAccountRow.AccountName;
			if(WindowsAccountList.IsLastAdmin(_listRows,windowsAccountRow.Userod.UserNum)) {
				if(!RiskyStepL.ConfirmLastAdmin()) {
					return;
				}
				SaveLinks(new List<(WindowsAccountRow,string)> { (windowsAccountRow,"") });
				return;
			}
			bool isPasswordStored=true;
			if(!DomainLogin.IsWindowsAccountsOnly && !SecurityAreaL.TrySave(() => isPasswordStored=UserEdit.IsPasswordStored(windowsAccountRow.Userod))) {
				return;
			}
			if(!windowsAccountRow.Userod.IsHidden) {
				if(DomainLogin.IsWindowsAccountsOnly) {//a password that is still stored signs nobody in
					text+="\r\n\r\n"+Lan.g(this,"Nobody can sign in as them then.");
				}
				else if(!isPasswordStored) {
					text+="\r\n\r\n"+Lan.g(this,"This user has no password either. Nobody can sign in as them then.");
				}
			}
			if(!MsgBox.Show(MsgBoxButtons.YesNo,text)) {
				return;
			}
			SaveLinks(new List<(WindowsAccountRow,string)> { (windowsAccountRow,"") });
		}

		///<summary>Saves one after the other and stops at the first that was refused, which was shown. Then the list is read again.</summary>
		private void SaveLinks(List<(WindowsAccountRow row,string accountName)> listLinks) {
			bool isSaved=false;
			Cursor=Cursors.WaitCursor;
			try {
				foreach((WindowsAccountRow row,string accountName) in listLinks) {
					Userod? userod=null;
					if(!SecurityAreaL.TrySave(() => userod=WindowsAccountList.Save(this,row.Userod,accountName))) {
						break;
					}
					isSaved=true;
					if(userod!.UserNum==Security.CurUser.UserNum) {
						Security.CurUser.DomainUser=userod.DomainUser;
					}
				}
			}
			finally {
				Cursor=Cursors.Default;
			}
			if(isSaved) {
				SecurityAreaL.SetInvalid(InvalidType.Security);
			}
			else {
				DataValid.SetInvalidNoSignal(InvalidType.Security);//somebody else's change, or an answer that was lost
			}
			ReadList();
		}

		private void butRefresh_Click(object? sender,EventArgs e) {
			ReadList();
		}

		private void butClose_Click(object? sender,EventArgs e) {
			Close();
		}
		#endregion The buttons
	}
}
