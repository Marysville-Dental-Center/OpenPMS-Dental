using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using CodeBase;
using OpenPmsDentalBusiness.Api.PreferencesArea;

namespace OpenPmsDental {
	public partial class FormAllocationsSetup:FormODBase {
		///<summary>MA-ROUTE-PREFS: the settings as this window showed them.</summary>
		private readonly PrefsShown _prefsShown=new PrefsShown();
		private bool _didChange;
		private YN _yNPrePayAllowedForTpProcs;

		public FormAllocationsSetup() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			components=components??new System.ComponentModel.Container();
			ToolTip toolTip=new ToolTip(components) { AutoPopDelay=20000 };//SETTINGS-PLACES: the help they had in Preferences
			toolTip.SetToolTip(checkIncTxfrTreatNegProdAsIncome,Lan.g(this,"Applies to the Income Transfer Manager. Not recommended for offices that pay providers based on collections.\r\n"
				+"If using the FIFO button (rare), then this will also reallocate overpayments."));
			toolTip.SetToolTip(checkIncomeTransfersLimitToPatPayments,Lan.g(this,"A manual income transfer can then only move money that came from patient payments, and never more than a payment still holds.\r\n"
				+"Insurance income and adjustments cannot be moved into patient credit. The automatic transfer tools are not affected."));
		}

		private void FormAllocationsSetup_Load(object sender,EventArgs e) {
			if(Security.IsAuthorized(EnumPermType.Setup)) {
				labelPermission.Visible=false;
			}
			else{
				butOK.Enabled=false;
			}
			RigorousAccounting rigorousAccounting=(RigorousAccounting)PrefC.GetInt(PrefName.RigorousAccounting);
			switch(rigorousAccounting){
				case RigorousAccounting.EnforceFully:
					radioPayEnforce.Checked=true;
					break;
				case RigorousAccounting.AutoSplitOnly:
					radioPayAuto.Checked=true;
					break;
				case RigorousAccounting.DontEnforce:
					radioPayDont.Checked=true;
					break;
			}
			RigorousAdjustments rigorousAdjustments=(RigorousAdjustments)PrefC.GetInt(PrefName.RigorousAdjustments);
			switch(rigorousAdjustments){
				case RigorousAdjustments.EnforceFully:
					radioAdjustEnforce.Checked=true;
					break;
				case RigorousAdjustments.LinkOnly:
					radioAdjustLink.Checked=true;
					break;
				case RigorousAdjustments.DontEnforce:
					radioAdjustDont.Checked=true;
					break;
			}
			checkHidePaysplits.Checked=PrefC.GetBool(PrefName.PaymentWindowDefaultHideSplits);
			checkShowIncomeTransferManager.Checked=PrefC.GetBool(PrefName.ShowIncomeTransferManager);
			checkClaimPayByTotalSplitsAuto.Checked=PrefC.GetBool(PrefName.ClaimPayByTotalSplitsAuto);
			checkAdjustmentsOffset.Checked=PrefC.GetBool(PrefName.AdjustmentsOffsetEachOther);
			//Treatment Plan
			_yNPrePayAllowedForTpProcs=PrefC.GetEnum<YN>(PrefName.PrePayAllowedForTpProcs);
			YN yNAutoTransferOnClaimReceive=PrefC.GetEnum<YN>(PrefName.IncomeTransfersMadeUponClaimReceived);
			switch(yNAutoTransferOnClaimReceive) {
				case YN.Unknown:
					checkIncomeTransfersMadeUponClaimReceived.CheckState=CheckState.Indeterminate;
					break;
				case YN.Yes:
					checkIncomeTransfersMadeUponClaimReceived.CheckState=CheckState.Checked;
					break;
				case YN.No:
					checkIncomeTransfersMadeUponClaimReceived.CheckState=CheckState.Unchecked;
					break;
			}
			SetIncomeTransfersMadeUponClaimReceivedDesc();
			checkAllowPrePayToTpProcs.Checked=PrefC.GetYN(PrefName.PrePayAllowedForTpProcs);
			checkIsRefundable.Checked=PrefC.GetBool(PrefName.TpPrePayIsNonRefundable);
			checkIsRefundable.Visible=checkAllowPrePayToTpProcs.Checked;//pref will be unchecked if parent gets turned off.
			labelRefundable.Visible=checkAllowPrePayToTpProcs.Checked;
			comboTpUnearnedType.Items.AddDefs(Defs.GetDefsForCategory(DefCat.PaySplitUnearnedType,true));
			comboTpUnearnedType.SetSelectedDefNum(PrefC.GetLong(PrefName.TpUnearnedType));
			//Unearned income
			comboPrepaymentUnearnedType.Items.AddDefs(Defs.GetDefsForCategory(DefCat.PaySplitUnearnedType,true));
			comboPrepaymentUnearnedType.SetSelectedDefNum(PrefC.GetLong(PrefName.PrepaymentUnearnedType));
			checkAllowPrepayProvider.Checked=PrefC.GetBool(PrefName.AllowPrepayProvider);
			checkShowAllocateUnearnedPaymentPrompt.Checked=PrefC.GetBool(PrefName.ShowAllocateUnearnedPaymentPrompt);
			//Income transfers
			checkIncTxfrTreatNegProdAsIncome.Checked=PrefC.GetBool(PrefName.IncomeTransfersTreatNegativeProductionAsIncome);
			checkIncomeTransfersLimitToPatPayments.Checked=PrefC.GetBool(PrefName.IncomeTransfersLimitToPatPayments);
			checkProviderIncomeTransferShows.Checked=PrefC.GetBool(PrefName.ProviderIncomeTransferShows);
		}

