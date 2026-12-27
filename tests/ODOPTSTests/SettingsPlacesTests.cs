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
using System.Runtime.ExceptionServices;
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

		#region In Preferences and in their own window: Preferences has a line that opens the window (20)
		[TestMethod]
		public void OfTheirOwnWindow_NoPageHasThem() {
			string[] arrayPrefs=new[] { "PasswordsMustBeStrong","PasswordsStrongIncludeSpecial","PasswordsWeakChangeToStrong","SecurityLogOffAfterMinutes","UserNameManualEntry","SecurityLockIncludesAdmin",
				"RigorousAccounting","RigorousAdjustments","PaymentWindowDefaultHideSplits","ClaimReportReceivedByService","ClaimReportReceiveTime","ClaimReportReceiveInterval","BillingShowTransSinceBalZero",
				"ReportingServerCompName","ReportingServerDbName","ReportingServerMySqlUser","ReportingServerMySqlPassHash","ReportingServerURI","ShowFeatureSuperfamilies","ShowFeaturePatientClone" };
			Assert.AreEqual(20,arrayPrefs.Length);
			AssertEnterprisePagesWithout(arrayPrefs);
			AccessRig.Run(() => {
				using FormPreferences formPreferences=new FormPreferences { StartPosition=FormStartPosition.Manual,Location=new Point(-4000,0),ShowInTaskbar=false };
				formPreferences.ShowDialog();
			},null,form => {
				System.Collections.IDictionary dictShown=AccessRig.Get<System.Collections.IDictionary>(AccessRig.Get<PrefEdits>(form,"_prefEdits"),"_dictShown");
				CollectionAssert.AreEqual(new string[0],arrayPrefs.Where(x => dictShown.Contains(x)).ToList(),"Preferences would save it.");
				CollectionAssert.AreEqual(new string[0],AccessRig.Get<List<PrefValSync>>(form,"_listPrefValSyncs").Select(x => x.PrefName_.ToString()).Intersect(arrayPrefs).ToList());
			});
		}

		private static void OpenPreferences(Action<FormPreferences> actionPreferences,Action<Form> actionWindow,out List<string> listMessages) {
			ExceptionDispatchInfo? exceptionDispatchInfo=null;
			listMessages=AccessRig.Run(() => {
				using FormPreferences formPreferences=new FormPreferences { StartPosition=FormStartPosition.Manual,Location=new Point(-4000,0),ShowInTaskbar=false };
				formPreferences.ShowDialog();
			},_arrayYes,form => {
				if(form is FormPreferences formPreferences) {
					formPreferences.BeginInvoke(() => {//later, so that the window it opens is answered too
						try {
							actionPreferences(formPreferences);
						}
						catch(Exception ex) {
							exceptionDispatchInfo=ExceptionDispatchInfo.Capture(ex);
						}
						finally {
							formPreferences.DialogResult=DialogResult.Cancel;
						}
					});
				}
				else {
					actionWindow(form);
					form.Close();
				}
			});
			exceptionDispatchInfo?.Throw();
		}

		///<summary>Page, button, the window, the permission it asks and the line it leaves in the Audit Trail, as its entry in the menu.</summary>
		[TestMethod]
		[DataRow("userControlEnterpriseGeneral","butGlobalSecurity","FormGlobalSecurity",EnumPermType.SecurityAdmin,"")]
		[DataRow("userControlEnterpriseAccount","butBillingDefaults","FormBillingDefaults",EnumPermType.Billing,"")]
		[DataRow("userControlEnterpriseAccount","butAllocations","FormAllocationsSetup",EnumPermType.None,"")]
		[DataRow("userControlEnterpriseAccount","butClearinghouses","FormClearinghouses",EnumPermType.Setup,"Clearinghouses")]
		[DataRow("userControlEnterpriseFamily","butShowFeatures","FormShowFeatures",EnumPermType.ShowFeatures,"Show Features")]
		[DataRow("userControlOrtho","butShowFeatures","FormShowFeatures",EnumPermType.ShowFeatures,"Show Features")]
		[DataRow("userControlEnterpriseReports","butReports","FormReportSetup",EnumPermType.Setup,"")]
		public void ALine_OpensTheWindow_WithItsPermission(string page,string button,string window,EnumPermType permType,string logText) {
			foreach(bool isAllowed in new[] { true,false }) {
				if(!isAllowed && permType==EnumPermType.None) {
					continue;
				}
				Security.CurUser=isAllowed ? AccessRig.NewUser("Synthetic-8",null,permType==EnumPermType.None ? AccessRig.NewGroup() : AccessRig.NewGroup(permType)) : AccessRig.NewUser("Synthetic-8");
				_securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
				List<string> listWindows=new List<string>();
				OpenPreferences(x => {
					Control control=AccessRig.Get<Control>(x,page);
					Assert.IsTrue(AccessRig.Get<Control>(control,button).Enabled);
					AccessRig.Call(control,button+"_Click");
				},x => listWindows.Add(x.GetType().Name),out List<string> listMessages);
				CollectionAssert.AreEqual(isAllowed ? new[] { window } : new string[0],listWindows,string.Join("\r\n",listMessages));
				Assert.AreEqual(isAllowed ? 0 : 1,listMessages.Count,string.Join("\r\n",listMessages));
				List<string> listTexts=DataCore.GetTable("SELECT LogText FROM securitylog WHERE SecurityLogNum>"+POut.Long(_securityLogNum)).Select().Select(x => x["LogText"].ToString()!).ToList();
				CollectionAssert.AreEqual(isAllowed && logText!="" ? new[] { logText } : new string[0],listTexts);
			}
		}

		///<summary>What another page shows by a feature or by the reporting server follows the window opened from Preferences at once.</summary>
		[TestMethod]
		public void ALine_WhatOtherPagesShow_FollowsTheWindow() {
			Security.CurUser=AccessRig.NewUser("Synthetic-8",null,AccessRig.NewGroup(EnumPermType.Setup,EnumPermType.ShowFeatures));
			ScratchDb.SetPrefRaw("ShowFeatureSuperfamilies","0");
			ScratchDb.SetPrefRaw("ReportingServerCompName","");
			ScratchDb.SetPrefRaw("ReportingServerURI","");
			List<bool> listShown=new List<bool>();
			OpenPreferences(x => {
				AccessRig.Get<TreeView>(x,"treeMain").SelectedNode=AccessRig.Get<TreeView>(x,"treeMain").Nodes.Cast<TreeNode>().Single(y => y.Text=="Family - General");
				Control pageFamily=AccessRig.Get<Control>(x,"userControlFamilyGeneral");
				listShown.Add(AccessRig.Get<Control>(pageFamily,"groupBoxSuperFamily").Visible);
				AccessRig.Call(AccessRig.Get<Control>(x,"userControlOrtho"),"butShowFeatures_Click");
				listShown.Add(AccessRig.Get<Control>(pageFamily,"groupBoxSuperFamily").Visible);
				Control pageMisc=AccessRig.Get<Control>(x,"userControlMainWindowMisc");
				listShown.Add(AccessRig.Get<Control>(pageMisc,"checkAuditTrailUseReportingServer").Visible);
				AccessRig.Call(AccessRig.Get<Control>(x,"userControlEnterpriseReports"),"butReports_Click");
				listShown.Add(AccessRig.Get<Control>(pageMisc,"checkAuditTrailUseReportingServer").Visible);
			},x => {
				if(x is FormShowFeatures) {
					AccessRig.Get<OpenPmsDental.UI.CheckBox>(x,"checkSuperFam").Checked=true;
				}
				else {
					AccessRig.Get<OpenPmsDental.UI.CheckBox>(x,"checkUseReportServer").Checked=true;
					AccessRig.Get<RadioButton>(x,"radioReportServerMiddleTier").Checked=true;
					AccessRig.Get<Control>(x,"textMiddleTierURI").Text="https://reports.example.com/";
				}
				AccessRig.Call(x,"butSave_Click");
			},out List<string> listMessages);
			CollectionAssert.AreEqual(new[] { false,true,false,true },listShown,string.Join("\r\n",listMessages));
		}

		///<summary>The words staff know a setting by still find its place: the search marks the page with the line.</summary>
		[TestMethod]
		[DataRow("Passwords must be strong","Enterprise - General")]
		[DataRow("Strong passwords require special character","Enterprise - General")]
		[DataRow("Force password change if not strong","Enterprise - General")]
		[DataRow("Automatic logoff time in minutes","Enterprise - General")]
		[DataRow("Manually enter log on credentials","Enterprise - General")]
		[DataRow("Lock includes administrators","Enterprise - General")]
		[DataRow("Paysplits","Account")]
		[DataRow("Rigorous","Account")]
		[DataRow("Hide paysplits from payment window by default","Account")]
		[DataRow("Receive Reports by Service","Account")]
		[DataRow("Receive at an interval","Account")]
		[DataRow("Receive at a set time","Account")]
		[DataRow("Show all transactions since zero balance","Account")]
		[DataRow("Super Families","Family")]
		[DataRow("Patient Clone","Family")]
		[DataRow("Patient Clone","Ortho")]
		[DataRow("Use separate reporting server","Reports")]
		public void ALine_IsFoundByTheSettingsWords(string words,string node) {
			ScratchDb.SetPrefRaw("ShowFeatureEnterprise","1");
			InPreferences(x => {
				AccessRig.Get<Control>(x,"textSearch").Text=words;
				List<TreeNode> listNodes=new List<TreeNode>();
				foreach(TreeNode treeNode in AccessRig.Get<TreeView>(x,"treeMain").Nodes) {
					if(treeNode.Text==node) {
						listNodes.Add(treeNode);
					}
					if(treeNode.Text=="Enterprise - General") {
						listNodes.AddRange(treeNode.Nodes.Cast<TreeNode>().Where(y => y.Text==node));
					}
				}
				Assert.IsTrue(listNodes.Single().BackColor!=Color.Empty,words);
			});
		}

		///<summary>Clearinghouses alone has it now. Another day, with nothing changed, it wrote the time again; and turning the service off reached no other computer.</summary>
		[TestMethod]
		public void Clearinghouses_WhenReportsAreReceived_WritesOnlyAChange_AndTellsTheOthers() {
			ScratchDb.SetPrefRaw("ClaimReportReceiveInterval","0");
			ScratchDb.SetPrefRaw("ClaimReportReceiveTime","2019-03-04 09:00:00");
			ScratchDb.SetPrefRaw("ClaimReportReceivedByService","1");
			void Save(Action<FormClearinghouses> actionChange) {
				AccessRig.Run(() => {
					using FormClearinghouses formClearinghouses=new FormClearinghouses { StartPosition=FormStartPosition.Manual,Location=new Point(-4000,0),ShowInTaskbar=false };
					formClearinghouses.ShowDialog();
				},_arrayYes,form => {
					if(form is FormClearinghouses formClearinghouses) {
						actionChange(formClearinghouses);
						AccessRig.Call(formClearinghouses,"butSave_Click");
					}
				});
			}
			Assert.AreEqual(0,AccessRig.CountPrefSignals(() => Save(x => { })),"Nothing changed.");
			Assert.AreEqual("2019-03-04 09:00:00",ScratchDb.GetPrefRaw("ClaimReportReceiveTime"));
			Assert.AreEqual(1,AccessRig.CountPrefSignals(() => Save(x => AccessRig.Get<OpenPmsDental.UI.CheckBox>(x,"checkReceiveReportsService").Checked=false)),"The service turned off.");
			Assert.AreEqual("0",ScratchDb.GetPrefRaw("ClaimReportReceivedByService"));
			Save(x => AccessRig.Get<Control>(x,"textReportCheckTime").Text="10:30 AM");
			StringAssert.EndsWith(ScratchDb.GetPrefRaw("ClaimReportReceiveTime"),"10:30:00");
			Save(x => {
				AccessRig.Get<RadioButton>(x,"radioInterval").Checked=true;
				AccessRig.Get<Control>(x,"textReportCheckInterval").Text="15";
			});
			Assert.AreEqual("15",ScratchDb.GetPrefRaw("ClaimReportReceiveInterval"));
		}
		#endregion In Preferences and in their own window: Preferences has a line that opens the window (20)
	}
}
