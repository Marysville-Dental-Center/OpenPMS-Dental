// RULES-B (docs/specs/inventory-answers.md, section 2; docs/port-notes/RULES-B.md): Scheduled Processes (B1), X-Charge's Auth Key (B3), XDR setup (B4)
// and the deletable definitions (B11), on this run's scratch database with made-up rows. Windows are built in memory and never shown.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalTests;
using UnitTestsCore;

namespace ODOPTSTests {
	[TestClass]
	public class RulesBSetupTests {
		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			Cache.Refresh(InvalidType.Programs,InvalidType.Defs);
		}

		private static long Count(string tableAndWhere) {
			return PIn.Long(SetupBugKit.Scalar("SELECT COUNT(*) FROM "+tableAndWhere));
		}

		#region Scheduled Processes (B1)
		private static ScheduledProcess NewScheduledProcess() {
			ScheduledProcess scheduledProcess=new ScheduledProcess { ScheduledAction=ScheduledActionEnum.RecallSync,FrequencyToRun=FrequencyToRunEnum.Daily,
				TimeToRun=new DateTime(2026,1,1,5,0,0) };
			ScheduledProcesses.Insert(scheduledProcess);
			return scheduledProcess;
		}

		[TestMethod]
		public void ScheduledProcess_WithoutSetup_IsOnlyShown() {
			DataCore.NonQ("DELETE FROM scheduledprocess");
			ScheduledProcess scheduledProcess=NewScheduledProcess();
			using TestUser testUser=new TestUser();
			foreach(string method in new[] { "butSave_Click","butDeleteSchedProc_Click" }) {
				Assert.AreEqual(BoxStop.NotAuthorized,BoxlessWindow.Run(() => {
					using FormScheduledProcessesEdit formEdit=new FormScheduledProcessesEdit(scheduledProcess.Copy());
					Assert.AreNotEqual(IntPtr.Zero,formEdit.Handle);
					BoxlessWindow.Call(formEdit,"FormScheduledProcessesEdit_Load");
					Assert.IsFalse(BoxlessWindow.Get<Control>(formEdit,"butSave").Enabled);
					Assert.IsFalse(BoxlessWindow.Get<Control>(formEdit,"butDeleteSchedProc").Enabled);
					Assert.AreNotEqual("",BoxlessWindow.Get<Control>(formEdit,"textTimeToRun").Text,"The time still shows.");
					//Someone else signed in while the window was open: the buttons ask again.
					BoxlessWindow.Get<Control>(formEdit,"textTimeToRun").Text="6:00 AM";
					BoxlessWindow.Call(formEdit,method);
				}),method);
			}
			Assert.AreEqual(5,ScheduledProcesses.Refresh().Single().TimeToRun.Hour);
		}

		[TestMethod]
		public void ScheduledProcess_WithSetup_IsAddedAndChanged() {
			DataCore.NonQ("DELETE FROM scheduledprocess");
			using TestUser testUser=new TestUser(EnumPermType.Setup);
			void Save(ScheduledProcess scheduledProcess,string time) {
				Assert.AreEqual(BoxStop.None,BoxlessWindow.Run(() => {
					using FormScheduledProcessesEdit formEdit=new FormScheduledProcessesEdit(scheduledProcess);
					Assert.AreNotEqual(IntPtr.Zero,formEdit.Handle);
					BoxlessWindow.Call(formEdit,"FormScheduledProcessesEdit_Load");
					Assert.IsTrue(BoxlessWindow.Get<Control>(formEdit,"butDeleteSchedProc").Enabled);
					BoxlessWindow.Get<OpenPmsDental.UI.ComboBox>(formEdit,"comboScheduledAction").SetSelected(0);
					BoxlessWindow.Get<OpenPmsDental.UI.ComboBox>(formEdit,"comboFrequency").SetSelected(0);
					BoxlessWindow.Get<Control>(formEdit,"textTimeToRun").Text=time;
					BoxlessWindow.Call(formEdit,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formEdit.DialogResult);
				}));
			}
			Save(new ScheduledProcess { IsNew=true },"5:00 AM");
			ScheduledProcess scheduledProcess=ScheduledProcesses.Refresh().Single();
			Save(scheduledProcess,"6:00 AM");
			Assert.AreEqual(6,ScheduledProcesses.Refresh().Single().TimeToRun.Hour);
		}

