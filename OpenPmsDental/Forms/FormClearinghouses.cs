using System;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using System.Net;
using System.Collections.Generic;
using OpenPmsDental.UI;
using System.Globalization;
using System.Threading.Tasks;
using OpenPmsDentalBusiness.Api.PreferencesArea;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormClearinghouses:FormODBase {
		///<summary>MA-ROUTE-PREFS: the settings as this window showed them.</summary>
		private readonly PrefsShown _prefsShown=new PrefsShown();
		private bool _listHasChanged;
		///<summary>READS-SETUP: the window closes at once, as the API did not answer: nothing is asked then.</summary>
		private bool _isReadFailed;
		private List<Clearinghouse> _listClearinghousesHq;
		///<summary>CH-AUTO: the line under the report computer's settings; null until first shown.</summary>
		private Label _labelReportsByApi;
		///<summary>CLAIMS-MOVE (docs/specs/claims-move-program.md, section 2): the Claims group under the list, made at Load when this computer has an
		///OpenPMS API address (ui-organization.md U8); null otherwise.</summary>
		private OpenPmsDental.UI.GroupBox _groupClaims;
		private OpenPmsDental.UI.CheckBox _checkLegacyClaims;
		private ValidTime _textClaimCreationTime;
		///<summary>CLAIMS-MOVE, section 5: the OpenPMS API owns the claims area here (the setting off and the API serving it, from the capabilities
		///read at sign-in): only the OpenPMS API connection is listed, Add and the report computer's settings are hidden.</summary>
		private bool _isClaimsAreaServed;
		/// <summary>List of all clinic-level clearinghouses for the current clinic.</summary>
		private List<Clearinghouse> _listClearinghousesClinics;
		///<summary>List of all clinic-level clearinghouses.</summary>
		private List<Clearinghouse> _listClearinghousesClinicsAll;

		///<summary></summary>
		public FormClearinghouses()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.C(this, new System.Windows.Forms.Control[]
			{
				labelGuide
			});
			Lan.F(this);
		}

		private void FormClearinghouses_Load(object sender, System.EventArgs e) {
			if(OpenPmsDentalBusiness.Eclaims.OpenPmsApiClaimsToSend.IsShown()) {
				MakeButPayers();
				MakeGroupClaims();
			}
			if(OpenPmsDentalBusiness.Api.ApiClaims.IsSendingTheApisKept()) {//LEGACY-SEND: while the program sends, its connections stay here
				ShowClaimsAreaServed();
			}
			StartReportsByApiCheck();
			textReportComputerName.Text=PrefC.GetString(PrefName.ClaimReportComputerName);
			int claimReportReceiveInterval=PrefC.GetInt(PrefName.ClaimReportReceiveInterval);
			checkReceiveReportsService.Checked=PrefC.GetBool(PrefName.ClaimReportReceivedByService);
			_listClearinghousesHq=Clearinghouses.GetDeepCopy(true);
			if(!InsuranceL.TrySave(() => _listClearinghousesClinicsAll=Clearinghouses.GetAllNonHq())) {//READS-SETUP: not told is not "no clinic has its own"
				_isReadFailed=true;
				DialogResult=DialogResult.Cancel;
				return;
			}
			_listClearinghousesClinics=new List<Clearinghouse>();
			comboClinic.ClinicNumSelected=Clinics.ClinicNum;
			FillGrid();
			if(claimReportReceiveInterval==0) {
				radioTime.Checked=true;
				DateTime fullDateTime=PrefC.GetDateT(PrefName.ClaimReportReceiveTime);
				textReportCheckTime.Text=fullDateTime.ToShortTimeString();
			}
			else {
				textReportCheckInterval.Text=POut.Int(claimReportReceiveInterval);
				radioInterval.Checked=true;
			}
		}

		private void FillGrid(){
			_listClearinghousesClinics.Clear();
			for(int i=0;i<_listClearinghousesClinicsAll.Count;i++) {
				if(_listClearinghousesClinicsAll[i].ClinicNum==comboClinic.ClinicNumSelected) {
					_listClearinghousesClinics.Add(_listClearinghousesClinicsAll[i]);
				}
			}
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g(this,"Description"),150);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Export Path"),230);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Format"),110);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Is Default"),60);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Payors"),80){ IsWidthDynamic=true };//310
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_listClearinghousesHq.Count;i++) {
				if(_isClaimsAreaServed && _listClearinghousesHq[i].CommBridge!=EclaimsCommBridge.OpenPmsApi) {
					continue;//CLAIMS-MOVE: the API owns the claims area; the program's other connections are the legacy setting's.
				}
				Clearinghouse[] clearinghouseArrayTags=new Clearinghouse[3];//[0]=clearinghouseHq, [1]=clearinghouseClinic, [2]=clearinghouseCur per ODGridRow
				clearinghouseArrayTags[0]=_listClearinghousesHq[i].Copy(); //clearinghousehq.
				clearinghouseArrayTags[2]=_listClearinghousesHq[i].Copy();//clearinghouseCur. will be clearinghouseHq if clearinghouseClinic doesn't exist.
				for(int j=0;j<_listClearinghousesClinics.Count;j++) {
					if(_listClearinghousesClinics[j].HqClearinghouseNum==_listClearinghousesHq[i].ClearinghouseNum) {
						clearinghouseArrayTags[1]=_listClearinghousesClinics[j];//clearinghouseClin
						clearinghouseArrayTags[2]=Clearinghouses.OverrideFields(_listClearinghousesHq[i],_listClearinghousesClinics[j]);
						break;
					}
				}
				Clearinghouse clearinghouse=clearinghouseArrayTags[2];
				row=new GridRow();
				row.Tag=clearinghouseArrayTags;
				row.Cells.Add(clearinghouse.Description);
				row.Cells.Add(clearinghouse.ExportPath);
				row.Cells.Add(clearinghouse.Eformat.ToString());
				string s="";
				if(PrefC.GetLong(PrefName.ClearinghouseDefaultDent)==_listClearinghousesHq[i].ClearinghouseNum) {
					s+="Dent";
				}
				if(PrefC.GetLong(PrefName.ClearinghouseDefaultMed)==_listClearinghousesHq[i].ClearinghouseNum) {
					if(s!="") {
						s+=",";
					}
					s+="Med";
				}
				if(PrefC.GetLong(PrefName.ClearinghouseDefaultEligibility)==_listClearinghousesHq[i].ClearinghouseNum) {
					if(s!="") {
						s+=",";
					}
					s+="Elig";
				}
				row.Cells.Add(s);
				row.Cells.Add(clearinghouse.Payors);
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			Clearinghouse clearinghouseHq=((Clearinghouse[])(gridMain.ListGridRows[e.Row].Tag))[0].Copy();//cannot be null
			int indexHq=_listClearinghousesHq.FindIndex(x => x.ClearinghouseNum==clearinghouseHq.ClearinghouseNum);//CLAIMS-MOVE: rows may be left out
			using FormClearinghouseEdit formClearinghouseEdit=new FormClearinghouseEdit();
			formClearinghouseEdit.ClearinghouseHq=clearinghouseHq;
			formClearinghouseEdit.ClearinghouseHqOld=clearinghouseHq.Copy(); //cannot be null
			formClearinghouseEdit.ClinicNum=comboClinic.ClinicNumSelected;//_selectedClinicNum;
			formClearinghouseEdit.ListClearinghousesClin=new List<Clearinghouse>();
			formClearinghouseEdit.ListClearinghousesClinOld=new List<Clearinghouse>();
			for(int i=0;i<_listClearinghousesClinicsAll.Count;i++) {
				if(_listClearinghousesClinicsAll[i].HqClearinghouseNum==clearinghouseHq.ClearinghouseNum) {
					formClearinghouseEdit.ListClearinghousesClin.Add(_listClearinghousesClinicsAll[i].Copy());
					formClearinghouseEdit.ListClearinghousesClinOld.Add(_listClearinghousesClinicsAll[i].Copy());
				}
			}
			if(!formClearinghouseEdit.TryReadRows()) {
				return;
			}
			formClearinghouseEdit.ShowDialog();
			if(formClearinghouseEdit.DialogResult!=DialogResult.OK) {
				return;
			}
			if(formClearinghouseEdit.ClearinghouseCur==null) {//Clearinghouse was deleted.  Can only be deleted when HQ selected.
				_listClearinghousesHq.RemoveAt(indexHq); //no need to update the nonHq list.
			}
			else { //Not deleted.  Both the non-HQ and HQ lists need to be updated.
				_listClearinghousesHq[indexHq]=formClearinghouseEdit.ClearinghouseHq; //update Hq Clearinghouse.
				//Update the clinical clearinghouse list by deleting all of the entries for the selected clearinghouse,
				_listClearinghousesClinicsAll.RemoveAll(x => x.HqClearinghouseNum==clearinghouseHq.ClearinghouseNum);
				//then adding the updated versions back to the list.
				_listClearinghousesClinicsAll.AddRange(formClearinghouseEdit.ListClearinghousesClin);
			}
			_listHasChanged=true;
			FillGrid();
		}

		///<summary>ALERT-OPEN (docs/specs/alert-open-targets.md): Edit Clearinghouse on the practice's clearinghouse clearinghouseNum (its HQ row), at
		///clinicNum with that clearinghouse's clinic rows, as the list's double-click opens it; the window saves its own changes, and on OK the
		///clearinghouses are refreshed as this window does when it closes. False when it is not there (deleted, or not an HQ row): nothing opens.
		///</summary>
		public static bool ShowEditForHq(long clearinghouseNum,long clinicNum) {
			Clearinghouse clearinghouse=Clearinghouses.GetClearinghouse(clearinghouseNum);
			//The practice's row is ClinicNum 0, its HqClearinghouseNum its own number (the cache holds only those); a clinic's override row is not one
			if(clearinghouse==null || clearinghouse.ClinicNum!=0) {
				return false;
			}
			Clearinghouse clearinghouseHq=clearinghouse.Copy();
			using FormClearinghouseEdit formClearinghouseEdit=new FormClearinghouseEdit();
			formClearinghouseEdit.ClearinghouseHq=clearinghouseHq;
			formClearinghouseEdit.ClearinghouseHqOld=clearinghouseHq.Copy();
			formClearinghouseEdit.ClinicNum=clinicNum;
			formClearinghouseEdit.ListClearinghousesClin=new List<Clearinghouse>();
			formClearinghouseEdit.ListClearinghousesClinOld=new List<Clearinghouse>();
			List<Clearinghouse> listClearinghousesClinics=OpenPmsDentalBusiness.Api.InsuranceSetup.ClearinghouseCalls.IsReadOn() ? new List<Clearinghouse>()//TryReadRows reads them
				: Clearinghouses.GetAllNonHq().FindAll(x => x.HqClearinghouseNum==clearinghouseHq.ClearinghouseNum);
			foreach(Clearinghouse clearinghouseClinic in listClearinghousesClinics) {
				formClearinghouseEdit.ListClearinghousesClin.Add(clearinghouseClinic.Copy());
				formClearinghouseEdit.ListClearinghousesClinOld.Add(clearinghouseClinic.Copy());
			}
			if(!formClearinghouseEdit.TryReadRows()) {
				return true;//it is there: why it does not open was said
			}
			formClearinghouseEdit.ShowDialog();
			if(formClearinghouseEdit.DialogResult==DialogResult.OK) {
				InsuranceL.SetInvalid(InvalidType.ClearHouses);
			}
			return true;
		}

		///<summary>HELD-CLAIMS (docs/specs/held-claims.md, section 1): Payers, under Add and its note (Load: when this computer has an OpenPMS API address).
		///</summary>
		private void MakeButPayers() {
			OpenPmsDental.UI.Button butPayers=new OpenPmsDental.UI.Button();
			butPayers.Name="butPayers";
			butPayers.Text=Lan.g(this,"Payers");
			butPayers.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
			butPayers.Bounds=new System.Drawing.Rectangle(butAdd.Left,label1.Bottom+8,butAdd.Width,butAdd.Height);
			butPayers.Click+=(sender,e) => {
				using FormClearinghousePayers formClearinghousePayers=new FormClearinghousePayers();
				formClearinghousePayers.ShowDialog();
			};
			LayoutManager.Add(butPayers,this);
		}

		///<summary>CLAIMS-MOVE (docs/specs/claims-move-program.md, section 2): the Claims group under the list, the list 62 px shorter for it: Legacy
		///Open Dental claims and the time the OpenPMS API makes each day's claims (Load: when this computer has an OpenPMS API address).</summary>
		private void MakeGroupClaims() {
			bool isSendingOnlyRow=ClaimsLegacySetting.IsSendingOnlyRow();//LEGACY-SEND: the setting then says only who sends, in a longer line
			int heightHelp=LayoutManager.Scale(isSendingOnlyRow ? 50 : 36);
			int heightGroup=LayoutManager.Scale(22)+heightHelp;
			int gap=LayoutManager.Scale(4);
			LayoutManager.MoveHeight(gridMain,gridMain.Height-heightGroup-gap);
			_groupClaims=new OpenPmsDental.UI.GroupBox();
			_groupClaims.Name="groupClaims";
			_groupClaims.Text=Lan.g(this,"Claims");
			_groupClaims.Anchor=AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
			_groupClaims.Bounds=new System.Drawing.Rectangle(gridMain.Left,gridMain.Bottom+gap,gridMain.Width,heightGroup);
			_checkLegacyClaims=new OpenPmsDental.UI.CheckBox();
			_checkLegacyClaims.Name="checkLegacyClaims";
			_checkLegacyClaims.Text=Lan.g(this,ClaimsLegacySetting.TextLegacyName);
			_checkLegacyClaims.CheckAlign=System.Drawing.ContentAlignment.MiddleLeft;
			_checkLegacyClaims.Checked=ClaimsLegacySetting.IsLegacyOn();
			_checkLegacyClaims.Bounds=new System.Drawing.Rectangle(LayoutManager.Scale(10),LayoutManager.Scale(22),LayoutManager.Scale(190),LayoutManager.Scale(20));
			Label labelLegacyClaims=new Label();
			labelLegacyClaims.Name="labelLegacyClaims";
			labelLegacyClaims.Text=Lan.g(this,ClaimsLegacySetting.GetTextLegacyHelp(isSendingOnlyRow));
			labelLegacyClaims.Bounds=new System.Drawing.Rectangle(LayoutManager.Scale(204),LayoutManager.Scale(16),LayoutManager.Scale(420),heightHelp);
			labelLegacyClaims.TextAlign=System.Drawing.ContentAlignment.MiddleLeft;
			Label labelClaimCreationTime=new Label();
			labelClaimCreationTime.Name="labelClaimCreationTime";
			labelClaimCreationTime.Text=Lan.g(this,"Make each day's claims at");
			labelClaimCreationTime.Bounds=new System.Drawing.Rectangle(LayoutManager.Scale(630),LayoutManager.Scale(22),LayoutManager.Scale(160),LayoutManager.Scale(20));
			labelClaimCreationTime.TextAlign=System.Drawing.ContentAlignment.MiddleRight;
			_textClaimCreationTime=new ValidTime();
			_textClaimCreationTime.Name="textClaimCreationTime";
			_textClaimCreationTime.Text=DateTime.Today.Add(ClaimsLegacySetting.GetCreationTime()).ToShortTimeString();
			_textClaimCreationTime.Bounds=new System.Drawing.Rectangle(LayoutManager.Scale(794),LayoutManager.Scale(21),LayoutManager.Scale(74),LayoutManager.Scale(23));
			_groupClaims.Controls.Add(_checkLegacyClaims);
			_groupClaims.Controls.Add(labelLegacyClaims);
			_groupClaims.Controls.Add(labelClaimCreationTime);
			_groupClaims.Controls.Add(_textClaimCreationTime);
			LayoutManager.Add(_groupClaims,this);
		}

		///<summary>CLAIMS-MOVE (docs/specs/claims-move-program.md, section 5): the OpenPMS API sends the claims here: only its connection is
		///listed, and Add and the report computer's settings (for the other clearinghouses) are hidden (Load; the gallery calls it too).</summary>
		private void ShowClaimsAreaServed() {
			_isClaimsAreaServed=true;
			groupRecieveSettings.Visible=false;
			butAdd.Visible=false;
			if(_listClearinghousesHq!=null) {
				FillGrid();
			}
		}

		///<summary>CLAIMS-MOVE: saves the Claims group (Save): the time, then Legacy Open Dental claims through the OpenPMS API (setClaimsOwner), whose
		///refusal while claims work is under way is shown in its words with the old value kept. Returns false when the window must stay open.</summary>
		private bool SaveGroupClaims() {
			if(_groupClaims==null) {
				return true;
			}
			if(_textClaimCreationTime.Text.Trim()=="" || !_textClaimCreationTime.IsValid()) {
				MsgBox.Show(this,"Please enter the time to make each day's claims.");
				return false;
			}
			try {
				ClaimsLegacySetting.SaveCreationTime(PIn.DateT(_textClaimCreationTime.Text).TimeOfDay);
			}
			catch(ApplicationException ex) {//No Setup permission (ForkSettings.Save).
				MessageBox.Show(this,ex.Message);
				return false;
			}
			if(_checkLegacyClaims.Checked==ClaimsLegacySetting.IsLegacyOn()) {
				return true;
			}
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				_checkLegacyClaims.Checked=ClaimsLegacySetting.IsLegacyOn();
				return false;
			}
			if(ClaimsLegacySetting.IsReportsFirst(_checkLegacyClaims.Checked,ClaimsLegacySetting.TryGetOwner(),DateTimeOffset.UtcNow,
					x => OpenPmsDentalBusiness.Api.ApiClaims.HasLegacyClaimSendsSince(x,y => Clearinghouses.GetClearinghouse(y)?.CommBridge!=EclaimsCommBridge.OpenPmsApi))
				&& MessageBox.Show(this,Lan.g(this,ClaimsLegacySetting.TextReportsFirst),"",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)
			{
				return false;
			}
			try {
				Cursor=Cursors.WaitCursor;
				ClaimsLegacySetting.SaveLegacy(_checkLegacyClaims.Checked);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//ClaimsInFlightException (the API's words), not answering, not permitted
				OpenPmsDentalBusiness.Api.ApiLog.Write("CLAIMS-MOVE: the claims setting was not changed: "
					+ex.ToLogLine());
				Cursor=Cursors.Default;
				MessageBox.Show(this,Lan.g(this,ClaimsLegacySetting.TextLegacyNotChanged)+"\r\n\r\n"+ex.Message);
				_checkLegacyClaims.Checked=ClaimsLegacySetting.IsLegacyOn();
				return false;
			}
			catch(ApplicationException ex) {//No Setup permission (ForkSettings.Save, the program's own save).
				Cursor=Cursors.Default;
				MessageBox.Show(this,ex.Message);
				_checkLegacyClaims.Checked=ClaimsLegacySetting.IsLegacyOn();
				return false;
			}
			finally {
				Cursor=Cursors.Default;
			}
			MsgBox.Show(this,ClaimsLegacySetting.TextLegacyChanged);
			return true;
		}

		///<summary>CH-AUTO (docs/specs/clearinghouse-automation-program.md, part A): with an OpenPMS API clearinghouse set up, asks the API off the UI
		///thread whether it imports every report of it itself; if so, the line under the report computer's settings says they are for the other
		///clearinghouses.</summary>
		private void StartReportsByApiCheck() {
			if(!Clearinghouses.GetDeepCopy(true).Exists(x => x.CommBridge==EclaimsCommBridge.OpenPmsApi)) {
				return;
			}
			System.Threading.Tasks.Task.Run(() => OpenPmsDentalBusiness.Eclaims.OpenPmsApiClearinghouse.IsEveryReportImportedByApiOrFalse(
				OpenPmsDentalBusiness.Eclaims.OpenPmsApiClearinghouse.CreateClient()))
				.ContinueWith(task => {
					if(task.Status!=TaskStatus.RanToCompletion || !task.Result || IsDisposed || !IsHandleCreated) {
						return;
					}
					try {
						BeginInvoke(() => ShowReportsByApi(true));
					}
					catch(InvalidOperationException ex) {//closed meanwhile
						OpenPmsDentalBusiness.Api.ApiLog.Write("CH-AUTO: Clearinghouses closed before the API answered: "+ex.GetType().Name);
					}
				},TaskScheduler.Default);
		}

		///<summary>CH-AUTO: shows or hides the line under the report computer's settings (the gallery calls it too). Made the first time it is shown,
		///in the group's free space left of the receive times.</summary>
		private void ShowReportsByApi(bool isShown) {
			if(IsDisposed) {
				return;
			}
			if(_labelReportsByApi==null) {
				if(!isShown) {
					return;
				}
				_labelReportsByApi=new Label();
				_labelReportsByApi.Name="labelReportsByApi";
				_labelReportsByApi.Text=Lan.g(this,OpenPmsDentalBusiness.Eclaims.OpenPmsApiClearinghouse.MessageReportSettingsForOthers);
				_labelReportsByApi.Bounds=new System.Drawing.Rectangle(labelReportComputerName.Left,radioInterval.Top,labelReportComputerName.Width,
					textReportCheckTime.Bottom-radioInterval.Top);
				LayoutManager.Add(_labelReportsByApi,groupRecieveSettings);
			}
			_labelReportsByApi.Visible=isShown;
		}

		private void butAdd_Click(object sender, System.EventArgs e) {
			using FormClearinghouseEdit formClearingHouseEdit=new FormClearinghouseEdit();
			formClearingHouseEdit.ClearinghouseHq=new Clearinghouse();
			formClearingHouseEdit.ClearinghouseHqOld=new Clearinghouse();
			formClearingHouseEdit.ClinicNum=0;
			formClearingHouseEdit.ListClearinghousesClin=new List<Clearinghouse>();
			formClearingHouseEdit.ListClearinghousesClinOld=new List<Clearinghouse>();
			formClearingHouseEdit.IsNew=true;
			formClearingHouseEdit.ShowDialog();
			if(formClearingHouseEdit.DialogResult!=DialogResult.OK) {
				return;
			}
			if(formClearingHouseEdit.ClearinghouseCur!=null) { //clearinghouse was not deleted
				_listClearinghousesHq.Add(formClearingHouseEdit.ClearinghouseHq.Copy());
				_listClearinghousesClinicsAll.AddRange(formClearingHouseEdit.ListClearinghousesClin);
			}
			_listHasChanged=true;
			FillGrid();
		}

		private void butDefaultDental_Click(object sender,EventArgs e) {
			if(gridMain.GetSelectedIndex()==-1){
				MsgBox.Show(this,"Please select a row first.");
				return;
			}
			Clearinghouse ch=((Clearinghouse[])gridMain.ListGridRows[gridMain.GetSelectedIndex()].Tag)[0];//CLAIMS-MOVE: the row's own (rows may be left out)
			if(ch.Eformat==ElectronicClaimFormat.x837_5010_med_inst){//med/inst clearinghouse
				MsgBox.Show(this,"The selected clearinghouse must first be set to a dental e-claim format.");
				return;
			}
			bool isInvalid=false;
			if(!PrefsL.TrySave(() => {
				if(PrefC.GetLong(PrefName.ClearinghouseDefaultEligibility)==0
					&& Prefs.UpdateLong(PrefName.ClearinghouseDefaultEligibility,ch.ClearinghouseNum)) 
				{
					isInvalid=true;
				}
				if(Prefs.UpdateLong(PrefName.ClearinghouseDefaultDent,ch.ClearinghouseNum)) {
					isInvalid=true;
				}
			})) {
				return;
			}
			if(isInvalid) {
				DataValid.SetInvalid(InvalidType.Prefs);
			}
			FillGrid();
		}

		private void butDefaultMedical_Click(object sender,EventArgs e) {
			if(gridMain.GetSelectedIndex()==-1) {
				MsgBox.Show(this,"Please select a row first.");
				return;
			}
			Clearinghouse clearinghouse=((Clearinghouse[])gridMain.ListGridRows[gridMain.GetSelectedIndex()].Tag)[0];//CLAIMS-MOVE: the row's own (rows may be left out)
			if(clearinghouse.Eformat!=ElectronicClaimFormat.x837_5010_med_inst){//anything except the med/inst format
				MsgBox.Show(this,"The selected clearinghouse must first be set to the med/inst e-claim format.");
				return;
			}
			bool isInvalid=false;
			if(!PrefsL.TrySave(() => {
				if(PrefC.GetLong(PrefName.ClearinghouseDefaultEligibility)==0
					&& Prefs.UpdateLong(PrefName.ClearinghouseDefaultEligibility,clearinghouse.ClearinghouseNum)) 
				{
					isInvalid=true;
				}
				if(Prefs.UpdateLong(PrefName.ClearinghouseDefaultMed,clearinghouse.ClearinghouseNum)) {
					isInvalid=true;
				}
			})) {
				return;
			}
			if(isInvalid) {
				DataValid.SetInvalid(InvalidType.Prefs);
			}
			FillGrid();
		}

		private void butEligibility_Click(object sender,EventArgs e) {
			if(gridMain.GetSelectedIndex()==-1){
					MsgBox.Show(this,"Please select a row first.");
					return;
			}
			Clearinghouse clearinghouse=((Clearinghouse[])gridMain.ListGridRows[gridMain.GetSelectedIndex()].Tag)[0];//CLAIMS-MOVE: the row's own (rows may be left out)
			if(!PrefsL.TrySave(() => {
				if(Prefs.UpdateLong(PrefName.ClearinghouseDefaultEligibility,clearinghouse.ClearinghouseNum)) {
					DataValid.SetInvalid(InvalidType.Prefs);
				}
			})) {
				return;
			}
			FillGrid();
		}

		private void checkReceiveReportsService_CheckedChanged(object sender,EventArgs e) {
			if(checkReceiveReportsService.Checked) {
				textReportComputerName.Enabled=false;
				butThisComputer.Enabled=false;
			}
			else {
				textReportComputerName.Enabled=true;
				butThisComputer.Enabled=true;
			}
		}

		private void radioInterval_CheckedChanged(object sender,EventArgs e) {
			if(radioInterval.Checked) {
				labelReportheckUnits.Enabled=true;
				textReportCheckInterval.Enabled=true;
				textReportCheckTime.Text="";
				textReportCheckTime.Enabled=false;
				textReportCheckTime.ClearError();
				return;
			}
			labelReportheckUnits.Enabled=false;
			textReportCheckInterval.Text="";
			textReportCheckInterval.Enabled=false;
			textReportCheckTime.Enabled=true;
		}

		private void butThisComputer_Click(object sender,EventArgs e) {
			textReportComputerName.Text=Dns.GetHostName();
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(textReportComputerName.Text.Trim().ToLower()=="localhost" || textReportComputerName.Text.Trim()=="127.0.0.1") {
				MsgBox.Show(this,"Computer name to fetch new reports from cannot be localhost or 127.0.0.1 or any other loopback address.");
				return;
			}
			int reportCheckIntervalMinuteCount=0;
			try {
				reportCheckIntervalMinuteCount=PIn.Int(textReportCheckInterval.Text);//blank=0
			}
			catch {
				MsgBox.Show(this,"Please fix the check interval field.");
				return;
			}
			if(textReportCheckInterval.Enabled && (reportCheckIntervalMinuteCount<5 || reportCheckIntervalMinuteCount>60)) {
				MsgBox.Show(this,"Report check interval must be between 5 and 60 inclusive.");
				return;
			}
			if(radioTime.Checked && (textReportCheckTime.Text=="" || !textReportCheckTime.IsValid())) {
				MsgBox.Show(this,"Please enter a time to receive reports.");
				return;
			}
			bool doRestartToShowChanges=false;
			bool doInvalidateCache=false;
			if(!PrefsL.TrySave(_prefsShown,() => {//MA-ROUTE-PREFS: one request
				if(Prefs.UpdateString(PrefName.ClaimReportComputerName,textReportComputerName.Text)) {
					doRestartToShowChanges=true;
					//No point in invalidating prefs since this only affects a workstation on startup.
				}
				if(Prefs.UpdateInt(PrefName.ClaimReportReceiveInterval,reportCheckIntervalMinuteCount)) {
					doInvalidateCache=true;
				}
				if(radioTime.Checked) {
					DateTime timeReceive=PIn.DateT(textReportCheckTime.Text);
					if(PrefEdits.GetTimeText(PrefC.GetDateT(PrefName.ClaimReportReceiveTime))!=PrefEdits.GetTimeText(timeReceive)//only the time counts: the stored date is the day it was saved
						&& Prefs.UpdateDateT(PrefName.ClaimReportReceiveTime,timeReceive))
					{
						doInvalidateCache=true;
					}
				}
				else if(textReportCheckTime.Text=="" && Prefs.UpdateDateT(PrefName.ClaimReportReceiveTime,DateTime.MinValue)) {
					doInvalidateCache=true;
				}
				if(Prefs.UpdateBool(PrefName.ClaimReportReceivedByService,checkReceiveReportsService.Checked)) {
					doInvalidateCache=true;//the other computers read it anew, also when it is turned off
					if(!checkReceiveReportsService.Checked) {
						doRestartToShowChanges=true;
					}
				}
			})) {
				return;
			}
			if(doRestartToShowChanges) {
				MsgBox.Show(this,"You will need to restart the program for changes to take effect.");
			}
			if(doInvalidateCache) {
				DataValid.SetInvalid(InvalidType.Prefs);
			}
			if(!SaveGroupClaims()) {
				return;
			}
			Close();
		}

		private void FormClearinghouses_Closing(object sender, System.ComponentModel.CancelEventArgs e) {
			if(_isReadFailed) {
				return;
			}
			if(PrefC.GetLong(PrefName.ClearinghouseDefaultDent)==0){
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"A default clearinghouse should be set. Continue anyway?")){
					e.Cancel=true;
					return;
				}
			}
			if(_listHasChanged) {
				//update all computers including this one:
				InsuranceL.SetInvalid(InvalidType.ClearHouses);  //This needs to be done before the cache calls below.
			}
			//validate that the default dental clearinghouse is not type mismatched.
			Clearinghouse clearinghouseDent=Clearinghouses.GetClearinghouse(PrefC.GetLong(PrefName.ClearinghouseDefaultDent));
			if(clearinghouseDent!=null) {
				if(clearinghouseDent.Eformat==ElectronicClaimFormat.x837_5010_med_inst) {//mismatch
					if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"The default dental clearinghouse should be set to a dental e-claim format.  Continue anyway?")) {
						e.Cancel=true;
						return;
					}
				}
			}
			//validate medical clearinghouse
			Clearinghouse clearinghouseMed=Clearinghouses.GetClearinghouse(PrefC.GetLong(PrefName.ClearinghouseDefaultMed));
			if(clearinghouseMed!=null) {
				if(clearinghouseMed.Eformat!=ElectronicClaimFormat.x837_5010_med_inst) {//mismatch
					if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"The default medical clearinghouse should be set to a med/inst e-claim format.  Continue anyway?")) {
						e.Cancel=true;
						return;
					}
				}
			}
		}

		private void comboClinic_SelectionChangeCommitted(object sender,EventArgs e) {
			FillGrid();
		}

	}
}