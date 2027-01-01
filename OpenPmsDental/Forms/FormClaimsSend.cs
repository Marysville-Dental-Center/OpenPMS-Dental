using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;
using OpenPmsDentalBusiness.VendorDirect.DentalXChange;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormClaimsSend:FormODBase {
		///<summary>The pictures of the window's toolbar ImageList by index (UI-9b-4, docs/port-notes/UI-9b.md, section 5): the purposes of today's ImageIndex pictures in their order, as icons (ToolBarOD.SetImageListIcons), so a plug-in's button set by ImageIndex still shows the same purpose.</summary>
		public static readonly EnumIcons[] ArrayIconsImageList=new EnumIcons[] { EnumIcons.Preview,EnumIcons.NewDocument,EnumIcons.Print,EnumIcons.Complete,EnumIcons.Send,EnumIcons.DocumentText,EnumIcons.Label };
		///<summary>Open Dental 25.2: the latest XConnect validation of each claim validated in this window, by ClaimNum.</summary>
		private Dictionary<long,XConnectValidationResult> _dictXConnectResults=new Dictionary<long,XConnectValidationResult>();
		///<summary>The text ValidateClaims added to a claim's Missing Info for XConnect errors, so it can come off again when the problems are
		///resolved in the Claim Validation window.</summary>
		private Dictionary<long,string> _dictXConnectMissingData=new Dictionary<long,string>();
		///<summary>CLAIM-ENCLOSURES-2: the validated claims whose attachments are set to By Mail although the payer takes them electronically (the
		///OpenPMS API's payer list). Send asks before it sends them.</summary>
		private HashSet<long> _hashSetClaimNumsByMailToElectronic=new HashSet<long>();
		///<summary>The list of all claims regardless of any filters.  Filled on load.  Make sure to update this list with any updates (e.g. after validating claims)</summary>
		private ClaimSendQueueItem[] _claimSendQueueItemArrayQueueAll;
		///<summary></summary>
		public long GotoPatNum;
		///<summary></summary>
		public long GotoClaimNum;
		private DataTable _tableHistory;
		private int _pagesPrinted;
		private bool _isMouseDownOnSplitter;
		private int _ySplitterOriginal;
		private int _yMouseOriginal;
		private bool _isHeadingPrinted;
		private int _heightHeadingPrint;
		private List<EtransType> _listEtransTypes;
		//private ContextMenu contextMenuHist;
		private List<Clinic> _listClinics;
		///<summary>Represents the number of unsent claims per clinic. This is a 1:1 list with _listClinics.</summary>
		private List<int> _listNumberOfClaims;
		private List<Clearinghouse> _listClearinghouses;
		private List<Def> _listDefsClaimCustomTracking;
		///<summary>Index of the Clearinghouse column in the main grid.  Can change depending on if clinics feature is enabled or not.</summary>
		private int clearinghouseIndex=-1;

		private delegate void ToolBarClick();

		///<summary></summary>
		public FormClaimsSend(){
			InitializeComponent();
			ToolBarMain.SetImageListIcons(ArrayIconsImageList);//UI-9b-4: the list of icons
			ToolBarHistory.SetImageListIcons(ArrayIconsImageList);//UI-9b-4: the list of icons
			InitializeLayoutManager();
			//tbQueue.CellDoubleClicked += new OpenPmsDental.ContrTable.CellEventHandler(tbQueue_CellDoubleClicked);
			Lan.F(this);
		}

		private void FormClaimsSend_Load(object sender, System.EventArgs e) {
			Plugins.HookAddCode(this,"FormClaimsSend.FormClaimsSend_Load_start");
			_claimSendQueueItemArrayQueueAll=new ClaimSendQueueItem[0];
			if(!Reads_Open()) {//READS-RD6: the lists come when they are there
				_claimSendQueueItemArrayQueueAll=Claims.GetQueueList(0,0,0);
			}
			_claimSendQueueItemArrayQueueAll.ForEach(x => x.MissingData=ClaimsToSendData.TextNotValidated);
			_listNumberOfClaims=new List<int>();
			contextMenuStatus.Items.Add(Lan.g(this,"Go to Account"),null,new EventHandler(GotoAccount_Clicked));
			LegacySends_AddMenuItems();//LEGACY-SEND: It Went Out and It Did Not Go Out
			ToolStripMenuItem menuItemDeleteClaim=new ToolStripMenuItem();
			menuItemDeleteClaim.Name="menuItemDeleteClaim";
			menuItemDeleteClaim.Text=Lan.g(this,"Delete Claim");
			menuItemDeleteClaim.Click+=new EventHandler(menuItemDeleteClaim_Click);
			contextMenuStatus.Items.Add(menuItemDeleteClaim);
			contextMenuStatus.Opening+=MenuItemPopup;
			gridMain.ContextMenuStrip=contextMenuStatus;
			gridMain.DoAddGridItemsToContextMenuStrip=true;
			gridHistory.ContextMenuStrip=contextMenuHistory;
			gridHistory.DoAddGridItemsToContextMenuStrip=true;
			_listClearinghouses=Clearinghouses.GetDeepCopy(true);
			for(int i=0;i<_listClearinghouses.Count;i++){
				contextMenuEclaims.Items.Add(_listClearinghouses[i].Description,null,new EventHandler(menuItemClearinghouse_Click));
			}
			LayoutToolBars();
			if(!PrefC.HasClinicsEnabled) {
				comboClinic.Visible=false;
				labelClinic.Visible=false;
				butNextUnsent.Visible=false;
			}
			else {
				_listClinics=Clinics.GetForUserod(Security.CurUser);
			}
			comboCustomTracking.Items.Add(Lan.g(this,"all"));
			comboCustomTracking.SelectedIndex=0;
			_listDefsClaimCustomTracking=Defs.GetDefsForCategory(DefCat.ClaimCustomTracking,true);
			if(_listDefsClaimCustomTracking.Count==0){
				labelCustomTracking.Visible=false;
				comboCustomTracking.Visible=false;
			}
			else{
				for(int i=0;i<_listDefsClaimCustomTracking.Count;i++) {
					comboCustomTracking.Items.Add(_listDefsClaimCustomTracking[i].ItemName);
				}
			}
			if(!IsReadThroughApi) {//else behind the list (Reads_AfterOpening)
				RetrieveReports();
			}
			FillGrid(isRefreshRequired:false);//no need to refresh, we just got the list from the db (_arrayQueueAll above)
			//Validate all claims if the preference is enabled.
			if(!IsReadThroughApi && PrefC.GetBool(PrefName.ClaimsSendWindowValidatesOnLoad)) {
				//This can be very slow if there are lots of claims to validate.
				ValidateClaims(_claimSendQueueItemArrayQueueAll.ToList());
			}
			dateRangePicker.SetDateTimeFrom(DateTime.Today.AddDays(-7));
			dateRangePicker.SetDateTimeTo(DateTime.Today);
			_listEtransTypes=new List<EtransType>();
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				_listEtransTypes.Add(EtransType.ClaimPrinted);
				_listEtransTypes.Add(EtransType.Claim_CA);
				_listEtransTypes.Add(EtransType.Claim_Ren);
				_listEtransTypes.Add(EtransType.Eligibility_CA);
				_listEtransTypes.Add(EtransType.ClaimReversal_CA);
				_listEtransTypes.Add(EtransType.Predeterm_CA);
				_listEtransTypes.Add(EtransType.RequestOutstand_CA);
				_listEtransTypes.Add(EtransType.RequestSumm_CA);
				_listEtransTypes.Add(EtransType.RequestPay_CA);
				_listEtransTypes.Add(EtransType.ClaimCOB_CA);
				_listEtransTypes.Add(EtransType.Claim_Ramq);
				_listEtransTypes.Add(EtransType.TextReport);
				_listEtransTypes.Add(EtransType.ItransNcpl);
			}
			else {//United States
				_listEtransTypes.Add(EtransType.ClaimSent);
				_listEtransTypes.Add(EtransType.ClaimPrinted);
				_listEtransTypes.Add(EtransType.Claim_Ren);
				_listEtransTypes.Add(EtransType.StatusNotify_277);
				_listEtransTypes.Add(EtransType.TextReport);
				_listEtransTypes.Add(EtransType.ERA_835);
				_listEtransTypes.Add(EtransType.Ack_Interchange);
			}
			List<int> listSelectedItems=new List<int>();
			for(int i=0;i<_listEtransTypes.Count;i++) {
				comboHistoryType.Items.Add(_listEtransTypes[i].ToString());
				comboHistoryType.SetSelected(i,true);
			}
			FillHistory();
			SetFilterControlsAndAction(() => FillGrid(isRefreshRequired: false),500,textCarrier,textProv,textProc);
			LegacySends_Init();//LEGACY-SEND: the claims being sent, or that may have gone
		}

		///<summary>The reports that wait with the clearinghouse, when the window is opened.</summary>
		private void RetrieveReports() {
			if(PrefC.RandomKeys && PrefC.HasClinicsEnabled){//using random keys and clinics
				//Does not pull in reports automatically, because they could easily get assigned to the wrong clearinghouse
			}
			else{
				using FormClaimReports formClaimReports=new FormClaimReports(); //the currently selected clinic is what the combobox defaults to.
				formClaimReports.IsAutomaticMode=true;
				formClaimReports.ShowDialog();
			}
		}

		public void FillClinicsList(long claimCustomTrackingNum) {//Not using ComboBoxClinicPicker due to adding number of unsent clinics to label of each item
			comboClinic.IncludeAll=true;
			List<Clinic> listClinicsPrevious=new List<Clinic>();
			if(comboClinic.GetListSelected<Clinic>().Count!=0) {//Only 0 the first time this method is run.
				listClinicsPrevious=comboClinic.GetListSelected<Clinic>();
			}
			comboClinic.Items.Clear();
			_listNumberOfClaims.Clear();
			if(!Security.CurUser.ClinicIsRestricted) {
				Clinic clinicUnassigned=new Clinic();
				clinicUnassigned.Abbr=Lan.g(this,"Unassigned/Default");
				clinicUnassigned.ClinicNum=0;
				comboClinic.Items.Add(clinicUnassigned.Abbr,clinicUnassigned);
				comboClinic.SetSelectedKey<Clinic>(clinicUnassigned.ClinicNum,x=>x.ClinicNum,x=>clinicUnassigned.Abbr);
			}
			for(int i=0;i<_listClinics.Count;i++) {
				int countClaims=0;
				for(int j=0;j<_claimSendQueueItemArrayQueueAll.Length;j++) {
					if(_claimSendQueueItemArrayQueueAll[j].ClinicNum!=_listClinics[i].ClinicNum) {
						continue;
					}
					if(claimCustomTrackingNum==0 || _claimSendQueueItemArrayQueueAll[j].CustomTracking==claimCustomTrackingNum) {
						countClaims+=1;
					}
				}
				_listNumberOfClaims.Add(countClaims);
				string strClinicWithCount=_listClinics[i].Abbr+"  ("+countClaims+")";
				comboClinic.Items.Add(strClinicWithCount,_listClinics[i]);
				if(_listClinics[i].ClinicNum==Clinics.ClinicNum) {
					comboClinic.SetSelectedKey<Clinic>(Clinics.ClinicNum,x=>x.ClinicNum,x=>strClinicWithCount);
				}
			}
			List<int> listSelectedIndices=new List<int>();
			List<long> listClinicNumOptions=comboClinic.Items.GetAll<Clinic>().Select(x=>x.ClinicNum).ToList();
			for(int i=0;i<listClinicsPrevious.Count;i++) {
				int selectedClinicIndex=listClinicNumOptions.IndexOf(listClinicsPrevious[i].ClinicNum);
				if(selectedClinicIndex!=-1) {
					listSelectedIndices.Add(selectedClinicIndex);
				}
			}
			if(listSelectedIndices.Count > 0) {
				comboClinic.SelectedIndices=listSelectedIndices;
			}
		}

		///<summary></summary>
		///<summary>CH-MAIL: the one clinic the grid shows, when clinics are on; null when they are off or the grid shows more than one.</summary>
		private long? GetClinicNumShown() {
			if(!PrefC.HasClinicsEnabled) {
				return null;
			}
			List<Clinic> listClinicsSelected=comboClinic.GetListSelected<Clinic>();
			if(listClinicsSelected.Count!=1 || listClinicsSelected[0].ClinicNum<=0) {
				return null;
			}
			return listClinicsSelected[0].ClinicNum;
		}

		public void LayoutToolBars(){
			ToolBarMain.Buttons.Clear();
			ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Preview"),EnumIcons.Preview,Lan.g(this,"Preview the Selected Claim"),"Preview"));
			ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Blank"),EnumIcons.NewDocument,Lan.g(this,"Print a Blank Claim Form"),"Blank"));
			ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Print"),EnumIcons.Print,Lan.g(this,"Print Selected Claims"),"Print"));
			ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Labels"),EnumIcons.Label,Lan.g(this,"Print Single Labels"),"Labels"));
			/*ToolBarMain.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			ODToolBarButton button=new ODToolBarButton(Lan.g(this,"Change Status"),-1,Lan.g(this,"Changes Status of Selected Claims"),"Status");
			button.Style=ODToolBarButtonStyle.DropDownButton;
			button.ContextMenuStripDropDown=contextMenuStatus;
			ToolBarMain.Buttons.Add(button);*/
			ToolBarMain.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			ODToolBarButton button=new ODToolBarButton(Lan.g(this,"Send E-Claims"),EnumIcons.Send,Lan.g(this,"Send claims Electronically"),"Eclaims");
			button.Style=ODToolBarButtonStyle.DropDownButton;
			button.ContextMenuStripDropDown=contextMenuEclaims;
			ToolBarMain.Buttons.Add(button);
			ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Validate Claims"),-1,Lan.g(this,"Refresh and Validate Selected Claims"),"Validate"));
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Outstanding"),-1,Lan.g(this,"Get Outstanding Transactions"),"Outstanding"));
				ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Payment Rec"),-1,Lan.g(this,"Get Payment Reconciliation Transactions"),"PayRec"));
				//ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Summary Rec"),-1,Lan.g(this,"Get Summary Reconciliation Transactions"),"SummaryRec"));
			}
			else {
				ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Get Reports"),EnumIcons.DocumentText,Lan.g(this,"Get Reports from Other Clearinghouses"),"Reports"));
			}
			//HELD-CLAIMS (docs/specs/held-claims.md) and CH-MAIL: the claims the OpenPMS API holds for staff to send or mail
			ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Claims to Send"),-1,Lan.g(this,"Claims Waiting for Staff to Send Them"),"ClaimsToSend"));
			ToolBarMain.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Refresh"),-1,Lan.g(this,"Refresh the Grid"),"Refresh"));
			ToolBarMain.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Procs Not Billed"),-1,"","ProcsNotBilled"));
			ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Close"),-1,"","Close"));
			/*ArrayList toolButItems=ToolButItems.GetForToolBar(ToolBarsAvail.ClaimsSend);
			for(int i=0;i<toolButItems.Count;i++){
				ToolBarMain.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
				ToolBarMain.Buttons.Add(new ODToolBarButton(((ToolButItem)toolButItems[i]).ButtonText
					,-1,"",((ToolButItem)toolButItems[i]).ProgramNum));
			}*/
			ToolBarMain.Invalidate();
			ToolBarHistory.Buttons.Clear();
			ToolBarHistory.Buttons.Add(new ODToolBarButton(Lan.g(this,"Refresh"),-1,Lan.g(this,"Refresh this list."),"Refresh"));
			ToolBarHistory.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			ToolBarHistory.Buttons.Add(new ODToolBarButton(Lan.g(this,"Undo"),-1,
				Lan.g(this,"Change the status of claims back to 'Waiting'."),"Undo"));
			ToolBarHistory.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			ToolBarHistory.Buttons.Add(new ODToolBarButton(Lan.g(this,"Print List"),EnumIcons.Print,
				Lan.g(this,"Print history list."),"PrintList"));
			ToolBarHistory.Buttons.Add(new ODToolBarButton(Lan.g(this,"Outstanding Claims"),-1,"","OutstandingClaims"));
			//if(ODBuild.IsDebug()) {
			//	ToolBarHistory.Buttons.Add(new ODToolBarButton(Lan.g(this,"Print Item"),EnumIcons.Print,
			//		Lan.g(this,"For debugging, this will simply display the first item in the list."),"PrintItem"));
			//}
			//else {
			//	ToolBarHistory.Buttons.Add(new ODToolBarButton(Lan.g(this,"Print Item"),EnumIcons.Print,
			//		Lan.g(this,"Print one item from the list."),"PrintItem"));
			//}
			ToolBarHistory.Invalidate();
		}

		private void MenuItemPopup(object sender,EventArgs e) {
			ToolStripMenuItem menuItemDeleteClaim=gridMain.ContextMenuStrip.Items.OfType<ToolStripMenuItem>().FirstOrDefault(x => x.Name=="menuItemDeleteClaim");
			menuItemDeleteClaim.Enabled=Security.IsAuthorized(EnumPermType.ClaimDelete,true);
			if(gridMain.SelectedTags<ClaimSendQueueItem>().Count==1
				&& gridMain.SelectedTag<ClaimSendQueueItem>().MissingData.Contains(Eclaims.GetNoProceduresOnClaimMessage()))
			{
				menuItemDeleteClaim.Visible=true;
			}
			else {
				menuItemDeleteClaim.Visible=false;
			}
			LegacySends_MenuPopup();
		}

		private void menuItemDeleteClaim_Click(object sender,EventArgs e) {
			ClaimSendQueueItem claimSendQueueItem=gridMain.SelectedTag<ClaimSendQueueItem>();
			if(claimSendQueueItem==null) {
				return;
			}
			if(claimSendQueueItem.ProcedureCodeString=="") {
				if(!TryReadToDelete(claimSendQueueItem.ClaimNum,out Claim claim,out List<ClaimProc> listClaimProcs)) {
					return;
				}
				if(listClaimProcs.Any(x => ClaimProcs.GetInsPaidStatuses().Contains(x.Status))) {
					MsgBox.Show(this,"Cannot delete, there are claim procedures attached to this claim.");
					return;
				}
				//25.2: a preauthorization's attached EOBs are deleted first. False: refused, cancelled or failed, and the claim stays.
				if(!ClaimL.TryDeletePreAuthEobs(claim)) {
					return;
				}
				if(DeleteClaimRouted(claim)) {
					FillGrid();
					return;
				}
				ClaimProcs.DeleteMany(listClaimProcs);
				List<long> listEtrans835AttachNums=Etrans835Attaches.GetForClaimNums(claim.ClaimNum).Select(x => x.Etrans835AttachNum).ToList();
				Claims.Delete(claim,listEtrans835AttachNums);
				SecurityLogs.MakeLogEntry(EnumPermType.ClaimDelete,claim.PatNum,RecordReferenceText.Of(RecordKind.Patient,claim.PatNum)
					+", "+Lan.g(this,"Date Entry")+": "+claim.SecDateEntry.ToShortDateString()
					+", "+Lan.g(this,"Date of Service")+": "+claim.DateService.ToShortDateString(),
					claimSendQueueItem.ClaimNum,claim.SecDateTEdit);
				FillGrid();
			}
			else {
				MsgBox.Show(this,"Cannot delete, there are procedures attached to this claim.");
			}
		}


		private void GotoAccount_Clicked(object sender, System.EventArgs e){
			//accessed by right clicking
			if(gridMain.SelectedTags<ClaimSendQueueItem>().Count!=1) {
				MsgBox.Show(this,"Please select exactly one item first.");
				return;
			}
			ODEvent.Fire(ODEventType.FormClaimSend_GoTo,gridMain.SelectedTags<ClaimSendQueueItem>().First());
			SendToBack();
		}

		private void menuItemClearinghouse_Click(object sender, System.EventArgs e){
			if(!Reads_CanUseClaims()) {
				return;
			}
			ToolStripMenuItem menuitem=(ToolStripMenuItem)sender;
			SendEclaimsToClearinghouse(_listClearinghouses[contextMenuEclaims.Items.IndexOf(menuitem)].ClearinghouseNum);
		}

		private void FillGrid(bool rememberSelection=false,bool isRefreshRequired=true) {
			if(PrefC.HasClinicsEnabled) {
				long claimCustomTrackingNum=0;
				if(comboCustomTracking.SelectedIndex!=0) {
					claimCustomTrackingNum=Defs.GetDefsForCategory(DefCat.ClaimCustomTracking,true)[comboCustomTracking.SelectedIndex-1].DefNum;
				}
				FillClinicsList(claimCustomTrackingNum);
			}
			int oldScrollValue=0;
			List<long> listOldSelectedClaimNums=new List<long>();
			if(rememberSelection) {
				oldScrollValue=gridMain.ScrollValue;
				for(int i=0;i<gridMain.SelectedTags<ClaimSendQueueItem>().Count;i++) {
					listOldSelectedClaimNums.Add(gridMain.SelectedTags<ClaimSendQueueItem>()[i].ClaimNum);
				}
			}
			if(isRefreshRequired && IsReadThroughApi) {
				Reads_AskClaims();//what is there now is shown until the answer is there
			}
			else if(isRefreshRequired) {
				ClaimSendQueueItem[] claimSendQueueItemArray=Claims.GetQueueList(0,0,0);//Get fresh new "all" list from db.
				for(int i=0;i<claimSendQueueItemArray.Length;i++) {
					//If any data in the new list needs to be refreshed because something changed, refresh it.
					//At this point, _arrayQueueAll is the old list of all claims.
					for(int j=0;j<_claimSendQueueItemArrayQueueAll.Length;j++) {//Go through the old list of all claims.
						if(claimSendQueueItemArray[i].ClaimNum==_claimSendQueueItemArrayQueueAll[j].ClaimNum) {//The same claim is in both the old and new "all" lists.
							if(!string.IsNullOrEmpty(claimSendQueueItemArray[i].Warnings)
								&& !(_claimSendQueueItemArrayQueueAll[j].Warnings??"").Contains(claimSendQueueItemArray[i].Warnings))
							{
								//LEGACY-SEND: from the database, a claim that may have been sent (UnconfirmedSends): shown at once, also on a row kept from before.
								_claimSendQueueItemArrayQueueAll[j].Warnings=claimSendQueueItemArray[i].Warnings
									+(string.IsNullOrEmpty(_claimSendQueueItemArrayQueueAll[j].Warnings) ? "" : ", "+_claimSendQueueItemArrayQueueAll[j].Warnings);
							}
							claimSendQueueItemArray[i]=_claimSendQueueItemArrayQueueAll[j];//Keep the same exact queue item as before so we can maintain the MissingData, etc.
						}
					}
					if(claimSendQueueItemArray[i].MissingData==null) {//Can only be null if the claim was not in the old "all" list.  For example when undo.
						claimSendQueueItemArray[i].MissingData=ClaimsToSendData.TextNotValidated;
					}
				}
				_claimSendQueueItemArrayQueueAll=claimSendQueueItemArray;
				LegacySends_RequestRead();
			}
			//Get filtered list from list all
			ClaimSendQueueItem[] claimSendQueueItemArrayFiltered=GetListQueueFiltered();//We update the class wide variable because it is used in double clicking and other events.
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableQueue","DateService"),75,HorizontalAlignment.Center);//new column
			col.SortingStrategy=GridSortingStrategy.DateParse;
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableQueue","Patient Name"),120);//was 190
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableQueue","Carrier Name"),180);//was 220, before that was 100 but was too small.  In Insurance Plans window is 140.
			gridMain.Columns.Add(col);
			if(PrefC.HasClinicsEnabled) {
				col=new GridColumn(Lan.g("TableQueue","Clinic"),80);
				gridMain.Columns.Add(col);
			}
			col=new GridColumn(Lan.g("TableQueue","Provider"),55);//Just large enough to show the title
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableQueue","M/D"),32);//Just large enough to hold 4 characters (see below)
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableQueue","Clearinghouse"),88);//Just large enough for the title
			gridMain.Columns.Add(col);
			clearinghouseIndex=gridMain.Columns.Count-1;
			col=new GridColumn(Lan.g("TableQueue","Warnings"),120);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableQueue","Missing Info"),280);//was 300, reduced to fit Ordinal.
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableQueue","Ordinal"),50);//Just large enough for the title.
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableQueue","ProcCodes"),120){ IsWidthDynamic=true };
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<claimSendQueueItemArrayFiltered.Length;i++) {
				row=new GridRow();
				row.Cells.Add(claimSendQueueItemArrayFiltered[i].DateService.ToShortDateString());
				row.Cells.Add(claimSendQueueItemArrayFiltered[i].PatName);
				row.Cells.Add(claimSendQueueItemArrayFiltered[i].Carrier);
				if(PrefC.HasClinicsEnabled) {
					row.Cells.Add(Clinics.GetAbbr(claimSendQueueItemArrayFiltered[i].ClinicNum));
				}
				row.Cells.Add(Providers.GetAbbr(claimSendQueueItemArrayFiltered[i].ProvTreat));
				switch(claimSendQueueItemArrayFiltered[i].MedType){
					case EnumClaimMedType.Dental:
						row.Cells.Add("Dent");
						break;
					case EnumClaimMedType.Medical:
						row.Cells.Add("Med");
						break;
					case EnumClaimMedType.Institutional:
						row.Cells.Add("Inst");
						break;
				}
				if(!claimSendQueueItemArrayFiltered[i].CanSendElect) {
					(string warnings,string missingInfo)=LegacySends_GetCells(claimSendQueueItemArrayFiltered[i].ClaimNum,"","");
					row.Cells.Add("Paper");
					row.Cells.Add(warnings);
					row.Cells.Add(missingInfo);
				}
				else{
					row.Cells.Add(ClearinghouseL.GetDescript(claimSendQueueItemArrayFiltered[i].ClearinghouseNum));
					if(claimSendQueueItemArrayFiltered[i].MissingData.Contains(Eclaims.GetNoProceduresOnClaimMessage()) && !claimSendQueueItemArrayFiltered[i].MissingData.Contains("and delete this one")) {
						string deleteString=" and delete this one";
						int insertPosition=claimSendQueueItemArrayFiltered[i].MissingData.IndexOf(Eclaims.GetNoProceduresOnClaimMessage())+Eclaims.GetNoProceduresOnClaimMessage().Length;
						claimSendQueueItemArrayFiltered[i].MissingData=claimSendQueueItemArrayFiltered[i].MissingData.Insert(insertPosition,deleteString);
					}
					(string warnings,string missingInfo)=LegacySends_GetCells(claimSendQueueItemArrayFiltered[i].ClaimNum,claimSendQueueItemArrayFiltered[i].Warnings,
						ClaimFormat4010.GetMissingInfo(Clearinghouses.GetClearinghouse(claimSendQueueItemArrayFiltered[i].ClearinghouseNum),claimSendQueueItemArrayFiltered[i].MissingData));
					row.Cells.Add(warnings);
					row.Cells.Add(missingInfo);
				}
				row.Cells.Add(claimSendQueueItemArrayFiltered[i].Ordinal.ToString());
				row.Cells.Add(claimSendQueueItemArrayFiltered[i].ProcedureCodeString);
				row.Tag=claimSendQueueItemArrayFiltered[i].Copy();
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
			gridMain.ScrollValue=oldScrollValue;
			for(int i=0;i<gridMain.ListGridRows.Count;i++) {
				if(listOldSelectedClaimNums.Contains(((ClaimSendQueueItem)gridMain.ListGridRows[i].Tag).ClaimNum)) {
					gridMain.SetSelected(i,true);//select row
				}
			}
		}

		private void comboHistoryType_SelectionChangeCommitted(object sender,EventArgs e) {
			FillHistory();
		}

		///<summary>Returns a list of claim send queue items based on the filters.</summary>
		private ClaimSendQueueItem[] GetListQueueFiltered() {
			List<long> listClinicNums=new List<long>();
			long customTrackingNum=0;
			if(PrefC.HasClinicsEnabled) {
				listClinicNums=comboClinic.GetListSelected<Clinic>().Select(x => x.ClinicNum).ToList();
				if(comboClinic.IsAllSelected) {
					listClinicNums.Add(0);//claims without a clinic, for everybody (owner, 2026-12-27)
				}
			}
			if(comboCustomTracking.SelectedIndex!=0) {
				customTrackingNum=_listDefsClaimCustomTracking[comboCustomTracking.SelectedIndex-1].DefNum;
			}
			List<ClaimSendQueueItem> listClaimSendQueueItems=new List<ClaimSendQueueItem>();
			listClaimSendQueueItems.AddRange(_claimSendQueueItemArrayQueueAll);
			//Remove any non-matches
			//Creating a subset of listClaimSend with all entries c such that c.ClinicNum==clinicNum
			if(PrefC.HasClinicsEnabled) {//Filter by clinic only when clinics are enabled.
				listClaimSendQueueItems=listClaimSendQueueItems.FindAll(c => Clinics.IsInClinics(c.ClinicNum,listClinicNums));
			}
			if(customTrackingNum>0) {
				//Creating a subset of listClaimSend with all entries c such that c.CustomTracking==customTracking
				listClaimSendQueueItems=listClaimSendQueueItems.FindAll(c => c.CustomTracking==customTrackingNum);
			}
			//Carrier
			if(!string.IsNullOrWhiteSpace(textCarrier.Text)) {
				listClaimSendQueueItems.RemoveAll(x => !x.Carrier.ToLower().Trim().Contains(textCarrier.Text.ToLower().Trim()));
			}
			//Provider
			if(!string.IsNullOrWhiteSpace(textProv.Text)) {
				listClaimSendQueueItems.RemoveAll(x => !Providers.GetAbbr(x.ProvTreat).ToLower().Trim().Contains(textProv.Text.ToLower().Trim()));
			}
			//Procedure
			if(!string.IsNullOrWhiteSpace(textProc.Text)) {
				listClaimSendQueueItems.RemoveAll(x => !x.ProcedureCodeString.ToLower().Trim().Contains(textProc.Text.ToLower().Trim()));
			}
			return listClaimSendQueueItems.ToArray();
		}

		private void gridMain_CellDoubleClick(object sender, ODGridClickEventArgs e){
			int selected=e.Row;
			using FormClaimPrint formClaimPrint=new FormClaimPrint();
			formClaimPrint.PatNum=((ClaimSendQueueItem)gridMain.ListGridRows[selected].Tag).PatNum;
			formClaimPrint.ClaimNum=((ClaimSendQueueItem)gridMain.ListGridRows[selected].Tag).ClaimNum;
			formClaimPrint.DateService=((ClaimSendQueueItem)gridMain.ListGridRows[selected].Tag).DateService;
			formClaimPrint.DoPrintImmediately=false;
			formClaimPrint.ShowDialog();
			if(formClaimPrint.WasSent && Claims.ReceiveAsNoPaymentIfNeeded(formClaimPrint.ClaimNum)) {
				ClaimL.PromptForPrimaryOrSecondaryClaim(ClaimProcs.RefreshForClaim(formClaimPrint.ClaimNum));
			}
			FillGrid(rememberSelection:true);//the same claim: when it left the list, none
			FillHistory();
		}

		private void ToolBarMain_ButtonClick(object sender, OpenPmsDental.UI.ODToolBarButtonClickEventArgs e) {
			ToolBarClick toolBarClick;
			if(e.Button.Tag.ToString().In("Preview","Print","Labels","Eclaims","Validate") && !Reads_CanUseClaims()) {
				return;
			}
			switch(e.Button.Tag.ToString()){
				case "Preview":
					toolBarButPreview_Click();
					break;
				case "Blank":
					//The reason we are using a delegate and BeginInvoke() is because of a Microsoft bug that causes the Print Dialog window to not be in focus			
					//when it comes from a toolbar click.
					//https://social.msdn.microsoft.com/Forums/windows/en-US/681a50b4-4ae3-407a-a747-87fb3eb427fd/first-mouse-click-after-showdialog-hits-the-parent-form?forum=winforms
					toolBarClick=toolBarButBlank_Click;
					this.BeginInvoke(toolBarClick);
					break;
				case "Print":
					toolBarClick=toolBarButPrint_Click;
					this.BeginInvoke(toolBarClick);
					break;
				case "Labels":
					toolBarClick=toolBarButLabels_Click;
					this.BeginInvoke(toolBarClick);
					break;
				case "Eclaims":
					SendEclaimsToClearinghouse(0);
					break;
				case "Validate":
					toolBarButValidate_Click();
					break;
				case "Reports":
					toolBarButReports_Click();
					break;
				case "ClaimsToSend":
					using(FormClaimsHeld formClaimsHeld=new FormClaimsHeld()) {
						formClaimsHeld.ClinicNum=GetClinicNumShown();//CH-MAIL: To mail shows the clinic Insurance Claims shows
						formClaimsHeld.ShowDialog();
					}
					break;
				case "Outstanding":
					toolBarButOutstanding_Click();
					break;
				case "PayRec":
					toolBarButPayRec_Click();
					break;
				case "SummaryRec":
					toolBarButSummaryRec_Click();
					break;
				case "Refresh":
					toolBarButRefresh_Click();
					break;
				case "ProcsNotBilled":
					if(!FormReportsMore.IsAuthorizedForReport(DisplayReports.ReportNames.ProcNotBilledIns)) {
						break;
					}
					FormRpProcNotBilledIns formRpProcNotBilledIns=new FormRpProcNotBilledIns(this);
					formRpProcNotBilledIns.OnPostClaimCreation+=() => RefreshClaimsGrid();//Refresh grid to show any newly created claims.
					formRpProcNotBilledIns.FormClosed+=(s,ea) => { ODEvent.Fired-=formProcNotBilled_GoToChanged; };
					ODEvent.Fired+=formProcNotBilled_GoToChanged;
					formRpProcNotBilledIns.Show();//FormProcSend has a GoTo option and is shown as a non-modal window.
					formRpProcNotBilledIns.BringToFront();
					break;
				case "Close":
					Close();
					break;
			}
		}

		///<summary>Used to fill the grid from extrenal places that spawn FormClaimsSend.</summary>
		public void RefreshClaimsGrid() {
			FillGrid();
		}

		private void formProcNotBilled_GoToChanged(ODEventArgs e) {
			if(e.EventType!=ODEventType.FormProcNotBilled_GoTo) {
				return;
			}
			Patient patient=Patients.GetPat((long)e.Tag);
			GlobalFormOpenDental.PatientSelected(patient,false);
			GlobalFormOpenDental.GoToModule(EnumModuleType.Account,patNum:(long)e.Tag);
		}

		private void toolBarButPreview_Click(){
			using FormClaimPrint formClaimPrint=new FormClaimPrint();
			if(gridMain.SelectedTags<ClaimSendQueueItem>().Count==0){
				MessageBox.Show(Lan.g(this,"Please select a claim first."));
				return;
			}
			if(gridMain.SelectedTags<ClaimSendQueueItem>().Count>1){
				MessageBox.Show(Lan.g(this,"Please select only one claim."));
				return;
			}
			formClaimPrint.PatNum=gridMain.SelectedTag<ClaimSendQueueItem>().PatNum;
			formClaimPrint.ClaimNum=gridMain.SelectedTag<ClaimSendQueueItem>().ClaimNum;
			formClaimPrint.DateService=gridMain.SelectedTag<ClaimSendQueueItem>().DateService;
			formClaimPrint.DoPrintImmediately=false;
			formClaimPrint.ShowDialog();
			if(formClaimPrint.WasSent && Claims.ReceiveAsNoPaymentIfNeeded(formClaimPrint.ClaimNum)) {
				ClaimL.PromptForPrimaryOrSecondaryClaim(ClaimProcs.RefreshForClaim(formClaimPrint.ClaimNum));
			}
			FillGrid();
			FillHistory();
		}

		private void toolBarButBlank_Click(){
			FormClaimPrint formClaimPrint=new FormClaimPrint();
			formClaimPrint.DoPrintBlank=true;
			formClaimPrint.PrintImmediate(PrintedItem.Of(PrintedKind.BlankClaim),PrintSituation.Claim);
		}

		private void SelectClaims(List<long> listClaimNums) {
			for(int i=0;i<gridMain.ListGridRows.Count;i++) {
				gridMain.SetSelected(i,listClaimNums.Contains(((ClaimSendQueueItem)gridMain.ListGridRows[i].Tag).ClaimNum));
			}
		}

		private void toolBarButPrint_Click(){
			FormClaimPrint formClaimPrint=new FormClaimPrint();
			if(gridMain.SelectedTags<ClaimSendQueueItem>().Count==0){
				for(int i=0;i<gridMain.ListGridRows.Count;i++) {
					ClaimSendQueueItem claimSendQueueItem=(ClaimSendQueueItem)gridMain.ListGridRows[i].Tag;
					if((claimSendQueueItem.ClaimStatus=="W" || claimSendQueueItem.ClaimStatus=="P") && !claimSendQueueItem.CanSendElect && !LegacySends_IsOpen(claimSendQueueItem.ClaimNum)){
						gridMain.SetSelected(i,true);
					}
				}
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"No claims were selected.  Print all selected paper claims?")){
					return;
				}
			}
			if((RefreshSelections()?.Count??0)==0) {//a claim that a colleague printed meanwhile is not printed again
				return;
			}
			List<long> listClaimNumsSelected=gridMain.SelectedTags<ClaimSendQueueItem>().Select(x => x.ClaimNum).ToList();
			if(!ClaimL.ConfirmMayBeWithPayer(listClaimNumsSelected,out List<long> listClaimNumsWarned,isOthersStay:true)) {
				if(listClaimNumsWarned.Count>0) {
					SelectClaims(listClaimNumsSelected.Except(listClaimNumsWarned).ToList());
				}
				return;
			}
			if(!FormClaimPrint.TryReadAll(listClaimNumsSelected,out Dictionary<long,ClaimFormFilledIn> dictionaryFilled)) {//READS-RD6
				return;
			}
			bool doUsePrinterSettingsForAll=false;
			bool isFirstIteration=true;
			List<long> listClaimNums=new List<long>();
			ClaimPrintJob claimPrintJob=new ClaimPrintJob();
			bool isStopped=false;
			for(int i=0;i<gridMain.SelectedGridRows.Count;i++) {
				ClaimSendQueueItem claimSendQueueItem=(ClaimSendQueueItem)gridMain.SelectedGridRows[i].Tag;
				formClaimPrint.PatNum=claimSendQueueItem.PatNum;
				formClaimPrint.ClaimNum=claimSendQueueItem.ClaimNum;
				formClaimPrint.ClaimFormCur=null;//so that it will pull from the individual claim or plan.
				formClaimPrint.SetFilledIn(dictionaryFilled);
				if(isFirstIteration && gridMain.SelectedGridRows.Count>1) {
					doUsePrinterSettingsForAll=MsgBox.Show(MsgBoxButtons.YesNo,"Use the same printer settings for all selected claims?");
				}
				if(!formClaimPrint.PrintImmediate(PrintedItem.OfRecord(PrintedKind.MultipleClaims,claimSendQueueItem.ClaimNum,claimSendQueueItem.PatNum),PrintSituation.Claim,
					(doUsePrinterSettingsForAll && !isFirstIteration))) {
					isStopped=true;//those printed before it are finished below
					break;
				}
				if(!claimPrintJob.Mark(claimSendQueueItem.ClaimNum,claimSendQueueItem.ClaimStatus,claimSendQueueItem.PatNum)) {//the paper is out: what is not marked is said below
					isFirstIteration=false;
					continue;
				}
				if(Claims.ReceiveAsNoPaymentIfNeeded(claimSendQueueItem.ClaimNum)) {
					listClaimNums.Add(claimSendQueueItem.ClaimNum);
				}
				isFirstIteration=false;
			}
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaims(listClaimNums);
			ClaimL.PromptForPrimaryOrSecondaryClaim(listClaimProcs);
			_=ClaimPrintL.FollowAsync(claimPrintJob,this);
			FillGrid(rememberSelection:isStopped);
			FillHistory();
		}

		///<summary>Claims of an earlier print were marked as sent meanwhile, or not.</summary>
		public void RefreshAfterPrint() {
			FillGrid(rememberSelection:true);
			FillHistory();
		}

		private void toolBarButLabels_Click(){
			if(gridMain.SelectedTags<ClaimSendQueueItem>().Count==0){
				MessageBox.Show(Lan.g(this,"Please select a claim first."));
				return;
			}
			//PrintDocument pd=new PrintDocument();//only used to pass printerName
			//if(!PrinterL.SetPrinter(pd,PrintSituation.LabelSingle)){
			//	return;
			//}
			//Carrier carrier;
			Claim claim;
			InsPlan insPlan;
			List<long> listCarrierNums=new List<long>();
			for(int i=0;i<gridMain.SelectedGridRows.Count;i++) {
				ClaimSendQueueItem claimSendQueueItem=(ClaimSendQueueItem)gridMain.SelectedGridRows[i].Tag;
				if(IsReadThroughApi) {
					if(claimSendQueueItem.CarrierNum!=0) {
						listCarrierNums.Add(claimSendQueueItem.CarrierNum);
					}
					continue;
				}
				claim=Claims.GetClaim(claimSendQueueItem.ClaimNum);
				insPlan=InsPlans.GetPlan(claim.PlanNum,new List <InsPlan> ());
				listCarrierNums.Add(insPlan.CarrierNum);
			}
			if(listCarrierNums.Count==0) {
				MsgBox.Show(this,"The insurance company of the selected claims no longer exists.");
				return;
			}
			//carrier=Carriers.GetCarrier(plan.CarrierNum);
			//LabelSingle label=new LabelSingle();
			LabelSingle.PrintCarriers(listCarrierNums);//,pd.PrinterSettings.PrinterName)){
			//	return;
			//}
		}

		private void toolBarButValidate_Click() {
			if(gridMain.ListGridRows.Count==0) {
				return;//No unsent claims to validate.
			}
			//If user has not selected anything prompt to validate all otherwise Refresh and validate as normal
			if(gridMain.SelectedTags<ClaimSendQueueItem>().Count==0) {
				if(!MsgBox.Show(MsgBoxButtons.OKCancel,Lan.g(this,"Validate all claims?"))) {//skip validate if cancel
					return;
				}
				gridMain.SetAll(true);
			}
			RefreshAndValidateSelections();
		}

		private void toolBarButRefresh_Click() {
			FillGrid(true);
		}

		///<summary>The selected claims, read again. Those that are not waiting to be sent any more, for example because a colleague sent or printed them since the list was read, leave the
		///list and the selection, with a message. Null: they could not be read, which was said, and nothing may be done with them.</summary>
		private List<ClaimSendQueueItem> RefreshSelections() {
			List<long> listQueueClaimNums=gridMain.SelectedTags<ClaimSendQueueItem>().Select(x => x.ClaimNum).ToList();
			if(listQueueClaimNums.Count==0) {
				return new List<ClaimSendQueueItem>();//without numbers GetQueueList gets all
			}
			if(IsReadThroughApi) {
				return Reads_RefreshSelections(listQueueClaimNums);
			}
			List<ClaimSendQueueItem> listClaimSendQueueItems=Claims.GetQueueList(listQueueClaimNums,0,0).ToList();
			bool isAnyDeleted=listClaimSendQueueItems.Count!=listQueueClaimNums.Count;
			int countNotWaiting=listClaimSendQueueItems.RemoveAll(x => !x.ClaimStatus.In("W","P"));
			if(countNotWaiting>0) {
				MsgBox.Show(this,"WARNING: Some of the selected claims are not waiting to be sent any more.  They were sent, received or held meanwhile, and will be removed from the grid.");
			}
			if(isAnyDeleted) {
				MsgBox.Show(this,"WARNING: One or more claims were deleted from outside this window.  They will be removed from the grid.");
			}
			if(countNotWaiting>0 || isAnyDeleted) {
				FillGrid(true);
			}
			return listClaimSendQueueItems;
		}

		///<summary>Fills grid with updated information, unless only paper claims are selected and all of them still wait. False: they could not be read, which was said.
		///hqClearinghouseNum: the one that was chosen from the menu, 0 for each claim's own.</summary>
		private bool RefreshAndValidateSelections(long hqClearinghouseNum=0) {
			List<ClaimSendQueueItem> listClaimSendQueueItems=RefreshSelections();
			if(listClaimSendQueueItems==null) {
				return false;
			}
			for(int i=0;i<_claimSendQueueItemArrayQueueAll.Length;i++) {
				_claimSendQueueItemArrayQueueAll[i]=listClaimSendQueueItems.Find(x => x.ClaimNum==_claimSendQueueItemArrayQueueAll[i].ClaimNum)??_claimSendQueueItemArrayQueueAll[i];
			}
			if(listClaimSendQueueItems.Count>0) {//At least one claim still waits
				ValidateClaims(listClaimSendQueueItems,hqClearinghouseNum);//Validate refeshed claims, also fills grid
			}
			return true;
		}

		///<Summary>Use clearinghouseNum of 0 to indicate automatic calculation of clearinghouses.</Summary>
		private void SendEclaimsToClearinghouse(long hqClearinghouseNum) {
			if(PrefC.HasClinicsEnabled) {//Clinics is in use
				if(hqClearinghouseNum==0){
					MsgBox.Show(this,"When the Clinics option is enabled, you must use the dropdown list to select the clearinghouse to send to.");
					return;
				}
			}
			Clearinghouse clearinghouseDefault;
			if(hqClearinghouseNum==0){
				clearinghouseDefault=Clearinghouses.GetDefaultDental();
			}
			else{
				clearinghouseDefault=ClearinghouseL.GetClearinghouseHq(hqClearinghouseNum);
			}
			if(clearinghouseDefault!=null && clearinghouseDefault.ISA08=="113504607" && Process.GetProcessesByName("TesiaLink").Length==0){
				if(ODBuild.IsDebug()) {
					if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"TesiaLink is not started.  Create file anyway?")){
						return;
					}
				}
				else{
					MsgBox.Show(this,"Please start TesiaLink first.");
					return;
				}
			}
			if(gridMain.SelectedTags<ClaimSendQueueItem>().Count==0){//if none are selected
				for(int i=0;i<gridMain.ListGridRows.Count;i++) {//loop through all rows
					ClaimSendQueueItem claimSendQueueItem=(ClaimSendQueueItem)gridMain.ListGridRows[i].Tag;
					if(claimSendQueueItem.CanSendElect && !LegacySends_IsOpen(claimSendQueueItem.ClaimNum)) {
						if(hqClearinghouseNum==0) {//they did not use the dropdown list for specific clearinghouse
							//If clearinghouse is zero because they just pushed the button instead of using the dropdown list,
							//then don't check the clearinghouse of each claim.  Just select them if they are electronic.
							gridMain.SetSelected(i,true);
						}
						else {//if they used the dropdown list,
							//then first, try to only select items in the list that match the clearinghouse.
							if(claimSendQueueItem.ClearinghouseNum==hqClearinghouseNum) {
								gridMain.SetSelected(i,true);
							}
						}
					}
				}
				//If they used the dropdown list, and there still aren't any in the list that match the selected clearinghouse
				//then ask user if they want to send all of the electronic ones through this clearinghouse.
				if(hqClearinghouseNum!=0 && gridMain.SelectedTags<ClaimSendQueueItem>().Count==0) {
					//if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Send all e-claims through selected clearinghouse?")) {
					//Redundant. Asks again 30 lines down.
					//	return;
					//}
					for(int i=0;i<gridMain.ListGridRows.Count;i++) {//loop through all filtered rows
						ClaimSendQueueItem queueItem=(ClaimSendQueueItem)gridMain.ListGridRows[i].Tag;
						if(queueItem.CanSendElect && !LegacySends_IsOpen(queueItem.ClaimNum)) {
							gridMain.SetSelected(i,true);//this will include other clearinghouses
						}
					}
				}
				if(gridMain.SelectedTags<ClaimSendQueueItem>().Count==0){//No claims in filtered list
					MsgBox.Show(this,"No claims to send.");
					return;
				}
				if(hqClearinghouseNum!=0) {//if they used the dropdown list to specify clearinghouse
					for(int i=0;i<gridMain.SelectedGridRows.Count;i++) {
						ClaimSendQueueItem claimSendQueueItem=(ClaimSendQueueItem)gridMain.SelectedGridRows[i].Tag;
						Clearinghouse cleainghouserRow=Clearinghouses.GetClearinghouse(claimSendQueueItem.ClearinghouseNum);
						if(clearinghouseDefault.Eformat!=cleainghouserRow.Eformat) {
							MsgBox.Show(this,"The default clearinghouse format does not match the format of the selected clearinghouse.  You may need to change the clearinghouse format.  Or, you may need to add a Payor ID into a clearinghouse.");
							return;
						}
						if(claimSendQueueItem.CanSendElect) {
							//Only change the text to the clearing house name for electronic claims.
							gridMain.SelectedGridRows[i].Cells[clearinghouseIndex].Text=clearinghouseDefault.Description;
						}
					}
					FillGrid(true);
				}
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Send all selected e-claims?")){
					FillGrid();//this changes back any clearinghouse descriptions that we changed manually.
					return;
				}
			}
			else {//some rows were manually selected by the user
				if(!LegacySends_CanSendSelected()) {
					return;
				}
				if(hqClearinghouseNum!=0) {//if they used the dropdown list to specify clearinghouse
					for(int i=0;i<gridMain.SelectedGridRows.Count;i++) {
						ClaimSendQueueItem claimSendQueueItem=(ClaimSendQueueItem)gridMain.SelectedGridRows[i].Tag;
						Clearinghouse clearinghouseRow=Clearinghouses.GetClearinghouse(claimSendQueueItem.ClearinghouseNum);
						if(clearinghouseDefault.Eformat!=clearinghouseRow.Eformat) {
							MsgBox.Show(this,"The default clearinghouse format does not match the format of the selected clearinghouse.  You may need to change the clearinghouse format.  Or, you may need to add a Payor ID into a clearinghouse.");
							return;
						}
						if(claimSendQueueItem.CanSendElect) {
							//Only change the text to the clearing house name for electronic claims.
							gridMain.SelectedGridRows[i].Cells[clearinghouseIndex].Text=clearinghouseDefault.Description;//show the changed clearinghouse
						}
					}
				}
			}
			if(!RefreshAndValidateSelections(hqClearinghouseNum)) {
				return;
			}
			if(gridMain.SelectedTags<ClaimSendQueueItem>().Count==0){//No claims selected after Validation
				MsgBox.Show(this,"No claims to send.");
				return;
			}
			if(!ConfirmAttachmentsByMail()) {//CLAIM-ENCLOSURES-2
				return;
			}
			if(!ApplyXConnectResultsToSelection()) {
				return;
			}
			if(!ApplyEdsResultsToSelection(hqClearinghouseNum)) {//Open Dental 26.1: EDS claim validation (FormClaimsSend.Eds.cs)
				return;
			}
			List<ClaimSendQueueItem> listClaimSendQueueItemsSelected=gridMain.SelectedTags<ClaimSendQueueItem>();
			Cursor=Cursors.WaitCursor;
			bool isSentByProgram=!OpenPmsApiClearinghouse.IsClaimsAreaTheApis();
			List<long> listClaimNumsNotConfirmed=new List<long>();//they may be with the payer, and staff do not send them now; or they were received or sent meanwhile
			List<ClaimSendQueueItem> listClaimSendQueueItems=ClaimL.SendClaimSendQueueItems(listClaimSendQueueItemsSelected,hqClearinghouseNum,listClaimNumsNotConfirmed);
			List<long> listClaimNums=new List<long>();
			for(int i=0;i<listClaimSendQueueItems.Count;i++) {
				if(listClaimSendQueueItems[i].ClaimStatus!="S") {
					continue;
				}
				if(Claims.ReceiveAsNoPaymentIfNeeded(listClaimSendQueueItems[i].ClaimNum)) {
					listClaimNums.Add(listClaimSendQueueItems[i].ClaimNum);
				}
			}
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaims(listClaimNums);
			ClaimL.PromptForPrimaryOrSecondaryClaim(listClaimProcs);
			Cursor=Cursors.Default;
			//Loop through _listQueueAll and remove all items that were sent.
			List<ClaimSendQueueItem> listClaimSendQueueItemsTemps=new List<ClaimSendQueueItem>(_claimSendQueueItemArrayQueueAll);
			for(int i=0;i<listClaimSendQueueItems.Count;i++) {
				if(listClaimSendQueueItems[i].ClaimStatus=="S") {
					//Find the claim in the unfiltered list that was just sent and remove it.
					//(Find the index of listTempQueueItem c where c.ClaimNum is the same as the ClaimNum of the item just sent.)
					//It may be gone already: the list can have been read again meanwhile, as an answer or a question was open.
					listClaimSendQueueItemsTemps.RemoveAll(c => c.ClaimNum==listClaimSendQueueItems[i].ClaimNum);
					if(!isSentByProgram) {//LEGACY-SEND: the OpenPMS API wrote the same line as it sent the claim; each send was logged twice
						continue;
					}
					//one securitylog entry for each sent claim
					SecurityLogs.MakeLogEntry(EnumPermType.ClaimSend,listClaimSendQueueItems[i].PatNum,Lan.g(this,"Claim sent from Claims Send Window."),
						listClaimSendQueueItems[i].ClaimNum,listClaimSendQueueItems[i].SecDateTEdit);
				}
			}
			_claimSendQueueItemArrayQueueAll=listClaimSendQueueItemsTemps.ToArray();
			//statuses changed to S in SendBatches
			FillGrid();
			if(listClaimNumsNotConfirmed.Count>0) {//nothing was sent: the others stay selected for the next click
				SelectClaims(listClaimSendQueueItemsSelected.Select(x => x.ClaimNum).Except(listClaimNumsNotConfirmed).ToList());
			}
			_hashSetClaimNumsJustSent.Clear();
			_hashSetClaimNumsJustSent.UnionWith(listClaimSendQueueItems.Select(x => x.ClaimNum));//for when they are read through the API
			FillHistory();
			//Now, the cool part.  Highlight all the claims that were just sent in the history grid
			for(int i=0;i<listClaimSendQueueItems.Count && !IsReadThroughApi;i++){
				for(int j=0;j<_tableHistory.Rows.Count;j++){
					long claimNum=PIn.Long(_tableHistory.Rows[j]["ClaimNum"].ToString());
					if(claimNum==listClaimSendQueueItems[i].ClaimNum){
						gridHistory.SetSelected(j,true);
						break;
					}
				}
			}
		}

		///<summary>CLAIM-ENCLOSURES-2 (owner, 2026-12-16): when selected claims have their attachments set to By Mail although the payer takes them
		///electronically through the OpenPMS API, asks, naming each claim, whether to send them by mail anyway. False when the user chose No:
		///nothing is sent, so the claims can be set to Electronically first.</summary>
		private bool ConfirmAttachmentsByMail() {
			List<ClaimSendQueueItem> listClaimSendQueueItemsByMail=gridMain.SelectedTags<ClaimSendQueueItem>()
				.FindAll(x => _hashSetClaimNumsByMailToElectronic.Contains(x.ClaimNum));
			if(listClaimSendQueueItemsByMail.Count==0) {
				return true;
			}
			List<string> listClaimLines=listClaimSendQueueItemsByMail
				.Select(x => x.PatName+", "+x.DateService.ToShortDateString()+(string.IsNullOrWhiteSpace(x.Carrier) ? "" : ", "+x.Carrier)).ToList();
			return MessageBox.Show(this,OpenPmsApiMailedAttachments.GetQuestion(listClaimLines),Lan.g(this,"Send Claims"),MessageBoxButtons.YesNo,
				MessageBoxIcon.Warning)==DialogResult.Yes;
		}

		private ClaimSendQueueItem ValidateProvidersTerms(ClaimSendQueueItem claimSendQueueItems,List<Claim> listClaims) {
			Claim claim=listClaims.Find(x => x.ClaimNum==claimSendQueueItems.ClaimNum);
			List<long> listInvalidProvs=Providers.GetInvalidProvsByTermDate(new List<long> 
				{ claim.ProvBill,claim.ProvTreat,claim.ProvOrderOverride },claimSendQueueItems.DateService);
			if(listInvalidProvs.Count > 0) {
				if(listInvalidProvs.Contains(claim.ProvBill)) {
					claimSendQueueItems.MissingData+=(claimSendQueueItems.MissingData=="" ? "" : ", ")+"Billing Provider invalid Term Date";
				}
				if(listInvalidProvs.Contains(claim.ProvTreat)) {
					claimSendQueueItems.MissingData+=(claimSendQueueItems.MissingData=="" ? "" : ", ")+"Treating Provider invalid Term Date";
				}
				if(listInvalidProvs.Contains(claim.ProvOrderOverride)) {
					claimSendQueueItems.MissingData+=(claimSendQueueItems.MissingData=="" ? "" : ", ")+"Ordering Provider Override invalid Term Date";
				}
			}
			return claimSendQueueItems;
		} 

		private static (long clearinghouseNum,long clinicNum) GetKeyOfClearinghouse(ClaimSendQueueItem claimSendQueueItem,long hqClearinghouseNum) {
			return (hqClearinghouseNum!=0 ? hqClearinghouseNum : claimSendQueueItem.ClearinghouseNum,claimSendQueueItem.ClinicNum);
		}

		///<summary>Validates all non-validated e-claims passed in.  Directly manipulates the corresponding ClaimSendQueueItem in _arrayQueueAll
		///If any information has changed, the grid will be refreshed and the selected items will remain selected.
		///Each claim is checked as it is sent: with its own clearinghouse, or hqClearinghouseNum when one was chosen from the menu, and the settings of its own clinic.</summary>
		private void ValidateClaims(List<ClaimSendQueueItem> listClaimSendQueueItems,long hqClearinghouseNum=0) {
			//Only get a list of non-validated e-claims from the list passed in.
			List<ClaimSendQueueItem> listClaimSendQueueItemsToValidate=listClaimSendQueueItems.FindAll(x => !x.IsValid && x.CanSendElect);
			if(listClaimSendQueueItemsToValidate.Count==0) {
				return;
			}
			Cursor.Current=Cursors.WaitCursor;
			//Loop through and validate all claims.
			Dictionary<(long clearinghouseNum,long clinicNum),Clearinghouse> dictClearinghouses=new Dictionary<(long clearinghouseNum,long clinicNum),Clearinghouse>();
			foreach((long clearinghouseNum,long clinicNum) key in listClaimSendQueueItemsToValidate.Select(x => GetKeyOfClearinghouse(x,hqClearinghouseNum)).Distinct()) {
				dictClearinghouses[key]=ClaimL.GetClearinghouseForClinic(ClearinghouseL.GetClearinghouseHq(key.clearinghouseNum),key.clinicNum);
			}
			Clearinghouse GetClearinghouse(ClaimSendQueueItem claimSendQueueItem) => dictClearinghouses[GetKeyOfClearinghouse(claimSendQueueItem,hqClearinghouseNum)];
			List<ClaimSendQueueItem> listClaimSendQueueItemsOfApi=listClaimSendQueueItemsToValidate.FindAll(x => OpenPmsApiClaimAttachments.IsApiConnection(GetClearinghouse(x)));
			bool isValidatedByApi=ValidateClaimsRouted(listClaimSendQueueItemsToValidate,out bool isOnlineCheckLeft);
			bool isAskedByProgram=!OpenPmsApiClearinghouse.IsSendingTheApis();//else nothing is asked of DentalXChange with a connection of the program's that is still set up
			//Grabs list of claims here to prevent multiple database calls. Needed to extract provnums
			List<Claim> listClaims=new List<Claim>();
			if(!isValidatedByApi || (isAskedByProgram && dictClearinghouses.Values.Any(x => XConnect.IsEnabled(x))) || (listClaimSendQueueItemsOfApi.Count>0 && !IsReadThroughApi)) {
				listClaims=Claims.GetClaimsFromClaimNums(listClaimSendQueueItemsToValidate.Select(x => x.ClaimNum).ToList());
			}
			for(int i=0;i<listClaimSendQueueItemsToValidate.Count && (!isValidatedByApi || isOnlineCheckLeft);i++) {
				Clearinghouse clearinghouseClin=GetClearinghouse(listClaimSendQueueItemsToValidate[i]);
				if(!isValidatedByApi) {
					if(!listClaims.Exists(x => x.ClaimNum==listClaimSendQueueItemsToValidate[i].ClaimNum)) {//deleted since the list was read: the others are checked all the same
						listClaimSendQueueItemsToValidate[i].MissingData=Lan.g(this,"The claim was deleted");
						listClaimSendQueueItemsToValidate[i].IsValid=false;
						continue;
					}
					listClaimSendQueueItemsToValidate[i]=Eclaims.GetMissingData(clearinghouseClin,listClaimSendQueueItemsToValidate[i]);
					//Checked here instead of Eclaims.GetMissingData as we do not want it check within the FormClaimEdit.
					//Claims with providers who have expired terms should still be able to be resent. Job F4401
					//Because of this, we implement FromClaimEdit and FormClaimSend checks for term dates separately.
					listClaimSendQueueItemsToValidate[i]=ValidateProvidersTerms(listClaimSendQueueItemsToValidate[i],listClaims);
				}
				_dictXConnectMissingData.Remove(listClaimSendQueueItemsToValidate[i].ClaimNum);
				if(listClaimSendQueueItemsToValidate[i].MissingData=="" && isAskedByProgram && XConnect.IsEnabled(clearinghouseClin)) {
					//Open Dental 25.2: errors and failed calls keep the claim unsent (Missing Info); warnings can be sent after confirming.
					Claim claim=listClaims.FirstOrDefault(x => x.ClaimNum==listClaimSendQueueItemsToValidate[i].ClaimNum);
					if(claim!=null) {
						XConnectValidationResult xConnectValidationResult=XConnectValidation.Validate(claim,clearinghouseClin,XConnect.TimeoutValidateOnSend);
						_dictXConnectResults[claim.ClaimNum]=xConnectValidationResult;
						string summary=XConnectValidation.GetSummary(xConnectValidationResult);
						XConnectSendDecision decision=XConnectValidation.GetSendDecision(xConnectValidationResult);
						if(decision==XConnectSendDecision.Block || decision==XConnectSendDecision.CallFailed) {
							listClaimSendQueueItemsToValidate[i].MissingData+=(listClaimSendQueueItemsToValidate[i].MissingData==""?"":", ")+summary;
							_dictXConnectMissingData[claim.ClaimNum]=summary;
						}
						else if(decision==XConnectSendDecision.ConfirmWarnings) {
							listClaimSendQueueItemsToValidate[i].Warnings+=(listClaimSendQueueItemsToValidate[i].Warnings==""?"":", ")+summary;
						}
					}
				}
				listClaimSendQueueItemsToValidate[i].IsValid=listClaimSendQueueItemsToValidate[i].MissingData=="";
			}
			if(!isValidatedByApi || isOnlineCheckLeft) {
				UnconfirmedSends.AddWarnings(listClaimSendQueueItemsToValidate);//LEGACY-SEND: the checks above began each claim's warnings anew
			}
			//CH-ATTACH (docs/specs/clearinghouse-followups.md, section 9): for the OpenPMS API, the report types each payer requires for the claim's codes
			//that the claim does not show, as warnings (never blocking the send).
			listClaimSendQueueItemsOfApi=listClaimSendQueueItemsToValidate.FindAll(x => listClaimSendQueueItemsOfApi.Exists(y => y.ClaimNum==x.ClaimNum));
			if(listClaimSendQueueItemsOfApi.Count>0) {
				ClearinghouseApiClient clearinghouseApiClient=OpenPmsApiClaimsToSend.CreateClient();
				List<OpenPmsApiAttachmentRequirements.ClaimToCheck> listClaimsToCheck=IsReadThroughApi ? Reads_GetClaimsToCheck(listClaimSendQueueItemsOfApi)
					: OpenPmsApiAttachmentRequirements.GetClaimsToCheck(listClaims.FindAll(x => listClaimSendQueueItemsOfApi.Exists(y => y.ClaimNum==x.ClaimNum && y.IsValid)));
				//The payers are read once for both checks.
				List<OpenPmsDentalBusiness.Api.ClearinghousePayer> listPayersRead=null;
				Func<List<OpenPmsDentalBusiness.Api.ClearinghousePayer>> funcListPayers=() => listPayersRead??=clearinghouseApiClient.ListPayers();
				Dictionary<long,string> dictWarnings=OpenPmsApiAttachmentRequirements.GetWarnings(listClaimsToCheck,funcListPayers,
					clearinghouseApiClient.GetAttachmentRequirements);
				//CLAIM-ENCLOSURES-2: attachments set to By Mail for a payer that takes them electronically.
				HashSet<long> hashSetByMail=OpenPmsApiMailedAttachments.GetClaimNumsByMailToElectronic(listClaimsToCheck,funcListPayers);
				foreach(ClaimSendQueueItem claimSendQueueItem in listClaimSendQueueItemsOfApi) {
					if(dictWarnings.TryGetValue(claimSendQueueItem.ClaimNum,out string warningRequirements)) {
						claimSendQueueItem.Warnings+=(claimSendQueueItem.Warnings==""?"":", ")+warningRequirements;
					}
					_hashSetClaimNumsByMailToElectronic.Remove(claimSendQueueItem.ClaimNum);
					if(hashSetByMail.Contains(claimSendQueueItem.ClaimNum)) {
						_hashSetClaimNumsByMailToElectronic.Add(claimSendQueueItem.ClaimNum);
						claimSendQueueItem.Warnings+=(claimSendQueueItem.Warnings==""?"":", ")+OpenPmsApiMailedAttachments.TextWarning;
					}
				}
			}
			//Push any changes made to the ClaimSendQueueItems passed in to _arrayQueueAll 
			for(int i=0;i<_claimSendQueueItemArrayQueueAll.Length;i++) {
				ClaimSendQueueItem claimSendQueueItemValidated=listClaimSendQueueItemsToValidate.Find(x => x.ClaimNum==_claimSendQueueItemArrayQueueAll[i].ClaimNum);
				if(claimSendQueueItemValidated!=null) {
					_claimSendQueueItemArrayQueueAll[i]=claimSendQueueItemValidated.Copy();
				}
			}
			FillGrid(true,isRefreshRequired:!IsReadThroughApi);//Used here to display changes immediately
			Cursor.Current=Cursors.Default;
		}

		///<summary>Open Dental 25.2: shows one Claim Validation window, grouped by claim, for the selected claims XConnect found problems with. Then
		///deselects the claims that stay in the queue: errors, failed calls, and warning-only claims unless the user chose Send Anyway. A claim
		///whose errors the window's re-validation resolved loses its XConnect Missing Info and can go. Returns false if nothing is left to send.</summary>
		private bool ApplyXConnectResultsToSelection() {
			List<ClaimSendQueueItem> listClaimSendQueueItemsSelected=gridMain.SelectedTags<ClaimSendQueueItem>();
			List<XConnectValidationResult> listResults=new List<XConnectValidationResult>();
			for(int i=0;i<listClaimSendQueueItemsSelected.Count;i++) {
				XConnectValidationResult result;
				if(_dictXConnectResults.TryGetValue(listClaimSendQueueItemsSelected[i].ClaimNum,out result)) {
					listResults.Add(result);
				}
			}
			if(!listResults.Any(x => x.NeedsAttention)) {
				return true;
			}
			List<long> listClaimNumsAllowed=ClaimL.ShowXConnectResultsForBatch(listResults);
			for(int i=0;i<gridMain.ListGridRows.Count;i++) {
				if(!gridMain.SelectedIndices.Contains(i)) {
					continue;
				}
				ClaimSendQueueItem claimSendQueueItem=(ClaimSendQueueItem)gridMain.ListGridRows[i].Tag;
				if(!_dictXConnectResults.ContainsKey(claimSendQueueItem.ClaimNum)) {
					continue;
				}
				if(!listClaimNumsAllowed.Contains(claimSendQueueItem.ClaimNum)) {
					gridMain.SetSelected(i,false);
					continue;
				}
				string missingDataXConnect;
				if(_dictXConnectMissingData.TryGetValue(claimSendQueueItem.ClaimNum,out missingDataXConnect)) {
					//Resolved in the window: take the XConnect part off Missing Info, here and in the queue.
					claimSendQueueItem.MissingData=RemoveMissingDataPart(claimSendQueueItem.MissingData,missingDataXConnect);
					claimSendQueueItem.IsValid=claimSendQueueItem.MissingData=="";
					for(int j=0;j<_claimSendQueueItemArrayQueueAll.Length;j++) {
						if(_claimSendQueueItemArrayQueueAll[j].ClaimNum==claimSendQueueItem.ClaimNum) {
							_claimSendQueueItemArrayQueueAll[j].MissingData=claimSendQueueItem.MissingData;
							_claimSendQueueItemArrayQueueAll[j].IsValid=claimSendQueueItem.IsValid;
						}
					}
					_dictXConnectMissingData.Remove(claimSendQueueItem.ClaimNum);
				}
			}
			if(gridMain.SelectedTags<ClaimSendQueueItem>().Count==0) {
				MsgBox.Show(this,"No claims to send.");
				return false;
			}
			return true;
		}

		///<summary>missingData without part, which ValidateClaims added after a comma or as the whole text.</summary>
		private static string RemoveMissingDataPart(string missingData,string part) {
			if(string.IsNullOrEmpty(missingData) || string.IsNullOrEmpty(part)) {
				return missingData??"";
			}
			if(missingData==part) {
				return "";
			}
			if(missingData.EndsWith(", "+part)) {
				return missingData.Substring(0,missingData.Length-part.Length-2);
			}
			return missingData;
		}

		private void toolBarButReports_Click() {
			using FormClaimReports formClaimReports=new FormClaimReports();
			formClaimReports.ShowDialog();
			FillHistory();//To show 277s after imported.
		}

		private void toolBarButOutstanding_Click() {
			if(!CanadaL.IsRequestAvailable(this)) {
				return;
			}
			using FormCanadaOutstandingTransactions formCanadaOutstandingTransactions=new FormCanadaOutstandingTransactions();
			formCanadaOutstandingTransactions.ShowDialog();
		}

		private void toolBarButPayRec_Click() {
			if(!CanadaL.IsRequestAvailable(this)) {
				return;
			}
			using FormCanadaPaymentReconciliation formCanadaPaymentReconciliation=new FormCanadaPaymentReconciliation();
			formCanadaPaymentReconciliation.ShowDialog();
		}

		private void toolBarButSummaryRec_Click() {
			if(!CanadaL.IsRequestAvailable(this)) {
				return;
			}
			using FormCanadaSummaryReconciliation formCanadaSummaryReconciliation=new FormCanadaSummaryReconciliation();
			formCanadaSummaryReconciliation.ShowDialog();
		}

		private void comboClinic_SelectionChangeCommitted(object sender,EventArgs e) {
			FillGrid(isRefreshRequired:!IsReadThroughApi);
		}

		private void butNextUnsent_Click(object sender,EventArgs e) {
			int indexClinicOffset=0;
			//Check to see if Unassigned/Default is an option in the clinic combo box.
			if(comboClinic.Items.GetAll<Clinic>().Any(x => x.ClinicNum==0)) {
				//We want to skip Unassigned/Default so treat the selected indices as 1-based.
				indexClinicOffset=1;
			}
			int indexClinicNext=-1;
			int indexSelectedMax=comboClinic.SelectedIndices.Max();
			for(int i=0;i<_listNumberOfClaims.Count;i++) {
				int indexClinic=i+indexClinicOffset;
				//Ignore currently selected clinics
				if(comboClinic.SelectedIndices.Contains(indexClinic)) {
					continue;
				}
				//Initialize indexClinicNext to the very first clinic in the list that has unsent claims.
				if(_listNumberOfClaims[i]>0 && indexClinicNext==-1) {
					//Set as a failsafe just in case the "next" clinic with unsent claims falls before the last selected clinic.
					indexClinicNext=indexClinic;
				}
				//Do not consider clinics prior to the last selected clinic after this point.
				if(indexClinic<=indexSelectedMax) {
					continue;
				}
				//This clinic falls after the last selected clinic and it has unsent claims.
				if(_listNumberOfClaims[i]>0) {
					indexClinicNext=indexClinic;
					break;
				}
			}
			if(indexClinicNext>=0) {
				comboClinic.SelectedIndices=ListTools.FromSingle<int>(indexClinicNext);
				FillGrid(isRefreshRequired:!IsReadThroughApi);
				return;
			}
		}

		private void comboCustomTracking_SelectionChangeCommitted(object sender,EventArgs e) {
			FillGrid(isRefreshRequired:!IsReadThroughApi);
		}

		///<summary>isOwnChange: after something in it was changed here; the place and the selection stay when it is read through the API.</summary>
		private void FillHistory(bool isOwnChange=false){
			if(!dateRangePicker.IsValid()) {
				return;
			}
			DateTime dateFrom=dateRangePicker.GetDateTimeFrom();
			DateTime dateTo=dateRangePicker.GetDateTimeTo();
			if(dateRangePicker.HasEmptyDateTimeTo()) {
				dateTo=DateTime.MaxValue;  //Maintains previous implementation behavior by defaulting to DateTime.MaxValue
			}
			List<EtransType> listSelectedEtransTypes=new List<EtransType>();
			for(int i=0;i<comboHistoryType.SelectedIndices.Count;i++) {//Some selected, add only those selected
				int selectedIdx=(int)comboHistoryType.SelectedIndices[i];
				listSelectedEtransTypes.Add(_listEtransTypes[selectedIdx]);
			}
			if(comboHistoryType.SelectedIndices.Count==0) {//None selected.  The user can unselect each option manually.
				listSelectedEtransTypes.AddRange(_listEtransTypes);
			}
			if(IsReadThroughApi) {
				Reads_AskHistory(dateFrom,dateTo,listSelectedEtransTypes,isOwnChange);
				return;
			}
			_tableHistory=Etranss.RefreshHistory(dateFrom,dateTo,listSelectedEtransTypes);
			ShowHistory();
		}

		///<summary>Fills the grid from _tableHistory.</summary>
		private void ShowHistory() {
			//listQueue=Claims.GetQueueList();
			gridHistory.BeginUpdate();
			gridHistory.Columns.Clear();
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				GridColumn col;
				col=new GridColumn(Lan.g("TableClaimHistory","Patient Name"),120);
				gridHistory.Columns.Add(col);
				col=new GridColumn(Lan.g("TableClaimHistory","Carrier Name"),150);
				gridHistory.Columns.Add(col);
				col=new GridColumn(Lan.g("TableClaimHistory","Clearinghouse"),90);
				gridHistory.Columns.Add(col);
				col=new GridColumn(Lan.g("TableClaimHistory","Date"),71,HorizontalAlignment.Center);
				gridHistory.Columns.Add(col);
				col=new GridColumn(Lan.g("TableClaimHistory","Type"),90);
				gridHistory.Columns.Add(col);
				col=new GridColumn(Lan.g("TableClaimHistory","AckCode"),90,HorizontalAlignment.Center);
				gridHistory.Columns.Add(col);
				col=new GridColumn(Lan.g("TableClaimHistory","Note"),90);
				gridHistory.Columns.Add(col);
				col=new GridColumn(Lan.g("TableClaimHistory","Office#"),90);
				gridHistory.Columns.Add(col);
				col=new GridColumn(Lan.g("TableClaimHistory","User"),80);
				gridHistory.Columns.Add(col);
				col=new GridColumn(Lan.g("TableClaimHistory","# Carriers"),30){ IsWidthDynamic=true };
				gridHistory.Columns.Add(col);
				gridHistory.ListGridRows.Clear();
				GridRow row;
				for(int i=0;i<_tableHistory.Rows.Count;i++) {
					row=new GridRow();
					row.Cells.Add(_tableHistory.Rows[i]["patName"].ToString());
					row.Cells.Add(_tableHistory.Rows[i]["CarrierName"].ToString());
					row.Cells.Add(_tableHistory.Rows[i]["Clearinghouse"].ToString());
					row.Cells.Add(_tableHistory.Rows[i]["dateTimeTrans"].ToString());
					//((DateTime)tableHistory.Rows[i]["DateTimeTrans"]).ToShortDateString());
					//still need to trim the _CA
					row.Cells.Add(_tableHistory.Rows[i]["etype"].ToString());
					row.Cells.Add(_tableHistory.Rows[i]["ack"].ToString());
					row.Cells.Add(_tableHistory.Rows[i]["Note"].ToString());
					row.Cells.Add(_tableHistory.Rows[i]["OfficeSequenceNumber"].ToString());
					Userod user=Userods.GetUser(PIn.Long(_tableHistory.Rows[i]["UserNum"].ToString()));
					row.Cells.Add(user==null ? "" : user.UserName);
					row.Cells.Add(_tableHistory.Rows[i]["CarrierTransCounter"].ToString());
					gridHistory.ListGridRows.Add(row);
				}
			}
			else {
				GridColumn col;
				col=new GridColumn(Lan.g("TableClaimHistory","Patient Name"),130);
				gridHistory.Columns.Add(col);
				col=new GridColumn(Lan.g("TableClaimHistory","Carrier Name"),170);
				gridHistory.Columns.Add(col);
				col=new GridColumn(Lan.g("TableClaimHistory","Clearinghouse"),90);
				gridHistory.Columns.Add(col);
				col=new GridColumn(Lan.g("TableClaimHistory","Date"),71,HorizontalAlignment.Center);
				gridHistory.Columns.Add(col);
				col=new GridColumn(Lan.g("TableClaimHistory","Type"),100);
				gridHistory.Columns.Add(col);
				col=new GridColumn(Lan.g("TableClaimHistory","AckCode"),100,HorizontalAlignment.Center);
				gridHistory.Columns.Add(col);
				col=new GridColumn(Lan.g("TableClaimHistory","User"),130);
				gridHistory.Columns.Add(col);
				col=new GridColumn(Lan.g("TableClaimHistory","Note"),170){ IsWidthDynamic=true };
				gridHistory.Columns.Add(col);
				gridHistory.ListGridRows.Clear();
				GridRow row;
				for(int i=0;i<_tableHistory.Rows.Count;i++) {
					row=new GridRow();
					row.Cells.Add(_tableHistory.Rows[i]["patName"].ToString());
					row.Cells.Add(_tableHistory.Rows[i]["CarrierName"].ToString());
					row.Cells.Add(_tableHistory.Rows[i]["Clearinghouse"].ToString());
					row.Cells.Add(_tableHistory.Rows[i]["dateTimeTrans"].ToString());
					row.Cells.Add(_tableHistory.Rows[i]["etype"].ToString());
					row.Cells.Add(_tableHistory.Rows[i]["ack"].ToString());
					Userod user=Userods.GetUser(PIn.Long(_tableHistory.Rows[i]["UserNum"].ToString()));
					row.Cells.Add(user==null ? "" : user.UserName);
					row.Cells.Add(_tableHistory.Rows[i]["Note"].ToString());
					gridHistory.ListGridRows.Add(row);
				}
			}
			gridHistory.EndUpdate();
			gridHistory.ScrollToEnd();
		}

		private void panelSplitter_MouseDown(object sender,System.Windows.Forms.MouseEventArgs e) {
			_isMouseDownOnSplitter=true;
			_ySplitterOriginal=panelSplitter.Top;
			_yMouseOriginal=panelSplitter.Top+e.Y;
		}

		private void panelSplitter_MouseMove(object sender,System.Windows.Forms.MouseEventArgs e) {
			if(!_isMouseDownOnSplitter)
				return;
			int splitterNewY=_ySplitterOriginal+(panelSplitter.Top+e.Y)-_yMouseOriginal;
			if(splitterNewY<130)//keeps it from going too high
				splitterNewY=130;
			if(splitterNewY>Height-130)//keeps it from going off the bottom edge
				splitterNewY=Height-130;
			panelSplitter.Top=splitterNewY;
			LayoutManager.MoveHeight(gridMain,panelSplitter.Top-gridMain.Top);
			LayoutManager.MoveLocation(panelHistory,new Point(panelHistory.Location.X,panelSplitter.Bottom));
			LayoutManager.MoveHeight(panelHistory,this.ClientSize.Height-panelHistory.Top-1);
		}

		private void panelSplitter_MouseUp(object sender,System.Windows.Forms.MouseEventArgs e) {
			_isMouseDownOnSplitter=false;
		}

		private void dateRangePicker_CalendarSelection(object sender,EventArgs e) {
			FillHistory();
		}

		private void ToolBarHistory_ButtonClick(object sender,ODToolBarButtonClickEventArgs e) {
			switch(e.Button.Tag.ToString()){
				case "Refresh":
					RefreshHistory_Click();
					break;
				case "Undo":
					Undo_Click();
					break;
				case "PrintList":
					//The reason we are using a delegate and BeginInvoke() is because of a Microsoft bug that causes the Print Dialog window to not be in focus
					//when it comes from a toolbar click.
					ToolBarClick toolBarClick=PrintHistory_Click;
					this.BeginInvoke(toolBarClick);
					break;
				case "PrintItem":
					PrintItem_Click();
					break;
				case "OutstandingClaims":
					if(!FormReportsMore.IsAuthorizedForReport(DisplayReports.ReportNames.OutstandingInsClaims)) {
						break;
					}
					FormRpOutstandingIns formRpOutstandingIns=new FormRpOutstandingIns();
					formRpOutstandingIns.Show();
					formRpOutstandingIns.BringToFront();
					break;
			}
		}

		private void RefreshHistory_Click() {
			if(!dateRangePicker.IsValid()) {
				MsgBox.Show(this,"Please fix date entry errors first.");
				return;
			}
			FillHistory();
		}

		private void Undo_Click(){
			if(gridHistory.SelectedIndices.Length==0){
				MsgBox.Show(this,"Please select at least one item first.");
				return;
			}
			if(gridHistory.SelectedIndices.Length>1){//if there are multiple items selected.
				//then they must all be Claim_Ren, ClaimSent, or ClaimPrinted
				EtransType etransType;
				for(int i=0;i<gridHistory.SelectedIndices.Length;i++) {
					etransType=(EtransType)PIn.Long(_tableHistory.Rows[gridHistory.SelectedIndices[i]]["Etype"].ToString());
					if(etransType!=EtransType.Claim_Ren && etransType!=EtransType.ClaimSent && etransType!=EtransType.ClaimPrinted){
						MsgBox.Show(this,"That type of transaction cannot be undone as a group.  Please undo one at a time.");
						return;
					}
				}
			}
			//loop through each selected item, and see if they are allowed to be "undone".
			//at this point, 
			for(int i=0;i<gridHistory.SelectedIndices.Length;i++) {
				if((EtransType)PIn.Long(_tableHistory.Rows[gridHistory.SelectedIndices[i]]["Etype"].ToString())==EtransType.Claim_CA){
					//if a 
				}
				//else if(){
				
				//}
				
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Remove the selected claims from the history list, and change the claim status from 'Sent' back to 'Waiting to Send'?")){
				return;
			}
			List<long> listEtransNumsUndo=gridHistory.SelectedIndices.Select(x => PIn.Long(_tableHistory.Rows[x]["EtransNum"].ToString())).ToList();
			//CLAIMS-MOVE-12 (F11): with the claims area served, every selected transaction in one undoClaimSends call, a refusal shown in the API's words.
			if(!UndoRouted(listEtransNumsUndo)) {
				for(int i=0;i<gridHistory.SelectedIndices.Length;i++){
					Etranss.Undo(PIn.Long(_tableHistory.Rows[gridHistory.SelectedIndices[i]]["EtransNum"].ToString()));
				}
			}
			FillGrid();
			FillHistory(isOwnChange:true);
		}

		private void PrintHistory_Click() {
			if(!Reads_CanUseHistory()) {
				return;
			}
			_pagesPrinted=0;
			_isHeadingPrinted=false;
			PrinterL.TryPrintOrDebugRpPreview(pd2_PrintPage,
				PrintedItem.Of(PrintedKind.ClaimHistory),
				margins:new Margins(0,0,0,100),
				printoutOrigin:PrintoutOrigin.AtMargin,
				printoutOrientation:PrintoutOrientation.Landscape
			);
		}

		private void menuItemHistoryGoToAccount_Click(object sender,EventArgs e) {
			//accessed by right clicking the history grid
			if(gridHistory.SelectedIndices.Length!=1) {
				MsgBox.Show(this,"Please select exactly one item first.");
				return;
			}
			DataRow row=_tableHistory.Rows[gridHistory.GetSelectedIndex()];			
			long patNum=PIn.Long(row["PatNum"].ToString());
			if(patNum==0) {
				MsgBox.Show(this,"Please select an item with a patient.");
				return;
			}
			ClaimSendQueueItem claimSendQueueItem=new ClaimSendQueueItem();
			claimSendQueueItem.PatNum=PIn.Long(row["PatNum"].ToString());
			claimSendQueueItem.ClaimNum=PIn.Long(row["ClaimNum"].ToString());
			ODEvent.Fire(ODEventType.FormClaimSend_GoTo,claimSendQueueItem);
			SendToBack();
		}

		private void gridHistory_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			Cursor=Cursors.WaitCursor;
			long etransNum=PIn.Long(_tableHistory.Rows[e.Row]["EtransNum"].ToString());
			if(EraL.IsReadThroughApi && PIn.Int(_tableHistory.Rows[e.Row]["Etype"].ToString())==(int)EtransType.ERA_835) {
				EtransL.ViewFormForEra(new Etrans { EtransNum=etransNum },this);
				Cursor=Cursors.Default;
				return;
			}
			Etrans etrans=IsReadThroughApi ? new Etrans { EtransNum=etransNum,Etype=(EtransType)PIn.Int(_tableHistory.Rows[e.Row]["Etype"].ToString()) } : Etranss.GetEtrans(etransNum);//or the window reads it
			if(etrans.Etype==EtransType.StatusNotify_277) {
				using FormEtrans277Edit formEtrans277Edit=new FormEtrans277Edit();
				formEtrans277Edit.EtransCur=etrans;
				formEtrans277Edit.ShowDialog();
				Cursor=Cursors.Default;
				return;//No refresh needed because 277s are not editable, they are read only.
			}
			if(etrans.Etype==EtransType.ERA_835) {
				EtransL.ViewFormForEra(etrans,this);
			}
			else {
				using FormEtransEdit formEtransEdit=new FormEtransEdit();
				formEtransEdit.EtransCur=etrans;
				formEtransEdit.ShowDialog();
				if(formEtransEdit.DialogResult!=DialogResult.OK) {
					Cursor=Cursors.Default;
					return;
				}
			}
			int scroll=gridHistory.ScrollValue;
			FillHistory(isOwnChange:true);
			if(IsReadThroughApi) {
				Cursor=Cursors.Default;
				return;
			}
			for(int i=0;i<_tableHistory.Rows.Count;i++){
				if(_tableHistory.Rows[i]["EtransNum"].ToString()==etrans.EtransNum.ToString()){
					gridHistory.SetSelected(i,true);
				}
			}
			gridHistory.ScrollValue=scroll;
			Cursor=Cursors.Default;
		}

		private void ShowRawMessage_Clicked(object sender,System.EventArgs e) {
			//accessed by right clicking on history
			
		}

		private void pd2_PrintPage(object sender,System.Drawing.Printing.PrintPageEventArgs e) {
			Rectangle rectangleBounds=new Rectangle(50,40,1035,800);//Some printers can handle up to 1042
			Graphics g=e.Graphics;
			string text;
			Font fontHeading=new Font("Arial",13,FontStyle.Bold);
			Font fontSubHeading=new Font("Arial",10,FontStyle.Bold);
			int yPos=rectangleBounds.Top;
			int centerPos=rectangleBounds.X+rectangleBounds.Width/2;
			#region printHeading
			if(!_isHeadingPrinted) {
				text=Lan.g(this,"Claim History");
				g.DrawString(text,fontHeading,Brushes.Black,centerPos-g.MeasureString(text,fontHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,fontHeading).Height;
				text=dateRangePicker.GetDateTimeFrom().ToShortDateString()+" "+Lan.g(this,"to")+" "+dateRangePicker.GetDateTimeTo().ToShortDateString();
				g.DrawString(text,fontSubHeading,Brushes.Black,centerPos-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				yPos+=20;
				_isHeadingPrinted=true;
				_heightHeadingPrint=yPos;
			}
			#endregion
			Rectangle rectangleOriginalBounds=gridHistory.Bounds; //Store the gridHistory bounds to revert after printing.
			LayoutManager.MoveSize(gridHistory,new Size(LayoutManager.Scale(1035),gridHistory.Height)); //Adjust gridHistory so that no columns are cut off when printing.
			yPos=gridHistory.PrintPage(g,_pagesPrinted,rectangleBounds,_heightHeadingPrint);
			_pagesPrinted++;
			if(yPos==-1) {
				e.HasMorePages=true;
			}
			else {
				e.HasMorePages=false;
			}
			LayoutManager.MoveSize(gridHistory,new Size(rectangleOriginalBounds.Width,rectangleOriginalBounds.Height));//Revert gridHistory to original bounds.
			g.Dispose();
		}

		private void PrintItem_Click(){
			//not currently accessible
			if(gridHistory.ListGridRows.Count==0){
				MsgBox.Show(this,"There are no items to print.");
				return;
			}
			if(gridHistory.SelectedIndices.Length==0){
				if(ODBuild.IsDebug()) {
					gridHistory.SetSelected(0,true);//saves you a click when testing
				}
				else {
					MsgBox.Show(this,"Please select at least one item first.");
					return;
				}
			}
			//does not yet handle multiple selections
			Etrans etrans=Etranss.GetEtrans(PIn.Long(_tableHistory.Rows[gridHistory.SelectedIndices[0]]["EtransNum"].ToString()));
			new FormCCDPrint(etrans,EtransMessageTexts.GetMessageText(etrans.EtransMessageTextNum),false);//Show the form and allow the user to print manually if desired.
			//MessageBox.Show(etrans.MessageText);
		}

		private void gridMain_LocationChanged(object sender, EventArgs e)
		{

		}
	}
}