		///<summary>The five boxes of the list window, which it writes when it closes, are part of what the processes do.</summary>
		[TestMethod]
		public void ScheduledProcessesList_WithoutSetup_WritesNoBoxOnClosing() {
			bool isAnnualMax=PrefC.GetBool(PrefName.InsBatchVerifyCheckAnnualMax);
			void ToggleAndClose() {
				Assert.AreEqual(BoxStop.None,BoxlessWindow.Run(() => {
					using FormScheduledProcesses formScheduledProcesses=new FormScheduledProcesses();
					Assert.AreNotEqual(IntPtr.Zero,formScheduledProcesses.Handle);
					BoxlessWindow.Call(formScheduledProcesses,"FormScheduledProcesses_Load");
					bool isSetup=Security.IsAuthorized(EnumPermType.Setup,true);
					foreach(string name in new[] { "butAdd","checkCheckAnnualMax","checkCheckDeductable","checkChangeEffectiveDates" }) {
						Assert.AreEqual(isSetup,BoxlessWindow.Get<Control>(formScheduledProcesses,name).Enabled,name);
					}
					OpenPmsDental.UI.CheckBox checkBox=BoxlessWindow.Get<OpenPmsDental.UI.CheckBox>(formScheduledProcesses,"checkCheckAnnualMax");
					checkBox.Checked=!checkBox.Checked;
					BoxlessWindow.Call(formScheduledProcesses,"FormScheduledProcesses_FormClosing");
				}));
				Prefs.RefreshCache();
			}
			using(TestUser testUser=new TestUser()) {
				ToggleAndClose();
				Assert.AreEqual(isAnnualMax,PrefC.GetBool(PrefName.InsBatchVerifyCheckAnnualMax));
			}
			using(TestUser testUser=new TestUser(EnumPermType.Setup)) {
				ToggleAndClose();
				Assert.AreEqual(!isAnnualMax,PrefC.GetBool(PrefName.InsBatchVerifyCheckAnnualMax));
			}
			Prefs.UpdateBool(PrefName.InsBatchVerifyCheckAnnualMax,isAnnualMax);
			Prefs.RefreshCache();
		}
		#endregion Scheduled Processes

		#region X-Charge's Auth Key (B3)
		private const string KEY_OLD="0123456789abcdef0123456789ABCDEF";
		private const string KEY_NEW="FEDCBA9876543210fedcba9876543210";

		///<summary>Opens X-Charge setup, types a key when one is given, and saves. The link is not enabled, so nothing else is asked.</summary>
		private static void SaveXCharge(string? authKeyNew,Action<TextBox>? actionCheck=null) {
			BoxStop boxStop=BoxlessWindow.Run(() => {
				using FormXchargeSetup formXchargeSetup=new FormXchargeSetup();
				Assert.AreNotEqual(IntPtr.Zero,formXchargeSetup.Handle);
				BoxlessWindow.Call(formXchargeSetup,"FormXchargeSetup_Load");
				TextBox textAuthKey=BoxlessWindow.Get<TextBox>(formXchargeSetup,"textAuthKey");
				actionCheck?.Invoke(textAuthKey);
				if(authKeyNew!=null) {
					textAuthKey.Text=authKeyNew;
				}
				BoxlessWindow.Call(formXchargeSetup,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formXchargeSetup.DialogResult);
			});
			//A changed key ends at the message that its copy could not be sent to the OpenPMS API, which a test has none of: everything is saved by then.
			Assert.AreEqual(authKeyNew==null ? BoxStop.None : BoxStop.OtherBox,boxStop);
			ProgramProperties.RefreshCache();
		}

