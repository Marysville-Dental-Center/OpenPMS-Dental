// READS-SETUP (docs/port-notes/READS-SETUP.md, section 11): Backup as it is once the program reads through the OpenPMS API. Built, never shown; no database. With OPMS_BACKUP_GALLERY both pages are drawn at 100% and
// 150% into its folders before (the program copies the database) and after. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class BackupReadingTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		[TestMethod]
		[DataRow(1f,false)]
		[DataRow(1f,true)]
		[DataRow(1.5f,false)]
		[DataRow(1.5f,true)]
		public void BothPages_ShowTheirControlsWhole(float scale,bool isRead) {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				using BuiltWindow builtWindow=WindowBuilder.Build(new ScanType { Type=typeof(FormBackup),Assembly="OpenPmsDental",WindowKey="OpenPmsDental.FormBackup",Kind=BuildKind.LayoutManagerWindow });
				Control root=builtWindow.Root;
				if(scale!=1f) {
					builtWindow.LayOutAt(scale);
				}
				Form form=root as Form ?? root.FindForm()!;
				if(isRead) {
					Call(form,"Reading_MakeControls");
					Call(form,"Reading_ShowStatus",new SystemBackupStatus { State="Good",IsRecentEnough=true,RecentEnoughHours=24,Label="Nightly",ExpectedEveryHours=24,
						Covers=new List<string> { "PracticeRecords","ServerRecords","Files" },LastGoodAt=At(29),LastRunAt=At(29),LastRunResult="Good",LastElsewhereAt=At(27),LastTrialAt=At(3),LastTrialResult="Good" });
				}
				FitGallery.SettleAfterHandles(builtWindow);
				if(scale!=1f) {
					GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
				}
				DesignSheetWindows.CreateHandles(root);
				OpenPmsDental.UI.TabControl tabControl=(OpenPmsDental.UI.TabControl)Get(form,"tabControl1");
				foreach(string name in new[] { "tabPageBackup","tabPageArchive" }) {
					Control page=Get(form,name);
					tabControl.SelectedTab=(OpenPmsDental.UI.TabPage)page;
					if(isRead) {
						List<Control> listShown=page.Controls.Cast<Control>().Where(x => ClearinghouseApiSetupTests.IsVisibleSet(x) && !(x is Label)).ToList();
						foreach(Control control in listShown) {
							Assert.IsTrue(control.Left>=0 && control.Right<=page.ClientSize.Width && control.Bottom<=page.ClientSize.Height,control.Name+" "+control.Bounds+" in "+page.ClientSize);
							Assert.IsFalse(listShown.Any(x => x!=control && x.Bounds.IntersectsWith(control.Bounds)),control.Name+" "+control.Bounds+" lies on another");
							if(control is OpenPmsDental.UI.Button) {
								Assert.IsTrue(TextRenderer.MeasureText(control.Text,control.Font).Width<=control.Width,control.Text);
							}
						}
					}
					string? folder=Environment.GetEnvironmentVariable("OPMS_BACKUP_GALLERY");
					if(string.IsNullOrEmpty(folder)) {
						continue;
					}
					folder=Path.Combine(folder,isRead ? "after" : "before");
					Directory.CreateDirectory(folder);
					using Bitmap bitmap=DesignSheetWindows.Capture(root,Rectangle.Empty);
					bitmap.Save(Path.Combine(folder,(name=="tabPageBackup" ? "backup-" : "remove-old-data-")+(int)Math.Round(scale*100)+".png"),ImageFormat.Png);
				}
				if(isRead) {
					Assert.AreEqual("butRefreshStatus,gridStatus",GetShown(Get(form,"tabPageBackup")),"No folder, no restore, and nothing to start where the server can't.");
					Assert.AreEqual("butArchive,butSaveArchiveData,checkEmailMessage,checkSecurityLog,checkTaskHist,dateTimeArchive",GetShown(Get(form,"tabPageArchive")));
				}
			});
		}

		private static DateTimeOffset At(int day) {
			return new DateTimeOffset(2026,12,day,3,0,0,TimeSpan.FromHours(-8));
		}

		private static string GetShown(Control page) {
			return string.Join(",",page.Controls.Cast<Control>().Where(x => ClearinghouseApiSetupTests.IsVisibleSet(x) && !(x is Label)).Select(x => x.Name).OrderBy(x => x,StringComparer.Ordinal));
		}

		private static Control Get(object target,string name) {
			return (Control)(target.GetType().GetField(name,FLAGS)?.GetValue(target) ?? throw new MissingFieldException(target.GetType().Name,name));
		}

		private static void Call(object target,string name,params object[] arrayArgs) {
			(target.GetType().GetMethod(name,FLAGS) ?? throw new MissingMethodException(target.GetType().Name,name)).Invoke(target,arrayArgs);
		}
	}
}
