// The pictures of what the summary of care's import says at a row (docs/specs/api-chart-clinical.md, bugs 116 and 117): Reconcile Medications with a medication that the sender marks as
// completed, and Reconcile Allergies with one that the practice's list has under another name, each before and after, at 100% and at 150% by the program's own zoom.
// Opt-in: OPMS_RECONCILE_GALLERY names the folder of the pictures; "before" and "after" are made in it. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class ReconcileGallery {
		public const string VARIABLE_FOLDER="OPMS_RECONCILE_GALLERY";

		[TestMethod]
		public void MedicationsAndAllergies() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			ProcDb.Begin();
			Patient patient=Patients.GetPat(PatientT.CreatePatient(suffix:"Gallery",lName:"Sample",fName:"Jane").PatNum);
			MedicationPats.Insert(new MedicationPat { PatNum=patient.PatNum,MedicationNum=MedicationT.CreateMedication("Amoxicillin").MedicationNum,MedDescript="",PatNote="" });
			Medications.RefreshCache();
			AllergyDefs.Insert(new AllergyDef { Description="Groundnut",UniiCode="TESTUNII01" });
			foreach(bool isAfter in new[] { false,true }) {
				string folderNow=Path.Combine(folder,isAfter ? "after" : "before");
				Directory.CreateDirectory(folderNow);
				foreach(int percent in new[] { 100,150 }) {
					WindowRig.Run(() => {
						List<MedicationPat> listMedicationPatsNew=new[] { "Lisinopril 10 MG Oral Tablet","Ibuprofen 200 MG Oral Tablet" }
							.Select(x => new MedicationPat { MedDescript=x,PatNote="",DateStart=new DateTime(2026,1,2),IsNew=true }).ToList();
						using FormReconcileMedication formReconcileMedication=new FormReconcileMedication(patient) { ListMedicationPatsNew=listMedicationPatsNew };
						if(isAfter) {
							formReconcileMedication.ListMedicationPatsCompleted=listMedicationPatsNew.Take(1).ToList();
						}
						Draw(formReconcileMedication,Path.Combine(folderNow,"1-reconcile-medications-"+percent+".png"),percent);
						using FormReconcileAllergy formReconcileAllergy=new FormReconcileAllergy(patient) {
							ListAllergiesNew=new[] { "Hives","Rash" }.Select(x => new Allergy { IsNew=true,StatusIsActive=true,Reaction=x,SnomedReaction="" }).ToList(),
							ListAllergyDefsNew=new List<AllergyDef> { new AllergyDef { Description="Peanut",UniiCode=isAfter ? "TESTUNII01" : "",IsNew=true },new AllergyDef { Description="Latex",UniiCode="",IsNew=true } } };
						Draw(formReconcileAllergy,Path.Combine(folderNow,"2-reconcile-allergies-"+percent+".png"),percent);
					});
				}
			}
			Assert.AreEqual(8,Directory.GetFiles(folder,"*.png",SearchOption.AllDirectories).Length);
		}

		///<summary>The window without its frame, shown off the screen for a moment (not as a dialog, which the rig would close). The zoom is this computer's setting, in memory only: the lists take
		///it from there, and not from the zoom that a test can set.</summary>
		internal static void Draw(FormODBase form,string path,int percent) {
			ShowFor(form,percent,() => {
				using Bitmap bitmap=new Bitmap(form.PanelClient.Width,form.PanelClient.Height);
				form.PanelClient.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.PanelClient.Size));
				bitmap.Save(path,ImageFormat.Png);
			});
		}

		///<summary>As long as the action takes.</summary>
		internal static void ShowFor(FormODBase form,int percent,Action action) {
			form.StartPosition=FormStartPosition.Manual;
			form.Location=new Point(-8000,0);
			form.ShowInTaskbar=false;
			int zoomOld=ComputerPrefs.LocalComputer.Zoom;
			ComputerPrefs.LocalComputer.Zoom=percent;
			try {
				form.Show();
				Application.DoEvents();
				action();
				form.Close();
			}
			finally {
				ComputerPrefs.LocalComputer.Zoom=zoomOld;
			}
		}
	}
}
