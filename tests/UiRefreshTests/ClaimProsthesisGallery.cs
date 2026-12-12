// CLAIM-PROSTH (docs/specs/claim-prosthesis-choice.md): the gallery the owner reviews. Edit Claim (FormClaimEdit) is built as the other galleries
// build windows (WindowBuilder: the designer's controls, no database) and its Crown, Bridge, or Denture box drawn at 100% and 150%:
// before, as Open Dental loads it for the reported claim (Initial chosen on the claim, every choice offered, while the crown itself has none); after,
// as Edit Claim now fills it from the claim's procedures (its Prosth_Fill, by name): the reported claim (Initial, No not offered), a claim with no
// crown, bridge or denture (No, Initial and Replacement not offered), one whose prosthesis has no choice yet (none checked), and a replacement
// with its original date.
// Opt-in: OPMS_CLAIMPROSTH_GALLERY names the folder. Files before/claimprosth-initial-<100|150>.png and
// after/claimprosth-<initial|none|unchosen|replacement>-<100|150>.png (the same name before and after, for tools/New-UiGallery.ps1). Synthetic
// data only; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ClaimProsthesisGallery {
		public const string VARIABLE_FOLDER="OPMS_CLAIMPROSTH_GALLERY";
		private const string WINDOW="OpenPmsDental.FormClaimEdit";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly string[] _arrayStates={ "before","after-initial","after-none","after-unchosen","after-replacement" };

		[TestMethod]
		public void Gallery_ClaimProsthesis_BeforeAndAfter() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the claim prosthesis gallery.");
			}
			Directory.CreateDirectory(folder);
			int countPictures=0;
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				ScanType scanType=WindowBuilder.GetScanTypes().First(x => x.WindowKey==WINDOW);
				foreach(string state in _arrayStates) {
					foreach(float scale in new[] { 1f,1.5f }) {
						Draw(scanType,state,scale,folder);
						countPictures++;
					}
				}
			},TimeSpan.FromMinutes(10));
			Assert.AreEqual(_arrayStates.Length*2,countPictures);
		}

		private static void Draw(ScanType scanType,string state,float scale,string folder) {
			using(BuiltWindow builtWindow=WindowBuilder.Build(scanType)) {
				Control root=builtWindow.Root;
				if(scale!=1f) {
					builtWindow.LayOutAt(scale);
				}
				FitGallery.SettleAfterHandles(builtWindow);
				if(scale!=1f) {
					GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
				}
				DesignSheetWindows.CreateHandles(root);
				Form form=root as Form ?? root.FindForm() ?? throw new InvalidOperationException(WINDOW+" has no form.");
				Fill(form,state);
				Control groupProsth=ClickToCallGallery.FindByName(root,"groupProsth");
				Point point=Point.Empty;//the box's place in root, from the offsets of its parents (the window is never shown, so not through the screen)
				for(Control control=groupProsth;control!=null && control!=root;control=control.Parent) {
					point.Offset(control.Location);
				}
				Rectangle rectangle=new Rectangle(point,groupProsth.Size);
				rectangle.Inflate((int)Math.Round(4*scale),(int)Math.Round(4*scale));
				rectangle.Intersect(new Rectangle(Point.Empty,root.Size));
				using(Bitmap bitmap=DesignSheetWindows.Capture(root,rectangle)) {
					string folderState=Path.Combine(folder,state=="before" ? "before" : "after");
					Directory.CreateDirectory(folderState);
					string name=state=="before" ? "initial" : state.Substring("after-".Length);
					bitmap.Save(Path.Combine(folderState,"claimprosth-"+name+"-"+(int)Math.Round(scale*100)+".png"),ImageFormat.Png);
				}
			}
		}

		///<summary>The box for the state: before as Open Dental's load set it from the claim alone; after through Edit Claim's own Prosth_Fill.</summary>
		private static void Fill(Form form,string state) {
			Set(form,"_claim",new Claim { IsProsthesis="I" });
			if(state=="before") {
				((RadioButton)Get(form,"radioProsthI")).Checked=true;
				((Control)Get(form,"textPriorDate")).Text="";
				return;
			}
			ClaimProsthesisValue claimProsthesisValue=state switch {
				"after-initial" => new ClaimProsthesisValue { Code="I",HasProsthesis=true },
				"after-none" => new ClaimProsthesisValue { Code="N",HasProsthesis=false },
				"after-unchosen" => new ClaimProsthesisValue { Code="",HasProsthesis=true },
				_ => new ClaimProsthesisValue { Code="R",HasProsthesis=true,DatePrior=new DateTime(2016,8,9) },
			};
			MethodInfo methodInfo=form.GetType().GetMethod("Prosth_Fill",FLAGS) ?? throw new MissingMethodException(form.GetType().Name,"Prosth_Fill");
			methodInfo.Invoke(form,new object[] { claimProsthesisValue });
		}

		private static object Get(Form form,string name) {
			FieldInfo fieldInfo=form.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(form.GetType().Name,name);
			return fieldInfo.GetValue(form) ?? throw new InvalidOperationException(name+" is null.");
		}

		private static void Set(Form form,string name,object value) {
			FieldInfo fieldInfo=form.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(form.GetType().Name,name);
			fieldInfo.SetValue(form,value);
		}
	}
}
