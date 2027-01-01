// The gallery of CODES-SEVERAL (docs/specs/choose-several-codes.md): Auto Note Edit with the button beside its codes, and the Procedure Codes list with several chosen, at 100% and 150% on DocScreenshots'
// fictional practice in a scratch database. "Before" is drawn by the same program: the list as a window for one code opens it, which is unchanged, and Auto Note Edit with the box at its old width and no button.
// Opt-in: OPMS_SEVERAL_CODES_GALLERY names the folder; skipped otherwise (the no-database rule of this project). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class SeveralCodesGallery {
		public const string VARIABLE_FOLDER="OPMS_SEVERAL_CODES_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		private static T Get<T>(object window,string field) => (T)window.GetType().GetField(field,FLAGS)!.GetValue(window)!;

		private static void Call(object window,string method,params object[] arrayArgs) => window.GetType().GetMethod(method,FLAGS)!.Invoke(window,arrayArgs);

		[TestMethod]
		public void Gallery_SeveralCodes_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the CODES-SEVERAL pictures.");
			}
			string? skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			Directory.CreateDirectory(folder!);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=new CultureInfo("en-US",false);
			CultureInfo? cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture;
			CultureInfo.DefaultThreadCurrentCulture=cultureInfo;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=cultureInfo;
					Thread.CurrentThread.CurrentUICulture=cultureInfo;
					DocScreenshotDb.Create(dbName);
					DocSampleData.Insert();
					AutoNote autoNote=new AutoNote { AutoNoteName="Exam and cleaning",MainText="Periodic exam and cleaning. No changes to the medical history." };
					AutoNotes.Insert(autoNote);
					AutoNotes.RefreshCache();
					AutoNoteProcCodes.Save(autoNote.AutoNoteNum,"D0120,D0272-D0274,D1110");
					foreach(float scale in new[] { 1f,1.5f }) {
						foreach(bool isAfter in new[] { false,true }) {
							string suffix="-"+(isAfter ? "after" : "before")+"-"+(scale==1f ? "100" : "150");
							FB3Gallery.Save(folder,"codes-autonote"+suffix,listSaved,listFailed,() => {
								FormAutoNoteEdit formAutoNoteEdit=new FormAutoNoteEdit { AutoNoteCur=autoNote.Copy() };
								return FB3Gallery.DrawDialogAt(formAutoNoteEdit,scale,form => {
									if(!isAfter) {
										Control butProcCodes=Get<Control>(form,"butProcCodes");
										Control textProcCodes=Get<Control>(form,"textProcCodes");
										butProcCodes.Visible=false;
										textProcCodes.Width=butProcCodes.Right-textProcCodes.Left;
									}
								});
							});
							FB3Gallery.Save(folder,"codes-list"+suffix,listSaved,listFailed,() => FB3Gallery.DrawDialogAt(new FormProcCodes { IsSelectionMode=true,CanAllowMultipleSelections=isAfter },scale,form => {
								if(isAfter) {
									Choose((FormProcCodes)form);
								}
							}));
						}
					}
				},TimeSpan.FromMinutes(10));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				try {
					DocScreenshotDb.Drop(dbName);
				}
				catch(Exception) {
					//A failed drop leaves it on the local server: drop docs_screens_* by hand.
				}
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			File.WriteAllLines(Path.Combine(folder!,"codes-gallery-failed.txt"),listFailed);
			Assert.AreEqual(8,listSaved.Count,"Pictures missing: "+string.Join("; ",listFailed));
		}

		///<summary>One each under two searches, then two of the whole list.</summary>
		private static void Choose(FormProcCodes formProcCodes) {
			GridOD grid=Get<GridOD>(formProcCodes,"gridMain");
			foreach((string search,int count) in new[] { ("D1",1),("D02",1),("",2) }) {
				Get<TextBox>(formProcCodes,"textCode").Text=search;
				Call(formProcCodes,"FillGrid");
				foreach(int row in Enumerable.Range(0,grid.ListGridRows.Count).Where(x => !grid.SelectedIndices.Contains(x)).Take(count).ToList()) {
					grid.SetSelected(row,true);
					Call(grid,"OnMouseUp",new MouseEventArgs(MouseButtons.Left,1,20,60,0));
				}
			}
		}
	}
}