		[TestMethod]
		public void XChargeAuthKey_IsHighSecurity_AlsoBeforeItsRowIsMarked() {
			long programNum=Programs.GetProgramNum(ProgramName.Xcharge);
			string where="programproperty WHERE ProgramNum="+POut.Long(programNum)+" AND PropertyDesc='AuthKey' AND ClinicNum=0";
			string whereLog="securitylog WHERE PermType="+(int)EnumPermType.ManageHighSecurityProgProperties+" AND FKey="+POut.Long(programNum);
			DataCore.NonQ("UPDATE program SET Enabled=0 WHERE ProgramNum="+POut.Long(programNum));
			//As Open Dental stored it: plain, not masked, not high security.
			DataCore.NonQ("UPDATE programproperty SET PropertyValue='"+KEY_OLD+"',IsMasked=0,IsHighSecurity=0 WHERE ProgramNum="+POut.Long(programNum)
				+" AND PropertyDesc='AuthKey' AND ClinicNum=0");
			Cache.Refresh(InvalidType.Programs);
			long countLogs=Count(whereLog);
			using(TestUser testUser=new TestUser(EnumPermType.Setup)) {
				SaveXCharge(null,textAuthKey => {
					Assert.IsTrue(textAuthKey.ReadOnly,"Not the permission: the key cannot be typed over.");
					Assert.IsTrue(textAuthKey.UseSystemPasswordChar,"Nor read.");
				});
			}
			Assert.AreEqual(1,Count(where+" AND IsHighSecurity=1 AND IsMasked=1"),"Marked when it is next saved.");
			Assert.AreEqual(countLogs,Count(whereLog),"The same key: no change to log, nor is an empty password.");
			using(TestUser testUser=new TestUser(EnumPermType.Setup,EnumPermType.ManageHighSecurityProgProperties)) {
				SaveXCharge(KEY_NEW,textAuthKey => {
					Assert.IsFalse(textAuthKey.ReadOnly);
					Assert.AreEqual(KEY_OLD,textAuthKey.Text);
				});
			}
			string stored=SetupBugKit.Scalar("SELECT PropertyValue FROM "+where);
			Assert.AreNotEqual(KEY_NEW,stored);
			Assert.AreEqual(KEY_NEW,OpenPmsDentalBusiness.VendorDirect.SecretValue.ReadOrBlank(stored,OpenPmsDentalBusiness.VendorDirect.LegacyPolicy.AcceptPlaintext));
			Assert.AreEqual(countLogs+1,Count(whereLog));
			string logText=SetupBugKit.Scalar("SELECT LogText FROM "+whereLog+" ORDER BY SecurityLogNum DESC LIMIT 1");
			StringAssert.EndsWith(logText,"'s AuthKey was altered.");
			DataCore.NonQ("UPDATE programproperty SET PropertyValue='' WHERE ProgramNum="+POut.Long(programNum)+" AND PropertyDesc='AuthKey'");
			Cache.Refresh(InvalidType.Programs);
		}

		///<summary>The user name and password of the X-Charge client stay as they were for a user without the permission: only the Auth Key was decided.</summary>
		[TestMethod]
		public void XChargePassword_StaysOpen_WhenOnlyTheAuthKeyIsHighSecurity() {
			long programNum=Programs.GetProgramNum(ProgramName.Xcharge);
			DataCore.NonQ("UPDATE programproperty SET IsHighSecurity=(PropertyDesc='AuthKey') WHERE ProgramNum="+POut.Long(programNum));
			Cache.Refresh(InvalidType.Programs);
			using TestUser testUser=new TestUser(EnumPermType.Setup);
			Assert.AreEqual(BoxStop.None,BoxlessWindow.Run(() => {
				using FormXchargeSetup formXchargeSetup=new FormXchargeSetup();
				Assert.AreNotEqual(IntPtr.Zero,formXchargeSetup.Handle);
				BoxlessWindow.Call(formXchargeSetup,"FormXchargeSetup_Load");
				Assert.IsFalse(BoxlessWindow.Get<TextBox>(formXchargeSetup,"textPassword").ReadOnly);
				Assert.IsTrue(BoxlessWindow.Get<TextBox>(formXchargeSetup,"textAuthKey").ReadOnly);
			}));
		}
		#endregion X-Charge's Auth Key

		#region XDR setup (B4)
		private const string LOCATION_ID="Location ID";

		private static void SetLocationId(long programNum,long clinicNum,string locationId) {
			DataCore.NonQ("DELETE FROM programproperty WHERE ProgramNum="+POut.Long(programNum)+" AND PropertyDesc='"+LOCATION_ID+"' AND ClinicNum="+POut.Long(clinicNum));
			ProgramProperties.Insert(new ProgramProperty { ProgramNum=programNum,PropertyDesc=LOCATION_ID,PropertyValue=locationId,ComputerName="",ClinicNum=clinicNum });
		}

		private static string GetLocationId(long programNum,long clinicNum) {
			return SetupBugKit.Scalar("SELECT GROUP_CONCAT(PropertyValue) FROM programproperty WHERE ProgramNum="+POut.Long(programNum)+" AND PropertyDesc='"
				+LOCATION_ID+"' AND ClinicNum="+POut.Long(clinicNum));
		}

