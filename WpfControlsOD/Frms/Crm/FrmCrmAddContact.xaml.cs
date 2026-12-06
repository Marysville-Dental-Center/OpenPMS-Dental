// CRM-1: Add contact (docs/specs/crm.md, 11.2), CRM-1b's Add a number (12.2, the website's words): a number and a name; createCommContact returns the number's contact when it already has one, which
// then opens. The call runs off the UI thread.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Comm;
using WpfControls.UI;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental {
	public partial class FrmCrmAddContact:FrmODBase {
		private readonly CrmUi _crmUi;

		///<summary>The contact added or found, after OK.</summary>
		public long ContactNumResult { get; private set; }

		public FrmCrmAddContact(CrmUi crmUi) {
			_crmUi=crmUi;
			InitializeComponent();
			Load+=FrmCrmAddContact_Load;
			//CRM-3c (docs/specs/click-to-call.md): the call button in the number field.
			ClickToCallWpf.AddToField(textPhone,CallKind.Contact,null,crmUi.ClickToCallDialer);
			PreviewKeyDown+=FrmCrmAddContact_PreviewKeyDown;
		}

		private void FrmCrmAddContact_Load(object? sender,EventArgs e) {
			Lang.F(this);
			labelHint.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
		}

		private void FrmCrmAddContact_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butOK.IsAltKey(Key.A,e)) {
				butOK_Click(this,new EventArgs());
			}
			if(butCancel.IsAltKey(Key.C,e)) {
				butCancel_Click(this,new EventArgs());
			}
		}

		private async void butOK_Click(object? sender,EventArgs e) {
			string phone=textPhone.Text.Trim();
			if(phone=="") {
				MsgBox.Show("Enter the phone number.");
				return;
			}
			string fName=textFName.Text;
			string lName=textLName.Text;
			try {
				OpenPmsDentalBusiness.Api.CommContact commContact=await CrmUi.RunAsync(this,() => _crmUi.Client.CreateContact(phone,fName,lName));
				ContactNumResult=commContact.ContactNum;
				IsDialogOK=true;
			}
			catch(Exception ex) when(ex is OpenPmsDentalBusiness.Api.ApiException || ex is ArgumentException) {
				MsgBox.Show(CrmUi.GetMessage(ex));
			}
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			IsDialogOK=false;
		}
	}
}
