using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class UserControlEnterpriseAccount:UserControl,IPrefsPage {

		#region Fields - Private
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		#endregion Fields - Public

		#region Constructors
		public UserControlEnterpriseAccount() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
		}
		#endregion Constructors

		#region Methods - Event Handlers
		private void butBillingDefaults_Click(object sender,EventArgs e) {
			SettingsWindowL.ShowBillingDefaults();
		}

		private void butAllocations_Click(object sender,EventArgs e) {
			SettingsWindowL.ShowAllocations();
		}

		private void butClearinghouses_Click(object sender,EventArgs e) {
			SettingsWindowL.ShowClearinghouses();
		}
		#endregion Methods - Event Handlers

		#region Methods - Private
		///<summary>Load values from database for hidden preferences if they exist.  If a pref doesn't exist then the corresponding UI is hidden.</summary>
		private void FillHiddenPrefs() {
			FillOptionalPrefBool(checkAgingReportShowAgePatPayplanPayments,PrefName.AgingReportShowAgePatPayplanPayments);
		}

		///<summary>Helper method for setting UI for boolean preferences.  Some of the preferences calling this may not exist in the database.</summary>
		private void FillOptionalPrefBool(UI.CheckBox checkBox,PrefName prefName) {
			string valueString=GetHiddenPrefString(prefName);
			if(valueString==null) {
				checkBox.Visible=false;
				return;
			}
			checkBox.Checked=PIn.Bool(valueString);
		}

		///<summary>Returns the ValueString of a pref or null if that pref is not found in the database.</summary>
		private string GetHiddenPrefString(PrefName prefName) {
			Pref prefHidden=null;
			try {
				prefHidden=Prefs.GetOne(prefName);
			}
			catch(Exception ex) {
				ex.DoNothing();
				return null;
			}
			return prefHidden.ValueString;
		}
		#endregion Methods - Private

		#region Methods - Public
		public void FillEnterpriseAccount() {
			try {
				FillHiddenPrefs();
			}
			catch(Exception ex) {
				ex.DoNothing();//Suppress unhandled exceptions from hidden preferences, since they are read only.
			}
			checkAgingCalculateOnBatchClaimReceipt.Checked=PrefC.GetBool(PrefName.AgingCalculateOnBatchClaimReceipt);
			//checkBillingShowSendProgress.Checked=PrefC.GetBool(PrefName.BillingShowSendProgress);
		}

		public bool SaveEnterpriseAccount() {
			WritePrefs();
			return true;
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			Changed|=EditedPrefs.UpdateBool(PrefName.AgingCalculateOnBatchClaimReceipt,checkAgingCalculateOnBatchClaimReceipt.Checked,checkAgingCalculateOnBatchClaimReceipt.Text);
			//Changed|=Prefs.UpdateBool(PrefName.BillingShowSendProgress,checkBillingShowSendProgress.Checked);
		}
		#endregion Methods - Public
	}
}
