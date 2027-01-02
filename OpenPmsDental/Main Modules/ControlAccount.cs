using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Procs;
using CodeBase;
using OpenPmsDentalBusiness.WebTypes;
using System.Text;
using OpenPmsDentalBusiness.WebTypes.Shared.XWeb;
using PdfSharp.Pdf;
using OpenPmsDentalBusiness.Eclaims;
using ApiSaveScope=OpenPmsDentalBusiness.Api.ApiSaveScope;

namespace OpenPmsDental {

	///<summary></summary>
	public partial class ControlAccount:UserControl {
		#region Fields - Public
		///<summary>Public so this can be checked from FormOpenDental and the note can be saved.  Necessary because in some cases the leave event doesn't
		///fire, like when a user switches to a non-modal form, like big phones, and switches patients from that form.</summary>
		public bool IsFinNoteChanged;
		public LayoutManagerForms LayoutManager=new LayoutManagerForms();
		///<summary>Public so this can be checked from FormOpenDental and the note can be saved.  Necessary because in some cases the leave event doesn't
		///fire, like when a user switches to a non-modal form, like big phones, and switches patients from that form.</summary>
		public bool IsUrgFinNoteChanged;
		#endregion Fields - Public	

		#region Fields - Private
		private int _scrollValueWhenDoubleClick=-1;
		private int _scrollValueWhenDoubleClickTpUnearned=-1;
		///<summary>This holds some of the data needed for display.  It is retrieved in one call to the database.</summary>
		private DataSet _dataSetMain;
		private Def[] _arrayDefsAcctProcQuickAdd;
		private Family _family;
		private FormRpServiceDateView _formRpServiceDateView=null;
		private bool _isInitializedOnStartup;
		private List<DisplayField> _listDisplayFieldsForMainGrid;
		///<summary>List of all orthocases for the selected patient.</summary>
		private List<OrthoCase> _listOrthoCases=new List<OrthoCase>();
		private PatField[] _patFieldArray;
		private List<DisplayField> _listDisplayFieldsPatInfo;
		private RepeatCharge[] _repeatChargeArray;
		///<summary>Shows a breakdown of payment split totals by each unearned type.</summary>
		private Label labelUnearnedBreakdown=new Label();
		private List<PaySplit> _listPaySplitsHidden=new List<PaySplit>();
		///<summary>This holds nearly all of the data needed for display.  It is retrieved in one call to the database.</summary>
		private AccountModules.LoadData _loadData;
		///<summary>PERF-FIX (docs/specs/performance-fixes.md, 2.2): the family's aging, run after the module shows, off the UI thread.</summary>
		private readonly AccountAgingAfterShow _accountAgingAfterShow=new AccountAgingAfterShow();
		///<summary>Whether the last refresh left the aging to _accountAgingAfterShow, and for which family view.</summary>
		private bool _isAgingDeferred;
		private bool _isSelectingFamilyAging;
		///<summary>Partially implemented lock object for an attempted bug fix.</summary>
		private object _lockDataSetMain=new object();
		//There is a known visual bug with VScrollVisible=false that causes the scroll bar to overlap content on the first fill of the grid if the content exceeds the grid area.
		//That isn't a problem here because these grids are dynamically sized to fit all content when they are filled i.e. neither of these grids should ever have a scrollbar.
		private GridOD gridUnearnedBreakdown=new GridOD() { TitleVisible=false,VScrollVisible=false,Visible=false };
		private GridOD gridInsEstOpenClaims=new GridOD() { TitleVisible=false,VScrollVisible=false,Visible=false };
		///<summary></summary>
		private Patient _patient;
		private PatientNote _patientNote;
		///<summary>Gets updated to PatCur.PatNum that the last security log was made with so that we don't make too many security logs for this patient.  When _patNumLast no longer matches PatCur.PatNum (e.g. switched to a different patient within a module), a security log will be entered.  Gets reset (cleared and the set back to PatCur.PatNum) any time a module button is clicked which will cause another security log to be entered.</summary>
		private long _patNumLast;
		private decimal _patientPortionBalanceTotal;
		private string _famUrgFinNoteOnLoad;
		private string _famFinNoteOnLoad;
		///<summary>Used to track status of split panel visibility to avoid flicker from changing status too often.</summary>
		private bool _showGridPayPlan;
		///<summary>Used to track status of split panel visibility to avoid flicker from changing status too often.</summary>
		private bool _showGridRepeating;
		private List<Patient> _listPatientsSuperFamilyGuarantors;
		private List<Patient> _listPatientsSuperFamilyMembers;
		private List<PatField> _listPatFieldsForSuperFam;
		private SortStrategy _sortStrategySuperFam;
		///<summary>Of the balance that counts. Made once, and disposed with the module.</summary>
		private Font _fontBalance;
		///<summary>The last one made for the unearned amount: bold while there is any.</summary>
		private Font _fontUnearned;
		private bool _useSuperFam;
		private bool _superFamPrefEnabled;
		#endregion Fields - Private

		///<summary>The pictures of the toolbar's ImageList by index (UI-9b-1, docs/port-notes/UI-9b.md): the purposes of today's ImageIndex
		///pictures in their order, as icons (ToolBarOD.SetImageListIcons), so a plug-in's button set by ImageIndex (ContrAccount.LayoutToolBar_end)
		///still shows the same purpose. The module's own buttons take an EnumIcons; program links add their pictures after these by key.</summary>
		public static readonly EnumIcons[] ArrayIconsImageList=new EnumIcons[] {
			EnumIcons.PatSelect,EnumIcons.Payment,EnumIcons.Adjustment,EnumIcons.Insurance,EnumIcons.Print
		};

		#region Constructor
		///<summary></summary>
		public ControlAccount() {
			Logger.LogToPath("Ctor",LogPath.Startup,LogPhase.Start);
			InitializeComponent();// This call is required by the Windows.Forms Form Designer.
			ToolBarMain.SetImageListIcons(ArrayIconsImageList);//UI-9b-1: the list of icons (program links and plug-ins add to it)
			Font=LayoutManagerForms.FontInitial;
			LayoutManager.Add(gridUnearnedBreakdown,this);
			LayoutManager.Add(gridInsEstOpenClaims,this);
			LayoutManager.Add(textQuickProcs,ToolBarMain);
			ConstructServiceDateView();//M2-SDV, ControlAccount.ServiceDateView.cs
			ConstructStatementOptions();//P262-BILLING, ControlAccount.StatementOptions.cs
			Disposed+=(sender,e) => {
				_fontBalance?.Dispose();
				_fontUnearned?.Dispose();
			};
			Logger.LogToPath("Ctor",LogPath.Startup,LogPhase.End);
		}
		#endregion Constructor

		#region Delegates
		private delegate void ToolBarClick();
		#endregion Delegates

		#region Structs Nested
		private struct AutoOrthoPat {
			public InsPlan InsPlan_;
			public PatPlan PatPlan_;
			public string CarrierName;
			public string SubID;
			public double DefaultFee;
		}
		#endregion Structs Nested

		#region Properties
		public long GetPatNum() {
			return _patient?.PatNum??0;
		}

		///<summary>True if 'Entire Family' is selected in the Select Patient grid.</summary>
		private bool IsFamilySelected() {
			return gridAcctPat.GetSelectedIndex()==gridAcctPat.ListGridRows.Count-1 || (_useSuperFam && SuperFamHasData());
		}

		private bool SuperFamHasData() {
			if(_listPatientsSuperFamilyMembers==null || _listPatientsSuperFamilyGuarantors==null) {
				return false;
			}
			if(_listPatientsSuperFamilyMembers.Count==0 || _listPatientsSuperFamilyGuarantors.Count==0) {
				return false;
			}
			return true;
		}
		#endregion Properties	

		#region Methods - Event Handlers Buttons
		private void but45days_Click(object sender,EventArgs e) {
			textDateStart.Text=DateTime.Today.AddDays(-45).ToShortDateString();
			textDateEnd.Text="";
			ModuleSelected(_patient.PatNum);
		}

		private void but90days_Click(object sender,EventArgs e) {
			textDateStart.Text=DateTime.Today.AddDays(-90).ToShortDateString();
			textDateEnd.Text="";
			ModuleSelected(_patient.PatNum);
		}

		private void ButAddOrthoCase_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			using FormOrthoCase formOrthoCase=new FormOrthoCase(true,_patient) { HasSecondaryInsuranceNew=_loadData?.ListPatPlans?.Count>1 };
			formOrthoCase.ShowDialog();
			ModuleSelected(_patient.PatNum);
		}

