// The pictures of Reports > Standard with the box Find a report, and of Change Row in Patients - Raw and Referrals - Raw, at 100% and at 150% by the program's own zoom. The pictures from before are made by the same test
// in a tree without the changes: what is not there is left out. Opt-in: OPMS_REPORT_WINDOWS_GALLERY names the folder of the pictures. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;

namespace BPROCTests {
	[TestClass]
	public class ReportWindowsGallery {
		public const string VARIABLE_FOLDER="OPMS_REPORT_WINDOWS_GALLERY";

		[TestMethod]
		public void ReportsStandard_AndTheRawReports() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			ProcDb.Begin();
			Directory.CreateDirectory(folder);
			foreach(int percent in new[] { 100,150 }) {
				WindowRig.Run(() => {
					using FormReportsMore formReportsMore=new FormReportsMore();
					ReconcileGallery.Draw(formReportsMore,Path.Combine(folder,"1-reports-standard-"+percent+".png"),percent);
					using FormReportsMore formReportsFound=new FormReportsMore();
					if(formReportsFound.Controls.Find("textFind",true).FirstOrDefault() is Control controlFind) {
						controlFind.Text="aging";
						ReconcileGallery.Draw(formReportsFound,Path.Combine(folder,"2-reports-found-"+percent+".png"),percent);
					}
					using FormRpPatients formRpPatients=new FormRpPatients();
					using FormRpReferrals formRpReferrals=new FormRpReferrals();
					foreach((FormODBase form,string name) in new (FormODBase,string)[] { (formRpPatients,"3-patients-raw"),(formRpReferrals,"4-referrals-raw") }) {
						TabControlOf(form).SelectedIndex=1;
						Add(form,"LName","Sample");
						Add(form,"City","Newtown");
						WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listPrerequisites").SelectedIndex=1;
						if(form.Controls.Find("butChangeFilter",true).Any()) {
							WindowRig.CallWith(form,"butChangeFilter_Click",EventArgs.Empty);
						}
						ReconcileGallery.Draw(form,Path.Combine(folder,name+"-"+percent+".png"),percent);
					}
				});
			}
		}

		///<summary>In Referrals - Raw the buttons kept their distance from the tab's lower edge, and the list, which grows with the zoom, lay over them at 150%.</summary>
		[TestMethod]
		[DataRow(100)]
		[DataRow(150)]
		public void TheRawReports_DeleteRowAndChangeRow_LieBelowTheirList(int percent) {
			ProcDb.Begin();
			WindowRig.Run(() => {
				using FormRpPatients formRpPatients=new FormRpPatients();
				using FormRpReferrals formRpReferrals=new FormRpReferrals();
				foreach(FormODBase form in new FormODBase[] { formRpPatients,formRpReferrals }) {
					TabControlOf(form).SelectedIndex=1;
					ReconcileGallery.ShowFor(form,percent,() => {
						Control listPrerequisites=WindowRig.Get<Control>(form,"listPrerequisites");
						foreach(string name in new[] { "butDeleteFilter","butChangeFilter" }) {
							Control button=WindowRig.Get<Control>(form,name);
							Assert.AreSame(listPrerequisites.Parent,button.Parent,form.Name);
							Assert.IsTrue(button.Top>=listPrerequisites.Bottom && button.Bottom<=button.Parent!.ClientSize.Height,form.Name+" "+name+": "+button.Bounds+", the list "+listPrerequisites.Bounds);
						}
					});
				}
			});
		}

		private static dynamic TabControlOf(Form form) {
			return form.GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic).Select(x => x.GetValue(form)).First(x => x!=null && x.GetType().Name.Contains("TabControl"))!;
		}

		private static void Add(Form form,string field,string text) {
			OpenPmsDental.UI.ComboBox comboBox=WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"DropListFilter");
			comboBox.SelectedIndex=Enumerable.Range(0,comboBox.Items.Count).Single(x => comboBox.Items.GetTextShowingAt(x)==field);
			if(form is FormRpReferrals) {
				WindowRig.CallWith(form,"DropListFilter_SelectedIndexChanged",EventArgs.Empty);//it answers the user's choice only
			}
			WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listConditions").SelectedIndex=1;
			WindowRig.Get<TextBox>(form,form is FormRpPatients ? "TextBox" : "textBox").Text=text;
			WindowRig.CallWith(form,"butAddFilter_Click",EventArgs.Empty);
		}
	}
}
