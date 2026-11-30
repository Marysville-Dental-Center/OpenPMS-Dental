// CRM-1: Make patient and Link to patient (docs/specs/crm.md, 11.2 and 11.3). Both start with the duplicate check (listCommContactPatientMatches),
// so a person who has a chart is not given a second one. Link links the selected chart (Patient Edit), Other patient... one chosen in the program's
// patient select window (Patient Edit), Make new patient creates the chart from the contact with the charts shown (Patient Create); each is hidden
// without its permission. A chart added since the list was shown (409 duplicates_changed) reads the list again. The contact's ETag is the one the
// contact window shows.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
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
	public partial class FrmCrmPatientMatch:FrmODBase {
		private readonly CrmUi _crmUi;
		private readonly CommContact _commContact;
		private readonly string _eTag;
		private readonly bool _isMakeFirst;
		private readonly bool _isReadOnLoad;
		private List<CommPatientCandidate> _listCandidates=new List<CommPatientCandidate>();

		///<summary>The patient linked or created, after OK; 0 otherwise.</summary>
		public long PatNumResult { get; private set; }
		///<summary>True when the API left the e-mail off the new chart because another chart has it.</summary>
		public bool IsEmailLeftOut { get; private set; }

		///<summary>eTag: the contact's, as the contact window shows it. isMakeFirst: opened from Make patient (the title says so). isReadOnLoad false:
		///the gallery, which fills the list itself.</summary>
		public FrmCrmPatientMatch(CrmUi crmUi,CommContact commContact,string eTag,bool isMakeFirst,bool isReadOnLoad=true) {
			_crmUi=crmUi;
			_commContact=commContact;
			_eTag=eTag;
			_isMakeFirst=isMakeFirst;
			_isReadOnLoad=isReadOnLoad;
			InitializeComponent();
			Load+=FrmCrmPatientMatch_Load;
			PreviewKeyDown+=FrmCrmPatientMatch_PreviewKeyDown;
		}

		private async void FrmCrmPatientMatch_Load(object? sender,EventArgs e) {
			Lang.F(this);
			CrmPermissions crmPermissions=_crmUi.Session.Permissions;
			butLink.Visible=crmPermissions.CanLinkPatient;
			butOther.Visible=crmPermissions.CanLinkPatient;
			butCreate.Visible=crmPermissions.CanCreatePatient;
			if(!butLink.Visible) {
				butCreate.Margin=new System.Windows.Thickness(8,0,0,8);//the left button: no gap where Link and Other patient would be
			}
			Text=_isMakeFirst ? "Make Patient" : "Link to Patient";
			labelIntro.Text="Before a new chart is made, check that "+CommFormat.ContactName(_commContact)+" does not have one already: these charts "
				+"have the contact's number, name or e-mail.";
			FillGrid(new List<CommPatientCandidate>());
			if(_isReadOnLoad) {
				await ReadMatchesAsync();
			}
		}

		private async System.Threading.Tasks.Task ReadMatchesAsync() {
			try {
				List<CommPatientCandidate> listCandidates=await CrmUi.RunAsync(this,() => _crmUi.Client.ListPatientMatches(_commContact.ContactNum));
				FillGrid(listCandidates);
			}
			catch(ApiException ex) {
				MsgBox.Show(CrmUi.GetMessage(ex));
			}
		}

		///<summary>The candidates (also called by the gallery with fictional ones).</summary>
		public void FillGrid(List<CommPatientCandidate> listCandidates) {
			_listCandidates=listCandidates;
			gridMatches.BeginUpdate();
			gridMatches.Columns.Clear();
			gridMatches.Columns.Add(new GridColumn("Name",200));
			gridMatches.Columns.Add(new GridColumn("Birth date",100));
			gridMatches.Columns.Add(new GridColumn("Status",100));
			gridMatches.Columns.Add(new GridColumn("Guarantor",90));
			gridMatches.Columns.Add(new GridColumn("Matched on",140));
			gridMatches.ListGridRows.Clear();
			foreach(CommPatientCandidate commPatientCandidate in listCandidates) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(commPatientCandidate.Name??"");
				gridRow.Cells.Add(commPatientCandidate.Birthdate==null ? "" : commPatientCandidate.Birthdate.Value.ToString("d",System.Globalization.CultureInfo.CurrentCulture));
				gridRow.Cells.Add(commPatientCandidate.PatStatus??"");
				gridRow.Cells.Add(commPatientCandidate.Guarantor==commPatientCandidate.PatNum ? "Self" : (commPatientCandidate.Guarantor>0 ? "Another" : ""));
				gridRow.Cells.Add(string.Join(", ",commPatientCandidate.MatchedOn));
				gridRow.Tag=commPatientCandidate;
				gridMatches.ListGridRows.Add(gridRow);
			}
			gridMatches.EndUpdate();
			gridMatches.Title=listCandidates.Count==0 ? "No chart has this contact's number, name or e-mail" : "Charts that may be this person";
		}

		private void FrmCrmPatientMatch_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butLink.IsAltKey(Key.L,e)) {
				butLink_Click(this,new EventArgs());
			}
			if(butOther.IsAltKey(Key.O,e)) {
				butOther_Click(this,new EventArgs());
			}
			if(butCreate.IsAltKey(Key.M,e)) {
				butCreate_Click(this,new EventArgs());
			}
			if(butCancel.IsAltKey(Key.C,e)) {
				butCancel_Click(this,new EventArgs());
			}
		}

		private void butLink_Click(object? sender,EventArgs e) {
			if(!butLink.Visible) {
				return;
			}
			if(gridMatches.GetSelectedIndex()<0) {
				MsgBox.Show("Choose the chart to link, or use Other patient.");
				return;
			}
			Link(gridMatches.SelectedTag<CommPatientCandidate>().PatNum);
		}

		private void butOther_Click(object? sender,EventArgs e) {
			if(!butOther.Visible) {
				return;
			}
			long patNum=_crmUi.FuncSelectPatient();
			if(patNum>0) {
				Link(patNum);
			}
		}

		private async void Link(long patNum) {
			try {
				string eTag=_eTag;
				await CrmUi.RunAsync(this,() => _crmUi.Client.LinkPatient(_commContact.ContactNum,patNum,true,eTag));
			}
			catch(ApiException ex) {
				MsgBox.Show(CrmUi.GetMessage(ex));
				return;
			}
			PatNumResult=patNum;
			IsDialogOK=true;
		}

		private async void butCreate_Click(object? sender,EventArgs e) {
			if(!butCreate.Visible) {
				return;
			}
			List<long> listShown=_listCandidates.Select(x => x.PatNum).ToList();
			if(listShown.Count>0 && !MsgBox.Show(this,MsgBoxButtons.YesNo,"Charts that may be this person are listed. Make a new chart anyway?")) {
				return;
			}
			try {
				CreateCommContactPatientResponse createCommContactPatientResponse=await CrmUi.RunAsync(this,
					() => _crmUi.Client.CreatePatient(_commContact.ContactNum,listShown));
				PatNumResult=createCommContactPatientResponse.PatNum;
				IsEmailLeftOut=createCommContactPatientResponse.EmailLeftOut==true;
			}
			catch(ApiException ex) {
				MsgBox.Show(CrmUi.GetMessage(ex));
				if(ex.Code=="duplicates_changed") {
					await ReadMatchesAsync();
				}
				return;
			}
			IsDialogOK=true;
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			IsDialogOK=false;
		}
	}
}
