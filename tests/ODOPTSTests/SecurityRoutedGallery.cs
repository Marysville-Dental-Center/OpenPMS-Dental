// MA-ROUTE-SECURITY (docs/port-notes/MA-ROUTE-SECURITY.md): the pictures the owner reviews, G-ROUTE-SECURITY: what looks different once users are saved through the OpenPMS API. Oryx User
// Settings as it is and as it is then (its password is stored and never answered), at 100% and at 150%, by the program's own zoom.
// Opt-in: OPMS_ROUTE_SECURITY_GALLERY names the folder of the pictures; "before" and "after" are made in it. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace ODOPTSTests {
	[TestClass]
	public class SecurityRoutedGallery {
		public const string VARIABLE_FOLDER="OPMS_ROUTE_SECURITY_GALLERY";

		///<summary>G-BADGE-PASSWORD: the window for a password that must be changed after signing in with a badge alone, whatever is routed.</summary>
		[TestMethod]
		public void PasswordAfterABadge() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			ScratchDb.Begin();
			foreach(bool isAfter in new[] { false,true }) {
				string folderNow=Path.Combine(folder,isAfter ? "after" : "before");
				Directory.CreateDirectory(folderNow);
				foreach(int percent in new[] { 100,150 }) {
					AccessRig.Run(() => {
						using FormUserPassword formUserPassword=new FormUserPassword(false,"Jane Example",isPasswordReset:!isAfter) { IsAfterBadge=isAfter,StartPosition=FormStartPosition.Manual,
							Location=new Point(-4000,0),ShowInTaskbar=false };
						formUserPassword.GetLayoutManager().ZoomTest=percent;
						formUserPassword.ShowDialog();
					},actionWindow:form => {
						Application.DoEvents();
						Control panelClient=((FormODBase)form).PanelClient;
						using Bitmap bitmap=new Bitmap(panelClient.Width,panelClient.Height);
						panelClient.DrawToBitmap(bitmap,new Rectangle(Point.Empty,panelClient.Size));
						bitmap.Save(Path.Combine(folderNow,"2-password-after-a-badge-"+percent+".png"),ImageFormat.Png);
					});
					Assert.IsTrue(File.Exists(Path.Combine(folderNow,"2-password-after-a-badge-"+percent+".png")));
				}
			}
		}

		///<summary>G-ADD-USER: Add User for somebody without Security Admin who is restricted to a clinic, and one's own password in Edit User. The program as it was built makes one half: OPMS_ROUTE_SECURITY_STAGE says
		///"before" or "after".</summary>
		[TestMethod]
		public void AddUserAndOwnPassword() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			string stage=Environment.GetEnvironmentVariable("OPMS_ROUTE_SECURITY_STAGE")??"";
			if(folder=="" || stage=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures, OPMS_ROUTE_SECURITY_STAGE the half.");
			}
			ScratchDb.Begin();
			folder=Path.Combine(folder,stage);
			Directory.CreateDirectory(folder);
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"),(PrefName.DefaultUserGroup,AccessRig.NewGroup().ToString()));
			Clinic clinic=UnitTestsCore.ClinicT.CreateClinic("Example Clinic North");
			UnitTestsCore.ClinicT.CreateClinic("Example Clinic South");
			UnitTestsCore.ProviderT.CreateProvider("DrEx","Pat","Example");
			Clinics.RefreshCache();
			Providers.RefreshCache();
			void Draw(Form form,string name,int percent) {
				Application.DoEvents();
				Control panelClient=((FormODBase)form).PanelClient;
				using Bitmap bitmap=new Bitmap(panelClient.Width,panelClient.Height);
				panelClient.DrawToBitmap(bitmap,new Rectangle(Point.Empty,panelClient.Size));
				bitmap.Save(Path.Combine(folder,name+"-"+percent+".png"),ImageFormat.Png);
			}
			foreach(int percent in new[] { 100,150 }) {
				Security.CurUser=AccessRig.NewUser("Synthetic-1",x => {
					x.ClinicIsRestricted=true;
					x.ClinicNum=clinic.ClinicNum;
				},AccessRig.NewGroup(EnumPermType.AddNewUser));
				UserClinics.Sync(new System.Collections.Generic.List<UserClinic> { new UserClinic(clinic.ClinicNum,Security.CurUser.UserNum) },Security.CurUser.UserNum);
				UserClinics.RefreshCache();
				AccessRig.Run(() => {
					using FormUserEdit formUserEdit=new FormUserEdit(new Userod(),isFromAddUser:true) { IsNew=true,StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false };
					formUserEdit.GetLayoutManager().ZoomTest=percent;
					formUserEdit.ShowDialog();
				},actionWindow:form => {
					Draw(form,"3-add-user",percent);
					AccessRig.Get<OpenPmsDental.UI.TabControl>(form,"tabControl1").SelectedIndex=1;
					Draw(form,"4-add-user-clinics",percent);
				});
				AccessRig.Run(() => {//as Edit User opens it, before without the box for the present password
					using FormUserPassword formUserPassword=new FormUserPassword(false,"Jane Example") { IsInSecurityWindow=stage=="before",StartPosition=FormStartPosition.Manual,Location=new Point(-4000,0),
						ShowInTaskbar=false };
					formUserPassword.GetLayoutManager().ZoomTest=percent;
					formUserPassword.ShowDialog();
				},actionWindow:form => Draw(form,"5-own-password-in-edit-user",percent));
			}
			Assert.IsTrue(File.Exists(Path.Combine(folder,"5-own-password-in-edit-user-150.png")));
		}

		///<summary>G-NO-PASSWORDS: Edit User, Edit Provider, Student Edit and Global Security Settings as they are and with Windows accounts only.</summary>
		[TestMethod]
		public void NoPasswords() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			ScratchDb.Begin();
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyHideDentalSchools,"0"),(PrefName.DomainLoginEnabled,"1"));
			SchoolClasses.Insert(new SchoolClass { GradYear=2032,Descript="Example Class" });
			SchoolClasses.RefreshCache();
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin,EnumPermType.Setup));
			Userod userod=AccessRig.NewUser("Synthetic-1");
			try {
				foreach(bool isAfter in new[] { false,true }) {
					DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => isAfter;
					string folderNow=Path.Combine(folder,isAfter ? "after" : "before");
					Directory.CreateDirectory(folderNow);
					foreach(int percent in new[] { 100,150 }) {
						void Draw(Func<FormODBase> funcMake,string name,Action<Form>? action=null) {
							string path=Path.Combine(folderNow,name+"-"+percent+".png");
							AccessRig.Run(() => {
								using FormODBase formODBase=funcMake();
								formODBase.StartPosition=FormStartPosition.Manual;
								formODBase.Location=new Point(-6000,0);
								formODBase.ShowInTaskbar=false;
								formODBase.GetLayoutManager().ZoomTest=percent;
								formODBase.ShowDialog();
							},actionWindow:form => {
								action?.Invoke(form);
								Application.DoEvents();
								Control panelClient=((FormODBase)form).PanelClient;
								using Bitmap bitmap=new Bitmap(panelClient.Width,panelClient.Height);
								panelClient.DrawToBitmap(bitmap,new Rectangle(Point.Empty,panelClient.Size));
								bitmap.Save(path,ImageFormat.Png);
							});
							Assert.IsTrue(File.Exists(path),path);
						}
						Draw(() => new FormUserEdit(userod),"6-edit-user");
						Draw(() => new FormGlobalSecurity(),"9-global-security-settings");
						Draw(() => new FormProvStudentEdit { ProviderStudent=new Provider { IsNew=true,FName="Sam",LName="Student" } },"7-student-edit");
						Draw(() => new FormProvEdit { ProviderCur=new Provider { IsNew=true,IsInstructor=true,FName="Ira",LName="Instructor" },IsNew=true },"8-edit-provider-dental-schools",form => {
							OpenPmsDental.UI.TabControl tabControl=AccessRig.Get<OpenPmsDental.UI.TabControl>(form,"tabControlProvider");
							tabControl.SelectedTab=AccessRig.Get<OpenPmsDental.UI.TabPage>(form,"tabDentalSchools");
						});
					}
				}
			}
			finally {
				DomainLogin.FuncIsWindowsAccountsOnlyOverride=null;
			}
		}

		[TestMethod]
		public void OryxUserSettings() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the G-ROUTE-SECURITY pictures.");
			}
			ScratchDb.Begin();
			Userod userodWas=Security.CurUser;
			Security.CurUser=AccessRig.NewUser();
			long programNum=Programs.GetCur(ProgramName.Oryx).ProgramNum;
			UserOdPrefs.Insert(new UserOdPref { UserNum=Security.CurUser.UserNum,Fkey=programNum,FkeyType=UserOdFkeyType.ProgramUserName,ValueString="jane.example" });
			Secrets.Encrypt("Synthetic-1",out string passwordEncrypted);
			UserOdPrefs.Insert(new UserOdPref { UserNum=Security.CurUser.UserNum,Fkey=programNum,FkeyType=UserOdFkeyType.ProgramPassword,ValueString=passwordEncrypted });
			UserOdPrefs.RefreshCache();
			try {
				foreach(bool isRouted in new[] { false,true }) {
					ApiRouting.FuncIsRoutedOverride=x => isRouted && x==ApiArea.Security;
					string folderNow=Path.Combine(folder,isRouted ? "after" : "before");
					Directory.CreateDirectory(folderNow);
					foreach(int percent in new[] { 100,150 }) {
						string problem="The window was not shown.";
						AccessRig.Run(() => {
							using FormOryxUserSettings formOryxUserSettings=new FormOryxUserSettings { StartPosition=FormStartPosition.Manual,Location=new Point(-4000,0),ShowInTaskbar=false };
							formOryxUserSettings.GetLayoutManager().ZoomTest=percent;
							formOryxUserSettings.ShowDialog();
						},actionWindow:form => {
							Application.DoEvents();
							Control panelClient=((FormODBase)form).PanelClient;//without the frame, which the program paints itself
							using Bitmap bitmap=new Bitmap(panelClient.Width,panelClient.Height);
							panelClient.DrawToBitmap(bitmap,new Rectangle(Point.Empty,panelClient.Size));
							bitmap.Save(Path.Combine(folderNow,"1-oryx-user-settings-"+percent+".png"),ImageFormat.Png);
							problem="";
						});
						Assert.AreEqual("",problem);
					}
				}
			}
			finally {
				ApiRouting.FuncIsRoutedOverride=x => false;
				Security.CurUser=userodWas;
			}
		}
	}
}
