// SETTINGS-PLACES (docs/specs/settings-places.md, docs/port-notes/SETTINGS-PLACES.md): each setting has one place. It loads and saves from there on this run's scratch database (ScratchDb), and the place it
// had before does not have it any more. Made-up values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace ODOPTSTests {
	[TestClass]
	public class SettingsPlacesTests {
		private static readonly DialogResult[] _arrayYes=new[] { DialogResult.OK,DialogResult.Yes };
		private Dictionary<string,string> _dictPrefsBefore=null!;
		private long _securityLogNum;

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			_dictPrefsBefore=GetPrefs();
			Security.CurUser=AccessRig.NewUser("Synthetic-8",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin,EnumPermType.Setup));
			_securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_dictPrefsBefore==null) {
				return;
			}
			foreach(KeyValuePair<string,string> pair in GetPrefs()) {
				if(!_dictPrefsBefore.TryGetValue(pair.Key,out string? value)) {
					DataCore.NonQ("DELETE FROM preference WHERE PrefName='"+POut.String(pair.Key)+"'");
				}
				else if(value!=pair.Value) {
					ScratchDb.SetPrefRaw(pair.Key,value);
				}
			}
			Prefs.RefreshCache();
		}

		private static Dictionary<string,string> GetPrefs() {
			return DataCore.GetTable("SELECT PrefName,ValueString FROM preference").Select().ToDictionary(x => x["PrefName"].ToString()!,x => x["ValueString"].ToString()!);
		}

		///<summary>Opens Preferences, lets the test look and change, and presses Save.</summary>
		private static void InPreferences(Action<FormPreferences> action) {
			DialogResult dialogResult=DialogResult.None;
			List<string> listMessages=AccessRig.Run(() => {
				using FormPreferences formPreferences=new FormPreferences { StartPosition=FormStartPosition.Manual,Location=new Point(-4000,0),ShowInTaskbar=false };
				dialogResult=formPreferences.ShowDialog();
			},_arrayYes,form => {
				if(form is FormPreferences formPreferences) {
					action(formPreferences);
					AccessRig.Call(formPreferences,"butSave_Click");
				}
			});
			Assert.AreEqual(DialogResult.OK,dialogResult,string.Join("\r\n",listMessages));
		}

		private static string GetShown(Control control) {
			if(control is OpenPmsDental.UI.CheckBox checkBox) {
				return checkBox.Checked ? "1" : "0";
			}
			if(control is OpenPmsDental.UI.ComboBox comboBox) {
				return comboBox.SelectedIndex.ToString();
			}
			return control.Text.Replace('\u202F',' ');//a time's space
		}

		///<summary>As a person does it: the box changes, then the event the page listens to.</summary>
		private static void SetShown(Control page,string field,string value,string handler) {
			Control control=AccessRig.Get<Control>(page,field);
			if(control is OpenPmsDental.UI.CheckBox checkBox) {
				checkBox.Checked=value=="1";
			}
			else if(control is OpenPmsDental.UI.ComboBox comboBox) {
				comboBox.SelectedIndex=int.Parse(value);
			}
			else {
				control.Text=value;
			}
			if(handler!="") {
				AccessRig.Call(page,handler);
			}
		}

		#region Shown on two pages: only the module's page has it (17)
		///<summary>Preference, its page, the box, what it shows of the stored value, what is entered, what is stored then, the box's event.</summary>
		[TestMethod]
		[DataRow("ProcessSigsIntervalInSecs","10","userControlMainWindowMisc","textProcessSigsIntervalInSecs","10","25","25","textProcessSigsIntervalInSecs_Validating")]
		[DataRow("SignalInactiveMinutes","0","userControlMainWindowMisc","textSignalInactiveMinutes","","45","45","textSignalInactiveMinutes_Validating")]
		[DataRow("PatientSelectFilterRestrictedClinics","0","userControlMainWindow","checkPatientSelectFilterRestrictedClinics","0","1","1","checkPatientSelectFilterRestrictedClinics_Click")]
		[DataRow("EnterpriseAllowRefreshWhileTyping","1","userControlMainWindow","checkEnterpriseAllowRefreshWhileTyping","1","0","0","checkEnterpriseAllowRefreshWhileTyping_Click")]
		[DataRow("PatientPhoneUsePhonenumberTable","1","userControlFamilyGeneral","checkPatientPhoneUsePhonenumberTable","1","0","0","checkPatientPhoneUsePhoneNumberTable_Click")]
		[DataRow("ClaimSnapshotEnabled","0","userControlFamilyGeneral","checkClaimSnapshotEnabled","0","1","1","checkClaimSnapshotEnabled_Click")]
		[DataRow("ClaimSnapshotTriggerType","ClaimCreate","userControlFamilyGeneral","comboClaimSnapshotTriggerType","0","2","InsPayment","comboClaimSnapshotTriggerType_ChangeCommitted")]
		[DataRow("ClaimSnapshotRunTime","1881-01-01 23:30:00","userControlFamilyGeneral","textClaimSnapshotRunTime","11:30 PM","9:15 PM","1881-01-01 21:15:00","textClaimSnapShotRunTime_Validating")]
		[DataRow("CloneCreateSuperFamily","0","userControlFamilyGeneral","checkCloneCreateSuperFamily","0","1","1","checkCloneCreateSuperFamily_Click")]
		[DataRow("AgingServiceTimeDue","","userControlAccountGeneral","textAgingServiceTimeDue","","2:30 AM","02:30:00","TextAgingServiceTimeDue_Validating")]
		[DataRow("PaymentClinicSetting","0","userControlAccountPayments","comboPaymentClinicSetting","0","2","2","comboPaymentClinicSetting_ChangeCommitted")]
		[DataRow("PaymentsPromptForPayType","0","userControlAccountPayments","checkPaymentsPromptForPayType","0","1","1","checkPaymentsPromptForPayType_Click")]
		[DataRow("ClaimIdPrefix","","userControlAccountClaimSend","textClaimIdPrefix","","S-[PatNum]","S-[PatNum]","textClaimIdPrefix_Validating")]
		[DataRow("BillingElectBatchMax","0","userControlManageBillingStatements","textBillingElectBatchMax","0","150","150","textBillingElectBatchMax_Validating")]
		[DataRow("ApptsRequireProc","0","userControlApptGeneral","checkApptsRequireProc","0","1","1","checkApptsRequireProc_Click")]
		[DataRow("ApptSecondaryProviderConsiderOpOnly","0","userControlApptAppearance","checkApptSecondaryProviderConsiderOpOnly","0","1","1","checkApptSecondaryProviderConsiderOpOnly_Click")]
		public void OfTwoPages_IsLoadedAndSavedOnTheModulesPage(string prefName,string stored,string page,string field,string shown,string entered,string storedThen,string handler) {
			ScratchDb.SetPrefRaw("EasyNoClinics","0");
			ScratchDb.SetPrefRaw("ShowFeatureSuperfamilies","1");
			ScratchDb.SetPrefRaw("ShowFeatureEnterprise","1");
			ScratchDb.SetPrefRaw(prefName,stored);
			InPreferences(x => {
				Control control=AccessRig.Get<Control>(x,page);
				Assert.AreEqual(shown,GetShown(AccessRig.Get<Control>(control,field)));
				SetShown(control,field,entered,handler);
			});
			string storedNow=ScratchDb.GetPrefRaw(prefName)??"";
			if(prefName=="AgingServiceTimeDue") {//the day of the entry is stored with it
				storedNow=storedNow.Substring(storedNow.IndexOf(' ')+1);
			}
			Assert.AreEqual(storedThen,storedNow);
		}

		///<summary>The charge logic is not a choice any more: an old one is a line on Account - Payments, and a save leaves it.</summary>
		[TestMethod]
		public void OfTwoPages_TheOldChargeLogic_IsTheLineOfAccountPayments() {
			ScratchDb.SetPrefRaw("PayPlansVersion","1");
			InPreferences(x => {
				UserControlAccountPayments userControlAccountPayments=AccessRig.Get<UserControlAccountPayments>(x,"userControlAccountPayments");
				Assert.AreEqual(PayPlanChargeLogic.GetReadOnlyText(1),AccessRig.Get<Label>(userControlAccountPayments,"label27").Text);
			});
			Assert.AreEqual("1",ScratchDb.GetPrefRaw("PayPlansVersion"));
		}

		[TestMethod]
		public void OfTwoPages_NoEnterprisePageHasIt() {
			string[] arrayPrefs=new[] { "ProcessSigsIntervalInSecs","SignalInactiveMinutes","PatientSelectFilterRestrictedClinics","EnterpriseAllowRefreshWhileTyping","PatientPhoneUsePhonenumberTable",
				"ClaimSnapshotEnabled","ClaimSnapshotTriggerType","ClaimSnapshotRunTime","CloneCreateSuperFamily","AgingServiceTimeDue","PaymentClinicSetting","PaymentsPromptForPayType","PayPlansVersion",
				"ClaimIdPrefix","BillingElectBatchMax","ApptsRequireProc","ApptSecondaryProviderConsiderOpOnly" };
			Assert.AreEqual(17,arrayPrefs.Length);
			AssertEnterprisePagesWithout(arrayPrefs);
		}

		private static void AssertEnterprisePagesWithout(string[] arrayPrefs) {
			foreach(string page in new[] { "General","Account","Appts","Family","Manage","Reports" }) {
				string source=ScratchDb.ReadRepoFile("OpenPmsDental","User Controls","Preferences","UserControlEnterprise"+page+".cs");
				CollectionAssert.AreEqual(new string[0],arrayPrefs.Where(x => Regex.IsMatch(source,@"PrefName\."+x+@"\b")).ToList(),"Enterprise, "+page);
			}
		}
		#endregion Shown on two pages: only the module's page has it (17)
	}
}
