// The pictures of the card windows (docs/specs/api-card-windows.md) at 100% and at 150% by the program's own zoom. Opt-in: OPMS_SERVER_LINKS_GALLERY names the folder. Synthetic data only; no card company
// is asked.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class CardWindowsGallery {
		[TestMethod]
		[Timeout(300000)]
		public void Windows_At100And150() {
			string folder=Environment.GetEnvironmentVariable("OPMS_SERVER_LINKS_GALLERY")??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: OPMS_SERVER_LINKS_GALLERY names the folder for the pictures.");
			}
			ProcDb.Begin();
			folder=Path.Combine(folder,"cards");
			Directory.CreateDirectory(folder);
			Programs.InsertIfMissing(ProgramName.PayConnect,"PayConnect");
			Programs.RefreshCache();
			ProgramProperties.RefreshCache();
			Patient patient=PatientT.CreatePatient(lName:"Sample",fName:"Jane");
			CardWait.FuncIsOfferedOverride=() => true;
			try {
				foreach(int percent in new[] { 100,150 }) {
					string Name(string name) => Path.Combine(folder,name+"-"+percent+".png");
					WindowRig.Run(() => {
						foreach((string name,string carrier) in new[] { ("1-card-wait",""),("2-card-wait-insurer","Sample Carrier") }) {
							CardRun cardRun=new CardRun(new CardStart(CardKinds.Sale,CreditCardSource.MeetInTheCloudTerminal,0,137.5m) { TerminalID="T1",ClaimPaymentCarrier=carrier },1,"OP1","");
							using CardWait cardWait=new CardWait(cardRun,TimeProvider.System);
							WindowRig.Set(cardWait,"_dateTimeRun",DateTimeOffset.UtcNow);//as after Start
							using FormCardWait formCardWait=new FormCardWait(cardWait);
							Draw(formCardWait,Name(name),percent,() => {
								WindowRig.Get<Control>(formCardWait,"labelStatus").Text="Waiting for the customer at the terminal...";
								cardWait.Abandon();//nothing is asked, and the window closes without a word
								WindowRig.Set(formCardWait,"_isOver",true);
							});
						}
						using FormPayConnect2 formBefore=new FormPayConnect2(0,patient,null,137.5m) { FuncIsTransactionAllowed=x => false };
						Draw(formBefore,Name("3-payconnect-before"),percent);
						using FormPayConnect2 formAfter=new FormPayConnect2(0,patient,null,137.5m) { FuncGetCardWait=() => null };
						Draw(formAfter,Name("3-payconnect"),percent);
						using FormPayConnect2 formOpen=new FormPayConnect2(0,patient,null,137.5m) { FuncGetCardWait=() => null };
						Draw(formOpen,Name("4-payconnect-open"),percent,() => {
							formOpen.Size=new Size(959*percent/100,516*percent/100);
							typeof(FormPayConnect2).GetMethod("LockForPage",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(formOpen,new object[] { true });
							WindowRig.Get<Control>(formOpen,"butSave").Enabled=false;
						});
					});
				}
			}
			finally {
				CardWait.FuncIsOfferedOverride=null;
			}
			Assert.AreEqual(10,Directory.GetFiles(folder,"*.png").Length);
		}

		///<summary>A signature box's two small buttons lie on its corner. DrawToBitmap paints the box over them; the screen has them on top.</summary>
		private static void DrawSignatureButtons(Control control,Control controlDrawn,Bitmap bitmap) {
			foreach(Control child in control.Controls) {
				if(!(child is OpenPmsDental.UI.SignatureBoxWrapper)) {
					DrawSignatureButtons(child,controlDrawn,bitmap);
					continue;
				}
				foreach(string name in new[] { "butTopazSign","butClearSig" }) {
					Control button=child.Controls[name];
					Point point=controlDrawn.PointToClient(button.PointToScreen(Point.Empty));
					using Bitmap bitmapButton=new Bitmap(button.Width,button.Height);
					button.DrawToBitmap(bitmapButton,new Rectangle(Point.Empty,button.Size));
					using Graphics graphics=Graphics.FromImage(bitmap);
					graphics.DrawImageUnscaled(bitmapButton,point);
				}
			}
		}

		private static void Draw(FormODBase form,string path,int percent,Action? actionShown=null) {
			form.StartPosition=FormStartPosition.Manual;
			form.Location=new Point(-8000,0);
			form.ShowInTaskbar=false;
			int zoomOld=ComputerPrefs.LocalComputer.Zoom;
			ComputerPrefs.LocalComputer.Zoom=percent;
			try {
				form.Show();
				Application.DoEvents();
				actionShown?.Invoke();
				Application.DoEvents();
				using Bitmap bitmap=new Bitmap(form.PanelClient.Width,form.PanelClient.Height);
				form.PanelClient.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.PanelClient.Size));
				DrawSignatureButtons(form,form.PanelClient,bitmap);
				bitmap.Save(path,System.Drawing.Imaging.ImageFormat.Png);
				form.Close();
			}
			finally {
				ComputerPrefs.LocalComputer.Zoom=zoomOld;
			}
		}
	}
}
