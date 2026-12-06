// CRM-1: Merge... (docs/specs/crm.md, 11.2): finds another contact with the Contacts tab's search (listCommContacts, Q: a name or at least three
// digits) and returns it; the contact window asks for confirmation and merges it into its own (mergeCommContacts, with its own ETag).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmCrmContactPick:FrmODBase {
		private readonly CrmUi _crmUi;
		private readonly CommContact _commContactInto;

		///<summary>The contact chosen to merge, after Merge.</summary>
		public CommContact? ContactPicked { get; private set; }

		public FrmCrmContactPick(CrmUi crmUi,CommContact commContactInto) {
			_crmUi=crmUi;
			_commContactInto=commContactInto;
			InitializeComponent();
			Load+=FrmCrmContactPick_Load;
			PreviewKeyDown+=FrmCrmContactPick_PreviewKeyDown;
			gridContacts.CellDoubleClick+=(sender,e) => butMerge_Click(this,new EventArgs());
		}

		private void FrmCrmContactPick_Load(object? sender,EventArgs e) {
			Lang.F(this);
			labelIntro.Text="Find the contact to merge into "+CommFormat.ContactName(_commContactInto)+". Its calls, texts, notes and inbox items move "
				+"here and its number is kept as another number of this contact.";
			FillGrid(new List<CommContact>());
		}

		///<summary>The contacts found (also called by the gallery with fictional ones); the contact merged into is left out.</summary>
		public void FillGrid(List<CommContact> listContacts) {
			gridContacts.BeginUpdate();
			gridContacts.Columns.Clear();
			gridContacts.Columns.Add(new GridColumn("Name",150));
			gridContacts.Columns.Add(new GridColumn("Phone",110) { IsPhoneNumber=true });//CRM-3c (docs/specs/click-to-call.md, section 7.3): Call <number> in the row's menu when the softphone is on
			gridContacts.Columns.Add(new GridColumn("Status",160));
			gridContacts.Columns.Add(new GridColumn("Last heard from",130));
			gridContacts.ListGridRows.Clear();
			foreach(CommContact commContact in listContacts.Where(x => x.ContactNum!=_commContactInto.ContactNum && !x.IsNoCallerId)) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(CommFormat.ContactName(commContact));
				gridRow.Cells.Add(CommFormat.FormatPhone(commContact.Phone));
				gridRow.Cells.Add(CommFormat.StageText(commContact.Stage));
				gridRow.Cells.Add(CommFormat.DateTimeText(commContact.DateTimeLastInbound,_crmUi.Session.TimeZone));
				gridRow.Tag=commContact;
				gridContacts.ListGridRows.Add(gridRow);
			}
			gridContacts.EndUpdate();
		}

		///<summary>Puts a search in the box (the gallery).</summary>
		public void SetSearch(string text) {
			textSearch.Text=text;
		}

		private void FrmCrmContactPick_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSearch.IsAltKey(Key.S,e)) {
				butSearch_Click(this,new EventArgs());
			}
			if(butMerge.IsAltKey(Key.M,e)) {
				butMerge_Click(this,new EventArgs());
			}
			if(butCancel.IsAltKey(Key.C,e)) {
				butCancel_Click(this,new EventArgs());
			}
		}

		private async void butSearch_Click(object? sender,EventArgs e) {
			string q=textSearch.Text.Trim();
			if(q=="") {
				MsgBox.Show("Enter a name, or at least three digits of a number.");
				return;
			}
			try {
				CommContactList commContactList=await CrmUi.RunAsync(this,() => _crmUi.Client.ListContacts(new CommContactQuery { Q=q,Sort="Name" }));
				FillGrid(commContactList.Items);
			}
			catch(ApiException ex) {
				MsgBox.Show(CrmUi.GetMessage(ex));
			}
		}

		private void butMerge_Click(object? sender,EventArgs e) {
			if(gridContacts.GetSelectedIndex()<0) {
				MsgBox.Show("Choose the contact to merge into this one.");
				return;
			}
			ContactPicked=gridContacts.SelectedTag<CommContact>();
			IsDialogOK=true;
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			IsDialogOK=false;
		}
	}
}
