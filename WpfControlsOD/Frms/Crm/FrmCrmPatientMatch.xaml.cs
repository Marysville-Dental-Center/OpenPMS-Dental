// CRM-1b: Add to Open PMS (docs/specs/crm.md, 12.6; owner, 2026-11-29: one window replaces CRM-1's Make patient and Link to patient). Top to bottom,
// in the website's order: the new chart (what it will carry; Create is disabled while the name is missing), the charts that may be them
// (listCommContactPatientMatches) with Link to this chart and Other patient..., and Create a new chart with the charts shown (createCommContactPatient,
// ShownPatNums). Link and Other patient need Patient Edit, Create Patient Create; a missing one hides its button and says so. A chart added since the
// list was shown (409 duplicates_changed) reads the list again. The contact's ETag is the one the contact window shows.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmCrmPatientMatch:FrmODBase {
		public const string LineNameMissing="Fill in their first name and last name under Details first.";
		public const string LineEmailLeftOut="The email will be left off the new chart: another chart has it.";
		private readonly CrmUi _crmUi;
		private readonly CommContact _commContact;
		private readonly string _eTag;
		private readonly bool _isReadOnLoad;
		private List<CommPatientCandidate> _listCandidates=new List<CommPatientCandidate>();

		///<summary>The patient linked or created, after OK; 0 otherwise.</summary>
		public long PatNumResult { get; private set; }
		///<summary>True when the API left the email off the new chart because another chart has it.</summary>
		public bool IsEmailLeftOut { get; private set; }

		///<summary>eTag: the contact's, as the contact window shows it. isReadOnLoad false: the gallery, which fills the list itself.</summary>
		public FrmCrmPatientMatch(CrmUi crmUi,CommContact commContact,string eTag,bool isReadOnLoad=true) {
			_crmUi=crmUi;
			_commContact=commContact;
			_eTag=eTag;
			_isReadOnLoad=isReadOnLoad;
			InitializeComponent();
			Load+=FrmCrmPatientMatch_Load;
			PreviewKeyDown+=FrmCrmPatientMatch_PreviewKeyDown;
			gridMatches.CellDoubleClick+=(sender,e) => butLink_Click(this,EventArgs.Empty);
		}

		private async void FrmCrmPatientMatch_Load(object? sender,EventArgs e) {
			Lang.F(this);
			labelNewChart.IsBold=true;
			labelAlready.IsBold=true;
			labelNewChartIntro.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelAlreadyIntro.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelPermissions.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			CrmPermissions crmPermissions=_crmUi.Session.Permissions;
			butLink.Visible=crmPermissions.CanLinkPatient;
			butOther.Visible=crmPermissions.CanLinkPatient;
			butCreate.Visible=crmPermissions.CanCreatePatient;
			if(!butLink.Visible) {
				butOther.Margin=butLink.Margin;
			}
			List<string> listPermissions=new List<string>();
			if(!crmPermissions.CanLinkPatient) {
				listPermissions.Add("Linking a chart needs the permission Patient Edit.");
			}
			if(!crmPermissions.CanCreatePatient) {
				listPermissions.Add("Making a chart needs the permission Patient Create.");
			}
			labelPermissions.Text=string.Join(" ",listPermissions);
			FillCarry();
			FillGrid(new List<CommPatientCandidate>());
			if(_isReadOnLoad) {
				await ReadMatchesAsync();
			}
		}

		///<summary>What the chart will carry, label and value (12.6, item 1); "No details yet." with none.</summary>
		private void FillCarry() {
			List<KeyValuePair<string,string>> listValues=new List<KeyValuePair<string,string>>();
			string name=((_commContact.FName??"")+" "+(_commContact.LName??"")).Trim();
			void Add(string label,string? value) {
				if(!string.IsNullOrWhiteSpace(value)) {
					listValues.Add(new KeyValuePair<string,string>(label,CommFormat.Clean(value,200).Trim()));
				}
			}
			Add("Name",name);
			Add("Goes by",_commContact.Preferred);
			Add("Date of birth",_commContact.Birthdate?.ToString("d",CultureInfo.CurrentCulture));
			Add("Gender",_commContact.Gender);
			string address=string.Join(", ",new[] { _commContact.Address,_commContact.Address2,_commContact.City,
				((_commContact.State??"")+" "+(_commContact.Zip??"")).Trim() }.Where(x => !string.IsNullOrWhiteSpace(x)));
			Add("Address",address);
			Add("Number",_commContact.Phone==null ? null : CommFormat.FormatPhone(_commContact.Phone));
			Add("Email",_commContact.Email);
			gridCarry.BeginUpdate();
			gridCarry.Columns.Clear();
			gridCarry.Columns.Add(new GridColumn("What",110));
			gridCarry.Columns.Add(new GridColumn("On the chart",400) { IsWidthDynamic=true });
			gridCarry.ListGridRows.Clear();
			foreach(KeyValuePair<string,string> keyValuePair in listValues) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(keyValuePair.Key);
				gridRow.Cells.Add(keyValuePair.Value);
				gridCarry.ListGridRows.Add(gridRow);
			}
			if(listValues.Count==0) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add("No details yet.");
				gridRow.Cells.Add("");
				gridCarry.ListGridRows.Add(gridRow);
			}
			gridCarry.EndUpdate();
		}

		private bool IsNameMissing {
			get {
				return string.IsNullOrWhiteSpace(_commContact.FName) || string.IsNullOrWhiteSpace(_commContact.LName);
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

		///<summary>The charts that may be them (also called by the gallery with fictional ones): Chart (name and #number), Born, Status, Matched on.</summary>
		public void FillGrid(List<CommPatientCandidate> listCandidates) {
			_listCandidates=listCandidates;
			gridMatches.BeginUpdate();
			gridMatches.Columns.Clear();
			gridMatches.Columns.Add(new GridColumn("Chart",260) { IsWidthDynamic=true });
			gridMatches.Columns.Add(new GridColumn("Born",100));
			gridMatches.Columns.Add(new GridColumn("Status",100));
			gridMatches.Columns.Add(new GridColumn("Matched on",160));
			gridMatches.ListGridRows.Clear();
			foreach(CommPatientCandidate commPatientCandidate in listCandidates) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(CommFormat.Clean(commPatientCandidate.Name,200)+" #"+commPatientCandidate.PatNum.ToString(CultureInfo.InvariantCulture));
				gridRow.Cells.Add(commPatientCandidate.Birthdate==null ? "" : commPatientCandidate.Birthdate.Value.ToString("d",CultureInfo.CurrentCulture));
				gridRow.Cells.Add(commPatientCandidate.PatStatus??"");
				gridRow.Cells.Add(string.Join(", ",commPatientCandidate.MatchedOn));
				gridRow.Tag=commPatientCandidate;
				gridMatches.ListGridRows.Add(gridRow);
			}
			gridMatches.EndUpdate();
			gridMatches.Visible=listCandidates.Count>0;
			labelNoMatches.Visible=listCandidates.Count==0;
			butLink.IsEnabled=listCandidates.Count>0;
			//The email is left off a new chart when another chart has it (EmailLeftOut): a chart matched on the email says so before Create.
			List<string> listNotes=new List<string>();
			if(IsNameMissing) {
				listNotes.Add(LineNameMissing);
			}
			else if(!string.IsNullOrWhiteSpace(_commContact.Email) && listCandidates.Any(x => x.MatchedOn.Contains("Email",StringComparer.OrdinalIgnoreCase))) {
				listNotes.Add(LineEmailLeftOut);
			}
			labelNewChartNote.Text=string.Join(" ",listNotes);
			labelNewChartNote.ColorText=UiTheme.GetColorWpf(IsNameMissing ? EnumUiColor.Danger : EnumUiColor.TextSecondary);
			butCreate.IsEnabled=!IsNameMissing;
		}

		private void FrmCrmPatientMatch_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butLink.IsAltKey(Key.L,e)) {
				butLink_Click(this,EventArgs.Empty);
			}
			if(butOther.IsAltKey(Key.O,e)) {
				butOther_Click(this,EventArgs.Empty);
			}
			if(butCreate.IsAltKey(Key.N,e)) {
				butCreate_Click(this,EventArgs.Empty);
			}
			if(butCancel.IsAltKey(Key.C,e)) {
				butCancel_Click(this,EventArgs.Empty);
			}
		}

		private void butLink_Click(object? sender,EventArgs e) {
			if(!butLink.Visible || !butLink.IsEnabled) {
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
			if(!butCreate.Visible || !butCreate.IsEnabled) {
				return;
			}
			List<long> listShown=_listCandidates.Select(x => x.PatNum).ToList();
			if(listShown.Count>0 && !MsgBox.Show(this,MsgBoxButtons.YesNo,"Charts that may be them are listed. Create a new chart anyway?")) {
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
