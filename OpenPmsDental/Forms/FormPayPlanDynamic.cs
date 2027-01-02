 using CodeBase;
using OpenPmsDental.ReportingComplex;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.WebTypes;
using PdfSharp.Pdf;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace OpenPmsDental {
	///<summary>This window is used to set up Dyanmic Payment Plans.  These rules will be used by the OpenDentalService for making charges.</summary>
	public partial class FormPayPlanDynamic : FormODBase {
		#region Public Variables
		///<summary>Go to the specified patnum. If this number is not 0, patients.Cur will change to new patnum, and Account refreshed.</summary>
		public long PatNumGoto;
		#endregion
		#region Private Variables
		private DynamicPaymentPlanModuleData _dynamicPaymentPlanData=new DynamicPaymentPlanModuleData();
		private PayPlan _payPlanOld;
		private bool _isSigOldValid;
		private bool _isLoading=true;
		///<summary>List of procedures that should be attached to a pay plan if it is new. The only time a list of Procedures should be supplied for a New PayPlan is when it's an OrthoCase.</summary>
		public List<Procedure> ListOrthoCaseProcsForNewPayPlan;
		///<summary>Will be false if pay plan was opened from another window</summary>
		bool _hasGoToButtons;
		private bool _isHeadingPrinted;
		private bool _isForNewOrthoCase;
		private int _pagesPrinted;
		/// <summary>Set to true when CreateSchedule() is called. Will be false if the payment plan terms have changed and the user has not clicked Create Schedule to generate an up-to-date schedule and note. If false, the user will be displayed a warning when saving the payment plan to encourage creating an updated schedule.</summary>
		private bool _createdSchedule;
		///<summary>PAYPLAN-PROJ (docs/specs/payplan-projection.md): the saved plan's charges to come from the OpenPMS API, read once after each read of
		///the plan from the database; null until read.</summary>
		private OpenPmsDentalBusiness.Api.Workflow.PayPlanProjection _payPlanProjection;
		///<summary>PAYPLAN-PROJ: the plan's terms as last read from the database; null for a plan not saved yet.</summary>
		private PayPlanTerms _payPlanTermsSaved;
		///<summary>PAYPLAN-PROJ: true while the grid shows the saved plan without its charges to come (they could not be read).</summary>
		private bool _isScheduleMissing;
		#endregion
		#region Properties
		private decimal _sumAttachedProduction {
			get {
				return _dynamicPaymentPlanData.ListPayPlanProductionEntries.Sum(x => (x.AmountOverride==0 ? x.AmountOriginal : x.AmountOverride));
			}
		}
		#endregion

		///<summary></summary>
		public FormPayPlanDynamic(PayPlan payPlan,bool hasGoToButtons=true) {
			InitializeComponent();
			InitializeLayoutManager();
			_dynamicPaymentPlanData=LedgerL.IsReadThroughApi ? new DynamicPaymentPlanModuleData { PayPlan=payPlan.Copy() } : PayPlanEdit.GetDynamicPaymentPlanModuleData(payPlan.Copy());
			_payPlanOld=_dynamicPaymentPlanData.PayPlan.Copy();
			_hasGoToButtons=hasGoToButtons;
			Lan.F(this);
		}

		private void FormPayPlanDynamic_Load(object sender,System.EventArgs e) {
			if(ListOrthoCaseProcsForNewPayPlan!=null) {
				_isForNewOrthoCase=true;
			}
			if(Reads_Open()) {
				return;
			}
			//OS-BILLING (docs/specs/od-service-jobs-api.md, section 7): the OpenPMS API issues the charges due (issueDynamicPayPlanCharges); the program
			//no longer issues them itself.
			if(!_payPlanOld.IsNew && _payPlanOld.PayPlanNum>0) {
				BillingChargesL.IssueDynamicPayPlanCharges(_payPlanOld.PayPlanNum);
			}
			LoadPayDataFromDB();
			Fill();
		}

		private void Fill() {
			#region Set Data
			if(_dynamicPaymentPlanData.PayPlan.IsNew && !ListOrthoCaseProcsForNewPayPlan.IsNullOrEmpty()) {
				List<long> listProcNums=ListOrthoCaseProcsForNewPayPlan.ConvertAll(x=>x.ProcNum);
				List<AccountEntry> listAccountEntries=GetAccountEntriesUnattached().FindAll(x=>listProcNums.Contains(x.ProcNum));
				AddProcedures(listAccountEntries);
			}
			#endregion
			#region Fill and Set UI Fields
			comboCategory.Items.AddDefNone();
			comboCategory.Items.AddDefs(Defs.GetDefsForCategory(DefCat.PayPlanCategories,true));
			comboCategory.SetSelectedDefNum(_dynamicPaymentPlanData.PayPlan.PlanCategory); 
			textPatient.Text=GetPatientLim(_dynamicPaymentPlanData.PayPlan.PatNum)?.GetNameLF()??"";
			textGuarantor.Text=GetPatientLim(_dynamicPaymentPlanData.PayPlan.Guarantor)?.GetNameLF()??"";
			SetTermsFromDb();
			textAmtPaid.Text=_dynamicPaymentPlanData.AmountPaid.ToStringNetFx("f");
			textCompletedAmt.Text=_dynamicPaymentPlanData.PayPlan.CompletedAmt.ToStringNetFx("f");
			textTotalTxAmt.Text=_sumAttachedProduction.ToString("f");//possibly will not by in sync with total amount if using TP procs... 
			textNote.Text=_dynamicPaymentPlanData.PayPlan.Note;
			if(_dynamicPaymentPlanData.PayPlan.IsNew) {
				tabControl1.SelectedIndex=1;//Show the Attached Production page to the user first. 
				butDelete.Visible=false;
				butClosePlan.Visible=false;
				butUnlock.Visible=false;
				textTotalPrincipal.Text="";
				if(_sumAttachedProduction!=0) {//New plan may have attached production if created from ortho case.
					textTotalPrincipal.Text=_sumAttachedProduction.ToString("f");
				}
				butAddCharge.Visible=false;
				butSaveTerms.Visible=false;
				butCancelTerms.Visible=false;
			}
			else {//already saved payment plan, user needs to unlock before they can edit anything.
				FillUiForSavedPayPlan();
			}
			if(_dynamicPaymentPlanData.PayPlan.IsClosed) {
				butSave.Text=Lan.g(this,"Reopen");
				butDelete.Enabled=false;
				butClosePlan.Enabled=false;
				labelClosed.Visible=true;
			}
			if(!_hasGoToButtons) {//Can't go to pat because another window (ex: OrthoCase) will still be open.
				butGoToGuar.Visible=false;
				butGoToPat.Visible=false;
			}
			checkExcludePast.Checked=PrefC.GetBool(PrefName.PayPlansExcludePastActivity);
			radioTpTreatAsComplete.Enabled=true;
			if(_isForNewOrthoCase //new ortho case or existing ortho case with TPOption set to 'Await Complete'
				|| (IsOfOrthoCase() && _dynamicPaymentPlanData.PayPlan.DynamicPayPlanTPOption==DynamicPayPlanTPOptions.AwaitComplete)) {
				radioTpAwaitComplete.Checked=true; //Select this because it's the only valid option for Ortho cases.
				radioTpTreatAsComplete.Enabled=false; //Disable this as it will cause issues if used with Ortho cases.
			}
			#endregion
			FillComboSheetDef();
			if(PrefC.GetBool(PrefName.PayPlansUseSheets)) {
				SetPrintButtonsForSheet();
			}
			if(IsOvercharged()) {
				labelOverchargedWarning.Visible=true;
			}
			FillCharges();
			FillProduction();
			_createdSchedule=true;//Initialize to true since plan is either new or existing terms have not yet been changed.
			#region Signature
			if(_dynamicPaymentPlanData.PayPlan.Signature!="" && _dynamicPaymentPlanData.PayPlan.Signature!=null) {
				//check to see if sheet is signed before showing
				signatureBoxWrapper.Visible=true;
				groupBoxSignature.Visible=true;
				butSignPrint.Text="View && Print";
				signatureBoxWrapper.FillSignature(_dynamicPaymentPlanData.PayPlan.SigIsTopaz,GetSignatureKey(),_dynamicPaymentPlanData.PayPlan.Signature);//fill signature
			}
			if(string.IsNullOrEmpty(_dynamicPaymentPlanData.PayPlan.Signature) || !signatureBoxWrapper.IsValid || signatureBoxWrapper.SigIsBlank) {
				_isSigOldValid=false;
			}
			else {
				_isSigOldValid=true;
			}
			#endregion
			if(!Security.IsAuthorized(EnumPermType.PayPlanEdit)) {
				DisableAllExcept(butGoToGuar,butGoToPat,butPrint,checkExcludePast,gridCharges,gridLinkedProduction);
				//allow grid so users can scroll, but de-register for event so charges cannot be modified. 
				this.gridCharges.CellDoubleClick-=gridCharges_CellDoubleClick;
				_isLoading=false;
				return;
			}
			ContextMenuStrip contextMenuDynamicPaymentPlanCharges=new ContextMenuStrip();
			contextMenuDynamicPaymentPlanCharges.Items.Add(new ToolStripMenuItem(Lan.g(this,"Delete"),null,new EventHandler(gridCharges_RightClickDelete)));
			contextMenuDynamicPaymentPlanCharges.Items.Add(new ToolStripMenuItem(Lan.g(this,"Edit"),null,new EventHandler(gridCharges_RightClickEdit)));
			this.gridCharges.ContextMenuStrip=contextMenuDynamicPaymentPlanCharges;
			this.gridCharges.DoAddGridItemsToContextMenuStrip=true;
			_isLoading=false;
		}

		/// <summary>Used to load the local payment plan data. Passing in an optional payPlan will override the use of the class wide pay plan module data. Using the optional for the initial load.</summary>
		private void LoadPayDataFromDB() {
			if(_apiDialog!=null) {
				Reads_LoadNow();
				return;
			}
			_dynamicPaymentPlanData=PayPlanEdit.GetDynamicPaymentPlanModuleData(_dynamicPaymentPlanData.PayPlan);
			NoteOverridesRead(_dynamicPaymentPlanData.ListPayPlanLinks);
			//PAYPLAN-PROJ: the charges to come are read again from the OpenPMS API the next time the grid is filled.
			_payPlanProjection=null;
			_payPlanTermsSaved=null;
			if(!_dynamicPaymentPlanData.PayPlan.IsNew && _dynamicPaymentPlanData.PayPlan.PayPlanNum>0) {
				_payPlanTermsSaved=PayPlanEdit.GetPayPlanTerms(_dynamicPaymentPlanData.PayPlan,_dynamicPaymentPlanData.ListPayPlanLinks);
			}
		}

		///<summary>After something of the plan was saved, or refused, while the window stays. Through the API the save's answer brings it (Reads_Take).</summary>
		private void ShowStored(bool isSilent=false) {
			if(_apiDialog!=null) {
				return;
			}
			LoadPayDataFromDB();
			FillCharges(isSilent:isSilent);
			FillProduction();
		}

		///<summary>PAYPLAN-PROJ (docs/specs/payplan-projection.md): the charges the grid shows. For the saved plan: those in the database and the charges
		///to come as the OpenPMS API projects them (one rule, the API's), or those in the database and a note when the charges to come cannot be read.
		///For terms not saved yet (a new plan, or terms or production changed): the program's preview of those terms, as before.</summary>
		private List<PayPlanCharge> GetScheduleCharges(PayPlanTerms terms) {
			_isScheduleMissing=false;
			if(!IsShowingSavedPlan(terms)) {
				ShowScheduleNote("");
				return PayPlanEdit.GetPayPlanChargesForDynamicPaymentPlanSchedule(_dynamicPaymentPlanData.PayPlan,terms,_dynamicPaymentPlanData.ListPayPlanChargesDb,_dynamicPaymentPlanData.ListPayPlanLinks,_dynamicPaymentPlanData.ListPaySplits,_dynamicPaymentPlanData.Facts);
			}
			if(_payPlanProjection==null) {
				_payPlanProjection=BillingChargesL.ReadPayPlanProjection(_dynamicPaymentPlanData.PayPlan);
			}
			_isScheduleMissing=!_payPlanProjection.IsRead;
			ShowScheduleNote(_payPlanProjection.Note);
			return OpenPmsDentalBusiness.Api.Workflow.PayPlanProjections.Combine(_dynamicPaymentPlanData.ListPayPlanChargesDb,_payPlanProjection.ListCharges);
		}

		///<summary>PAYPLAN-PROJ: whether the window shows the plan as the database holds it (the API projects only that): saved, no production added
		///and not saved, and the terms shown are the saved terms.</summary>
		private bool IsShowingSavedPlan(PayPlanTerms terms) {
			if(_payPlanTermsSaved==null || _dynamicPaymentPlanData.PayPlan.IsNew || _dynamicPaymentPlanData.PayPlan.PayPlanNum<=0) {
				return false;
			}
			if(_dynamicPaymentPlanData.ListPayPlanLinks.Any(x => x.PayPlanLinkNum==0)) {
				return false;
			}
			return OpenPmsDentalBusiness.Api.Workflow.PayPlanProjections.AreTermsSaved(terms,_payPlanTermsSaved);
		}

		///<summary>PAYPLAN-PROJ: the note shown in place of the charges to come ("" hides it).</summary>
		private void ShowScheduleNote(string note) {
			labelScheduleNote.Text=note;
			labelScheduleNote.Visible=note!="";
		}

		private void gridCharges_RightClickDelete(object sender,EventArgs e) {
			int index=gridCharges.GetSelectedIndex();
			if(index==-1) {//Should not happen, menu item is only enabled when exactly 1 row is selected.
				return;
			}
			DynamicPayPlanRowData rowData=(DynamicPayPlanRowData)gridCharges.ListGridRows[index].Tag;
			if(!rowData.IsChargeRow()) {
				return;
			}
			using IDisposable held=_apiDialog?.Saves();
			List<PayPlanCharge> listPayPlanCharges=GetChargesStored(rowData.ListPayPlanChargeNums);
			List<long> listPayPlanChargeNums=listPayPlanCharges.Select(x => x.PayPlanChargeNum).ToList();
			if(listPayPlanChargeNums.All(x => x==0)) {
				MsgBox.Show(Lan.g(this,"The selected charge hasn't been posted yet. Only posted charges can be deleted."));
				return;
			}
			if(IsPaidInFull(listPayPlanChargeNums)) {
				MsgBox.Show(Lan.g(this,PayPlanStandingWords.TextPaidInFull));
				return;
			}
			if(!PayPlanReckoning.IsServed() && GetPaySplitsOn(listPayPlanChargeNums).Count > 0) {
				MsgBox.Show(Lan.g(this,"The selected charge couldn't be deleted. Only a debit charge without a payment can be deleted."));
				return;
			}
			if(listPayPlanCharges.Exists(x=>x.IsDownPayment)){
				MsgBox.Show(Lan.g(this,"The selected charge couldn't be deleted. Down payments cannot be deleted."));
				return;
			}
			List<PayPlanCharge> listPayPlanChargesNotDeleted=null;
			if(!LedgerL.TrySave(this,() => listPayPlanChargesNotDeleted=PayPlanReckoning.IsServed() ? PayPlanSaves.DeleteCharges(listPayPlanCharges,LedgerL.Ask)
				: PayPlanCharges.DeleteDebitsWithoutPayments(listPayPlanCharges,doDelete:true)))
			{
				Reads_AskAnew();//paid or changed since the window read it
				return;
			}
			listPayPlanCharges.FindAll(x => !listPayPlanChargesNotDeleted.Exists(y => y.PayPlanChargeNum==x.PayPlanChargeNum))
				.ForEach(x => PayPlanChargeLog.MakeEntry(x,PayPlanChargeLog.GetDeleted(x)));
			if(listPayPlanChargesNotDeleted.Count>0 && PayPlanReckoning.IsServed()) {
				MsgBox.Show(Lan.g(this,PayPlanStandingWords.TextPaidInFull));
			}
			else if(listPayPlanChargesNotDeleted.Count>0) {//paid since the window read it
				MsgBox.Show(Lan.g(this,"The selected charge couldn't be deleted. Only a debit charge without a payment can be deleted."));
			}
			ShowStored(isSilent:true);
		}

		private void gridCharges_RightClickEdit(object sender, System.EventArgs e) { 
			using IDisposable held=_apiDialog?.Saves();
			int index=gridCharges.GetSelectedIndex();
			if(index==-1) {//Should not happen, menu item is only enabled when exactly 1 row is selected.
				return;
			}
			//If the payment plan is new or if there is any new production added that has not been saved yet.
			if(_dynamicPaymentPlanData.PayPlan.IsNew || _dynamicPaymentPlanData.ListPayPlanLinks.Any(x=>x.PayPlanLinkNum==0)){
				MsgBox.Show(Lan.g(this,"The current payment plan hasn't been saved yet. Save the pay plan to edit charges."));
				return;
			}
			DynamicPayPlanRowData rowData = (DynamicPayPlanRowData)gridCharges.ListGridRows[index].Tag;
			if(rowData.IsDownPayment) {
				MsgBox.Show(Lan.g(this,"Down payment charges cannot be altered. To make changes to the down payment, the current payment plan will need to be deleted and a new payment plan created in its place."));
				return;
			}
			//Only charge rows can be edited
			if(!rowData.IsChargeRow()) {
				return;
			}
			List<PayPlanCharge> listPayPlanCharges=rowData.ListPayPlanCharges;
			if(listPayPlanCharges.Count==0) {
				MsgBox.Show(Lan.g(this,"The selected charge hasn't been posted yet. Only posted charges can be edited."));
				return;
			}
			if(IsPaidInFull(rowData.ListPayPlanChargeNums)) {
				MsgBox.Show(Lan.g(this,PayPlanStandingWords.TextPaidInFull));
				return;
			}
			if(!PayPlanReckoning.IsServed() && GetPaySplitsOn(rowData.ListPayPlanChargeNums).Count!=0) {
				MsgBox.Show(Lan.g(this,"Charges with payments attached cannot be edited."));
				return;
			}
			//If listPayPlanCharges has more than one charge then we have to load this new form for the user to select a single charge to edit.
			//listPayPlanCharges can have multiple charges, but they all have the same charge date. This is how they are grouped. 
			if(listPayPlanCharges.Count>1) {
				using FormPayPlanChargeSelection formPayPlanChargeSelection=new FormPayPlanChargeSelection(listPayPlanCharges,_dynamicPaymentPlanData);
				formPayPlanChargeSelection.ShowDialog();
				if(formPayPlanChargeSelection.DialogResult==DialogResult.Cancel) {
					return;
				}
			}
			else {
				PayPlanCharge payPlanChargeOld=listPayPlanCharges[0].Copy();
				using FormPayPlanChargeEdit formPayPlanChargeEdit=new FormPayPlanChargeEdit(listPayPlanCharges[0],_dynamicPaymentPlanData.PayPlan,_dynamicPaymentPlanData);
				formPayPlanChargeEdit.ShowDialog();
				if(formPayPlanChargeEdit.DialogResult==DialogResult.Cancel) {
					return;
				}
				//FormPayPlanChargeEdit sets PayPlanChargeCur to null when the user clicks the delete button on the form.
				if(LedgerCalls.IsOn()) {
					SaveChargeRouted(listPayPlanCharges[0],payPlanChargeOld,isDeleted:formPayPlanChargeEdit.PayPlanChargeCur==null);//refused: the grid shows what is stored
				}
				else if(formPayPlanChargeEdit.PayPlanChargeCur==null) {
					PayPlanCharges.Delete(listPayPlanCharges[0]);
					PayPlanChargeLog.MakeEntry(payPlanChargeOld,PayPlanChargeLog.GetDeleted(payPlanChargeOld));
				}
				else {
					SaveEditedCharge(listPayPlanCharges[0],payPlanChargeOld,formPayPlanChargeEdit.ListChangeLog);
				}
			}
			ShowStored(isSilent:true);
		}

		///<summary>What Edit Payment Plan Charge left, with its line in the Audit Trail (bug 71).</summary>
		private void SaveEditedCharge(PayPlanCharge payPlanCharge,PayPlanCharge payPlanChargeOld,List<string> listChanges) {
			if(payPlanCharge.PayPlanChargeNum==0) {
				payPlanCharge.PayPlanChargeNum=PayPlanCharges.Insert(payPlanCharge);
				PayPlanChargeLog.MakeEntry(payPlanCharge,PayPlanChargeLog.GetAdded(payPlanCharge));
				return;
			}
			PayPlanCharges.Update(payPlanCharge,payPlanChargeOld);
			if(!listChanges.IsNullOrEmpty()) {
				PayPlanChargeLog.MakeEntry(payPlanChargeOld,PayPlanChargeLog.GetChanged(payPlanChargeOld,listChanges));
			}
		}

		private void FillUiForSavedPayPlan() {
			if(_dynamicPaymentPlanData.PayPlan.IsLocked) {
				butUnlock.Visible=false;
				checkProductionLock.Checked=true;
				//25.1: only users with Pay Plan Unlock (and Pay Plan Edit) can clear the Locked box of a saved plan.
				checkProductionLock.Enabled=PayPlanEdit.CanUnlockPayPlan() && Security.IsAuthorized(EnumPermType.PayPlanEdit,true);
				butChangeGuar.Visible=false;
				LockProduction();
			}
			if(_dynamicPaymentPlanData.ListPayPlanChargesDb.Count > 0) {
				textDateFirstPay.ReadOnly=true;
			}
			butAddCharge.Visible=true;
			textDownPayment.ReadOnly=true;//users can only add or modify downpayment on new plans since they will get immediately inserted.
			groupBoxFrequency.Enabled=false;
			groupTerms.Enabled=false;
			textTotalPrincipal.Text=_sumAttachedProduction.ToString("f");
		}

		private void FillProduction() {
			gridLinkedProduction.BeginUpdate();
			gridLinkedProduction.Columns.Clear();
			int widthClinic=140;
			int widthDesc=(PrefC.HasClinicsEnabled ? 168 : 168 + widthClinic);
			GridColumn col;
			col=new GridColumn(Lan.g(gridLinkedProduction.TranslationName,"Date\r\nShowing"),71,HorizontalAlignment.Center);
			gridLinkedProduction.Columns.Add(col);
			col=new GridColumn(Lan.g(gridLinkedProduction.TranslationName,"Date\r\nProduction"),71,HorizontalAlignment.Center);
			gridLinkedProduction.Columns.Add(col);
			col=new GridColumn(Lan.g(gridLinkedProduction.TranslationName,"Provider"),70);
			gridLinkedProduction.Columns.Add(col);
			if(PrefC.HasClinicsEnabled) {
				col=new GridColumn(Lan.g(gridLinkedProduction.TranslationName,"Clinic"),widthClinic);
				gridLinkedProduction.Columns.Add(col);
			}
			col=new GridColumn(Lan.g(gridLinkedProduction.TranslationName,"Description"),widthDesc);
			gridLinkedProduction.Columns.Add(col);
			col=new GridColumn(Lan.g(gridLinkedProduction.TranslationName,"Amount"),60,HorizontalAlignment.Right);//amount from production value.
			gridLinkedProduction.Columns.Add(col);
			col=new GridColumn(Lan.g(gridLinkedProduction.TranslationName,"Amount")+"\r\n"+Lan.g(gridLinkedProduction.TranslationName,"Override"),60,HorizontalAlignment.Right,true);
			if(checkProductionLock.Checked) {
				col.IsEditable = false;
			}
			gridLinkedProduction.Columns.Add(col);
			gridLinkedProduction.ListGridRows.Clear();
			List<GridRow> listChargeGridRow=PayPlanL.CreateGridRowsForProductionTab(_dynamicPaymentPlanData,showAttachedProductionAndIncome:checkShowAttachedPnI.Checked);
			gridLinkedProduction.ListGridRows.AddRange(listChargeGridRow);
			gridLinkedProduction.EndUpdate();
		}

		///<summary>Fills both charges that have come due (black in color) and expected charges (grey) that have not been added yet as well
		///as payments that have been made for the charges that have come due. Set isSilent to true to prevent the msgbox in ValidateTerms() from showing.
		///Returns true if the method wasn't returned from early due to errors.
		///Returns false if TryGetTermsFromUI fails or terms.AreTermsValid fails.</summary>
		private bool FillCharges(bool isSilent=false,bool isCloseout=false) {
			if(!TryGetTermsFromUI(out PayPlanTerms terms,isSilent,isCloseout:isCloseout)) {
				return false;
			}
			gridCharges.BeginUpdate();
			gridCharges.Columns.Clear();
			GridColumn col;
			//If this column is changed from a date column then the comparer method (ComparePayPlanRows) needs to be updated.
			//If changes are made to the order of the grid, changes need to also be made for butPrint_Click
			col=new GridColumn(Lan.g("PayPlanAmortization","Date"),71,HorizontalAlignment.Center);//0
			gridCharges.Columns.Add(col);
			col=new GridColumn(Lan.g("PayPlanAmortization","Description"),140);//1
			gridCharges.Columns.Add(col);
			col=new GridColumn(Lan.g("PayPlanAmortization","Principal"),75,HorizontalAlignment.Right);//2
			gridCharges.Columns.Add(col);
			col=new GridColumn(Lan.g("PayPlanAmortization","Interest"),67,HorizontalAlignment.Right);//3
			gridCharges.Columns.Add(col);
			col=new GridColumn(Lan.g("PayPlanAmortization","Due"),75,HorizontalAlignment.Right);//4
			gridCharges.Columns.Add(col);
			col=new GridColumn(Lan.g("PayPlanAmortization","Payment"),75,HorizontalAlignment.Right);//5
			gridCharges.Columns.Add(col);
			col=new GridColumn(Lan.g("PayPlanAmortization","Balance"),70,HorizontalAlignment.Right);//6
			gridCharges.Columns.Add(col);
			PayPlanStandingShown payPlanStandingShown=_apiDialog?.Data?.Standing;
			PayPlanL.AddStandingColumns(gridCharges,payPlanStandingShown);//7, 8
			gridCharges.ListGridRows.Clear();
			List<PayPlanCharge> listPayPlanChargesExpected=GetScheduleCharges(terms);//PAYPLAN-PROJ: the charges to come from the OpenPMS API
			_dynamicPaymentPlanData.ListPayPlanChargesExpected=listPayPlanChargesExpected;
			//The above method call will set the terms.AreTermsValid field.
			//CreateRowsForDynamicPayPlanCharges expects the charges to be sorted in ascending ChargeDue order. Not ordering can lead to wrong charge number in the desciption of the rows
			listPayPlanChargesExpected.Sort((x,y) => {
				return x.ChargeDate.CompareTo(y.ChargeDate);
			});
			if(!terms.AreTermsValid) {
				if(!isSilent) {
					MsgBox.Show("This payment plan will never be paid off. The interest is too high or the payment amount is too low.");
				}
				gridCharges.EndUpdate();
				return false;
			}
			DataTable tableBundledPayments=_dynamicPaymentPlanData.Facts?.TablePaySplits??PaySplits.GetForPayPlan(_dynamicPaymentPlanData.PayPlan.PayPlanNum);
			List<GridRow> listRows=PayPlanL.CreateRowsForDynamicPayPlanCharges(listPayPlanChargesExpected, tableBundledPayments,ungrouped:checkUngrouped.Checked,_dynamicPaymentPlanData.Facts);
			PayPlanL.SetStanding(listRows,payPlanStandingShown,isStoredOnly:!IsShowingSavedPlan(terms));
			int totalsRowIndex = -1; //if -1, then don't show a bold line as the first charge showing has not come due yet.
			#region Fill Sum Text
			double balanceAmt=0;
			double principalDue=0;
			_dynamicPaymentPlanData.TotalInterest=0;
			double totalPay=0;
			for(int i=0;i<listRows.Count;i++) {
				bool isFutureCharge=PIn.Date(listRows[i].Cells[0].Text)>DateTime.Today;
				if(!checkExcludePast.Checked || isFutureCharge) {
					//Add the row if we aren't excluding past activity or the activity is in the future.
					gridCharges.ListGridRows.Add(listRows[i]);
				}
				if(listRows[i].Cells[2].Text!="") {//Principal
					principalDue+=PIn.Double(listRows[i].Cells[2].Text);
					balanceAmt+=PIn.Double(listRows[i].Cells[2].Text);
				}
				if(listRows[i].Cells[3].Text!="") {//Interest
					_dynamicPaymentPlanData.TotalInterest+=PIn.Double(listRows[i].Cells[3].Text);
					balanceAmt+=PIn.Double(listRows[i].Cells[3].Text);
				}
				else if(listRows[i].Cells[5].Text!="") {//Payment
					totalPay+=PIn.Double(listRows[i].Cells[5].Text);
					balanceAmt-=PIn.Double(listRows[i].Cells[5].Text);
				}
				if(!checkExcludePast.Checked || isFutureCharge) {
					gridCharges.ListGridRows[gridCharges.ListGridRows.Count-1].Cells[6].Text=balanceAmt.ToStringNetFx("f");
				}
				if(!isFutureCharge) {
					textPrincipalSum.Text=principalDue.ToStringNetFx("f");
					textInterestSum.Text=_dynamicPaymentPlanData.TotalInterest.ToStringNetFx("f");
					textDueSum.Text=(principalDue+_dynamicPaymentPlanData.TotalInterest).ToStringNetFx("f");
					textPaymentSum.Text=totalPay.ToStringNetFx("f");
					textBalanceSum.Text=balanceAmt.ToStringNetFx("f");
					if(gridCharges.ListGridRows.Count>0) {
						totalsRowIndex=gridCharges.ListGridRows.Count-1;
					}
				}
			}
			//Show attached P&I checkbox only when we have one or more charges, otherwise it will do nothing.
			checkShowAttachedPnI.Visible=_dynamicPaymentPlanData.ListPayPlanChargesExpected.Count>0;
			#endregion
			_dynamicPaymentPlanData.TotalInterest=0;
			for(int i=0;i<listPayPlanChargesExpected.Count;i++) {//combine with list expected.
				_dynamicPaymentPlanData.TotalInterest+=listPayPlanChargesExpected[i].Interest;
			}
			textTotalCost.Text=(_sumAttachedProduction+(decimal)_dynamicPaymentPlanData.TotalInterest).ToString("f");
			if(_isScheduleMissing) {
				textTotalCost.Text="";//PAYPLAN-PROJ: the interest to come is not known.
			}
			PayPlanL.SetStandingNote(gridCharges,payPlanStandingShown,totalsRowIndex,PayPlanL.FillMove(butMoveMoney,payPlanStandingShown,_dynamicPaymentPlanData.ListPaySplits));
			gridCharges.EndUpdate();
			if(gridCharges.ListGridRows.Count>0 && totalsRowIndex != -1) {
				gridCharges.ListGridRows[totalsRowIndex].ColorLborder=Color.Black;
				gridCharges.ListGridRows[totalsRowIndex].Cells[5].Bold=YN.Yes;
			}
			textAccumulatedDue.Text=PayPlans.GetAccumDue(_dynamicPaymentPlanData.PayPlan.PayPlanNum,_dynamicPaymentPlanData.ListPayPlanChargesDb).ToStringNetFx("f");
			textPrincPaid.Text=PayPlans.GetPrincPaid(_dynamicPaymentPlanData.AmountPaid,_dynamicPaymentPlanData.PayPlan.PayPlanNum,_dynamicPaymentPlanData.ListPayPlanChargesDb).ToStringNetFx("f");
			if(payPlanStandingShown!=null) {
				textPrincPaid.Text=payPlanStandingShown.GetPrincipalPaid().ToString("f");
			}
			return true;
		}

		///<summary>Helper to get and store the UI elements so we do not need to pass in more than what is necessary. Set from the UI, not DB.</summary>
		private bool TryGetTermsFromUI(out PayPlanTerms payPlanTerms,bool isSilent=false,bool doValidateTerms=true,bool isCloseout=false) {
			payPlanTerms=new PayPlanTerms();
			if(doValidateTerms && !ValidateTerms(isSilent,isCloseout:isCloseout)) {//saveData relies on this, if removed from this method, needs to be addded to SaveData()
				return false;
			}
			payPlanTerms.APR=PIn.Double(textAPR.Text);
			payPlanTerms.DateFirstPayment=PIn.Date(textDateFirstPay.Text);
			payPlanTerms.Frequency=GetChargeFrequency();//verify this is just based on the ui, not the db.
			payPlanTerms.DynamicPayPlanTPOption=GetSelectedTreatmentPlannedOption();
			payPlanTerms.DateInterestStart=PIn.Date(textDateInterestStart.Text);//Will be DateTime.MinDate if field is blank.
			payPlanTerms.PayCount=PIn.Int(textPaymentCount.Text, hasExceptions:false); //The world will not end if PayCount is interpreted as zero.
			payPlanTerms.PeriodPayment=PIn.Decimal(textPeriodPayment.Text);
			payPlanTerms.PrincipalAmount=PIn.Double(textTotalPrincipal.Text);
			payPlanTerms.RoundDec=CultureInfo.CurrentCulture.NumberFormat.NumberDecimalDigits;
			payPlanTerms.DateAgreement=PIn.Date(textDate.Text);
			payPlanTerms.DownPayment=PIn.Double(textDownPayment.Text);
			payPlanTerms.PaySchedule=PayPlanEdit.GetPayScheduleFromFrequency(payPlanTerms.Frequency);
			//now that terms are set, we need to potentially calculate the periodpayment amount since we only store that and not the payCount
			if(payPlanTerms.PayCount!=0) {
				payPlanTerms.PeriodPayment=PayPlanEdit.CalculatePeriodPayment(payPlanTerms.APR,payPlanTerms.Frequency,payPlanTerms.PeriodPayment,payPlanTerms.PayCount,payPlanTerms.RoundDec
				,payPlanTerms.PrincipalAmount,payPlanTerms.DownPayment);
				payPlanTerms.PayCount=0;
			}
			payPlanTerms.Note=textNote.Text;
			return true;
		}

		///<summary>Resets the UI to what was loaded from the database.</summary>
		private void SetTermsFromDb() {
			textDateInterestStart.Text="";
			if(_dynamicPaymentPlanData.PayPlan.IsNew) {
				//If a plan is created "today" with the customer making their first payment on the spot, they will over pay interest.  
				//If there is a larger gap than 1 month before the first payment, interest will be under calculated.
				//Our temporary solution is to prefill the date of first payment box with next months date which is most accurate for calculating interest.
				textDateFirstPay.Text=DateTime.Now.AddMonths(1).ToShortDateString();
			}
			else {
				textDateFirstPay.Text=_dynamicPaymentPlanData.PayPlan.DatePayPlanStart.ToShortDateString();
				if(_dynamicPaymentPlanData.PayPlan.DateInterestStart.Year>=1880) {
					textDateInterestStart.Text=_dynamicPaymentPlanData.PayPlan.DateInterestStart.ToShortDateString();
				}
			}
			switch(_dynamicPaymentPlanData.PayPlan.DynamicPayPlanTPOption) {
				case DynamicPayPlanTPOptions.TreatAsComplete:
					radioTpTreatAsComplete.Checked=true;
					break;
				case DynamicPayPlanTPOptions.AwaitComplete:
				default:
					radioTpAwaitComplete.Checked=true;
					break;
			}
			textInterestDelay.Text="";
			textPeriodPayment.Text=_dynamicPaymentPlanData.PayPlan.PayAmt.ToStringNetFx("f");//we only save the amount, not the # of payments for dynamic payment plans
			textPaymentCount.Text="";
			textDownPayment.Text=_dynamicPaymentPlanData.PayPlan.DownPayment.ToStringNetFx("f");
			textDate.Text=_dynamicPaymentPlanData.PayPlan.PayPlanDate.ToShortDateString();
			textAPR.Text=_dynamicPaymentPlanData.PayPlan.APR.ToStringNetFx();
			ToggleInterestDelayFieldsHelper();
			switch(_dynamicPaymentPlanData.PayPlan.ChargeFrequency) {
				case PayPlanFrequency.Weekly:
					radioWeekly.Checked=true;
					break;
				case PayPlanFrequency.EveryOtherWeek:
					radioEveryOtherWeek.Checked=true;
					break;
				case PayPlanFrequency.OrdinalWeekday:
					radioOrdinalWeekday.Checked=true;
					break;
				case PayPlanFrequency.Monthly:
					radioMonthly.Checked=true;
					break;
				case PayPlanFrequency.Quarterly:
					radioQuarterly.Checked=true;
					break;
				default://default to monthly for new plans (should be 0 and do this regardless)
					radioMonthly.Checked=true;
					break;
			}
		}

		private void ToggleInterestDelayFieldsHelper() {
			bool areVisible=true;
			if(CompareDouble.IsZero(PIn.Double(textAPR.Text))) {
				textDateInterestStart.Text="";
				textInterestDelay.Text="";
				areVisible=false;
			}
			textDateInterestStart.Visible=areVisible;
			textInterestDelay.Visible=areVisible;
			labelInterestDelay1.Visible=areVisible;
			labelInterestDelay2.Visible=areVisible;
			labelDateInterestStart.Visible=areVisible;
		}

		///<summary>If opening a saved payment plan, the terms groupbox will be disabled to prevent accidental changes. This button just makes the user go through an additional step before editing terms. It gently reminds them that they probably shouldn't touch the terms. It has nothing to do with the nearby Locked checkbox (payplan.IsLocked).</summary>
		private void ButUnlock_Click(object sender,EventArgs e) {
			UnlockTerms();
		}

		private void ButSaveTerms_Click(object sender,EventArgs e) {
			LockTerms(true,FillCharges());
		}

		///<summary>Sets UI elements back to what they were before unlocking (change back to what the window loaded with originally)</summary>
		private void ButCancelTerms_Click(object sender,EventArgs e) {
			SetTermsFromDb();
			LockTerms(false,FillCharges());//re-lock. Nothing is getting saved though since nothing changed. 
		}

		private void butTemplates_Click(object sender,EventArgs e) {
			if(!textDateFirstPay.IsValid()) {//else the interest start date of the template is counted from no date
				MsgBox.Show(this,"Please enter a valid date for 'Date of First Payment'.");
				textDateFirstPay.Focus();
				return;
			}
			using FormPayPlanTemplates formPayPlanTemplates=new FormPayPlanTemplates();
			formPayPlanTemplates.IsSelectionMode=true;
			formPayPlanTemplates.ShowDialog();
			if(formPayPlanTemplates.DialogResult==DialogResult.Cancel || formPayPlanTemplates.PayPlanTemplateCur==null) {
				return;
			}
			//Apply template to plan terms
			PayPlanTemplate payPlanTemplate=formPayPlanTemplates.PayPlanTemplateCur;
			if(payPlanTemplate.APR>0 && textDateFirstPay.Text=="") {
				MsgBox.Show(this,"Please enter a valid date for 'Date of First Payment'.");
				textDateFirstPay.Focus();
				return;
			}
			if(PIn.Double(textDownPayment.Text)!=payPlanTemplate.DownPayment && textDownPayment.ReadOnly) { 
				if(!MsgBox.Show(MsgBoxButtons.YesNo,"You cannot change the downpayment. Would you like to apply everything else from the template?")) {
					return;
				}
			}
			else {
				textDownPayment.Text=payPlanTemplate.DownPayment.ToStringNetFx();
			}
			textAPR.Text=payPlanTemplate.APR.ToStringNetFx();
			if(payPlanTemplate.APR>0) {
				textDateInterestStart.Text=PayPlanEdit.CalcNextPeriodDate(PIn.Date(textDateFirstPay.Text),
					payPlanTemplate.InterestDelay,GetChargeFrequency()).ToShortDateString();
			}
			if(payPlanTemplate.NumberOfPayments>0) {
				textPaymentCount.Text=payPlanTemplate.NumberOfPayments.ToString();
				textPeriodPayment.Text="";
			}
			else {
				textPeriodPayment.Text=payPlanTemplate.PayAmt.ToStringNetFx();
			}
			switch(payPlanTemplate.ChargeFrequency) {
				case PayPlanFrequency.Weekly:
					radioWeekly.Checked=true;
					break;
				case PayPlanFrequency.EveryOtherWeek:
					radioEveryOtherWeek.Checked=true;
					break;
				case PayPlanFrequency.OrdinalWeekday:
					radioOrdinalWeekday.Checked=true;
					break;
				case PayPlanFrequency.Monthly:
					radioMonthly.Checked=true;
					break;
				case PayPlanFrequency.Quarterly:
					radioQuarterly.Checked=true;
					break;
				default://default to monthly for new plans (should be 0 and do this regardless)
					radioMonthly.Checked=true;
					break;
			}
			switch(payPlanTemplate.DynamicPayPlanTPOption) {
				case DynamicPayPlanTPOptions.TreatAsComplete:
					radioTpTreatAsComplete.Checked=true;
					break;
				case DynamicPayPlanTPOptions.AwaitComplete:
				default:
					radioTpAwaitComplete.Checked=true;
					break;
			}
			//24.4: the plan takes the template's sheet (Default when the template has none or its sheet was deleted).
			PayPlanTemplates.ApplySheetDefToPayPlan(payPlanTemplate,_dynamicPaymentPlanData.PayPlan);
			SetSelectedSheetDefNum(_dynamicPaymentPlanData.PayPlan.SheetDefNum);
			if(PrefC.GetBool(PrefName.PayPlansUseSheets)) {
				SetPrintButtonsForSheet();
			}
		}

		///<summary>This is the gentle "lock", not the permanent one.</summary>
		private void LockTerms(bool doSaveData,bool isUiValid=true) {
			if(doSaveData) {
				if(SaveData(isUiValid:isUiValid)) {
					Reads_ShowSaved();
					groupTerms.Enabled=false;
					groupBoxFrequency.Enabled=false;
					FillCharges(isSilent:true);//PAYPLAN-PROJ: the saved terms' schedule, from the OpenPMS API.
				}
				else {
					//failed saving. Return user to form.
					return;
				}
				signatureBoxWrapper.FillSignature(_dynamicPaymentPlanData.PayPlan.SigIsTopaz,GetSignatureKey(),_dynamicPaymentPlanData.PayPlan.Signature);
			}
			groupTerms.Enabled=false;
			groupBoxFrequency.Enabled=false;
			if(!_dynamicPaymentPlanData.PayPlan.IsLocked || _dynamicPaymentPlanData.PayPlan.IsNew) {
				butUnlock.Visible=true;
			}
		}

		///<summary></summary>
		private void UnlockTerms() {
			groupTerms.Enabled=true;
			groupBoxFrequency.Enabled=true;
			butUnlock.Visible=false;
		}

		///<summary>different then locking the terms. This checkbox should lock the entire payment plan down. No changing terms, no adding production.</summary>
		private void LockProduction() {
			LockTerms(false);
			butAddProd.Enabled=false;
			butDeleteProduction.Enabled=false;
		}

		///<summary>allowed for user to change their mind on new payment plans. They will be stopped during validation if they have APR (required to be locked)</summary>
		private void UnlockProduction() {
			butAddProd.Enabled=true;
			butDeleteProduction.Enabled=true;
			UnlockTerms();
		}

		///<summary>25.1: true when this saved plan is locked in the database and the user has cleared the Locked box. Saving then unlocks it.</summary>
		private bool IsUnlocking() {
			return !_dynamicPaymentPlanData.PayPlan.IsNew && _dynamicPaymentPlanData.PayPlan.IsLocked && !checkProductionLock.Checked;
		}

		///<summary>25.1: reverses what FillUiForSavedPayPlan and LockProduction turned off for a locked plan: the Unlock button for the terms, Change
		///Guarantor and production editing. Nothing is saved until Save.</summary>
		private void UnlockSavedPayPlan() {
			butAddProd.Enabled=true;
			butDeleteProduction.Enabled=true;
			butUnlock.Visible=true;
			butChangeGuar.Visible=true;
		}

		private void CheckProductionLock_CheckedChanged(object sender,EventArgs e) {
			if(!checkProductionLock.Checked && _dynamicPaymentPlanData.PayPlan.IsNew) {
				UnlockProduction();
			}
			else if(IsUnlocking()) {
				if(!_isLoading && !Security.IsAuthorized(EnumPermType.PayPlanUnlock)) {
					bool isLoadingOld=_isLoading;
					_isLoading=true;//Re-check the box without creating a schedule.
					checkProductionLock.Checked=true;
					_isLoading=isLoadingOld;
					return;
				}
				UnlockSavedPayPlan();
			}
			else if(checkProductionLock.Checked) {
				if(!_dynamicPaymentPlanData.PayPlan.IsNew && _dynamicPaymentPlanData.PayPlan.IsLocked) {
					//25.1: locked again before saving the unlock. Back to how FillUiForSavedPayPlan shows a locked plan.
					butUnlock.Visible=false;
					butChangeGuar.Visible=false;
				}
				LockProduction();
				if(!_isLoading) {
					if(CreateSchedule()) {//create schedule button will get disabled once this box is checked so we need to do this for the user 
						butAddProd.Enabled=false;
						butDeleteProduction.Enabled=false;
					}
					else {
						//terms were not correctly validated, schedule was not able to be set so uncheck the box for the user to make edits.
						checkProductionLock.Checked=false;
						return;
					}
				}
			}
			FillProduction();
		}

		private void butAddProd_Click(object sender,EventArgs e) {
			using FormProdSelect formProdSelect=new FormProdSelect(_dynamicPaymentPlanData);
			if(formProdSelect.ShowDialog()!=DialogResult.OK) {
				return;
			}
			if(formProdSelect.ListAccountEntriesSelected.IsNullOrEmpty()) {
				return;
			}
			AddProcedures(formProdSelect.ListAccountEntriesSelected);
		}

		///<summary>Creates pay plan links and pay plan production entries for the list of account entries passed in and updates textTotalPrinciapal in the UI. Calls FillProduction().</summary>
		private void AddProcedures(List<AccountEntry> listAccountEntries) {
			_dynamicPaymentPlanData=PayPlanEdit.AddProductionToDynamicPaymentPlan(listAccountEntries,_dynamicPaymentPlanData);
			textTotalPrincipal.Text=_sumAttachedProduction.ToString("f");
			FillProduction();
		}

		private void ButDeleteProduction_Click(object sender,EventArgs e) {
			if(gridLinkedProduction.SelectedIndices.Count() <= 0) {
				MsgBox.Show(this,"Please select an item from the grid to remove.");
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"The selected item will be permanently deleted from the Payment Plan.\r\n"
				+"This cannot be undone. Continue?"))
			{
				return;
			}
			using IDisposable held=_apiDialog?.Saves();
			List<PayPlanProductionEntry> listPayPlanProductionEntriesSelected=gridLinkedProduction.SelectedTags<PayPlanProductionEntry>();
			if(!LedgerL.TrySave(this,() => _dynamicPaymentPlanData=PayPlanEdit.RemoveProductionFromDynamicPaymentPlan(listPayPlanProductionEntriesSelected,_dynamicPaymentPlanData))) {
				return;
			}
			if(_dynamicPaymentPlanData.ListPayPlanProductionEntries.Exists(x=>listPayPlanProductionEntriesSelected.Any(y=>x.PriKey==y.PriKey && x.LinkType==y.LinkType))) {
				MsgBox.Show(this,"Some production was not able to be removed due to having patient payments attached. Remove those first.");
			}
			textTotalPrincipal.Text=_sumAttachedProduction.ToString("f");
			FillProduction();
			FillCharges(isSilent:true);
		}

		private DynamicPayPlanTPOptions GetSelectedTreatmentPlannedOption() {
			if(radioTpAwaitComplete.Checked) {
				return DynamicPayPlanTPOptions.AwaitComplete;
			}
			if(radioTpTreatAsComplete.Checked) {
				return DynamicPayPlanTPOptions.TreatAsComplete;
			}
			return DynamicPayPlanTPOptions.None;//Should never be hit
		}

		private void butGoToPat_Click(object sender,System.EventArgs e) {
			GoToHelper(false);
		}

		private void butGoTo_Click(object sender,System.EventArgs e) {
			GoToHelper(true);
		}

		private void GoToHelper(bool isGuarantor) {
			if(!SaveData()) {
				return;
			}
			PatNumGoto=isGuarantor?_dynamicPaymentPlanData.PayPlan.Guarantor:_dynamicPaymentPlanData.PayPlan.PatNum;
			DialogResult=DialogResult.OK;
		}

		private void butChangeGuar_Click(object sender,System.EventArgs e) {
			if((_apiDialog==null ? PayPlans.GetAmtPaid(_dynamicPaymentPlanData.PayPlan) : _dynamicPaymentPlanData.AmountPaid)!=0) {
				MsgBox.Show(this,"Not allowed to change the guarantor because payments are attached.");
				return;
			}
			if(_dynamicPaymentPlanData.ListPayPlanChargesDb.Count>0) {
				MsgBox.Show(this,"Not allowed to change the guarantor when charges have been created.");
				return;
			}
			FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
			frmPatientSelect.ShowDialog();
			if(frmPatientSelect.IsDialogCancel) {
				return;
			}
			_dynamicPaymentPlanData.PayPlan.Guarantor=frmPatientSelect.PatNumSelected;
			textGuarantor.Text=GetPatientLim(_dynamicPaymentPlanData.PayPlan.Guarantor)?.GetNameLF()??"";
			FillCharges(isSilent:true);//Don't warn the user if the UI is in an invalid state. Odds are this is the first item they are changing.
		}
		
		private void textAmount_Validating(object sender,CancelEventArgs e) {
			if(textCompletedAmt.Text=="") {
				return;
			}
			if(PIn.Double(textCompletedAmt.Text)==PIn.Double(textTotalPrincipal.Text)) {
				return;
			}
		}

		private void TextInterestDelay_KeyPress(object sender,KeyPressEventArgs e) {
			textDateInterestStart.Text="";
			TextBox_KeyPress(sender,e);
		}

		private void TextDateInterestStart_KeyPress(object sender,KeyPressEventArgs e) {
			textInterestDelay.Text="";
			TextBox_KeyPress(sender,e);
		}

		private void TextAPR_TextChanged(object sender,EventArgs e) {
			ToggleInterestDelayFieldsHelper();
		}

		private void textPaymentCount_KeyPress(object sender,System.Windows.Forms.KeyPressEventArgs e) {
			textPeriodPayment.Text="";
			TextBox_KeyPress(sender,e);
		}

		private void textPeriodPayment_KeyPress(object sender,System.Windows.Forms.KeyPressEventArgs e) {
			textPaymentCount.Text="";
			TextBox_KeyPress(sender,e);
		}

		/// <summary>Event handler that fires when the user presses a key in a TextBox in the Terms GroupBox.</summary>
		private void TextBox_KeyPress(object sender,KeyPressEventArgs e){
			_createdSchedule=false;
		}

		///<summary>Event handler that fires when any of the radio buttons in the Frequency or Treatment Planned group boxes is clicked.</summary>
		private void Radio_Click(object sender,EventArgs e) {
			_createdSchedule=false;
		}


		private void butCreateSched_Click(object sender,System.EventArgs e) {
			CreateSchedule();
			tabControl1.SelectedIndex=0;//flip back to charges tab
		}

		///<summary>Goes through the logic to create a new schedule. Returns true if a terms were successfully validated and correct.</summary>
		private bool CreateSchedule() {
			if(ValidateTerms(doCheckAPR:false)) {//Don't need to validate APR and full lock because we will auto-lock when APR is set (only for creating schedule).
				if(textAPR.IsValid() && !CompareDouble.IsZero(PIn.Double(textAPR.Text)) && checkProductionLock.Checked==false
				&& PrefC.GetBool(PrefName.PayPlanRequireLockForAPR)) {
					checkProductionLock.Checked=true;
					return true;
				}
				CalculateDateInterestStartFromInterestDelay();
				FillCharges();
				if(!String.IsNullOrEmpty(textNote.Text)) {
					textNote.Text+="\r\n";
				}
				textNote.Text+=DateTime.Today.ToShortDateString()
					+" - "+Lan.g(this,"Date of Agreement")+": "+textDate.Text
					+", "+Lan.g(this,"Total Amount")+": "+textTotalPrincipal.Text
					+", "+Lan.g(this,"APR")+": "+textAPR.Text
					+", "+Lan.g(this,"Total Cost of Loan")+": "+textTotalCost.Text;
				textCompletedAmt.Text=PayPlanProductionEntry.GetDynamicPayPlanCompletedAmount(_dynamicPaymentPlanData.PayPlan,_dynamicPaymentPlanData.ListPayPlanProductionEntries).ToStringNetFx("f");
				signatureBoxWrapper.FillSignature(_dynamicPaymentPlanData.PayPlan.SigIsTopaz,GetSignatureKey(),_dynamicPaymentPlanData.PayPlan.Signature);
				_createdSchedule=true;
				return true;
			}
			return false;
		}

		private bool ValidateTerms(bool isSilent=false,bool doCheckAPR=true,bool isCloseout=false) {
			if(_isLoading) {
				return true;
			}
			StringBuilder stringBuilderErrors=new StringBuilder();
			//Validate UI fields.
			stringBuilderErrors.Append(ValidateUI());
			//Create a temporary PayPlanTerms object for validation. Do validate must be false to prevent recursion.
			if(TryGetTermsFromUI(out PayPlanTerms payPlanTerms,doValidateTerms: false)) {
				//Validate the resultant PayPlanTerms object.
				stringBuilderErrors.AppendLine(PayPlanEdit.ValidateDynamicPaymentPlanTerms(payPlanTerms,_dynamicPaymentPlanData.PayPlan.IsNew,checkProductionLock.Checked,doCheckAPR,gridLinkedProduction.ListGridRows.Count));
			}
			//Check for any errors.
			if(!String.IsNullOrWhiteSpace(stringBuilderErrors.ToString())) {
				if(!isSilent){
					MessageBox.Show(stringBuilderErrors.ToString());
				}
				return false;
			}
			return true;
		}

		private string ValidateUI() {
			//Validate UI fields.
			StringBuilder stringBuilderErrors=new StringBuilder();
			if(!textDate.IsValid()
				|| !textDateFirstPay.IsValid()
				|| !textDownPayment.IsValid()
				|| !textAPR.IsValid()
				|| !textInterestDelay.IsValid()
				|| !textDateInterestStart.IsValid()
				|| !textPaymentCount.IsValid()
				|| !textCompletedAmt.IsValid()) 
			{
				stringBuilderErrors.AppendLine(Lan.g(this,"Please fix data entry errors."));
			}
			//If the prior case is true, this should not be added a second time.
			else if(!textPeriodPayment.IsValid() && gridLinkedProduction.ListGridRows.Count!=0) {
				stringBuilderErrors.AppendLine(Lan.g(this,"Please fix data entry errors."));
			}
			return stringBuilderErrors.ToString();
		}

		///<summary>Calculates the interest start date and assigns it to the UI field, then returns the interest start date.</summary>
		private void CalculateDateInterestStartFromInterestDelay() {
			if(PIn.Int(textInterestDelay.Text,false)!=0) {
				textDateInterestStart.Text=PayPlanEdit.CalcNextPeriodDate(PIn.Date(textDateFirstPay.Text),PIn.Int(textInterestDelay.Text,false),
					GetChargeFrequency()).ToShortDateString();
				textInterestDelay.Text="";
			}
		}

		private void gridCharges_CellDoubleClick(object sender,OpenPmsDental.UI.ODGridClickEventArgs e) {
			using IDisposable held=_apiDialog?.Saves();
			if(gridCharges.ListGridRows[e.Row].Tag==null) {//Prevent double clicking on the "Current Totals" row
				return;
			}
			//If the payment plan is new or if there is any new production added that has not been saved yet.
			if(_dynamicPaymentPlanData.PayPlan.IsNew || _dynamicPaymentPlanData.ListPayPlanLinks.Any(x=>x.PayPlanLinkNum==0)){
				MsgBox.Show(Lan.g(this,"The current payment plan hasn't been saved yet. Save the pay plan to edit charges."));
				return;
			}
			DynamicPayPlanRowData rowData=(DynamicPayPlanRowData)gridCharges.ListGridRows[e.Row].Tag;
			if(rowData.IsDownPayment) {
				MsgBox.Show(Lan.g(this,"Down payment charges cannot be altered. To make changes to the down payment, the current payment plan will need to be deleted and a new payment plan created in its place."));
				return;
			}
			if(rowData.IsChargeRow()) {
				List<PayPlanCharge> listPayPlanCharges=rowData.ListPayPlanCharges;
				if(listPayPlanCharges.Count==0) {
					MsgBox.Show(Lan.g(this,"The selected charge hasn't been posted yet. Only posted charges can be edited."));
					return;
				}
				if(IsPaidInFull(rowData.ListPayPlanChargeNums)) {
					MsgBox.Show(Lan.g(this,PayPlanStandingWords.TextPaidInFull));
					return;
				}
				if(!PayPlanReckoning.IsServed() && GetPaySplitsOn(rowData.ListPayPlanChargeNums).Count!=0) {
					MsgBox.Show(Lan.g(this,"Charges with payments attached cannot be edited."));
					return;
				}
				//If listPayPlanCharges has more than one charge then we have to load this new form for the user to select a single charge to edit.
				//listPayPlanCharges can have multiple charges, but they all have the same charge date. This is how they are grouped.
				if(listPayPlanCharges.Count>1) {
					using FormPayPlanChargeSelection formPayPlanChargeSelection=new FormPayPlanChargeSelection(listPayPlanCharges,_dynamicPaymentPlanData);
					formPayPlanChargeSelection.ShowDialog();
					if(formPayPlanChargeSelection.DialogResult==DialogResult.Cancel) {
						return;
					}
				}
				else {
					PayPlanCharge payPlanChargeOld=listPayPlanCharges[0].Copy();
					using FormPayPlanChargeEdit formPayPlanChargeEdit=new FormPayPlanChargeEdit(listPayPlanCharges[0],_dynamicPaymentPlanData.PayPlan,_dynamicPaymentPlanData);
					formPayPlanChargeEdit.ShowDialog();
					if(formPayPlanChargeEdit.DialogResult==DialogResult.Cancel) {
						return;
					}
					//FormPayPlanChargeEdit sets PayPlanChargeCur to null when the user clicks the delete button on the form.
					if(LedgerCalls.IsOn()) {
						SaveChargeRouted(listPayPlanCharges[0],payPlanChargeOld,isDeleted:formPayPlanChargeEdit.PayPlanChargeCur==null);//refused: the grid shows what is stored
					}
					else if(formPayPlanChargeEdit.PayPlanChargeCur==null) {
						PayPlanCharges.Delete(listPayPlanCharges[0]);
						PayPlanChargeLog.MakeEntry(payPlanChargeOld,PayPlanChargeLog.GetDeleted(payPlanChargeOld));
					}
					else {
						SaveEditedCharge(listPayPlanCharges[0],payPlanChargeOld,formPayPlanChargeEdit.ListChangeLog);
					}
				}
			}
			else if(rowData.IsPaymentRow()) {
				Payment payment = Payments.GetPayment(rowData.PayNum);
				if(payment==null) {
					MessageBox.Show(Lans.g(this,"No payment exists.  Please run database maintenance method")+" "+nameof(DatabaseMaintenances.PaySplitWithInvalidPayNum));
					return;
				}
				using FormPayment formPayment=new FormPayment(GetPatientWhole(),GetFamilyWhole(),payment,false);//FormPayment may insert and/or update the paysplits. 
				formPayment.IsNew=false;
				formPayment.ShowDialog();
				if(formPayment.DialogResult==DialogResult.Cancel) {
					return;
				}
				if(formPayment.DialogResult==DialogResult.OK && _apiDialog==null) {//Get changes to the payment from DB
					_dynamicPaymentPlanData.ListPayPlanChargesDb=PayPlanCharges.GetForPayPlan(_dynamicPaymentPlanData.PayPlan.PayPlanNum).OrderBy(x => x.ChargeDate).ToList();
				}
			}
			else if(gridCharges.ListGridRows[e.Row].Tag.GetType()==typeof(DataRow)) {//Claim payment or bundle.
				DataRow rowBundledClaimProc=(DataRow)gridCharges.ListGridRows[e.Row].Tag;
				if(!Security.IsAuthorized(EnumPermType.ClaimView)) {
					return;
				}
				using FormClaimEdit formClaimEdit=ClaimEditL.TryMake(this,PIn.Long(rowBundledClaimProc["ClaimNum"].ToString()));
				if(formClaimEdit!=null) {
					//FormClaimEdit inserts and/or updates the claim and/or claimprocs, which could potentially change the bundle.
					formClaimEdit.IsNew=false;
					formClaimEdit.ShowDialog();
					//Cancel from FormClaimEdit does not cancel payment edits, fill grid every time
				}
			}
			ShowStored(isSilent:true);
		}

		///<summary>While an override is typed: a newer answer would draw the grid anew, and what is typed would be gone.</summary>
		private IDisposable _heldForCell;

		private void gridLinkedProduction_CellEnter(object sender,ODGridClickEventArgs e) {
			_heldForCell??=_apiDialog?.Holds();
		}

		///<summary>What was typed in the cell was no number, and the message that says so is about to come.</summary>
		private bool _isOverrideRefused;

		private void gridLinkedProduction_CellLeave(object sender,ODGridClickEventArgs e) {
			using IDisposable held=_heldForCell;//the answer that waited is taken after what was typed
			_heldForCell=null;
			//This happens when the event handler gets raised AFTER the grid gets refreshed by unchecking 'Show Attached P&I' while one of those attached rows is selected.
			if(e.Row>=gridLinkedProduction.ListGridRows.Count) {
				gridLinkedProduction.SetSelected(gridLinkedProduction.SelectedIndices,setValue:false);
				return;
			}
			if(checkProductionLock.Checked || !(gridLinkedProduction.ListGridRows[e.Row].Tag is PayPlanProductionEntry)) {
				FillProduction();//Show the user that their changes were not saved.
				return;
			}
			if(gridLinkedProduction.ListGridRows[e.Row].Tag==null) {
				return;
			}
			PayPlanProductionEntry payPlanProductionEntry=(PayPlanProductionEntry)gridLinkedProduction.ListGridRows[e.Row].Tag;
			string textOverride=gridLinkedProduction.ListGridRows[e.Row].Cells[e.Col].Text;
			if(textOverride.Trim()!="" && !decimal.TryParse(textOverride,out decimal _)) {//it would count as 0, which takes the override away
				FillProduction();//the stored one again
				_isOverrideRefused=true;
				BeginInvoke(() => {//after the cell has let go of the keyboard
					_isOverrideRefused=false;
					MsgBox.Show(this,"The amount override is not a number, so it was not changed.");
				});
				return;
			}
			decimal overrideVal=PIn.Decimal(textOverride);//if zero, attempting to remove override if set.
			SetOverride(payPlanProductionEntry,overrideVal);
		}

		private void SetOverride(PayPlanProductionEntry payPlanProductionEntry,decimal overrideVal) {
			payPlanProductionEntry.AmountOverride=overrideVal;
			payPlanProductionEntry.LinkedCredit.AmountOverride=(double)payPlanProductionEntry.AmountOverride;
			textTotalPrincipal.Text=_sumAttachedProduction.ToString("f");
			FillProduction();
			FillCharges(isSilent:true);
		}

		///<summary>When the button to issue new charges is pressed.</summary>
		private void butAddCharge_Click(object sender,EventArgs e) {
			using IDisposable held=_apiDialog?.Saves();
			if(_isScheduleMissing) {//PAYPLAN-PROJ
				MsgBox.Show(Lan.g(this,"The next charge cannot be read from the OpenPMS API right now. Reopen the plan when it is back."));
				return;
			}
			//Get the next pay plan charge to be due.
			PayPlanCharge payPlanChargeNext=_dynamicPaymentPlanData.ListPayPlanChargesExpected
				.OrderBy(x=>x.ChargeDate)
				.FirstOrDefault(x=>x.PayPlanChargeNum==0);
			//if there are no more charges to issue, return.
			if(payPlanChargeNext==null){
				MsgBox.Show(Lan.g(this,"No more charges can be created."));
				return;
			}
			if(LedgerCalls.IsOn() && !IsNextChargeConfirmed(payPlanChargeNext)) {
				return;
			}
			PayPlanCharge payPlanChargeProjected=payPlanChargeNext.Copy();
			//Open the charge to be edited.
			using FormPayPlanChargeEdit formPayPlanChargeEdit=new FormPayPlanChargeEdit(payPlanChargeNext,_dynamicPaymentPlanData.PayPlan,_dynamicPaymentPlanData);
			formPayPlanChargeEdit.ShowDialog();
			//If the user canceled editing / creating the charge, return.
			if(formPayPlanChargeEdit.DialogResult==DialogResult.Cancel) {
				return;
			}
			if(LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER: refused, the grid shows what is stored
				if(!LedgerL.TrySave(this,() => PayPlanSaves.IssueNext(_dynamicPaymentPlanData.PayPlan,payPlanChargeNext,payPlanChargeProjected,_dynamicPaymentPlanData.ListPayPlanChargesDb,
					_dynamicPaymentPlanData.Facts?.ETag??"")))
				{
					Reads_AskAnew();
				}
				ShowStored();
				return;
			}
			//Insert the charge.
			payPlanChargeNext.PayPlanChargeNum=PayPlanCharges.Insert(payPlanChargeNext);
			PayPlanChargeLog.MakeEntry(payPlanChargeNext,PayPlanChargeLog.GetAdded(payPlanChargeNext));
			//Refresh the charges grid
			ShowStored();
		}

		///<summary>When the last Add Charge got no answer, the next charge may be another one: says what is there now, and asks before one is offered.</summary>
		private bool IsNextChargeConfirmed(PayPlanCharge payPlanChargeNext) {
			PayPlanChargeUnanswered payPlanChargeUnanswered=null;
			if(!LedgerL.TrySave(this,() => payPlanChargeUnanswered=PayPlanSaves.FindUnanswered(_dynamicPaymentPlanData.PayPlan.PayPlanNum))) {
				return false;
			}
			if(payPlanChargeUnanswered==null) {
				return true;
			}
			if(!payPlanChargeUnanswered.IsThere) {
				if(MessageBox.Show(this,payPlanChargeUnanswered.GetText(null),"",MessageBoxButtons.YesNo)!=DialogResult.Yes) {
					return false;
				}
				payPlanChargeUnanswered.Keep(payPlanChargeNext);
				return true;
			}
			if(!_dynamicPaymentPlanData.ListPayPlanChargesDb.Any(x => x.PayPlanChargeNum==payPlanChargeUnanswered.PayPlanChargeNum)) {//not read since
				MessageBox.Show(this,payPlanChargeUnanswered.GetText(null));
				Reads_AskAnew();
				ShowStored();
				return false;
			}
			return MessageBox.Show(this,payPlanChargeUnanswered.GetText(payPlanChargeNext.ChargeDate),"",MessageBoxButtons.YesNo)==DialogResult.Yes;
		}

		private void butSignPrint_Click(object sender,EventArgs e) {
			if(!SaveData()) {
				return;
			}
			Reads_ShowSaved();
			if(!_dynamicPaymentPlanData.PayPlan.IsLocked) {//if not permanently locked
				butUnlock.Visible=true;
			}
			FillCharges(isSilent:true);//PAYPLAN-PROJ: the saved plan's schedule, from the OpenPMS API.
			if(_isScheduleMissing) {
				MsgBox.Show(Lan.g(this,"The plan cannot be printed until its charges to come can be read from the OpenPMS API."));
				return;
			}
			Sheet sheet=null;
			sheet=PayPlanToSheet(_dynamicPaymentPlanData.PayPlan);
			if(sheet==null) {
				return;
			}
			string keyData="";
			if(!LedgerL.TrySave(this,() => keyData=LedgerCalls.IsOn() ? PayPlanSaves.ReadKeyData(_dynamicPaymentPlanData.PayPlan.PayPlanNum) : PayPlans.GetKeyDataForSignature(_dynamicPaymentPlanData.PayPlan))) {
				return;
			}
			SheetParameter.SetParameter(sheet,"keyData",keyData);
			SheetUtil.CalculateHeights(sheet);
			using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit();
			formSheetFillEdit.SheetCur=sheet;
			formSheetFillEdit.ShowDialog();
			//Even though they hit cancel on the "sign" portion, the save was already done.
			//In that case, we do need to clear the signature.
			//save signature
			if(_dynamicPaymentPlanData.PayPlan.Signature=="") {//clear signature and hide sigbox if blank sig was saved
				signatureBoxWrapper.ClearSignature();
				butSignPrint.Text="Sign && Print";
				signatureBoxWrapper.Visible=false;
				groupBoxSignature.Visible=false;
			}
			else {
				signatureBoxWrapper.Visible=true;//show after PP has been signed for the first time
				groupBoxSignature.Visible=true;
				butSignPrint.Text="View && Print";
				signatureBoxWrapper.FillSignature(_dynamicPaymentPlanData.PayPlan.SigIsTopaz,keyData,_dynamicPaymentPlanData.PayPlan.Signature); //fill signature on form
			}
		}

		private void ButPrintProduction_Click(object sender,EventArgs e) {
			_pagesPrinted=0;
			_isHeadingPrinted=false;
			PrinterL.TryPrintOrDebugRpPreview(pd_PrintPage,PrintedItem.OfPatient(PrintedKind.PayPlanProduction,_dynamicPaymentPlanData.PayPlan.PatNum),PrintoutOrientation.Landscape);
		}

		private void pd_PrintPage(object sender,PrintPageEventArgs e) {
			Rectangle bounds=e.MarginBounds;
			//new Rectangle(50,40,800,1035);//Some printers can handle up to 1042
			Graphics g=e.Graphics;
			string text;
			using Font fontHeading=new Font("Arial",13,FontStyle.Bold);
			using Font fontSubHeading=new Font("Arial",10,FontStyle.Bold);
			int yPos=bounds.Top;
			int center=bounds.X+bounds.Width/2;
			int headingPrintH=0;
			#region printHeading
			if(!_isHeadingPrinted) {
				text=Lan.g(this,"Payment Plan Credits");
				g.DrawString(text,fontHeading,Brushes.Black,center-g.MeasureString(text,fontHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,fontHeading).Height;
				text=DateTime.Today.ToShortDateString();
				g.DrawString(text,fontSubHeading,Brushes.Black,center-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,fontHeading).Height;
				text=Patients.GetNameFLnoPref(_dynamicPaymentPlanData.Patient.LName,_dynamicPaymentPlanData.Patient.FName,"");
				g.DrawString(text,fontSubHeading,Brushes.Black,center-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				yPos+=20;
				_isHeadingPrinted=true;
				headingPrintH=yPos;
			}
			#endregion
			yPos=gridLinkedProduction.PrintPage(g,_pagesPrinted,bounds,headingPrintH);
			_pagesPrinted++;
			if(yPos==-1) {
				e.HasMorePages=true;
			}
			else {
				e.HasMorePages=false;
				text=Lan.g(this,"Total")+": "+_sumAttachedProduction.ToString("c");
				g.DrawString(text,fontSubHeading,Brushes.Black,center+gridLinkedProduction.Width/2-g.MeasureString(text,fontSubHeading).Width-10,yPos);
			}
		}

		private void butPrint_Click(object sender,System.EventArgs e) {
			if(!ValidateTerms() || !TryGetTermsFromUI(out PayPlanTerms terms)) {
				return;
			} 
			if(_isScheduleMissing) {//PAYPLAN-PROJ: a printed plan without its charges to come would understate the loan's cost.
				MsgBox.Show(Lan.g(this,"The plan cannot be printed until its charges to come can be read from the OpenPMS API."));
				return;
			}
			if(PrefC.GetBool(PrefName.PayPlansUseSheets)) {
				Sheet sheet=null;
				sheet=PayPlanToSheet(_dynamicPaymentPlanData.PayPlan);
				if(sheet==null) {
					return;
				}
				SheetPrinting.Print(sheet);
			}
			else {
				using Font font=new Font("Tahoma",9);
				using Font fontBold=new Font("Tahoma",9,FontStyle.Bold);
				using Font fontTitle=new Font("Tahoma",17,FontStyle.Bold);
				using Font fontSubTitle=new Font("Tahoma",10,FontStyle.Bold);
				ReportComplex reportComplex=new ReportComplex(false,false);
				reportComplex.AddTitle("Title",Lan.g(this,"Payment Plan Terms"),fontTitle);
				reportComplex.AddSubTitle("PracTitle",PrefC.GetString(PrefName.PracticeTitle),fontSubTitle);
				reportComplex.AddSubTitle("Date SubTitle",DateTime.Today.ToShortDateString(),fontSubTitle);
				AreaSectionType sectType=AreaSectionType.ReportHeader;
				Section section=reportComplex.Sections[AreaSectionType.ReportHeader];
				//int sectIndex=report.Sections.GetIndexOfKind(AreaSectionKind.ReportHeader);
				Size size=new Size(300,20);//big enough for any text
				ContentAlignment alignL=ContentAlignment.MiddleLeft;
				ContentAlignment alignR=ContentAlignment.MiddleRight;
				int yPos=140;
				int space=30;
				int x1=175;
				int x2=275;
				reportComplex.ReportObjects.Add(new ReportObject
					("Patient Title",sectType,new Point(x1,yPos),size,"Patient",font,alignL));
				reportComplex.ReportObjects.Add(new ReportObject
					("Patient Detail",sectType,new Point(x2,yPos),size,textPatient.Text,font,alignR));
				yPos+=space;
				reportComplex.ReportObjects.Add(new ReportObject
					("Guarantor Title",sectType,new Point(x1,yPos),size,"Guarantor",font,alignL));
				reportComplex.ReportObjects.Add(new ReportObject
					("Guarantor Detail",sectType,new Point(x2,yPos),size,textGuarantor.Text,font,alignR));
				yPos+=space;
				reportComplex.ReportObjects.Add(new ReportObject
					("Date of Agreement Title",sectType,new Point(x1,yPos),size,"Date of Agreement",font,alignL));
				reportComplex.ReportObjects.Add(new ReportObject
					("Date of Agreement Detail",sectType,new Point(x2,yPos),size,_dynamicPaymentPlanData.PayPlan.PayPlanDate.ToString("d"),font,alignR));
				yPos+=space;
				reportComplex.ReportObjects.Add(new ReportObject
					("Principal Title",sectType,new Point(x1,yPos),size,"Principal",font,alignL));
				reportComplex.ReportObjects.Add(new ReportObject
					("Principal Detail",sectType,new Point(x2,yPos),size,_sumAttachedProduction.ToString("n"),font,alignR));
				yPos+=space;
				reportComplex.ReportObjects.Add(new ReportObject
					("Annual Percentage Rate Title",sectType,new Point(x1,yPos),size,"Annual Percentage Rate",font,alignL));
				reportComplex.ReportObjects.Add(new ReportObject
					("Annual Percentage Rate Detail",sectType,new Point(x2,yPos),size,_dynamicPaymentPlanData.PayPlan.APR.ToStringNetFx("f1"),font,alignR));
				yPos+=space;
				reportComplex.ReportObjects.Add(new ReportObject
					("Total Finance Charges Title",sectType,new Point(x1,yPos),size,"Total Finance Charges",font,alignL));
				reportComplex.ReportObjects.Add(new ReportObject
					("Total Finance Charges Detail",sectType,new Point(x2,yPos),size,_dynamicPaymentPlanData.TotalInterest.ToStringNetFx("n"),font,alignR));
				yPos+=space;
				reportComplex.ReportObjects.Add(new ReportObject
					("Total Cost of Loan Title",sectType,new Point(x1,yPos),size,"Total Cost of Loan",font,alignL));
				reportComplex.ReportObjects.Add(new ReportObject
					("Total Cost of Loan Detail",sectType,new Point(x2,yPos),size,(_sumAttachedProduction+(decimal)_dynamicPaymentPlanData.TotalInterest).ToString("n"),font,alignR));
				yPos+=space;
				section.Height=yPos+30;
				List<PayPlanCharge> listExpectedPayPlanChargesAwaitingCompletion=new List<PayPlanCharge>();
				if(terms.DynamicPayPlanTPOption==DynamicPayPlanTPOptions.AwaitComplete) {
					List<PayPlanCharge> listPayPlanChargesExpectedDownPayment=PayPlanEdit.GetDownPaymentChargesExpected(_dynamicPaymentPlanData.PayPlan,terms,
						_dynamicPaymentPlanData.ListPayPlanLinks,_dynamicPaymentPlanData.Family,_dynamicPaymentPlanData.Facts);//a print stores nothing
					listExpectedPayPlanChargesAwaitingCompletion=PayPlanEdit.GetListExpectedChargesAwaitingCompletion(_dynamicPaymentPlanData.ListPayPlanChargesDb,terms,_dynamicPaymentPlanData.Family,_dynamicPaymentPlanData.ListPayPlanLinks,
						_dynamicPaymentPlanData.PayPlan,isNextPeriodOnly:false,listPaySplits:_dynamicPaymentPlanData.ListPaySplits,
						listExpectedChargesDownPayment:listPayPlanChargesExpectedDownPayment,payPlanFacts:_dynamicPaymentPlanData.Facts);
				}
				DataTable tableBundledPayments=_dynamicPaymentPlanData.Facts?.TablePaySplits??PaySplits.GetForPayPlan(_dynamicPaymentPlanData.PayPlan.PayPlanNum);
				DataTable table=new DataTable();
				table.Columns.Add("date");
				if(listExpectedPayPlanChargesAwaitingCompletion.Count>0) {
					table.Columns.Add("prov");
				}
				table.Columns.Add("description");
				table.Columns.Add("principal");
				table.Columns.Add("interest");
				table.Columns.Add("due");
				table.Columns.Add("payment");
				table.Columns.Add("balance");
				DataRow row;
				if(!checkUngrouped.Checked) { 
					for(int i = 0;i<gridCharges.ListGridRows.Count;i++) {
						row=table.NewRow();
						row["date"]=gridCharges.ListGridRows[i].Cells[0].Text;
						if(listExpectedPayPlanChargesAwaitingCompletion.Count>0) {
							row["prov"]="";
						}
						row["description"]=gridCharges.ListGridRows[i].Cells[1].Text;
						row["principal"]=gridCharges.ListGridRows[i].Cells[2].Text;
						row["interest"]=gridCharges.ListGridRows[i].Cells[3].Text;
						row["due"]=gridCharges.ListGridRows[i].Cells[4].Text;
						row["payment"]=gridCharges.ListGridRows[i].Cells[5].Text;
						row["balance"]=gridCharges.ListGridRows[i].Cells[6].Text;
						table.Rows.Add(row);
					}
				}
				else {//This is so that when the user prints, it will only print the merged rows and not the expanded rows. This may change in the future. 
					List<GridRow> listRows=PayPlanL.CreateRowsForDynamicPayPlanCharges(_dynamicPaymentPlanData.ListPayPlanChargesExpected,tableBundledPayments,ungrouped:false,_dynamicPaymentPlanData.Facts);
					for(int i=0;i<listRows.Count;i++) {
						row=table.NewRow();
						row["date"]=listRows[i].Cells[0].Text;
						if(listExpectedPayPlanChargesAwaitingCompletion.Count>0) {
							row["prov"]="";
						}
						row["description"]=listRows[i].Cells[1].Text;
						row["principal"]=listRows[i].Cells[2].Text;
						row["interest"]=listRows[i].Cells[3].Text;
						row["due"]=listRows[i].Cells[4].Text;
						row["payment"]=listRows[i].Cells[5].Text;
						row["balance"]=listRows[i].Cells[6].Text;
						table.Rows.Add(row);
					}
				}
				string finalBalance="";
				if(gridCharges.ListGridRows.IsNullOrEmpty()) {
					finalBalance="0.00";
				}
				else {
					finalBalance=gridCharges.ListGridRows[gridCharges.ListGridRows.Count-1].Cells[6].Text;
				}
				for(int i = 0;i<listExpectedPayPlanChargesAwaitingCompletion.Count;i++) {
					GridRow rowForCharge=PayPlanL.CreateRowForPayPlanCharge(listExpectedPayPlanChargesAwaitingCompletion[i],0,isDynamic:true,_dynamicPaymentPlanData.Facts);
					row=table.NewRow();
					row["date"]="TBD";
					row["prov"]=rowForCharge.Cells[1].Text;
					row["description"]=Lans.g(this,"Planned - ")+rowForCharge.Cells[2].Text;
					row["principal"]=rowForCharge.Cells[3].Text;
					row["interest"]="";
					row["due"]="";
					row["payment"]="";
					row["balance"]=finalBalance;
					table.Rows.Add(row);
				}
				QueryObject queryObject=reportComplex.AddQuery(table,"","",SplitByKind.None,1,true);
				queryObject.AddColumn("ChargeDate",80,FieldValueType.String,font);
				queryObject.GetColumnHeader("ChargeDate").StaticText="Date";
				if(listExpectedPayPlanChargesAwaitingCompletion.Count>0) {
					queryObject.AddColumn("Provider",75,FieldValueType.String,font);
				}
				queryObject.AddColumn("Description",130,FieldValueType.String,font);
				queryObject.GetColumnDetail("Description").ContentAlignment=ContentAlignment.MiddleLeft;
				queryObject.AddColumn("Principal",70,FieldValueType.Number,font);
				queryObject.AddColumn("Interest",52,FieldValueType.Number,font);
				queryObject.AddColumn("Due",70,FieldValueType.Number,font);
				queryObject.AddColumn("Payment",70,FieldValueType.Number,font);
				queryObject.AddColumn("Balance",70,FieldValueType.String,font);
				queryObject.GetColumnHeader("Balance").ContentAlignment=ContentAlignment.MiddleRight;
				queryObject.GetColumnDetail("Balance").ContentAlignment=ContentAlignment.MiddleRight;
				reportComplex.ReportObjects.Add(new ReportObject("Note",AreaSectionType.ReportFooter,new Point(x1,20),new Size(500,200),textNote.Text,font,ContentAlignment.TopLeft));
				reportComplex.ReportObjects.Add(new ReportObject("Signature",AreaSectionType.ReportFooter,new Point(x1,220),new Size(500,20),"Signature of Guarantor: ____________________________________________",font,alignL));
				if(!reportComplex.SubmitQueries()) {
					return;
				}
				using FormReportComplex formReportComplex=new FormReportComplex(reportComplex);
				formReportComplex.ShowDialog();
			}
		}

		private void butCloseOut_Click(object sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Closing out this payment plan will remove interest from all future charges "
				+"and make them due immediately.  Do you want to continue?"))
			{
				return;
			}
			if(_apiDialog==null && PayPlans.GetOne(_dynamicPaymentPlanData.PayPlan.PayPlanNum)==null) {//through the API the save says so
				//The payment plan no longer exists in the database. 
				MsgBox.Show(this,"This payment plan has been deleted by another user.");
				return;
			}
			if(!TryGetTermsFromUI(out PayPlanTerms terms,isCloseout:true)) {//also validates terms
				return ;
			}
			if(!FillCharges(isCloseout:true)) {
				return;
			}
			if(LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER: the API works out the closing charges and moves the prepayments, in the same save
				if(SaveRouted(terms,isClosing:true)) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			_dynamicPaymentPlanData=PayPlanEdit.CloseOutDynamicPaymentPlan(
				terms,
				_dynamicPaymentPlanData,
				checkProductionLock.Checked,
				comboCategory.GetSelectedDefNum());
			PayPlanL.MakeSecLogEntries(_dynamicPaymentPlanData.PayPlan,_payPlanOld,signatureBoxWrapper.GetSigChanged(),
			_isSigOldValid,signatureBoxWrapper.SigIsBlank,signatureBoxWrapper.IsValid,false);
			LogSheetChange();
			DialogResult=DialogResult.OK;
		}

		private PayPlanFrequency GetChargeFrequency() {
			if(radioWeekly.Checked) {
				return PayPlanFrequency.Weekly;
			}
			if(radioEveryOtherWeek.Checked) {
				return PayPlanFrequency.EveryOtherWeek;
			}
			if(radioOrdinalWeekday.Checked) {
				return PayPlanFrequency.OrdinalWeekday;
			}
			if(radioMonthly.Checked) {
				return PayPlanFrequency.Monthly;
			}
			return PayPlanFrequency.Quarterly;
		}

		/// <summary>This will enable/disable the delete production button depending on the cell type.</summary>
		private void gridLinkedProduction_CellClick(object sender,ODGridClickEventArgs e) {
			if(gridLinkedProduction.ListGridRows[e.Row].Tag.GetType()==typeof(PayPlanProductionEntry)) {
				butDeleteProduction.Enabled=true;
			}
			else {
				butDeleteProduction.Enabled=false;
			}
		}

		///<summary>Creates a new sheet from a given Pay plan. Null: the OpenPMS API gave no answer for it, which was said.</summary>
		private Sheet PayPlanToSheet(PayPlan payPlan) {
			//24.4: the sheet chosen for this plan; 0 or a deleted sheet falls back to the first custom PaymentPlan sheet, then the internal one.
			Sheet sheet=SheetUtil.CreateSheet(SheetDefs.GetForPayPlan(GetSelectedSheetDefNum()),_dynamicPaymentPlanData.Patient.PatNum);
			sheet.Parameters.Add(new SheetParameter(true,"payplan") { ParamValue=payPlan });
			sheet.Parameters.Add(new SheetParameter(true,"Principal") { ParamValue=_sumAttachedProduction.ToString("n") });
			sheet.Parameters.Add(new SheetParameter(true,"totalFinanceCharge") { ParamValue=_dynamicPaymentPlanData.TotalInterest });
			sheet.Parameters.Add(new SheetParameter(true,"totalCostOfLoan") {ParamValue=(_sumAttachedProduction+(decimal)_dynamicPaymentPlanData.TotalInterest).ToString("n")});
			//PAYPLAN-PROJ: the charges to come the window shows (the OpenPMS API's schedule), for the sheet's schedule.
			sheet.Parameters.Add(new SheetParameter(false,OpenPmsDentalBusiness.SheetFramework.SheetDataTableUtil.ParamPayPlanChargesToCome) {
				ParamValue=_dynamicPaymentPlanData.ListPayPlanChargesExpected.FindAll(x => x.PayPlanChargeNum==0 && !x.IsDownPayment) });
			if(_apiDialog!=null && !LedgerL.TrySave(this,() => PayPlanSheetData.AddTo(sheet,payPlan))) {
				return null;
			}
			SheetFiller.FillFields(sheet);
			return sheet;
		}

		///<summary>24.4: fills the Sheet box with "Default" (0) and every custom PaymentPlan sheet, and selects the plan's sheet. The box is only shown
		///when the preference PayPlansUseSheets is on. A plan whose sheet was deleted shows Default.</summary>
		private void FillComboSheetDef() {
			bool useSheets=PrefC.GetBool(PrefName.PayPlansUseSheets);
			labelSheetDef.Visible=useSheets;
			comboSheetDef.Visible=useSheets;
			comboSheetDef.Items.Clear();
			comboSheetDef.Items.Add(Lan.g(this,"Default"),0L);
			List<SheetDef> listSheetDefs=SheetDefs.GetPayPlanSheetDefChoices();
			int indexSelected=0;
			for(int i=0;i<listSheetDefs.Count;i++) {
				comboSheetDef.Items.Add(listSheetDefs[i].Description,listSheetDefs[i].SheetDefNum);
				if(listSheetDefs[i].SheetDefNum==_dynamicPaymentPlanData.PayPlan.SheetDefNum) {
					indexSelected=i+1;
				}
			}
			comboSheetDef.SelectedIndex=indexSelected;
		}

		///<summary>24.4: logs a change of the plan's print sheet once the plan is saved. The logged value becomes the new starting point, so a
		///later save in this window (Sign and Print, then OK) does not log the same change twice.</summary>
		private void LogSheetChange() {
			if(PayPlanTemplates.MakeLogEntryIfSheetChanged(_dynamicPaymentPlanData.PayPlan,_payPlanOld)) {
				_payPlanOld.SheetDefNum=_dynamicPaymentPlanData.PayPlan.SheetDefNum;
			}
		}

		///<summary>The SheetDefNum chosen in the Sheet box. When sheets are not used for printing, the plan's stored value is kept as it is.</summary>
		private long GetSelectedSheetDefNum() {
			if(!PrefC.GetBool(PrefName.PayPlansUseSheets) || comboSheetDef.SelectedIndex<0) {
				return _dynamicPaymentPlanData.PayPlan.SheetDefNum;
			}
			return (long)comboSheetDef.Items.GetObjectAt(comboSheetDef.SelectedIndex);
		}

		///<summary>Selects the sheet in the Sheet box, or Default when it is not a choice.</summary>
		private void SetSelectedSheetDefNum(long sheetDefNum) {
			int indexSelected=0;
			for(int i=0;i<comboSheetDef.Items.Count;i++) {
				if((long)comboSheetDef.Items.GetObjectAt(i)==sheetDefNum) {
					indexSelected=i;
					break;
				}
			}
			comboSheetDef.SelectedIndex=indexSelected;
		}

		///<summary>A sheet with a signature box opens for signing before it prints (Sign and Print); other sheets print directly. Looks at the sheet chosen
		///in the Sheet box.</summary>
		private void SetPrintButtonsForSheet() {
			bool hasSigBox=SheetDefs.GetForPayPlan(GetSelectedSheetDefNum()).SheetFieldDefs.Any(x => x.FieldType==SheetFieldType.SigBox);
			butPrint.Visible=!hasSigBox;
			butSignPrint.Visible=hasSigBox;
		}

		private void comboSheetDef_SelectionChangeCommitted(object sender,EventArgs e) {
			_dynamicPaymentPlanData.PayPlan.SheetDefNum=GetSelectedSheetDefNum();
			SetPrintButtonsForSheet();
		}

		private void checkExcludePast_CheckedChanged(object sender,EventArgs e) {
			FillCharges();
		}

		private void checkUngrouped_CheckedChanged(object sender,EventArgs e) {
			FillCharges();
		}

		private void checkShowAttachedPnI_CheckedChanged(object sender,EventArgs e) {
			FillProduction();
		}
		
		///<summary>Returns true for successful saving and false if there was a problem. 
		///isUiValid is only true if a previous method running TryGetTermsFromUI and has returned true. 
		///isUiValid is false when another method has run TryGetTermsFromUI and returned false, 
		///meaning an error message has been presented and we don't want to present another here.</summary>
		private bool SaveData(bool isPrinting=false,bool isUiValid=true) {
			if(_apiDialog==null && _dynamicPaymentPlanData.PayPlan.PayPlanNum!=0 && PayPlans.GetOne(_dynamicPaymentPlanData.PayPlan.PayPlanNum)==null) {//0: not stored before this save (MA-ROUTE-LEDGER)
				//The payment plan no longer exists in the database. 
				MsgBox.Show(this,"This payment plan has been deleted by another user.");
				return false;
			}
			if(IsStoredDateLocked()) {//the typed date is checked with the terms
				return false;
			}
			if(textAPR.Text=="") {
				textAPR.Text="0";
			}
			if(!isUiValid || !TryGetTermsFromUI(out PayPlanTerms terms)) {//also validates terms
				return false;
			}
			if(!_createdSchedule){
				if(!MsgBox.Show(MsgBoxButtons.YesNo,"The payment plan terms have been changed. You should use the Create Schedule button before saving. Continue anyway?")) {
					return false;
				}
				_createdSchedule=true;
			}
			_dynamicPaymentPlanData.PayPlan.SheetDefNum=GetSelectedSheetDefNum();
			//25.1: a saved, locked plan whose Locked box was cleared by a user with Pay Plan Unlock.
			bool isUnlocking=IsUnlocking();
			if(isUnlocking && !Security.IsAuthorized(EnumPermType.PayPlanUnlock)) {
				return false;
			}
			if(LedgerCalls.IsOn()) {
				if(!SaveRouted(terms)) {
					return false;
				}
				if(_apiDialog==null) {//else a caller that stays open asks for it (Reads_ShowSaved)
					LoadPayDataFromDB();
					FillUiForSavedPayPlan();
				}
				return true;
			}
			try {
				_dynamicPaymentPlanData=PayPlanEdit.SaveDynamicPaymentPlanAndTerms(
					terms,
					_dynamicPaymentPlanData,
					checkProductionLock.Checked,
					comboCategory.GetSelectedDefNum(),
					isUnlocking:isUnlocking);
			}
			catch(ODException ex) {
				MsgBox.Show(ex.Message);
				return false;
			}
			PayPlanL.MakeSecLogEntries(_dynamicPaymentPlanData.PayPlan,_payPlanOld,signatureBoxWrapper.GetSigChanged(),
				_isSigOldValid,signatureBoxWrapper.SigIsBlank,signatureBoxWrapper.IsValid,isPrinting);
			PayPlanL.AdvanceAuditBaseline(_dynamicPaymentPlanData.PayPlan,_payPlanOld,isPrinting);//25.2: a down payment change is logged once
			LogSheetChange();
			//When sign & print is clicked (saves the plan) on new plan to let users know it has been saved and some thing can no longer be edited.
			//Refresh local class wide variables.
			LoadPayDataFromDB();
			FillUiForSavedPayPlan();
			return true;
		}

		///<summary>True, with the message, when the plan was stored with a date in the locked time: typing a newer date opens no locked plan.</summary>
		private bool IsStoredDateLocked() {
			return !_payPlanOld.IsNew && Security.IsGlobalDateLock(EnumPermType.PayPlanEdit,_payPlanOld.PayPlanDate);
		}

		private void butDelete_Click(object sender,System.EventArgs e) {
			if(!textDate.IsValid()) {//else it counts as no date, which is before every lock date
				MsgBox.Show(this,"Please enter a valid date for 'Date of Agreement'.");
				textDate.Focus();
				return;
			}
			if(Security.IsGlobalDateLock(EnumPermType.PayPlanEdit,PIn.Date(textDate.Text)) || IsStoredDateLocked()) {
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete payment plan? All debits and credits will also be deleted, and all recurring charges associated to the payment plan will stop and their settings will be cleared.")) {
				return;
			}
			if(LedgerCalls.IsOn()) {
				if(LedgerL.TrySave(this,() => PayPlanSaves.Delete(_dynamicPaymentPlanData.PayPlan,_payPlanOld,eTagShown:_eTagShown))) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			try {
				PayPlans.Delete(_dynamicPaymentPlanData.PayPlan);
				//Delete log here since this button doesn't call SaveData().
			}
			catch(ApplicationException ex) {
				MessageBox.Show(ex.Message);
				return;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.PayPlanEdit,_dynamicPaymentPlanData.Patient.PatNum,"Payment Plan deleted.",_payPlanOld.PayPlanNum,DateTime.MinValue);
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender,System.EventArgs e) {
			if(_isOverrideRefused) {//the refusal is said next
				return;
			}
			if(_dynamicPaymentPlanData.PayPlan.IsClosed) {
				//At this point, the button says "Reopen"
				butSave.Text="Save";
				butDelete.Enabled=true;
				butClosePlan.Enabled=true;
				labelClosed.Visible=false;
				_dynamicPaymentPlanData.PayPlan.IsClosed=false;
				return;
			}
			if(!TryGetTermsFromUI(out PayPlanTerms terms)) {
				return;
			}
			if(!SaveData()) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void FormPayPlanDynamic_Closing(object sender,CancelEventArgs e) {
			signatureBoxWrapper?.SetTabletState(0);
			if(!LedgerCalls.IsOn())
			Signalods.SetInvalid(InvalidType.BillingList);
			if(DialogResult==DialogResult.OK) {
				return;
			}
			if(LedgerCalls.IsOn()) {//there is no plan before it is saved, so there is none to delete
				e.Cancel=!LedgerL.IsCloseConfirmed(this,_dynamicPaymentPlanData.PayPlan,textPatient.Text);
				return;
			}
			if(!_dynamicPaymentPlanData.PayPlan.IsNew){
				return;
			}
			try{
				PayPlans.Delete(_dynamicPaymentPlanData.PayPlan);
			}
			catch(Exception ex){
				MessageBox.Show(ex.Message);
				e.Cancel=true;
				return;
			}
		}
	}
}
