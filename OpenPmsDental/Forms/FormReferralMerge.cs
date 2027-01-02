using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormReferralMerge:FormODBase {
		private Referral _referralInto;
		private Referral _referralFrom;
		private long _referralNumInto;
		private long _referralNumFrom;

		public FormReferralMerge() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void butChangeReferralInto_Click(object sender,EventArgs e) {
			FrmReferralSelect frmReferralSelect=new FrmReferralSelect();
			frmReferralSelect.IsSelectionMode=true;
			frmReferralSelect.ShowDialog();
			if(frmReferralSelect.IsDialogOK) {
				Referral referral=frmReferralSelect.ReferralSelected;
				_referralNumInto=referral.ReferralNum;
				_referralInto=referral;
				textReferralNameInto.Text=referral.LName+", "+referral.FName;
				textTitleInto.Text=referral.Title;
				checkIsPersonInto.Checked=!referral.NotPerson;
				checkIsDoctorInto.Checked=referral.IsDoctor;
				CheckUIState();
			}
		}

		private void butChangeReferralFrom_Click(object sender,EventArgs e) {
			FrmReferralSelect frmReferralSelect=new FrmReferralSelect();
			frmReferralSelect.IsSelectionMode=true;
			frmReferralSelect.ShowDialog();
			if(frmReferralSelect.IsDialogOK) {
				Referral referral=frmReferralSelect.ReferralSelected;
				_referralNumFrom=referral.ReferralNum;
				_referralFrom=referral;
				textReferralNameFrom.Text=referral.LName+", "+referral.FName;
				textTitleFrom.Text=referral.Title;
				checkIsPersonFrom.Checked=!referral.NotPerson;
				checkIsDoctorFrom.Checked=referral.IsDoctor;
				CheckUIState();
			}
		}

		private void CheckUIState() {
			butMerge.Enabled=(textReferralNameInto.Text.Trim()!="" && textReferralNameFrom.Text.Trim()!="");
		}

		private void butMerge_Click(object sender,EventArgs e) {
			if(_referralNumInto==_referralNumFrom) {
				MsgBox.Show(this,"Cannot merge the same referral.");
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Are you sure?  The results are permanent and cannot be undone.")) {
				return;
			}
			string differentFields="";
			if(textReferralNameInto.Text.Trim()!=textReferralNameFrom.Text.Trim()) {
				differentFields+=Lan.g(this,"Referral Name")+"\r\n";
			}
			if(textTitleInto.Text.Trim()!=textTitleFrom.Text.Trim()) {
				differentFields+=Lan.g(this,"Title")+"\r\n";
			}
			if(checkIsPersonInto.Checked!=checkIsPersonFrom.Checked) {
				differentFields+=Lan.g(this,"Is Person")+"\r\n";
			}
			if(checkIsDoctorInto.Checked!=checkIsDoctorFrom.Checked) {
				differentFields+=Lan.g(this,"Is Doctor")+"\r\n";
			}
			string warningMsg="";
			if(differentFields!="") {
				warningMsg+=Lan.g(this,"The following referral fields do not match")+": \r\n"+differentFields;
			}
			int countPatAttach=Referrals.CountReferralAttach(_referralNumFrom);
			warningMsg+=Lan.g(this,"The selected referrals may be different")+".  "+Lan.g(this,"This change is irreversible! The referral is attached to")+" "
				+countPatAttach+" "+Lan.g(this,"patients")+".  "+Lan.g(this,"Continue anyways?");
			if(MessageBox.Show(warningMsg,"",MessageBoxButtons.YesNo)==DialogResult.No) { 
				return;
			}
			bool isMerged;
			try {
				using IDisposable shown=OpenPmsDentalBusiness.Api.Rows.ShownRecords.Of<Referral>(_referralInto,_referralFrom).Begin();
				isMerged=Referrals.MergeReferrals(_referralNumInto,_referralNumFrom);
			}
			catch(ClaimsAreaFailedException ex) {//CLAIMS-MOVE-12 (F2): the OpenPMS API's part failed first; nothing was merged.
				MessageBox.Show(ex.GetUserText());//NAMES-API: the records named
				return;
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				SetupListsL.ShowRefusal(ex);
				return;
			}
			if(!isMerged) {
				MsgBox.Show(this,"Referrals failed to merge.");
				return;
			}
			MsgBox.Show(this,"Referrals merged successfully.");
			string logText=Lan.g(this,"Referral Merge from")
				+" "+Referrals.GetNameLF(_referralNumFrom)+" "+Lan.g(this,"to")+" "+Referrals.GetNameLF(_referralNumInto)+"\r\n"
				+Lan.g(this,"Patients attached to this referral")+": "+countPatAttach.ToString();
			//Make log entry here not in parent form because we can merge multiple referrals at a time.
			if(OpenPmsDentalBusiness.Api.PatientsArea.PatientCalls.IsDirect()) {//MA-ROUTE-PAT: else the API wrote the line
				SecurityLogs.MakeLogEntry(EnumPermType.ReferralMerge,0,logText);
			}
			textReferralNameFrom.Text="";
			textTitleFrom.Text="";
			checkIsPersonFrom.Checked=false;
			checkIsDoctorFrom.Checked=false;
			CheckUIState();
		}

	}
}