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
	public partial class UserControlAccountGeneral:UserControl,IPrefsPage {

		#region Fields - Private
		///<summary>The aging run time was left with something that is no time.</summary>
		private bool _isAgingTimeMistyped;
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		public List<PrefValSync> ListPrefValSyncs;
		#endregion Fields - Public

		#region Constructors
		public UserControlAccountGeneral() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
		}
		#endregion Constructors

		#region Events
		public event EventHandler SyncChanged;
		#endregion Events

		#region Methods - Event Handlers
		private void checkShowFamilyCommByDefault_Click(object sender,EventArgs e) {
			MsgBox.Show(this,"You will need to restart the program for the change to take effect.");
		}

		//SP-STMT: the Clear button of the aging lock (AgingBeginDateTime) and its box are gone: the OpenPMS API keeps one aging at a time itself and
		//leaves no lock behind, so there is nothing to clear (docs/port-notes/SP-STMT.md).

		#region Methods - Event Handlers Sync
		private void TextAgingServiceTimeDue_Validating(object sender,CancelEventArgs e) {
			DateTime timeAgingRun=DateTime.MinValue;//only time component is used
			_isAgingTimeMistyped=!string.IsNullOrWhiteSpace(textAgingServiceTimeDue.Text) && !DateTime.TryParse(textAgingServiceTimeDue.Text,out timeAgingRun);
			if(_isAgingTimeMistyped) {
				MsgBox.Show(this,"Automated Aging Run Time must be blank or a valid time of day.");
				return;
			}
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.AgingServiceTimeDue);
			if(timeAgingRun==DateTime.MinValue) {
				prefValSync.PrefVal="";
			}
			else {
				prefValSync.PrefVal=POut.DateT(timeAgingRun,false);
			}
			SyncChanged?.Invoke(this,new EventArgs());
		}

		#endregion Methods - Event Handlers Sync

		#endregion Methods - Event Handlers

		#region Methods - Private
		#endregion Methods - Private

		#region Methods - Public
		public void FillAccountGeneral() {
			#region Misc Account
			checkBalancesDontSubtractIns.Checked=PrefC.GetBool(PrefName.BalancesDontSubtractIns);
			checkAccountShowPaymentNums.Checked=PrefC.GetBool(PrefName.AccountShowPaymentNums);
			checkShowFamilyCommByDefault.Checked=PrefC.GetBool(PrefName.ShowAccountFamilyCommEntries);
			checkCommLogAutoSave.Checked=PrefC.GetBool(PrefName.CommLogAutoSave);
			checkStatementInvoiceGridShowWriteoffs.Checked=PrefC.GetBool(PrefName.InvoicePaymentsGridShowNetProd);
			checkAgingProcLifo.Checked=PrefC.GetYN(PrefName.AgingProcLifo);//on while nobody has set it
			checkAllowFutureTrans.Checked=PrefC.GetBool(PrefName.FutureTransDatesAllowed);
			checkAllowFuturePayments.Checked=PrefC.GetBool(PrefName.AllowFutureInsPayments);
			checkAllowFutureDebits.Checked=PrefC.GetBool(PrefName.AccountAllowFutureDebits);
			//DateTime dateAgingServiceTimeDue=PrefC.GetDateT(PrefName.AgingServiceTimeDue);
			//if(dateAgingServiceTimeDue!=DateTime.MinValue) {
			//	textAgingServiceTimeDue.Text=dateAgingServiceTimeDue.ToShortTimeString();
			//}
			#endregion Misc Account
		}

		public bool SaveAccountGeneral() {
			DateTime timeAgingRun=DateTime.MinValue;//only time component is used
			if(!string.IsNullOrWhiteSpace(textAgingServiceTimeDue.Text)
				&& !DateTime.TryParse(textAgingServiceTimeDue.Text,out timeAgingRun)) 
			{
				MsgBox.Show(this,"Automated Aging Run Time must be blank or a valid time of day.");
				return false;
			}
			WritePrefs();
			return true;
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			Changed|=EditedPrefs.UpdateBool(PrefName.BalancesDontSubtractIns,checkBalancesDontSubtractIns.Checked,checkBalancesDontSubtractIns.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ShowAccountFamilyCommEntries,checkShowFamilyCommByDefault.Checked,checkShowFamilyCommByDefault.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.CommLogAutoSave,checkCommLogAutoSave.Checked,checkCommLogAutoSave.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.AccountShowPaymentNums,checkAccountShowPaymentNums.Checked,checkAccountShowPaymentNums.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.InvoicePaymentsGridShowNetProd,checkStatementInvoiceGridShowWriteoffs.Checked,checkStatementInvoiceGridShowWriteoffs.Text);
			Changed|=EditedPrefs.UpdateYN(PrefName.AgingProcLifo,checkAgingProcLifo.CheckState,checkAgingProcLifo.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.FutureTransDatesAllowed,checkAllowFutureTrans.Checked,checkAllowFutureTrans.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.AllowFutureInsPayments,checkAllowFuturePayments.Checked,checkAllowFuturePayments.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.AccountAllowFutureDebits,checkAllowFutureDebits.Checked,checkAllowFutureDebits.Text);
			//if(autoAgingRunTime==DateTime.MinValue) {
			//	Changed|=Prefs.UpdateString(PrefName.AgingServiceTimeDue,"");
			//}
			//else {
			//	Changed|=Prefs.UpdateString(PrefName.AgingServiceTimeDue,POut.DateT(autoAgingRunTime,false));
			//}
		}

		public void FillSynced(){
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.AgingServiceTimeDue);
			DateTime dateAgingServiceTimeDue=PIn.DateT(prefValSync.PrefVal);
			if(dateAgingServiceTimeDue!=DateTime.MinValue && !_isAgingTimeMistyped) {//else it stays to be corrected, and Save refuses it
				textAgingServiceTimeDue.Text=dateAgingServiceTimeDue.ToShortTimeString();
			}
		}
		#endregion Methods - Public
	}
}
