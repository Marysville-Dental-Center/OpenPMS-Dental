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
		private int _claimReportReceiveInterval;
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
		private void radioInterval_CheckedChanged(object sender,EventArgs e) {
			//Copied from FormClearingHouses
			if(radioReceiveAtAnInterval.Checked) {
				labelReportheckUnits.Enabled=true;
				textClaimReportReceiveInterval.Enabled=true;
				textClaimReportReceiveTime.Text="";
				textClaimReportReceiveTime.Enabled=false;
				textClaimReportReceiveTime.ClearError();
			}
			else {
				labelReportheckUnits.Enabled=false;
				textClaimReportReceiveInterval.Text="";
				textClaimReportReceiveInterval.Enabled=false;
				textClaimReportReceiveTime.Enabled=true;
			}
		}
		#endregion Methods - Event Handlers

		#region Methods - Private
		private bool ValidateEntries() {
			string errorMsg="";
			//SecurityLogOffAfterMinutes
			//ClaimReportReceiveInterval
			int reportCheckIntervalMinuteCount=0;
			reportCheckIntervalMinuteCount=PIn.Int(textClaimReportReceiveInterval.Text,false);
			if(textClaimReportReceiveInterval.Enabled && (reportCheckIntervalMinuteCount<5 || reportCheckIntervalMinuteCount>60)) {
				errorMsg+="Report check interval must be between 5 and 60 inclusive.\r\n";
			}
			//ClaimReportReceiveTime
			if(radioReceiveAtASetTime.Checked && (textClaimReportReceiveTime.Text=="" || !textClaimReportReceiveTime.IsValid())) {
				errorMsg+="Please enter a time to receive reports.";
			}
			if(errorMsg!="") {
				MsgBox.Show(this,"Please fix the following errors:\r\n"+errorMsg);
				return false;
			}
			return true;
		}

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
			checkBillingShowTransSinceBalZero.Checked=PrefC.GetBool(PrefName.BillingShowTransSinceBalZero);
			checkClaimReportReceivedByService.Checked=PrefC.GetBool(PrefName.ClaimReportReceivedByService);
			_claimReportReceiveInterval=PrefC.GetInt(PrefName.ClaimReportReceiveInterval);
			if(_claimReportReceiveInterval==0) {
				radioReceiveAtASetTime.Checked=true;
				DateTime dateClaimReportReceiveTime=PrefC.GetDateT(PrefName.ClaimReportReceiveTime);
				textClaimReportReceiveTime.Text=dateClaimReportReceiveTime.ToShortTimeString();
			}
			else {
				textClaimReportReceiveInterval.Text=POut.Int(_claimReportReceiveInterval);
				radioReceiveAtAnInterval.Checked=true;
			}
			List<RigorousAccounting> listRigorousAccountings=Enum.GetValues(typeof(RigorousAccounting)).OfType<RigorousAccounting>().ToList();
			for(int i=0;i<listRigorousAccountings.Count;i++) {
				comboRigorousAccounting.Items.Add(listRigorousAccountings[i].GetDescription());
			}
			comboRigorousAccounting.SelectedIndex=PrefC.GetInt(PrefName.RigorousAccounting);
			List<RigorousAdjustments> listRigorousAdjustments=Enum.GetValues(typeof(RigorousAdjustments)).OfType<RigorousAdjustments>().ToList();
			for(int i=0;i<listRigorousAdjustments.Count;i++) {
				comboRigorousAdjustments.Items.Add(listRigorousAdjustments[i].GetDescription());
			}
			comboRigorousAdjustments.SelectedIndex=PrefC.GetInt(PrefName.RigorousAdjustments);
			checkPaymentWindowDefaultHideSplits.Checked=PrefC.GetBool(PrefName.PaymentWindowDefaultHideSplits);
			//checkBillingShowSendProgress.Checked=PrefC.GetBool(PrefName.BillingShowSendProgress);
		}

		public bool SaveEnterpriseAccount() {
			if(!ValidateEntries()) {
				return false;
			}
			WritePrefs();
			return true;
		}

		private static bool SaveClaimReportReceive(DateTime timeReceive,int interval) {
			bool isChanged=false;
			if(PrefEdits.GetTimeText(PrefC.GetDateT(PrefName.ClaimReportReceiveTime))!=PrefEdits.GetTimeText(timeReceive)) {//only the time counts
				isChanged|=Prefs.UpdateDateT(PrefName.ClaimReportReceiveTime,timeReceive);
			}
			isChanged|=Prefs.UpdateInt(PrefName.ClaimReportReceiveInterval,interval);
			return isChanged;
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			Changed|=EditedPrefs.UpdateBool(PrefName.AgingCalculateOnBatchClaimReceipt,checkAgingCalculateOnBatchClaimReceipt.Checked,checkAgingCalculateOnBatchClaimReceipt.Text);
			Changed|= EditedPrefs.UpdateBool(PrefName.BillingShowTransSinceBalZero,checkBillingShowTransSinceBalZero.Checked,checkBillingShowTransSinceBalZero.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClaimReportReceivedByService,checkClaimReportReceivedByService.Checked,checkClaimReportReceivedByService.Text);
			//At an interval or at a time: the two belong together.
			DateTime timeReceive=PIn.DateT(textClaimReportReceiveTime.Text);
			int interval=PIn.Int(textClaimReportReceiveInterval.Text,false);
			Changed|=EditedPrefs.Save(PrefName.ClaimReportReceiveInterval.ToString(),interval+","+PrefEdits.GetTimeText(timeReceive),
				() => PrefC.GetInt(PrefName.ClaimReportReceiveInterval)+","+PrefEdits.GetTimeText(PrefC.GetDateT(PrefName.ClaimReportReceiveTime)),
				() => SaveClaimReportReceive(timeReceive,interval),radioReceiveAtAnInterval.Text+" / "+radioReceiveAtASetTime.Text);
			RigorousAccounting rigorousAccountingOld=(RigorousAccounting)PrefC.GetInt(PrefName.RigorousAccounting);
			Changed|=EditedPrefs.UpdateInt(PrefName.RigorousAccounting,comboRigorousAccounting.SelectedIndex,label39.Text,
				() => LogChange("Rigorous accounting changed from "+rigorousAccountingOld.GetDescription()+" to "
					+((RigorousAccounting)comboRigorousAccounting.SelectedIndex).GetDescription()+"."));
			RigorousAdjustments rigorousAdjustmentsOld=(RigorousAdjustments)PrefC.GetInt(PrefName.RigorousAdjustments);
			Changed|=EditedPrefs.UpdateInt(PrefName.RigorousAdjustments,comboRigorousAdjustments.SelectedIndex,label41.Text,
				() => LogChange("Rigorous adjustments changed from "+rigorousAdjustmentsOld.GetDescription()+" to "
					+((RigorousAdjustments)comboRigorousAdjustments.SelectedIndex).GetDescription()+"."));
			Changed|=EditedPrefs.UpdateBool(PrefName.PaymentWindowDefaultHideSplits,checkPaymentWindowDefaultHideSplits.Checked,checkPaymentWindowDefaultHideSplits.Text);
			//Changed|=Prefs.UpdateBool(PrefName.BillingShowSendProgress,checkBillingShowSendProgress.Checked);
		}
		#endregion Methods - Public

		///<summary>MA-ROUTE-PREFS: the OpenPMS API writes the line of a setting it saves.</summary>
		private static void LogChange(string logText) {
			if(!PrefsL.IsOn()) {
				SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,logText);
			}
		}
	}
}
