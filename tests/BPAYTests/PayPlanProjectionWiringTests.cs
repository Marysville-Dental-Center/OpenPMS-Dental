// PAYPLAN-PROJ (docs/specs/payplan-projection.md): the dynamic payment plan window's wiring, from its source. A saved plan's rows to come are the
// OpenPMS API's (listProjectedPayPlanCharges, read again after each read of the plan from the database), with the note and no fallback when they
// cannot be read; unsaved terms keep the program's preview; Total Cost, Add Charge and both printouts follow; the sheet gets the window's charges to
// come. The logic itself is tested against the fake API in OpenPmsApiTests (PayPlanProjectionTests). Reads the source only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.IO;
using System.Text.RegularExpressions;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BPAYTests {
	[TestClass]
	public class PayPlanProjectionWiringTests {
		private static string Read(params string[] arrayParts) {
			return File.ReadAllText(TestDb.FindRepoFile(Path.Combine(arrayParts)));
		}

		private static string GetMethod(string source,string signature) {
			int index=source.IndexOf(signature);
			Assert.IsTrue(index>=0,signature);
			return source.Substring(index,source.IndexOf("\n\t\t}",index)-index);
		}

		[TestMethod]
		public void Window_SavedPlan_ReadsTheApisSchedule_UnsavedTermsKeepThePreview() {
			string form=Read("OpenPmsDental","Forms","FormPayPlanDynamic.cs");
			string fillCharges=GetMethod(form,"private bool FillCharges(");
			StringAssert.Contains(fillCharges,"GetScheduleCharges(terms)");
			Assert.IsFalse(fillCharges.Contains("GetPayPlanChargesForDynamicPaymentPlanSchedule"),"The rows come through GetScheduleCharges only.");
			string schedule=GetMethod(form,"private List<PayPlanCharge> GetScheduleCharges(");
			int indexSaved=schedule.IndexOf("if(!IsShowingSavedPlan(terms))");
			int indexPreview=schedule.IndexOf("GetPayPlanChargesForDynamicPaymentPlanSchedule");
			int indexRead=schedule.IndexOf("BillingChargesL.ReadPayPlanProjection(");
			int indexCombine=schedule.IndexOf("PayPlanProjections.Combine(_dynamicPaymentPlanData.ListPayPlanChargesDb,_payPlanProjection.ListCharges)");
			Assert.IsTrue(indexSaved>=0 && indexSaved<indexPreview && indexPreview<indexRead && indexRead<indexCombine,
				"Unsaved terms: the program's preview; the saved plan: the database's charges and the API's charges to come.");
			Assert.AreEqual(1,Regex.Matches(form,"GetPayPlanChargesForDynamicPaymentPlanSchedule").Count,"No other local schedule in the window.");
			StringAssert.Contains(GetMethod(form,"private void LoadPayDataFromDB("),"_payPlanProjection=null;");
			StringAssert.Contains(GetMethod(form,"private bool IsShowingSavedPlan("),"PayPlanProjections.AreTermsSaved(terms,_payPlanTermsSaved)");
		}

		[TestMethod]
		public void Window_ScheduleMissing_NoteTotalAddChargeAndPrint() {
			string form=Read("OpenPmsDental","Forms","FormPayPlanDynamic.cs");
			StringAssert.Contains(GetMethod(form,"private List<PayPlanCharge> GetScheduleCharges("),"ShowScheduleNote(_payPlanProjection.Note);");
			StringAssert.Contains(GetMethod(form,"private bool FillCharges("),"if(_isScheduleMissing) {\r\n\t\t\t\ttextTotalCost.Text=\"\";");
			StringAssert.Contains(GetMethod(form,"private void butAddCharge_Click("),"if(_isScheduleMissing)");
			StringAssert.Contains(GetMethod(form,"private void butPrint_Click("),"if(_isScheduleMissing)");
			StringAssert.Contains(GetMethod(form,"private void butSignPrint_Click("),"if(_isScheduleMissing)");
			string designer=Read("OpenPmsDental","Forms","FormPayPlanDynamic.Designer.cs");
			StringAssert.Contains(designer,"this.Controls.Add(this.labelScheduleNote);");
			StringAssert.Contains(designer,"this.labelScheduleNote.Visible = false;");
		}

		[TestMethod]
		public void Sheet_TakesTheWindowsChargesToCome() {
			string form=Read("OpenPmsDental","Forms","FormPayPlanDynamic.cs");
			StringAssert.Contains(GetMethod(form,"private Sheet PayPlanToSheet("),"SheetDataTableUtil.ParamPayPlanChargesToCome");
			string sheet=Read("OpenPmsDentalBusiness","SheetFramework","SheetDataTableUtil.cs");
			StringAssert.Contains(GetMethod(sheet,"private static DataTable GetTable_DynamicPayPlanMain("),
				"SheetParameter.GetParamByName(sheet.Parameters,ParamPayPlanChargesToCome)?.ParamValue is List<PayPlanCharge> listChargesToCome");
		}

		[TestMethod]
		public void PlanBusy_TheWindowOpensWithTheChargesItHas() {
			string logic=Read("OpenPmsDental","Logic","BillingChargesL.cs");
			string issue=GetMethod(logic,"public static void IssueDynamicPayPlanCharges(");
			StringAssert.Contains(issue,"BillingChargesClient.GetFailureMessage(ex,BillingChargeTool.PayPlanCharges,billingChargesClient.Address)");
			StringAssert.Contains(issue,"The plan opens with the charges it has.");
			string client=Read("OpenPmsDentalBusiness","Api","Workflow","BillingCharges.cs");
			StringAssert.Contains(client,"apiException.Code==CodePlanBusy");
		}
	}
}
