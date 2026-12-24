using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;


namespace OpenPmsDental {
	public partial class UserControlAccountAdjustments:UserControl,IPrefsPage {
		
		#region Fields - Private
		private List<Def> _listDefsPosAdjTypes;
		private List<Def> _listDefsNegAdjTypes;
		private string _taxPercentShown;
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		#endregion Fields - Public

		#region Constructors
		public UserControlAccountAdjustments() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
		}
		#endregion Constructors

		#region Methods - Event Handlers
		private void butBadDebt_Click(object sender,EventArgs e) {
			string[] arrayDefNums=PrefC.GetString(PrefName.BadDebtAdjustmentTypes).Split(new char[] {','}); //comma-delimited list.
			List<long> listBadAdjDefNums = new List<long>();
			foreach(string strDefNum in arrayDefNums) {
				listBadAdjDefNums.Add(PIn.Long(strDefNum));
			}
			List<Def> listBadAdjDefs=Defs.GetDefs(DefCat.AdjTypes,listBadAdjDefNums);
			using FormDefinitionPicker FormDP = new FormDefinitionPicker(DefCat.AdjTypes,listBadAdjDefs);
			FormDP.HasShowHiddenOption=true;
			FormDP.IsMultiSelectionMode=true;
			FormDP.ShowDialog();
			if(FormDP.DialogResult==DialogResult.OK) {
				FillListboxBadDebt(FormDP.ListDefsSelected);
			}
		}

		private void butPickSalesTaxProcCode_Click(object sender,EventArgs e) {
			using FormProcCodes formProcCodes=new FormProcCodes();
			formProcCodes.IsSelectionMode=true;
			formProcCodes.ShowDialog();
			if(formProcCodes.DialogResult!=DialogResult.OK) {
				return;
			}
			textSalesTaxProcCode.Text=ProcedureCodes.GetStringProcCode(formProcCodes.CodeNumSelected);
		}
		#endregion Methods - Event Handlers

		#region Methods - Private
		private void FillListboxBadDebt(List<Def> listSelectedDefs) {
			listboxBadDebtAdjs.Items.Clear();
			foreach(Def defCur in listSelectedDefs) {
				listboxBadDebtAdjs.Items.Add(defCur.ItemName,defCur);
			}
		}
		#endregion Methods - Private

		#region Methods - Public
		public void FillAccountAdjustments() {
			_listDefsPosAdjTypes=Defs.GetPositiveAdjTypes();
			_listDefsNegAdjTypes=Defs.GetNegativeAdjTypes();
			comboPayPlanAdj.Items.AddDefs(_listDefsNegAdjTypes);
			comboPayPlanAdj.SetSelectedDefNum(PrefC.GetLong(PrefName.PayPlanAdjType));
			comboFinanceChargeAdjType.Items.AddDefs(_listDefsPosAdjTypes);
			comboFinanceChargeAdjType.SetSelectedDefNum(PrefC.GetLong(PrefName.FinanceChargeAdjustmentType));
			comboBillingChargeAdjType.Items.AddDefs(_listDefsPosAdjTypes);
			comboBillingChargeAdjType.SetSelectedDefNum(PrefC.GetLong(PrefName.BillingChargeAdjustmentType));
			comboLateChargeAdjType.Items.AddDefs(_listDefsPosAdjTypes);
			comboLateChargeAdjType.SetSelectedDefNum(PrefC.GetLong(PrefName.LateChargeAdjustmentType));
			comboSalesTaxAdjType.Items.AddDefs(_listDefsPosAdjTypes);
			comboSalesTaxAdjType.SetSelectedDefNum(PrefC.GetLong(PrefName.SalesTaxAdjustmentType));
			//hide the UI for this feature until it is fully implemented.
			comboRefundAdjustmentType.Visible=false;
			labelRefundAdjustmentType.Visible=false;
			textTaxPercent.Text=PrefC.GetDouble(PrefName.SalesTaxPercentage).ToStringNetFx();
			_taxPercentShown=textTaxPercent.Text;
			string[] arrayDefNums=PrefC.GetString(PrefName.BadDebtAdjustmentTypes).Split(new char[] { ',' }); //comma-delimited list.
			List<long> listBadAdjDefNums=new List<long>();
			foreach(string strDefNum in arrayDefNums) {
				listBadAdjDefNums.Add(PIn.Long(strDefNum));
			}
			FillListboxBadDebt(Defs.GetDefs(DefCat.AdjTypes,listBadAdjDefNums));
			//Fill the combobox with providers
			comboSalesTaxDefaultProvider.Items.AddProvNone("Default");
			comboSalesTaxDefaultProvider.Items.AddProvsAbbr(Providers.GetDeepCopy(true));
			comboSalesTaxDefaultProvider.SetSelectedProvNum(PrefC.GetLong(PrefName.SalesTaxDefaultProvider));
			checkAutomateSalesTax.Checked=PrefC.GetBool(PrefName.SalesTaxDoAutomate);
			//Code of the procedure that Account > Quick Procs > Sales Tax adds (Open Dental 24.4). Blank hides that menu item.
			textSalesTaxProcCode.Text=SalesTaxProcs.GetProcCodeSetting();
			// Fill negative adjustment combo with Enum preference values and set selected option
			comboNegativeAdjustments.Items.AddEnums<EnumAdjustmentBlockOrWarn>();
			comboNegativeAdjustments.SetSelected(PrefC.GetInt(PrefName.AdjustmentBlockNegativeExceedingPatPortion));
		}

