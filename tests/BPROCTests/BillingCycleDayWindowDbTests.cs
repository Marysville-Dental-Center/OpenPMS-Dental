// EMPTY-DATES (docs/port-notes/EMPTY-DATES.md, "A billing cycle day of 0"): Edit Repeating Charge of a patient whose BillingCycleDay is 0. The box takes 1 to 31, so the window could not be saved, and
// with the billing cycle day turned off nobody could see why: the box is hidden then. Built in memory on a scratch database, never shown. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class BillingCycleDayWindowDbTests {
		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;//the charge is saved in this database, as the API would
		}

		[TestCleanup]
		public void TestCleanup() {
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=null;
		}

		[TestMethod]
		[DataRow(false,0)]
		[DataRow(true,1)]
		public void EditRepeatingCharge_OfDayZero_ShowsTheFirst_AndSaves(bool isCycleDayUsed,int dayStored) {
			Patient patient=PatientT.CreatePatient(suffix:"CycleDay",lName:"Sample",fName:"Jane",priProvNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			DataCore.NonQ("UPDATE patient SET BillingCycleDay=0 WHERE PatNum="+patient.PatNum);
			ProcedureCodeT.CreateProcCode("Z7403");
			RepeatCharge repeatCharge=RepeatChargeT.CreateRepeatCharge(patient.PatNum,"Z7403",25);
			bool isCycleDayUsedWas=PrefC.GetBool(PrefName.BillingUseBillingCycleDay);
			DialogResult dialogResult=DialogResult.None;
			try {
				Prefs.UpdateBool(PrefName.BillingUseBillingCycleDay,isCycleDayUsed);
				List<string> listMessages=WindowRig.Run(() => {
					using FormRepeatChargeEdit form=new FormRepeatChargeEdit(repeatCharge);
					Assert.AreNotEqual(IntPtr.Zero,form.Handle);
					WindowRig.Call(form,"FormRepeatChargeEdit_Load");
					Assert.AreEqual("1",WindowRig.Get<Control>(form,"textBillingDay").Text);
					WindowRig.Get<Control>(form,"textChargeAmt").Text="30";
					WindowRig.Call(form,"butSave_Click");
					dialogResult=form.DialogResult;
				});
				Assert.AreEqual("",string.Join(" | ",listMessages));
			}
			finally {
				Prefs.UpdateBool(PrefName.BillingUseBillingCycleDay,isCycleDayUsedWas);
			}
			Assert.AreEqual(DialogResult.OK,dialogResult);
			Assert.AreEqual(30,RepeatCharges.Refresh(patient.PatNum).Single().ChargeAmt);
			Assert.AreEqual(dayStored,Patients.GetPat(patient.PatNum).BillingCycleDay,"the day is written only where the box is shown");
		}
	}
}
