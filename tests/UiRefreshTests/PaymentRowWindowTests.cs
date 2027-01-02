// Edit Claim Procedure opened from a payment window: what the payment doesn't send is read-only, and the reason beside it is read whole at 100% and 150% (docs/port-notes/CLAIMS-MOVE-13.md, "What a payment doesn't
// send"). The window is built, never shown; no database. With OPMS_PAYMENTROW_GALLERY it is drawn into its folders before and after. Synthetic data only.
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
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class PaymentRowWindowTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		private static Control Get(Form form,string name) {
			return (Control)(form.GetType().GetField(name,FLAGS)?.GetValue(form) ?? throw new MissingFieldException(form.GetType().Name,name));
		}

		private static IEnumerable<Control> GetAll(Control parent) => parent.Controls.Cast<Control>().SelectMany(x => new[] { x }.Concat(GetAll(x)));

		[TestMethod]
		[DataRow(1f,"before")]
		[DataRow(1f,"payment")]
		[DataRow(1f,"era")]
		[DataRow(1.5f,"before")]
		[DataRow(1.5f,"payment")]
		[DataRow(1.5f,"era")]
		public void TheReasons_AreReadWhole(float scale,string state) {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				using BuiltWindow builtWindow=WindowBuilder.Build(new ScanType { Type=typeof(FormClaimProc),Assembly="OpenPmsDental",WindowKey="OpenPmsDental.FormClaimProc",Kind=BuildKind.LayoutManagerWindow });
				Control root=builtWindow.Root;
				if(scale!=1f) {
					builtWindow.LayOutAt(scale);
				}
				FormClaimProc form=(FormClaimProc)(root as Form ?? root.FindForm()!);
				foreach((string name,string text) in new[] { ("textInsPlan","Example Mutual"),("textDescription","Crown, porcelain"),("textFee","1000.00"),("textPercentage","50"),("textCodeSent","D2740"),
					("textFeeBilled","1000.00"),("textInsPayAmt","500.00"),("textWriteOff","100.00"),("textDedApplied","0.00"),("textInsPayEst","500.00"),("textEstimateNote",""),("textBaseEst","500.00"),("textInsEstTotal","500.00") })
				{
					Get(form,name).Text=text;
				}
				foreach((string name,string text) in new[] { ("comboStatus","Received"),("comboPayTracker","None"),("comboProvider","DOC") }) {
					OpenPmsDental.UI.ComboBox comboBox=(OpenPmsDental.UI.ComboBox)Get(form,name);
					comboBox.Items.Clear();
					comboBox.Items.Add(text);
					comboBox.SelectedIndex=0;
				}
				Get(form,"labelNotInClaim").Visible=false;
				Get(form,"labelAttachedToCheck").Visible=false;
				Get(form,"checkNoBillIns").Enabled=false;
				form.GetType().GetField("_doSaveToDb",FLAGS)!.SetValue(form,false);
				form.IsLogTheApis=state!="before";
				form.IsOpenedFromEraClaimPay=state=="era";
				form.GetType().GetMethod("LockWhatThePaymentDoesNotSend",FLAGS)!.Invoke(form,null);
				FitGallery.SettleAfterHandles(builtWindow);
				if(scale!=1f) {
					GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
				}
				DesignSheetWindows.CreateHandles(root);
				List<Control> listReasons=GetAll(form).Where(x => x.Name.StartsWith("labelReason",StringComparison.Ordinal)).ToList();
				Assert.AreEqual(state=="before" ? 0 : state=="payment" ? 1 : 3,listReasons.Count);
				foreach(Control label in listReasons) {
					Assert.AreEqual(FormClaimProc.TextChangeInEditClaim,label.Text);
					Size sizeText=TextRenderer.MeasureText(label.Text,label.Font,new Size(label.Width,int.MaxValue),TextFormatFlags.WordBreak);
					Assert.IsTrue(sizeText.Height<=label.Height && sizeText.Width<=label.Width,label.Name+": "+sizeText+" in "+label.Bounds);
					Assert.IsTrue(label.Parent!.ClientRectangle.Contains(label.Bounds),label.Name+" "+label.Bounds+" in "+label.Parent.ClientRectangle);
					Assert.AreEqual("",string.Join(", ",label.Parent.Controls.Cast<Control>().Where(x => x!=label && !x.Name.StartsWith("Panel",StringComparison.Ordinal) && ClearinghouseApiSetupTests.IsVisibleSet(x)
						&& x.Bounds.IntersectsWith(label.Bounds)).Select(x => x.Name+" "+x.Bounds)),label.Name+" "+label.Bounds+" lies over nothing.");
				}
				string? folder=Environment.GetEnvironmentVariable("OPMS_PAYMENTROW_GALLERY");
				if(string.IsNullOrEmpty(folder)) {
					return;
				}
				Directory.CreateDirectory(folder);
				using Bitmap bitmap=DesignSheetWindows.Capture(form.PanelClient,Rectangle.Empty);
				bitmap.Save(Path.Combine(folder,"edit-claim-procedure-"+state+"-"+(int)Math.Round(scale*100)+".png"),ImageFormat.Png);
			});
		}
	}
}
