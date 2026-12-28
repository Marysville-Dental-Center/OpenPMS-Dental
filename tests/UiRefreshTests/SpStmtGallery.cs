// SP-STMT (docs/specs/scheduled-processes-api.md, section 4): the gallery the owner reviews, the windows built from their designers with no database
// (WindowBuilder) at 100% and 150%:
// - preferences-account-general: Setup > Preferences > Account - General. After: the aging lock (its date and time, and Clear) is gone; the
//   OpenPMS API keeps one aging at a time itself.
// - billing: the Billing List. After: Print Batches (the print batches of the API's statement runs) above Defaults, and the E-mail From box
//   fixed on the clinic's or practice's address, which the API sends from.
// - ebill-setup: Electronic Billing with DentalXChange's sign-in. Before: the user name and password from the database (fictional values); after:
//   the boxes empty, "(kept)" in grey in them because the API's key store holds a sign-in (Windows draws a text box's placeholder only on
//   screen, so the picture shows it as Windows draws it).
// - ebill-setup-without-clear, ebill-setup-removed: the same window before it had Clear beside the user name, and after a click on it.
// The same file runs on the tree before SP-STMT for the before pictures (it reaches the windows' members by name only).
// Opt-in: OPMS_SPSTMT_GALLERY names the folder, OPMS_SPSTMT_SIDE is before or after (default after). Files <side>/<name>-<100|150>.png.
// Fictional values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class SpStmtGallery {
		public const string VARIABLE_FOLDER="OPMS_SPSTMT_GALLERY";
		public const string VARIABLE_SIDE="OPMS_SPSTMT_SIDE";
		private static readonly (string name,string window)[] _arrayWindows={
			("preferences-account-general","OpenPmsDental.UserControlAccountGeneral"),
			("billing","OpenPmsDental.FormBilling"),
			("ebill-setup","OpenPmsDental.FormEbillSetup"),
			("ebill-setup-without-clear","OpenPmsDental.FormEbillSetup"),
			("ebill-setup-removed","OpenPmsDental.FormEbillSetup"),
		};

		[TestMethod]
		public void Gallery_SpStmt_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder, "+VARIABLE_SIDE+" before or after.");
			}
			bool isAfter=Environment.GetEnvironmentVariable(VARIABLE_SIDE)!="before";
			string folderSide=Path.Combine(folder,isAfter ? "after" : "before");
			Directory.CreateDirectory(folderSide);
			int countPictures=0;
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				Thread.CurrentThread.CurrentUICulture=new CultureInfo("en-US");
				foreach((string name,string window) in _arrayWindows) {
					ScanType scanType=WindowBuilder.GetScanTypes().First(x => x.WindowKey==window);
					foreach(float scale in new[] { 1f,1.5f }) {
						Draw(scanType,name,scale,isAfter,Path.Combine(folderSide,name+"-"+(int)Math.Round(scale*100)+".png"));
						countPictures++;
					}
				}
			},TimeSpan.FromMinutes(10));
			Assert.AreEqual(_arrayWindows.Length*2,countPictures);
		}

		private static void Draw(ScanType scanType,string name,float scale,bool isAfter,string path) {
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
			Fill(root,name,isAfter);
			DocScreenshots.Settle();
			using Bitmap bitmap=DesignSheetWindows.Capture(root,Rectangle.Empty);
			bitmap.Save(path,ImageFormat.Png);
		}

		///<summary>What each window's load sets that the picture shows: the billing window's E-mail From box after SP-STMT, and the e-bill sign-in.</summary>
		private static void Fill(Control root,string name,bool isAfter) {
			if(name=="billing" && isAfter) {
				ClickToCallGallery.FindByName(root,"comboEmailFrom").Enabled=false;
				return;
			}
			if(!name.StartsWith("ebill-setup",StringComparison.Ordinal)) {
				return;
			}
			Control butClearSignIn=ClickToCallGallery.FindByName(root,"butClearSignIn");
			butClearSignIn.Visible=isAfter && name!="ebill-setup-without-clear";
			butClearSignIn.Enabled=name!="ebill-setup-removed";
			TextBox textUserName=(TextBox)ClickToCallGallery.FindByName(root,"textUserName");
			TextBox textPassword=(TextBox)ClickToCallGallery.FindByName(root,"textPassword");
			ClickToCallGallery.FindByName(root,"textClientAcctNumber").Text="100234";
			if(isAfter) {
				textUserName.Text="";
				textPassword.Text="";
				//The window sets PlaceholderText "(kept)"; Windows draws a placeholder only on screen, not in a capture, so the picture shows it as
				//Windows does: the text in grey in the empty box (the password box unmasked for it).
				foreach(TextBox textBox in new[] { textUserName,textPassword }) {
					textBox.PasswordChar='\0';
					textBox.UseSystemPasswordChar=false;
					textBox.ForeColor=SystemColors.GrayText;
					textBox.Text=name=="ebill-setup-removed" ? "(removed)" : "(kept)";
				}
			}
			else {
				textUserName.Text="example-billing";
				textPassword.Text="Example-Pass1";
			}
		}
	}
}