		private void butAutoOrthoDefaultMonthsTreat_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			//Setting OrthoMonthsTreatOverride locks this value into place just in case it the pref changes down the road.
			PatientNote patientNoteOld=_patientNote.Copy();
			_patientNote.OrthoMonthsTreatOverride=PrefC.GetByte(PrefName.OrthoDefaultMonthsTreat);
			SetupListsL.TrySave(() => PatientNotes.Update(_patientNote,patientNoteOld,_patient.Guarantor),_patientNote,patientNoteOld);
			FillAutoOrtho();
		}

		private void butAutoOrthoDefaultPlacement_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			PatientNote patientNoteOld=_patientNote.Copy();
			_patientNote.DateOrthoPlacementOverride=DateTime.MinValue;
			SetupListsL.TrySave(() => PatientNotes.Update(_patientNote,patientNoteOld,_patient.Guarantor),_patientNote,patientNoteOld);
			FillAutoOrtho();
		}

		private void butAutoOrthoEditMonthsTreat_Click(object sender,EventArgs e) {
			if(!textAutoOrthoMonthsTreat.IsValid()) {//nor blank, which was saved as 0
				MsgBox.Show(this,"Please enter a number between 0 and 255.");
				return;
			}
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			int txMonths=textAutoOrthoMonthsTreat.Value;
			PatientNote patientNoteOld=_patientNote.Copy();
			_patientNote.OrthoMonthsTreatOverride=txMonths;
			SetupListsL.TrySave(() => PatientNotes.Update(_patientNote,patientNoteOld,_patient.Guarantor),_patientNote,patientNoteOld);
			FillAutoOrtho();
		}

		private void butCreditCard_Click(object sender,EventArgs e) {
			using FormCreditCardManage formCreditCardManage=new FormCreditCardManage(_patient);
			formCreditCardManage.ShowDialog();
		}

		private void butDatesAll_Click(object sender,EventArgs e) {
			textDateStart.Text="";
			textDateEnd.Text="";
			ModuleSelected(_patient.PatNum);
		}

		private void butEditAutoOrthoPlacement_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(!textDateAutoOrthoPlacement.IsValid()) {//PIn.Date makes no date of it, which would take the override away
				MsgBox.Show(this,"Invalid date.");
				return;
			}
			DateTime dateOrthoPlacement=PIn.Date(textDateAutoOrthoPlacement.Text);
			PatientNote patientNoteOld=_patientNote.Copy();
			_patientNote.DateOrthoPlacementOverride=dateOrthoPlacement;
			SetupListsL.TrySave(() => PatientNotes.Update(_patientNote,patientNoteOld,_patient.Guarantor),_patientNote,patientNoteOld);
			FillAutoOrtho();
		}

		private void ButMakeOrthoCaseActive_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(gridOrthoCases.SelectedGridRows.Count<1) {
				return;
			}
			OrthoCase orthoCase=(OrthoCase)gridOrthoCases.SelectedGridRows[0].Tag;
			try {
				_listOrthoCases=OrthoCases.Activate(orthoCase,_patient.PatNum);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//MA-ROUTE-PROC
				ProceduresQuestionL.ShowRefusal(this,ex);
				return;
			}
			RefreshOrthoCasesGridRows();
			if(HasDebondProcedure(orthoCase.OrthoCaseNum)) {//If link exists debond proc must be complete
				MsgBox.Show(this,"The activated Ortho Case has a completed debond procedure. This procedure must be detached before others can be added.");
			}
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			if(_patient==null) {
				return;
			}
			if(IsReadThroughApi) {//READS-RD6: in any case, though nothing changed
				RefreshAccountAnew(isSelectingFamily:false);
				return;
			}
			ModuleSelected(_patient.PatNum);
		}

		private void butServiceDateView_Click(object sender,EventArgs e) {
			//Since Open Dental 26.1 this button switches the main grid between the regular view and the service-date view (M2-SDV). The Service Date
			//View window opens from the grid's right-click menu and the Statement drop-down (ControlAccount.ServiceDateView.cs).
			if(_patient==null) {
				return;
			}
			ToggleServiceDateView();
		}

		private void butToday_Click(object sender,EventArgs e) {
			textDateStart.Text=DateTime.Today.ToShortDateString();
			textDateEnd.Text=DateTime.Today.ToShortDateString();
			ModuleSelected(_patient.PatNum);
		}
		#endregion Methods - Event Handlers Buttons

		#region Methods - Event Handlers CheckBoxes
		private void CheckHideInactiveOrthoCases_CheckedChanged(object sender,EventArgs e) {
			RefreshOrthoCasesGridRows();
		}

		private void checkShowCompletePayPlans_Click(object sender,EventArgs e) {
			PrefsL.TrySave(() => {//MA-ROUTE-PREFS
				if(Prefs.UpdateBool(PrefName.AccountShowCompletedPaymentPlans,checkShowCompletePayPlans.Checked)) {
					DataValid.SetInvalid(InvalidType.Prefs);
				}
			});
			FillPaymentPlans();
			RefreshModuleScreen(IsFamilySelected()); //so the grids get redrawn if the payment plans grid hides/shows itself.
		}

		private void checkShowDetail_Click(object sender,EventArgs e) {
			//Fkey 0 only: the Service Date View settings share this FkeyType with other Fkeys (ServiceDateViewUserPrefs).
			UserOdPref userOdPref=UserOdPrefs.GetByCompositeKey(Security.CurUser.UserNum,ServiceDateViewUserPrefs.FKEY_PROC_BREAKDOWN,UserOdFkeyType.AcctProcBreakdown);
			userOdPref.ValueString=POut.Bool(checkShowDetail.Checked);
			UserOdPrefs.Upsert(userOdPref);
			DataValid.SetInvalid(InvalidType.UserOdPrefs);
			if(_patient==null) {
				return;
			}
			ModuleSelected(_patient.PatNum);
		}

		private void checkShowFamilyComm_Click(object sender,EventArgs e) {
			FillComm();
		}

		///<summary>Uses the UserODPref to store ShowAutomatedCommlog separately from the chart module.</summary>
		private void checkShowAutoComm_Click(object sender, EventArgs e) {
			UserOdPref userOdPref=UserOdPrefs.GetFirstOrNewByUserAndFkeyType(Security.CurUser.UserNum,UserOdFkeyType.ShowAutomatedCommlog);
			userOdPref.ValueString=POut.Bool(checkShowCommAuto.Checked);
			UserOdPrefs.Upsert(userOdPref);
			DataValid.SetInvalid(InvalidType.UserOdPrefs);
			if(_patient==null) {
				return;
			}
			ModuleSelected(_patient.PatNum);
		}

		private void checkUseSuperFam_CheckedChanged(object sender,EventArgs e) {
			if(_isAccountDrawing) {//READS-RD6: a patient without a super family is being drawn, which turns it off
				_useSuperFam=checkUseSuperFam.Checked;
				return;
			}
			Cursor=Cursors.WaitCursor;
			_useSuperFam=checkUseSuperFam.Checked;
			if(IsReadThroughApi) {
				if(_patient!=null) {//the other list, of the same patient
					ModuleSelected(_patient.PatNum,true);
				}
			}
			else if(gridAcctPat.SelectedTag<Patient>() is Patient) {
				GlobalFormOpenDental.PatientSelected(_patient,false);//not the one selected in the list, who can be the head of the family
				ModuleSelected(_patient.PatNum,true);
			}
			Cursor=Cursors.Default;
		}

		#endregion Methods - Event Handlers CheckBoxes

		#region Methods - Event Handlers ContextMenus
		///<summary>Hides the 'Add Adjustment' and 'Refund' context menus if anything other than a procedure (for adjustment) or one single payment (for refund) is selected.</summary>
		private void contextMenuAcctGrid_Popup(object sender,CancelEventArgs e) {
			DataTable table=_dataSetMain.Tables["account"];
			List<int> listIdxRowsSelected=gridAccount.SelectedIndices.ToList();
			//Add Adjustment---------------------------------------------------------------------------------------------------
			menuItemAddAdj.Enabled=true;
			//Disable the Add Adjustment menu item if any non-procedure rows are selected.
			for(int i=0;i<listIdxRowsSelected.Count;i++) {
				if(table.Rows[listIdxRowsSelected[i]]["ProcNum"].ToString()!="0") {
					continue;
				}
				menuItemAddAdj.Enabled=false;
				break;
			}
			//Refund-----------------------------------------------------------------------------------------------------------
			Payment payment=null;
			menuItemAddRefund.Enabled=true;
			menuItemAddRefundWorkNotPerformed.Enabled=true;
			for(int i=0;i<listIdxRowsSelected.Count;i++) {
				long payNum=PIn.Long(table.Rows[listIdxRowsSelected[i]]["PayNum"].ToString());
				if(payNum==0) {
					continue;//something is selected that's not a payment, move on.
				}
				payment??=Payments.GetPayment(payNum);
				if(payment?.PayNum!=payNum) {
					//more than one payment was selected and they aren't the same payment, or it was deleted meanwhile.
					menuItemAddRefund.Enabled=false;
					menuItemAddRefundWorkNotPerformed.Enabled=false;
					break;
				}
			}
			//Disable the refund menu item if no payments were selected.
			if(payment==null) {
				menuItemAddRefund.Enabled=false;
				menuItemAddRefundWorkNotPerformed.Enabled=false;
			}
			//DentalXChange Attachments----------------------------------------------------------------------------------------
			//Hide DXC options outright if Canada user
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				menuItemSnipAttachment.Visible=false;
				menuItemSelectImage.Visible=false;
				menuItemPasteAttachment.Visible=false;
				menuItemAttachmentHistory.Visible=false;
			}
			menuItemSnipAttachment.Enabled=true;
			menuItemSelectImage.Enabled=true;
			menuItemPasteAttachment.Enabled=true;
			menuItemAttachmentHistory.Enabled=true;
			Clearinghouse clearingHouse=new Clearinghouse();
			int countClaim=listIdxRowsSelected.Count(x => table.Rows[x]["ProcCode"].ToString()=="Claim");//See AccountModules.GetAccount() Claims region
			//Must be exactly 1 claim selected.
			if(countClaim==1) {
				clearingHouse=GetClearingHouseForClaim();
			}
			else{
				menuItemSnipAttachment.Enabled=false;
				menuItemSelectImage.Enabled=false;
				menuItemPasteAttachment.Enabled=false;
				menuItemAttachmentHistory.Enabled=false;
			}
			//Are attachments allowed to be sent and is the office using ClaimConnect
			if(clearingHouse?.IsAttachmentSendAllowed!=true || clearingHouse.CommBridge!=EclaimsCommBridge.ClaimConnect || OpenPmsDentalBusiness.Api.ApiClaims.IsSendingTheApisKept()) {//the API sends its own
				menuItemSnipAttachment.Enabled=false;
				menuItemSelectImage.Enabled=false;
				menuItemPasteAttachment.Enabled=false;
				menuItemAttachmentHistory.Enabled=false;
			}
			// Edit PayPlan Charge --------------------------------------------------------------------------------------------
			menuItemEditPayPlanCharge.Visible=false;
			menuItemEditPayPlanCharge.Enabled=false;
			menuItemDeletePayPlanCharge.Visible=false;//before the permission is asked
			if(!Security.IsAuthorized(EnumPermType.PayPlanEdit,suppressMessage:true)) {
				return;
			}
			// Only one row should be selected, and it should be a PayPlanCharge.
			long payPlanChargeNum=0;
			if(listIdxRowsSelected.Count==1) {
				payPlanChargeNum=PIn.Long(table.Rows[listIdxRowsSelected[0]]["PayPlanChargeNum"].ToString());
			}
			if(payPlanChargeNum!=0) {
				menuItemEditPayPlanCharge.Visible=true;
				// Enabled if not a down payment.
				string description=table.Rows[listIdxRowsSelected[0]]["description"].ToString();
				if(!description.Contains("Down Payment")) { // Logic used to determine 'IsDownPayment' in FormPayPlanDynamic
					menuItemEditPayPlanCharge.Enabled=true;
				}
			}
			//Delete PayPlan Charge--------------------------------------------------------------------------------------------
			for(int i=0;i<listIdxRowsSelected.Count;i++) {
				payPlanChargeNum=PIn.Long(table.Rows[listIdxRowsSelected[i]]["PayPlanChargeNum"].ToString());
				if(payPlanChargeNum==0) {
					continue;
				}
				menuItemDeletePayPlanCharge.Visible=true;
			}
		}

		private void contextMenuPayment_Popup(object sender, CancelEventArgs e) {
			menuItemIncomeTransfer.Visible=PrefC.GetBool(PrefName.ShowIncomeTransferManager);
			menuItemSendCareCreditCSS.Visible=Programs.GetCur(ProgramName.CareCredit).Enabled;
		}

		///<summary>This gets run just prior to the contextMenuQuickCharge menu displaying to the user.</summary>
		private void contextMenuQuickProcs_Popup(object sender,CancelEventArgs e) {
			//Dynamically fill contextMenuQuickCharge's menu items because the definitions may have changed since last time it was filled.
			_arrayDefsAcctProcQuickAdd=Defs.GetDefsForCategory(DefCat.AccountQuickCharge,true).ToArray();
			contextMenuQuickProcs.Items.Clear();
			for(int i=0;i<_arrayDefsAcctProcQuickAdd.Length;i++) {
				contextMenuQuickProcs.Items.Add(new ToolStripMenuItem(_arrayDefsAcctProcQuickAdd[i].ItemName,null,menuItemQuickProcs_Click));
			}
			if(_arrayDefsAcctProcQuickAdd.Length==0) {
				contextMenuQuickProcs.Items.Add(new ToolStripMenuItem(Lan.g(this,"No quick charge procedures defined. Go to Setup | Definitions to add."),null,(x,y) => { }));//"null" event handler.
			}
			AddQuickProcsSalesTaxItem();//ControlAccount.SalesTax.cs
			e.Cancel=false;//filled here, always with an item: a ContextMenuStrip without items starts its Opening cancelled
		}
		#endregion Methods - Event Handlers ContextMenus

		#region Methods - Event Handlers ContrAccount
		private void ContrAccount_Layout(object sender,LayoutEventArgs e) {
			//see LayoutPanels()
		}

		private void ContrAccount_Load(object sender,EventArgs e) {
			this.Parent.MouseWheel+=Parent_MouseWheel;
			_superFamPrefEnabled=PrefC.GetBool(PrefName.ShowFeatureSuperfamilies);
			ToggleUseSuperFamCheckboxEnabled(_superFamPrefEnabled);
		}

		private void ContrAccount_Resize(object sender,EventArgs e) {
			if(PrefC.HListIsNull()) {
				return;//helps on startup.
			}
			LayoutPanelsAndRefreshMainGrids();
			AccountNoticeLayout();
		}
		#endregion Methods - Event Handlers ContrAccount

		#region Methods - Event Handlers Forms
		/// <summary>Event handler for closing FormSheetFillEdit when it is non-modal.</summary>
		private void FormSheetFillEdit_FormClosing(object sender,FormClosingEventArgs e) {
			if(_patient==null) {//nobody is selected any more, or the next patient is on the way
				return;
			}
			if(((FormSheetFillEdit)sender).DialogResult==DialogResult.OK || ((FormSheetFillEdit)sender).DidChangeSheet) {
				ModuleSelected(_patient.PatNum);
			}
		}
		#endregion Methods - Event Handlers Forms

		#region Methods - Event Handlers Grids
		private void gridAccount_CellClick(object sender,ODGridClickEventArgs e) {
			DataTable table=_dataSetMain.Tables["account"];
			//this seems to fire after a doubleclick, so this prevents error:
			if(e.Row>=table.Rows.Count) {
				return;
			}
			gridPayPlan.SetAll(false);
			for(int i=0;i<gridAccount.SelectedIndices.Length;i++) {
				if(gridAccount.SelectedIndices[i]>table.Rows.Count-1) {
					continue;//An office was getting an exception here, but we're not sure how grid and table could be out of sync and can't duplicate.
				}
				if(table.Rows[gridAccount.SelectedIndices[i]]["PayPlanNum"].ToString()=="0") {
					continue;
				}
				for(int j=0;j<gridPayPlan.ListGridRows.Count;j++) {
					if(((DataRow)gridPayPlan.ListGridRows[j].Tag)["PayPlanNum"].ToString()==table.Rows[gridAccount.SelectedIndices[i]]["PayPlanNum"].ToString()) {
						gridPayPlan.SetSelected(j,true);
					}
				}
				if(table.Rows[gridAccount.SelectedIndices[i]]["procsOnObj"].ToString()=="0") {
					continue;
				}
				for(int j=0;j<table.Rows.Count;j++) {//loop through all rows
					if(j>=gridAccount.ListGridRows.Count) {
						break;
					}
					if(table.Rows[j]["ProcNum"].ToString()==table.Rows[gridAccount.SelectedIndices[i]]["procsOnObj"].ToString()) {
						gridAccount.SetSelected(j,true);//select the pertinent procedure
						break;
					}
					if(table.Rows[j]["AdjNum"].ToString()==table.Rows[gridAccount.SelectedIndices[i]]["adjustsOnObj"].ToString()) {
						gridAccount.SetSelected(j,true);//select the pertinent adjustment
						break;
					}
				}
			}
			for(int i=0;i<gridAccount.SelectedIndices.Length;i++) {
				if(gridAccount.SelectedIndices[i]>=table.Rows.Count) {
					continue;//An office was getting an exception here, but we're not sure how grid and table could be out of sync and can't duplicate.
				}
				DataRow dataRow=table.Rows[gridAccount.SelectedIndices[i]];
				if(dataRow["ClaimNum"].ToString()!="0") {//claims and claimpayments
					//Since we removed all selected items above, we need to reselect the claim the user just clicked on at the very least.
					//The "procsOnObj" column is going to be a comma delimited list of ProcNums associated to the corresponding claim.
					List<string> listProcsOnClaim=dataRow["procsOnObj"].ToString().Split(',').ToList();
					//Loop through the entire table and select any rows that are related to this claim (payments) while keeping track of their related ProcNums.
					for(int j=0;j<table.Rows.Count;j++) {//loop through all rows
						if(j>=gridAccount.ListGridRows.Count) {
							break;
						}
						if(table.Rows[j]["ClaimNum"].ToString()==dataRow["ClaimNum"].ToString()) {
							gridAccount.SetSelected(j,true);//for the claim payments
							listProcsOnClaim.AddRange(table.Rows[j]["procsOnObj"].ToString().Split(','));
						}
					}
					//Other software companies allow claims to be created with no procedures attached.
					//This would cause "procsOnObj" to contain a ProcNum of '0' which the following loop would then select seemingly random rows (any w/ ProcNum=0)
					//Therefore, we need to specifically remove any entries of '0' from our procsOnClaim list before looping through it.
					listProcsOnClaim.RemoveAll(x => x=="0");
					//Loop through the table again in order to select any related procedures.
					for(int j=0;j<table.Rows.Count;j++) {
						if(j>=gridAccount.ListGridRows.Count) {
							break;
						}
						if(listProcsOnClaim.Contains(table.Rows[j]["ProcNum"].ToString())) {
							gridAccount.SetSelected(j,true);
						}
					}
				}
				else if(dataRow["PayNum"].ToString()!="0") {
					List<string> listProcsOnPayment=dataRow["procsOnObj"].ToString().Split(',').ToList();
					List<string> listPaymentsOnObj=dataRow["paymentsOnObj"].ToString().Split(',').ToList();
					List<string> listAdjustsOnPayment=dataRow["adjustsOnObj"].ToString().Split(',').ToList();
					for(int j = 0;j<table.Rows.Count;j++) {//loop through all rows
						if(j>=gridAccount.ListGridRows.Count) {
							break;
						}
						if(table.Rows[j]["PayNum"].ToString()==dataRow["PayNum"].ToString()) {
							gridAccount.SetSelected(j,true);//for other splits in family view
							listProcsOnPayment.AddRange(table.Rows[j]["procsOnObj"].ToString().Split(','));
							listPaymentsOnObj.AddRange(table.Rows[j]["paymentsOnObj"].ToString().Split(','));
							listAdjustsOnPayment.AddRange(table.Rows[j]["adjustsOnObj"].ToString().Split(','));
						}
					}
					for(int j=0;j<table.Rows.Count;j++) {
						if(j>=gridAccount.ListGridRows.Count) {
							break;
						}
						if(listProcsOnPayment.Contains(table.Rows[j]["ProcNum"].ToString())) {
							gridAccount.SetSelected(j,true);
						}
						if(listPaymentsOnObj.Contains(table.Rows[j]["PayNum"].ToString())) {
							gridAccount.SetSelected(j,true);
						}
						if(listAdjustsOnPayment.Contains(table.Rows[j]["Adjnum"].ToString())) {
							gridAccount.SetSelected(j,true);
						}
					}
				}
				else if(gridAccount.SelectedIndices.Contains(e.Row) && dataRow["AdjNum"].ToString()!="0" && dataRow["procsOnObj"].ToString()!="0") {
					for(int j=0;j<table.Rows.Count;j++) {
						if(j>=gridAccount.ListGridRows.Count) {
							break;
						}
						if(table.Rows[j]["ProcNum"].ToString()==dataRow["procsOnObj"].ToString()) {
							gridAccount.SetSelected(j,true);
							break;
						}
					}
				}
				else if(dataRow["ProcNumLab"].ToString()!="0" && dataRow["ProcNumLab"].ToString()!="") {//Canadian Lab procedure, select parents and other associated labs too.
					for(int j=0;j<table.Rows.Count;j++) {
						if(j>=gridAccount.ListGridRows.Count) {
							break;
						}
						if(table.Rows[j]["ProcNum"].ToString()==dataRow["ProcNumLab"].ToString()) {
							gridAccount.SetSelected(j,true);
							continue;
						}
						if(table.Rows[j]["ProcNumLab"].ToString()==dataRow["ProcNumLab"].ToString()) {
							gridAccount.SetSelected(j,true);
							continue;
						}
					}
				}
				else if(dataRow["ProcNum"].ToString()!="0") {//Not a Canadian lab and is a procedure.
					for(int j=0;j<table.Rows.Count;j++) {
						if(j>=gridAccount.ListGridRows.Count) {
							break;
						}
						if(table.Rows[j]["ProcNumLab"].ToString()==dataRow["ProcNum"].ToString()) {
							gridAccount.SetSelected(j,true);
							continue;
						}
					}
				}
			}
		}

		private void gridAccount_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(RunAfterPendingAging(() => gridAccount_CellDoubleClick(sender,e))) {//PERF-FIX (2.2): reads the guarantor's aging
				return;
			}
			_scrollValueWhenDoubleClick=gridAccount.ScrollValue;
			DataTable table=_dataSetMain.Tables["account"];
			if(table.Rows[e.Row]["ProcNum"].ToString()!="0") {
				Procedure procedure=FormProcEdit.GetToOpen(PIn.Long(table.Rows[e.Row]["ProcNum"].ToString()),PIn.Long(table.Rows[e.Row]["PatNum"].ToString()));
				Action<FormProcEdit> actionPrepare=PrepareProcEdit(_family.GetPatient(procedure.PatNum),out Patient patient,out Family family);
				if(PatientWindowsOpen!=null) {//FB-2d-3: beside the program; the module refreshes when it closes
					long patNumShown=_patient.PatNum;
					BesideProgramWindows.ShowProcEdit(PatientWindowsOpen,FindForm(),procedure,patient,family,actionPrepare,isSaved => RefreshIfShowing(patNumShown,isSaved));
					return;
				}
				using FormProcEdit formProcEdit=new FormProcEdit(procedure,patient,family);
				actionPrepare(formProcEdit);
				formProcEdit.ShowDialog();
			}
			else if(table.Rows[e.Row]["AdjNum"].ToString()!="0") {
				using FormAdjust formAdjust=FormAdjust.CreateFor(PIn.Long(table.Rows[e.Row]["AdjNum"].ToString()));
				if(formAdjust==null) {
					MsgBox.Show(this,"The adjustment has been deleted.");//Don't return. Fall through to the refresh. 
				}
				else {
					formAdjust.ShowDialog();
				}
			}
			else if(table.Rows[e.Row]["PayNum"].ToString()!="0") {
				Payment payment=Payments.GetPayment(PIn.Long(table.Rows[e.Row]["PayNum"].ToString()));
				if(payment==null) {
					MessageBox.Show(Lans.g(this,"No payment exists.  Please run database maintenance method")+" "+nameof(DatabaseMaintenances.PaySplitWithInvalidPayNum));
					return;
				}
				if(PatientWindowsOpen!=null) {//FB-2d-3: beside the program; the module refreshes when it closes
					ShowPaymentBeside(payment);
					return;
				}
				using FormPayment formPayment=new FormPayment(_patient,_family,payment,false);
				formPayment.IsNew=false;
				formPayment.ShowDialog();
			}
			else if(table.Rows[e.Row]["ClaimNum"].ToString()!="0") {//claims and claimpayments
				if(!Security.IsAuthorized(EnumPermType.ClaimView)) {
					return;
				}
				Claim claim=FormClaimEdit.GetToOpen(PIn.Long(table.Rows[e.Row]["ClaimNum"].ToString()),PIn.Long(table.Rows[e.Row]["PatNum"].ToString()));
				if(claim==null) {
					MsgBox.Show(this,"The claim has been deleted.");
				}
				else {
					Patient patient=GetPatientWhole(_family.GetPatient(claim.PatNum));
					if(PatientWindowsOpen!=null) {//FB-2d-1 part C: Edit Claim beside the program; the module refreshes when it closes
						long patNumShown=_patient.PatNum;
						BesideProgramWindows.ShowClaimEdit(PatientWindowsOpen,FindForm(),claim,patient,GetFamilyWhole(),isSaved => RefreshIfShowing(patNumShown,isSaved ? true : (bool?)null));
					}
					else {
						using FormClaimEdit formClaimEdit=new FormClaimEdit(claim,patient,GetFamilyWhole());
						formClaimEdit.IsNew=false;
						formClaimEdit.ShowDialog();
					}
				}
			}
			else if(table.Rows[e.Row]["StatementNum"].ToString()!="0") {
				Statement statement=Statements.GetStatement(PIn.Long(table.Rows[e.Row]["StatementNum"].ToString()));
				if(statement==null) {
					MsgBox.Show(this,"The statement has been deleted");//Don't return. Fall through to the refresh. 
				}
				else {
					using FormStatementOptions formStatementOptions=new FormStatementOptions();
					formStatementOptions.StatementCur=statement;
					formStatementOptions.ShowDialog();
				}
			}
			else if(table.Rows[e.Row]["PayPlanNum"].ToString()!="0") {
				if(!PayPlanL.TryGetToOpen(FindForm(),PIn.Long(table.Rows[e.Row]["PayPlanNum"].ToString()),_dataSetMain.Tables["payplan"],out PayPlan payplan)) {
					return;
				}
				if(payplan==null) {
					MsgBox.Show(this,"This pay plan has been deleted by another user.");
					ModuleSelected(_patient.PatNum,IsFamilySelected());
					return;
				}
				if(payplan.IsDynamic) {
					using FormPayPlanDynamic formPayPlanDynamic=new FormPayPlanDynamic(payplan);
					formPayPlanDynamic.ShowDialog();
					if(PatientL.GetForGoTo(formPayPlanDynamic.PatNumGoto) is Patient patientGoto) {
						GlobalFormOpenDental.PatientSelected(patientGoto,false);
						ModuleSelected(formPayPlanDynamic.PatNumGoto,false);
						return;
					}
				}
				else {//static payplan
					using FormPayPlan formPayPlan=new FormPayPlan(payplan);
					formPayPlan.ShowDialog();
					if(PatientL.GetForGoTo(formPayPlan.PatNumGoto) is Patient patientGoto) {
						GlobalFormOpenDental.PatientSelected(patientGoto,false);
						ModuleSelected(formPayPlan.PatNumGoto,false);
						return;
					}
				}
			}
			ModuleSelected(_patient.PatNum,IsFamilySelected());
		}

		private void gridAcctPat_CellClick(object sender,ODGridClickEventArgs e) {
			Cursor=Cursors.WaitCursor;
			if(gridAcctPat.SelectedTag<Patient>() is Patient patient) {
				if(IsReadThroughApi) {//READS-RD6
					SelectPatientHere(patient.PatNum,IsFamilySelected());
				}
				else {
					GlobalFormOpenDental.PatientSelected(patient,false);
					ModuleSelected(patient.PatNum,IsFamilySelected());
				}
			}
			Cursor=Cursors.Default;
		}

		private void gridAutoOrtho_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(gridAutoOrtho.ListGridRows[e.Row].Tag==null || gridAutoOrtho.ListGridRows[e.Row].Tag.GetType()!=typeof(AutoOrthoPat)) {
				return;
			}
			AutoOrthoPat autoOrthoPat=(AutoOrthoPat)gridAutoOrtho.ListGridRows[e.Row].Tag;
			if(autoOrthoPat.InsPlan_.OrthoType!=OrthoClaimType.InitialPlusPeriodic) {
				MsgBox.Show(this,"To view this setup window, the insurance plan must be set to have an Ortho Claim Type of Initial Plus Periodic.");
				return;
			}
			PatPlan patPlan=autoOrthoPat.PatPlan_.Copy();
			PatPlan patPlanOld=autoOrthoPat.PatPlan_.Copy();//as the module read it, perhaps some time ago: only what is changed now is saved
			do {//refused: the window comes again with what was entered
				using FormOrthoPat formOrthoPat=new FormOrthoPat(patPlan,autoOrthoPat.InsPlan_,autoOrthoPat.CarrierName,autoOrthoPat.SubID,autoOrthoPat.DefaultFee,_patient);
				formOrthoPat.ShowDialog();
				if(formOrthoPat.DialogResult!=DialogResult.OK) {
					return;
				}
			} while(!InsuranceL.TrySave(() => ChangedElsewhereL.Save(this,() => PatPlans.UpdateAutoOrtho(patPlan,patPlanOld),
				(name,value) => ChangedElsewhereL.GetTextOfOrthoFee(name,value,autoOrthoPat.DefaultFee))));
			autoOrthoPat.PatPlan_.OrthoAutoFeeBilledOverride=patPlan.OrthoAutoFeeBilledOverride;
			autoOrthoPat.PatPlan_.OrthoAutoNextClaimDate=patPlan.OrthoAutoNextClaimDate;
			FillAutoOrtho();
		}

		private void gridComm_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			int row=(int)gridComm.ListGridRows[e.Row].Tag;
			if(_dataSetMain.Tables["Commlog"].Rows[row]["CommlogNum"].ToString()!="0") {
				Commlog commlog=Commlogs.GetOne(PIn.Long(_dataSetMain.Tables["Commlog"].Rows[row]["CommlogNum"].ToString()));
				if(commlog==null) {
					MsgBox.Show(this,"This commlog has been deleted by another user.");
					ModuleSelected(_patient.PatNum);
					return;
				}
				if(PatientWindowsOpen!=null) {//FB-2d-2: beside the program; the module refreshes when it closes
					long patNumShown=_patient.PatNum;
					BesideProgramWindows.ShowCommlog(PatientWindowsOpen,commlog,isSaved => RefreshIfShowing(patNumShown,isSaved));
					return;
				}
				FrmCommItem frmCommItem=new FrmCommItem(commlog);
				frmCommItem.ShowDialog();
				if(frmCommItem.IsDialogOK) {
					ModuleSelected(_patient.PatNum);
				}
				return;
			}
			if(_dataSetMain.Tables["Commlog"].Rows[row]["EmailMessageNum"].ToString()!="0") {
				EmailMessage emailMessage=EmailReadsL.GetOne(FindForm(),PIn.Long(_dataSetMain.Tables["Commlog"].Rows[row]["EmailMessageNum"].ToString()));
				if(emailMessage==null) {
					return;//said
				}
				using FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(emailMessage);
				formEmailMessageEdit.ShowDialog();
				if(formEmailMessageEdit.DialogResult==DialogResult.OK) {
					ModuleSelected(_patient.PatNum);
				}
				return;
			}
			if(_dataSetMain.Tables["Commlog"].Rows[row]["FormPatNum"].ToString()!="0") {
				if(!FormFormPatEdit.TryRead(PIn.Long(_dataSetMain.Tables["Commlog"].Rows[row]["FormPatNum"].ToString()),out FormPat formPat)) {
					return;
				}
				using FormFormPatEdit formFormPatEdit=new FormFormPatEdit();
				formFormPatEdit.FormPatCur=formPat;
				formFormPatEdit.ShowDialog();
				if(formFormPatEdit.DialogResult==DialogResult.OK) {
					ModuleSelected(_patient.PatNum);
				}
				return;
			}
			if(_dataSetMain.Tables["Commlog"].Rows[row]["SheetNum"].ToString()!="0") {
				if(!FormOpenL.TryGetSheet(PIn.Long(_dataSetMain.Tables["Commlog"].Rows[row]["SheetNum"].ToString()),out Sheet sheet)) {
					return;
				}
				SheetUtilL.ShowSheet(sheet,GetPatientWhole(_patient),FormSheetFillEdit_FormClosing);
			}
		}

		private void GridOrthoCases_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			using FormOrthoCase formOrthoCase=new FormOrthoCase(false,_patient,(OrthoCase)gridOrthoCases.ListGridRows[e.Row].Tag);
			formOrthoCase.ShowDialog();
			ModuleSelected(_patient.PatNum);
		}

		private void gridPatInfo_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(TerminalActives.PatIsInUse(_patient.PatNum)) {
				MsgBox.Show(this,"Patient is currently entering info at a reception terminal.  Please try again later.");
				return;
			}
			if(gridPatInfo.ListGridRows[e.Row].Tag is PatFieldDef) {//patfield for an existing PatFieldDef
				PatFieldDef patFieldDef=(PatFieldDef)gridPatInfo.ListGridRows[e.Row].Tag;
				PatField patField=PatFields.GetByName(patFieldDef.FieldName,_patFieldArray);
				PatFieldL.OpenPatField(patField,patFieldDef,_patient.PatNum);
				ModuleSelected(_patient.PatNum);
				return;
			}
			if(gridPatInfo.ListGridRows[e.Row].Tag is PatField) {//PatField for a PatFieldDef that no longer exists
				PatField patField=(PatField)gridPatInfo.ListGridRows[e.Row].Tag;
				using FormPatFieldEdit formPatFieldEdit=new FormPatFieldEdit(patField);
				formPatFieldEdit.ShowDialog();
				ModuleSelected(_patient.PatNum);
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.PatientEdit)) {
				return;
			}
			bool isReadByWindow=OpenPmsDentalBusiness.Api.PatientsArea.PatientEditReads.IsOn();//READS-EDITPAT: it needs to know only who it is
			Patient patientToEdit=isReadByWindow ? _patient : GetPatientWhole(_patient);
			Family familyToEdit=isReadByWindow ? _family : GetFamilyWhole();
			if(PatientWindowsOpen!=null) {//FB-2d-2: beside the program
				long patNumShown=_patient.PatNum;
				BesideProgramWindows.ShowPatientEdit(PatientWindowsOpen,FindForm(),patientToEdit,familyToEdit,
					patientSaved => BesideProgramWindows.AfterPatientEdit(this,patNumShown,patientSaved,() => RefreshIfShowing(patNumShown,patientSaved!=null ? true : (bool?)null)));
				return;
			}
			using FormPatientEdit formPatientEdit=new FormPatientEdit();
			formPatientEdit.Patient=patientToEdit;
			formPatientEdit.Family=familyToEdit;
			formPatientEdit.IsNew=false;
			formPatientEdit.ShowDialog();
			if(formPatientEdit.DialogResult==DialogResult.OK) {
				GlobalFormOpenDental.PatientSelected(formPatientEdit.Patient,false);
			}
			ModuleSelected(_patient.PatNum);
		}

		private void gridPayPlan_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(RunAfterPendingAging(() => gridPayPlan_CellDoubleClick(sender,e))) {//PERF-FIX (2.2): reads the guarantor's aging
				return;
			}
			DataRow dataRow=(DataRow)gridPayPlan.ListGridRows[e.Row].Tag;
			if(dataRow["PayPlanNum"].ToString()=="0") {//Installment Plan
				using FormInstallmentPlanEdit formInstallmentPlanEdit=new FormInstallmentPlanEdit();
				formInstallmentPlanEdit.InstallmentPlanCur=InstallmentPlans.GetOne(PIn.Long(dataRow["InstallmentPlanNum"].ToString()));
				formInstallmentPlanEdit.IsNew=false;
				formInstallmentPlanEdit.ShowDialog();
				ModuleSelected(_patient.PatNum);
				return;
			}
			//Payment plan
			if(!PayPlanL.TryGetToOpen(FindForm(),PIn.Long(dataRow["PayPlanNum"].ToString()),_dataSetMain.Tables["payplan"],out PayPlan payPlan)) {
				return;
			}
			if(payPlan==null) {
				MsgBox.Show(this,"This pay plan has been deleted by another user.");
				ModuleSelected(_patient.PatNum,IsFamilySelected());
				return;
			}
			if(payPlan.IsDynamic) {
				using FormPayPlanDynamic formPayPlanDynamic=new FormPayPlanDynamic(payPlan);
				formPayPlanDynamic.ShowDialog();
				if(PatientL.GetForGoTo(formPayPlanDynamic.PatNumGoto) is Patient patientGotoDynamic) {
					GlobalFormOpenDental.PatientSelected(patientGotoDynamic,false);
					ModuleSelected(formPayPlanDynamic.PatNumGoto,false);
					return;
				}
				ModuleSelected(_patient.PatNum,IsFamilySelected());
				return;
			}
			using FormPayPlan formPayPlan=new FormPayPlan(payPlan);
			formPayPlan.ShowDialog();
			if(PatientL.GetForGoTo(formPayPlan.PatNumGoto) is Patient patientGoto) {
				GlobalFormOpenDental.PatientSelected(patientGoto,false);
				ModuleSelected(formPayPlan.PatNumGoto,false);
				return;
			}
			ModuleSelected(_patient.PatNum,IsFamilySelected());
		}

		private void gridRepeat_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			using FormRepeatChargeEdit formRepeatChargeEdit=new FormRepeatChargeEdit(_repeatChargeArray[e.Row]);
			SetReads(formRepeatChargeEdit);
			formRepeatChargeEdit.ShowDialog();
			ModuleSelected(_patient.PatNum);
		}

		private void GridTpSplits_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			_scrollValueWhenDoubleClickTpUnearned=gridTpSplits.ScrollValue;
			PaySplit paySplit=(PaySplit)gridTpSplits.ListGridRows[e.Row].Tag;
			if(paySplit==null) {
				return;
			}
			Payment payment=Payments.GetPayment(paySplit.PayNum);
			if(payment==null) {
				MsgBox.Show(this,"Payment does not exist.");
				return;
			}
			if(PatientWindowsOpen!=null) {//FB-2d-3: beside the program; the module refreshes when it closes
				ShowPaymentBeside(payment);
				return;
			}
			using FormPayment formPayment=new FormPayment(_patient,_family,payment,false);
			formPayment.IsNew=false;
			formPayment.ShowDialog();
			ModuleSelected(_patient.PatNum,IsFamilySelected());
		}
		#endregion Methods - Event Handlers Grids

		#region Methods - Event Handlers Labels
		private void labelInsRem_Click(object sender,EventArgs e) {
			if(!CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				//Since the bonus information in FormInsRemain is currently only helpful in Canada,
				//we have decided not to show the form for other countries at this time.
				return;
			}
			if(_patient==null) {
				return;
			}
			using FormInsRemain formInsRemain=new FormInsRemain(_patient.PatNum);
			formInsRemain.ShowDialog();
		}

		private void labelInsRem_MouseEnter(object sender,EventArgs e) {
			groupBoxFamilyIns.Visible=true;
			groupBoxIndIns.Visible=true;
		}

		private void labelInsRem_MouseLeave(object sender,EventArgs e) {
			groupBoxFamilyIns.Visible=false;
			groupBoxIndIns.Visible=false;
		}

		private void labelDisRem_MouseEnter(object sender,EventArgs e) {
			groupBoxIndDis.Visible=true;
			groupBoxIndDis.Enabled=true;
		}

		private void labelDisRem_MouseLeave(object sender,EventArgs e) {
			groupBoxIndDis.Visible=false;
			groupBoxIndDis.Enabled=false;
		}

		private void labelUnearnedAmt_MouseEnter(object sender,EventArgs e) {
			if(Math.Abs(PIn.Decimal(labelUnearnedAmt.Text))>0) {
				gridUnearnedBreakdown.Visible=true;
				gridUnearnedBreakdown.Enabled=true;
			}
		}

		private void labelUnearnedAmt_MouseLeave(object sender,EventArgs e) {
			gridUnearnedBreakdown.Visible=false;
			gridUnearnedBreakdown.Enabled=false;
		}

		private void labelInsEstAmt_MouseEnter(object sender,EventArgs e) {
			if(Math.Abs(PIn.Decimal(labelInsEstAmt.Text))>0) {
				gridInsEstOpenClaims.Visible=true;
				gridInsEstOpenClaims.Enabled=true;
			}
		}

		private void labelInsEstAmt_MouseLeave(object sender,EventArgs e) {
			gridInsEstOpenClaims.Visible=false;
			gridInsEstOpenClaims.Enabled=false;
		}

		#endregion Methods - Event Handlers Labels

		#region Methods - Event Handlers Menus
		private void menuInsMedical_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(!Security.IsAuthorized(EnumPermType.ClaimView)) {
				return;
			}
			if(ClaimL.IsOfOtherPatient(new CreateClaimDataWrapper(),_patient,GetCreateClaimItemsFromUI())) {
				return;
			}
			if(!ClaimL.CheckClearinghouseDefaults()) {
				return;
			}
			if(RunAfterOlderEntries(() => menuInsMedical_Click(sender,e))) {//READS-RD6
				return;
			}
			AccountModules.CreateClaimData claimData=AccountModules.GetCreateClaimData(GetPatientWhole(_patient),GetFamilyWhole());
			long medSubNum=0;
			for(int i=0;i<claimData.ListPatPlans.Count;i++) {
				InsSub insSub=InsSubs.GetSub(claimData.ListPatPlans[i].InsSubNum,claimData.ListInsSubs);
				if(InsPlans.GetPlan(insSub.PlanNum,claimData.ListInsPlans)?.IsMedical==true) {
					medSubNum=insSub.InsSubNum;
					break;
				}
			}
			if(medSubNum==0) {
				MsgBox.Show(this,"Patient does not have medical insurance.");
				return;
			}
			DataTable table=_dataSetMain.Tables["account"];
			Procedure procedure;
			if(gridAccount.SelectedIndices.Length==0) {
				//autoselect procedures
				for(int i=0;i<table.Rows.Count;i++) {//loop through every line showing on screen
					if(table.Rows[i]["ProcNum"].ToString()=="0") {
						continue;//ignore non-procedures
					}
					procedure=Procedures.GetProcFromList(claimData.ListProcs,PIn.Long(table.Rows[i]["ProcNum"].ToString()));
					if(procedure.ProcFee==0) {
						continue;//ignore zero fee procedures, but user can explicitly select them
					}
					if(procedure.MedicalCode=="") {
						continue;//ignore non-medical procedures
					}
					if(Procedures.NeedsSent(procedure.ProcNum,medSubNum,claimData.ListClaimProcs) && i<gridAccount.ListGridRows.Count) {
						gridAccount.SetSelected(i,true);
					}
				}
				if(gridAccount.SelectedIndices.Length==0) {//if still none selected
					MsgBox.Show(this,"Please select procedures first.");
					return;
				}
			}
			bool areAllProcedures=true;
			for(int i=0;i<gridAccount.SelectedIndices.Length;i++) {
				if(table.Rows[gridAccount.SelectedIndices[i]]["ProcNum"].ToString()=="0") {
					areAllProcedures=false;
				}
			}
			if(!areAllProcedures) {
				MsgBox.Show(this,"You can only select procedures.");
				return;
			}
			//Medical claims are slightly different so we'll just manually create the CreateClaimDataWrapper needed for creating the claim.
			CreateClaimDataWrapper createClaimDataWrapper=new CreateClaimDataWrapper() {
				Patient_=_patient,
				Family_=_family,
				ListCreateClaimItems=GetCreateClaimItemsFromUI(),
				CreateClaimData_=claimData,
			};
			//Block users for creating claims where the procedure can be associated with duplicate claim procs
			if(ClaimL.WarnUsersForDuplicateClaimProcs(createClaimDataWrapper))  {
				return;
			}
			Claim claim=new Claim();
			claim.ClaimStatus="W";
			claim.DateSent=DateTime.Today;
			claim.DateSentOrig=DateTime.MinValue;
			//Set ClaimCur to CreateClaim because the reference to ClaimCur gets broken when inserting.
			claim=ClaimL.CreateClaim(claim,"Med",true,createClaimDataWrapper);
			if(claim.ClaimNum==0) {
				ModuleSelected(_patient.PatNum);
				return;
			}
			//still have not saved some changes to the claim at this point. SEAT-DATE-1: Edit Claim opens on it, as new (Cancel deletes it), and on each
			//further claim the OpenPMS API made with it (a claim held for its seat); the unallocated amount goes to the first one saved.
			ClaimL.EditNewClaims(claim,createClaimDataWrapper,PIn.Double(labelUnearnedAmt.Text));
			ModuleSelected(_patient.PatNum);
		}

		private void menuInsOther_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(RunAfterOlderEntries(() => menuInsOther_Click(sender,e))) {//READS-RD6
				return;
			}
			CreateClaimDataWrapper createClaimDataWrapper=ClaimL.GetCreateClaimDataWrapper(GetPatientWhole(_patient),GetFamilyWhole(),GetCreateClaimItemsFromUI(),true,true);
			if(createClaimDataWrapper.HasError) {
				return;
			}
			Claim claim=new Claim();
			claim.ClaimStatus="U";
			//Set Claim to CreateClaim because the reference to Claim gets broken when inserting.
			claim=ClaimL.CreateClaim(claim,"Other",true,createClaimDataWrapper);
			if(claim.ClaimNum==0) {
				ModuleSelected(_patient.PatNum);
				return;
			}
			//still have not saved some changes to the claim at this point. SEAT-DATE-1: Edit Claim opens on it, as new (Cancel deletes it), and on each
			//further claim the OpenPMS API made with it (a claim held for its seat); the unallocated amount goes to the first one saved.
			ClaimL.EditNewClaims(claim,createClaimDataWrapper,PIn.Double(labelUnearnedAmt.Text));
			ModuleSelected(_patient.PatNum);
		}

		private void menuInsPri_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(RunAfterOlderEntries(() => menuInsPri_Click(sender,e))) {//READS-RD6
				return;
			}
			CreateClaimDataWrapper createClaimDataWrapper=ClaimL.GetCreateClaimDataWrapper(GetPatientWhole(_patient),GetFamilyWhole(),GetCreateClaimItemsFromUI(),true,true);
			if(createClaimDataWrapper.HasError) {
				return;
			}
			if(PatPlans.GetOrdinal(PriSecMed.Primary,createClaimDataWrapper.CreateClaimData_.ListPatPlans,createClaimDataWrapper.CreateClaimData_.ListInsPlans
				,createClaimDataWrapper.CreateClaimData_.ListInsSubs)==0)
			{
				MsgBox.Show(this,"The patient does not have any dental insurance plans.");
				return;
			}
			Claim claim=new Claim();
			claim.ClaimStatus="W";
			claim.DateSent=DateTime.Today;
			claim.DateSentOrig=DateTime.MinValue;
			//Set Claim to CreateClaim because the reference to Claim gets broken when inserting.
			claim=ClaimL.CreateClaim(claim,"P",true,createClaimDataWrapper);
			if(claim.ClaimNum==0) {
				ModuleSelected(_patient.PatNum);
				return;
			}
			//still have not saved some changes to the claim at this point. SEAT-DATE-1: Edit Claim opens on it, as new (Cancel deletes it), and on each
			//further claim the OpenPMS API made with it (a claim held for its seat); the unallocated amount goes to the first one saved.
			ClaimL.EditNewClaims(claim,createClaimDataWrapper,PIn.Double(labelUnearnedAmt.Text));
			ModuleSelected(_patient.PatNum);
		}

		private void menuInsSec_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(RunAfterOlderEntries(() => menuInsSec_Click(sender,e))) {//READS-RD6
				return;
			}
			CreateClaimDataWrapper createClaimDataWrapper=ClaimL.GetCreateClaimDataWrapper(GetPatientWhole(_patient),GetFamilyWhole(),GetCreateClaimItemsFromUI(),true,true);
			if(createClaimDataWrapper.HasError) {
				return;
			}
			if(createClaimDataWrapper.CreateClaimData_.ListPatPlans.Count<2) {
				MessageBox.Show(Lan.g(this,"Patient does not have secondary insurance."));
				return;
			}
			if(PatPlans.GetOrdinal(PriSecMed.Secondary,createClaimDataWrapper.CreateClaimData_.ListPatPlans,createClaimDataWrapper.CreateClaimData_.ListInsPlans
				,createClaimDataWrapper.CreateClaimData_.ListInsSubs)==0)
			{
				MsgBox.Show(this,"Patient does not have secondary insurance.");
				return;
			}
			Claim claim=new Claim();
			claim.ClaimStatus="W";
			claim.DateSent=DateTime.Today;
			claim.DateSentOrig=DateTime.MinValue;
			//Set Claim to CreateClaim because the reference to Claim gets broken when inserting.
			claim=ClaimL.CreateClaim(claim,"S",true,createClaimDataWrapper);
			if(claim.ClaimNum==0) {
				ModuleSelected(_patient.PatNum);
				return;
			}
			//still have not saved some changes to the claim at this point. SEAT-DATE-1: Edit Claim opens on it, as new (Cancel deletes it), and on each
			//further claim the OpenPMS API made with it (a claim held for its seat); the unallocated amount goes to the first one saved.
			ClaimL.EditNewClaims(claim,createClaimDataWrapper,PIn.Double(labelUnearnedAmt.Text));
			ModuleSelected(_patient.PatNum);
		}

		#endregion Methods - Event Handlers Menus

		#region Methods - Event Handlers MenuItem
		private void menuItemAddAdj_Click(object sender,EventArgs e) {
			AddAdjustmentToSelectedProcsHelper();
		}

		private void menuItemAddRefund_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(RunAfterPendingAging(() => menuItemAddRefund_Click(sender,e))) {//PERF-FIX (2.2): reads the guarantor's aging
				return;
			}
			ToolStripMenuItem menuItem=(ToolStripMenuItem)sender;
			DataTable table=_dataSetMain.Tables["account"];
			List<int> listRowsSelected=gridAccount.SelectedIndices.ToList();
			Payment paymentExisting=null;
			//Figure out what payment was right clicked on.
			for(int i=0;i<listRowsSelected.Count;i++) {
				if(table.Rows[listRowsSelected[i]]["PayNum"].ToString()!="0") {
					long payNum=PIn.Long(table.Rows[listRowsSelected[i]]["PayNum"].ToString());
					paymentExisting=Payments.GetPayment(payNum);
					break;
				}
			}
			if(paymentExisting==null) {
				MsgBox.Show(this,"Payment is invalid.");
				return;
			}
			List<PaySplit> listPaySplitsExisting=PaySplits.GetForPayment(paymentExisting.PayNum);
			//Negative payment
			if(listPaySplitsExisting.Any(x => x.SplitAmt<=0)) {
				MsgBox.Show(this,"Cannot refund payments that have negative splits.");
				return;
			}
			//Attached to payplan
			if(listPaySplitsExisting.Any(x => x.PayPlanNum>0)) {
				MsgBox.Show(this,"Cannot refund payments attached to payment plans.");
				return;
			}
			//Create negative adjustments to offset the production (typically procedures) from the existing payment if the user clicked on 'work not performed'.
			List<Adjustment> listAdjustmentsAdded=new List<Adjustment>();
			List<string> listAnswered=new List<string>();
			if(menuItem==menuItemAddRefundWorkNotPerformed) {
				if(PrefC.GetLong(PrefName.RefundAdjustmentType)==0) {
					MsgBox.Show(this,"Refund adjustment type has not been set. Please go to Setup | Preferences | Account - General | Adjustments to fix this.");
					return;
				}
				listAdjustmentsAdded=Adjustments.CreateNegativeAdjustmentsForRefund(paymentExisting);
				//Show FormAdjMulti with with procedures to refund, and generated adjustments prefilled in.
				if(listAdjustmentsAdded.Count>0) {
					using FormAdjMulti formAdjMulti=new FormAdjMulti(_patient,listAdjustments:listAdjustmentsAdded);
					formAdjMulti.IsForRefund=LedgerCalls.IsOn();//MA-ROUTE-LEDGER: saved with the refund, in one save
					if(formAdjMulti.ShowDialog()!=DialogResult.OK) {
						return;
					}
					listAnswered=formAdjMulti.ListAnswered;
				}
			}
			//Make a offsetting payment that negates each of the paysplits in the existing payment.
			List<PaySplit> listPaySplitsRefund=null;
			Payment paymentRefund=LedgerCalls.IsOn() ? Payments.GetNegativePaymentsRefund(paymentExisting,out listPaySplitsRefund) : Payments.MakeNegativePaymentsRefund(paymentExisting);
			//Show formPayment with the new generated paySplits
			using FormPayment formPayment=new FormPayment(_patient,_family,paymentRefund,false);
			formPayment.IsNew=true;
			formPayment.DatePayRefunded=paymentExisting.PayDate;
			if(LedgerCalls.IsOn()) {
				formPayment.PayNumRefunded=paymentExisting.PayNum;
				formPayment.ListPaySplitsRefund=listPaySplitsRefund;
				formPayment.ListAdjustmentsRefund=listAdjustmentsAdded;
				formPayment.ListAnsweredRefund=listAnswered;
				formPayment.ShowDialog();//nothing was stored before it, so there is nothing to undo
				ModuleSelected(_patient.PatNum, IsFamilySelected());
				return;
			}
			if(formPayment.ShowDialog()!=DialogResult.OK) {	//if the user clicks cancel or x, undo any changes to the database.
				//The window has deleted the refund itself, unless a card was refunded and that was voided again: then both payments stay, and cancel each other out.
				for(int i = 0;i<listAdjustmentsAdded.Count;i++) {
					Adjustments.Delete(listAdjustmentsAdded[i]);
				}
			}
			ModuleSelected(_patient.PatNum, IsFamilySelected());
		}

		private void menuItemAddMultAdj_Click(object sender,EventArgs e) {
			AddAdjustmentToSelectedProcsHelper(true);
		}

		private void menuItemAllocateUnearned_Click(object sender,EventArgs e) {
			if(RunAfterPendingAging(() => menuItemAllocateUnearned_Click(sender,e))) {//PERF-FIX (2.2): reads the guarantor's aging
				return;
			}
			toolBarButPay_Click(0,isPrePay:true,isIncomeTransfer:true);
		}

		private void menuItemEditPayPlanCharge_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			DataTable table=_dataSetMain.Tables["account"];
			int indexSelected = gridAccount.GetSelectedIndex();
			long payPlanChargeNum=PIn.Long(table.Rows[indexSelected]["PayPlanChargeNum"].ToString());
			//With PayPlanReckoning the charge that a payment names says nothing: the server refuses or asks by the plan's money at the save.
			if(!PayPlanReckoning.IsServed() && PaySplits.GetForPayPlanCharges(new List<long>{ payPlanChargeNum }).Count>0) {
				MsgBox.Show(Lan.g(this,"Charges with payments attached cannot be edited."));
				return;
			}
			PayPlanCharge payPlanCharge = PayPlanCharges.GetOne(payPlanChargeNum);
			PayPlan payPlan = payPlanCharge==null ? null : PayPlans.GetOne(payPlanCharge.PayPlanNum);
			if(payPlan==null) {
				MsgBox.Show(this,"This payment plan charge no longer exists.");
				ModuleSelected(_patient.PatNum);
				return;
			}
			PayPlanCharge payPlanChargeOld=payPlanCharge.Copy();
			using FormPayPlanChargeEdit formPayPlanChargeEdit = new FormPayPlanChargeEdit(payPlanCharge, payPlan);
			formPayPlanChargeEdit.ShowDialog();
			if(formPayPlanChargeEdit.DialogResult==DialogResult.Cancel) {
				return;
			}
			//FormPayPlanChargeEdit sets PayPlanChargeCur to null when the user clicks the delete button on the form.
			if(LedgerCalls.IsOn()) {
				LedgerL.TrySavePayPlanCharge(this,payPlanCharge,payPlanChargeOld,isDeleted:formPayPlanChargeEdit.PayPlanChargeCur==null);
			}
			else if(formPayPlanChargeEdit.PayPlanChargeCur==null) {
				PayPlanCharges.Delete(payPlanCharge);
				PayPlanChargeLog.MakeEntry(payPlanChargeOld,PayPlanChargeLog.GetDeleted(payPlanChargeOld));
			}
			else {
				if(!formPayPlanChargeEdit.ListChangeLog.IsNullOrEmpty()) {
					PayPlanChargeLog.MakeEntry(payPlanChargeOld,PayPlanChargeLog.GetChanged(payPlanChargeOld,formPayPlanChargeEdit.ListChangeLog));
				}
				PayPlanCharges.Update(payPlanCharge,payPlanChargeOld);
			}
			ModuleSelected(_patient.PatNum);
		}

		private void menuItemDeletePayPlanCharge_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			DataTable table=_dataSetMain.Tables["account"];
			List<long> listSelectedPayPlanChargeNums=new List<long>();
			List<int> listIndices=gridAccount.SelectedIndices.ToList();
			for(int i=0;i<listIndices.Count;i++) {
				long payPlanChargeNum=PIn.Long(table.Rows[listIndices[i]]["PayPlanChargeNum"].ToString());
				if(payPlanChargeNum==0) {
					continue;
				}
				listSelectedPayPlanChargeNums.Add(payPlanChargeNum);
			}
			List<PayPlanCharge> listPayPlanCharges=PayPlanCharges.GetMany(listSelectedPayPlanChargeNums);
			List<PayPlanCharge> listPayPlanChargesNotDeleted=null;
			if(!LedgerL.TrySave(this,() => listPayPlanChargesNotDeleted=PayPlanReckoning.IsServed() ? PayPlanSaves.DeleteCharges(listPayPlanCharges,LedgerL.Ask)
				: PayPlanCharges.DeleteDebitsWithoutPayments(listPayPlanCharges)))
			{
				return;
			}
			if(listPayPlanChargesNotDeleted.Count > 0) {
				string msgString="Cannot delete";
				if(listPayPlanChargesNotDeleted.Exists(x=>x.Note.ToLower().Contains("down payment"))) {
					msgString+=" down payment charges, or";
				}
				msgString+=PayPlanReckoning.IsServed() ? " installments that are paid in full." : " charges with payments attached.";
				MsgBox.Show(Lans.g(this,msgString));
			}
			listPayPlanCharges.FindAll(x => !listPayPlanChargesNotDeleted.Exists(y => y.PayPlanChargeNum==x.PayPlanChargeNum))
				.ForEach(x => PayPlanChargeLog.MakeEntry(x,PayPlanChargeLog.GetDeleted(x)));
			ModuleSelected(_patient.PatNum);
		}

		private void MenuItemDynamicPayPlan_Click(object sender,EventArgs e) {
			if(RunAfterPendingAging(() => MenuItemDynamicPayPlan_Click(sender,e))) {//PERF-FIX (2.2): reads the guarantor's aging
				return;
			}
			PayPlanHelper(PayPlanModes.Dynamic);//when payment plan is dynamic, insurance vs. pat does not matter.
		}

		private void menuItemIncomeTransfer_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(RunAfterPendingAging(() => menuItemIncomeTransfer_Click(sender,e))) {//PERF-FIX (2.2): reads the guarantor's aging
				return;
			}
			using FormIncomeTransferManage formIncomeTransferManage=new FormIncomeTransferManage(_family,_patient);
			formIncomeTransferManage.ShowDialog();
			ModuleSelected(_patient.PatNum);
		}

		private void menuItemSendCareCreditCSS_Click(object sender,EventArgs e) {
			using FormAmountEdit formAmountEdit=new FormAmountEdit("Amount: ");
			decimal balance=PIn.Decimal(labelPatEstBalAmt.Text);
			if(balance>0) {
				formAmountEdit.Amount=balance;
			}
			formAmountEdit.ShowDialog();
			if(formAmountEdit.DialogResult==DialogResult.OK) {
				CareCreditL.LaunchPurchasePage(GetPatientWhole(_patient),decimal.ToDouble(formAmountEdit.Amount));
			}
		}

		private void menuItemInvoice_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(RunAfterPendingAging(() => menuItemInvoice_Click(sender,e))) {//PERF-FIX (2.2): reads the guarantor's aging
				return;
			}
			DataTable table=_dataSetMain.Tables["account"];
			List<DataRow> listDataRowsSuperFam=new List<DataRow>();
			Patient guarantor=Patients.GetPat(_patient.Guarantor);
			Patient superHead=Patients.GetPat(_patient.SuperFamily);
			if(gridAccount.SelectedIndices.Length==0
				&& (superHead==null || !PrefC.GetBool(PrefName.ShowFeatureSuperfamilies) || !guarantor.HasSuperBilling || !superHead.HasSuperBilling))
			{
				//autoselect procedures, adjustments, and some pay plan charges
				for(int i=0;i<table.Rows.Count;i++) {//loop through every line showing on screen
					if(table.Rows[i]["ProcNum"].ToString()=="0"
						&& table.Rows[i]["AdjNum"].ToString()=="0"
						&& table.Rows[i]["PayPlanChargeNum"].ToString()=="0")
					{
						continue;//ignore items that aren't procs, adjustments, or pay plan charges
					}
					if(PIn.Date(table.Rows[i]["date"].ToString())!=DateTime.Today) {
						continue;
					}
					if(table.Rows[i]["ProcNum"].ToString()!="0") {//if selected item is a procedure
						Procedure procedure=Procedures.GetOneProc(PIn.Long(table.Rows[i]["ProcNum"].ToString()),false);
						if(procedure.StatementNum!=0) {//already attached so don't autoselect
							continue;
						}
						if(procedure.PatNum!=_patient.PatNum) {
							continue;
						}
					}
					else if(table.Rows[i]["PayPlanChargeNum"].ToString()!="0") {//selected item is pay plan charge
						PayPlanCharge payPlanCharge=PayPlanCharges.GetOne(PIn.Long(table.Rows[i]["PayPlanChargeNum"].ToString()));
						if(payPlanCharge==null || payPlanCharge.PatNum!=_patient.PatNum) {//null: deleted since the account was drawn
							continue;
						}
						if(payPlanCharge.ChargeType!=PayPlanChargeType.Debit) {
							continue;
						}
						if(payPlanCharge.StatementNum!=0) {
							continue;
						}
					}
					else {//item must be adjustment
						Adjustment adjustment=Adjustments.GetOne(PIn.Long(table.Rows[i]["AdjNum"].ToString()));
						if(adjustment==null || adjustment.StatementNum!=0) {//deleted since the account was drawn, or already attached so don't autoselect
							continue;
						}
						if(adjustment.PatNum!=_patient.PatNum) {
							continue;
						}
					}
					if(i < gridAccount.ListGridRows.Count) {
						gridAccount.SetSelected(i,true);
					}
				}
				if(gridAccount.SelectedIndices.Length==0) {//if still none selected
					MsgBox.Show(this,"Please select procedures, adjustments or payment plan charges first.");
					return;
				}
			}
			else if(gridAccount.SelectedIndices.Length==0
				&& PrefC.GetBool(PrefName.ShowFeatureSuperfamilies) && guarantor.HasSuperBilling && superHead.HasSuperBilling)
			{
				//No selections and superbilling is enabled for this family.  Show a window to select and attach procs to this statement for the superfamily.
				using FormInvoiceItemSelect formInvoiceItemSelect=new FormInvoiceItemSelect(_patient.SuperFamily);
				if(formInvoiceItemSelect.ShowDialog()==DialogResult.Cancel) {
					return;
				}
				listDataRowsSuperFam=formInvoiceItemSelect.ListDataRowsSelected;
			}
			for(int i=0;i<gridAccount.SelectedIndices.Length;i++) {
				DataRow dataRow=table.Rows[gridAccount.SelectedIndices[i]];
				if(dataRow["ProcNum"].ToString()=="0"
					&& dataRow["AdjNum"].ToString()=="0"
					&& dataRow["PayPlanChargeNum"].ToString()=="0") //the selected item is neither a procedure nor an adjustment
				{
					MsgBox.Show(this,"You can only select procedures, payment plan charges or adjustments.");
					gridAccount.SetAll(false);
					return;
				}
				if(dataRow["ProcNum"].ToString()!="0") {//the selected item is a proc
					Procedure procedure=Procedures.GetOneProc(PIn.Long(dataRow["ProcNum"].ToString()),false);
					if(procedure.ProcNum==0) {
						ReadAgainChosenGone();
						return;
					}
					if(procedure.PatNum!=_patient.PatNum) {
						MsgBox.Show(this,"You can only select procedures, payment plan charges or adjustments for the current patient on an invoice.");
						gridAccount.SetAll(false);
						return;
					}
					if(procedure.StatementNum!=0) {
						MsgBox.Show(this,"Selected procedure(s) are already attached to an invoice.");
						gridAccount.SetAll(false);
						return;
					}
				}
				else if(dataRow["PayPlanChargeNum"].ToString()!="0") {
					PayPlanCharge payPlanCharge=PayPlanCharges.GetOne(PIn.Long(dataRow["PayPlanChargeNum"].ToString()));
					if(payPlanCharge==null) {
						ReadAgainChosenGone();
						return;
					}
					if(payPlanCharge.PatNum!=_patient.PatNum) {
						MsgBox.Show(this,"You can only select procedures, payment plan charges or adjustments for a single patient on an invoice.");
						gridAccount.SetAll(false);
						return;
					}
					if(payPlanCharge.ChargeType!=PayPlanChargeType.Debit) {
						MsgBox.Show(this,"You can only select payment plan Charges.");
						gridAccount.SetAll(false);
						return;
					}
					if(payPlanCharge.StatementNum!=0) {
						MsgBox.Show(this,"Selected payment plan charges(s) are already attached to an invoice.");
						gridAccount.SetAll(false);
						return;
					}
				}
				else{//the selected item must be an adjustment
					Adjustment adjustment=Adjustments.GetOne(PIn.Long(dataRow["AdjNum"].ToString()));
					if(adjustment==null) {
						ReadAgainChosenGone();
						return;
					}
					if(adjustment.AdjDate.Date > DateTime.Today.Date && !PrefC.GetBool(PrefName.FutureTransDatesAllowed)) {
						MsgBox.Show(this,"Adjustments cannot be made for future dates");
						return;
					}
					if(adjustment.PatNum!=_patient.PatNum) {
						MsgBox.Show(this,"You can only select procedures, payment plan charges or adjustments for a single patient on an invoice.");
						gridAccount.SetAll(false);
						return;
					}
					if(adjustment.StatementNum!=0) {
						MsgBox.Show(this,"Selected adjustment(s) are already attached to an invoice.");
						gridAccount.SetAll(false);
						return;
					}
				}
			}
			//At this point, all selected items are procedures or adjustments, and are not already attached, and are for a single patient.
			Statement statement=new Statement();
			statement.PatNum=_patient.PatNum;
			statement.DateSent=DateTime.Today;
			statement.IsSent=false;
			statement.Mode_=StatementMode.InPerson;
			statement.HidePayment=true;
			statement.SinglePatient=true;
			statement.Intermingled=false;
			statement.IsReceipt=false;
			statement.IsInvoice=true;
			statement.StatementType=StmtType.NotSet;
			statement.ShowTransSinceBalZero=Statements.GetShowTransSinceBalZeroDefault();
			statement.DateRangeFrom=DateTime.MinValue;
			statement.DateRangeTo=DateTime.Today;
			statement.Note=BillingDefaultsByClinic.GetString(PrefName.BillingDefaultsInvoiceNote,_patient.ClinicNum);//Per clinic since 26.2 (P262-BILLING).
			statement.NoteBold="";
			statement.IsBalValid=true;
			statement.BalTotal=guarantor.BalTotal;
			statement.InsEst=0;//Since Open Dental 25.1 an invoice's InsEst is its adjustment total, stored once the adjustments are attached below.
			if(listDataRowsSuperFam.Count > 0) {
				statement.SuperFamily=_patient.SuperFamily;
			}
			ApplyServiceDateViewToNewStatement(statement);//M2-SDV
			if(StatementRunL.IsApiWay()) {
				InvoiceThroughApi(statement,table,listDataRowsSuperFam);
				return;
			}
			Statements.Insert(statement);
			statement.IsNew=true;
			List<Procedure> listProceduresForPat=Procedures.Refresh(_patient.PatNum);
			for(int i=0;i<gridAccount.SelectedIndices.Length;i++) {
				DataRow dataRow=table.Rows[gridAccount.SelectedIndices[i]];
				if(dataRow["ProcNum"].ToString()!="0") {//if selected item is a procedure
					Procedure procedure=Procedures.GetProcFromList(listProceduresForPat,PIn.Long(dataRow["ProcNum"].ToString()));
					Procedure procedureOld=procedure.Copy();
					procedure.StatementNum=statement.StatementNum;
					if(procedure.ProcStatus==ProcStat.C && procedure.ProcDate.Date > DateTime.Today.Date && !PrefC.GetBool(PrefName.FutureTransDatesAllowed)) {
						MsgBox.Show(this,"Completed procedures cannot be set for future dates.");
						return;
					}
					Procedures.Update(procedure,procedureOld);
				}
				else if(dataRow["PayPlanChargeNum"].ToString()!="0") {
					PayPlanCharge payPlanCharge=PayPlanCharges.GetOne(PIn.Long(dataRow["PayPlanChargeNum"].ToString()));
					payPlanCharge.StatementNum=statement.StatementNum;
					PayPlanCharges.Update(payPlanCharge);
				}
				else {//selected item must be adjustment
					Adjustment adjustment=Adjustments.GetOne(PIn.Long(dataRow["AdjNum"].ToString()));
					adjustment.StatementNum=statement.StatementNum;
					Adjustments.Update(adjustment);
				}
			}
			for(int i=0;i<listDataRowsSuperFam.Count;i++) {
				if(listDataRowsSuperFam[i]["ChargeType"].ToString()!="") {//payplan
					PayPlanCharge payPlanCharge = PayPlanCharges.GetOne(PIn.Long(listDataRowsSuperFam[i]["PriKey"].ToString()));
					payPlanCharge.StatementNum=statement.StatementNum;
					PayPlanCharges.Update(payPlanCharge);
				}
				else if(listDataRowsSuperFam[i]["AdjType"].ToString()!="") {//adjustment
					Adjustment adjustment=Adjustments.GetOne(PIn.Long(listDataRowsSuperFam[i]["PriKey"].ToString()));
					adjustment.StatementNum=statement.StatementNum;
					Adjustments.Update(adjustment);
				}
				else {
					Procedure procedureNew = Procedures.GetOneProc(PIn.Long(listDataRowsSuperFam[i]["PriKey"].ToString()),false);
					Procedure procedureOld=procedureNew.Copy();
					procedureNew.StatementNum=statement.StatementNum;
					if(procedureNew.ProcStatus==ProcStat.C && procedureNew.ProcDate.Date>DateTime.Today.Date && !PrefC.GetBool(PrefName.FutureTransDatesAllowed)) {
						MsgBox.Show(this,"Procedures cannot be set for future dates.");
						return;
					}
					Procedures.Update(procedureNew,procedureOld);
				}
			}
			Statements.SetInvoiceAdjustmentTotal(statement);
			Statements.Update(statement);//Store the adjustment total now that the adjustments are attached.
			//All printing and emailing will be done from within the form:
			using FormStatementOptions formStatementOptions=new FormStatementOptions();
			formStatementOptions.StatementCur=statement;
			formStatementOptions.ShowDialog();
			if(formStatementOptions.DialogResult!=DialogResult.OK) {
				Statements.DeleteStatements(new List<Statement> { statement });//detached from adjustments, procedurelogs, and paysplits as well
			}
			Signalods.SetInvalid(InvalidType.BillingList);
			ModuleSelected(_patient.PatNum);
		}

		///<summary>SP-STMT: the invoice through the OpenPMS API (createStatementInvoice): the statement and its items' links in one step, the API's own
		///checks (already invoiced, future dates) refusing it as a whole. Printing and e-mailing happen in the Statement window; when it is not
		///closed with OK the invoice is deleted again (deleteStatements), which frees its items.</summary>
		private void InvoiceThroughApi(Statement statement,DataTable table,List<DataRow> listDataRowsSuperFam) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			List<long> listProcNums=new List<long>();
			List<long> listAdjNums=new List<long>();
			List<long> listPayPlanChargeNums=new List<long>();
			for(int i=0;i<gridAccount.SelectedIndices.Length;i++) {
				DataRow dataRow=table.Rows[gridAccount.SelectedIndices[i]];
				if(dataRow["ProcNum"].ToString()!="0") {
					listProcNums.Add(PIn.Long(dataRow["ProcNum"].ToString()));
				}
				else if(dataRow["PayPlanChargeNum"].ToString()!="0") {
					listPayPlanChargeNums.Add(PIn.Long(dataRow["PayPlanChargeNum"].ToString()));
				}
				else {
					listAdjNums.Add(PIn.Long(dataRow["AdjNum"].ToString()));
				}
			}
			for(int i=0;i<listDataRowsSuperFam.Count;i++) {
				long priKey=PIn.Long(listDataRowsSuperFam[i]["PriKey"].ToString());
				if(listDataRowsSuperFam[i]["ChargeType"].ToString()!="") {//payplan
					listPayPlanChargeNums.Add(priKey);
				}
				else if(listDataRowsSuperFam[i]["AdjType"].ToString()!="") {//adjustment
					listAdjNums.Add(priKey);
				}
				else {
					listProcNums.Add(priKey);
				}
			}
			if(!StatementRunL.CanWrite(FindForm(),out _)) {
				return;
			}
			Statement statementInvoice;
			try {
				statementInvoice=OpenPmsDentalBusiness.Api.ApiStatements.CreateInvoice(_patient.PatNum,statement.SuperFamily,listProcNums.Distinct().ToList(),
					listAdjNums.Distinct().ToList(),listPayPlanChargeNums.Distinct().ToList(),statement.IsServiceDateView);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				MessageBox.Show(this,ex.Message);
				return;
			}
			statementInvoice.IsNew=true;
			using(FormStatementOptions formStatementOptions=new FormStatementOptions()) {
				formStatementOptions.StatementCur=statementInvoice;
				formStatementOptions.ShowDialog();
				if(formStatementOptions.DialogResult!=DialogResult.OK) {
					DeleteStatementsThroughApi(statementInvoice);
				}
			}
			Signalods.SetInvalid(InvalidType.BillingList);
			ModuleSelected(_patient.PatNum);
		}

		///<summary>SP-STMT: deletes a statement this module just made and the user dropped (deleteStatements, from the Account module); a refusal is
		///shown.</summary>
		private void DeleteStatementsThroughApi(Statement statement) {
			try {
				Statements.DeleteStatements(new List<Statement> { statement },from:OpenPmsDentalBusiness.Api.ApiStatements.FromAccountModule);
			}
			catch(Exception ex) when(ex is OpenPmsDentalBusiness.Api.ApiException || ex is ApplicationException) {
				MessageBox.Show(this,StoredTextNamer.ForMessage(ex.Message));//NAMES-2: the statement by name
			}
		}

		///<summary>SP-STMT: a limited statement through the OpenPMS API (createLimitedStatement, in Statements.CreateLimitedStatement); null with the
		///reason shown when refused.</summary>
		private Statement CreateLimitedStatementShown(List<long> listPatNums,long patNumStatement,List<long> listPayClaimNums,List<long> listAdjNums,
			List<long> listPayNums,List<long> listProcNums,long superFamily=0,EnumLimitedCustomFamily limitedCustomFamily=EnumLimitedCustomFamily.None)
		{
			try {
				return Statements.CreateLimitedStatement(listPatNums,patNumStatement,listPayClaimNums,listAdjNums,listPayNums,listProcNums,
					superFamily:superFamily,limitedCustomFamily:limitedCustomFamily);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				MessageBox.Show(this,ex.Message);
				return null;
			}
		}

		private void menuItemInsPayPlan_Click(object sender,EventArgs e) {
			if(RunAfterPendingAging(() => menuItemInsPayPlan_Click(sender,e))) {//PERF-FIX (2.2): reads the guarantor's aging
				return;
			}
			PayPlanHelper(PayPlanModes.Insurance);
		}

		private void menuItemLimited_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(RunAfterPendingAging(() => menuItemLimited_Click(sender,e))) {//PERF-FIX (2.2): reads the guarantor's aging
				return;
			}
			DataTable table=_dataSetMain.Tables["account"];
			DataRow dataRow;
			#region Autoselect Today's Procedures
			if(gridAccount.SelectedIndices.Length==0) {//autoselect procedures
				for(int i=0;i<table.Rows.Count;i++) {//loop through every line showing on screen
					dataRow=table.Rows[i];
					if(dataRow["ProcNum"].ToString()=="0" //ignore items that aren't procs
						|| PIn.Date(dataRow["date"].ToString())!=DateTime.Today //autoselecting todays procs only
						|| PIn.Long(dataRow["PatNum"].ToString())!=_patient.PatNum) //only procs for the current patient
					{
						continue;
					}
					if(i < gridAccount.ListGridRows.Count) {
						gridAccount.SetSelected(i,true);
					}
				}
				if(gridAccount.SelectedIndices.Length==0) {//if still none selected
					MsgBox.Show(this,"Please select procedures, adjustments, payments, or claims first.");
					return;
				}
			}
			#endregion Autoselect Today's Procedures
			PayPlanVersions payPlanVersions=(PayPlanVersions)PrefC.GetInt(PrefName.PayPlansVersion);
			//guaranteed to have rows selected from here down, verify they are allowed transactions
			bool areStatementsSelected=gridAccount.SelectedIndices.Any(x => table.Rows[x]["StatementNum"].ToString()!="0");
			bool arePayPlanCreditsSelected=false;//Default for PayPlanVersions.NoCharges.
			if(payPlanVersions==PayPlanVersions.AgeCreditsAndDebits || payPlanVersions==PayPlanVersions.AgeCreditsOnly) {
				arePayPlanCreditsSelected=gridAccount.SelectedIndices.Any(x => table.Rows[x]["PayPlanChargeNum"].ToString()!="0" && table.Rows[x]["charges"].ToString()=="");
			}
			else if(payPlanVersions==PayPlanVersions.DoNotAge) {
				arePayPlanCreditsSelected=gridAccount.SelectedIndices.Any(x => table.Rows[x]["PayPlanNum"].ToString()!="0" && table.Rows[x]["charges"].ToString()=="");
			}
			if(areStatementsSelected || arePayPlanCreditsSelected) {
				MsgBox.Show(this,"You can only select procedures, adjustments, payments, or claims.");
				gridAccount.SetAll(false);
				return;
			}
			//At this point, all selected items are procedures, adjustments, payments, or claims.
			//get all ClaimNums from claimprocs for the selected procs
			List<long> listProcClaimNums=ClaimProcs.GetForProcs(gridAccount.SelectedIndices.Where(x => table.Rows[x]["ProcNum"].ToString()!="0")
				.Select(x => PIn.Long(table.Rows[x]["ProcNum"].ToString())).ToList()).FindAll(x => x.ClaimNum!=0).ConvertAll(x => x.ClaimNum);
			//get all ClaimNums for any selected claimpayments
			List<long> listPayClaimNums=gridAccount.SelectedIndices
				.Where(x => table.Rows[x]["ClaimNum"].ToString()!="0" && table.Rows[x]["ClaimPaymentNum"].ToString()=="1")
				.Select(x => PIn.Long(table.Rows[x]["ClaimNum"].ToString())).ToList();
			//prevent user from selecting a claimpayment that is not associated with any of the selected procs
			if(listPayClaimNums.Any(x => !listProcClaimNums.Contains(x))) {
				MsgBox.Show(this,"You can only select claim payments for the selected procedures.");
				gridAccount.SetAll(false);
				return;
			}
			List<long> listPatNums=gridAccount.SelectedIndices
				.Select(x => table.Rows[x]["PatNum"].ToString()).Distinct().Select(x => PIn.Long(x)).ToList();
			List<long> listAdjNums=gridAccount.SelectedIndices
				.Where(x => table.Rows[x]["AdjNum"].ToString()!="0")
				.Select(x => PIn.Long(table.Rows[x]["AdjNum"].ToString())).ToList();
			List<long> listPayNums=gridAccount.SelectedIndices
				.Where(x => table.Rows[x]["PayNum"].ToString()!="0")
				.Select(x => PIn.Long(table.Rows[x]["PayNum"].ToString())).ToList();
			List<long> listProcNums=gridAccount.SelectedIndices
				.Where(x => table.Rows[x]["ProcNum"].ToString()!="0")
				.Select(x => PIn.Long(table.Rows[x]["ProcNum"].ToString())).ToList();
			long patNumStatement=_patient.Guarantor;
			if(listPatNums.Count==1) {//If only one patient is selected
				patNumStatement=listPatNums[0];//Use the patient's info on statement instead of the guarantor's. With Entire Family it can be another member than the one shown.
			}
			Statement statement=CreateLimitedStatementShown(listPatNums,patNumStatement,listPayClaimNums,listAdjNums,listPayNums,listProcNums);
			if(statement==null) {
				return;
			}
			//All printing and emailing will be done from within the form:
			using FormStatementOptions formStatementOptions=new FormStatementOptions();
			formStatementOptions.StatementCur=statement;
			formStatementOptions.ShowDialog();
			if(formStatementOptions.DialogResult!=DialogResult.OK) {
				DeleteStatementsThroughApi(statement);//detached from adjustments, procedurelogs, and paysplits as well
			}
			ModuleSelected(_patient.PatNum);
		}

		private void menuItemLimitedCustom_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(RunAfterPendingAging(() => menuItemLimitedCustom_Click(sender,e))) {//PERF-FIX (2.2): reads the guarantor's aging
				return;
			}
			DataRow dataRow;
			DataTable table=_dataSetMain.Tables["account"];
			#region Autoselect Items
			#region Autoselect Today's Procedures
			if(gridAccount.SelectedIndices.Length==0) {//autoselect procedures
				for(int i=0;i<table.Rows.Count;i++) {//loop through every line showing on screen
					dataRow=table.Rows[i];
					if(dataRow["ProcNum"].ToString()=="0" //ignore items that aren't procs
						|| PIn.Date(dataRow["date"].ToString())!=DateTime.Today //autoselecting todays procs only
						|| PIn.Long(dataRow["PatNum"].ToString())!=_patient.PatNum) //only procs for the current patient
					{
						continue;
					}
					if(i < gridAccount.ListGridRows.Count) {
						gridAccount.SetSelected(i,true);
					}
				}
			}
			#endregion Autoselect Today's Procedures
			List<long> listPatNums=new List<long>();
			List<long> listProcClaimNums=new List<long>();
			List<long> listPayClaimNums=new List<long>();
			List<long> listProcNums=new List<long>();
			List<long> listAdjNums=new List<long>();
			List<long> listPayNums=new List<long>();
			if(gridAccount.SelectedIndices.Length>0) {
				PayPlanVersions payPlanVersions=(PayPlanVersions)PrefC.GetInt(PrefName.PayPlansVersion);
				//guaranteed to have rows selected from here down, verify they are allowed transactions
				bool areStatementsSelected=gridAccount.SelectedIndices.Any(x => table.Rows[x]["StatementNum"].ToString()!="0");
				bool arePayPlanCreditsSelected=false;//Default for PayPlanVersions.NoCharges.
				if(payPlanVersions==PayPlanVersions.AgeCreditsAndDebits || payPlanVersions==PayPlanVersions.AgeCreditsOnly) {
					arePayPlanCreditsSelected=gridAccount.SelectedIndices.Any(x => table.Rows[x]["PayPlanChargeNum"].ToString()!="0" && table.Rows[x]["charges"].ToString()=="");
				}
				else if(payPlanVersions==PayPlanVersions.DoNotAge) {
					arePayPlanCreditsSelected=gridAccount.SelectedIndices.Any(x => table.Rows[x]["PayPlanNum"].ToString()!="0" && table.Rows[x]["charges"].ToString()=="");
				}
				if(areStatementsSelected || arePayPlanCreditsSelected) {
					MsgBox.Show(this,"You can only select procedures, adjustments, payments, or claims.");
					gridAccount.SetAll(false);
					return;
				}
				//get all ClaimNums from claimprocs for the selected procs
				listProcClaimNums=ClaimProcs.GetForProcs(gridAccount.SelectedIndices.Where(x => table.Rows[x]["ProcNum"].ToString()!="0")
					.Select(x => PIn.Long(table.Rows[x]["ProcNum"].ToString())).ToList()).FindAll(x => x.ClaimNum!=0).ConvertAll(x => x.ClaimNum);
				//get all ClaimNums for any selected claimpayments
				listPayClaimNums=gridAccount.SelectedIndices
					.Where(x => table.Rows[x]["ClaimNum"].ToString()!="0" && table.Rows[x]["ClaimPaymentNum"].ToString()=="1")
					.Select(x => PIn.Long(table.Rows[x]["ClaimNum"].ToString())).ToList();
				//prevent user from selecting a claimpayment that is not associatede with any of the selected procs
				if(listPayClaimNums.Any(x => !listProcClaimNums.Contains(x))) {
					MsgBox.Show(this,"You can only select claim payments for the selected procedures.");
					gridAccount.SetAll(false);
					return;
				}
				listPatNums=gridAccount.SelectedIndices
					.Select(x => table.Rows[x]["PatNum"].ToString()).Distinct().Select(x => PIn.Long(x)).ToList();
				listAdjNums=gridAccount.SelectedIndices
					.Where(x => table.Rows[x]["AdjNum"].ToString()!="0")
					.Select(x => PIn.Long(table.Rows[x]["AdjNum"].ToString())).ToList();
				listPayNums=gridAccount.SelectedIndices
					.Where(x => table.Rows[x]["PayNum"].ToString()!="0")
					.Select(x => PIn.Long(table.Rows[x]["PayNum"].ToString())).ToList();
				listProcNums=gridAccount.SelectedIndices
					.Where(x => table.Rows[x]["ProcNum"].ToString()!="0")
					.Select(x => PIn.Long(table.Rows[x]["ProcNum"].ToString())).ToList();
			}
			#endregion
			bool isFamMember=_family.ListPats.Length>1;
			bool isSuperFamMember=_patient.SuperFamily > 0 && Patients.GetPat(_patient.Guarantor).HasSuperBilling;
			List<Patient> listPatientsSuperFamily = new List<Patient>();
			List<Patient> listPatients=new List<Patient>(_family.ListPats);
			//GetSuperFamAccount takes in a statement which will be used to build the account table, so we must build a temporary one to pass in.
			//Will not be inserted, only used to determine behavior of GetSuperFamAccount.
			Statement statement=new Statement();
			//The point of this fake statement is to get all account information to populate the Limited Statement Select window.
			//Purposefully set the StatementType to NotSet so that GetAccount() acts like we are loading the Account module.
			//Setting it to LimitedStatement would be detrimental because GetAccount() would require lists of account entries to limit the DataSet it returns.
			statement.StatementType=StmtType.NotSet;
			statement.IsNew=true;
			statement.PatNum=_patient.PatNum;
			statement.DateRangeFrom=DateTime.MinValue;
			statement.DateRangeTo=DateTime.Today;
			statement.LimitedCustomFamily=EnumLimitedCustomFamily.Patient;
			if(isSuperFamMember) {
				statement.LimitedCustomFamily=EnumLimitedCustomFamily.SuperFamily;
				statement.SuperFamily=_patient.SuperFamily;
				 listPatientsSuperFamily=Patients.GetBySuperFamily(statement.SuperFamily);
				//Only add the families of the super family where the guarantor allows super billing.
				listPatientsSuperFamily=listPatientsSuperFamily.GroupBy(x => x.Guarantor)
					.ToDictionary(x => x.First(y => y.PatNum==x.Key),x => x.ToList())
					.Where(x => x.Key.HasSuperBilling)
					.SelectMany(x => x.Value).ToList();
				listPatients.AddRange(listPatientsSuperFamily);
			}
			else if(isFamMember) {
				statement.LimitedCustomFamily=EnumLimitedCustomFamily.Family;
			}
			listPatients=listPatients.DistinctBy(x=>x.PatNum).ToList();
			if(IsReadThroughApi) {
				DataTable tableRead=null;
				if(!LedgerL.TrySave(this,() => tableRead=OpenPmsDentalBusiness.Api.AccountArea.AccountModuleReads.ReadEntriesForStatement(listPatients))) {//said there
					return;
				}
				table=tableRead;
			}
			else {
				table=AccountModules.GetSuperFamAccount(statement,isComputeAging:false,doIncludePatLName:true,listPatients:listPatients).Tables["account"];
			}
			using FormLimitedStatementSelect formLimitedStatementSelect=new FormLimitedStatementSelect();
			formLimitedStatementSelect.TableAccount=table.Copy();
			formLimitedStatementSelect.ListPatients=IsReadThroughApi ? listPatients : null;
			formLimitedStatementSelect.ListPayClaimNums=listPayClaimNums??new List<long>();
			formLimitedStatementSelect.ListAdjNums=listAdjNums??new List<long>();
			formLimitedStatementSelect.ListPayNums=listPayNums??new List<long>();
			formLimitedStatementSelect.ListProcNums=listProcNums??new List<long>();
			formLimitedStatementSelect.ListPatNums=listPatNums??new List<long>();
			formLimitedStatementSelect.PatCur=_patient;
			if(isSuperFamMember) {
				formLimitedStatementSelect.ListPatNumsSuperFamily=listPatientsSuperFamily.ConvertAll(x=>x.PatNum);
			}
			if(isFamMember) {
				formLimitedStatementSelect.ListPatNumsFamily=_family.GetPatNums();
			}
			if(formLimitedStatementSelect.ShowDialog()!=DialogResult.OK) {
				return;
			}
			listPatNums=formLimitedStatementSelect.ListPatNums;
			listPayClaimNums=formLimitedStatementSelect.ListPayClaimNums;
			listProcNums=formLimitedStatementSelect.ListProcNums;
			listAdjNums=formLimitedStatementSelect.ListAdjNums;
			listPayNums=formLimitedStatementSelect.ListPayNums;
			//At this point, all selected items are procedures, adjustments, payments, or claims.
			Statement statementLimited;
			//Determine if we have selected super fam members.
			bool isSuperFamLimitedStatement=false;
			if(isSuperFamMember) {
				//If any patnums are selected that are not in the family, it must be a super family.
				if(listPatNums.Any(x => !x.In(_family.GetPatNums().ToArray())))	{
					isSuperFamLimitedStatement=true;
				}
			}
			EnumLimitedCustomFamily limitedCustomFamily=EnumLimitedCustomFamily.Family;
			//Figure out which patient deserves to be the PatNum associated to this statement. Start with assumption we will be using the guarantor.
			long patNumStatement=_patient.Guarantor;
			long superFamNum=0;
			if(isSuperFamLimitedStatement) {
				//Only set SuperFamNum if we selected superfam entries.
				limitedCustomFamily=EnumLimitedCustomFamily.SuperFamily;
				patNumStatement=_patient.SuperFamily;
				superFamNum=_patient.SuperFamily;
			}
			else if(listPatNums.Count==1) {
				if(listPatNums[0]==_patient.Guarantor) {
					//This is NOT a super family statement. Therefore, if the patient is the guarantor this is a patient statement.
					limitedCustomFamily=EnumLimitedCustomFamily.Patient;
				}
				else if(listPatNums[0]==_patient.PatNum) {
					//Use patient name on statement.
					patNumStatement=_patient.PatNum;
				}
			}
			statementLimited=CreateLimitedStatementShown(listPatNums,patNumStatement,listPayClaimNums,listAdjNums,listPayNums,listProcNums,superFamily:superFamNum,limitedCustomFamily:limitedCustomFamily);
			if(statementLimited==null) {
				return;
			}
			//All printing and emailing will be done from within the form:
			using FormStatementOptions formStatementOptions=new FormStatementOptions();
			formStatementOptions.StatementCur=statementLimited;
			formStatementOptions.ShowDialog();
			if(formStatementOptions.DialogResult!=DialogResult.OK) {
				DeleteStatementsThroughApi(statementLimited);//detached from adjustments, procedurelogs, and paysplits as well
			}
			ModuleSelected(_patient.PatNum);
		}

		private void menuItemQuickProcs_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(!Security.IsAuthorized(EnumPermType.AccountProcsQuickAdd)) {
				return;
			}
			//One of the QuickCharge menu items was clicked.
			if(sender.GetType()!=typeof(ToolStripMenuItem)) {
				return;
			}
			Def defQuickCharge=_arrayDefsAcctProcQuickAdd[contextMenuQuickProcs.Items.IndexOf((ToolStripMenuItem)sender)-_countQuickProcsLeadingItems];
			string[] stringArrayProcCodes=defQuickCharge.ItemValue.Split(',');
			if(stringArrayProcCodes.Length==0) {
				//No items entered into the definition category.  Notify the user.
				MsgBox.Show(this,"There are no Quick Charge items in Setup | Definitions.  There must be at least one in order to use the Quick Charge drop down menu.");
			}
			List<string> listHiddenProcCodes=ProcedureCodes.GetProcCodesInHiddenCats(stringArrayProcCodes.Select(x => ProcedureCodes.GetCodeNum(x)).ToArray());
			if(listHiddenProcCodes.Count > 0) {
				MessageBox.Show(this,$"{Lan.g(this,"Cannot add the following procedures because they are in a hidden category")}: {string.Join(",",listHiddenProcCodes)}");
				return;
			}
			if(ProceduresArea.IsOn()) {//MA-ROUTE-PROC: one save, with its one line
				QuickCharge_Routed(stringArrayProcCodes);
				return;
			}
			List<string> listProcCodesAdded=new List<string>();
			Provider provider=Providers.GetProv(_patient.PriProv);
			for(int i=0;i<stringArrayProcCodes.Length;i++) {
				if(AddProcAndValidate(stringArrayProcCodes[i],provider)) {
					listProcCodesAdded.Add(stringArrayProcCodes[i]);
				}
			}
			if(listProcCodesAdded.Count>0) {
				SecurityLogs.MakeLogEntry(EnumPermType.AccountProcsQuickAdd,_patient.PatNum
					,Lan.g(this,"The following procedures were added via the Quick Charge button from the Account module")
						+": "+string.Join(",",listProcCodesAdded));
				ModuleSelected(_patient.PatNum);
			}
		}

		private void menuItemReceipt_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(RunAfterPendingAging(() => menuItemReceipt_Click(sender,e))) {//PERF-FIX (2.2): reads the guarantor's aging
				return;
			}
			Statement statement=new Statement();
			statement.PatNum=_patient.PatNum;
			statement.DateSent=DateTime.Today;
			statement.IsSent=true;
			statement.Mode_=StatementMode.InPerson;
			statement.HidePayment=true;
			statement.Intermingled=PrefC.GetBool(PrefName.IntermingleFamilyDefault);
			statement.SinglePatient=!statement.Intermingled;
			statement.IsReceipt=true;
			statement.StatementType=StmtType.NotSet;
			statement.ShowTransSinceBalZero=Statements.GetShowTransSinceBalZeroDefault();
			statement.DateRangeFrom=DateTime.Today;
			statement.DateRangeTo=DateTime.Today;
			statement.Note="";
			statement.NoteBold="";
			Patient guarantor=null;
			if(_patient!=null) {
				guarantor = Patients.GetPat(_patient.Guarantor);
			}
			if(guarantor!=null) {
				statement.IsBalValid=true;
				statement.BalTotal=guarantor.BalTotal;
				statement.InsEst=guarantor.InsEst;
			}
			PrintStatement(statement);
			ModuleSelected(_patient.PatNum);
		}

		///<summary>For the menus, which have no window whose button could be pressed again, and some of which add two: after no answer the same one is sent again when staff say so, and the first is not added a second time.</summary>
		private bool TryAddRepeatCharge(RepeatCharge repeatCharge) {
			return LedgerL.TrySaveClosed(this,() => {
				repeatCharge.RepeatChargeNum=RepeatCharges.InsertAsking(repeatCharge,LedgerL.Ask);
				return true;
			},Lan.g(this,"It isn't known whether this repeating charge was added. Look at the patient's repeating charges in a minute, before you use this menu again."));
		}

		private void menuItemRepeatCanada_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(!ProcedureCodes.GetContainsKey("001")) {
				return;
			}
			UpdatePatientBillingDay(_patient.PatNum);
			RepeatCharge repeatCharge=new RepeatCharge();
			repeatCharge.PatNum=_patient.PatNum;
			repeatCharge.ProcCode="001";
			repeatCharge.ChargeAmt=145;
			repeatCharge.DateStart=DateTime.Today;
			repeatCharge.DateStop=DateTime.Today.AddMonths(11);
			repeatCharge.IsEnabled=true;
			if(!TryAddRepeatCharge(repeatCharge)) {
				ModuleSelected(_patient.PatNum);
				return;
			}
			RepeatCharges.InsertRepeatChargeChangeSecurityLogEntry(repeatCharge,EnumPermType.RepeatChargeCreate,_patient,isAutomated:false);
			repeatCharge=new RepeatCharge();
			repeatCharge.PatNum=_patient.PatNum;
			repeatCharge.ProcCode="001";
			repeatCharge.ChargeAmt=119;
			repeatCharge.DateStart=DateTime.Today.AddYears(1);
			repeatCharge.IsEnabled=true;
			if(!TryAddRepeatCharge(repeatCharge)) {
				ModuleSelected(_patient.PatNum);
				return;
			}
			RepeatCharges.InsertRepeatChargeChangeSecurityLogEntry(repeatCharge,EnumPermType.RepeatChargeCreate,_patient,isAutomated:false);
			ModuleSelected(_patient.PatNum);
		}

		private void MenuItemRepeatEmail_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(!ProcedureCodes.GetContainsKey("008")) {
				return;
			}
			UpdatePatientBillingDay(_patient.PatNum);
			RepeatCharge repeatCharge=new RepeatCharge();
			repeatCharge.PatNum=_patient.PatNum;
			repeatCharge.ProcCode="008";
			repeatCharge.ChargeAmt=89;
			repeatCharge.DateStart=DateTime.Today;
			repeatCharge.IsEnabled=true;
			if(!TryAddRepeatCharge(repeatCharge)) {
				ModuleSelected(_patient.PatNum);
				return;
			}
			RepeatCharges.InsertRepeatChargeChangeSecurityLogEntry(repeatCharge,EnumPermType.RepeatChargeCreate,_patient,isAutomated:false);
			ModuleSelected(_patient.PatNum);
		}

		private void MenuItemRepeatStand_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(!ProcedureCodes.GetContainsKey("001")) {
				return;
			}
			UpdatePatientBillingDay(_patient.PatNum);
			RepeatCharge repeatCharge=new RepeatCharge();
			repeatCharge.PatNum=_patient.PatNum;
			repeatCharge.ProcCode="001";
			repeatCharge.ChargeAmt=179;
			repeatCharge.DateStart=DateTime.Today;
			repeatCharge.DateStop=DateTime.Today.AddMonths(11);
			repeatCharge.IsEnabled=true;
			if(!TryAddRepeatCharge(repeatCharge)) {
				ModuleSelected(_patient.PatNum);
				return;
			}
			RepeatCharges.InsertRepeatChargeChangeSecurityLogEntry(repeatCharge,EnumPermType.RepeatChargeCreate,_patient,isAutomated:false);
			repeatCharge=new RepeatCharge();
			repeatCharge.PatNum=_patient.PatNum;
			repeatCharge.ProcCode="001";
			repeatCharge.ChargeAmt=129;
			repeatCharge.DateStart=DateTime.Today.AddYears(1);
			repeatCharge.IsEnabled=true;
			if(!TryAddRepeatCharge(repeatCharge)) {
				ModuleSelected(_patient.PatNum);
				return;
			}
			RepeatCharges.InsertRepeatChargeChangeSecurityLogEntry(repeatCharge,EnumPermType.RepeatChargeCreate,_patient,isAutomated:false);
			ModuleSelected(_patient.PatNum);
		}

		private void menuItemSalesTax_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(gridAccount.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select at least one procedure.");
				return;
			}
			DataTable table=_dataSetMain.Tables["account"];
			List<long> listProcNumsSelected=new List<long>();
			List<int>listidxs=gridAccount.SelectedIndices.ToList();
			for(int i=0;i<listidxs.Count;i++) {
				if(table.Rows[listidxs[i]]["ProcNum"].ToString()=="0") {
					continue;
				}
				listProcNumsSelected.Add(PIn.Long(table.Rows[listidxs[i]]["ProcNum"].ToString()));
			}
			if(!TryGetOrthoLinked(listProcNumsSelected,out bool isAnyOrthoLinked)) {
				return;
			}
			if(isAnyOrthoLinked) {
				MsgBox.Show(this,"One or more of the selected procedures cannot be adjusted because it is attached to an ortho case." +
					" Please deselect these items and try again.");
				return;
			}
			List<Procedure> listProcedures=Procedures.GetManyProc(listProcNumsSelected,false);
			//Once per procedure, as the automatic sales tax: each time adds the whole tax.
			bool isRouted=LedgerCalls.IsOn();
			List<long> listProcNumsTaxed=new List<long>();
			if(isRouted) {
				if(!LedgerL.TrySave(this,() => listProcNumsTaxed=AdjustmentSaves.CreateSalesTax(_dataSetMain,listProcNumsSelected))) {
					return;
				}
			}
			else {
				listProcNumsTaxed=SalesTaxProcs.GetProcNumsWithSalesTaxAdjustment(listProcNumsSelected);
			}
			List<Procedure> listProceduresTaxed=listProcedures.FindAll(x => listProcNumsTaxed.Contains(x.ProcNum));
			for(int i=0;i<listProcedures.Count && !isRouted;i++) {
				if(!listProceduresTaxed.Contains(listProcedures[i])) {
					Adjustments.CreateAdjustmentForSalesTax(listProcedures[i],true);
				}
			}
			if(listProceduresTaxed.Count>0) {
				MessageBox.Show(Lan.g(this,"These procedures have a sales tax adjustment already, so none was added:")+"\r\n"+string.Join("\r\n",listProceduresTaxed.Select(x => {
					ProcedureCode procedureCode=ProcedureCodes.GetProcCode(x.CodeNum);
					return x.ProcDate.ToShortDateString()+"  "+procedureCode.ProcCode+(x.ToothNum=="" ? "" : "  #"+Tooth.Display(x.ToothNum))+"  "+procedureCode.Descript;
				})));
			}
			if(!isRouted) {
				Signalods.SetInvalid(InvalidType.BillingList);
			}
			ModuleSelected(_patient.PatNum);
		}

		private void menuItemStatementEmail_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(RunAfterPendingAging(() => menuItemStatementEmail_Click(sender,e))) {//PERF-FIX (2.2): reads the guarantor's aging
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.EmailSend)) {
				Cursor=Cursors.Default;
				return;
			}
			Statement statement=new Statement();
			statement.PatNum=_patient.Guarantor;
			statement.DateSent=DateTime.Today;
			statement.IsSent=true;
			statement.Mode_=StatementMode.Email;
			statement.HidePayment=false;
			statement.SinglePatient=false;
			statement.Intermingled=PrefC.GetBool(PrefName.IntermingleFamilyDefault);
			statement.IsReceipt=false;
			statement.StatementType=StmtType.NotSet;
			statement.ShowTransSinceBalZero=Statements.GetShowTransSinceBalZeroDefault();
			statement.DateRangeFrom=DateTime.MinValue;
			if(textDateStart.IsValid()) {
				if(textDateStart.Text!="") {
					statement.DateRangeFrom=PIn.Date(textDateStart.Text);
				}
			}
			statement.DateRangeTo=DateTime.Today;//Needed for payplan accuracy.  Used to be setting to new DateTime(2200,1,1);
			if(textDateEnd.IsValid()) {
				if(textDateEnd.Text!="") {
					statement.DateRangeTo=PIn.Date(textDateEnd.Text);
				}
			}
			statement.Note="";
			statement.NoteBold="";
			Patient patientGuarantor = null;
			if(_patient!=null) {
				patientGuarantor = Patients.GetPat(_patient.Guarantor);
			}
			if(patientGuarantor!=null) {
				statement.IsBalValid=true;
				statement.BalTotal=patientGuarantor.BalTotal;
				statement.InsEst=patientGuarantor.InsEst;
			}
			//It's pointless to give the user the window to select statement options, because they could just as easily have hit the More Options dropdown, then Email from there.
			PrintStatement(statement);
			ModuleSelected(_patient.PatNum);
		}

		private void menuItemStatementMore_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(RunAfterPendingAging(() => menuItemStatementMore_Click(sender,e))) {//PERF-FIX (2.2): reads the guarantor's aging
				return;
			}
			Statement statement=new Statement();
			statement.PatNum=_patient.PatNum;
			statement.DateSent=DateTime.Today;
			statement.IsSent=false;
			statement.Mode_=StatementMode.InPerson;
			statement.HidePayment=false;
			statement.SinglePatient=false;
			statement.Intermingled=PrefC.GetBool(PrefName.IntermingleFamilyDefault);
			statement.IsReceipt=false;
			statement.StatementType=StmtType.NotSet;
			statement.ShowTransSinceBalZero=Statements.GetShowTransSinceBalZeroDefault();
			statement.DateRangeFrom=DateTime.MinValue;
			statement.DateRangeFrom=DateTime.MinValue;
			if(textDateStart.IsValid()) {
				if(textDateStart.Text!="") {
					statement.DateRangeFrom=PIn.Date(textDateStart.Text);
				}
			}
			statement.DateRangeTo=DateTime.Today;//Needed for payplan accuracy.//new DateTime(2200,1,1);
			if(textDateEnd.IsValid()) {
				if(textDateEnd.Text!="") {
					statement.DateRangeTo=PIn.Date(textDateEnd.Text);
				}
			}
			statement.Note="";
			statement.NoteBold="";
			Patient guarantor=null;
			if(_patient!=null) {
				guarantor=Patients.GetPat(_patient.Guarantor);
			}
			if(guarantor!=null) {
				statement.IsBalValid=true;
				statement.BalTotal=guarantor.BalTotal;
				statement.InsEst=guarantor.InsEst;
			}
			//All printing and emailing will be done from within the form:
			using FormStatementOptions formStatementOptions=new FormStatementOptions();
			SetReads(formStatementOptions);
			statement.IsNew=true;
			ApplyServiceDateViewToNewStatement(statement);//M2-SDV
			formStatementOptions.StatementCur=statement;
			formStatementOptions.ShowDialog();
			ModuleSelected(_patient.PatNum);
		}

		private void menuItemStatementWalkout_Click(object sender,EventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(RunAfterPendingAging(() => menuItemStatementWalkout_Click(sender,e))) {//PERF-FIX (2.2): reads the guarantor's aging
				return;
			}
			Statement statement=new Statement();
			statement.PatNum=_patient.PatNum;
			statement.DateSent=DateTime.Today;
			statement.IsSent=true;
			statement.Mode_=StatementMode.InPerson;
			statement.HidePayment=true;
			statement.Intermingled=PrefC.GetBool(PrefName.IntermingleFamilyDefault);
			statement.SinglePatient=!statement.Intermingled;
			statement.IsReceipt=false;
			statement.StatementType=StmtType.NotSet;
			statement.ShowTransSinceBalZero=Statements.GetShowTransSinceBalZeroDefault();
			statement.DateRangeFrom=DateTime.Today;
			statement.DateRangeTo=DateTime.Today;
			statement.Note="";
			statement.NoteBold="";
			Patient guarantor=null;
			if(_patient!=null) {
				guarantor=Patients.GetPat(_patient.Guarantor);
			}
			if(guarantor!=null) {
				statement.IsBalValid=true;
				statement.BalTotal=guarantor.BalTotal;
				statement.InsEst=guarantor.InsEst;
			}
			PrintStatement(statement);
			ModuleSelected(_patient.PatNum);
		}

		private void menuItemSnipAttachment_Click(object sender,EventArgs e) {
			DataTable table=_dataSetMain.Tables["account"];
			//Guaranteed to be exactly one claim selected (among possible other selections)
			int idxClaimSelected=gridAccount.SelectedIndices.ToList().Find(x => table.Rows[x]["ClaimNum"].ToString()!="0");
			long claimNum=PIn.Long(table.Rows[idxClaimSelected]["ClaimNum"].ToString());
			if(claimNum==0) {
				return;
			}
			Claim claim=Claims.GetClaim(claimNum);
			if(!ValidateRightClickDXC(claim)) {
				return;
			}
			FormClaimAttachSnipDXC formClaimAttachSnipDXC=new FormClaimAttachSnipDXC();
			formClaimAttachSnipDXC.ClaimCur=claim;
			formClaimAttachSnipDXC.Patient=ClaimL.GetPatientOfClaim(claim,_patient);
			formClaimAttachSnipDXC.Show();
		}

		private void menuItemSelectImage_Click(object sender,EventArgs e) {
			DataTable table=_dataSetMain.Tables["account"];
			//Guaranteed to be exactly one claim selected (among possible other selections)
			int idxClaimSelected=gridAccount.SelectedIndices.ToList().Find(x => table.Rows[x]["ClaimNum"].ToString()!="0");
			long claimNum=PIn.Long(table.Rows[idxClaimSelected]["ClaimNum"].ToString());
			if(claimNum==0) {
				return;
			}
			Claim claim=Claims.GetClaim(claimNum);
			if(!ValidateRightClickDXC(claim)) {
				return;
			}
			using FormImagePickerDXC formImagePickerDXC=new FormImagePickerDXC();
			formImagePickerDXC.PatientCur=ClaimL.GetPatientOfClaim(claim,_patient);
			formImagePickerDXC.ClaimCur=claim;
			formImagePickerDXC.ShowDialog();
		}

		private void menuItemPasteAttachment_Click(object sender,EventArgs e) {
			DataTable table=_dataSetMain.Tables["account"];
			//Guaranteed to be exactly one claim selected (among possible other selections)
			int idxClaimSelected=gridAccount.SelectedIndices.ToList().Find(x => table.Rows[x]["ClaimNum"].ToString()!="0");
			long claimNum=PIn.Long(table.Rows[idxClaimSelected]["ClaimNum"].ToString());
			if(claimNum==0) {
				return;
			}
			Claim claim=Claims.GetClaim(claimNum);
			if(!ValidateRightClickDXC(claim)) {
				return;
			}
			FormClaimAttachPasteDXC formClaimAttachPasteDXC=new FormClaimAttachPasteDXC();
			formClaimAttachPasteDXC.ClaimCur=claim;
			formClaimAttachPasteDXC.PatientCur=ClaimL.GetPatientOfClaim(claim,_patient);
			formClaimAttachPasteDXC.Show();
		}

		private void menuItemAttachmentHistory_Click(object sender,EventArgs e) {
			DataTable table=_dataSetMain.Tables["account"];
			//Guaranteed to be exactly one claim selected (among possible other selections)
			int idxClaimSelected=gridAccount.SelectedIndices.ToList().Find(x => table.Rows[x]["ClaimNum"].ToString()!="0");
			long claimNum=PIn.Long(table.Rows[idxClaimSelected]["ClaimNum"].ToString());
			if(claimNum==0) {
				return;
			}
			Claim claim=Claims.GetClaim(claimNum);
			if(!ValidateRightClickDXC(claim)) {//Validation now needed for sending Narratives
				return;
			}
			using FormClaimAttachHistory formClaimAttachHistory=new FormClaimAttachHistory();
			formClaimAttachHistory.ClaimCur=claim;
			formClaimAttachHistory.PatientCur=ClaimL.GetPatientOfClaim(claim,_patient);
			formClaimAttachHistory.ShowDialog();
		}
		#endregion Methods - Event Handlers MenuItem

		#region Methods - Event Handlers Parent
		private void Parent_MouseWheel(Object sender,MouseEventArgs e) {
			if(Visible) {
				this.OnMouseWheel(e);
			}
		}
		#endregion Methods - Event Handlers Parent

		#region Methods - Event Handlers TaskGoToEvent
		public void TaskGoToEvent(object sender,CancelEventArgs e) {
			FormTaskEdit formTaskEdit=(FormTaskEdit)sender;
			TaskObjectType taskObjectType=formTaskEdit.TaskObjectTypeGoTo;
			long keyNum=formTaskEdit.KeyNumGoTo;
			if(taskObjectType==TaskObjectType.None) {
				return;
			}
			if(taskObjectType==TaskObjectType.Patient) {
				if(keyNum!=0) {
					Patient patient=Patients.GetPat(keyNum);
					GlobalFormOpenDental.PatientSelected(patient,false);
					ModuleSelected(patient.PatNum);
					return;
				}
			}
			if(taskObjectType==TaskObjectType.Appointment) {
				//There's nothing to do here, since we're not in the appt module.
				return;
			}
		}
		#endregion Methods - Event Handlers TaskGoToEvent 

		#region Methods - Event Handlers Text Fields
		private void textFinNote_Leave(object sender,EventArgs e) {
			UpdateFinNote();
		}

		private void textFinNote_TextChanged(object sender,EventArgs e) {
			IsFinNoteChanged=true;
		}

		private void textQuickCharge_CaptureChange(object sender,EventArgs e) {
			if(textQuickProcs.Visible) {
				textQuickProcs.Capture=true;
			}
		}

		private void textQuickCharge_FocusLost(object sender,EventArgs e) {
			textQuickProcs.Text="";
			textQuickProcs.Visible=false;
			textQuickProcs.Capture=false;
		}

		private void textQuickCharge_KeyDown(object sender,KeyEventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			//This is only the KeyDown event, user can still type if we return here.
			if(e.KeyCode!=Keys.Enter || IsHoldingCommands) {
				return;
			}
			textQuickProcs.Visible=false;
			textQuickProcs.Capture=false;
			e.Handled=true;//Suppress the "ding" in windows when pressing enter.
			e.SuppressKeyPress=true;//Suppress the "ding" in windows when pressing enter.
			if(textQuickProcs.Text=="") {
				return;
			}
			string quickProcText=textQuickProcs.Text;//because the text seems to disappear from textbox in menu bar when MsgBox comes up.
			Provider provider=Providers.GetProv(_patient.PriProv);
			if(AddProcAndValidate(quickProcText,provider)) {
				if(!ProceduresArea.IsOn()) {//MA-ROUTE-PROC: else the API logged it
					SecurityLogs.MakeLogEntry(EnumPermType.AccountProcsQuickAdd,_patient.PatNum
						,Lan.g(this,"The following procedures were added via the Quick Charge button from the Account module")
							+": "+string.Join(",",quickProcText));
				}
				ModuleSelected(_patient.PatNum);
			}
			textQuickProcs.Text="";
		}

		private void textQuickCharge_MouseClick(object sender,MouseEventArgs e) {
			if(e.X<0 || e.X>textQuickProcs.Width ||e.Y<0 || e.Y>textQuickProcs.Height) {
				textQuickProcs.Text="";
				textQuickProcs.Visible=false;
				textQuickProcs.Capture=false;
			}
		}

		private void textUrgFinNote_Leave(object sender,EventArgs e) {
			//need to skip this if selecting another module. Handled in ModuleUnselected due to click event
			UpdateUrgFinNote();
		}

		private void textUrgFinNote_TextChanged(object sender,EventArgs e) {
			IsUrgFinNoteChanged=true;
		}
		#endregion Methods - Event Handlers Text Fields

		#region Methods - Event Handlers ToolBarMain
		private void ToolBarMain_ButtonClick(object sender,ODToolBarButtonClickEventArgs e) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(RunAfterPendingAging(() => ToolBarMain_ButtonClick(sender,e))) {//PERF-FIX (2.2): reads the guarantor's aging
				return;
			}
			if(e.Button.Tag.GetType()==typeof(string)) {
				if(Patients.GetPat(_patient.PatNum).PatStatus==PatientStatus.Deleted) {
					MsgBox.Show(this, "Selected patient has been deleted by another workstation.");
					return;
				}
				//standard predefined button
				switch(e.Button.Tag.ToString()) {
					//case "Patient":
					//	OnPat_Click();
					//	break;
					case "Payment":
						if(Plugins.HookMethod(this,"ContrAccount.ToolBarMain_ButtonClick_Payment")) {
							break;
						}
						bool isTsiPayment=TsiTransLogs.IsTransworldEnabled(_patient.ClinicNum)
							&& Patients.IsGuarCollections(_patient.Guarantor,includeSuspended:false)
							&& !MsgBox.Show(this,MsgBoxButtons.YesNo,"The guarantor of this family has been sent to TSI for a past due balance.  "
								+"Is the payment you are applying directly from the debtor or guarantor?\r\n\r\n"
								+"Yes - this payment is directly from the debtor/guarantor\r\n\r\n"
								+"No - this payment is from TSI");
						List<InputBoxParam> listInputBoxParams=new List<InputBoxParam>();
						InputBoxParam inputBoxParam=new InputBoxParam();
						inputBoxParam.InputBoxType_=InputBoxType.ValidDouble;
						inputBoxParam.LabelText=Lan.g(this,"Please enter an amount: ");
						listInputBoxParams.Add(inputBoxParam);
						if(_family.ListPats.Length>1) {
							inputBoxParam=new InputBoxParam();
							inputBoxParam.SizeParam=new System.Windows.Size(120,20);
							inputBoxParam.InputBoxType_=InputBoxType.CheckBox;
							inputBoxParam.Text=Lan.g(this," - Prefer this patient");
							listInputBoxParams.Add(inputBoxParam);
						}
						Func<string, bool> funcOkClick=new Func<string, bool>((text) => {
							if(text=="") {
								MsgBox.Show(this,"Please enter a value.");
								return false;//Should stop user from continuing to payment window.
							}
							return true;//Allow user to the payment window.
							});
						InputBox inputBox=new InputBox(listInputBoxParams);
						inputBox.FuncOkClick=funcOkClick;
						Plugins.HookAddCode(this,"ContrAccount.ToolBarMain_ButtonClick_paymentInputBox",inputBox,_patient);
						inputBox.ShowDialog();
						if(inputBox.IsDialogCancel) {
							break;
						}
						Plugins.HookAddCode(this,"ControlAccount.ToolBarMain_ButtonClick_afterPaymentInputBox",inputBox,_patient);
						bool preferCurrentPat=false;
						if(inputBox.BoolResult) {
							preferCurrentPat=true;
						}
						toolBarButPay_Click(PIn.Double(inputBox.StringResult),preferCurrentPat:preferCurrentPat,isTsiPayment:isTsiPayment);
						break;
					case "Adjustment":
						toolBarButAdj_Click();
						break;
					case "Insurance":
						if(RunAfterOlderEntries(() => ToolBarMain_ButtonClick(sender,e))) {//READS-RD6
							return;
						}
						CreateClaimDataWrapper createClaimDataWrapper=ClaimL.GetCreateClaimDataWrapper(GetPatientWhole(_patient),GetFamilyWhole(),GetCreateClaimItemsFromUI(),true);
						if(createClaimDataWrapper.HasError) {
							break;
						}
						createClaimDataWrapper=ClaimL.CreateClaimFromWrapper(true,createClaimDataWrapper);
						if(!createClaimDataWrapper.HasError || createClaimDataWrapper.ShouldRefresh) {
							ModuleSelected(_patient.PatNum);
						}
						break;
					case "PayPlan":
						contextMenuPayPlan.Show(ToolBarMain,new Point(e.Button.Bounds.Location.X,e.Button.Bounds.Height));
						break;
					case "InstallPlan":
						toolBarButInstallPlan_Click();
						break;
					case "RepeatCharge":
						toolBarButRepeatCharge_Click();
						break;
					case "Statement":
						//The reason we are using a delegate and BeginInvoke() is because of a Microsoft bug that causes the Print Dialog window to not be in focus			
						//when it comes from a toolbar click.
						//https://social.msdn.microsoft.com/Forums/windows/en-US/681a50b4-4ae3-407a-a747-87fb3eb427fd/first-mouse-click-after-showdialog-hits-the-parent-form?forum=winforms
						ToolBarClick toolBarClick=toolBarButStatement_Click;
						PostForPatient(toolBarClick);
						break;
					case "QuickProcs":
						toolBarButQuickProcs_Click();
						break;
				}
			}
			else if(e.Button.Tag.GetType()==typeof(Program)) {
				WpfControls.ProgramL.Execute(((Program)e.Button.Tag).ProgramNum,_patient?.PatNum??0,() => GetPatientWhole(_patient),
					ProgramLinkSelectedProcs.FromLedgerRows(_dataSetMain?.Tables["account"],gridAccount.SelectedIndices));
			}
			Plugins.HookAddCode(this,"ContrAccount.ToolBarMain_ButtonClick_end",_patient,e);
		}
		#endregion Methods - Event Handlers ToolBarMain

		#region Methods - Public
		///<summary></summary>
		public void InitializeOnStartup() {
			if(_isInitializedOnStartup) {
				return;
			}
			_isInitializedOnStartup=true;
			//can't use Lan.F(this);
			Lan.C(this,
				labelStartDate,
				labelEndDate,
				label2,//label2 is the 'Family Aging' text.
				label7,//label7 is the '0-30' text.
				label6,//label6 is the '31-60' text.
				label5,//label5 is the '61-90' text.
				label3,//label3 is the 'over 90' text.
				labelUrgFinNote,
				labelFamFinancial,
				tabControlAccount,
				gridAccount,
				gridAcctPat,
				gridComm,
				gridPatInfo,
				gridPayPlan,
				gridRepeat,
				labelDisRem,
				label21,//label21 is the 'TOTAL  Owed w/ Plan:' text.
				labelInsEst,
				labelBalance,
				labelPatEstBal,
				labelUnearned,
				labelInsRem,
				labelTotal,
				tabMain,
				tabShow,
				butToday,
				but45days,
				but90days,
				butDatesAll,
				butRefresh,
				checkShowCommAuto,
				checkShowCompletePayPlans,
				checkShowFamilyComm,
				checkShowDetail,
				butServiceDateView,
				butCreditCard,
				groupBoxFamilyIns,
				label4,//label4 is the 'Primary' text.
				label8,//label8 is the 'Annual Max' text.
				label9,//label9 is the 'Secondary' text.
				label17,//label17 is the 'Fam Ded' text.
				groupBoxIndIns,
				label10,//label10 is also 'Primary' text.
				label11,//label11 is also 'Annual Max' text.
				label18,//label18 is the 'Ded Remain' text.
				label12,//label12 is the 'Deductible' text.
				label13,//label13 is the 'Ins Used' text.
				label14,//label14 is the 'Remaining' text.
				label15,//label15 is the 'Pending' text.
				label16//label16 is also 'Secondary' text.
			);
			Lan.C(this,contextMenuIns,contextMenuStatement);
			LayoutToolBar();
			textQuickProcs.AcceptsTab=true;
			textQuickProcs.KeyDown+=textQuickCharge_KeyDown;
			textQuickProcs.MouseDown+=textQuickCharge_MouseClick;
			textQuickProcs.MouseCaptureChanged+=textQuickCharge_CaptureChange;
			textQuickProcs.LostFocus+=textQuickCharge_FocusLost;
			//This just makes the patient information grid show up or not.
			_listDisplayFieldsPatInfo=DisplayFields.GetForCategory(DisplayFieldCategory.AccountPatientInformation);
			LayoutPanels();//Only place that we call this outside of LayoutPanelsAndRefreshMainGrids() since no grid data has been loaded yet
			splitContainerAccountCommLog.SplitterDistance=splitContainerParent.Panel2.Height * 3/5;//Make Account grid slightly bigger than commlog
			checkShowFamilyComm.Checked=PrefC.GetBoolSilent(PrefName.ShowAccountFamilyCommEntries,true);
			checkShowCompletePayPlans.Checked=PrefC.GetBool(PrefName.AccountShowCompletedPaymentPlans);
			InitializeServiceDateView();//M2-SDV
			Plugins.HookAddCode(this,"ContrAccount.InitializeOnStartup_end");
		}

		///<summary>Causes the toolbar to be laid out again.</summary>
		public void LayoutToolBar() {
			ToolBarMain.Buttons.Clear();
			ODToolBarButton toolBarButton;
			_butPayment=new ODToolBarButton(Lan.g(this,"Payment"),EnumIcons.Payment,"","Payment");
			_butPayment.Style=ODToolBarButtonStyle.DropDownButton;
			_butPayment.ContextMenuStripDropDown=contextMenuPayment;
			ToolBarMain.Buttons.Add(_butPayment);
			toolBarButton=new ODToolBarButton(Lan.g(this,"Adjustment"),EnumIcons.Adjustment,"","Adjustment");
			toolBarButton.Style=ODToolBarButtonStyle.DropDownButton;
			toolBarButton.ContextMenuStripDropDown=contextMenuAdjust;
			ToolBarMain.Buttons.Add(toolBarButton);
			toolBarButton=new ODToolBarButton(Lan.g(this,"New Claim"),EnumIcons.Insurance,"","Insurance");
			toolBarButton.Style=ODToolBarButtonStyle.DropDownButton;
			toolBarButton.ContextMenuStripDropDown=contextMenuIns;
			ToolBarMain.Buttons.Add(toolBarButton);
			ToolBarMain.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			toolBarButton=new ODToolBarButton(Lan.g(this,"Payment Plan"),-1,"","PayPlan");
			toolBarButton.Style=ODToolBarButtonStyle.DropDownButton;
			toolBarButton.ContextMenuStripDropDown=contextMenuPayPlan;
			ToolBarMain.Buttons.Add(toolBarButton);
			ToolBarMain.Buttons.Add(new ODToolBarButton(Lan.g(this,"Installment Plan"),-1,"","InstallPlan"));
			ToolBarMain.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			_butQuickProcs=new ODToolBarButton(Lan.g(this,"Quick Procs"),-1,"","QuickProcs");
			_butQuickProcs.Style=ODToolBarButtonStyle.DropDownButton;
			_butQuickProcs.ContextMenuStripDropDown=contextMenuQuickProcs;
			contextMenuQuickProcs.Opening+=contextMenuQuickProcs_Popup;
			ToolBarMain.Buttons.Add(_butQuickProcs);
			if(!PrefC.GetBool(PrefName.EasyHideRepeatCharges)) {
				toolBarButton=new ODToolBarButton(Lan.g(this,"Repeating Charge"),-1,"","RepeatCharge");
				toolBarButton.Style=ODToolBarButtonStyle.NormalButton;
				ToolBarMain.Buttons.Add(toolBarButton);
			}
			ToolBarMain.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			toolBarButton=new ODToolBarButton(Lan.g(this,"Statement"),EnumIcons.Print,"","Statement");
			toolBarButton.Style=ODToolBarButtonStyle.DropDownButton;
			//No DropDownMenu since Open Dental 26.2: the arrow opens the Statement Options window, which lists the entries of contextMenuStatement
			//(ToolBarMain_ButtonDropDownClick, ControlAccount.StatementOptions.cs, P262-BILLING).
			ToolBarMain.Buttons.Add(toolBarButton);
			ProgramL.LoadToolBar(ToolBarMain,EnumToolBar.AccountModule);
			ToolBarMain.Invalidate();
			Plugins.HookAddCode(this,"ContrAccount.LayoutToolBar_end",_patient);
			UpdateToolbarButtons();
		}

		///<summary>FB-2c (docs/specs/fb2-modules-side-by-side.md, 5.6): raised at the end of every refresh of the module, with the patient it now shows,
		///so the main window can refresh the other modules on screen after this one changed data.</summary>
		public event EventHandler<long> ModuleRefreshed;

		///<summary></summary>
		public void ModuleSelected(long patNum) {
			ModuleSelected(patNum,false);
		}

		///<summary></summary>
		private void ModuleSelected(long patNum,bool isSelectingFamily) {
			if(_superFamPrefEnabled!=PrefC.GetBool(PrefName.ShowFeatureSuperfamilies)) {
				_superFamPrefEnabled=PrefC.GetBool(PrefName.ShowFeatureSuperfamilies);
				ToggleUseSuperFamCheckboxEnabled(_superFamPrefEnabled);
			}
			UserOdPref userOdPrefProcBreakdown=ServiceDateViewUserPrefs.GetProcBreakdownPref(Security.CurUser.UserNum);//Fkey 0 only (M2-SDV).
			UserOdPref userOdPrefShowAutoCommlog=UserOdPrefs.GetByUserAndFkeyType(Security.CurUser.UserNum,UserOdFkeyType.ShowAutomatedCommlog).FirstOrDefault();
			if(userOdPrefProcBreakdown==null) {
				checkShowDetail.Checked=true;
			}
			else {
				checkShowDetail.Checked=PIn.Bool(userOdPrefProcBreakdown.ValueString);
			}
			if(userOdPrefShowAutoCommlog==null) {
				checkShowCommAuto.Checked=true;
			}
			else {
				checkShowCommAuto.Checked=PIn.Bool(userOdPrefShowAutoCommlog.ValueString);
			}
			if(IsReadThroughApi) {//READS-RD6
				AccountAsk(patNum,isSelectingFamily);
				return;
			}
			Logger.LogAction("RefreshModuleData",LogPath.AccountModule,() => RefreshModuleData(patNum,isSelectingFamily));
			if(_patient!=null && _patient.PatStatus==PatientStatus.Deleted) {
				MsgBox.Show("Selected patient has been deleted by another workstation.");
				PatientL.RemoveFromMenu(_patient.PatNum);
				GlobalFormOpenDental.PatientSelected(new Patient(),false);
				RefreshModuleData(0,isSelectingFamily);
			}
			if(_patient!=null && _patient.PatStatus==PatientStatus.Archived && !Security.IsAuthorized(EnumPermType.ArchivedPatientSelect,suppressMessage:true)) {
				GlobalFormOpenDental.PatientSelected(new Patient(),false);
				RefreshModuleData(0,isSelectingFamily);
			}
			if(_patient!=null) {//Only when a patient is selected
				ShowProceduresNotComplete(AccountModules.GetProceduresNotComplete(_loadData.DataSetMain.Tables["account"]));
			}
			Logger.LogAction("RefreshModuleScreen",LogPath.AccountModule,() => RefreshModuleScreen(isSelectingFamily));
			StartAgingAfterShow(isSelectingFamily);
			AccountSelectedEnd(patNum,isSelectingFamily);
		}

		///<summary>What follows the drawing of a patient that was asked for.</summary>
		private void AccountSelectedEnd(long patNum,bool isSelectingFamily) {
			ODEvent.Fire(ODEventType.ModuleSelected,_loadData);
			Plugins.HookAddCode(this,"ContrAccount.ModuleSelected_end",patNum,isSelectingFamily);
			ModuleRefreshed?.Invoke(this,_patient?.PatNum??0);//FB-2c
		}

		///<summary>Warns the user if they have any incomplete procs attached to claims.</summary>
		private void ShowProceduresNotComplete(List<Procedure> listProcedures) {
			if(listProcedures.Count==0) {
				return;
			}
			StringBuilder stringBuilder=new StringBuilder(Lans.g(this,"The following procedure(s) are incomplete and attached to claim(s). It is recommended that all procedures attached to claims be completed")+":\r\n");
			for(int i=0;i<listProcedures.Count;i++) {
				stringBuilder.AppendLine(listProcedures[i].ProcDate.ToShortDateString()+"\t"+Procedures.GetDescription(listProcedures[i],forAccount:true));
			}
			MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(stringBuilder.ToString());
			msgBoxCopyPaste.Show();
		}

		#region PERF-FIX: the aging after the module shows
		///<summary>PERF-FIX (2.2): the module shows the aging stored last; the family's aging runs now off the UI thread, and the aging boxes show its
		///figures when they come, if the module still shows that refresh.</summary>
		private void StartAgingAfterShow(bool isSelectingFamily) {
			if(!_isAgingDeferred || _patient==null || _family==null) {
				_accountAgingAfterShow.Clear();
				return;
			}
			_isSelectingFamilyAging=isSelectingFamily;
			long ticket=_accountAgingAfterShow.Start(_patient.Guarantor);
			_=ApplyAgingAfterShowAsync(ticket);
		}

		private async System.Threading.Tasks.Task ApplyAgingAfterShowAsync(long ticket) {
			List<AccountAgingFigures> listAgingFigures;
			try {
				listAgingFigures=await _accountAgingAfterShow.GetPendingAsync();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("Aging: the family's figures could not be read after its aging: "+ex.GetType().Name);
				return;
			}
			ApplyAgingFigures(ticket,listAgingFigures);
		}

		///<summary>Copies the figures into the family the module shows, when ticket is still its latest refresh, and fills the aging boxes again.
		///Idempotent.</summary>
		private void ApplyAgingFigures(long ticket,List<AccountAgingFigures> listAgingFigures) {
			if(listAgingFigures==null || IsDisposed || !_accountAgingAfterShow.IsLatest(ticket) || _family==null) {
				return;
			}
			for(int i=0;i<listAgingFigures.Count;i++) {
				for(int j=0;j<_family.ListPats.Length;j++) {
					listAgingFigures[i].ApplyTo(_family.ListPats[j]);
				}
				if(_patient!=null) {
					listAgingFigures[i].ApplyTo(_patient);
				}
			}
			Logger.LogAction("FillAging",LogPath.AccountModule,() => FillAging(_isSelectingFamilyAging));
		}

		///<summary>PERF-FIX (2.2): an action that reads the guarantor's aging (a statement, a payment, a payment plan) calls this first. False when no
		///aging is pending: the action goes on now. True when it is: the action runs again on the UI thread once the aging is done (or refused), and
		///the caller returns. Never blocks the UI thread.</summary>
		private bool RunAfterPendingAging(Action action) {
			System.Threading.Tasks.Task<List<AccountAgingFigures>> task=_accountAgingAfterShow.GetPendingAsync();
			if(task.IsCompleted) {
				return false;
			}
			_=RunAfterAgingAsync(task,_accountAgingAfterShow.GetTicket(),action,_patient?.PatNum??0);
			return true;
		}

		///<summary>The rest of a command, as a click of its own. It was meant for the patient shown now: when another one is shown or on the way by then, it is not done.</summary>
		private void PostForPatient(ToolBarClick toolBarClick) {
			long patNum=_patient?.PatNum??0;
			BeginInvoke(() => {
				if((_patient?.PatNum??0)==patNum) {
					toolBarClick();
				}
			});
		}

		private async System.Threading.Tasks.Task RunAfterAgingAsync(System.Threading.Tasks.Task<List<AccountAgingFigures>> task,long ticket,Action action,long patNum) {
			try {
				ApplyAgingFigures(ticket,await task);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("Aging: the family's figures could not be read after its aging: "+ex.GetType().Name);
			}
			if(IsDisposed || !IsHandleCreated || (_patient?.PatNum??0)!=patNum) {//or another patient was chosen meanwhile: the command was not for them
				return;
			}
			PostForPatient(() => action());//as a click of its own: an exception in it goes where a click's goes
		}
		#endregion PERF-FIX: the aging after the module shows

		private void ToggleUseSuperFamCheckboxEnabled(bool prefEnabled) {
			if(prefEnabled) {
				checkUseSuperFam.Visible=true;
				checkUseSuperFam.Enabled=true;
			}
			else {
				checkUseSuperFam.Checked=false;
				_useSuperFam=false;
				checkUseSuperFam.Visible=false;
				checkUseSuperFam.Enabled=false;
			}
		}

		///<summary>Used when jumping to this module and directly to a claim.</summary>
		public void ModuleSelected(long patNum,long claimNum) {
			ModuleSelected(patNum);
			if(IsReadThroughApi) {//READS-RD6: an old claim is among the entries that come last
				_apiScreenAccount.WhenAllHere(() => SelectClaim(claimNum));
				return;
			}
			SelectClaim(claimNum);
		}

		private void SelectClaim(long claimNum) {
			if(_dataSetMain==null) {
				return;
			}
			DataTable table=_dataSetMain.Tables["account"];
			for(int i=0;i<table.Rows.Count;i++) {
				if(table.Rows[i]["ClaimPaymentNum"].ToString()!="0") {//claimpayment
					continue;
				}
				if(table.Rows[i]["ClaimNum"].ToString()=="0") {//not a claim or claimpayment
					continue;
				}
				long claimNumRow=PIn.Long(table.Rows[i]["ClaimNum"].ToString());
				if(claimNumRow!=claimNum) {
					continue;
				}
				if(i<gridAccount.ListGridRows.Count) {
					gridAccount.SetSelected(i,true);
				}
			}
		}

		///<summary></summary>
		public void ModuleUnselected() {
			UpdateUrgFinNote(EnumNoteSave.BoxReplaced);
			UpdateFinNote(EnumNoteSave.BoxReplaced);
			if(IsReadThroughApi && _apiScreenAccount!=null) {//READS-RD6: the next time is an opening again, of whomever, and nothing of this patient shows until then
				AccountClear();
			}
			_family=null;
			_repeatChargeArray=null;
			_patNumLast=0;//Clear out the last pat num so that a security log gets entered that the module was "visited" or "refreshed".
			Plugins.HookAddCode(this,"ContrAccount.ModuleUnselected_end");
		}

		///<summary>TYPED-TEXT: the program closes, after ControlChart.ProgramCloses has waited for the notes under way. One that was refused in the background is back in its box by now, and nothing else leaves the module: it is
		///saved, or shown to be copied.</summary>
		public void ProgramCloses() {
			if(Security.CurUser==null) {
				return;
			}
			Invoke((Action)(() => { }));//runs what was sent to this module
			UpdateUrgFinNote(EnumNoteSave.BoxReplaced);//as when the module is left. An emptied box too: nothing has been taken down yet, so the user emptied it
			UpdateFinNote(EnumNoteSave.BoxReplaced);
		}

		/// <summary>Only for use in FormOpenDental.cs form deactivate event handler. Used to prevent a bug that would clear out the FamUrgFinNote when closing the program sometimes.
		/// There is a case where a user has a note on load, intentionally clears that note and OD is shutdown via shutdown signal or other process termination before they leave the textbox. This will result in the note that they deleted not being updated and still being present when OD is opened again as if the changes made were not committed.</summary>
		public bool canUpdateFinNote() {
			if(IsFinNoteChanged) {
				if(textFinNote.Text=="" && _famFinNoteOnLoad != textFinNote.Text) {
					return false;
				}
			}
			return true;
		}

		public void UpdateFinNote(EnumNoteSave noteSave=EnumNoteSave.BoxLeft) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(_family==null) {
				return;
			}

			if(IsFinNoteChanged) {
				PatientNote patientNoteOld=_patientNote.Copy();
				PatientNote patientNoteShown=_patientNote;
				long guarantor=_patient.Guarantor;
				string famFinancial=TypedNotes.OfFamily(textFinNote.Text,() => patientNoteOld.FamFinancial,_patient.PatNum);
				if(famFinancial!=textFinNote.Text) {
					textFinNote.Text=famFinancial;//the box shows what is stored
				}
				_patientNote.FamFinancial=famFinancial;
				_famFinNoteOnLoad=famFinancial;//what is typed after this begins from it, also when the account is drawn anew (FillNotesRead)
				PatientNote patientNote=_patientNote.Copy();
				IsFinNoteChanged=false;
				PatientNoteL.Save(this,noteSave,textFinNote.Text,() => PatientNotes.Update(patientNote,patientNoteOld,guarantor),
					() => PutFinNoteBack(patientNoteShown,patientNoteOld.FamFinancial,famFinancial,guarantor),GetNoteOf("Family Financial Notes"));
			}
		}

		///<summary>For the message of a note that has no box any more: which note, and of whose family.</summary>
		private string GetNoteOf(string label) {
			return Lan.g(this,label)+", "+_family.ListPats[0].GetNameLF();
		}

		///<summary>TYPED-TEXT: the note was not saved. It is typed and not saved again, with the text it began from, so that what somebody else wrote meanwhile is found. False when the box is another family's by now, or
		///something else was typed in it since.</summary>
		private bool PutFinNoteBack(PatientNote patientNoteShown,string textBegun,string text,long guarantor) {
			if(_patientNote==patientNoteShown) {
				if(!IsFinNoteChanged || patientNoteShown.FamFinancial==text) {//else an earlier note of this box was refused too, and began from its text
					patientNoteShown.FamFinancial=textBegun;
				}
				_famFinNoteOnLoad=patientNoteShown.FamFinancial;
				IsFinNoteChanged=true;
				return true;
			}
			if(_patientNote==null || _patient?.Guarantor!=guarantor || IsFinNoteChanged) {
				return false;
			}
			textFinNote.Text=text;//the account was drawn anew while the save was under way
			_patientNote.FamFinancial=textBegun;
			_famFinNoteOnLoad=textBegun;
			IsFinNoteChanged=true;
			return true;
		}

		/// <summary>Only for use in FormOpenDental.cs form deactivate event handler. Used to prevent a bug that would clear out the FamUrgFinNote when closing the program sometimes.
		/// There is a case where a user has a note on load, intentionally clears that note and OD is shutdown via shutdown signal or other process termination before they leave the textbox. This will result in the note that they deleted not being updated and still being present when OD is opened again as if the changes made were not committed.</summary>
		public bool canUpdateUrgFinNote() {
			if(IsUrgFinNoteChanged) {
				if(textUrgFinNote.Text=="" && _famUrgFinNoteOnLoad != textUrgFinNote.Text) {
					return false;
				}
			}
			return true;
		}

		public void UpdateUrgFinNote(EnumNoteSave noteSave=EnumNoteSave.BoxLeft) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(_family==null) {
				return;
			}

			if(IsUrgFinNoteChanged) {
				Family familyShown=_family;
				Patient patientOld=_family.ListPats[0].Copy();
				string famFinUrgNote=TypedNotes.OfFamily(textUrgFinNote.Text,() => patientOld.FamFinUrgNote,patientOld.PatNum);
				if(famFinUrgNote!=textUrgFinNote.Text) {
					textUrgFinNote.Text=famFinUrgNote;//the box shows what is stored
				}
				_family.ListPats[0].FamFinUrgNote=famFinUrgNote;
				_famUrgFinNoteOnLoad=famFinUrgNote;
				Patient patientNew=_family.ListPats[0].Copy();
				IsUrgFinNoteChanged=false;
				PatientNoteL.Save(this,noteSave,textUrgFinNote.Text,() => Patients.Update(patientNew,patientOld),
					() => PutUrgFinNoteBack(familyShown,patientOld.FamFinUrgNote,famFinUrgNote),GetNoteOf("Fam Urgent Fin Note"));
			}
		}

		///<summary>As PutFinNoteBack.</summary>
		private bool PutUrgFinNoteBack(Family familyShown,string textBegun,string text) {
			if(_family==familyShown) {
				if(!IsUrgFinNoteChanged || familyShown.ListPats[0].FamFinUrgNote==text) {
					familyShown.ListPats[0].FamFinUrgNote=textBegun;
				}
				_famUrgFinNoteOnLoad=familyShown.ListPats[0].FamFinUrgNote;
				IsUrgFinNoteChanged=true;
				return true;
			}
			if(_family==null || _family.ListPats[0].PatNum!=familyShown.ListPats[0].PatNum || IsUrgFinNoteChanged) {
				return false;
			}
			textUrgFinNote.Text=text;
			_family.ListPats[0].FamFinUrgNote=textBegun;
			_famUrgFinNoteOnLoad=textBegun;
			IsUrgFinNoteChanged=true;
			return true;
		}
		#endregion Methods - Public

		#region Methods - Private ToolBar
		private void toolBarButAdj_Click() {
			AddAdjustmentToSelectedProcsHelper();
		}

		private void toolBarButInstallPlan_Click() {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(InstallmentPlans.GetOneForFam(_patient.Guarantor)!=null) {
				MsgBox.Show(this,"Family already has an installment plan.");
				return;
			}
			InstallmentPlan installmentPlan=new InstallmentPlan();
			installmentPlan.PatNum=_patient.Guarantor;
			installmentPlan.DateAgreement=DateTime.Today;
			installmentPlan.DateFirstPayment=DateTime.Today;
			//InstallmentPlans.Insert(installPlan);
			using FormInstallmentPlanEdit formInstallmentPlanEdit=new FormInstallmentPlanEdit();
			formInstallmentPlanEdit.InstallmentPlanCur=installmentPlan;
			formInstallmentPlanEdit.IsNew=true;
			formInstallmentPlanEdit.ShowDialog();
			ModuleSelected(_patient.PatNum);
		}

		///<summary>A colleague deleted a chosen row of the account since it was drawn.</summary>
		private void ReadAgainChosenGone() {
			ChangedElsewhereL.ShowChosenGone(this);
			ModuleSelected(_patient.PatNum);
		}

		private void toolBarButPay_Click(double payAmt,bool preferCurrentPat=false,bool isPrePay=false,bool isIncomeTransfer=false,bool isTsiPayment=false) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			Payment payment=new Payment();
			payment.PayDate=DateTime.Today;
			payment.PatNum=_patient.PatNum;
			//Explicitly set ClinicNum=0, since a pat's ClinicNum will remain set if the user enabled clinics, assigned patients to clinics, and then
			//disabled clinics because we use the ClinicNum to determine which PayConnect or XCharge/XWeb credentials to use for payments.
			payment.ClinicNum=0;
			if(PrefC.HasClinicsEnabled) {//if clinics aren't enabled default to 0
				if((PayClinicSetting)PrefC.GetInt(PrefName.PaymentClinicSetting)==PayClinicSetting.PatientDefaultClinic) {
					payment.ClinicNum=_patient.ClinicNum;
				}
				else if((PayClinicSetting)PrefC.GetInt(PrefName.PaymentClinicSetting)==PayClinicSetting.SelectedExceptHQ) {
					payment.ClinicNum=(Clinics.ClinicNum==0)?_patient.ClinicNum:Clinics.ClinicNum;
				}
				else {
					payment.ClinicNum=Clinics.ClinicNum;
				}
			}
			payment.DateEntry=DateTime.Today;//So that it will show properly in the new window.
			List<Def> listDefs=Defs.GetDefsForCategory(DefCat.PaymentTypes,true);
			if(listDefs.Count>0) {
				payment.PayType=listDefs[0].DefNum;
			}
			payment.PaymentSource=CreditCardSource.None;
			payment.ProcessStatus=ProcessStat.OfficeProcessed;
			payment.PayAmt=payAmt;
			using FormPayment formPayment=new FormPayment(_patient,_family,payment,preferCurrentPat);
			formPayment.IsNew=true;
			formPayment.IsIncomeTransfer=isIncomeTransfer;
			List<AccountEntry> listAccountEntries=new List<AccountEntry>();
			if(gridAccount.SelectedIndices.Length>0) {
				DataTable table=_dataSetMain.Tables["account"];
				List<int> listIndicesSelected=gridAccount.SelectedIndices.ToList();
				for(int i=0;i<listIndicesSelected.Count;i++) {
					long adjNum=PIn.Long(table.Rows[listIndicesSelected[i]]["AdjNum"].ToString());
					double chargesDouble=PIn.Double(table.Rows[listIndicesSelected[i]]["chargesDouble"].ToString());
					long payPlanChargeNum=PIn.Long(table.Rows[listIndicesSelected[i]]["PayPlanChargeNum"].ToString());
					long procNum=PIn.Long(table.Rows[listIndicesSelected[i]]["ProcNum"].ToString());
					//Add each selected proc to the list
					if(procNum > 0) {
						Procedure procedure=Procedures.GetOneProc(procNum,false);
						if(procedure.ProcNum==0) {
							ReadAgainChosenGone();
							return;
						}
						listAccountEntries.Add(new AccountEntry(procedure));
					}
					//Add selected positive pay plan debit to the list. Important to check for chargesDouble because there can be negative debits.
					if(CompareDecimal.IsGreaterThanZero(chargesDouble) && payPlanChargeNum > 0) {
						PayPlanCharge payPlanCharge=PayPlanCharges.GetOne(payPlanChargeNum);
						if(payPlanCharge==null) {
							ReadAgainChosenGone();
							return;
						}
						listAccountEntries.Add(new AccountEntry(payPlanCharge));
					}
					if(adjNum > 0) {
						Adjustment adjustment=Adjustments.GetOne(adjNum);
						if(adjustment==null) {
							ReadAgainChosenGone();
							return;
						}
						//Don't include negative adjustments or ones attached to procs because of the way we pay off procs.
						if(adjustment.AdjAmt>0 && adjustment.ProcNum==0) {
							listAccountEntries.Add(new AccountEntry(adjustment));
						}
					}
				}
			}
			double unearnedAmt=PIn.Double(labelUnearnedAmt.Text);
			//Don't allow the user to allocate negative unearned which is a problem that needs to be handled with a real income transfer.
			if(isPrePay && CompareDecimal.IsGreaterThanZero(unearnedAmt)) {
				if(listAccountEntries.Count<1) {
					using FormProcSelect formProcSelect=new FormProcSelect(_patient.PatNum,false,true,doShowAdjustments:true,doShowTreatmentPlanProcs:false);
					if(formProcSelect.ShowDialog()!=DialogResult.OK) {
						return;
					}
					listAccountEntries=formProcSelect.ListAccountEntries;
				}
				formPayment.UnearnedAmt=unearnedAmt;
			}
			formPayment.ListAccountEntriesPayFirst=listAccountEntries;
			if(payment.PayDate.Date>DateTime.Today.Date && !PrefC.GetBool(PrefName.FutureTransDatesAllowed) && !PrefC.GetBool(PrefName.AccountAllowFutureDebits)) {
				MsgBox.Show(this,"Payments cannot be in the future.");
				return;
			}
			payment.PayAmt=payAmt;
			Payments.InsertForWindow(payment);
			formPayment.IsFromCollections=isTsiPayment;
			//FB-2d-3: a plain payment opens beside the program; a prepayment, an income transfer and a Transworld payment use the result to go on.
			if(PatientWindowsOpen!=null && !isPrePay && !isIncomeTransfer && !isTsiPayment) {
				long patNumShown=_patient.PatNum;
				List<AccountEntry> listAccountEntriesPayFirst=listAccountEntries;
				BesideProgramWindows.ShowPayment(PatientWindowsOpen,FindForm(),_patient,_family,payment,isNew:true,isSaved => RefreshIfShowing(patNumShown,isSaved),
					formPaymentPrepare => formPaymentPrepare.ListAccountEntriesPayFirst=listAccountEntriesPayFirst,preferCurrentPat);
				return;
			}
			formPayment.ShowDialog();
			//If this is a payment received from Transworld, we don't want to send any new update messages to Transworld for any splits on this payment.
			//To prevent new msgs from being sent, we will insert TsiTransLogs linked to all splits with TsiTransType.None.  The ODService will update the
			//log TransAmt for any edits to this paysplit instead of sending a new msg to Transworld.
			if(!isTsiPayment || LedgerCalls.IsOn()) {//the API writes them with the payment
				ModuleSelected(_patient.PatNum);
				return;
			}
			Payment paymentTsi=Payments.GetPayment(payment.PayNum);
			if(paymentTsi!=null) {
				List<PaySplit> listPaySplits=PaySplits.GetForPayment(paymentTsi.PayNum);
				if(listPaySplits.Count>0) {
					PatAging patAging=Patients.GetAgingListFromGuarNums(new List<long>() { _patient.Guarantor }).FirstOrDefault();
					List<TsiTransLog> listTsiTransLogs=new List<TsiTransLog>();
					for(int i=0;i<listPaySplits.Count;i++) {
						double logAmt=patAging.ListTsiLogs.FindAll(x => x.FKeyType==TsiFKeyType.PaySplit && x.FKey==listPaySplits[i].SplitNum).Sum(x => x.TransAmt);
						if(CompareDouble.IsEqual(listPaySplits[i].SplitAmt,logAmt)) {
							continue;//split already linked to logs that sum to the split amount, nothing to do with this one
						}
						listTsiTransLogs.Add(new TsiTransLog() {
							PatNum=patAging.PatNum,//this is the account guarantor, since these are reconciled by guars
							UserNum=Security.CurUser.UserNum,
							TransType=TsiTransType.None,
							//TransDateTime=DateTime.Now,//set on insert, not editable by user
							//DemandType=TsiDemandType.Accelerator,//only valid for placement msgs
							//ServiceCode=TsiServiceCode.Diplomatic,//only valid for placement msgs
							ClientId=patAging.ListTsiLogs.FirstOrDefault()?.ClientId??"",//can be blank, not used since this isn't really sent to Transworld
							TransAmt=-listPaySplits[i].SplitAmt-logAmt,//Ex. already logged -10; split changed to -20; -20-(-10)=-10; -10 this split + -10 already logged = -20 split amt
							AccountBalance=patAging.AmountDue-listPaySplits[i].SplitAmt-logAmt,
							FKeyType=TsiFKeyType.PaySplit,
							FKey=listPaySplits[i].SplitNum,
							RawMsgText=TsiTransLogs.GetTextNotSent(TsiTransType.None,TsiFKeyType.PaySplit),
							ClinicNum=PrefC.HasClinicsEnabled?patAging.ClinicNum:0
							//,TransJson=""//only valid for placement msgs
						});
					}
					if(listTsiTransLogs.Count>0) {
						TsiTransLogs.InsertMany(listTsiTransLogs);
					}
				}
			}
			ModuleSelected(_patient.PatNum);
		}

		private void toolBarButQuickProcs_Click() {
			if(!Security.IsAuthorized(EnumPermType.AccountProcsQuickAdd)) {
				return;
			}
			//Main QuickCharge button was clicked.  Create a textbox that can be entered so users can insert manually entered proc codes.
			if(!Security.IsAuthorized(EnumPermType.ProcComplCreate,DateTime.Today,true)) {//Button doesn't show up unless they have AccountQuickCharge permission. 
				//user can still use dropdown, just not type in codes.
				contextMenuQuickProcs.Show(this,new Point(_butQuickProcs.Bounds.X,_butQuickProcs.Bounds.Y+_butQuickProcs.Bounds.Height));
				return;
			}
			textQuickProcs.SetBounds(_butQuickProcs.Bounds.X+1,_butQuickProcs.Bounds.Y+2,_butQuickProcs.Bounds.Width-17,_butQuickProcs.Bounds.Height-2);
			textQuickProcs.Visible=true;
			textQuickProcs.BringToFront();
			textQuickProcs.Focus();
			textQuickProcs.Capture=true;
		}

		private void toolBarButRepeatCharge_Click() {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			RepeatCharge repeatCharge=new RepeatCharge();
			repeatCharge.PatNum=_patient.PatNum;
			repeatCharge.DateStart=DateTime.Today;
			using FormRepeatChargeEdit formRepeatChargeEdit=new FormRepeatChargeEdit(repeatCharge);
			SetReads(formRepeatChargeEdit);
			formRepeatChargeEdit.IsNew=true;
			formRepeatChargeEdit.ShowDialog();
			ModuleSelected(_patient.PatNum);
		}

		private void toolBarButStatement_Click() {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			DateTime dateStop=DateTime.MinValue;
			if(textDateEnd.IsValid() && textDateEnd.Text!="") {
				dateStop=PIn.Date(textDateEnd.Text);
			}
			DateTime dateStart=DateTime.MinValue;
			if(textDateStart.IsValid() && textDateStart.Text!="") {//textDateStart has ultimate precedence. User may have intentionally set the date range for statement.
				dateStart=PIn.Date(textDateStart.Text);
			}
			bool isFirstDayByApi=IsStatementReadThroughApi;
			Statement statement=isFirstDayByApi ? Statements.GenerateStatementFirstDayByApi(_patient,dateStart,dateStop,StatementMode.InPerson)
				: Statements.GenerateStatement(_patient,dateStart,dateStop,StatementMode.InPerson);
			PrintStatement(statement,isSinceBalZero:isFirstDayByApi && Statements.IsFirstDaySinceBalZero(statement,dateStart));
			ModuleSelected(_patient.PatNum);
		}
		#endregion Methods - Private ToolBar

		#region Methods - Private Refresh
		///<summary></summary>
		private void RefreshModuleData(long patNum,bool isSelectingFamily) {
			if(patNum==0) {
				ClearModuleData();
				return;
			}
			UpdateUrgFinNote(EnumNoteSave.BoxReplaced);
			UpdateFinNote(EnumNoteSave.BoxReplaced);
			GetDateRange(out DateTime dateFrom,out DateTime dateTo);
			bool doMakeSecLog=false;
			if(_patNumLast!=patNum) {
				doMakeSecLog=true;
				_patNumLast=patNum;
			}
			bool doGetAutoOrtho=PrefC.GetBool(PrefName.OrthoEnabled);
			//PERF-FIX (2.2): with the statements area through the API (always, in the program) the aging runs after the module shows.
			_isAgingDeferred=StatementRunL.IsApiWay();
			Action action=()=> _loadData=AccountModules.GetAll(patNum,dateFrom,dateTo,isSelectingFamily,checkShowDetail.Checked,true,true,doMakeSecLog,doGetAutoOrtho,
				_isAgingDeferred);
			try {
				Logger.LogAction("Patients.GetFamily",LogPath.AccountModule,action);
			}
			catch(ApplicationException ex) {
				if(ex.Message=="Missing codenum") {
					MsgBox.Show(this,$"Missing codenum. Please run database maintenance method {nameof(DatabaseMaintenances.ProcedurelogCodeNumInvalid)}.");
					_patient=null;
					_dataSetMain=null;
					return;
				}
				throw;
			}
			TakeLoadData(_loadData,patNum,isSelectingFamily);
		}

		///<summary>RefreshModuleData for nobody.</summary>
		private void ClearModuleData() {
			UpdateUrgFinNote(EnumNoteSave.BoxReplaced);
			UpdateFinNote(EnumNoteSave.BoxReplaced);
			_patient=null;
			_family=null;
			_dataSetMain=null;
			_listPaySplitsHidden.Clear();
			Plugins.HookAddCode(this,"ContrAccount.RefreshModuleData_null");
		}

		///<summary>The days that the two date boxes ask for. All of them while a box has no valid date.</summary>
		private void GetDateRange(out DateTime dateFrom,out DateTime dateTo) {
			dateFrom=DateTime.MinValue;
			dateTo=DateTime.MaxValue;
			if(!textDateStart.IsValid() || !textDateEnd.IsValid()) {
				return;
			}
			if(textDateStart.Text!="") {
				dateFrom=PIn.Date(textDateStart.Text);
			}
			if(textDateEnd.Text!="") {
				dateTo=PIn.Date(textDateEnd.Text);
			}
		}

		///<summary>What was read is what the module works with from now on.</summary>
		private void TakeLoadData(AccountModules.LoadData loadData,long patNum,bool isSelectingFamily) {
			_loadData=loadData;
			lock(_lockDataSetMain) {
				_dataSetMain=_loadData.DataSetMain;
			}
			_family=_loadData.Fam;
			_patient=_family.GetPatient(patNum);
			_patientNote=_loadData.PatNote;
			_patFieldArray=_loadData.ArrPatFields;
			if(PrefC.GetBool(PrefName.ShowFeatureSuperfamilies)) {
				_listPatientsSuperFamilyGuarantors=_loadData.SuperFamilyGuarantors;
				_listPatientsSuperFamilyMembers=_loadData.SuperFamilyMembers;
				_listPatFieldsForSuperFam=_loadData.ListPatFieldsSuperFam;
			}
			_listPaySplitsHidden=_loadData.ListUnearnedSplits
				.FindAll(x => PaySplits.GetHiddenUnearnedDefNums().Contains(x.UnearnedType) && _family.GetPatNums().Contains(x.PatNum));//Don't show out of family pay splits for the payer.
			FillSummary();
			SetDiscountPlanOrInsurancePlanDash();
			Plugins.HookAddCode(this,"ContrAccount.RefreshModuleData_end",_family,_patient,_dataSetMain,_patientPortionBalanceTotal,isSelectingFamily);
		}

		private void RefreshModuleScreen(bool isSelectingFamily) {
			UpdateToolbarButtons();
			Logger.LogAction("FillPats",LogPath.AccountModule,() => FillPats(isSelectingFamily));
			Logger.LogAction("FillMisc",LogPath.AccountModule,() => FillMisc());
			Logger.LogAction("FillAging",LogPath.AccountModule,() => FillAging(isSelectingFamily));
			//must be in this order.
			Logger.LogAction("FillRepeatCharges",LogPath.AccountModule,() => FillRepeatCharges());//1
			Logger.LogAction("FillPaymentPlans",LogPath.AccountModule,() => FillPaymentPlans());//2
			if(PrefC.GetBool(PrefName.OrthoEnabled)) {
				FillAutoOrtho(false);
			}
			if(OrthoCases.HasOrthoCasesEnabled()) {
				FillOrthoCasesGrid();
			}
			Logger.LogAction("FillPatInfo",LogPath.AccountModule,() => FillPatInfo());
			FillTpUnearned();
			LayoutPanelsAndRefreshMainGrids(true);
			Plugins.HookAddCode(this,"ContrAccount.RefreshModuleScreen_end",_family,_patient,_dataSetMain,_patientPortionBalanceTotal,isSelectingFamily);
		}

		///<summary>Sets the visibility of the DPlan Rem or Ins Rem labels</summary>
		private void SetDiscountPlanOrInsurancePlanDash() {
			if(_loadData.DiscountPlanSub==null || _patient==null) {
				labelInsRem.Visible=true;
				labelInsRem.Enabled=true;
				labelDisRem.Visible=false;
				labelDisRem.Enabled=false;
				return;
			}
			if(_accountModuleData!=null) {//READS-RD6
				groupBoxIndDis.ShowDiscountPlan(_loadData.DiscountPlan,(double?)_accountModuleData.DiscountPlanUsed);
			}
			else {
				groupBoxIndDis.RefreshDiscountPlan(_patient,_loadData.DiscountPlanSub,_loadData.DiscountPlan);
			}
			labelDisRem.Visible=true;
			labelDisRem.Enabled=true;
			labelInsRem.Visible=false;
			labelInsRem.Enabled=false;
		}

		private void RefreshOrthoCasesGridRows() {
			gridOrthoCases.BeginUpdate();
			gridOrthoCases.ListGridRows.Clear();
			if(IsFamilySelected()) {
				gridOrthoCases.EndUpdate();
				return;
			}
			GridRow row;
			List<OrthoProcLink> listOrthoProcLinksForPat;
			List<Procedure> listProceduresLinkedForPat;
			if(_accountModuleData!=null) {//READS-RD6
				_listOrthoCases=_accountModuleData.GetOrthoCases(out listOrthoProcLinksForPat,out listProceduresLinkedForPat);
			}
			else {
				_listOrthoCases=_patient==null ? new List<OrthoCase>() : OrthoCases.Refresh(_patient.PatNum);//nobody, or the next one is on the way: not those of the one before
				listOrthoProcLinksForPat=OrthoProcLinks.GetManyByOrthoCases(_listOrthoCases.ConvertAll(x => x.OrthoCaseNum));
				listProceduresLinkedForPat=Procedures.GetManyProc(listOrthoProcLinksForPat.ConvertAll(x => x.ProcNum),false);
			}
			butAddOrthoCase.Enabled=true;
			for(int i=0;i<_listOrthoCases.Count;i++) {
				//Skip the orthocase if it is inactive and we are not showing inactive orthocases
				if(checkHideInactiveOrthoCases.Checked && !_listOrthoCases[i].IsActive) {
					continue;
				}
				row=new GridRow();
				if(_listOrthoCases[i].IsActive) {
					row.Cells.Add("X");
					butAddOrthoCase.Enabled=false;//Can only have one active OrthoCase, se we deactivate the button to add a new active OrthoCase.
				}
				else {
					row.Cells.Add("");
				}
				if(_listOrthoCases[i].IsTransfer) {
					row.Cells.Add("X");
					row.Cells.Add(_listOrthoCases[i].BandingDate.ToShortDateString());
				}
				else {
					row.Cells.Add("");
					OrthoProcLink orthoProcLinkBanding=listOrthoProcLinksForPat.Find(x=>x.ProcLinkType==OrthoProcType.Banding && x.OrthoCaseNum==_listOrthoCases[i].OrthoCaseNum);
					if(orthoProcLinkBanding is null) {
						row.Cells.Add(Lans.g("TableOrthoCases","Banding Not Scheduled"));
					}
					else {
						Procedure procedureBanding=listProceduresLinkedForPat.Find(x=>x.ProcNum==orthoProcLinkBanding.ProcNum);
						if(procedureBanding is null) {
							row.Cells.Add(Lans.g("TableOrthoCases","Banding Not Scheduled"));
						}
						else if(procedureBanding.ProcStatus==ProcStat.C) {
							row.Cells.Add(procedureBanding.ProcDate.ToShortDateString());
						}
						else if(procedureBanding.ProcStatus==ProcStat.TP && procedureBanding.AptNum!=0) {
							row.Cells.Add(procedureBanding.ProcDate.ToShortDateString());
						}
						else {
							row.Cells.Add(Lans.g("TableOrthoCases","Banding Not Scheduled"));
						}
					}
				}
				OrthoProcLink orthoProcLinkDebond=listOrthoProcLinksForPat.Find(x=>x.ProcLinkType==OrthoProcType.Debond && x.OrthoCaseNum==_listOrthoCases[i].OrthoCaseNum);
				if(orthoProcLinkDebond is null) {
					row.Cells.Add(Lan.g("TableOrthoCases","Debond Incomplete"));
				}
				else{
					Procedure procedureDebond=listProceduresLinkedForPat.Find(x=>x.ProcNum==orthoProcLinkDebond.ProcNum);
					if(procedureDebond is null) {
						row.Cells.Add(Lan.g("TableOrthoCases","Debond Incomplete"));
					}
					else if(procedureDebond.ProcStatus==ProcStat.C) {
						row.Cells.Add(procedureDebond.ProcDate.ToShortDateString());
					}
					else {
						row.Cells.Add(Lan.g("TableOrthoCases","Debond Incomplete"));
					}
				}
				row.Tag=_listOrthoCases[i];
				gridOrthoCases.ListGridRows.Add(row);
			}
			gridOrthoCases.EndUpdate();
		}

		///<summary>Enables toolbar buttons if a patient is selected, otherwise disables them.</summary>
		private void UpdateToolbarButtons() {
			if(_patient==null) {
				tabControlAccount.Enabled=false;
				ToolBarMain.Buttons["Payment"].Enabled=false;
				ToolBarMain.Buttons["Adjustment"].Enabled=false;
				ToolBarMain.Buttons["Insurance"].Enabled=false;
				ToolBarMain.Buttons["PayPlan"].Enabled=false;
				ToolBarMain.Buttons["InstallPlan"].Enabled=false;
				if(ToolBarMain.Buttons["QuickProcs"]!=null) {
					ToolBarMain.Buttons["QuickProcs"].Enabled=false;
				}
				if(ToolBarMain.Buttons["RepeatCharge"]!=null) {
					ToolBarMain.Buttons["RepeatCharge"].Enabled=false;
				}
				ToolBarMain.Buttons["Statement"].Enabled=false;
				ToolBarMain.Invalidate();
				textUrgFinNote.Enabled=false;
				textFinNote.Enabled=false;
				//butComm.Enabled=false;
				tabControlShow.Enabled=false;
				Plugins.HookAddCode(this,"ContrAccount.RefreshModuleScreen_null");
			}
			else {
				tabControlAccount.Enabled=true;
				ToolBarMain.Buttons["Payment"].Enabled=true;
				ToolBarMain.Buttons["Adjustment"].Enabled=true;
				ToolBarMain.Buttons["Insurance"].Enabled=true;
				ToolBarMain.Buttons["PayPlan"].Enabled=true;
				ToolBarMain.Buttons["InstallPlan"].Enabled=true;
				if(ToolBarMain.Buttons["QuickProcs"]!=null) {
					ToolBarMain.Buttons["QuickProcs"].Enabled=true;
				}
				if(ToolBarMain.Buttons["RepeatCharge"]!=null) {
					ToolBarMain.Buttons["RepeatCharge"].Enabled=true;
				}
				ToolBarMain.Buttons["Statement"].Enabled=true;
				ToolBarMain.Invalidate();
				textUrgFinNote.Enabled=true;
				textFinNote.Enabled=true;
				//butComm.Enabled=true;
				tabControlShow.Enabled=true;
			}
			ToolBarMain.Invalidate();
		}
		#endregion Methods - Private Refresh

		#region Methods - Private Fill
		private void FillAging(bool isSelectingFamily) {
			if(Plugins.HookMethod(this,"ContrAccount.FillAging",_family,_patient,_dataSetMain,isSelectingFamily)) {
				return;
			}
			if(_patient==null) {
				textOver90.Text="";
				text61_90.Text="";
				text31_60.Text="";
				text0_30.Text="";
				labelTotalAmt.Text="";
				labelInsEstAmt.Text="";
				labelBalanceAmt.Text="";
				labelPatEstBalAmt.Text="";
				labelUnearnedAmt.Text="";
				//labelInsLeftAmt.Text="";
				return;
			}
			textOver90.Text=_family.ListPats[0].BalOver90.ToStringNetFx("F");
			text61_90.Text=_family.ListPats[0].Bal_61_90.ToStringNetFx("F");
			text31_60.Text=_family.ListPats[0].Bal_31_60.ToStringNetFx("F");
			text0_30.Text=_family.ListPats[0].Bal_0_30.ToStringNetFx("F");
			decimal total=(decimal)_family.ListPats[0].BalTotal;
			List<long> listDefNumsTpUnearned=Defs.GetDefsForCategory(DefCat.PaySplitUnearnedType)
				.FindAll(x => x.ItemValue!="")
				.ConvertAll(x => x.DefNum)
;
			labelTotalAmt.Text=total.ToString("F");
			labelInsEstAmt.Text=_family.ListPats[0].InsEst.ToStringNetFx("F");
			FillInsEstBreakdown();
			labelBalanceAmt.Text=(total - (decimal)_family.ListPats[0].InsEst).ToString("F");
			labelPatEstBalAmt.Text="";
			DataTable tableMisc=_dataSetMain.Tables["misc"];
			if(!isSelectingFamily) {
				for(int i=0;i<tableMisc.Rows.Count;i++) {
					if(tableMisc.Rows[i]["descript"].ToString()=="patInsEst") {
						decimal estBal=(decimal)_patient.EstBalance-PIn.Decimal(tableMisc.Rows[i]["value"].ToString());
						labelPatEstBalAmt.Text=estBal.ToString("F");
					}
				}
			}
			labelUnearnedAmt.Text="";
			for(int i=0;i<tableMisc.Rows.Count;i++) {
				if(tableMisc.Rows[i]["descript"].ToString()=="unearnedIncome") {
					//remove TP splits that do not show on account due to def being checked. 
					List<PaySplit> listUnearnedShownOnAccount=_loadData.ListUnearnedSplits.FindAll(x => !listDefNumsTpUnearned.Contains(x.UnearnedType)
						&& _family.ListPats.Select(y => y.PatNum).Contains(x.PatNum));//We do not want to show unearned balances for paysplits to other families
					labelUnearnedAmt.Text=listUnearnedShownOnAccount.Sum(x => x.SplitAmt).ToStringNetFx("F");
					if(PIn.Double(labelUnearnedAmt.Text)<=0) {
						labelUnearnedAmt.ForeColor=Color.Black;
						SetUnearnedFont(FontStyle.Regular);
					}
					else {
						labelUnearnedAmt.ForeColor=Color.Firebrick;
						SetUnearnedFont(FontStyle.Bold);
					}
					FillUnearnedBreakdown(listUnearnedShownOnAccount);
				}
			}
			//labelInsLeft.Text=Lan.g(this,"Ins Left");
			//labelInsLeftAmt.Text="";//etc. Will be same for everyone
			_fontBalance??=new Font(UiTheme.FontFamilyName,11,FontStyle.Bold);//A size no role has: the token family (UI-2a-5), sans serif until UI-2b.
			//In the new way of doing it, they are all visible and calculated identically,
			//but the emphasis simply changes by slight renaming of labels
			//and by font size changes.
			if(PrefC.GetBool(PrefName.BalancesDontSubtractIns)) {
				labelTotal.Text=Lan.g(this,"Balance");
				labelTotalAmt.Font=_fontBalance;
				labelTotalAmt.ForeColor=Color.Firebrick;
				panelAgeLine.Visible=true;//verical line
				labelInsEst.Text=Lan.g(this,"Ins Pending");
				labelBalance.Text=Lan.g(this,"After Ins");
				labelBalanceAmt.Font=this.Font;
				labelBalanceAmt.ForeColor=Color.Black;
				return;
			}
			//this is more common
			labelTotal.Text=Lan.g(this,"Total");
			labelTotalAmt.Font=this.Font;
			labelTotalAmt.ForeColor = Color.Black;
			panelAgeLine.Visible=false;
			labelInsEst.Text=Lan.g(this,"-InsEst");
			labelBalance.Text=Lan.g(this,"=Est Bal");
			labelBalanceAmt.Font=_fontBalance;
			labelBalanceAmt.ForeColor=Color.Firebrick;
		}

		private void SetUnearnedFont(FontStyle fontStyle) {
			if(labelUnearnedAmt.Font.Style==fontStyle) {
				return;
			}
			Font fontOld=_fontUnearned;
			_fontUnearned=new Font(labelUnearnedAmt.Font,fontStyle);
			labelUnearnedAmt.Font=_fontUnearned;
			fontOld?.Dispose();
		}

		private void FillUnearnedBreakdown(List<PaySplit> listPaySplitsOnAccount) {
			List<Def> listUnearnedDefs=Defs.GetUnearnedDefs();
			//Display every unearned type along with the total of payment splits that are within said unearned bucket.
			gridUnearnedBreakdown.BeginUpdate();
			gridUnearnedBreakdown.Columns.Clear();
			gridUnearnedBreakdown.Columns.Add(new GridColumn(Lan.g(this,"Type"),113));
			gridUnearnedBreakdown.Columns.Add(new GridColumn(Lan.g(this,"Amount"),80,HorizontalAlignment.Right));
			gridUnearnedBreakdown.ListGridRows.Clear();
			for(int i=0;i<listUnearnedDefs.Count;i++) {
				if(!listPaySplitsOnAccount.Exists(x=>x.UnearnedType==listUnearnedDefs[i].DefNum)) {
					continue;
				}
				GridRow row=new GridRow();
				row.Cells.Add(listUnearnedDefs[i].ItemName);
				double sumForType=listPaySplitsOnAccount.FindAll(x=>x.UnearnedType==listUnearnedDefs[i].DefNum).Sum(x=>x.SplitAmt);
				row.Cells.Add(sumForType.ToStringNetFx("N2"));
				gridUnearnedBreakdown.ListGridRows.Add(row);
			}
			EndUpdateBreakdown(gridUnearnedBreakdown);
			LayoutManager.MoveLocation(gridUnearnedBreakdown,new Point(groupBoxFamilyIns.Left-1,groupBoxFamilyIns.Top-1));
			gridUnearnedBreakdown.BringToFront();
		}

		///<summary>Ends the filling of one of the two small lists that show under the mouse: as wide as its columns and as high as its header and rows, so that no scroll bar shows. The width comes first, because the
		///rows are measured with it: at the width of an empty list the last column is too narrow for an amount, and the amount takes two lines.</summary>
		private void EndUpdateBreakdown(GridOD gridOD) {
			int width=LayoutManager.Scale(gridOD.Columns.Sum(x => x.ColWidth));
			LayoutManager.MoveWidth(gridOD,width);
			gridOD.EndUpdate();
			int height=gridOD.ListGridRows.Sum(x => x.State.HeightTotal)+LayoutManager.Scale(24);//24 for header height 15 plus 3 extra pixels for line spacing + 6 for font increments that would cause a scrollbar; at the scale, as the header (18 at 100%, 27 at 150%)
			LayoutManager.MoveSize(gridOD,new Size(width,height));
		}

		private void FillInsEstBreakdown() {
			DataTable table=_accountModuleData!=null ? _accountModuleData.GetInsEstimates()//READS-RD6
				: ClaimProcs.GetClaimProcEstimatesForPatients(_family.ListPats.Select(x=>x.PatNum).ToList());
			double totalInsPayEst=0;
			double totalWriteOff=0;
			gridInsEstOpenClaims.BeginUpdate();
			gridInsEstOpenClaims.Columns.Clear();
			gridInsEstOpenClaims.Columns.Add(new GridColumn(Lan.g(this,"DateService"),90));
			gridInsEstOpenClaims.Columns.Add(new GridColumn(Lan.g(this,"ProcCode"),70));
			gridInsEstOpenClaims.Columns.Add(new GridColumn(Lan.g(this,"InsEst"),60,HorizontalAlignment.Right));
			gridInsEstOpenClaims.Columns.Add(new GridColumn(Lan.g(this,"WriteOff"),60,HorizontalAlignment.Right));
			gridInsEstOpenClaims.ListGridRows.Clear();
			for(int i=0;i<table.Rows.Count;i++) {
				GridRow row=new GridRow();
				row.Cells.Add(PIn.DateT(table.Rows[i]["DateService"].ToString()).ToShortDateString());
				long codeNum=PIn.Long(table.Rows[i]["CodeNum"].ToString());
				ProcedureCode procedureCode=ProcedureCodes.GetProcCodeCacheFirst(codeNum);//PERF-FIX (performance-fixes.md, 4): the cache first
				row.Cells.Add(procedureCode.ProcCode);
				double insPayEst=PIn.Double(table.Rows[i]["InsPayEst"].ToString());
				double writeOff=PIn.Double(table.Rows[i]["WriteOff"].ToString());
				if(insPayEst==0 && writeOff==0) {
					continue;
				}
				totalInsPayEst+=insPayEst;
				totalWriteOff+=writeOff;
				row.Cells.Add(insPayEst.ToStringNetFx("c"));
				row.Cells.Add(writeOff.ToStringNetFx("c"));
				gridInsEstOpenClaims.ListGridRows.Add(row);
			}
			if(gridInsEstOpenClaims.ListGridRows.Count>0) {
				gridInsEstOpenClaims.ListGridRows.Last().ColorLborder=Color.Black;
				GridRow rowTotal=new GridRow();
				rowTotal.Cells.Add(Lan.g(this,"Total"));
				rowTotal.Cells.Add(Lan.g(this,""));
				rowTotal.Cells.Add(totalInsPayEst.ToStringNetFx("c"));
				rowTotal.Cells.Add(totalWriteOff.ToStringNetFx("c"));
				gridInsEstOpenClaims.ListGridRows.Add(rowTotal);
			}
			EndUpdateBreakdown(gridInsEstOpenClaims);
			LayoutManager.MoveLocation(gridInsEstOpenClaims,new Point(labelInsEst.Right-(gridInsEstOpenClaims.Width/2)-(labelInsEst.Width/2),panelAging.Bottom+1));
			gridInsEstOpenClaims.BringToFront();
		}

		private void FillAutoOrtho(bool doCalculateFirstDate=true) {
			if(_patient==null) {
				return;
			}
			gridAutoOrtho.BeginUpdate();
			gridAutoOrtho.Columns.Clear();
			gridAutoOrtho.Columns.Add(new GridColumn("",(gridAutoOrtho.Width/2)-20));//,HorizontalAlignment.Right));
			gridAutoOrtho.Columns.Add(new GridColumn("",(gridAutoOrtho.Width/2)+20));
			gridAutoOrtho.ListGridRows.Clear();
			GridRow row=new GridRow();
			//Insurance Information
			//PriClaimType
			List<PatPlan> listPatPlans=_loadData.ListPatPlans;
			if(listPatPlans.Count==0) {
				row=new GridRow();
				row.Cells.Add("");
				row.Cells.Add(Lan.g(this,"Patient has no insurance."));
				gridAutoOrtho.ListGridRows.Add(row);
			}
			else {
				List<Def> listDefs=Defs.GetDefsForCategory(DefCat.MiscColors);
				for(int i=0;i<listPatPlans.Count;i++) {
					PatPlan patPlan=listPatPlans[i];
					InsSub insSub=InsSubs.GetSub(patPlan.InsSubNum,_loadData.ListInsSubs);
					InsPlan insPlan=InsPlans.GetPlan(insSub.PlanNum,_loadData.ListInsPlans);
					string carrierName=Carriers.GetCarrier(insPlan.CarrierNum).CarrierName;
					string subIDCur=insSub.SubscriberID;
					row=new GridRow();
					AutoOrthoPat autoOrthoPat=new AutoOrthoPat() {
						InsPlan_=insPlan,
						PatPlan_=patPlan,
						CarrierName=carrierName,
						DefaultFee=insPlan.OrthoAutoFeeBilled,
						SubID=subIDCur
					};
					if(i==listPatPlans.Count-1) { //last row in the insurance info section
						row.ColorLborder=Color.Black;
					}
					row.ColorBackG=listDefs[(int)DefCatMiscColors.FamilyModuleCoverage].ItemColor; //same logic as family module insurance colors.
					switch(i) {
						case 0: //primary
							row.Cells.Add(Lan.g(this,"Primary Ins"));
							break;
						case 1: //secondary
							row.Cells.Add(Lan.g(this,"Secondary Ins"));
							break;
						case 2: //tertiary
							row.Cells.Add(Lan.g(this,"Tertiary Ins"));
							break;
						default: //other
							row.Cells.Add(Lan.g(this,"Other Ins"));
							break;
					}
					row.Cells.Add("");
					row.Bold=true;
					row.Tag=autoOrthoPat;
					gridAutoOrtho.ListGridRows.Add(row);
					//claimtype
					row=new GridRow();
					row.Cells.Add(Lan.g(this,"ClaimType"));
					if(insPlan==null) {
						row.Cells.Add("");
					}
					else {
						row.Cells.Add(insPlan.OrthoType.ToString());
					}
					row.Tag=autoOrthoPat;
					gridAutoOrtho.ListGridRows.Add(row);
					//Only show for initialPlusPeriodic claimtype.
					if(insPlan.OrthoType==OrthoClaimType.InitialPlusPeriodic) {
						//Frequency
						row=new GridRow();
						row.Cells.Add(Lan.g(this,"Frequency"));
						row.Cells.Add(insPlan.OrthoAutoProcFreq.ToString());
						row.Tag=autoOrthoPat;
						gridAutoOrtho.ListGridRows.Add(row);
						//Fee
						row=new GridRow();
						row.Cells.Add(Lan.g(this,"FeeBilled"));
						row.Cells.Add(patPlan.OrthoAutoFeeBilledOverride==-1 ? POut.Double(insPlan.OrthoAutoFeeBilled) : POut.Double(patPlan.OrthoAutoFeeBilledOverride));
						row.Tag=autoOrthoPat;
						gridAutoOrtho.ListGridRows.Add(row);
					}
					//Last Claim Date
					row=new GridRow();
					DateTime dateLast;
					if(!_loadData.DictDateLastOrthoClaims.TryGetValue(patPlan.PatPlanNum,out dateLast) && _accountModuleData==null) {//READS-RD6: the answer has every last claim there is
						dateLast=Claims.GetDateLastOrthoClaim(patPlan,insPlan.OrthoType);
					}
					row.Cells.Add(Lan.g(this,"LastClaim"));
					row.Cells.Add(dateLast==null || dateLast.Date == DateTime.MinValue.Date ? Lan.g(this,"None Sent") : dateLast.ToShortDateString());
					row.Tag=autoOrthoPat;
					gridAutoOrtho.ListGridRows.Add(row);
					//NextClaimDate - Only show for initialPlusPeriodic claimtype.
					if(insPlan.OrthoType==OrthoClaimType.InitialPlusPeriodic) {
						row=new GridRow();
						row.Cells.Add(Lan.g(this,"NextClaim"));
						row.Cells.Add(patPlan.OrthoAutoNextClaimDate.Date == DateTime.MinValue.Date ? Lan.g(this,"Stopped") : patPlan.OrthoAutoNextClaimDate.ToShortDateString());
						row.Tag=autoOrthoPat;
						gridAutoOrtho.ListGridRows.Add(row);
					}
				}
			}
			//Pat Ortho Info Title
			row=new GridRow();
			row.Cells.Add(Lan.g(this,"Pat Ortho Info"));
			row.Cells.Add("");
			row.ColorBackG=Color.LightCyan;
			row.Bold=true;
			row.ColorLborder=Color.Black;
			gridAutoOrtho.ListGridRows.Add(row);
			//OrthoAutoProc Freq
			if(doCalculateFirstDate && _accountModuleData==null) {//READS-RD6: else it comes with what was saved
				_loadData.FirstOrthoProcDate=Procedures.GetFirstOrthoProcDate(_patientNote);
			}
			DateTime dateFirstOrthoProc=_loadData.FirstOrthoProcDate;
			if(dateFirstOrthoProc==DateTime.MinValue) { //no ortho procedures charted for this patient.
				row=new GridRow();
				row.Cells.Add("");
				row.Cells.Add(Lan.g(this,"No ortho procedures charted."));
				gridAutoOrtho.ListGridRows.Add(row);
				gridAutoOrtho.EndUpdate();
				return;
			}
			int txMonthsTotal=_patientNote.OrthoMonthsTreatOverride==-1?PrefC.GetByte(PrefName.OrthoDefaultMonthsTreat):_patientNote.OrthoMonthsTreatOverride;
			row=new GridRow();
			row.Cells.Add(Lan.g(this,"Total Tx Time")); //Number of Years/Months/Days since the first ortho procedure on this account
			DateSpan dateSpan=new DateSpan(dateFirstOrthoProc,DateTime.Today);
			int txTimeInMonths=OrthoSchedules.CalculateAutoOrthoTimeInMonths(dateFirstOrthoProc,dateSpan,txMonthsTotal);
			string strDateDiff="";
			if(dateSpan.YearsDiff!=0) {
				strDateDiff+=dateSpan.YearsDiff+" "+Lan.g(this,"year"+(dateSpan.YearsDiff==1 ? "" : "s"));
			}
			if(dateSpan.MonthsDiff!=0) {
				if(strDateDiff!="") {
					strDateDiff+=", ";
				}
				strDateDiff+=dateSpan.MonthsDiff+" "+Lan.g(this,"month"+(dateSpan.MonthsDiff==1 ? "" : "s"));
			}
			if(dateSpan.DaysDiff!=0 || strDateDiff=="") {
				if(strDateDiff!="") {
					strDateDiff+=", ";
				}
				strDateDiff+=dateSpan.DaysDiff+" "+Lan.g(this,"day"+(dateSpan.DaysDiff==1 ? "" : "s"));
			}
			row.Cells.Add(strDateDiff);
			gridAutoOrtho.ListGridRows.Add(row);
			//Date Start
			row=new GridRow();
			row.Cells.Add(Lan.g(this,"Date Start")); //Date of the first ortho procedure on this account
			row.Cells.Add(dateFirstOrthoProc.ToShortDateString());
			gridAutoOrtho.ListGridRows.Add(row);
			//Tx Months Total
			row=new GridRow();
			row.Cells.Add(Lan.g(this,"Tx Months Total")); //this patient's OrthoClaimMonthsTreatment, or the practice default if 0.
			row.Cells.Add(txMonthsTotal.ToString());
			gridAutoOrtho.ListGridRows.Add(row);
			//Months in treatment
			row=new GridRow();
			row.Cells.Add(Lan.g(this,"Months in Treatment"));
			row.Cells.Add(txTimeInMonths.ToString());
			gridAutoOrtho.ListGridRows.Add(row);
			//Months Rem
			row=new GridRow();
			row.Cells.Add(Lan.g(this,"Months Rem")); //Months Total - Total Tx Time
			row.Cells.Add(Math.Max(0,txMonthsTotal-txTimeInMonths).ToString());
			gridAutoOrtho.ListGridRows.Add(row);
			gridAutoOrtho.EndUpdate();
		}

		/// <summary>Fills the commlog grid on this form.  It does not refresh the data from the database.</summary>
		private void FillComm() {
			if(_dataSetMain==null) {
				gridComm.BeginUpdate();
				gridComm.ListGridRows.Clear();
				gridComm.EndUpdate();
				return;
			}
			gridComm.BeginUpdate();
			gridComm.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableCommLogAccount","Date"),70);
			gridComm.Columns.Add(col);
			col=new GridColumn(Lan.g("TableCommLogAccount","Time"),42);//,HorizontalAlignment.Right);
			gridComm.Columns.Add(col);
			col=new GridColumn(Lan.g("TableCommLogAccount","Name"),80);
			gridComm.Columns.Add(col);
			col=new GridColumn(Lan.g("TableCommLogAccount","Type"),80);
			gridComm.Columns.Add(col);
			col=new GridColumn(Lan.g("TableCommLogAccount","Mode"),55);
			gridComm.Columns.Add(col);
			//col=new ODGridColumn(Lan.g("TableCommLogAccount","Sent/Recd"),75);
			//gridComm.Columns.Add(col);
			col=new GridColumn(Lan.g("TableCommLogAccount","Note"),455);
			gridComm.Columns.Add(col);
			gridComm.ListGridRows.Clear();
			GridRow row;
			bool isCommlogAutomated;
			DataTable table=_dataSetMain.Tables["Commlog"];
			for(int i=0;i<table.Rows.Count;i++) {
				isCommlogAutomated=Commlogs.IsAutomated(table.Rows[i]["commType"].ToString(),
					PIn.Enum<CommItemSource>(table.Rows[i]["CommSource"].ToString()));
				//Skip commlog entries which are automated per user option.
				if(!this.checkShowCommAuto.Checked && isCommlogAutomated) {
					continue;
				}
				//Skip commlog entries which belong to other family members per user option.
				if(!this.checkShowFamilyComm.Checked//show family not checked
					&& !IsFamilySelected()//family not selected
					&& table.Rows[i]["PatNum"].ToString()!=_patient.PatNum.ToString()//not this patient
					&& table.Rows[i]["FormPatNum"].ToString()=="0")//not a questionnaire (FormPat)
				{
					continue;
				}
				else if(table.Rows[i]["EmailMessageNum"].ToString()!="0") {//if this is an Email
					if(((HideInFlags)PIn.Int(table.Rows[i]["EmailMessageHideIn"].ToString())).HasFlag(HideInFlags.AccountCommLog)) {
						continue;
					}
				}
				row=new GridRow();
				int argbColorValue=PIn.Int(table.Rows[i]["colorText"].ToString());//Convert to int. If blank or 0, will use default color.
				if(argbColorValue!=Color.Empty.ToArgb()) {//A color was set for this commlog type
					row.ColorText=Color.FromArgb(argbColorValue);
				}
				row.Cells.Add(table.Rows[i]["commDate"].ToString());
				row.Cells.Add(table.Rows[i]["commTime"].ToString());
				if(IsFamilySelected()) {
					row.Cells.Add(table.Rows[i]["patName"].ToString());
				}
				else {//one patient
					if(table.Rows[i]["PatNum"].ToString()==_patient.PatNum.ToString()) {//if this patient
						row.Cells.Add("");
					}
					else {//other patient
						row.Cells.Add(table.Rows[i]["patName"].ToString());
					}
				}
				row.Cells.Add(table.Rows[i]["commName"].ToString());
				row.Cells.Add(table.Rows[i]["mode"].ToString());
				//row.Cells.Add(table.Rows[i]["sentOrReceived"].ToString());
				if(isCommlogAutomated) { //If it's an automated commlog, show only the first line.
					row.Cells.Add(Commlogs.GetNoteFirstLine(table.Rows[i]["Note"].ToString()));
				}
				else {
					row.Cells.Add(table.Rows[i]["Note"].ToString());
				}
				row.Tag=i;
				gridComm.ListGridRows.Add(row);
			}
			gridComm.EndUpdate();
			gridComm.ScrollToEnd();
			NoteRowKeys(gridComm);
		}

		private void FillMain() {
			ClaimDelivery_StartFill();//ACCT-DELIVERY
			gridAccount.BeginUpdate();
			gridAccount.Columns.Clear();
			GridColumn col;
			_listDisplayFieldsForMainGrid=DisplayFields.GetForCategory(DisplayFieldCategory.AccountModule);
			if(!PrefC.HasClinicsEnabled) {
				//remove clinics from displayfields if clinics are disabled
				_listDisplayFieldsForMainGrid.RemoveAll(x => x.InternalName.ToLower().Contains("clinic"));
			}
			HorizontalAlignment horizontalAlignment;
			for(int i=0;i<_listDisplayFieldsForMainGrid.Count;i++) {
				horizontalAlignment=HorizontalAlignment.Left;
				if(_listDisplayFieldsForMainGrid[i].InternalName=="Charges"
					|| _listDisplayFieldsForMainGrid[i].InternalName=="Credits"
					|| _listDisplayFieldsForMainGrid[i].InternalName=="Balance")
				{
					horizontalAlignment=HorizontalAlignment.Right;
				}
				if(_listDisplayFieldsForMainGrid[i].InternalName=="Signed") {
					horizontalAlignment=HorizontalAlignment.Center;
				}
				if(_listDisplayFieldsForMainGrid[i].Description=="") {
					col=new GridColumn(_listDisplayFieldsForMainGrid[i].InternalName,_listDisplayFieldsForMainGrid[i].ColumnWidth,horizontalAlignment);
				}
				else {
					col=new GridColumn(_listDisplayFieldsForMainGrid[i].Description,_listDisplayFieldsForMainGrid[i].ColumnWidth,horizontalAlignment);
				}
				gridAccount.Columns.Add(col);
			}
			if(gridAccount.Columns.Sum(x => x.ColWidth)>gridAccount.Width) {
				gridAccount.HScrollVisible=true;
			}
			else {
			}
			gridAccount.ListGridRows.Clear();
			GridRow row;
			DataTable table=null;
			if(_patient==null) {
				table=new DataTable();
			}
			else{
				table=_dataSetMain.Tables["account"];
			}
			for(int i=0;i<table.Rows.Count;i++) {
				row=new GridRow();
				for(int f=0;f<_listDisplayFieldsForMainGrid.Count;f++) {
					switch(_listDisplayFieldsForMainGrid[f].InternalName) {
						case "Date":
							row.Cells.Add(table.Rows[i]["date"].ToString());
							break;
						case "Patient":
							row.Cells.Add(table.Rows[i]["patient"].ToString());
							break;
						case "Prov":
							row.Cells.Add(table.Rows[i]["prov"].ToString());
							break;
						case "Clinic":
							row.Cells.Add(Clinics.GetAbbr(PIn.Long(table.Rows[i]["ClinicNum"].ToString())));
							break;
						case "ClinicDesc":
							row.Cells.Add(Clinics.GetDesc(PIn.Long(table.Rows[i]["ClinicNum"].ToString())));
							break;
						case "Code":
							row.Cells.Add(table.Rows[i]["ProcCode"].ToString());
							break;
						case "Tth":
							row.Cells.Add(table.Rows[i]["tth"].ToString());
							break;
						case "Description":
							row.Cells.Add(ClaimDelivery_GetDescription(table.Rows[i]));//ACCT-DELIVERY: "Delivered (...)" or "Failed" for a claim, once read
							break;
						case "Charges":
							row.Cells.Add(table.Rows[i]["charges"].ToString());
							break;
						case "Credits":
							row.Cells.Add(table.Rows[i]["credits"].ToString());
							break;
						case "Balance":
							row.Cells.Add(table.Rows[i]["balance"].ToString());
							break;
						case "Signed":
							row.Cells.Add(table.Rows[i]["signed"].ToString());
							break;
						case "Abbr": //procedure abbreviation
							if(!String.IsNullOrEmpty(table.Rows[i]["AbbrDesc"].ToString())) {
								row.Cells.Add(table.Rows[i]["AbbrDesc"].ToString());
							}
							else {
								row.Cells.Add("");
							}
							break;
						default:
							row.Cells.Add("");
							break;
					}
				}
				row.ColorText=Color.FromArgb(PIn.Int(table.Rows[i]["colorText"].ToString()));
				if(i==table.Rows.Count-1//last row
					|| (DateTime)table.Rows[i]["DateTime"]!=(DateTime)table.Rows[i+1]["DateTime"])
				{
					row.ColorLborder=Color.Black;
				}
				gridAccount.ListGridRows.Add(row);
			}
			gridAccount.EndUpdate();
			if(_scrollValueWhenDoubleClick==-1) {
				gridAccount.ScrollToEnd();
			}
			else {
				gridAccount.ScrollValue=_scrollValueWhenDoubleClick;
				_scrollValueWhenDoubleClick=-1;
			}
			NoteRowKeys(gridAccount);
			FillServiceDateView();//M2-SDV
			ClaimDelivery_Request();//ACCT-DELIVERY: the claims' deliveries, off the UI thread
		}

		private void FillMisc() {
			if(_accountModuleData!=null && _patient!=null) {//READS-RD6
				FillNotesRead();
				return;
			}
			//textCC.Text="";
			//textCCexp.Text="";
			if(_patient==null) {
				textUrgFinNote.Text="";
				textFinNote.Text="";
			}
			else{
				textUrgFinNote.Text=_family.ListPats[0].FamFinUrgNote;
				_famUrgFinNoteOnLoad=_family.ListPats[0].FamFinUrgNote;
				textFinNote.Text=_patientNote.FamFinancial;
				_famFinNoteOnLoad=_patientNote.FamFinancial;
				if(!textFinNote.Focused) {
					textFinNote.SelectionStart=textFinNote.Text.Length;
					//This will cause a crash if the richTextBox currently has focus. We don't know why.
					//Only happens if you call this during a Leave event, and only when moving between two ODtextBoxes.
					//Tested with two ordinary richTextBoxes, and the problem does not exist.
					//We may pursue fixing the root problem some day, but this workaround will do for now.
					textFinNote.ScrollToCaret();
				}
				if(!textUrgFinNote.Focused) {
					textUrgFinNote.SelectionStart=0;
					textUrgFinNote.ScrollToCaret();
				}
			}
			IsUrgFinNoteChanged=false;
			IsFinNoteChanged=false;
			//CCChanged=false;
			textUrgFinNote.ReadOnly=false;
			textFinNote.ReadOnly=false;
		}

		private void FillOrthoCasesGrid() {
			gridOrthoCases.BeginUpdate();
			gridOrthoCases.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableOrthoCases","Is Active"),70,HorizontalAlignment.Center);
			gridOrthoCases.Columns.Add(col);
			col=new GridColumn(Lan.g("TableOrthoCases","Is Transfer"),70,HorizontalAlignment.Center);
			gridOrthoCases.Columns.Add(col);
			col=new GridColumn(Lan.g("TableOrthoCases","Start Date"),130,HorizontalAlignment.Center);
			gridOrthoCases.Columns.Add(col);
			col=new GridColumn(Lan.g("TableOrthoCases","Completion Date"),120,HorizontalAlignment.Center) { IsWidthDynamic=true };
			gridOrthoCases.Columns.Add(col);
			gridOrthoCases.ListGridRows.Clear();
			gridOrthoCases.EndUpdate();
			RefreshOrthoCasesGridRows();
		}

		private void FillPatInfo() {
			if(_patient==null) {
				gridPatInfo.BeginUpdate();
				gridPatInfo.ListGridRows.Clear();
				gridPatInfo.Columns.Clear();
				gridPatInfo.EndUpdate();
				return;
			}
			gridPatInfo.BeginUpdate();
			gridPatInfo.Columns.Clear();
			GridColumn col=new GridColumn("",80);
			gridPatInfo.Columns.Add(col);
			col=new GridColumn("",150);
			gridPatInfo.Columns.Add(col);
			gridPatInfo.ListGridRows.Clear();
			GridRow row;
			_listDisplayFieldsPatInfo=DisplayFields.GetForCategory(DisplayFieldCategory.AccountPatientInformation);
			for(int f=0;f<_listDisplayFieldsPatInfo.Count;f++) {
				row=new GridRow();
				if(_listDisplayFieldsPatInfo[f].Description=="") {
					if(_listDisplayFieldsPatInfo[f].InternalName=="PatFields") {
						//don't add a cell
					}
					else {
						row.Cells.Add(_listDisplayFieldsPatInfo[f].InternalName);
					}
				}
				else {
					if(_listDisplayFieldsPatInfo[f].InternalName=="PatFields") {
						//don't add a cell
					}
					else {
						row.Cells.Add(_listDisplayFieldsPatInfo[f].Description);
					}
				}
				switch(_listDisplayFieldsPatInfo[f].InternalName) {
					case "Billing Type":
						row.Cells.Add(Defs.GetName(DefCat.BillingTypes,_patient.BillingType));
						break;
					case "PatFields":
						PatFieldL.AddPatFieldsToGrid(gridPatInfo,_patFieldArray.ToList(),FieldLocations.Account);
						break;
				}
				if(_listDisplayFieldsPatInfo[f].InternalName=="PatFields") {
					//don't add the row here
				}
				else {
					gridPatInfo.ListGridRows.Add(row);
				}
			}
			gridPatInfo.EndUpdate();
		}

		private void FillPats(bool isSelectingFamily) {
			if(_useSuperFam && SuperFamHasData()) {
				gridAcctPat.Title="SuperFamily";
				FillGridAcctPatAsSuperFam();
			}
			else {
				gridAcctPat.Title="Patients";
				FillGridAcctPat(isSelectingFamily);
			}
			if(_patient==null) {
				return;
			}
			ToggleUseSuperFamCheckboxEnabled(_superFamPrefEnabled && _patient.SuperFamily>0);
		}

		private void FillGridAcctPat(bool isSelectingFamily) {
			if(_patient==null) {
				gridAcctPat.BeginUpdate();
				gridAcctPat.ListGridRows.Clear();
				gridAcctPat.EndUpdate();
				return;
			}
			gridAcctPat.BeginUpdate();
			gridAcctPat.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableAccountPat","Patient"),98);
			gridAcctPat.Columns.Add(col);
			col=new GridColumn(Lan.g("TableAccountPat","Bal"),56,HorizontalAlignment.Right);
			gridAcctPat.Columns.Add(col);
			gridAcctPat.ListGridRows.Clear();
			GridRow row;
			DataTable table=_dataSetMain.Tables["patient"];
			decimal balance=0;
			for(int i=0;i<table.Rows.Count;i++) {
				if(i!=table.Rows.Count-1 && PatientLinks.WasPatientMerged(PIn.Long(table.Rows[i]["PatNum"].ToString()),_loadData.ListMergeLinks)
					&& _family.ListPats[i].PatNum!=_patient.PatNum && ((decimal)table.Rows[i]["balanceDouble"])==0)
				{
					//Hide merged patients so that new things don't get added to them. If the user really wants to find this patient, they will have to use 
					//the Select Patient window.
					continue;
				}
				balance+=(decimal)table.Rows[i]["balanceDouble"];
				row=new GridRow();
				row.Cells.Add(GetPatNameFromTable(table,i));
				row.Cells.Add(table.Rows[i]["balance"].ToString());
				row.Tag=_family.ListPats.First(x=>x.PatNum==PIn.Long(table.Rows[i]["PatNum"].ToString()));
				if(i==0 || i==table.Rows.Count-1) {
					row.Bold=true;
				}
				gridAcctPat.ListGridRows.Add(row);
			}
			gridAcctPat.EndUpdate();
			int index=gridAcctPat.ListGridRows.FindIndex(x=>((Patient)x.Tag).PatNum==_patient.PatNum);
			if(isSelectingFamily) {
				index=gridAcctPat.ListGridRows.Count-1;
			}
			//If the index is greater than the number of rows, it will return and not select anything.
			gridAcctPat.SetSelected(index,true);
			ToolBarMain.Buttons["Insurance"].Enabled=!isSelectingFamily;
		}

		private void FillGridAcctPatAsSuperFam() {
			gridAcctPat.BeginUpdate();
			gridAcctPat.Columns.Clear();
			//Grid is primarily used for switching patients, so only show Name instead of SuperFamilyGridCols display fields.
			GridColumn gridColumn=new GridColumn(Lan.g("gridAcctPat","Name"),280);//Default width in DisplayFields.GetDefaultList()
			gridAcctPat.Columns.Add(gridColumn);
			gridAcctPat.ListGridRows.Clear();
			if(_patient==null) {
				gridAcctPat.EndUpdate();
				return;
			}
			_sortStrategySuperFam=(SortStrategy)PrefC.GetInt(PrefName.SuperFamSortStrategy);//as in the Family module
			_listPatientsSuperFamilyGuarantors.Sort(SortPatientListBySuperFamily);
			_listPatientsSuperFamilyMembers.Sort(SortPatientListBySuperFamily);
			//Loop through each family within the super family.
			for(int i=0;i<_listPatientsSuperFamilyGuarantors.Count;i++) {
				GridRow gridRow=new GridRow();
				Patient patientGuar=_listPatientsSuperFamilyGuarantors[i];
				gridRow.Tag=patientGuar;
				string strSuperFam=GetCellTextSuperFamName(patientGuar);
				gridRow.Cells.Add(strSuperFam);
				if(i==0) {
					gridRow.Cells[i].Bold=YN.Yes;
					gridRow.Cells[i].ColorText=Color.OrangeRed;
				}
				gridAcctPat.ListGridRows.Add(gridRow);
			}
			gridAcctPat.EndUpdate();
			for(int i=0;i<gridAcctPat.ListGridRows.Count;i++) {
				if(((Patient)gridAcctPat.ListGridRows[i].Tag).PatNum==_patient.Guarantor) {
					gridAcctPat.SetSelected(i,true);
					break;
				}
			}
		}

		private void FillPaymentPlans() {
			_patientPortionBalanceTotal=0;
			_showGridPayPlan=false;
			if(_patient==null) {
				return;
			}
			DataTable table=_dataSetMain.Tables["payplan"];
			if(table.Rows.OfType<DataRow>().Count(x => PIn.Long(x["Guarantor"].ToString())==_patient.PatNum
				|| PIn.Long(x["PatNum"].ToString())==_patient.PatNum)==0 && !IsFamilySelected()) //if we are looking at the entire family, show all the payplans 
			{
				return;
			}
			List<long> listPayPlanNums=table.Select().Select(x => PIn.Long(x["PayPlanNum"].ToString())).ToList();
			List<PayPlan> listPayPlansOvercharged=_accountModuleData!=null ? _accountModuleData.GetPayPlansOvercharged() : PayPlans.GetOverChargedPayPlans(listPayPlanNums);
			//do not hide payment plans that still have a balance when not on v2
			if(!checkShowCompletePayPlans.Checked) { //Hide the payment plans grid if there are no payment plans currently visible.
				bool existsOpenPayPlan=false;
				for(int i=0;i<table.Rows.Count;i++) { //for every payment plan
					if(DoShowPayPlan(checkShowCompletePayPlans.Checked,PIn.Bool(table.Rows[i]["IsClosed"].ToString()),
						PIn.Double(table.Rows[i]["balance"].ToString())))
					{
						existsOpenPayPlan=true;
						break; //break
					}
				}
				if(!existsOpenPayPlan) {
					return;//no need to do anything else.
				}
			}
			_showGridPayPlan=true;
			gridPayPlan.BeginUpdate();
			gridPayPlan.Columns.Clear();
			//UI-COLS: Date and Paid hold 12/31/2026 and 9,999.99 in Segoe UI 9; the names give the 15 px.
			GridColumn col=new GridColumn(Lan.g("TablePaymentPlans","Date"),70);
			gridPayPlan.Columns.Add(col);
			col=new GridColumn(Lan.g("TablePaymentPlans","Guarantor"),78);
			gridPayPlan.Columns.Add(col);
			col=new GridColumn(Lan.g("TablePaymentPlans","Patient"),77);
			gridPayPlan.Columns.Add(col);
			col=new GridColumn(Lan.g("TablePaymentPlans","Type"),35,HorizontalAlignment.Center);
			gridPayPlan.Columns.Add(col);
			col=new GridColumn(Lan.g("TablePaymentPlans","Category"),60,HorizontalAlignment.Center);
			gridPayPlan.Columns.Add(col);
			col=new GridColumn(Lan.g("TablePaymentPlans","Principal"),60,HorizontalAlignment.Right);
			gridPayPlan.Columns.Add(col);
			col=new GridColumn(Lan.g("TablePaymentPlans","Total Cost"),63,HorizontalAlignment.Right);
			gridPayPlan.Columns.Add(col);
			col=new GridColumn(Lan.g("TablePaymentPlans","Paid"),51,HorizontalAlignment.Right);
			gridPayPlan.Columns.Add(col);
			col=new GridColumn(Lan.g("TablePaymentPlans","PrincPaid"),60,HorizontalAlignment.Right);
			gridPayPlan.Columns.Add(col);
			col=new GridColumn(Lan.g("TablePaymentPlans","Balance"),60,HorizontalAlignment.Right);
			gridPayPlan.Columns.Add(col);
			if(PrefC.GetBool(PrefName.PayPlanHideDueNow)) {
				col=new GridColumn("Closed",51,HorizontalAlignment.Center);
			}
			else {
				col=new GridColumn(Lan.g("TablePaymentPlans","Due Now"),60,HorizontalAlignment.Right);
			}
			gridPayPlan.Columns.Add(col);
			gridPayPlan.NoteSpanStart=1;
			gridPayPlan.NoteSpanStop=gridPayPlan.Columns.Count-1;
			gridPayPlan.ListGridRows.Clear();
			GridRow row;
			GridCell cell;
			for(int i=0;i<table.Rows.Count;i++) {
				if(!DoShowPayPlan(checkShowCompletePayPlans.Checked,PIn.Bool(table.Rows[i]["IsClosed"].ToString()),
					PIn.Double(table.Rows[i]["balance"].ToString())))
				{
					continue;//hide
				}
				row=new GridRow();
				row.Cells.Add(table.Rows[i]["date"].ToString());
				if(table.Rows[i]["InstallmentPlanNum"].ToString()!="0" && table.Rows[i]["PatNum"].ToString()!=_patient.Guarantor.ToString()) {//Installment plan and not on guar
					cell=new GridCell("Invalid Guarantor");
					cell.Bold=YN.Yes;
					cell.ColorText=Color.Red;
				}
				else {
					long payPlanNum=PIn.Long(table.Rows[i]["PayPlanNum"].ToString());
					bool isPatientPayPlan=_accountModuleData!=null ? _accountModuleData.IsPatientPayPlan(payPlanNum) : PayPlans.GetOne(payPlanNum)?.PlanNum==0;
					cell=new GridCell("");
					//Installment Plans have no payPlanNum so we must skip this next if-statement if we do not receive one.
					if(isPatientPayPlan) {//Only test via PlanNum for Insurance PayPlans as per RPPayPlan.cs' logic.
						cell=new GridCell(table.Rows[i]["guarantor"].ToString());//If not an Insurance PayPlan set guarantor as per usual.
					}
				}
				row.Cells.Add(cell);
				row.Cells.Add(table.Rows[i]["patient"].ToString());
				row.Cells.Add(table.Rows[i]["type"].ToString());
				long planCategory=PIn.Long(table.Rows[i]["PlanCategory"].ToString());
				if(planCategory==0) {
					row.Cells.Add(Lan.g(this,"None"));
				}
				else {
					row.Cells.Add(Defs.GetDef(DefCat.PayPlanCategories,planCategory).ItemName);
				}
				row.Cells.Add(table.Rows[i]["principal"].ToString());
				row.Cells.Add(table.Rows[i]["totalCost"].ToString());
				row.Cells.Add(table.Rows[i]["paid"].ToString());
				row.Cells.Add(table.Rows[i]["princPaid"].ToString());
				row.Cells.Add(table.Rows[i]["balance"].ToString());
				if(table.Rows[i]["IsClosed"].ToString()=="1") {
					cell=new GridCell(Lan.g(this,"Closed"));
					row.ColorText=Color.Gray;
				}
				else if(PrefC.GetBool(PrefName.PayPlanHideDueNow)) {//pref can only be enabled when PayPlansVersion == 2.
					cell=new GridCell("");
				}
				else { //they aren't hiding the "Due Now" cell text.
					cell=new GridCell(table.Rows[i]["due"].ToString());
					//Only color the due now red and bold in version 1 and 3 of payplans.
					if(PrefC.GetInt(PrefName.PayPlansVersion).In((int)PayPlanVersions.DoNotAge,(int)PayPlanVersions.AgeCreditsOnly,(int)PayPlanVersions.NoCharges))
					{
						if(table.Rows[i]["type"].ToString()!="Ins") {
							cell.Bold=YN.Yes;
							cell.ColorText=Color.Red;
						}
					}
				}
				row.Cells.Add(cell);
				row.Tag=table.Rows[i];
				if(listPayPlansOvercharged.ConvertAll(x => x.PayPlanNum).Contains(PIn.Long(table.Rows[i]["PayPlanNum"].ToString()))) {
					row.ColorBackG=Color.FromArgb(255,255,128);
				}
				row.Note=_accountModuleData?.GetPayPlanNote(PIn.Long(table.Rows[i]["PayPlanNum"].ToString()),PrefC.GetBool(PrefName.PayPlanHideDueNow))??"";//PLAN-RECKON
				gridPayPlan.ListGridRows.Add(row);
				_patientPortionBalanceTotal+=Convert.ToDecimal(PIn.Double(table.Rows[i]["balance"].ToString()));
			}
			gridPayPlan.EndUpdate();
		}

		///<summary></summary>
		private void FillRepeatCharges() {
			_showGridRepeating=false;
			if(_patient==null) {
				return;
			}
			_repeatChargeArray=_loadData.ArrRepeatCharges;
			if(_repeatChargeArray.Length==0) {
				return;
			}
			if(PrefC.GetBool(PrefName.BillingUseBillingCycleDay)) {
				gridRepeat.Title=Lan.g(gridRepeat,"Repeat Charges")+" - Billing Day "+Patients.GetBillingDay(_patient.BillingCycleDay);
			}
			else {
				gridRepeat.Title=Lan.g(gridRepeat,"Repeat Charges");
			}
			_showGridRepeating=true;
			gridRepeat.BeginUpdate();
			gridRepeat.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableRepeatCharges","Description"),150);
			gridRepeat.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRepeatCharges","Amount"),60,HorizontalAlignment.Right);
			gridRepeat.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRepeatCharges","Start Date"),71,HorizontalAlignment.Center);
			gridRepeat.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRepeatCharges","Stop Date"),71,HorizontalAlignment.Center);
			gridRepeat.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRepeatCharges","Enabled"),55,HorizontalAlignment.Center);
			gridRepeat.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRepeatCharges","Note"),353);
			gridRepeat.Columns.Add(col);
			gridRepeat.ListGridRows.Clear();
			GridRow row;
			ProcedureCode procedureCode;
			for(int i=0;i<_repeatChargeArray.Length;i++) {
				row=new GridRow();
				procedureCode=ProcedureCodes.GetProcCode(_repeatChargeArray[i].ProcCode);
				row.Cells.Add(procedureCode.Descript);
				row.Cells.Add(_repeatChargeArray[i].ChargeAmt.ToStringNetFx("F"));
				if(_repeatChargeArray[i].DateStart.Year>1880) {
					row.Cells.Add(_repeatChargeArray[i].DateStart.ToShortDateString());
				}
				else {
					row.Cells.Add("");
				}
				if(_repeatChargeArray[i].DateStop.Year>1880) {
					row.Cells.Add(_repeatChargeArray[i].DateStop.ToShortDateString());
				}
				else {
					row.Cells.Add("");
				}
				if(_repeatChargeArray[i].IsEnabled) {
					row.Cells.Add("X");
				}
				else {
					row.Cells.Add("");
				}
				string note="";
				if(!string.IsNullOrEmpty(_repeatChargeArray[i].Npi)) {
					note+="NPI="+_repeatChargeArray[i].Npi+" ";
				}
				if(!string.IsNullOrEmpty(_repeatChargeArray[i].ErxAccountId)) {
					note+="ErxAccountId="+_repeatChargeArray[i].ErxAccountId+" ";
				}
				if(!string.IsNullOrEmpty(_repeatChargeArray[i].ProviderName)) {
					note+=_repeatChargeArray[i].ProviderName+" ";
				}
				note+=_repeatChargeArray[i].Note;
				row.Cells.Add(note);
				gridRepeat.ListGridRows.Add(row);
			}
			gridRepeat.EndUpdate();
		}

		private void FillSummary() {
			textFamPriMax.Text="";
			textFamPriDed.Text="";
			textFamSecMax.Text="";
			textFamSecDed.Text="";
			textPriMax.Text="";
			textPriDed.Text="";
			textPriDedRem.Text="";
			textPriUsed.Text="";
			textPriPend.Text="";
			textPriRem.Text="";
			textSecMax.Text="";
			textSecDed.Text="";
			textSecDedRem.Text="";
			textSecUsed.Text="";
			textSecPend.Text="";
			textSecRem.Text="";
			if(_patient==null) {
				return;
			}
			List<CoverageLeft> listCoverages=_accountModuleData!=null ? _accountModuleData.ListCoverages//READS-RD6
				: BenefitsLeft.GetCoverages(_patient,_loadData.ListPatPlans,_loadData.ListInsSubs,_loadData.ListInsPlans,_loadData.ListBenefits,_loadData.HistList,DateTime.Today);
			if(listCoverages.Count>0) {
				textFamPriMax.Text=DashIndividualInsurance.ToText(listCoverages[0].FamilyAnnualMax);
				textFamPriDed.Text=DashIndividualInsurance.ToText(listCoverages[0].FamilyDeductible);
				textPriMax.Text=DashIndividualInsurance.ToText(listCoverages[0].AnnualMax);
				textPriDed.Text=DashIndividualInsurance.ToText(listCoverages[0].Deductible);
				textPriDedRem.Text=DashIndividualInsurance.ToText(listCoverages[0].DeductibleRemaining);
				textPriUsed.Text=DashIndividualInsurance.ToText(listCoverages[0].Used);
				textPriPend.Text=DashIndividualInsurance.ToText(listCoverages[0].Pending);
				textPriRem.Text=DashIndividualInsurance.ToText(listCoverages[0].Remaining);
			}
			if(listCoverages.Count>1) {
				textFamSecMax.Text=DashIndividualInsurance.ToText(listCoverages[1].FamilyAnnualMax);
				textFamSecDed.Text=DashIndividualInsurance.ToText(listCoverages[1].FamilyDeductible);
				textSecMax.Text=DashIndividualInsurance.ToText(listCoverages[1].AnnualMax);
				textSecDed.Text=DashIndividualInsurance.ToText(listCoverages[1].Deductible);
				textSecDedRem.Text=DashIndividualInsurance.ToText(listCoverages[1].DeductibleRemaining);
				textSecUsed.Text=DashIndividualInsurance.ToText(listCoverages[1].Used);
				textSecPend.Text=DashIndividualInsurance.ToText(listCoverages[1].Pending);
				textSecRem.Text=DashIndividualInsurance.ToText(listCoverages[1].Remaining);
			}
		}

		///<summary>Show the splits that are flagged as being hidden. </summary>
		private void FillTpUnearned() {
			if(_patient==null) {
				return;
			}
			if(_listPaySplitsHidden.Count==0) {
				return;
			}
			IReadOnlyDictionary<long,OpenPmsDentalBusiness.Api.AccountModuleHiddenSplitsItem> dictHiddenSplits=_accountModuleData?.HiddenSplits;//READS-RD6
			List<Procedure> listProceduresForHiddenSplits=dictHiddenSplits!=null ? new List<Procedure>()
				: Procedures.GetManyProc(_listPaySplitsHidden.ConvertAll(x => x.ProcNum),includeNote:false);
			gridTpSplits.BeginUpdate();
			gridTpSplits.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableTpUnearned","Date"),70);
			gridTpSplits.Columns.Add(col);
			col=new GridColumn(Lan.g("TableTpUnearned","Patient"),150);
			gridTpSplits.Columns.Add(col);
			col=new GridColumn(Lan.g("TableTpUnearned","Provider"),70);
			gridTpSplits.Columns.Add(col);
			if(PrefC.HasClinicsEnabled) {
				col=new GridColumn(Lan.g("TableTpUnearned","Clinic"),60);
				gridTpSplits.Columns.Add(col);
			}
			col=new GridColumn(Lan.g("TableTpUnearned","Code"),80);
			gridTpSplits.Columns.Add(col);
			col=new GridColumn(Lan.g("TableTpUnearned","Description"),175);
			gridTpSplits.Columns.Add(col);
			col=new GridColumn(Lan.g("TableTpUnearned","Amount"),60,HorizontalAlignment.Right);
			gridTpSplits.Columns.Add(col);
			col=new GridColumn(Lan.g("TableTpUnearned","Total"),60,HorizontalAlignment.Right);
			gridTpSplits.Columns.Add(col);
			gridTpSplits.ListGridRows.Clear();
			List<Patient> listPatientsOtherFams=new List<Patient>();
			double tpRunningTotal=0;
			for(int i=0;i<_listPaySplitsHidden.Count;i++) {
				GridRow row=new GridRow();
				row.Cells.Add(_listPaySplitsHidden[i].DatePay.ToShortDateString());//Date
				Patient patientForSplit=_loadData.Fam.ListPats.ToList().Find(x => x.PatNum==_listPaySplitsHidden[i].PatNum);
				patientForSplit??=listPatientsOtherFams.Find(x => x.PatNum==_listPaySplitsHidden[i].PatNum);
				patientForSplit??=Patients.GetPat(_listPaySplitsHidden[i].PatNum);
				row.Cells.Add(patientForSplit.LName+", "+patientForSplit.FName);//Patient
				row.Cells.Add(Providers.GetAbbr(_listPaySplitsHidden[i].ProvNum));//Provider
				if(PrefC.HasClinicsEnabled) {
					row.Cells.Add(Clinics.GetAbbr(_listPaySplitsHidden[i].ClinicNum));//Clinics
				}
				long codeNum=dictHiddenSplits!=null ? dictHiddenSplits[_listPaySplitsHidden[i].SplitNum].CodeNum??0
					: listProceduresForHiddenSplits.Find(x => x.ProcNum==_listPaySplitsHidden[i].ProcNum)?.CodeNum??0;
				ProcedureCode procedureCode=ProcedureCodes.GetFirstOrDefault(x => x.CodeNum==codeNum);
				string paymentType=Defs.GetName(DefCat.PaymentTypes,dictHiddenSplits!=null ? dictHiddenSplits[_listPaySplitsHidden[i].SplitNum].PayType??0 : Payments.GetPayment(_listPaySplitsHidden[i].PayNum).PayType);
				long dynamicPayPlanPrepaymentUnearnedType=PrefC.GetLong(PrefName.DynamicPayPlanPrepaymentUnearnedType);
				if(_listPaySplitsHidden[i].UnearnedType==dynamicPayPlanPrepaymentUnearnedType && _listPaySplitsHidden[i].PayPlanNum!=0) {
					paymentType+=" (Attached to Payment Plan)";
				}
				if(procedureCode!=null) {
					row.Cells.Add(procedureCode.ProcCode);//Code
					row.Cells.Add(paymentType+", "+procedureCode.Descript);//Description
				}
				else {
					row.Cells.Add("");//Code
					row.Cells.Add(paymentType);//Description
				}
				row.Cells.Add(_listPaySplitsHidden[i].SplitAmt.ToStringNetFx("F"));//Amount
				row.Cells.Add((tpRunningTotal+=_listPaySplitsHidden[i].SplitAmt).ToStringNetFx("F"));//Total
				row.Tag=_listPaySplitsHidden[i];
				Color color=Defs.GetDefsForCategory(DefCat.AccountColors)[3].ItemColor;
				row.ColorLborder=color;
				row.ColorText=color;
				gridTpSplits.ListGridRows.Add(row);
			}
			gridTpSplits.EndUpdate();
			if(_scrollValueWhenDoubleClickTpUnearned==-1) {
				gridTpSplits.ScrollToEnd();
				return;
			}
			gridTpSplits.ScrollValue=_scrollValueWhenDoubleClickTpUnearned;
			_scrollValueWhenDoubleClickTpUnearned=-1;
		}
		#endregion Methods - Private Fill

		#region Methods - Private Other
		///<summary>Validated the procedure code using FormProcEdit and prompts user for input if required.</summary>
		private bool AddProcAndValidate(string procString,Provider provider,Action<ProcedureSave,Action> actionCollect=null) {
			ProcedureCode procedurecode=ProcedureCodes.GetProcCode(procString);
			if(procedurecode.CodeNum==0) {
				MsgBox.Show(Lan.g(this,"Invalid Procedure Code:")+" "+procString);
				return false; //Invalid ProcCode string manually entered.
			}
			if(ProcedureCodes.AreAnyProcCodesHidden(procedurecode.CodeNum)) {
				MsgBox.Show($"{Lan.g(this,"Cannot add procedure because it is in a hidden category")}: {procedurecode.ProcCode}");
				return false;
			}
			Procedure procedure=new Procedure();
			procedure.ProcStatus=ProcStat.C;
			procedure.ClinicNum=_patient.ClinicNum;
			procedure.CodeNum=procedurecode.CodeNum;
			procedure.DateEntryC=DateTime.Now;
			procedure.DateTP=DateTime.Now;
			procedure.PatNum=_patient.PatNum;
			procedure.ProcDate=DateTime.Today;//a day: with the time it was behind the last day of a plan and of a plan's year
			procedure.DateComplete=DateTime.Now;
			procedure.ToothRange="";
			procedure.PlaceService=Clinics.GetPlaceService(procedure.ClinicNum);
			if(!PrefC.GetBool(PrefName.EasyHidePublicHealth)) {
				procedure.SiteNum=_patient.SiteNum;
			}
			procedure.ProvNum=procedurecode.ProvNumDefault;//use proc default prov if set
			if(procedure.ProvNum==0) { //if none set, use primary provider.
				procedure.ProvNum=provider.ProvNum;
			}
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(_family);
			List<InsPlan> listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
			List<PatPlan> listPatPlans=PatPlans.Refresh(_patient.PatNum);
			procedure.MedicalCode=procedurecode.MedicalCode;
			procedure.ProcFee=Procedures.GetProcFee(_patient,listPatPlans,listInsSubs,listInsPlans,procedure);
			procedure.UnitQty=1;
			if(ProceduresArea.IsOn()) {
				ChartEntry.MakeUnsaved(procedure);//MA-ROUTE-PROC: stored by the window's save, with its ortho case
			}
			else {
				//Find out if we are going to link the procedure to an ortho case.
				OrthoCaseProcedureLinker orthoCaseProcedureLinker=OrthoCaseProcedureLinker.CreateOneForPatient(procedure.PatNum);
				procedure.ProcStatus=ProcStat.D;
				bool shouldProcedureLinkToOrthoCase=orthoCaseProcedureLinker.ShouldProcedureLinkToOrthoCase(procedure,procedurecode.ProcCode);
				Procedures.Insert(procedure,skipDiscountPlanAdjustment:shouldProcedureLinkToOrthoCase);
				procedure.ProcStatus=ProcStat.C;
				Procedures.SetOrthoProcComplete(procedure,procedurecode);//does nothing if not an ortho proc
				orthoCaseProcedureLinker.LinkProcedureToActiveOrthoCaseIfNeeded(procedure,doUpdateProcedure:true);
			}
			//launch form silently to validate code. If entry errors occur the form will be shown to user, otherwise it will close immediately.
			List<ClaimProcHist> listClaimProcHistsLoop=new List<ClaimProcHist>();
			using FormProcEdit formProcEdit=new FormProcEdit(procedure,GetPatientWhole(_patient),GetFamilyWhole(),true);
			formProcEdit.ListClaimProcHists=GetClaimProcHists();
			formProcEdit.ListClaimProcHistsLoop=listClaimProcHistsLoop;
			formProcEdit.IsNew=true;
			formProcEdit.SourceEntry=ProcedureSources.QuickCharge;//for the OpenPMS API
			formProcEdit.ActionCollect=actionCollect;
			formProcEdit.ShowDialog();
			if(formProcEdit.DialogResult!=DialogResult.OK) {
				if(!ProceduresArea.IsOn()) {
					Procedures.Delete(procedure.ProcNum);
				}
				return false;
			}
			if(procedure.ProcNum==ProcedureSaves.PROCNUM_UNSAVED) {//collected: QuickCharge_Routed stores it with the others
				return true;
			}
			if(procedure.ProcStatus==ProcStat.C) {
				AutomationL.Trigger(EnumAutomationTrigger.ProcedureComplete,new List<string>() { ProcedureCodes.GetStringProcCode(procedure.CodeNum) },_patient.PatNum);
				if(!ProceduresArea.IsOn()) {//else the API did it
					Procedures.AfterProcsSetComplete(new List<Procedure>() { procedure });
				}
			}
			return true;
		}

		///<summary>For one patient in HQ db with thousands of big email rows, it was taking 9 seconds to refresh. This reduces it to 1 second.  A better fix would be for the grid to be internally faster for this scenario.</summary>
		public void LayoutPanelsAndRefreshMainGrids(bool doLogFillMain=false) {
			gridAccount.ListGridRows.Clear();
			gridComm.ListGridRows.Clear();
			LayoutPanels();
			if(doLogFillMain) {//Only log this fill on the refresh method call
				Logger.LogAction("FillMain",LogPath.AccountModule,() => FillMain());
			}
			else {
				FillMain();
			}
			FillComm();
		}

		///<summary>This used to be a layout event, but that was making it get called far too frequently.  Now, this must explicitly and intelligently be called.</summary>
		public void LayoutPanels() {
			textUrgFinNote.Font=new Font(UiTheme.FontBody.FontFamily,LayoutManager.ScaleF(UiTheme.FontBody.SizeInPoints));//The body token (UI-2a-5).
			//splitContainerParent
			//  Panel1: splitContainerRepChargesPP
			//    Panel1: gridRepeat
			//    Panel2: gridPayPlan
			//  Panel2: splitContainerAccountCommLog
			//    Panel1: tabControlAccount
			//      tabPagePatAccount: gridAccount
			//			tabPageAutoOrtho: gridAutoOrtho
			//      tabPageOrthoCases: gridOrthoCases
			//      tabPageHiddenSplits: gridTpSplits
			//    Panel2: 
			//      gridComm
			LayoutManager.MoveLocation(splitContainerParent,new Point(0,LayoutManager.Scale(63)));
			LayoutManager.MoveSize(splitContainerParent,new Size(tabControlShow.Left-1,Height-splitContainerParent.Top-1));
			//If the two top grids are not visible, collapse the entire parent panel 1 so it does not show extra white space.
			splitContainerParent.Panel1Collapsed=!_showGridPayPlan && !_showGridRepeating;
			if(!splitContainerParent.Panel1Collapsed) {
				if(_showGridRepeating) {
					splitContainerRepChargesPP.Panel1Collapsed=false;
				}
				else {
					splitContainerRepChargesPP.Panel1Collapsed=true;
					splitContainerParent.Panel1MinSize=LayoutManager.Scale(20);
				}
				if(_showGridPayPlan) {
					splitContainerRepChargesPP.Panel2Collapsed=false;
				}
				else{
					splitContainerRepChargesPP.Panel2Collapsed=true;
					splitContainerParent.Panel1MinSize=LayoutManager.Scale(20);
				}
			}
			//If both visible, make sure the minimum size is set back to orignal value.
			if(_showGridPayPlan && _showGridRepeating) {
				splitContainerParent.Panel1MinSize=LayoutManager.Scale(45);
			}
			if(gridAccount.HScrollVisible) {
				splitContainerParent.Panel2MinSize=LayoutManager.Scale(85);//85px is the height needed for the account grid and the commlog grid.
				splitContainerAccountCommLog.Panel1MinSize=LayoutManager.Scale(60);//60px is the height needed for the tabs, the grid title, and the horizontal scrollbar.
			}
			else{
				splitContainerParent.Panel2MinSize=LayoutManager.Scale(85)-gridAccount.HScrollHeight;
				splitContainerAccountCommLog.Panel1MinSize=LayoutManager.Scale(60)-gridAccount.HScrollHeight;
			}
			gridPatInfo.Visible=_listDisplayFieldsPatInfo?.Count!=0;
			//only show the auto ortho grid and tab control if they have the show feature enabled.
			//otherwise, hide the tabs and re-size the account grid.
			if(!PrefC.GetBool(PrefName.OrthoEnabled)) {
				tabControlAccount.TabPages.Remove(tabPageAutoOrtho);
			}
			else if(!tabControlAccount.TabPages.Contains(tabPageAutoOrtho)) {
				LayoutManager.Add(tabPageAutoOrtho,tabControlAccount);
			}
			if(!OrthoCases.HasOrthoCasesEnabled()) {
				tabControlAccount.TabPages.Remove(tabPageOrthoCases);
			}
			else if(!tabControlAccount.TabPages.Contains(tabPageOrthoCases)) {
				LayoutManager.Add(tabPageOrthoCases,tabControlAccount);
			}
			if(_listPaySplitsHidden.Count==0) {//might need to get updated more often than from loadData. Not sure how much we care. 
				tabControlAccount.TabPages.Remove(tabPageHiddenSplits);
			}
			else{
				if(!tabControlAccount.TabPages.Contains(tabPageHiddenSplits)) {
					LayoutManager.Add(tabPageHiddenSplits,tabControlAccount);
				}
				List<PaySplit> listPaySplits=gridTpSplits.GetTags<PaySplit>();
				double totPaySplitAmount=listPaySplits.Sum(x => x.SplitAmt);
				if(CompareDouble.IsZero(totPaySplitAmount)) {
					tabPageHiddenSplits.ColorTab=Color.Empty;
				}
				else{
					tabPageHiddenSplits.ColorTab=Color.LightCoral;//make the tab red if hidden splits do not total $0
				}
			}
			if(tabControlAccount.TabPages.Contains(tabPageAutoOrtho)
				|| tabControlAccount.TabPages.Contains(tabPageHiddenSplits)
				|| tabControlAccount.TabPages.Contains(tabPageOrthoCases))
			{//if any additional tabs present besides main one
				tabControlAccount.TabsAreCollapsed=false;
				return;
			}
			tabControlAccount.TabsAreCollapsed=true;
		}

		///<summary>Returns true if the payment plan should be displayed.</summary>
		private bool DoShowPayPlan(bool doShowCompletedPlans,bool isClosed,double balance) {
			if(doShowCompletedPlans) {
				return true;
			}
			//do not hide payment plans that still have a balance
			return !isClosed || !CompareDouble.IsEqual(balance,0);
		}

		private string GetCellTextSuperFamName(Patient patientGuar) {
			//Make a string that displays all the names of the family members.
			//Always start with the guarantor followed by the rest of the family.
			string stringReturn = patientGuar.GetNameLF();
			//From here down, we are adding family members to the string
			//when the family is currently selected in the superfam grid.
			for(int i = 0;i<_listPatientsSuperFamilyMembers.Count;i++) {
				if(_listPatientsSuperFamilyMembers[i].Guarantor!=patientGuar.Guarantor) {
					continue; //Not part of patientGuar's family.
				}
				if(_listPatientsSuperFamilyMembers[i].PatNum==patientGuar.PatNum) {
					continue; //Guarantor is already in the string.
				}
				if(PatientLinks.WasPatientMerged(_listPatientsSuperFamilyMembers[i].PatNum,_loadData.ListMergeLinks)) {
					continue; //Patient was merged into another patient, we only want the 'other' patient.
				}
				stringReturn+="\r\n   "+StringTools.Truncate(_listPatientsSuperFamilyMembers[i].GetNameLF(),40,true);
			}
			return stringReturn;
		}

		///<summary>Returns a list of CreateClaimItems comprised from the selected items within gridAccount.
		///If no rows are currently selected then the list returned will be comprised of all items within the "account" table in the DataSet.</summary>
		private List<CreateClaimItem> GetCreateClaimItemsFromUI() {
			//There have been reports of concurrency issues so make a deep copy of the selected indices and the table first to help alleviate the problem.
			//See task #830623 and task #1266253 for more details.
			int[] intArraySelectedIndices=(int[])gridAccount.SelectedIndices.Clone();
			DataTable table=GetTableFromDataSet("account");
			List<CreateClaimItem> listCreateClaimItems=ClaimL.GetCreateClaimItems(table,intArraySelectedIndices);
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {
				//We do not want to consider Canadian lab procs to be selected.  If we do, these lab procs will later cause the corresponding lab ClaimProcs to 
				//be included in the Claim's list of ClaimProcs, which will then cause the ClaimProcs for the labs to get a LineNumber, which will in turn cause
				//the EOB Importer to fail because the LineNumbers in the database's list of ClaimProcs no longer match the EOB LineNumbers.
				listCreateClaimItems.RemoveAll(x => x.ProcNumLab!=0);
			}
			return listCreateClaimItems;
		}

		private string GetPatNameFromTable(DataTable table,int index) {
			string name=table.Rows[index]["name"].ToString();
			if(PrefC.GetBool(PrefName.TitleBarShowSpecialty) && string.Compare(name,"Entire Family",true)!=0) {
				long patNum=PIn.Long(table.Rows[index]["PatNum"].ToString());
				string specialty=_accountModuleData!=null ? _family.GetPatient(patNum).Specialty : Patients.GetPatientSpecialtyDef(patNum)?.ItemName??"";//READS-RD6
				name+=string.IsNullOrWhiteSpace(specialty)?"":"\r\n"+specialty;
			}
			return name;
		}

		///<summary>Returns a deep copy of the corresponding table from the main data set.
		///Utilizes a lock object that is partially implemented in an attempt to fix an error when invoking DataTable.Clone()</summary>
		private DataTable GetTableFromDataSet(string tableName) {
			DataTable table;
			lock(_lockDataSetMain) {
				table=_dataSetMain.Tables[tableName].Clone();
				for(int i=0;i<_dataSetMain.Tables[tableName].Rows.Count;i++) {
					table.ImportRow(_dataSetMain.Tables[tableName].Rows[i]);
				}
			}
			return table;
		}

		/// <summary>Saves the statement.  Attaches a pdf to it by creating a doc object.  Prints it or emails it.  </summary>
		///<param name="isSinceBalZero">READS-BILLING: the OpenPMS API works out the first day.</param>
		private void PrintStatement(Statement statement,bool isSinceBalZero=false) {
			ApplyServiceDateViewToNewStatement(statement);//M2-SDV
			if(StatementRunL.IsApiWay()) {
				PrintStatementThroughApi(statement,isSinceBalZero);
				return;
			}
			Cursor=Cursors.WaitCursor;
			Statements.AgeAndSetBalances(statement);
			Statements.Insert(statement);
			SheetDef sheetDef=SheetUtil.GetStatementSheetDef(statement);
			Sheet sheet=SheetUtil.CreateSheet(sheetDef,statement.PatNum,statement.HidePayment);
			DataSet dataSet=AccountModules.GetAccount(statement.PatNum,statement,isComputeAging:false,doShowHiddenPaySplits:statement.IsReceipt);
			sheet.Parameters.Add(new SheetParameter(true,"Statement") { ParamValue=statement });
			SheetFiller.FillFields(sheet,dataSet,statement);
			SheetUtil.CalculateHeights(sheet,dataSet,statement);
			string tempPath=CodeBase.ODFileUtils.CombinePaths(PrefC.GetTempFolderPath(),statement.PatNum.ToString()+".pdf");
			SheetPrinting.CreatePdf(sheet,tempPath,statement,dataSet:dataSet);
			long category=0;
			List<Def> listDefs=Defs.GetDefsForCategory(DefCat.ImageCats,true);
			bool wasStatementDeleted=false;
			for(int i=0;i<listDefs.Count;i++) {
				if(Regex.IsMatch(listDefs[i].ItemValue,"S")) {
					category=listDefs[i].DefNum;
					break;
				}
			}
			if(category==0) {
				category=listDefs[0].DefNum;//put it in the first category.
			}
			//create doc--------------------------------------------------------------------------------------
			Document document=null;
			try {
				document=ImageStore.Import(tempPath,category,Patients.GetPat(statement.PatNum));
			}
			catch {
				this.Cursor=Cursors.Default;
				MsgBox.Show(this,"Error saving document.");
				return;
			}
			document.ImgType=ImageType.Document;
			if(statement.IsInvoice) {
				document.Description=Lan.g(this,"Invoice");
			}
			else {
				if(statement.IsReceipt) {
					document.Description=Lan.g(this,"Receipt");
				}
				else {
					document.Description=Lan.g(this,"Statement");
				}
			}
			statement.DateSent=document.DateCreated;
			statement.DocNum=document.DocNum;//this signals the calling class that the pdf was created successfully.
			Statements.AttachDoc(statement.StatementNum,document);
			//if(ImageStore.UpdatePatient == null) {
			//	ImageStore.UpdatePatient = new FileStore.UpdatePatientDelegate(Patients.Update);
			//}
			Patient patientGuarantor=Patients.GetPat(statement.PatNum);
			string guarFolder=ImageStore.GetPatientFolder(patientGuarantor,ImageStore.GetPreferredAtoZpath());
			//OpenPmsDental.Imaging.ImageStoreBase imageStore = OpenPmsDental.Imaging.ImageStore.GetImageStore(guar);
			if(statement.Mode_==StatementMode.Email) {
				if(!Security.IsAuthorized(EnumPermType.EmailSend)) {
					Cursor=Cursors.Default;
					return;
				}
				EmailMessage emailMessage=EmailMessages.CreateEmailMessageForStatement(statement,patientGuarantor,guarFolder);
				using FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(emailMessage,EmailAddresses.GetByClinic(patientGuarantor.ClinicNum));
				formEmailMessageEdit.IsNew=true;
				formEmailMessageEdit.ShowDialog();
				//If user clicked delete or cancel, delete pdf and statement
				if(formEmailMessageEdit.DialogResult==DialogResult.Cancel) {
					Patient patient;
					string patFolder;
					if(statement.DocNum!=0) {
						//delete the pdf
						patient=Patients.GetPat(statement.PatNum);
						patFolder=ImageStore.GetPatientFolder(patient,ImageStore.GetPreferredAtoZpath());
						List<Document> listDocuments=new List<Document>();
						listDocuments.Add(Documents.GetByNum(statement.DocNum));
						try {
							ImageStore.DeleteDocuments(listDocuments,patFolder);
						}
						catch {  //Image could not be deleted, in use.
							//This should never get hit because the file was created by this user within this method.  
							//If the doc cannot be deleted, then we will not stop them, they will have to manually delete it from the images module.
						}
					}
					//delete statement
					Statements.Delete(statement);
					wasStatementDeleted=true;
				}
			}
			else {//not email
				if(ODBuild.IsDebug()) {
					//don't bother to check valid path because it's just debug.
					Document document2=Documents.GetByNum(statement.DocNum);
					string imgPath=ImageStore.GetFilePath(document2,guarFolder);
					DateTime dateTimeNow=DateTime.Now;
					while(DateTime.Now<dateTimeNow.AddSeconds(5) && !FileAtoZ.Exists(imgPath)) {//wait up to 5 seconds.
						Application.DoEvents();
					}
					try {
						FileAtoZ.StartProcess(imgPath);
					}
					catch(Exception ex) {
						FriendlyException.Show($"Unable to open the following file: {document2.FileName}",ex);
					}
				}
				else {
					//Thread thread=new Thread(new ParameterizedThreadStart(SheetPrinting.PrintStatement));
					//thread.Start(new List<object> { sheetDef,stmt,tempPath });
					//NOTE: This is printing a "fresh" GDI+ version of the statment which is ever so slightly different than the PDFSharp statment that was saved to disk.
					sheet=SheetUtil.CreateSheet(sheetDef,statement.PatNum,statement.HidePayment);
					SheetFiller.FillFields(sheet,dataSet,statement);
					SheetUtil.CalculateHeights(sheet,dataSet,statement);
					SheetPrinting.Print(sheet,1,false,statement);//use GDI+ printing, which is slightly different than the pdf.
				}
			}
			if(!wasStatementDeleted) {
				Statements.SyncStatementProdsForStatement(dataSet,statement.StatementNum,statement.DocNum);
			}
			Cursor=Cursors.Default;
		}

		///<summary>SP-STMT: the toolbar's Statement, Receipt and E-mail Statement through the OpenPMS API: the statement is saved (createStatement), drawn
		///and filed in the patient's documents with its statement products (createStatementDocument), then e-mailed (the document's file attached,
		///as before) or shown in the program's print preview (getStatementPdf). A dropped e-mail deletes the statement and its document again, and so does a step that fails or is cancelled
		///(StatementMaker): it is stored as sent from the start.</summary>
		private void PrintStatementThroughApi(Statement statement,bool isSinceBalZero=false) {
			if(!StatementRunL.CanWrite(FindForm(),out _)) {
				return;
			}
			bool isEmail=statement.Mode_==StatementMode.Email;
			if(isEmail && !Security.IsAuthorized(EnumPermType.EmailSend)) {//before there is a statement that counts as sent
				return;
			}
			Patient patientGuarantor=null;
			if(isEmail) {
				try {
					patientGuarantor=Patients.GetPat(statement.PatNum);
				}
				catch(OpenPmsDentalBusiness.Api.ApiException ex) {
					MessageBox.Show(this,ex.Message);
					return;
				}
			}
			OpenPmsDentalBusiness.Api.StatementsArea.StatementMaker statementMaker=new OpenPmsDentalBusiness.Api.StatementsArea.StatementMaker(statement,isSinceBalZero,isPdfNeeded:!isEmail);
			UI.ProgressWin progressWin=new UI.ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Drawing the statement...");
			progressWin.ActionMain=() => statementMaker.Make(progressWin.CancellationToken);
			try {
				progressWin.ShowDialog();
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				string textLeft=statementMaker.GetLeftText();
				MessageBox.Show(this,ex.Message+(textLeft=="" ? "" : "\r\n\r\n"+StoredTextNamer.ForMessage(textLeft)));
				return;
			}
			if(progressWin.IsCancelled) {
				_=ShowLeftAfterCancelAsync(statementMaker);//the step it was at goes on, and then it is taken back
				return;
			}
			if(!isEmail) {
				if(statementMaker.Pdf!=null) {
					using FormPdfPreview formPdfPreview=new FormPdfPreview();
					formPdfPreview.Pdf=statementMaker.Pdf;
					formPdfPreview.Text=statement.IsReceipt ? Lan.g(this,"Receipt") : Lan.g(this,"Statement");
					formPdfPreview.ShowDialog(FindForm());
				}
				return;
			}
			EmailMessage emailMessage=null;
			EmailAddress emailAddress=null;
			bool isEmailDropped=true;//without an answer there is no e-mail to send either
			string textNotMade="";
			try {
				if(IsStatementReadThroughApi) {
					emailMessage=StatementEmailL.Make(FindForm(),statement.StatementNum,patientGuarantor,isExcludeTransfers:false);
				}
				else {
					string guarFolder=ImageStore.GetPatientFolder(patientGuarantor,ImageStore.GetPreferredAtoZpath());
					emailMessage=EmailMessages.CreateEmailMessageForStatement(statement,patientGuarantor,guarFolder);
				}
				emailAddress=EmailAddresses.GetByClinic(patientGuarantor.ClinicNum);
			}
			catch(Exception ex) when(ex is OpenPmsDentalBusiness.Api.ApiException || ex is ApplicationException || ex is System.IO.IOException || ex is UnauthorizedAccessException) {
				emailMessage=null;
				textNotMade=Lan.g(this,"The e-mail could not be made:")+" "+ex.Message+"\r\n\r\n";
			}
			if(emailMessage!=null) {
				using FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(emailMessage,emailAddress);
				formEmailMessageEdit.IsNew=true;
				formEmailMessageEdit.ShowDialog();
				isEmailDropped=formEmailMessageEdit.DialogResult==DialogResult.Cancel;
			}
			if(isEmailDropped) {
				try {
					//The user just made it: its document goes with it.
					Statements.DeleteStatements(new List<Statement> { statement },forceImageDelete:true,from:OpenPmsDentalBusiness.Api.ApiStatements.FromAccountModule);
					if(emailMessage==null) {//the user dropped nothing
						MessageBox.Show(this,textNotMade+Lan.g(this,"The statement that was made for this e-mail was deleted again."));
					}
				}
				catch(Exception ex) when(ex is OpenPmsDentalBusiness.Api.ApiException || ex is ApplicationException) {
					MessageBox.Show(this,textNotMade+StoredTextNamer.ForMessage(ex.Message)//NAMES-2: the statement by name
						+(ex is OpenPmsDentalBusiness.Api.ApiException ? "\r\n\r\n"+Lan.g(this,"The statement that was made for this e-mail may still be in the account.") : ""));
				}
			}
		}

		///<summary>Says it, once the cancelled action has ended, when its statement stayed in the account or may have.</summary>
		private async System.Threading.Tasks.Task ShowLeftAfterCancelAsync(OpenPmsDentalBusiness.Api.StatementsArea.StatementMaker statementMaker) {
			try {
				await System.Threading.Tasks.Task.Run(statementMaker.EndAfterCancelAsync);
				string textLeft=statementMaker.GetLeftText();
				if(textLeft!="" && !IsDisposed) {
					MessageBox.Show(this,StoredTextNamer.ForMessage(textLeft));
				}
			}
			catch(Exception ex) {//nobody waits for this
				OpenPmsDentalBusiness.Api.ApiLog.Write("Account: what a cancelled statement left could not be shown ("+ex.GetType().Name+").");
			}
		}

		private int SortPatientListBySuperFamily(Patient patient1,Patient patient2) {
			if(patient1.PatNum==patient2.PatNum) {
				return 0;
			}
			if(patient1.PatNum==patient1.SuperFamily) {//Superheads always go to the top no matter what.
				return -1;
			}
			if(patient2.PatNum==patient2.SuperFamily) {
				return 1;
			}
			//Sort Inactive patients to bottom of list.
			if(patient1.PatStatus!=patient2.PatStatus) {
				if(patient1.PatStatus==PatientStatus.Inactive) {
					return 1;
				}
				if(patient2.PatStatus==PatientStatus.Inactive) {
					return -1;
				}
			}
			//The sorting below happens when they are both active or both inactive.
			switch(_sortStrategySuperFam) {
				case SortStrategy.NameAsc:
					return patient1.GetNameLF().CompareTo(patient2.GetNameLF());
				case SortStrategy.NameDesc:
					return patient2.GetNameLF().CompareTo(patient1.GetNameLF());
				case SortStrategy.PatNumAsc:
					return patient1.PatNum.CompareTo(patient2.PatNum);
				case SortStrategy.PatNumDesc:
					return patient2.PatNum.CompareTo(patient1.PatNum);
				default:
					return patient1.PatNum.CompareTo(patient2.PatNum);//Default behavior
			}
		}

		///<summary>Call this before inserting new repeat charge to update patient.BillingCycleDay if no other repeat charges exist.
		///Changes the patient's BillingCycleDay to today if no other active repeat charges are on the patient's account</summary>
		private void UpdatePatientBillingDay(long patNum) {
			if(RepeatCharges.ActiveRepeatChargeExists(patNum)) {
				return;
			}
			Patient patientOld=Patients.GetPat(patNum);
			if(patientOld.BillingCycleDay==DateTime.Today.Day) {
				return;
			}
			Patient patientNew=patientOld.Copy();
			patientNew.BillingCycleDay=DateTime.Today.Day;
			SetupListsL.TrySave(() => Patients.Update(patientNew,patientOld));
		}
		#endregion Methods - Private Other

		#region Methods - Helpers
		///<summary>If the user selects multiple procedures (validated) then we pass the selected procedures to FormMultiAdj. Otherwise if the user
		///selects one procedure (not validated) we maintain the previous functionality of opening FormAdjust.</summary>
		private void AddAdjustmentToSelectedProcsHelper(bool openMultiAdj=false) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			Plugins.HookAddCode(this,"ContrAccount.AddAdjustmentToSelectedProcsHelper_beginning",_patient,gridPayPlan);
			bool isTsiAdj=TsiTransLogs.IsTransworldEnabled(_patient.ClinicNum)
				&& Patients.IsGuarCollections(_patient.Guarantor)
				&& !MsgBox.Show(this,MsgBoxButtons.YesNo,"The guarantor of this family has been sent to TSI for a past due balance.  "
					+"Is this an adjustment applied by the office?\r\n\r\n"
					+"Yes - this is an adjustment applied by the office\r\n\r\n"
					+"No - this adjustment is the result of a payment received from TSI");
			DataTable tableAcct=_dataSetMain.Tables["account"];
			List<long> listProcNumsSelected=new List<long>();
			for(int i=0;i<gridAccount.SelectedIndices.Length;i++) {
				long procNum=PIn.Long(tableAcct.Rows[gridAccount.SelectedIndices[i]]["ProcNum"].ToString());
				if(procNum==0) {
					MsgBox.Show(this,"You can only select procedures.");
					return;
				}
				listProcNumsSelected.Add(procNum);
			}
			//If the user selected multiple procedures or clicked the Add Multi Adj button then open FormMultiAdj.
			if(listProcNumsSelected.Count>1 || openMultiAdj) {
				//Open the form with only the selected procedures
				using FormAdjMulti formAdjMulti=new FormAdjMulti(_patient,listProcNumsSelected);
				formAdjMulti.ShowDialog();
			}
			else {
				Patient patient=_patient;
				Adjustment adjustment=new Adjustment();
				adjustment.DateEntry=DateTime.Today;//cannot be changed. Handled automatically
				adjustment.AdjDate=DateTime.Today;
				adjustment.ProcDate=DateTime.Today;
				adjustment.ProvNum=_patient.PriProv;
				adjustment.PatNum=_patient.PatNum;
				adjustment.ClinicNum=_patient.ClinicNum;
				if(gridAccount.SelectedGridRows.Count==1) {
					if(!TryGetOrthoLinked(listProcNumsSelected,out bool isOrthoLinked)) {
						return;
					}
					if(isOrthoLinked) {
						MsgBox.Show(this,"Procedures linked to ortho cases cannot be adjusted.");
						return;
					}
					long procNum=PIn.Long(tableAcct.Rows[gridAccount.SelectedIndices[0]]["ProcNum"].ToString());
					Procedure procedure=Procedures.GetOneProc(procNum,false);
					if(!Security.IsAuthorized(EnumPermType.ProcCompleteAddAdj,Procedures.GetDateForPermCheck(procedure))) {
						return;
					}
					adjustment.ProcNum=procNum;
					if(procedure!=null) {
						adjustment.ProvNum=procedure.ProvNum;
						adjustment.ClinicNum=procedure.ClinicNum;
						adjustment.PatNum=procedure.PatNum;
						if(adjustment.PatNum!=_patient.PatNum) {
							patient=_family.GetPatient(adjustment.PatNum)??Patients.GetPat(adjustment.PatNum);
						}
					}
				}
				using FormAdjust formAdjust=new FormAdjust(patient,adjustment,isTsiAdj);
				formAdjust.IsNew=true;
				formAdjust.ShowDialog();
				//Shared.ComputeBalances();
			}
			ModuleSelected(_patient.PatNum);
		}

		/// <summary>Return the clinic specific ClearningHouse based on the claim the user clicked on. Can return null.</summary>
		private Clearinghouse GetClearingHouseForClaim() {
			DataTable table=_dataSetMain.Tables["account"];
			//Guaranteed to be exactly one claim selected (among possible other selections) when called from contextMenuAcctGrid_Popup()
			int idxClaimSelected=gridAccount.SelectedIndices.ToList().Find(x => table.Rows[x]["ClaimNum"].ToString()!="0");
			long claimNum=PIn.Long(table.Rows[idxClaimSelected]["ClaimNum"].ToString());
			Claim claim=Claims.GetClaim(claimNum);
			return ClaimL.GetClearinghouseOrNull(claim);
		}

		private void PayPlanHelper(PayPlanModes payPlanMode) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			if(!Security.IsAuthorized(EnumPermType.PayPlanEdit)) {
				return;
			}
			bool isTsiPayplan=TsiTransLogs.IsTransworldEnabled(_family.Guarantor.ClinicNum) && Patients.IsGuarCollections(_patient.Guarantor,false);
			string msg="";
			if(isTsiPayplan) {
				if(!Security.IsAuthorized(EnumPermType.Billing,true)) {
					msg=Lan.g(this,"The guarantor of this family has been sent to TSI for a past due balance.")+"\r\n"
						+Lan.g(this,"Creating a payment plan for this guarantor would cause the account to be suspended in the TSI system but you are not "
							+"authorized for")+"\r\n"
						+GroupPermissions.GetDesc(EnumPermType.Billing);
					MessageBox.Show(this,msg);
					return;
				}
				string billingType=Defs.GetName(DefCat.BillingTypes,PrefC.GetLong(PrefName.TransworldPaidInFullBillingType));
				msg=Lan.g(this,"The guarantor of this family has been sent to TSI for a past due balance.")+"\r\n"
					+Lan.g(this,"Creating this payment plan will suspend the TSI account for a maximum of 50 days if the account is in the Accelerator or "
						+"Profit Recovery stage.")+"\r\n"
					+Lan.g(this,"Continue creating the payment plan?")+"\r\n\r\n"
					+Lan.g(this,"Yes - Create the payment plan, send a suspend message to TSI, and change the guarantor's billing type to")+" "
						+billingType+".\r\n\r\n"
					+Lan.g(this,"No - Do not create the payment plan and allow TSI to continue managing the account.");
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,msg)) {
					return;
				}
			}
			PayPlan payPlan=new PayPlan();
			payPlan.IsNew=true;
			payPlan.PatNum=_patient.PatNum;
			payPlan.Guarantor=_patient.Guarantor;
			if(payPlanMode.HasFlag(PayPlanModes.Insurance)) {
				payPlan.Guarantor=0;//Insurance PayPlans have no guarantor because they are charged to insurance
			}
			payPlan.PayPlanDate=DateTime.Today;
			payPlan.CompletedAmt=0;
			long patNumGoto=0;
			if(payPlanMode.HasFlag(PayPlanModes.Dynamic)) {
				payPlan.IsDynamic=true;
				payPlan.ChargeFrequency=PayPlanFrequency.Monthly;
				if(!LedgerCalls.IsOn()) {//through the OpenPMS API there is no plan before it is saved (MA-ROUTE-LEDGER)
					payPlan.PayPlanNum=PayPlans.Insert(payPlan);
				}
				using FormPayPlanDynamic formPayPlanDynamic=new FormPayPlanDynamic(payPlan);
				formPayPlanDynamic.IsSuspendConfirmed=isTsiPayplan;
				formPayPlanDynamic.ShowDialog();
				if(LedgerCalls.IsOn()) {
					payPlan.PayPlanNum=formPayPlanDynamic.PayPlanNumSaved;
				}
				patNumGoto=formPayPlanDynamic.PatNumGoto;
			}
			else {
				if(!LedgerCalls.IsOn()) {
					payPlan.PayPlanNum=PayPlans.Insert(payPlan);
				}
				using FormPayPlan formPayPlan=new FormPayPlan(payPlan);
				formPayPlan.TotalAmt=_patient.EstBalance;
				formPayPlan.IsNew=true;
				formPayPlan.IsInsPayPlan=true;
				formPayPlan.IsSuspendConfirmed=isTsiPayplan;
				formPayPlan.ShowDialog();
				if(LedgerCalls.IsOn()) {
					payPlan.PayPlanNum=formPayPlan.PayPlanNumSaved;
				}
				patNumGoto=formPayPlan.PatNumGoto;
			}
			long patNumGuar=_family.Guarantor.PatNum;//before another patient, perhaps of another family, is shown
			if(PatientL.GetForGoTo(patNumGoto) is Patient patientGoto) {
				GlobalFormOpenDental.PatientSelected(patientGoto,false);
				ModuleSelected(patNumGoto);//switches to other patient.
			}
			else{
				ModuleSelected(_patient.PatNum);
			}
			if(isTsiPayplan && PayPlans.GetOne(payPlan.PayPlanNum)!=null) {
				//OS-VENDOR: the OpenPMS API sends the suspend message and sets the paid-in-full billing type (updateTransworldAccountStatus, SS,
				//Source AccountModule).
				msg="";
				bool isSent=false;
				if(ProgramLinksL.TryRun(Lan.g(this,"Suspending the account with Transworld..."),"Suspending the account with Transworld",
					x => x.UpdateTransworldAccountStatus(new List<long> { patNumGuar },"SS",null,"AccountModule"),
					out OpenPmsDentalBusiness.Api.SystemTransworldSendResult systemTransworldSendResult,out string error,isQuiet:true))
				{
					OpenPmsDentalBusiness.Api.ProgramLinks.TransworldSendSummary transworldSendSummary=OpenPmsDentalBusiness.Api.ProgramLinks.ProgramLinkRules.GetTransworldSendSummary(
						systemTransworldSendResult,new List<long> { patNumGuar });
					msg=transworldSendSummary.Message;
					isSent=transworldSendSummary.PatNumsNotSent.Count==0;
				}
				else {
					msg=error;
				}
				if(!string.IsNullOrEmpty(msg)) {
					MessageBox.Show(this,msg+(isSent ? "" : "\r\n"+Lan.g(this,"The account will have to be suspended manually using the A/R Manager or the TSI web portal.")));
				}
			}
		}

		///<summary>Centralize validation for the DXC right click options. Validation logic taken from the FormClaimEdit.cs OpenAttachmentForm method.</summary>
		private bool ValidateRightClickDXC(Claim claim) {
			if(!Security.IsAuthorized(EnumPermType.ClaimView)) {//as opening the claim from the same list (owner, 2026-12-26)
				return false;
			}
			if(claim==null) {
				MsgBox.Show(this,"Claim has been deleted by another user.");
				return false;
			}
			if(claim.ClaimStatus=="W") {
				ClaimSendQueueItem[] claimSendQueueItemsArray=Claims.GetQueueList(claim.ClaimNum,claim.ClinicNum,0);
				if(!claimSendQueueItemsArray[0].CanSendElect) {
					MsgBox.Show(this,"Carrier is not set to Send Claims Electronically.");
					return false;
				}
				Clearinghouse clearinghouseHq=ClearinghouseL.GetClearinghouseHq(claimSendQueueItemsArray[0].ClearinghouseNum);
				Clearinghouse clearinghouseClin=ClaimL.GetClearinghouseForClinic(clearinghouseHq,claim.ClinicNum);
				claimSendQueueItemsArray[0]=Eclaims.GetMissingData(clearinghouseClin,claimSendQueueItemsArray[0]);
				if(claimSendQueueItemsArray[0].MissingData!="") {
					MessageBox.Show("Cannot add attachments until missing data is fixed:\r\n"+claimSendQueueItemsArray[0].MissingData);
					return false;
				}
			}
			return true;
		}

		#endregion Methods - Helpers

		#region Methods - Inactive
		//private void textCC_Leave(object sender,EventArgs e) {
		//  if(FamCur==null)
		//    return;
		//  if(CCChanged) {
		//    CCSave();
		//    CCChanged=false;
		//    ModuleSelected(PatCur.PatNum);
		//  }
		//}

		//private void textCCexp_Leave(object sender,EventArgs e) {
		//  if(FamCur==null)
		//    return;
		//  if(CCChanged) {
		//    CCSave();
		//    CCChanged=false;
		//    ModuleSelected(PatCur.PatNum);
		//  }
		//}

		//private void CCSave() {
		//  string cc=textCC.Text;
		//  if(Regex.IsMatch(cc,@"^\d{4}-\d{4}-\d{4}-\d{4}$")) {
		//    PatientNoteCur.CCNumber=cc.Substring(0,4)+cc.Substring(5,4)+cc.Substring(10,4)+cc.Substring(15,4);
		//  }
		//  else{
		//    PatientNoteCur.CCNumber=cc;
		//  }
		//  string exp=textCCexp.Text;
		//  if(Regex.IsMatch(exp,@"^\d\d[/\- ]\d\d$")) {//08/07 or 08-07 or 08 07
		//    PatientNoteCur.CCExpiration=new DateTime(Convert.ToInt32("20"+exp.Substring(3,2)),Convert.ToInt32(exp.Substring(0,2)),1);
		//  }
		//  else if(Regex.IsMatch(exp,@"^\d{4}$")) {//0807
		//    PatientNoteCur.CCExpiration=new DateTime(Convert.ToInt32("20"+exp.Substring(2,2)),Convert.ToInt32(exp.Substring(0,2)),1);
		//  } 
		//  else if(exp=="") {
		//    PatientNoteCur.CCExpiration=new DateTime();//Allow the experation date to be deleted.
		//  } 
		//  else {
		//    MsgBox.Show(this,"Expiration format invalid.");
		//  }
		//  PatientNotes.Update(PatientNoteCur,PatCur.Guarantor);
		//}

		//private void FillPatientButton() {
		//	Patients.AddPatsToMenu(menuPatient,new EventHandler(menuPatient_Click),PatCur,FamCur);
		//}

		//private void textCC_TextChanged(object sender,EventArgs e) {
		//  CCChanged=true;
		//  if(Regex.IsMatch(textCC.Text,@"^\d{4}$")
		//    || Regex.IsMatch(textCC.Text,@"^\d{4}-\d{4}$")
		//    || Regex.IsMatch(textCC.Text,@"^\d{4}-\d{4}-\d{4}$")) 
		//  {
		//    textCC.Text=textCC.Text+"-";
		//    textCC.Select(textCC.Text.Length,0);
		//  }
		//}

		//private void textCCexp_TextChanged(object sender,EventArgs e) {
		//  CCChanged=true;
		//}

		/*private void butTask_Click(object sender, System.EventArgs e) {
			//FormTaskListSelect FormT=new FormTaskListSelect(TaskObjectType.Patient,PatCur.PatNum);
			//FormT.ShowDialog();
		}*/

		//private void gridProg_MouseUp(object sender,MouseEventArgs e) {
		//}
		#endregion Methods - Inactive

		///<summary>FB-2d: the windows open beside the program, set by the main window; null in a test without it (the windows then block).</summary>
		public PatientWindows PatientWindowsOpen { get; set; }

		///<summary>After a window beside the program closed: the module refreshes when it still shows that patient; otherwise the next module
		///switch does.</summary>
		///<summary>FB-2d-3: an existing payment beside the program; the module refreshes when it closes.</summary>
		private void ShowPaymentBeside(Payment payment) {
			using ApiSaveScope apiSaveScope=SavesOfAccount();//READS-RD6
			long patNumShown=_patient.PatNum;
			BesideProgramWindows.ShowPayment(PatientWindowsOpen,FindForm(),_patient,_family,payment,isNew:false,isSaved => RefreshIfShowing(patNumShown,isSaved));
		}

		///<param name="isSaved">What the window has saved is asked for at once, and also what it may have saved (null).</param>
		private void RefreshIfShowing(long patNum,bool? isSaved=null) {
			if(!IsDisposed && Visible && _patient!=null && _patient.PatNum==patNum) {
				ApiSaveScope.NoteSaved(_apiScreenAccount?.Saved,isSaved);
				ModuleSelected(patNum,IsFamilySelected());
			}
		}
	}

}