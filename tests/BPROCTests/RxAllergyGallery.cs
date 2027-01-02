// RX-ALLERGIES (docs/specs/rx-allergies.md): the pictures of New Rx, Edit Rx and the question, before and after, at 100% and at 150% by the program's own zoom. Before is the same window without the two
// new controls, which are all that is new in it. Opt-in: OPMS_RX_ALLERGIES_GALLERY names the folder; "before" and "after" are made in it. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class RxAllergyGallery {
		public const string VARIABLE_FOLDER="OPMS_RX_ALLERGIES_GALLERY";

		[TestMethod]
		public void NewRxAndEditRx() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			ProcDb.Begin();
			long provNum=ProviderT.CreateProvider("RxGal");
			Patient patient=PatientT.CreatePatient(suffix:"RxGallery",lName:"Sample",fName:"Jane",priProvNum:provNum);
			Patient patientNone=PatientT.CreatePatient(suffix:"RxGalleryNone",lName:"Example",fName:"Sam",priProvNum:provNum);
			foreach((string name,string reaction) in new[] { ("Codeine","Hives"),("Penicillin","Anaphylaxis in childhood, was treated at an emergency room"),("Other","the blue pill for her stomach, made her dizzy"),("Latex","") }) {
				long allergyDefNum=AllergyDefs.GetAll(true).Find(x => x.Description==name)?.AllergyDefNum??AllergyDefs.Insert(new AllergyDef { Description=name });
				Allergies.Insert(new Allergy { PatNum=patient.PatNum,AllergyDefNum=allergyDefNum,Reaction=reaction,StatusIsActive=true });
			}
			if(!RxDefs.Refresh().Any(x => x.Drug=="Ibuprofen 600 mg")) {
				RxDefs.Insert(new RxDef { Drug="Ibuprofen 600 mg",Sig="Take one every 6 hours as needed",Disp="20",Refills="0",Notes="",PatientInstruction="" });
			}
			RxPat Make(Patient patientOf) => new RxPat { PatNum=patientOf.PatNum,ProvNum=provNum,RxDate=new DateTime(2027,1,4),Drug="Ibuprofen 600 mg",Sig="Take one every 6 hours as needed",Disp="20",Refills="0",Notes="",
				SendStatus=RxSendStatus.Unsent };
			foreach(bool isAfter in new[] { false,true }) {
				string folderNow=Path.Combine(folder,isAfter ? "after" : "before");
				Directory.CreateDirectory(folderNow);
				foreach(int percent in new[] { 100,150 }) {
					WindowRig.Run(() => {
						foreach((string name,Func<FormODBase> funcMake) in new (string,Func<FormODBase>)[] { ("1-new-rx",() => new FormRxSelect(patient)),("2-edit-rx",() => new FormRxEdit(patient,Make(patient)) { IsNew=true }),
							("3-edit-rx-not-recorded",() => new FormRxEdit(patientNone,Make(patientNone)) { IsNew=true }) })
						{
							using FormODBase form=funcMake();
							form.Shown+=(sender,e) => {
								TextBox textAllergies=WindowRig.Get<TextBox>(form,"textAllergies");
								DateTime dateTimeEnd=DateTime.Now.AddSeconds(20);
								while(textAllergies.Text=="Loading..." && DateTime.Now<dateTimeEnd) {//they are read in the background
									Application.DoEvents();
								}
								if(form is FormRxSelect) {//without what the other tests have put into the list
									WindowRig.Set(form,"_arrayRxDefs",RxDefs.Refresh().Where(x => x.Drug=="Ibuprofen 600 mg").ToArray());
									WindowRig.Call(form,"FillGrid");
								}
								textAllergies.Visible=isAfter;
								WindowRig.Get<Control>(form,"labelAllergies").Visible=isAfter;
							};
							ReconcileGallery.Draw(form,Path.Combine(folderNow,name+"-"+percent+".png"),percent);
						}
					});
				}
			}
			Assert.AreEqual(12,Directory.GetFiles(folder,"*.png",SearchOption.AllDirectories).Length);
		}
	}
}
