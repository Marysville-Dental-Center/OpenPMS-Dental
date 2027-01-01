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
	public partial class UserControlManageBillingStatements:UserControl,IPrefsPage {

		#region Fields - Private
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		public List<PrefValSync> ListPrefValSyncs;
		#endregion Fields - Public

		#region Constructors
		public UserControlManageBillingStatements() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
		}
		#endregion Constructors

		#region Events
		public event EventHandler SyncChanged;
		#endregion Events

		#region Methods - Event Handlers

		#region Methods - Event Handlers Sync
		private void textBillingElectBatchMax_Validating(object sender,CancelEventArgs e) {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.BillingElectBatchMax);
			if(!textBillingElectBatchMax.IsValid()) {
				MessageBox.Show(Lan.g(this,"Please fix data entry errors first."));
				return;
			}
			prefValSync.PrefVal=POut.Int(textBillingElectBatchMax.Value);
			SyncChanged?.Invoke(this,new EventArgs());
		}

		#endregion Methods - Event Handlers Sync

		#endregion Methods - Event Handlers

		#region Methods - Private
		#endregion Methods - Private

		#region Methods - Public
		public void FillManageBillingStatements() {
			checkStatementShowReturnAddress.Checked=PrefC.GetBool(PrefName.StatementShowReturnAddress);
			checkStatementShowNotes.Checked=PrefC.GetBool(PrefName.StatementShowNotes);
			checkStatementShowAdjNotes.Checked=PrefC.GetBool(PrefName.StatementShowAdjNotes);
			checkStatementShowProcBreakdown.Checked=PrefC.GetBool(PrefName.StatementShowProcBreakdown);
			comboUseChartNum.Items.Add(Lan.g(this,"PatNum"));
			comboUseChartNum.Items.Add(Lan.g(this,"ChartNumber"));
			if(PrefC.GetBool(PrefName.StatementAccountsUseChartNumber)) {
				comboUseChartNum.SelectedIndex=1;
			} 
			else {
				comboUseChartNum.SelectedIndex=0;
			}
			checkStatementsAlphabetically.Checked=PrefC.GetBool(PrefName.PrintStatementsAlphabetically);
			checkStatementsAlphabetically.Visible=PrefC.HasClinicsEnabled;
			if(PrefC.GetLong(PrefName.StatementsCalcDueDate)!=-1) {
				textStatementsCalcDueDate.Text=PrefC.GetLong(PrefName.StatementsCalcDueDate).ToString();
			}
			textPayPlansBillInAdvanceDays.Text=PrefC.GetLong(PrefName.PayPlansBillInAdvanceDays).ToString();
			//textBillingElectBatchMax.Text=PrefC.GetInt(PrefName.BillingElectBatchMax).ToString();
			checkIntermingleDefault.Checked=PrefC.GetBool(PrefName.IntermingleFamilyDefault);
			//checkBillingShowSendProgress.Checked=PrefC.GetBool(PrefName.BillingShowSendProgress);
		}

		public bool SaveManageBillingStatements(){
			if(!textStatementsCalcDueDate.IsValid()
				| !textPayPlansBillInAdvanceDays.IsValid()
				| !textBillingElectBatchMax.IsValid()) 
			{
				MessageBox.Show(Lan.g(this,"Please fix data entry errors first."));
				return false;
			}
			WritePrefs();
			return true;
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			Changed|=EditedPrefs.UpdateBool(PrefName.StatementShowReturnAddress,checkStatementShowReturnAddress.Checked,checkStatementShowReturnAddress.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.StatementShowNotes,checkStatementShowNotes.Checked,checkStatementShowNotes.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.StatementShowAdjNotes,checkStatementShowAdjNotes.Checked,checkStatementShowAdjNotes.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.StatementShowProcBreakdown,checkStatementShowProcBreakdown.Checked,checkStatementShowProcBreakdown.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.StatementAccountsUseChartNumber,comboUseChartNum.SelectedIndex==1,label10.Text);
			Changed|=EditedPrefs.UpdateLong(PrefName.PayPlansBillInAdvanceDays,PIn.Long(textPayPlansBillInAdvanceDays.Text,false),label18.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.IntermingleFamilyDefault,checkIntermingleDefault.Checked,checkIntermingleDefault.Text);
			//Changed|=Prefs.UpdateInt(PrefName.BillingElectBatchMax,PIn.Int(textBillingElectBatchMax.Text));
			//Changed|=Prefs.UpdateBool(PrefName.BillingShowSendProgress,checkBillingShowSendProgress.Checked);
			Changed|=EditedPrefs.UpdateBool(PrefName.PrintStatementsAlphabetically,checkStatementsAlphabetically.Checked,checkStatementsAlphabetically.Text);
			Changed|=EditedPrefs.UpdateLong(PrefName.StatementsCalcDueDate,textStatementsCalcDueDate.Text=="" ? -1 : PIn.Long(textStatementsCalcDueDate.Text,false),label2.Text);
		}

		public void FillSynced() {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.BillingElectBatchMax);
			if(textBillingElectBatchMax.Text=="" || textBillingElectBatchMax.IsValid()) {//what is mistyped stays to be corrected, and Save refuses it
				textBillingElectBatchMax.Value=PIn.Int(prefValSync.PrefVal);
			}
		}
		#endregion Methods - Public
	}
}