		[TestMethod]
		public void XdrSetup_RestrictedUser_ChangesOnlyTheirClinic() {
			long programNum=Programs.GetProgramNum(ProgramName.XDR);
			long clinicNumWas=Clinics.ClinicNum;
			string prefClinicsOld=ScratchDb.GetPrefRaw("EasyNoClinics");
			ScratchDb.SetPrefRaw("EasyNoClinics","0");
			Clinic clinicOwn=ClinicT.CreateClinic(SetupBugKit.NewName("Own "));
			Clinic clinicOther=ClinicT.CreateClinic(SetupBugKit.NewName("Other "));
			Clinic clinicNew=ClinicT.CreateClinic(SetupBugKit.NewName("New "));
			Clinics.RefreshCache();
			SetLocationId(programNum,0,"SHARED");
			SetLocationId(programNum,clinicOwn.ClinicNum,"SHARED");
			SetLocationId(programNum,clinicOther.ClinicNum,"SHARED");
			ProgramProperties.RefreshCache();
			try {
				using(TestUser testUser=new TestUser(EnumPermType.Setup)) {
					testUser.Userod.ClinicIsRestricted=true;
					testUser.Userod.ClinicNum=clinicOwn.ClinicNum;
					UserClinics.Insert(new UserClinic(clinicOwn.ClinicNum,testUser.Userod.UserNum));
					UserClinics.Insert(new UserClinic(clinicNew.ClinicNum,testUser.Userod.UserNum));
					UserClinics.RefreshCache();
					Assert.AreEqual(BoxStop.None,BoxlessWindow.Run(() => {
						Clinics.SetClinicNum(clinicOwn.ClinicNum);
						using FormXDRSetup formXDRSetup=new FormXDRSetup();
						Assert.AreNotEqual(IntPtr.Zero,formXDRSetup.Handle);
						BoxlessWindow.Call(formXDRSetup,"FormXDRSetup_Load");
						CollectionAssert.AreEquivalent(new[] { clinicOwn.ClinicNum,clinicNew.ClinicNum },BoxlessWindow.Get<List<long>>(formXDRSetup,"_listClinicNumsUser"));
						OpenPmsDental.UI.ComboBox comboClinic=BoxlessWindow.Get<OpenPmsDental.UI.ComboBox>(formXDRSetup,"comboClinic");
						Assert.AreEqual(2,comboClinic.Items.Count,"No Headquarters.");
						Assert.AreEqual(clinicOwn.Abbr,comboClinic.GetStringSelectedItems());
						BoxlessWindow.Get<Control>(formXDRSetup,"textLocationID").Text="OWN";
						//Headquarters changed at another computer meanwhile: Save does not put the old value back.
						DataCore.NonQ("UPDATE programproperty SET PropertyValue='HQNEW' WHERE ProgramNum="+POut.Long(programNum)+" AND PropertyDesc='"+LOCATION_ID
							+"' AND ClinicNum=0");
						ProgramProperties.RefreshCache();
						BoxlessWindow.Call(formXDRSetup,"butSave_Click");
						Assert.AreEqual(DialogResult.OK,formXDRSetup.DialogResult);
					}));
					Assert.AreEqual("OWN",GetLocationId(programNum,clinicOwn.ClinicNum));
					Assert.AreEqual("HQNEW",GetLocationId(programNum,0));
					Assert.AreEqual("SHARED",GetLocationId(programNum,clinicOther.ClinicNum));
					//A clinic of theirs without a location ID yet: the window shows the Headquarters value for it.
					ProgramProperties.RefreshCache();
					Assert.AreEqual(BoxStop.None,BoxlessWindow.Run(() => {
						Clinics.SetClinicNum(clinicNew.ClinicNum);
						using FormXDRSetup formXDRSetup=new FormXDRSetup();
						Assert.AreNotEqual(IntPtr.Zero,formXDRSetup.Handle);
						BoxlessWindow.Call(formXDRSetup,"FormXDRSetup_Load");
						Assert.AreEqual("HQNEW",BoxlessWindow.Get<Control>(formXDRSetup,"textLocationID").Text);
					}));
				}
				//A user who is not restricted still sees Headquarters, first.
				using(TestUser testUser=new TestUser(EnumPermType.Setup)) {
					Assert.AreEqual(BoxStop.None,BoxlessWindow.Run(() => {
						Clinics.SetClinicNum(0);
						using FormXDRSetup formXDRSetup=new FormXDRSetup();
						Assert.AreNotEqual(IntPtr.Zero,formXDRSetup.Handle);
						BoxlessWindow.Call(formXDRSetup,"FormXDRSetup_Load");
						Assert.AreEqual(0,BoxlessWindow.Get<List<long>>(formXDRSetup,"_listClinicNumsUser")[0]);
						Assert.AreEqual(0,BoxlessWindow.Get<long>(formXDRSetup,"_clinicNum"));
						BoxlessWindow.Get<Control>(formXDRSetup,"textLocationID").Text="HQ2";
						BoxlessWindow.Call(formXDRSetup,"butSave_Click");
					}));
					Assert.AreEqual("HQ2",GetLocationId(programNum,0));
				}
			}
			finally {
				Clinics.SetClinicNum(clinicNumWas);
				DataCore.NonQ("DELETE FROM programproperty WHERE ProgramNum="+POut.Long(programNum)+" AND ClinicNum<>0");
				DataCore.NonQ("DELETE FROM clinic WHERE ClinicNum IN("+POut.Long(clinicOwn.ClinicNum)+","+POut.Long(clinicOther.ClinicNum)+","+POut.Long(clinicNew.ClinicNum)+")");
				SetLocationId(programNum,0,"");
				ScratchDb.SetPrefRaw("EasyNoClinics",prefClinicsOld??"1");
				Cache.Refresh(InvalidType.Programs,InvalidType.ToolButsAndMounts,InvalidType.UserClinics,InvalidType.Providers);
				Clinics.RefreshCache();
			}
		}
		#endregion XDR setup