		private void SetIncomeTransfersMadeUponClaimReceivedDesc() {
			//Make claim specific income transfers when received
			if(checkIncomeTransfersMadeUponClaimReceived.CheckState==CheckState.Checked) {
				labelIncomeTransfersMadeUponClaimReceivedDesc.Text=Lan.g(this,"Automatically transfer patient overpayment when necessary.");
			}
			if(checkIncomeTransfersMadeUponClaimReceived.CheckState==CheckState.Unchecked) {
				labelIncomeTransfersMadeUponClaimReceivedDesc.Text=Lan.g(this,"Never make transfers automatically.");
			}
			if(checkIncomeTransfersMadeUponClaimReceived.CheckState==CheckState.Indeterminate) {
				labelIncomeTransfersMadeUponClaimReceivedDesc.Text=Lan.g(this,"Only transfer patient overpayment if Paysplits - Rigorous is enabled.");
			}
		}

		private void butLineItem_Click(object sender, EventArgs e){
			radioPayEnforce.Checked=true;
			radioAdjustEnforce.Checked=true;
			checkAllowPrePayToTpProcs.Checked=false;
			checkIsRefundable.Checked=false;
			checkIsRefundable.Visible=false;
			labelRefundable.Visible=false;
			checkHidePaysplits.Checked=false;
			checkShowIncomeTransferManager.Checked=true;
			checkClaimPayByTotalSplitsAuto.Checked=true;
			checkAdjustmentsOffset.Checked=true;
		}

		private void butDefault_Click(object sender, EventArgs e){
			radioPayAuto.Checked=true;
			radioAdjustLink.Checked=true;
			checkAllowPrePayToTpProcs.Checked=false;
			checkIsRefundable.Checked=false;
			checkIsRefundable.Visible=false;
			labelRefundable.Visible=false;
			checkHidePaysplits.Checked=false;
			checkShowIncomeTransferManager.Checked=true;
			checkClaimPayByTotalSplitsAuto.Checked=true;
			checkAdjustmentsOffset.Checked=true;
		}

		private void butSimple_Click(object sender, EventArgs e){
			radioPayDont.Checked=true;
			radioAdjustDont.Checked=true;
			checkAllowPrePayToTpProcs.Checked=false;
			checkIsRefundable.Checked=false;
			checkIsRefundable.Visible=false;
			labelRefundable.Visible=false;
			checkHidePaysplits.Checked=false;
			checkShowIncomeTransferManager.Checked=false;
			checkClaimPayByTotalSplitsAuto.Checked=true;
			checkAdjustmentsOffset.Checked=true;
		}

		private void checkAllowPrePayToTpProcs_Click(object sender,EventArgs e) {
			if(checkAllowPrePayToTpProcs.Checked) {
				checkIsRefundable.Visible=true;
				checkIsRefundable.Checked=PrefC.GetBool(PrefName.TpPrePayIsNonRefundable);
				labelRefundable.Visible=true;
				_yNPrePayAllowedForTpProcs=YN.Yes;
			}
			else {
				checkIsRefundable.Visible=false;
				checkIsRefundable.Checked=false;
				labelRefundable.Visible=false;
				_yNPrePayAllowedForTpProcs=YN.No;
			}
		}

		private void checkAutoIncomeTransfer_CheckedStateChanged(object sender,EventArgs e) {
			SetIncomeTransfersMadeUponClaimReceivedDesc();
		}

