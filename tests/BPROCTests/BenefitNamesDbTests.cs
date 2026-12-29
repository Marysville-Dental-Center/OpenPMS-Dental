// Benefits for a code group or a single code are named where staff and patients read them. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class BenefitNamesDbTests {
		private Patient _patient=null!;
		private long _planNum;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_patient=PatientT.CreatePatient(lName:"Sample",fName:"Jane");
			_planNum=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier("Sample Mutual").CarrierNum).PlanNum;
			PatPlanT.CreatePatPlan(1,_patient.PatNum,InsSubT.CreateInsSub(_patient.PatNum,_planNum).InsSubNum);
			long codeGroupNum=CodeGroupT.Upsert("Test Implants","Z7434").CodeGroupNum;
			long codeNum=ProcedureCodeT.CreateProcCode("Z7435").CodeNum;
			void Add(InsBenefitType insBenefitType,int percent,double amount,long codeGroup=0,long code=0,long covCat=0) {
				Benefits.Insert(new Benefit { PlanNum=_planNum,BenefitType=insBenefitType,Percent=percent,MonetaryAmt=amount,TimePeriod=BenefitTimePeriod.CalendarYear,CodeGroupNum=codeGroup,CodeNum=code,CovCatNum=covCat,
					CoverageLevel=insBenefitType==InsBenefitType.Deductible ? BenefitCoverageLevel.Individual : BenefitCoverageLevel.None });
			}
			Add(InsBenefitType.Deductible,-1,50);
			Add(InsBenefitType.Deductible,-1,75,codeGroup:codeGroupNum);
			Add(InsBenefitType.Deductible,-1,25,code:codeNum);
			Add(InsBenefitType.CoInsurance,40,-1,codeGroup:codeGroupNum);
			Add(InsBenefitType.CoInsurance,60,-1,code:codeNum);
			Add(InsBenefitType.CoInsurance,80,-1,covCat:CovCats.GetForEbenCat(EbenefitCategory.Restorative).CovCatNum);
		}

		[TestMethod]
		public void TheFamilyModule_NamesTheCodesOfADeductible() {
			List<string> listRows=new List<string>();
			WindowRig.Run(() => {
				using Form form=new Form { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false,ClientSize=new Size(1500,900) };
				ControlFamily controlFamily=new ControlFamily { Dock=DockStyle.Fill };
				form.Controls.Add(controlFamily);
				form.Show();
				controlFamily.InitializeOnStartup();
				controlFamily.ModuleSelected(_patient.PatNum);
				listRows=WindowRig.Get<GridOD>(controlFamily,"gridIns").ListGridRows.Where(x => x.Cells.Count>1).Select(x => x.Cells[0].Text.Trim()+": "+x.Cells[1].Text.Trim()).ToList();
			});
			string rows=string.Join("\n",listRows);
			foreach(string row in new[] { "Deductible: $50","Deductible Test Implants: $75","Deductible Z7435-: $25","Test Implants %: 40%","Z7435- %: 60%" }) {
				Assert.AreEqual(1,listRows.Count(x => x==row),row+" in\n"+rows);
			}
		}

		[TestMethod]
		public void ASheet_NamesTheCodesOfAPercentage() {
			Sheet sheet=new Sheet { SheetType=SheetTypeEnum.PatientLetter,PatNum=_patient.PatNum,DateTimeSheet=DateTime.Now,Description="Synthetic",Parameters=new List<SheetParameter> {
				new SheetParameter(true,"PatNum") { ParamValue=_patient.PatNum } },
				SheetFields=new List<SheetField> { new SheetField { SheetFieldNum=1,FieldType=SheetFieldType.StaticText,FieldName="",FieldValue="[insPercentages]" } } };
			SheetFiller.FillFields(sheet);
			CollectionAssert.AreEquivalent(new[] { "Test Implants 40%","Z7435- 60%",CovCats.GetDesc(CovCats.GetForEbenCat(EbenefitCategory.Restorative).CovCatNum)+" 80%" },
				sheet.SheetFields[0].FieldValue.Split(new[] { ",  " },StringSplitOptions.None),sheet.SheetFields[0].FieldValue);
		}
	}
}
