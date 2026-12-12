// F4 (docs/specs/predetermination-decision.md, section 7): the gallery the owner reviews. The Chart's preauthorization reminder (FormPreAuthReminder)
// is built as the other galleries build windows (WindowBuilder: the designer's controls, no database), given its procedures and filled by its own
// Load, at 100% and 150%: a procedure the carrier lists (its sentence unchanged: the same picture before and after) and, after only, a procedure
// only the practice's predetermination list names, which the reminder shows with the OpenPMS API's decisions (its sentence names that list).
// Opt-in: OPMS_PREAUTH_REMINDER_GALLERY names the folder. Files <before|after>/preauthreminder-carrier-<100|150>.png and
// after/preauthreminder-practice-<100|150>.png (the same name before and after, for tools/New-UiGallery.ps1). Synthetic data only; no database.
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
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class PreAuthReminderGallery {
		public const string VARIABLE_FOLDER="OPMS_PREAUTH_REMINDER_GALLERY";
		private const string WINDOW="OpenPmsDental.FormPreAuthReminder";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly string[] _arrayStates={ "before-carrier","after-carrier","after-practice" };

		[TestMethod]
		public void Gallery_PreAuthReminder_BeforeAndAfter() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the preauthorization reminder gallery.");
			}
			Directory.CreateDirectory(folder);
			int countPictures=0;
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				//The one preference the grid reads (the tooth's numbering), in the cache without a database.
				Prefs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.PrefCrud.ListToTable(new List<Pref> {
					new Pref { PrefNum=1,PrefName=PrefName.UseInternationalToothNumbers.ToString(),ValueString="0",Comments="" },
				}));
				ProcedureCodes.FillCacheFromTable(OpenPmsDentalBusiness.Crud.ProcedureCodeCrud.ListToTable(new List<ProcedureCode> {
					new ProcedureCode { CodeNum=1,ProcCode="D2740",Descript="Crown - porcelain/ceramic",AbbrDesc="CrnPorc" },
					new ProcedureCode { CodeNum=2,ProcCode="D6010",Descript="Surgical placement of implant body: endosteal implant",AbbrDesc="Implant" },
				}));
				ScanType scanType=WindowBuilder.GetScanTypes().First(x => x.WindowKey==WINDOW);
				foreach(string state in _arrayStates) {
					foreach(float scale in new[] { 1f,1.5f }) {
						Draw(scanType,state,scale,folder!);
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
				using(Bitmap bitmap=DesignSheetWindows.Capture(root,new Rectangle(Point.Empty,root.Size))) {
					string folderState=Path.Combine(folder,state.StartsWith("before",StringComparison.Ordinal) ? "before" : "after");
					Directory.CreateDirectory(folderState);
					string name=state.Substring(state.IndexOf('-')+1);
					bitmap.Save(Path.Combine(folderState,"preauthreminder-"+name+"-"+(int)Math.Round(scale*100)+".png"),ImageFormat.Png);
				}
			}
		}

		///<summary>The window's procedures, then its own Load (the sentence and the grid). Fictional carrier names.</summary>
		private static void Fill(Form form,string state) {
			PreAuthNeed preAuthNeed=state=="after-practice"
				? new PreAuthNeed { ProcNum=12,CodeNum=2,ProcCode="D6010",ToothNum="",Surf="",Ordinal=1,CarrierName="Synthetic Dental Mutual",IsPracticeListOnly=true }
				: new PreAuthNeed { ProcNum=11,CodeNum=1,ProcCode="D2740",ToothNum="",Surf="",Ordinal=1,CarrierName="Synthetic Dental Mutual" };
			FieldInfo fieldInfo=form.GetType().GetField("_listPreAuthNeeds",FLAGS) ?? throw new MissingFieldException(form.GetType().Name,"_listPreAuthNeeds");
			fieldInfo.SetValue(form,new List<PreAuthNeed> { preAuthNeed });
			MethodInfo methodInfo=form.GetType().GetMethod("FormPreAuthReminder_Load",FLAGS) ?? throw new MissingMethodException(form.GetType().Name,"FormPreAuthReminder_Load");
			methodInfo.Invoke(form,new object?[] { form,EventArgs.Empty });
		}
	}
}
