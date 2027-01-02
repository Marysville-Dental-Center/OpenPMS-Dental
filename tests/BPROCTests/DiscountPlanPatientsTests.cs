// PARITY-WEB (docs/specs/parity-web.md, section 1): the patients of a discount plan lead to the patient. On a scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class DiscountPlanPatientsTests {

		///<summary>Two with the same name are two lines. A double click closes the windows, and the one that opened them goes to the patient.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void DiscountPlan_ItsList_LeadsToThePatient(bool isChanged) {
			ProcDb.Begin();
			string name="Sample"+Guid.NewGuid().ToString("N").Substring(0,8);
			List<Patient> listPatients=new[] { "Ann","Ann","Ben" }.Select(x => PatientT.CreatePatient(lName:name,fName:x)).ToList();
			long defNum=OpenPmsDentalBusiness.Crud.DefCrud.Insert(new Def { Category=DefCat.AdjTypes,ItemName=name,ItemValue="dp" });
			Cache.Refresh(InvalidType.Defs);
			DiscountPlan discountPlan=DiscountPlanT.CreateDiscountPlan(name,defNum,FeeSchedT.GetNewFeeSched(FeeScheduleType.Normal,name).FeeSchedNum);
			foreach(Patient patient in listPatients) {
				DiscountPlanSubT.CreateDiscountPlanSub(patient.PatNum,discountPlan.DiscountPlanNum);
			}
			CollectionAssert.AreEquivalent(listPatients.Select(x => x.PatNum).ToList(),DiscountPlans.GetPatsForPlan(discountPlan.DiscountPlanNum).Select(x => x.PatNum).ToList());
			long patNumGoTo=0;
			DialogResult dialogResult=DialogResult.None;
			List<string> listMessages=WindowRig.Run(() => {
				using FormDiscountPlanEdit formDiscountPlanEdit=new FormDiscountPlanEdit { DiscountPlanCur=DiscountPlans.GetPlan(discountPlan.DiscountPlanNum) };
				Assert.AreNotEqual(IntPtr.Zero,formDiscountPlanEdit.Handle);
				WindowRig.Call(formDiscountPlanEdit,"FormDiscountPlanEdit_Load");
				Assert.AreEqual(2,WindowRig.Get<OpenPmsDental.UI.ComboBox>(formDiscountPlanEdit,"comboPatient").Items.Count,"The names.");
				if(isChanged) {
					WindowRig.Get<Control>(formDiscountPlanEdit,"textPlanNote").Text="Changed";
				}
				WindowRig.Call(formDiscountPlanEdit,"butListPatients_Click");
				patNumGoTo=formDiscountPlanEdit.PatNumGoTo;
				dialogResult=formDiscountPlanEdit.DialogResult;
			},form => {
				if(!(form is FormPatientListDiscount)) {
					return false;//the question about the changes: No
				}
				form.BeginInvoke(new Action(() => {
					Assert.AreEqual(3,WindowRig.Get<GridOD>(form,"gridMain").ListGridRows.Count);
					WindowRig.CallWith(form,"gridMain_CellDoubleClick",new ODGridClickEventArgs(0,2,MouseButtons.Left));
				}));
				return true;
			});
			if(isChanged) {
				StringAssert.Contains(string.Join("|",listMessages),"The changes to this plan are not saved.");
				Assert.AreEqual(0,patNumGoTo,"No: the plan stays open.");
				return;
			}
			Assert.AreEqual(listPatients[2].PatNum,patNumGoTo);
			Assert.AreEqual(DialogResult.Cancel,dialogResult);
		}
	}
}