		public bool SaveAccountAdjustments() {
			if(!PercentText.TryParse(textTaxPercent.Text,out double taxPercent)) {
				MsgBox.Show(this,"Sales Tax percent is invalid.  Please enter a valid number to continue.");
				return false;
			}
			if(!PercentText.IsInRange(taxPercent) && textTaxPercent.Text!=_taxPercentShown) {//a stored one out of range does not stop the other settings
				MsgBox.Show(this,"Sales Tax percent must be from 0 to 100.");
				return false;
			}
			if(!SalesTaxProcs.IsValidSetting(textSalesTaxProcCode.Text)) {
				MsgBox.Show(this,"Please enter a valid 'Sales Tax procedure code', or leave it blank.");
				return false;
			}
			WritePrefs();
			return true;
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			PercentText.TryParse(textTaxPercent.Text,out double taxPercent);//Save has checked it
			string strListBadDebtAdjTypes=string.Join(",",listboxBadDebtAdjs.Items.GetAll<Def>().Select(x => x.DefNum));
			Changed|=EditedPrefs.UpdateDouble(PrefName.SalesTaxPercentage,taxPercent,labelSalesTaxPercentage.Text,doRounding:false);//Do not round this double for Hawaii
			Changed|=EditedPrefs.UpdateString(PrefName.BadDebtAdjustmentTypes,strListBadDebtAdjTypes,labelCurrentBadDebtAdjTypes.Text);
			Changed|=EditedPrefs.UpdateLong(PrefName.SalesTaxDefaultProvider,comboSalesTaxDefaultProvider.GetSelectedProvNum(),labelSalesTaxDefaultProvider.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.SalesTaxDoAutomate,checkAutomateSalesTax.Checked,checkAutomateSalesTax.Text);
			Changed|=EditedPrefs.Save(SalesTaxProcs.PREF_PROC_CODE,textSalesTaxProcCode.Text.Trim(),() => SalesTaxProcs.GetProcCodeSetting(),
				() => SalesTaxProcs.SaveProcCodeSetting(textSalesTaxProcCode.Text),labelSalesTaxProcCode.Text);
			if(comboFinanceChargeAdjType.SelectedIndex!=-1) {
				Changed|=EditedPrefs.UpdateLong(PrefName.FinanceChargeAdjustmentType,comboFinanceChargeAdjType.GetSelectedDefNum(),labelFinanceChargeAdjustmentType.Text);
			}
			if(comboBillingChargeAdjType.SelectedIndex!=-1) {
				Changed|=EditedPrefs.UpdateLong(PrefName.BillingChargeAdjustmentType,comboBillingChargeAdjType.GetSelectedDefNum(),labelBillingChargeAdjustmentType.Text);
			}
			if(comboLateChargeAdjType.SelectedIndex!=-1) {
				Changed|=EditedPrefs.UpdateLong(PrefName.LateChargeAdjustmentType,comboLateChargeAdjType.GetSelectedDefNum(),labelLateChargeAdjType.Text);
			}
			if(comboSalesTaxAdjType.SelectedIndex!=-1) {
				Changed|=EditedPrefs.UpdateLong(PrefName.SalesTaxAdjustmentType,comboSalesTaxAdjType.GetSelectedDefNum(),labelSalesTaxAdjType.Text);
			}
			if(comboPayPlanAdj.SelectedIndex!=-1) {
				Changed|=EditedPrefs.UpdateLong(PrefName.PayPlanAdjType,comboPayPlanAdj.GetSelectedDefNum(),labelPaymentPlanAdjType.Text);
			}
			if(comboNegativeAdjustments.SelectedIndex!=-1) {
				Changed|=EditedPrefs.UpdateInt(PrefName.AdjustmentBlockNegativeExceedingPatPortion,(int)comboNegativeAdjustments.GetSelected<EnumAdjustmentBlockOrWarn>(),labelNegativeAdjustments.Text);
			}
		}
		#endregion Methods - Public
	}
}
