// CRM-1: the inbox's actions that take a note (docs/specs/crm.md, 11.2): Handled (a note, required; the items the person saw with the server's time
// they were shown, SeenAt), Not a fit (a lost reason and an optional note) and Put in inbox (a note, required). The window makes the call, off the
// UI thread, so a refusal (changed_since_read) is shown while the note is still there.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using WpfControls.UI;

namespace OpenPmsDental {
	public enum CrmInboxActionKind {
		Handled,
		NotAFit,
		PutInInbox,
	}

	public partial class FrmCrmInboxAction:FrmODBase {
		private readonly CrmUi _crmUi;
		private readonly CrmInboxActionKind _crmInboxActionKind;
		private readonly long _contactNum;
		private readonly string _contactName;
		private readonly List<long> _listInboxItemNums;
		private readonly DateTimeOffset _dateTimeSeen;

		///<summary>listInboxItemNums and dateTimeSeen (the server's ServerDateTime of the list that showed them) for Handled only.</summary>
		public FrmCrmInboxAction(CrmUi crmUi,CrmInboxActionKind crmInboxActionKind,long contactNum,string contactName,List<long>? listInboxItemNums=null,
			DateTimeOffset dateTimeSeen=default)
		{
			_crmUi=crmUi;
			_crmInboxActionKind=crmInboxActionKind;
			_contactNum=contactNum;
			_contactName=contactName;
			_listInboxItemNums=listInboxItemNums??new List<long>();
			_dateTimeSeen=dateTimeSeen;
			InitializeComponent();
			Load+=FrmCrmInboxAction_Load;
			PreviewKeyDown+=FrmCrmInboxAction_PreviewKeyDown;
		}

		private void FrmCrmInboxAction_Load(object? sender,EventArgs e) {
			Lang.F(this);
			labelHint.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			bool isNotAFit=_crmInboxActionKind==CrmInboxActionKind.NotAFit;
			labelLostReason.Visible=isNotAFit;
			comboLostReason.Visible=isNotAFit;
			if(!isNotAFit) {
				//No reason row: the note takes its place and its height, so no empty row is left above it.
				labelNote.Margin=new System.Windows.Thickness(8,35,0,0);
				textNote.Margin=new System.Windows.Thickness(114,35,0,0);
				textNote.Height=167;
			}
			foreach(string lostReason in CommFormat.LostReasons) {
				comboLostReason.Items.Add(CommFormat.LostReasonText(lostReason),lostReason);
			}
			switch(_crmInboxActionKind) {
				case CrmInboxActionKind.Handled:
					Text="Handled";
					labelContact.Text="Mark "+_contactName+"'s inbox items handled. Say what was done.";
					labelHint.Text="The note is required and is kept on the contact.";
					break;
				case CrmInboxActionKind.NotAFit:
					Text="Not a Fit";
					labelContact.Text=_contactName+" is not a fit: the lead is closed as lost.";
					labelHint.Text="The note is optional.";
					break;
				case CrmInboxActionKind.PutInInbox:
					Text="Put in Inbox";
					labelContact.Text="Put "+_contactName+" in the inbox so someone picks it up.";
					labelHint.Text="The note is required and says what to do.";
					break;
			}
		}

		private void FrmCrmInboxAction_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butOK.IsAltKey(Key.O,e)) {
				butOK_Click(this,new EventArgs());
			}
			if(butCancel.IsAltKey(Key.C,e)) {
				butCancel_Click(this,new EventArgs());
			}
		}

		private async void butOK_Click(object? sender,EventArgs e) {
			string note=textNote.Text.Trim();
			if(note.Length>5000) {
				MsgBox.Show("The note is at most 5000 characters.");
				return;
			}
			if(note=="" && _crmInboxActionKind!=CrmInboxActionKind.NotAFit) {
				MsgBox.Show("Enter a note.");
				return;
			}
			string lostReason="";
			if(_crmInboxActionKind==CrmInboxActionKind.NotAFit) {
				if(comboLostReason.SelectedIndex<0) {
					MsgBox.Show("Choose why the lead is not a fit.");
					return;
				}
				lostReason=comboLostReason.GetSelected<string>();
			}
			try {
				switch(_crmInboxActionKind) {
					case CrmInboxActionKind.Handled:
						await CrmUi.RunAsync(this,() => _crmUi.Client.Handle(_contactNum,_listInboxItemNums,note,_dateTimeSeen));
						break;
					case CrmInboxActionKind.NotAFit:
						await CrmUi.RunAsync(this,() => _crmUi.Client.NotAFit(_contactNum,lostReason,note));
						break;
					case CrmInboxActionKind.PutInInbox:
						await CrmUi.RunAsync(this,() => _crmUi.Client.PutInInbox(_contactNum,note));
						break;
				}
			}
			catch(Exception ex) when(ex is ApiException || ex is ArgumentException) {
				MsgBox.Show(CrmUi.GetMessage(ex));
				return;
			}
			_crmUi.RaiseContactChanged();
			IsDialogOK=true;
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			IsDialogOK=false;
		}
	}
}
