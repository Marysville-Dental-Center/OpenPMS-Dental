// The steps that need Security Admin and a warning (docs/port-notes/RISKY-STEPS.md; owner, 2026-12-24): each window without the permission, with the answer No and with Yes, on this run's scratch database.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class RiskyStepDbTests {
		private Userod _userodOld=new Userod();

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_userodOld=Security.CurUser;
		}

		[TestCleanup]
		public void TestCleanup() {
			Security.CurUser=_userodOld;
			PrefT.RevertPrefChanges();
		}

		private static void LogInWith(params EnumPermType[] arrayPermTypes) {
			long userGroupNum=UserGroupT.CreateUserGroup("Risky steps "+Guid.NewGuid().ToString("N").Substring(0,8));
			foreach(EnumPermType permType in arrayPermTypes) {
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=permType });
			}
			GroupPermissions.RefreshCache();
			Security.CurUser=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
		}

		private static IEnumerable<System.Windows.Forms.Button> GetButtons(Control control) {
			return control.Controls.Cast<Control>().SelectMany(x => GetButtons(x)).Concat(control.Controls.OfType<System.Windows.Forms.Button>());
		}

		///<summary>Runs the window's click, answering its question with Yes or No. Returns the texts of the boxes that opened.</summary>
		private static List<string> Click(Action action,bool isYes) {
			return WindowRig.Run(action,form => {
				System.Windows.Forms.Button? button=GetButtons(form).FirstOrDefault(x => x.Text.Replace("&","")==(isYes ? "Yes" : "No"));
				if(button==null) {//only a message
					return false;
				}
				form.BeginInvoke(new Action(() => button.PerformClick()));
				return true;
			});
		}

		private static List<string> GetLogsAfter(long securityLogNum) {
			return OpenPmsDentalBusiness.Crud.SecurityLogCrud.SelectMany("SELECT * FROM securitylog WHERE SecurityLogNum>"+securityLogNum+" AND PermType="+(int)EnumPermType.SecurityAdmin
				+" ORDER BY SecurityLogNum").Select(x => x.LogText).ToList();
		}

		private static long GetLastLog() {
			return long.Parse(DataCore.GetScalar("SELECT COALESCE(MAX(SecurityLogNum),0) FROM securitylog"));
		}

		///<summary>A step that is not done for a user without Security Admin, who is told so, nor after No; and is done after Yes. funcStep: opens the window, clicks, and says whether the step would be done.</summary>
		private static void AssertAsked(Func<bool> funcStep,EnumPermType permWindow=EnumPermType.Setup) {
			bool isDone=true;
			LogInWith(permWindow);
			List<string> listMessages=Click(() => isDone=funcStep(),isYes:true);
			Assert.IsFalse(isDone,"Without the permission.");
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],GroupPermissions.GetDesc(EnumPermType.SecurityAdmin));
			LogInWith(permWindow,EnumPermType.SecurityAdmin);
			isDone=true;
			listMessages=Click(() => isDone=funcStep(),isYes:false);
			Assert.IsFalse(isDone,"After No.");
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			Assert.IsTrue(listMessages[0].Length>80,"It says what the step does: "+listMessages[0]);
			listMessages=Click(() => isDone=funcStep(),isYes:true);
			Assert.IsTrue(isDone,"After Yes: "+string.Join(" | ",listMessages));
		}

		#region The windows
		[TestMethod]
		public void Clinics_InShowFeatures_AndInTheSetupWizard() {
			bool isOnBefore=PrefC.HasClinicsEnabled;
			AssertAsked(() => {
				using FormShowFeatures formShowFeatures=new FormShowFeatures();
				Assert.AreNotEqual(IntPtr.Zero,formShowFeatures.Handle);
				WindowRig.Call(formShowFeatures,"FormShowFeatures_Load");
				OpenPmsDental.UI.CheckBox checkBox=WindowRig.Get<OpenPmsDental.UI.CheckBox>(formShowFeatures,"checkEnableClinics");
				checkBox.Checked=!isOnBefore;
				WindowRig.Call(formShowFeatures,"checkEnableClinics_Click");
				return checkBox.Checked!=isOnBefore;
			},EnumPermType.ShowFeatures);
			AssertAsked(() => {
				using OpenPmsDental.User_Controls.SetupWizard.UserControlSetupWizFeatures userControlSetupWizFeatures=new OpenPmsDental.User_Controls.SetupWizard.UserControlSetupWizFeatures();
				WindowRig.Call(userControlSetupWizFeatures,"UserControlSetupWizFeatures_Load");
				OpenPmsDental.UI.CheckBox checkBox=WindowRig.Get<OpenPmsDental.UI.CheckBox>(userControlSetupWizFeatures,"checkNoClinics");
				checkBox.Checked=!isOnBefore;
				WindowRig.Call(userControlSetupWizFeatures,"checkNoClinics_Click");
				return checkBox.Checked!=isOnBefore;
			},EnumPermType.SetupWizard);
		}

		[TestMethod]
		public void Clinics_TurnedOnAndOff_AreLogged() {
			bool isOnBefore=PrefC.HasClinicsEnabled;
			LogInWith(EnumPermType.ShowFeatures,EnumPermType.SecurityAdmin);
			long securityLogNum=GetLastLog();
			Click(() => {
				using FormShowFeatures formShowFeatures=new FormShowFeatures();
				Assert.AreNotEqual(IntPtr.Zero,formShowFeatures.Handle);
				WindowRig.Call(formShowFeatures,"FormShowFeatures_Load");
				WindowRig.Get<OpenPmsDental.UI.CheckBox>(formShowFeatures,"checkEnableClinics").Checked=!isOnBefore;
				WindowRig.Call(formShowFeatures,"checkEnableClinics_Click");
				WindowRig.Call(formShowFeatures,"butSave_Click");
			},isYes:true);
			string easyNoClinics=DataCore.GetScalar("SELECT ValueString FROM preference WHERE PrefName='EasyNoClinics'");
			Prefs.UpdateBool(PrefName.EasyNoClinics,!isOnBefore);
			Prefs.RefreshCache();
			Assert.AreEqual(isOnBefore ? "1" : "0",easyNoClinics);
			StringAssert.Contains(GetLogsAfter(securityLogNum).Single(),"Clinics");
			Assert.AreEqual(isOnBefore,PrefC.HasClinicsEnabled);
		}

		[TestMethod]
		public void EstimatesForEarlierCompletedProcedures_InPreferences() {
			AssertAsked(() => {
				using UserControlChartProcedures userControlChartProcedures=new UserControlChartProcedures();
				OpenPmsDental.UI.CheckBox checkBox=WindowRig.Get<OpenPmsDental.UI.CheckBox>(userControlChartProcedures,"checkClaimProcsAllowEstimatesOnCompl");
				checkBox.Checked=true;
				WindowRig.Call(userControlChartProcedures,"checkClaimProcsAllowEstimatesOnCompl_Click");
				return checkBox.Checked;
			});
			PrefT.UpdateBool(PrefName.ClaimProcsAllowedToBackdate,false);
			long securityLogNum=GetLastLog();
			WindowRig.Run(() => {
				using UserControlChartProcedures userControlChartProcedures=new UserControlChartProcedures();
				userControlChartProcedures.FillChartProcedures();
				WindowRig.Get<OpenPmsDental.UI.CheckBox>(userControlChartProcedures,"checkClaimProcsAllowEstimatesOnCompl").Checked=true;
				userControlChartProcedures.SaveChartProcedures();
			});
			Assert.AreEqual(1,GetLogsAfter(securityLogNum).Count(x => x.Contains(nameof(PrefName.ClaimProcsAllowedToBackdate))));
		}

		[TestMethod]
		public void AddingPatientsBesideAnHl7Interface() {
			AssertAsked(() => {
				using FormHL7DefEdit formHL7DefEdit=new FormHL7DefEdit { HL7DefCur=new HL7Def { ShowDemographics=HL7ShowDemographics.Show } };
				System.Windows.Forms.RadioButton radioButton=WindowRig.Get<System.Windows.Forms.RadioButton>(formHL7DefEdit,"radioChangeAndAdd");
				radioButton.Checked=true;
				WindowRig.Call(formHL7DefEdit,"RadioAddPts_Click");
				return radioButton.Checked;
			});
		}

		[TestMethod]
		public void ImagesInTheDatabase_InDataPaths() {
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.LocalAtoZ);
			AssertAsked(() => {
				using FormPath formPath=new FormPath();
				System.Windows.Forms.RadioButton radioButton=WindowRig.Get<System.Windows.Forms.RadioButton>(formPath,"radioDatabaseStorage");
				radioButton.Checked=true;
				WindowRig.Call(formPath,"radioDatabaseStorage_Click");
				return radioButton.Checked;
			});
		}

		///<summary>The window itself opens with Security Admin only, so there is only the warning.</summary>
		[TestMethod]
		public void TheBackupReminder_InGlobalSecuritySettings_WarnsWhenItIsTurnedOff() {
			LogInWith(EnumPermType.SecurityAdmin);
			foreach((bool isDisabled,bool isYes,bool isLeft,int countMessages) in new[] { (true,false,false,1),(true,true,true,1),(false,false,false,0) }) {
				bool isChecked=!isLeft;
				List<string> listMessages=Click(() => {
					using FormGlobalSecurity formGlobalSecurity=new FormGlobalSecurity();
					OpenPmsDental.UI.CheckBox checkBox=WindowRig.Get<OpenPmsDental.UI.CheckBox>(formGlobalSecurity,"checkDisableBackupReminder");
					checkBox.Checked=isDisabled;
					WindowRig.Call(formGlobalSecurity,"checkDisableBackupReminder_Click");
					isChecked=checkBox.Checked;
				},isYes);
				Assert.AreEqual(isLeft,isChecked);
				Assert.AreEqual(countMessages,listMessages.Count,string.Join(" | ",listMessages));
			}
		}

		[TestMethod]
		public void DatabaseMaintenance_SpecChar_RedundantIndexes_AndWhatIsNotSafeWithReplication() {
			Patient patient=PatientT.CreatePatient(lName:"Sample",fName:"Jane");
			DataCore.NonQ("UPDATE patient SET AddrNote='\u2600 Sunny' WHERE PatNum="+patient.PatNum);
			foreach(string method in new[] { "SpecCharFix","RedundantIndexesFix" }) {
				LogInWith(EnumPermType.Setup);
				List<string> listMessages=Click(() => {
					using FormDatabaseMaintenance formDatabaseMaintenance=new FormDatabaseMaintenance();
					WindowRig.Call(formDatabaseMaintenance,method);
				},isYes:true);
				Assert.AreEqual(1,listMessages.Count,method+": "+string.Join(" | ",listMessages));
				StringAssert.Contains(listMessages[0],GroupPermissions.GetDesc(EnumPermType.SecurityAdmin));
				LogInWith(EnumPermType.Setup,EnumPermType.SecurityAdmin);
				long securityLogNum=GetLastLog();
				listMessages=Click(() => {
					using FormDatabaseMaintenance formDatabaseMaintenance=new FormDatabaseMaintenance();
					WindowRig.Call(formDatabaseMaintenance,method);
				},isYes:false);
				Assert.AreEqual(1,listMessages.Count,method+": "+string.Join(" | ",listMessages));
				Assert.IsTrue(listMessages[0].Length>80,listMessages[0]);
				Assert.AreEqual(0,GetLogsAfter(securityLogNum).Count);
			}
			StringAssert.Contains(DataCore.GetScalar("SELECT AddrNote FROM patient WHERE PatNum="+patient.PatNum),"\u2600");
			PrefT.UpdateBool(PrefName.DatabaseGlobalVariablesDontSet,false);
			AssertAsked(() => {
				using FormDatabaseMaintenance formDatabaseMaintenance=new FormDatabaseMaintenance();
				WindowRig.Call(formDatabaseMaintenance,"VerifyPermissionToRunReplicationUnsafeMethods");
				return WindowRig.Get<bool>(formDatabaseMaintenance,"_isReplicationUnsafeAllowed");
			});
			AssertAsked(() => {
				using FormDatabaseMaintenancePat formDatabaseMaintenancePat=new FormDatabaseMaintenancePat(patient.PatNum);
				WindowRig.Call(formDatabaseMaintenancePat,"VerifyPermissionToRunReplicationUnsafeMethods");
				return WindowRig.Get<bool>(formDatabaseMaintenancePat,"_isReplicationUnsafeAllowed");
			});
		}
		#endregion The windows

		///<summary>The source of every window: the permission and Yes or No, nothing typed. The exceptions: the kiosk's password, which the practice sets itself, and one's own before it is changed.</summary>
		[TestMethod]
		public void EveryRiskyStep_AsksForThePermissionAndAnAnswer() {
			string? root=AppContext.BaseDirectory;
			while(root!=null && !File.Exists(Path.Combine(root,"OpenDental.Local.slnf"))) {
				root=Path.GetDirectoryName(root);
			}
			Assert.IsNotNull(root);
			List<string> listProblems=new List<string>();
			foreach(string project in new[] { "OpenPmsDental","WpfControlsOD","OpenPmsDentalBusiness","CodeBase","CentralManager" }) {
				foreach(string file in Directory.GetFiles(Path.Combine(root!,project),"*.cs",SearchOption.AllDirectories).Where(x => !x.Contains(@"\obj\") && !x.Contains(@"\bin\"))) {
					string name=Path.GetFileName(file);
					string code=File.ReadAllText(file);
					MatchCollection matchCollection=Regex.Matches(code,@"StringResult(\.\w+\([^()]*\))*\s*(==|!=)\s*""([^""]+)""|StringResult(\.\w+\([^()]*\))*\.(Equals|CompareTo)\(\s*""([^""]+)""|"
						+@"""([^""]+)""\s*(==|!=)\s*\w+\.StringResult");
					if(name!="FormSheetImport.cs") {//the X that checks a box of a form
						listProblems.AddRange(matchCollection.Select(x => name+", character "+x.Index));
					}
					if(name!="FormTerminal.cs" && name!="SecurityL.cs") {//SecurityL: one's own password, before a new one (owner, 2026-12-25)
						listProblems.AddRange(Regex.Matches(code,@"(new InputBox\(|LabelText\s*=)[^;]*password",RegexOptions.IgnoreCase).Select(x => name+" asks, character "+x.Index));
					}
				}
			}
			Assert.AreEqual("",string.Join("\r\n",listProblems));
		}
	}
}
