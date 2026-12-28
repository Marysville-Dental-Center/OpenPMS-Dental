// The Treatment Plan module's Discount: percent of the fee that the plan shows, the fee times the units, to the cent (owner, 2026-12-27;
// docs/port-notes/READS-TP.md, 2.5). The window is built in memory and never shown. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class TreatPlanDiscountDbTests {
		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		[DataTestMethod]
		[DataRow("33.35",1,"10","3.34")]//3.335: half a cent goes up; the same two cases are in the OpenPMS API's tests
		[DataRow("12.35",3,"15","5.56")]//5.5575
		[DataRow("100",0,"12.5","12.50")]//units are never below 1. This and 0 percent must stay so
		[DataRow("100",2,"0","0")]
		[DataRow("-33.35",1,"10","-3.34")]
		public void ThePercentageIsOfTheFeeTimesTheUnits(string fee,int unitQty,string percent,string discountExpected) {
			Procedure procedure=new Procedure { ProcFee=double.Parse(fee,CultureInfo.InvariantCulture),UnitQty=unitQty };
			Assert.AreEqual(double.Parse(discountExpected,CultureInfo.InvariantCulture),
				Procedures.GetPercentDiscount(procedure,decimal.Parse(percent,CultureInfo.InvariantCulture)));
		}

		[TestMethod]
		public void TheWindowSavesTheDiscountOfAllUnitsAndZeroClearsIt() {
			Patient patient=PatientT.CreatePatient("PlanDiscount");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"D2740",ProcStat.TP,"3",12.35);
			Procedure procedureOld=procedure.Copy();
			procedure.UnitQty=3;
			Procedures.Update(procedure,procedureOld);
			Save(procedure.ProcNum,"15");
			Assert.AreEqual(5.56,Procedures.GetOneProc(procedure.ProcNum,false).Discount);
			string logText=SecurityLogs.Refresh(patient.PatNum,new List<EnumPermType> { EnumPermType.TreatPlanDiscountEdit },0).Single().LogText;
			StringAssert.Contains(logText,"37.05");//the fee that the plan shows
			StringAssert.Contains(logText,"5.56");
			Save(procedure.ProcNum,"0");
			Assert.AreEqual(0,Procedures.GetOneProc(procedure.ProcNum,false).Discount);
		}

		private static IEnumerable<System.Windows.Forms.Button> GetButtons(System.Windows.Forms.Control control) {
			return control.Controls.Cast<System.Windows.Forms.Control>().SelectMany(GetButtons).Concat(control.Controls.OfType<System.Windows.Forms.Button>());
		}

		private static void Save(long procNum,string percent) {
			WindowRig.Run(() => {
				using FormTreatmentPlanDiscount formTreatmentPlanDiscount=new FormTreatmentPlanDiscount(new List<Procedure> { Procedures.GetOneProc(procNum,false) });
				WindowRig.Get<System.Windows.Forms.TextBox>(formTreatmentPlanDiscount,"textPercentage").Text=percent;
				WindowRig.Call(formTreatmentPlanDiscount,"butSave_Click");
			},form => {//the question whether to overwrite the discount: Yes
				System.Windows.Forms.Button? button=GetButtons(form).FirstOrDefault(x => x.Text.Replace("&","")=="Yes");
				if(button==null) {
					return false;
				}
				form.BeginInvoke(new System.Action(() => button.PerformClick()));
				return true;
			});
		}
	}
}
