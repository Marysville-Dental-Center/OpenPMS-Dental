using OpenPmsDentalBusiness;
using System;
using System.Windows.Forms;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDental {
	public partial class FormEhrAmendmentEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		private EhrAmendment _ehrAmendment;

		public FormEhrAmendmentEdit(EhrAmendment ehrAmendment) {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<EhrAmendment>(textSourceName,nameof(EhrAmendment.SourceName));
			_textLimits.Set<EhrAmendment>(textDescription,nameof(EhrAmendment.Description));
			_ehrAmendment=ehrAmendment;
		}

		private void FormEhrAmendmentEdit_Load(object sender,EventArgs e) {
			for(int i=0;i<Enum.GetNames(typeof(AmendmentSource)).Length;i++) {
				comboSource.Items.Add(Enum.GetNames(typeof(AmendmentSource))[i]);
			}
			listAmdStatus.Items.Add(Lan.g(this,"Requested"));
			listAmdStatus.Items.Add(Lan.g(this,"Accepted"));
			listAmdStatus.Items.Add(Lan.g(this,"Denied"));
			if(_ehrAmendment.IsNew) {
				return;
			}
			if(_ehrAmendment.DateTAppend.Year>1880) {
				labelScan.Visible=true;
				butScan.Text="View";
			}
			if(_ehrAmendment.IsAccepted==YN.Yes) {
				listAmdStatus.SelectedIndex=1;
			}
			else if(_ehrAmendment.IsAccepted==YN.No) {
				listAmdStatus.SelectedIndex=2;
			}
			else {
				listAmdStatus.SelectedIndex=0;
			}
			comboSource.SelectedIndex=(int)_ehrAmendment.Source;
			textSourceName.Text=_ehrAmendment.SourceName;
			textDescription.Text=_ehrAmendment.Description;
			if(_ehrAmendment.DateTRequest.Year>1880) {
				textDateReq.Text=_ehrAmendment.DateTRequest.ToShortDateString()+" "+_ehrAmendment.DateTRequest.ToShortTimeString();
			}
			if(_ehrAmendment.DateTAcceptDeny.Year>1880) {
				textDateAcc.Text=_ehrAmendment.DateTAcceptDeny.ToShortDateString()+" "+_ehrAmendment.DateTAcceptDeny.ToShortTimeString();
			}
			if(_ehrAmendment.DateTAppend.Year>1880) {
				textDateApp.Text=_ehrAmendment.DateTAppend.ToShortDateString()+" "+_ehrAmendment.DateTAppend.ToShortTimeString();
			}
		}

		private void butNowReq_Click(object sender,EventArgs e) {
			textDateReq.Text=DateTime.Now.ToShortDateString()+" "+DateTime.Now.ToShortTimeString();
		}

		private void butNowAcc_Click(object sender,EventArgs e) {
			textDateAcc.Text=DateTime.Now.ToShortDateString()+" "+DateTime.Now.ToShortTimeString();
		}

		private void butNowApp_Click(object sender,EventArgs e) {
			textDateApp.Text=DateTime.Now.ToShortDateString()+" "+DateTime.Now.ToShortTimeString();
		}

		private void butScan_Click(object sender,EventArgs e) {
			//MA-ROUTE-CHART: a scan needs the stored amendment, which may have no words yet. It stays new to this window: Cancel deletes it.
			if(ClinicalCalls.IsOn() && _ehrAmendment.EhrAmendmentNum==0 && !ClinicalL.TrySave(() => EhrAmendments.Insert(_ehrAmendment))) {
				return;
			}
			using FormImages formImages=new FormImages();
			bool isNew=_ehrAmendment.IsNew;
			formImages.EhrAmendmentCur=_ehrAmendment;
			formImages.ShowDialog();
			//Through the API without the scan itself, which has an operation of its own (EobAmendmentFiles).
			_ehrAmendment=ClinicalCalls.IsPlainReadOn() ? OpenPmsDentalBusiness.Api.Rows.ApiRows.Get<EhrAmendment>(_ehrAmendment.EhrAmendmentNum)??_ehrAmendment : EhrAmendments.GetOne(_ehrAmendment.EhrAmendmentNum);
			_ehrAmendment.IsNew=isNew;//Cancel still removes a new one, and Save still fills in its dates.
			if(_ehrAmendment.FileName!="") {
				labelScan.Visible=true;
				butScan.Text="View";
				textDateApp.Text=DateTime.Now.ToShortDateString()+" "+DateTime.Now.ToShortTimeString();
			}
			else {
				labelScan.Visible=false;
				butScan.Text="Scan";
				textDateApp.Text="";
			}
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(_ehrAmendment.IsNew) {
				//no need to ask them
			}
			else {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete Amendment?")) {
					return;
				}
			}
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: with its scan
				if(_ehrAmendment.EhrAmendmentNum==0 || ClinicalL.TrySave(() => EhrAmendments.Delete(_ehrAmendment.EhrAmendmentNum))) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			//in both cases, delete:
			ImageStore.CleanAmdAttach(_ehrAmendment.FileName);
			EhrAmendments.Delete(_ehrAmendment.EhrAmendmentNum);
			DialogResult=DialogResult.OK;//Causes grid to refresh in case this amendment is not new.
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(!TryFillFromWindow(out EhrAmendment ehrAmendmentOld)) {
				return;
			}
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART
				if(ClinicalL.TrySave(() => HealthSaves.SaveRow(_ehrAmendment,ehrAmendmentOld,_ehrAmendment.EhrAmendmentNum==0),_ehrAmendment,ehrAmendmentOld)) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			EhrAmendments.Update(_ehrAmendment);//always saved to db before entering this form
			DialogResult=DialogResult.OK;
		}

		///<summary>Puts what the window shows into the amendment; ehrAmendmentOld: as it was. Says what is missing and returns false otherwise.</summary>
		private bool TryFillFromWindow(out EhrAmendment ehrAmendmentOld) {
			ehrAmendmentOld=_ehrAmendment.Clone();
			DateTime dateTRequest=DateTime.MinValue;
			DateTime dateTAcceptDeny=DateTime.MinValue;
			try {
				if(textDateReq.Text!="") {
					dateTRequest=DateTime.Parse(textDateReq.Text);
				}
				if(textDateAcc.Text!="") {
					dateTAcceptDeny=DateTime.Parse(textDateAcc.Text);
				}
				if(textDateApp.Text!="") {
					DateTime.Parse(textDateApp.Text);
				}
			}
			catch {
				MsgBox.Show(this,"The date entered does not match the required format.");
				return false;
			}
			if(comboSource.SelectedIndex==-1) {
				MessageBox.Show("Please select an amendment source.");
				return false;
			}
			if(textSourceName.Text=="") {
				MessageBox.Show("Please input a source name.");
				return false;
			}
			if(textDescription.Text=="") {
				MessageBox.Show("Please input an amendment description.");
				return false;
			}
			YN YNstatus;
			if(listAmdStatus.SelectedIndex==1) {
				YNstatus=YN.Yes;
			}
			else if(listAmdStatus.SelectedIndex==2) {
				YNstatus=YN.No;
			}
			else {
				YNstatus=YN.Unknown;
			}
			EhrAmendments.SetStatusAndDates(_ehrAmendment,YNstatus,dateTRequest,dateTAcceptDeny,DateTime.Now);
			if(textDateApp.Text=="") {
				_ehrAmendment.DateTAppend=DateTime.MinValue;
			}
			else {
				_ehrAmendment.DateTAppend=DateTime.Parse(textDateApp.Text);
			}
			_ehrAmendment.Source=(AmendmentSource)comboSource.SelectedIndex;
			_ehrAmendment.SourceName=textSourceName.Text;
			_ehrAmendment.Description=textDescription.Text;
			return true;
		}

		private void FormEhrAmendmentEdit_Closing(object sender,FormClosingEventArgs e) {
			if(DialogResult==DialogResult.OK) {
				return;
			}
			if(_ehrAmendment.IsNew && ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: with its scan
				if(_ehrAmendment.EhrAmendmentNum!=0) {//stored for a scan
					ClinicalL.TrySave(() => EhrAmendments.Delete(_ehrAmendment.EhrAmendmentNum));
				}
				return;
			}
			if(_ehrAmendment.IsNew) {
				EhrAmendments.Delete(_ehrAmendment.EhrAmendmentNum);
				ImageStore.CleanAmdAttach(_ehrAmendment.FileName);
			}
		}

	}
}