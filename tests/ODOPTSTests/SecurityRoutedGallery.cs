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
