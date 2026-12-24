// THREE-SETTINGS (docs/specs/settings-made-to-work.md; docs/port-notes/THREE-SETTINGS.md): the gallery the owner reviews, G-THREE-SETTINGS. Built as the other galleries build
// windows (WindowBuilder: the designer's controls, no database) and drawn at 100% and 150%:
// - Preferences, Family - General: the box of the text that confirms an opt-out, before (its old words, never greyed), after (greyed, as every practice sees it now) and served
//   (once the OpenPMS API sends the text).
// - Preferences, Account - Payments: before (the box of signed payment plans as PDF) and after (hidden, the rows below moved up). The before is the after with the box shown and
//   the rows moved back: nothing else changed.
// - The main window's title, for a patient with a site: before, and after with the box on and off. Windows draws a title bar itself, so these are drawn here with its text.
// Opt-in: OPMS_THREE_SETTINGS_GALLERY names the folder; it gets before\ and after\, for tools\New-UiGallery.ps1. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ThreeSettingsGallery {
		public const string VARIABLE_FOLDER="OPMS_THREE_SETTINGS_GALLERY";
		private const string FAMILY="OpenPmsDental.UserControlFamilyGeneral";
		private const string PAYMENTS="OpenPmsDental.UserControlAccountPayments";

		[TestMethod]
		public void Gallery_ThreeSettings_BeforeAndAfter() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the THREE-SETTINGS gallery.");
			}
			Directory.CreateDirectory(Path.Combine(folder!,"before"));
			Directory.CreateDirectory(Path.Combine(folder!,"after"));
			int countPictures=0;
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				List<ScanType> listScanTypes=WindowBuilder.GetScanTypes();
				foreach(float scale in new[] { 1f,1.5f }) {
					string size="-"+(int)Math.Round(scale*100)+".png";
					foreach((string window,string state,string file) in new[] {
						(FAMILY,"before",@"before\1-family-general"),(FAMILY,"after",@"after\1-family-general"),(FAMILY,"served",@"after\2-family-general-once-the-api-sends-it"),
						(PAYMENTS,"before",@"before\3-account-payments"),(PAYMENTS,"after",@"after\3-account-payments") })
					{
						Draw(listScanTypes.Single(x => x.WindowKey==window),state,scale,Path.Combine(folder!,file+size));
						countPictures++;
					}
					string site=PatientL.GetTitleSite(isBoxOn:true,isPublicHealthOn:true,"Example School");
					const string TITLE="Open PMS - Dental {Synthetic} - Example, Jane - 1201";
					DrawTitle(TITLE+site,scale,Path.Combine(folder!,@"before\4-title-box-off"+size));//the site showed whatever the box said
					DrawTitle(TITLE+PatientL.GetTitleSite(isBoxOn:false,isPublicHealthOn:true,"Example School"),scale,Path.Combine(folder!,@"after\4-title-box-off"+size));
					DrawTitle(TITLE+site,scale,Path.Combine(folder!,@"before\5-title-box-on"+size));
					DrawTitle(TITLE+site,scale,Path.Combine(folder!,@"after\5-title-box-on"+size));
					countPictures+=4;
				}
			},TimeSpan.FromMinutes(10));
			Assert.AreEqual(18,countPictures);
		}

		private static void Draw(ScanType scanType,string state,float scale,string path) {
			using BuiltWindow builtWindow=WindowBuilder.Build(scanType);
			Control root=builtWindow.Root;
			if(scale!=1f) {
				builtWindow.LayOutAt(scale);
			}
			FitGallery.SettleAfterHandles(builtWindow);
			if(scale!=1f) {
				GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
			}
			DesignSheetWindows.CreateHandles(root);
			if(scanType.WindowKey==FAMILY) {
				Control checkBox=Find(root,"checkDoSendOptOutText");
				checkBox.Enabled=state!="after";
				if(state=="before") {
					checkBox.Text="Send opt-out msg when changing 'Text OK' status from 'Yes' to 'No'";
				}
			}
			else if(state=="before") {
				int row=(int)Math.Round(24*scale);
				Control checkBox=Find(root,"checkPayPlanSaveSignedPdf");
				Control groupBoxPayPlans=Find(root,"groupBoxPayPlans");
				foreach(Control control in groupBoxPayPlans.Controls) {
					if(control!=checkBox && control.Top>=checkBox.Top-2) {
						control.Top+=row;
					}
				}
				groupBoxPayPlans.Height+=row;
				Find(root,"groupBoxUnearnedIncome").Top+=row;
				checkBox.Visible=true;
			}
			using Bitmap bitmap=DesignSheetWindows.Capture(root,Rectangle.Empty);
			bitmap.Save(path,ImageFormat.Png);
		}

		private static void DrawTitle(string title,float scale,string path) {
			using Bitmap bitmap=new Bitmap((int)Math.Round(620*scale),(int)Math.Round(32*scale));
			using(Graphics graphics=Graphics.FromImage(bitmap)) {
				graphics.Clear(SystemColors.Window);
				using Font font=new Font("Segoe UI",12f*scale,GraphicsUnit.Pixel);
				TextRenderer.DrawText(graphics,title,font,new Rectangle((int)Math.Round(12*scale),0,bitmap.Width,bitmap.Height),SystemColors.WindowText,
					TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.Left);
			}
			bitmap.Save(path,ImageFormat.Png);
		}

		private static Control Find(Control root,string name) {
			return ClickToCallGallery.FindByName(root,name)??throw new InvalidOperationException(name+" not found");
		}
	}
}
