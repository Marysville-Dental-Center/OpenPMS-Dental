// READS-FORMS (docs/port-notes/READS-FORMS.md, section 7): the kiosk manager's line about the password that is kept, and Clear beside it, at 100% and 150%. The window is built, never shown; no database. With
// OPMS_KIOSK_GALLERY it is drawn into its folders before (read from the database) and after (read through the OpenPMS API). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class KioskManagerPasswordTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		private static Control Get(Form form,string name) {
			return (Control)(form.GetType().GetField(name,FLAGS)?.GetValue(form) ?? throw new MissingFieldException(form.GetType().Name,name));
		}

		[TestMethod]
		[DataRow(1f,false)]
		[DataRow(1f,true)]
		[DataRow(1.5f,false)]
		[DataRow(1.5f,true)]
		public void TheLineBesideThePassword_IsReadWhole(float scale,bool isRead) {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				using BuiltWindow builtWindow=WindowBuilder.Build(WindowBuilder.GetScanTypes().First(x => x.WindowKey.EndsWith("FormTerminalManager",StringComparison.Ordinal)));
				Control root=builtWindow.Root;
				if(scale!=1f) {
					builtWindow.LayOutAt(scale);
				}
				FormTerminalManager form=(FormTerminalManager)(root as Form ?? root.FindForm()!);
				form.GetType().GetField("_canEditPassword",FLAGS)!.SetValue(form,true);
				Get(form,"groupBoxPassword").Visible=true;
				if(isRead) {
					form.GetType().GetField("_kioskManagerData",FLAGS)!.SetValue(form,new KioskManagerData(new List<FrontdeskKiosk>(),0,"",Array.Empty<string>(),hasClosePassword:true));
					form.GetType().GetMethod("MakePasswordStored",FLAGS)!.Invoke(form,null);
				}
				else {
					Get(form,"textPassword").Text="Synthetic-1";
				}
				FitGallery.SettleAfterHandles(builtWindow);
				if(scale!=1f) {
					GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
				}
				DesignSheetWindows.CreateHandles(root);
				if(isRead) {
					Control label=Get(form,"_labelPasswordStored");
					Control but=Get(form,"_butClearPassword");
					Assert.AreEqual("Saved. Blank keeps it.",label.Text);
					Assert.IsTrue(TextRenderer.MeasureText(label.Text,label.Font).Width<=label.Width,"\""+label.Text+"\" in "+label.Bounds);
					Assert.IsTrue(TextRenderer.MeasureText(but.Text,but.Font).Width<=but.Width && but.Left>=Get(form,"butSave").Right && label.Left>=but.Right && label.Right<=Get(form,"groupBoxPassword").Width);
				}
				string? folder=Environment.GetEnvironmentVariable("OPMS_KIOSK_GALLERY");
				if(string.IsNullOrEmpty(folder)) {
					return;
				}
				folder=Path.Combine(folder,isRead ? "after" : "before");
				Directory.CreateDirectory(folder);
				using Bitmap bitmap=DesignSheetWindows.Capture(root,Rectangle.Empty);
				bitmap.Save(Path.Combine(folder,"kiosk-manager-"+(int)Math.Round(scale*100)+".png"),ImageFormat.Png);
			});
		}
	}
}
