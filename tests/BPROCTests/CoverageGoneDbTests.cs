// A coverage (patplan) whose subscription is gone, as old data has it: what the program fills or draws from the coverages comes without it. Each ended with an error, and each
// reading tried to repair it, and wrote into the Audit Trail that a subscription was deleted. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.SheetFramework;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class CoverageGoneDbTests {
		private const string GROUP="Sample group";
		private Patient _patient=null!;
		private long _planNum;

		///<summary>The first coverage names a subscription that is gone, the second is right.</summary>
		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_patient=PatientT.CreatePatient(suffix:"Gone",lName:"Sample",fName:"Jane");
			_planNum=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier("Sample Mutual").CarrierNum).PlanNum;
			DataCore.NonQ("UPDATE insplan SET GroupName='"+GROUP+"' WHERE PlanNum="+POut.Long(_planNum));
			Benefits.Insert(new Benefit { PlanNum=_planNum,BenefitType=InsBenefitType.Limitations,Percent=-1,MonetaryAmt=1000,TimePeriod=BenefitTimePeriod.CalendarYear,CoverageLevel=BenefitCoverageLevel.Individual });
			PatPlanT.CreatePatPlan(1,_patient.PatNum,987654321);
			PatPlanT.CreatePatPlan(2,_patient.PatNum,InsSubT.CreateInsSub(_patient.PatNum,_planNum).InsSubNum);
		}

		[TestCleanup]
		public void TestCleanup() {
			DataCore.NonQ("DELETE FROM patplan WHERE InsSubNum=987654321");
		}

		private static string CountRepairs() => DataCore.GetScalar("SELECT CONCAT((SELECT COUNT(*) FROM insplan),' ',(SELECT COUNT(*) FROM securitylog WHERE PermType="+POut.Int((int)EnumPermType.InsPlanEditSub)+"))");

		[TestMethod]
		public void TheRepairedList_IsWithoutIt_AndNothingIsWritten() {
			string count=CountRepairs();
			Assert.IsFalse(PatPlans.IsPatPlanListValid(PatPlans.Refresh(_patient.PatNum)));
			Assert.AreEqual(count,CountRepairs(),"No blank plan, and no line in the Audit Trail of a subscription that was deleted.");
			Assert.AreEqual(2,PatPlans.RefreshRepaired(_patient.PatNum).Single().Ordinal);
			Assert.AreEqual(2,PatPlans.Refresh(_patient.PatNum).Count,"Nothing is deleted: that is Database Maintenance's.");
		}

		///<summary>New Claim and New Medical Claim of the Account: what they choose the plan from.</summary>
		[TestMethod]
		public void WhatANewClaimIsMadeFrom() {
			AccountModules.CreateClaimData createClaimData=AccountModules.GetCreateClaimData(_patient,Patients.GetFamily(_patient.PatNum));
			Assert.AreEqual(2,createClaimData.ListPatPlans.Single().Ordinal);
		}

		///<summary>A list that nobody has looked at.</summary>
		[TestMethod]
		public void TheOrdinals_AreThoseOfTheCoveragesWithAPlan() {
			List<PatPlan> listPatPlans=PatPlans.Refresh(_patient.PatNum);
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(Patients.GetFamily(_patient.PatNum));
			List<InsPlan> listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
			Assert.AreEqual((2,0,0),(PatPlans.GetOrdinal(PriSecMed.Primary,listPatPlans,listInsPlans,listInsSubs),PatPlans.GetOrdinal(PriSecMed.Secondary,listPatPlans,listInsPlans,listInsSubs),
				PatPlans.GetOrdinal(PriSecMed.Medical,listPatPlans,listInsPlans,listInsSubs)));
		}

		///<summary>For a medical code: no coverage is medical, so it is the dental one's or the provider's.</summary>
		[TestMethod]
		public void TheMedicalFeeSchedule() {
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(Patients.GetFamily(_patient.PatNum));
			List<InsPlan> listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
			List<PatPlan> listPatPlans=PatPlans.Refresh(_patient.PatNum);
			Assert.AreEqual(FeeScheds.GetFeeSched(_patient,listInsPlans,listPatPlans,listInsSubs,0),FeeScheds.GetMedFeeSched(_patient,listInsPlans,listPatPlans,listInsSubs,0));
		}

		///<summary>What a new procedure of the schedule gets its fee from.</summary>
		[TestMethod]
		public void WhatAFeeIsWorkedOutFrom() {
			Assert.AreEqual(0,ProcFeeHelper.GetData(_patient.PatNum,null).ListBenefitsPrimary.Count);
		}

		[TestMethod]
		public void WhatIsLeftOfTheBenefits() {
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(Patients.GetFamily(_patient.PatNum));
			List<PatPlan> listPatPlans=PatPlans.Refresh(_patient.PatNum);
			List<CoverageLeft> listCoverages=BenefitsLeft.GetCoverages(_patient,listPatPlans,listInsSubs,InsPlans.RefreshForSubList(listInsSubs),Benefits.Refresh(listPatPlans,listInsSubs),null,DateTime.Today);
			Assert.AreEqual(listPatPlans[1].PatPlanNum,listCoverages.Single().PatPlanNum);
			listPatPlans.Add(PatPlanT.CreatePatPlan(3,_patient.PatNum,listPatPlans[1].InsSubNum));
			listCoverages=BenefitsLeft.GetCoverages(_patient,listPatPlans,listInsSubs,InsPlans.RefreshForSubList(listInsSubs),Benefits.Refresh(listPatPlans,listInsSubs),null,DateTime.Today);
			CollectionAssert.AreEqual(listPatPlans.Skip(1).Select(x => x.PatPlanNum).ToList(),listCoverages.Select(x => x.PatPlanNum).ToList(),"The first two that have a plan.");
		}

		[TestMethod]
		public void TheEstimatesOfAProcedure() {
			Procedure procedure=ProcedureT.CreateProcedure(_patient,ProcedureCodeT.CreateProcCode("Z7436").ProcCode,ProcStat.TP,"",100);
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(Patients.GetFamily(_patient.PatNum));
			List<PatPlan> listPatPlans=PatPlans.Refresh(_patient.PatNum);
			Procedures.ComputeEstimates(procedure,_patient.PatNum,new List<ClaimProc>(),true,InsPlans.RefreshForSubList(listInsSubs),listPatPlans,Benefits.Refresh(listPatPlans,listInsSubs),30,listInsSubs);
			Assert.IsTrue(ClaimProcs.RefreshForProc(procedure.ProcNum).Any(x => x.PlanNum==_planNum),"Of the coverage that is right.");
		}

		///<summary>The two tables of benefits of a printed treatment plan.</summary>
		[TestMethod]
		[DataRow("TreatPlanBenefitsFamily")]
		[DataRow("TreatPlanBenefitsIndividual")]
		public void ATreatmentPlansBenefits(string gridType) {
			Sheet sheet=new Sheet { SheetType=SheetTypeEnum.TreatmentPlan,PatNum=_patient.PatNum,Parameters=new List<SheetParameter> {
				new SheetParameter(true,"TreatPlan") { ParamValue=new TreatPlan { PatNum=_patient.PatNum } },new SheetParameter(true,"checkShowIns") { ParamValue=true } } };
			DataTable table=SheetDataTableUtil.GetDataTableForGridType(sheet,null,gridType,null,null);
			Assert.AreEqual(gridType=="TreatPlanBenefitsFamily" ? 2 : 6,table.Rows.Count);
			if(gridType=="TreatPlanBenefitsIndividual") {
				Assert.AreEqual("1000.00",table.Rows[0]["Primary"],"Of the coverage that is right.");
			}
		}

		[TestMethod]
		public void TheWordsOfAPlan_InALetter() {
			Sheet sheet=new Sheet { SheetType=SheetTypeEnum.PatientLetter,PatNum=_patient.PatNum,DateTimeSheet=DateTime.Now,Description="Synthetic",Parameters=new List<SheetParameter> {
				new SheetParameter(true,"PatNum") { ParamValue=_patient.PatNum } },
				SheetFields=new List<SheetField> { new SheetField { SheetFieldNum=1,FieldType=SheetFieldType.StaticText,FieldName="",FieldValue="[insPlanGroupName]" } } };
			SheetFiller.FillFields(sheet);
			Assert.AreEqual(GROUP,sheet.SheetFields[0].FieldValue);
		}

		[TestMethod]
		public void APatientFormAndAnEForm() {
			Sheet sheet=SheetUtil.CreateSheet(SheetsInternal.GetSheetDef(SheetInternalType.PatientRegistration),_patient.PatNum);
			SheetParameter.SetParameter(sheet,"PatNum",_patient.PatNum);
			SheetFiller.FillFields(sheet);
			Assert.AreEqual(GROUP,sheet.SheetFields.First(x => x.FieldName=="ins1GroupName").FieldValue);
			EForm eForm=new EForm { PatNum=_patient.PatNum,ListEFormFields=new List<EFormField> { new EFormField { FieldType=EnumEFormFieldType.TextField,DbLink="ins1GroupName",ValueString="",ValueLabel="" } } };
			EFormFiller.FillFields(eForm);
			Assert.AreEqual(GROUP,eForm.ListEFormFields[0].ValueString);
		}
	}
}