		private void butSave_Click(object sender,EventArgs e) {
			RigorousAccounting rigorousAccounting=RigorousAccounting.EnforceFully;
			if(radioPayAuto.Checked){
				rigorousAccounting=RigorousAccounting.AutoSplitOnly;
			}
			if(radioPayDont.Checked){
				rigorousAccounting=RigorousAccounting.DontEnforce;
			}
			if(!PrefsL.TrySave(_prefsShown,() => {//MA-ROUTE-PREFS: one request
				int prefRigorousAccounting=PrefC.GetInt(PrefName.RigorousAccounting);
				if(Prefs.UpdateInt(PrefName.RigorousAccounting,(int)rigorousAccounting)) {
					_didChange=true;
					if(!PrefsL.IsOn()) {//the OpenPMS API writes the lines
						SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Rigorous accounting changed from "+
							((RigorousAccounting)prefRigorousAccounting).GetDescription()+" to "
							+rigorousAccounting.GetDescription()+".");
					}
				}
				RigorousAdjustments rigorousAdjustments=RigorousAdjustments.EnforceFully;
				if(radioAdjustLink.Checked){
					rigorousAdjustments=RigorousAdjustments.LinkOnly;
				}
				if(radioAdjustDont.Checked){
					rigorousAdjustments=RigorousAdjustments.DontEnforce;
				}
				int prefRigorousAdjustments=PrefC.GetInt(PrefName.RigorousAdjustments);
				if(Prefs.UpdateInt(PrefName.RigorousAdjustments,(int)rigorousAdjustments)) {
					_didChange=true;
					if(!PrefsL.IsOn()) {
						SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Rigorous adjustments changed from "+
							((RigorousAdjustments)prefRigorousAdjustments).GetDescription()+" to "
							+rigorousAdjustments.GetDescription()+".");
					}
				}
				_didChange|=Prefs.UpdateBool(PrefName.PaymentWindowDefaultHideSplits,checkHidePaysplits.Checked);
				_didChange|=Prefs.UpdateBool(PrefName.ShowIncomeTransferManager,checkShowIncomeTransferManager.Checked);
				_didChange|=Prefs.UpdateBool(PrefName.ClaimPayByTotalSplitsAuto,checkClaimPayByTotalSplitsAuto.Checked);
				_didChange|=Prefs.UpdateYN(PrefName.PrePayAllowedForTpProcs,_yNPrePayAllowedForTpProcs);
				_didChange|=Prefs.UpdateYN(PrefName.IncomeTransfersMadeUponClaimReceived,checkIncomeTransfersMadeUponClaimReceived.CheckState);
				_didChange|=Prefs.UpdateLong(PrefName.TpUnearnedType,comboTpUnearnedType.GetSelectedDefNum());
				_didChange|=Prefs.UpdateBool(PrefName.TpPrePayIsNonRefundable,checkIsRefundable.Checked);
				_didChange|=Prefs.UpdateBool(PrefName.AdjustmentsOffsetEachOther,checkAdjustmentsOffset.Checked);
				if(comboPrepaymentUnearnedType.SelectedIndex!=-1) {
					_didChange|=Prefs.UpdateLong(PrefName.PrepaymentUnearnedType,comboPrepaymentUnearnedType.GetSelectedDefNum());
				}
				_didChange|=Prefs.UpdateBool(PrefName.AllowPrepayProvider,checkAllowPrepayProvider.Checked);
				_didChange|=Prefs.UpdateBool(PrefName.ShowAllocateUnearnedPaymentPrompt,checkShowAllocateUnearnedPaymentPrompt.Checked);
				_didChange|=Prefs.UpdateBool(PrefName.IncomeTransfersTreatNegativeProductionAsIncome,checkIncTxfrTreatNegProdAsIncome.Checked);
				if(Prefs.UpdateBool(PrefName.IncomeTransfersLimitToPatPayments,checkIncomeTransfersLimitToPatPayments.Checked)) {
					_didChange=true;
					if(!PrefsL.IsOn()) {
						SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"'Limit manual income transfers to the amount of patient payments' changed to "
							+(checkIncomeTransfersLimitToPatPayments.Checked ? "on" : "off")+".");
					}
				}
				_didChange|=Prefs.UpdateBool(PrefName.ProviderIncomeTransferShows,checkProviderIncomeTransferShows.Checked);
			})) {
				return;
			}
			if(_didChange){
				DataValid.SetInvalid(InvalidType.Prefs);
				if(!PrefsL.IsOn()) {
					SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Allocations Setup");
				}
			}
			DialogResult=DialogResult.OK;
		}

	}
}