		#region Definitions (B11)
		[TestMethod]
		public void UnusedDefinition_IsDeleted_AndOneInUseIsRefused() {
			(DefCat Category,Action<long> ActionUse,string Undo)[] arrayCases={
				(DefCat.AutoDeposit,x => OpenPmsDentalBusiness.Crud.DepositCrud.Insert(new Deposit { DateDeposit=new DateTime(2026,1,1),Amount=1,Memo="rulesb",Batch="",
					BankAccountInfo="",DepositAccountNum=x }),"DELETE FROM deposit WHERE Memo='rulesb'"),
				(DefCat.TaskCategories,x => OpenPmsDentalBusiness.Crud.TaskCrud.Insert(new Task { Descript="rulesb",Category=x }),"DELETE FROM task WHERE Descript='rulesb'"),
				(DefCat.OperatoryTypes,x => OpenPmsDentalBusiness.Crud.OperatoryCrud.Insert(new Operatory { OpName="rulesb",Abbrev="rb",OperatoryType=x }),
					"DELETE FROM operatory WHERE OpName='rulesb'"),
			};
			foreach((DefCat category,Action<long> actionUse,string undo) in arrayCases) {
				Assert.IsTrue(DefL.GetOptionsForDefCats(new List<DefCat> { category }).Single(x => x.DefCat==category).CanDelete,category+": its window shows Delete.");
				long order=100;
				Def NewDef() {
					Def def=new Def { Category=category,ItemName=SetupBugKit.NewName("D "),ItemValue="",ItemOrder=(int)order++ };
					Defs.Insert(def);
					return def;
				}
				Def defUsed=NewDef();
				Def defUnused=NewDef();
				Def defAfter=NewDef();
				actionUse(defUsed.DefNum);
				try {
					ApplicationException exception=Assert.ThrowsExactly<ApplicationException>(() => Defs.Delete(defUsed),category.ToString());
					StringAssert.Contains(exception.Message,"in use");
					Assert.AreEqual(1,Count("definition WHERE DefNum="+defUsed.DefNum));
					Defs.Delete(defUnused);
					Assert.AreEqual(0,Count("definition WHERE DefNum="+defUnused.DefNum),category.ToString());
					Assert.AreEqual(1,Count("definition WHERE DefNum="+defAfter.DefNum+" AND ItemOrder="+(defAfter.ItemOrder-1)));
				}
				finally {
					DataCore.NonQ(undo);
				}
				Defs.Delete(defUsed);//no longer in use
				Assert.AreEqual(0,Count("definition WHERE DefNum="+defUsed.DefNum),category.ToString());
				Defs.Delete(defAfter);
			}
			Cache.Refresh(InvalidType.Defs);
		}
		#endregion Definitions
	}
}
