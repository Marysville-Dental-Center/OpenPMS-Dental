// The pictures of the questions and answers about a blockout that is also in operatories the view does not show (docs/specs/api-appointments.md, 4.12), and of the message after a form that is
// imported by itself (docs/specs/api-chart-clinical.md, 4.18), at 100% and 150%. Opt-in: OPMS_QUESTIONS_1227_GALLERY names the folder. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;
using UiRefreshTests.TextFit;

namespace UiRefreshTests {
	[TestClass]
	public class QuestionsOutsideViewGallery {
		public const string VARIABLE_FOLDER="OPMS_QUESTIONS_1227_GALLERY";

		[TestMethod]
		public void Gallery_Questions() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder.");
			}
			Directory.CreateDirectory(folder);
			List<string> listOpNames=new List<string> { "Hygiene 2","Doctor 3" };
			Schedule schedule=new Schedule { SchedDate=new DateTime(2026,3,4),StartTime=TimeSpan.FromHours(12),StopTime=TimeSpan.FromHours(13) };
			List<(string name,string text,MessageBoxButtons buttons)> listBoxes=new List<(string,string,MessageBoxButtons)> {
				("1-delete-blockout",BlockoutsOutsideView.GetDeleteQuestion(listOpNames,isCut:false,x => x)!,MessageBoxButtons.OKCancel),
				("2-cut-blockout",BlockoutsOutsideView.GetDeleteQuestion(listOpNames,isCut:true,x => x)!,MessageBoxButtons.OKCancel),
				("3-replace-by-drag",BlockoutsOutsideView.GetReplaceQuestion("Moving this blockout will cause blockouts to overlap. Continuing will delete the existing blockout(s). Continue?",listOpNames,x => x),
					MessageBoxButtons.OKCancel),
				("4-paste-refused",BlockoutsOutsideView.GetPasteRefusal(schedule,new List<string> { "Hygiene 2" },isReplacing:true),MessageBoxButtons.OK),
				("5-paste-one-refused",BlockoutsOutsideView.GetPasteOneRefusal(listOpNames,x => x)!,MessageBoxButtons.OK),
				("6-form-imported-by-itself",EFormImport.GetNotImportedMessage(new List<string> { "Check the name of allergy \"Penicillin\". Looks almost like \"Penicillin V Potassium\", which the patient has.",
					"Medications left in the chart (the patient removed them from the form): Lisinopril; Metformin" }),MessageBoxButtons.OK) };
			StaRunner.Run(() => {
				foreach(float scale in new[] { 1f,1.5f }) {
					FitGallery.SetGalleryFont("program");
					PlainLookCopy.SetFrameScaleForTest(typeof(UiMessageBox).Assembly,scale);
					try {
						foreach((string name,string text,MessageBoxButtons buttons) in listBoxes) {
							using FormUiMessageBox formUiMessageBox=new FormUiMessageBox(new UiMessageBoxRequest(text,"",buttons,MessageBoxIcon.None,MessageBoxDefaultButton.Button1));
							using System.Drawing.Bitmap bitmap=ThemedMessageBoxGallery.Draw(formUiMessageBox);
							bitmap.Save(Path.Combine(folder,name+"-"+(int)Math.Round(scale*100)+".png"),System.Drawing.Imaging.ImageFormat.Png);
						}
					}
					finally {
						PlainLookCopy.SetFrameScaleForTest(typeof(UiMessageBox).Assembly,0);
						UiTheme.SetFontForTest(null);
						DefaultFontOverride.Set(TextFitFontOption.Today,1f);
					}
				}
			},TimeSpan.FromMinutes(5));
			Assert.AreEqual(2*listBoxes.Count,Directory.GetFiles(folder,"*.png").Length);
		}
	}
}
