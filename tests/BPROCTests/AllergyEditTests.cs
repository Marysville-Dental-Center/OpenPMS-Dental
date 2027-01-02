// TYPED-IN-LISTS: a new allergy has nothing selected. Save without a choice stored the first one of the practice's list. On a scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class AllergyEditTests {
		[TestMethod]
		public void ANewAllergy_WithoutAChoice_IsNotStored() {
			ProcDb.Begin();
			Patient patient=PatientT.CreatePatient(suffix:"AllergyEdit",lName:"Sample",fName:"Jane");
			AllergyDefs.Insert(new AllergyDef { Description="Anesthetic (sample)" });
			string shown=string.Join(" | ",WindowRig.Run(() => {
				using FormAllergyEdit formAllergyEdit=new FormAllergyEdit { AllergyCur=new Allergy { PatNum=patient.PatNum,IsNew=true,StatusIsActive=true,Reaction="" } };
				Assert.AreNotEqual(IntPtr.Zero,formAllergyEdit.Handle);
				WindowRig.Call(formAllergyEdit,"FormAllergyEdit_Load");
				Assert.AreEqual(-1,WindowRig.Get<OpenPmsDental.UI.ComboBox>(formAllergyEdit,"comboAllergies").SelectedIndex);
				WindowRig.Call(formAllergyEdit,"butSave_Click");
			}));
			StringAssert.Contains(shown,"Please select an allergy.");
			Assert.AreEqual(0,Allergies.GetAll(patient.PatNum,showInactive:true).Count);
		}
	}
}
