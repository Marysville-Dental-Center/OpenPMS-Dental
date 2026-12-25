// BUGS-INSURANCE (docs/specs/api-insurance-setup.md, section 9): deleting and merging plans (bugs 13, 16, 17, 25 and the billing overrides), the
// carrier split (21), the hours for verification (6), the 834 import (8 to 10), the sheet import (18) and the automatic drop of a discount plan (22),
// on the scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using static M2INSPLANTests.InsTestData;

namespace M2INSPLANTests {
	[TestClass]
	public class InsuranceFixesDbTests {
		[TestInitialize]
		public void TestInitialize() {
			InsPlanDb.Begin();
		}

		private static long NewBlueBookRow(InsPlan insPlan) {
			return OpenPmsDentalBusiness.Crud.InsBlueBookCrud.Insert(new InsBlueBook { PlanNum=insPlan.PlanNum,CarrierNum=insPlan.CarrierNum,GroupNum=insPlan.GroupNum,ClaimType="P",
				ProcDate=DateTime.Today });
		}

		#region Database Maintenance
		///<summary>Bug 39: two limits of a plan that differ only in their teeth were duplicates, and one was deleted.</summary>
		[TestMethod]
		public void DuplicateBenefits_SameButForTheirTeeth_BothStay() {
			InsPlan plan=NewPlan();
			long NewBenefit(string? toothRange) {
				return Benefits.Insert(new Benefit { PlanNum=plan.PlanNum,CodeNum=31,BenefitType=InsBenefitType.Limitations,Percent=-1,MonetaryAmt=-1,Quantity=2,
					QuantityQualifier=BenefitQuantity.Years,TimePeriod=BenefitTimePeriod.None,CoverageLevel=BenefitCoverageLevel.None,ToothRange=toothRange });
			}
			long benefitNumFirst=NewBenefit("3,14");
			long benefitNumOtherTeeth=NewBenefit("19,30");
			long benefitNumAll=NewBenefit("");
			long benefitNumCopy=NewBenefit("3,14");
			long benefitNumAllCopy=NewBenefit("");
			DataCore.NonQ("UPDATE benefit SET ToothRange=NULL WHERE BenefitNum="+POut.Long(benefitNumAllCopy));//null and blank both mean every tooth
			StringAssert.Contains(DatabaseMaintenances.BenefitsWithExactDuplicatesForInsPlan(false,DbmMode.Check),"Duplicate benefits found");
			DatabaseMaintenances.BenefitsWithExactDuplicatesForInsPlan(true,DbmMode.Fix);
			Assert.AreEqual("",DatabaseMaintenances.BenefitsWithExactDuplicatesForInsPlan(false,DbmMode.Check),"None left.");
			List<long> listBenefitNums=DataCore.GetTable("SELECT BenefitNum FROM benefit WHERE PlanNum="+POut.Long(plan.PlanNum)+" ORDER BY BenefitNum")
				.Select().Select(x => PIn.Long(x["BenefitNum"].ToString())).ToList();
			CollectionAssert.AreEqual(new List<long> { benefitNumFirst,benefitNumOtherTeeth,benefitNumAll },listBenefitNums,"The first of each stays.");
			Assert.IsFalse(listBenefitNums.Contains(benefitNumCopy));
		}
		#endregion Database Maintenance

		#region Global Update Fees
		///<summary>Bug 41: the two lists were swapped, so a plan's own exclusions were not found, and those of unrelated plans were.</summary>
		[TestMethod]
		public void BenefitsForPlansAndPatPlans_ThoseOfTheListsGiven_OneListMayBeEmpty() {
			InsPlan plan=NewPlan();
			Covered covered=Cover(plan.PlanNum);
			long patPlanNum=covered.PatPlan.PatPlanNum;
			long NewExclusion(long planNum,long patPlanNumBenefit) {
				return Benefits.Insert(new Benefit { PlanNum=planNum,PatPlanNum=patPlanNumBenefit,CodeNum=31,BenefitType=InsBenefitType.Exclusions,Percent=-1,MonetaryAmt=-1,
					TimePeriod=BenefitTimePeriod.None,CoverageLevel=BenefitCoverageLevel.None });
			}
			long benefitNumPlan=NewExclusion(plan.PlanNum,0);
			long benefitNumPatPlan=NewExclusion(0,patPlanNum);
			long planNumOther=plan.PlanNum+500000;
			NewExclusion(0,planNumOther);//a patient's plan whose number is that of the plan asked for
			NewExclusion(patPlanNum+900000,0);//never planNumOther, also when the two numbers are equal
			List<long> Get(List<long> listPlanNums,List<long> listPatPlanNums) {
				return Benefits.GetAllForPlanNumsAndPatPlanNums(listPlanNums,listPatPlanNums).Select(x => x.BenefitNum).OrderBy(x => x).ToList();
			}
			CollectionAssert.AreEqual(new List<long> { benefitNumPlan,benefitNumPatPlan },Get(new List<long> { plan.PlanNum },new List<long> { patPlanNum }));
			CollectionAssert.AreEqual(new List<long> { benefitNumPlan },Get(new List<long> { plan.PlanNum,0 },new List<long> { 0 }),"Nobody of the batch has a benefit of their own.");
			CollectionAssert.AreEqual(new List<long> { benefitNumPatPlan },Get(new List<long>(),new List<long> { patPlanNum }));
			Assert.AreEqual(0,Get(new List<long> { planNumOther },new List<long>()).Count,"Not a benefit of the patient's plan with that number.");
		}

		///<summary>The clinics were counted by their active planned procedures alone, though the inactive ones are updated too.</summary>
		[TestMethod]
		public void GlobalUpdateFees_AClinicWithInactivePlannedProceduresOnly_IsUpdated() {
			Clinic clinic=new Clinic { Abbr="SynthTPi",Description="Synthetic clinic" };
			Clinics.Insert(clinic);
			Clinics.RefreshCache();
			FeeSched feeSched=new FeeSched { Description="Synthetic update",FeeSchedType=FeeScheduleType.Normal };
			FeeScheds.Insert(feeSched);
			FeeScheds.RefreshCache();
			long codeNum=PIn.Long(DataCore.GetScalar("SELECT MIN(CodeNum) FROM procedurecode"));
			Fees.Insert(new Fee { FeeSched=feeSched.FeeSchedNum,CodeNum=codeNum,Amount=150 });
			Patient patient=NewPatient();
			DataCore.NonQ("UPDATE patient SET FeeSched="+POut.Long(feeSched.FeeSchedNum)+" WHERE PatNum="+POut.Long(patient.PatNum));
			long procNum=OpenPmsDentalBusiness.Crud.ProcedureCrud.Insert(new Procedure { PatNum=patient.PatNum,CodeNum=codeNum,ProcStatus=ProcStat.TPi,ProcFee=100,ClinicNum=clinic.ClinicNum,
				ProcDate=DateTime.Today,DateTP=DateTime.Today });
			Assert.AreEqual(1,Procedures.GlobalUpdateFees(Fees.GetByClinicNum(0),clinic.ClinicNum,clinic.Abbr));
			Assert.AreEqual(150,Procedures.GetOneProc(procNum,false).ProcFee);
		}
		#endregion Global Update Fees

		#region Delete and merge
		[TestMethod]
		public void DeletingASubscription_ClearsThePlanOfEveryPatientsAppointments() {
			InsPlan plan=NewPlan();
			Covered covered=Cover(plan.PlanNum);
			Covered other=Cover(plan.PlanNum);
			Patient dependent=NewPatient(guarantor:covered.Patient.PatNum);
			NewPatPlan(dependent.PatNum,covered.InsSub.InsSubNum);
			long aptNum=NewAppt(covered.Patient.PatNum,plan.PlanNum).AptNum;
			long aptNumDependent=NewAppt(dependent.PatNum,plan.PlanNum).AptNum;
			long aptNumOther=NewAppt(other.Patient.PatNum,plan.PlanNum).AptNum;
			InsSubs.DeleteAndUpdateAppts(covered.InsSub.InsSubNum);
			Assert.AreEqual(0,Appointments.GetOneApt(aptNum).InsPlan1);
			Assert.AreEqual(0,Appointments.GetOneApt(aptNumDependent).InsPlan1,"The family member it also covered.");
			Assert.AreEqual(plan.PlanNum,Appointments.GetOneApt(aptNumOther).InsPlan1,"Another subscription of the plan.");
		}

		[TestMethod]
		public void DeletingAPlan_ClearsThePlanOfEveryPatientsAppointments() {
			InsPlan plan=NewPlan();
			Covered covered=Cover(plan.PlanNum);
			Patient dependent=NewPatient(guarantor:covered.Patient.PatNum);
			NewPatPlan(dependent.PatNum,covered.InsSub.InsSubNum);
			long aptNumDependent=NewAppt(dependent.PatNum,plan.PlanNum).AptNum;
			InsPlans.DeleteAndUpdateAppts(plan);
			Assert.IsNull(InsPlans.GetPlan(plan.PlanNum,new List<InsPlan>()));
			Assert.AreEqual(0,Appointments.GetOneApt(aptNumDependent).InsPlan1);
		}

		[TestMethod]
		public void Merge_KeepsTheBillingOverridesTheKeptPlanLacks() {
			InsPlan planKept=NewPlan();
			InsPlan planOther=NewPlan();
			Covered covered=Cover(planOther.PlanNum);
			void NewOverride(long planNum,long codeNum,NoBillInsOverride value) {
				InsPlanPreferences.Insert(new InsPlanPreference { PlanNum=planNum,FKey=codeNum,FKeyType=InsPlanPrefFKeyType.ProcCodeNoBillIns,
					ValueString=POut.Enum(value) });
			}
			NewOverride(planKept.PlanNum,31,NoBillInsOverride.BillToIns);
			NewOverride(planOther.PlanNum,31,NoBillInsOverride.DoNotUsuallyBillToIns);
			NewOverride(planOther.PlanNum,32,NoBillInsOverride.DoNotUsuallyBillToIns);
			InsPlanMergeResult result=InsPlans.Merge(new List<InsPlan> { planKept,planOther },planKept);
			Assert.IsNull(result.ExceptionStopped);
			CollectionAssert.AreEqual(new List<long> { planOther.PlanNum },result.ListPlanNumsMerged);
			Assert.AreEqual(planKept.PlanNum,GetSub(covered.InsSub.InsSubNum).PlanNum);
			Assert.AreEqual(POut.Enum(NoBillInsOverride.BillToIns),
				InsPlanPreferences.GetOne(31,InsPlanPrefFKeyType.ProcCodeNoBillIns,planKept.PlanNum).ValueString,"The kept plan's own stays.");
			Assert.AreEqual(POut.Enum(NoBillInsOverride.DoNotUsuallyBillToIns),
				InsPlanPreferences.GetOne(32,InsPlanPrefFKeyType.ProcCodeNoBillIns,planKept.PlanNum)?.ValueString,"One it had not comes along.");
			Assert.AreEqual(0,Count("insplanpreference WHERE PlanNum="+planOther.PlanNum));
			Assert.AreEqual("",PrefC.GetStringNoCache(PrefName.InsPlanMergeInProgress));
			Assert.AreEqual(1,Count("securitylog WHERE PermType="+(int)EnumPermType.InsPlanMerge+" AND LogText LIKE 'Merged%#"+planOther.PlanNum
				+" into %#"+planKept.PlanNum+"%'"));
		}

		[TestMethod]
		public void Merge_ThatFails_DoesNotKeepOtherComputersOut() {
			InsPlan planKept=NewPlan();
			InsPlan planOther=NewPlan();
			//A plan that is gone from the list in memory: the unexpected failure.
			InsPlanMergeResult result=InsPlans.Merge(new List<InsPlan> { planOther,null! },planKept);
			Assert.IsNotNull(result.ExceptionStopped);
			CollectionAssert.AreEqual(new List<long> { planOther.PlanNum },result.ListPlanNumsMerged);
			Assert.AreEqual("",PrefC.GetStringNoCache(PrefName.InsPlanMergeInProgress));
		}

		[TestMethod]
		public void BenefitsDeleteForPlan_APlanWithBenefits() {
			InsPlan plan=NewPlan();
			NewBenefit(plan.PlanNum,1000);
			NewBenefit(plan.PlanNum,50);
			Benefits.DeleteForPlan(plan.PlanNum);
			Assert.AreEqual("",GetAmounts(plan.PlanNum));
		}

		[TestMethod]
		public void ChangingThePlanTypeInBulk_DeletesTheBlueBookRows() {
			InsPlan planToPpo=NewPlan();
			InsPlan planStays=NewPlan();
			InsPlan planOther=NewPlan();
			NewBlueBookRow(planToPpo);
			NewBlueBookRow(planStays);
			NewBlueBookRow(planOther);
			InsPlans.ChangeInsPlanTypes(new List<long> { planToPpo.PlanNum },"p",enableBlueBook:false);
			InsPlans.ChangeInsPlanTypes(new List<long> { planStays.PlanNum },"",enableBlueBook:true);
			Assert.AreEqual(0,Count("insbluebook WHERE PlanNum="+planToPpo.PlanNum));
			Assert.AreEqual(1,Count("insbluebook WHERE PlanNum="+planStays.PlanNum));
			Assert.AreEqual(1,Count("insbluebook WHERE PlanNum="+planOther.PlanNum));
			DatabaseMaintenances.UpdateInsurancePlanType("Percentage");//every category percentage plan
			Assert.AreEqual(0,Count("insbluebook WHERE PlanNum IN("+planStays.PlanNum+","+planOther.PlanNum+")"));
		}
		#endregion Delete and merge

		#region Carrier split (21)
		private static Carrier NewFullCarrier() {
			return NewCarrier(x => {
				x.ElectID="98765";
				x.Phone="(503)555-0101";
				x.TIN="123456789";
				x.PreAuthCodes="D2740";
				x.EraAutomationOverride=EraAutomationMode.FullyAutomatic;
				x.CarrierGroupName=7;
				x.IsCoinsuranceInverted=true;
				x.IsHidden=true;
			});
		}

		///<summary>What the plan window has of a carrier: the nine fields it shows.</summary>
		private static Carrier GetForm(Carrier carrier) {
			return new Carrier { CarrierName=carrier.CarrierName,Address=carrier.Address,Address2=carrier.Address2,City=carrier.City,State=carrier.State,
				Zip=carrier.Zip,Phone=carrier.Phone,ElectID=carrier.ElectID,NoSendElect=carrier.NoSendElect };
		}

		[TestMethod]
		public void CarrierSplit_KeepsTheOtherFields() {
			Carrier carrierOld=NewFullCarrier();
			Carrier carrierForm=GetForm(carrierOld);
			carrierForm.Address="1 Example St";
			long carrierNum=Carriers.GetIdentical(carrierForm,carrierOld).CarrierNum;
			Carrier carrierNew=Carriers.GetCarrierDB(carrierNum);
			Assert.AreNotEqual(carrierOld.CarrierNum,carrierNum);
			Assert.AreEqual("1 Example St",carrierNew.Address);
			Assert.AreEqual("123456789",carrierNew.TIN);
			Assert.AreEqual("D2740",carrierNew.PreAuthCodes);
			Assert.AreEqual(EraAutomationMode.FullyAutomatic,carrierNew.EraAutomationOverride);
			Assert.AreEqual(7,carrierNew.CarrierGroupName);
			Assert.IsTrue(carrierNew.IsCoinsuranceInverted);
			Assert.IsFalse(carrierNew.IsHidden,"A plan uses it now.");
			Assert.AreEqual("",Carriers.GetCarrierDB(carrierOld.CarrierNum).Address);
			Assert.AreEqual(carrierNum,Carriers.GetIdenticalNum(carrierForm,carrierOld),"Found the next time.");
		}

		[TestMethod]
		public void CarrierSplit_AnotherNameAndElectronicId_IsAnotherPayer() {
			Carrier carrierOld=NewFullCarrier();
			Carrier carrierForm=GetForm(carrierOld);
			carrierForm.CarrierName="Another Synthetic Dental "+Next();
			carrierForm.ElectID="11111";
			Carrier carrierNew=Carriers.GetCarrierDB(Carriers.GetIdentical(carrierForm,carrierOld).CarrierNum);
			Assert.AreEqual("",carrierNew.TIN);
			Assert.AreEqual(0,carrierNew.CarrierGroupName);
		}
		#endregion Carrier split (21)

		#region Hours for verification (6)
		[TestMethod]
		public void HoursForVerification_EachUsesItsOwnDays() {
			Covered covered=Cover(NewPlan().PlanNum);
			Appointment appointment=NewAppt(covered.Patient.PatNum,covered.InsSub.PlanNum);
			DataCore.NonQ("UPDATE appointment SET SecDateTEntry='2020-01-01' WHERE AptNum="+appointment.AptNum);
			InsVerify insVerify=new InsVerify { AptNum=appointment.AptNum,PlanNum=covered.InsSub.PlanNum,AppointmentDateTime=appointment.AptDateTime,
				DateLastVerified=appointment.AptDateTime.Date.AddDays(-32) };
			//Verified 32 days before the appointment: good for 30 days as benefits, for 31 as enrollment. The list looks 60 days ahead.
			double hoursBenefits=InsVerifies.SetTimeAvailableForVerify(insVerify,PlanToVerify.InsuranceBenefits,appointmentScheduledDays:60,
				insBenefitEligibilityDays:30,patientEnrollmentDays:31).HoursAvailableForVerification;
			double hoursEnrollment=InsVerifies.SetTimeAvailableForVerify(insVerify,PlanToVerify.PatientEligibility,appointmentScheduledDays:60,
				insBenefitEligibilityDays:30,patientEnrollmentDays:31).HoursAvailableForVerification;
			Assert.AreEqual(2*24+9,hoursBenefits);
			Assert.AreEqual(1*24+9,hoursEnrollment);
			//The two callers swapped the two numbers of days, which only their source shows: they name them now.
			foreach(string file in new[] { Path.Combine("OpenPmsDental","Forms","FormInsVerificationList.cs"),
				Path.Combine("OpenPmsDentalBusiness","Data Interface","InsVerifies.cs") })
			{
				string source=File.ReadAllText(TestDb.FindRepoFile(file));
				string[] arrayCalls=source.Split(new[] { "SetTimeAvailableForVerify(insVerifyGridObject" },StringSplitOptions.None).Skip(1).ToArray();
				Assert.IsTrue(arrayCalls.Length>0,file);
				foreach(string call in arrayCalls.Select(x => x.Substring(0,x.IndexOf(");",StringComparison.Ordinal)))) {
					StringAssert.Contains(call,"insBenefitEligibilityDays:");
					StringAssert.Contains(call,"patientEnrollmentDays:");
				}
			}
		}
		#endregion Hours for verification (6)

		#region 834 import (8 to 10)
		private static X834 Get834(Patient patient,string carrierName,string subscriberId,string groupNum,string maintenance="001",string medicare="A",
			string relation="18")
		{
			string text="ISA*00*          *00*          *ZZ*SENDER         *ZZ*RECEIVER       *201209*0602*=*00501*001423769*0*P*>~\n"
				+"GS*BE*SENDER*RECEIVER*20201209*0602*1*X*005010X220A1~\nST*834*1*005010X220A1~\nBGN*00*1*20201209*0602****2~\n"
				+"N1*P5*"+carrierName+"*FI*930000000~\nN1*IN*"+carrierName+"*FI*930000000~\n"
				+"INS*Y*"+relation+"*001*33*A*"+medicare+"~\nREF*0F*"+subscriberId+"~\nREF*1L*"+groupNum+"~\nREF*23*"+subscriberId+"~\n"
				+"NM1*IL*1*"+patient.LName+"*"+patient.FName+"****34*000000000~\nN3*1 Example St~\nN4*Salem*OR*99999~\n"
				+"DMG*D8*"+patient.Birthdate.ToString("yyyyMMdd")+"*F**N~\n"
				+"HD*"+maintenance+"**DEN*N*IND~\nDTP*348*D8*20200101~\nDTP*349*D8*20301231~\nSE*15*1~\nGE*1*1~\nIEA*1*001423769~";
			X834 x834=new X834(new X12object(text));
			//The import moves the file to an Archive folder beside it; without the file it would show a message, which no test can answer.
			x834.FilePath=Path.Combine(Path.GetTempPath(),"BugsInsurance_"+Guid.NewGuid().ToString("N"),"test.834");
			Directory.CreateDirectory(Path.GetDirectoryName(x834.FilePath)!);
			File.WriteAllText(x834.FilePath,text);
			return x834;
		}

		private static EtransL.ImportInsurancePlansReturnData Import(X834 x834,Patient patient) {
			try {
				return EtransL.ImportInsurancePlansUsingPatientLimited(x834,new List<PatientFor834Import> { new PatientFor834Import(patient) },
					doCreatePatient:false,doCreateEmployer:false,doDropExistingInsurance:false);
			}
			finally {
				Directory.Delete(Path.GetDirectoryName(x834.FilePath)!,true);
			}
		}

		[TestMethod]
		public void Import834_KeepsTheFilingCode_AndFindsThePlanTheNextTime() {
			Patient patient=NewPatient();
			string carrierName="Import Dental "+Next();
			string subscriberId="IMP"+Next();
			Import(Get834(patient,carrierName,subscriberId,"G1"),patient);
			InsPlan plan=InsPlans.GetByCarrierName(carrierName).Single();
			Assert.AreNotEqual(0,plan.FilingCode,"Medicare part A of the file.");
			for(int i=0;i<2;i++) {
				Import(Get834(patient,carrierName,subscriberId,"G1"),patient);
				Assert.AreEqual(1,InsPlans.GetByCarrierName(carrierName).Count,"No second plan.");
			}
			//A plan imported before the fix has no filing code: it is still the plan, and gets it.
			DataCore.NonQ("UPDATE insplan SET FilingCode=0,RxBIN='123456' WHERE PlanNum="+plan.PlanNum);
			Import(Get834(patient,carrierName,subscriberId,"G1"),patient);
			Assert.AreEqual(plan.FilingCode,InsPlans.GetByCarrierName(carrierName).Single().FilingCode);
			DataCore.NonQ("UPDATE insplan SET PlanType='p',PlanNote='Edited in the program' WHERE PlanNum="+plan.PlanNum);
			Import(Get834(patient,carrierName,subscriberId,"G1"),patient);
			Assert.AreEqual("Edited in the program",InsPlans.GetByCarrierName(carrierName).Single().PlanNote,"No second plan, and the edits stay.");
		}

		[TestMethod]
		public void Import834_Drop_OfAPlanEditedSince_IsLoggedAndGoesOn() {
			Patient patient=NewPatient();
			string carrierName="Import Dental "+Next();
			string subscriberId="IMP"+Next();
			Import(Get834(patient,carrierName,subscriberId,"G1"),patient);
			InsPlan plan=InsPlans.GetByCarrierName(carrierName).Single();
			DataCore.NonQ("UPDATE insplan SET PlanNote='Edited in the program' WHERE PlanNum="+plan.PlanNum);
			EtransL.ImportInsurancePlansReturnData returnData=Import(Get834(patient,carrierName,subscriberId,"G1",maintenance:"002"),patient);
			Assert.AreEqual(1,returnData.droppedPatPlanCount);
			Assert.AreEqual(0,PatPlans.GetPatPlansForPat(patient.PatNum).Count);
			Assert.AreEqual(1,Count("securitylog WHERE PermType="+(int)EnumPermType.InsPlanDropPat+" AND PatNum="+patient.PatNum+" AND FKey="+plan.PlanNum));
		}

		///<summary>Bug 57: a payer without a name made a carrier without one. Its members stay in the file, and the result says so.</summary>
		[TestMethod]
		public void Import834_APayerWithoutAName_IsRefused() {
			Patient patient=NewPatient();
			long countCarriers=Count("carrier");
			EtransL.ImportInsurancePlansReturnData returnData=Import(Get834(patient,"","IMP"+Next(),"G1"),patient);
			Assert.AreEqual(countCarriers,Count("carrier"));
			Assert.AreEqual(0,PatPlans.GetPatPlansForPat(patient.PatNum).Count);
			Assert.AreEqual((1,0),(returnData.skippedPatsCount,returnData.updatedPatsCount));
			StringAssert.EndsWith(returnData.GetPayersRefusedText(),"The payer with tax ID 930000000: 1 members");
			Assert.AreEqual("",new EtransL.ImportInsurancePlansReturnData().GetPayersRefusedText());
		}

		///<summary>Bug 48.</summary>
		[TestMethod]
		public void Import834_TheAppointmentsGetThePlan_AndLoseItWithADrop() {
			Patient patient=NewPatient();
			long aptNum=NewAppt(patient.PatNum,0).AptNum;
			string carrierName="Import Dental "+Next();
			string subscriberId="IMP"+Next();
			Import(Get834(patient,carrierName,subscriberId,"G1"),patient);
			Assert.AreEqual(InsPlans.GetByCarrierName(carrierName).Single().PlanNum,Appointments.GetOneApt(aptNum).InsPlan1);
			Import(Get834(patient,carrierName,subscriberId,"G1",maintenance:"002"),patient);
			Assert.AreEqual(0,Appointments.GetOneApt(aptNum).InsPlan1);
		}

		[TestMethod]
		public void Import834_RelationshipChange_LogsTheOldOneAndTheNewOne() {
			Patient patient=NewPatient();
			string carrierName="Import Dental "+Next();
			string subscriberId="IMP"+Next();
			Import(Get834(patient,carrierName,subscriberId,"G1"),patient);
			Import(Get834(patient,carrierName,subscriberId,"G1",relation:"01"),patient);
			Assert.AreEqual(Relat.Spouse,PatPlans.GetPatPlansForPat(patient.PatNum).Single().Relationship);
			StringAssert.StartsWith(Scalar("SELECT LogText FROM securitylog WHERE PermType="+(int)EnumPermType.InsPlanEdit+" AND PatNum="+patient.PatNum),
				"Insurance plan relationship changed from Self to Spouse for carrier ");
		}

		[TestMethod]
		public void Import834_MatchingPlan_FullMatchFirst_ThenOneWithoutTheEmployer() {
			InsPlan insPlanNew=new InsPlan { GroupNum="G1",EmployerNum=5,FilingCode=3 };
			InsPlan insPlanBlank=new InsPlan { PlanNum=1,GroupNum="G1" };
			InsPlan insPlanFull=new InsPlan { PlanNum=2,GroupNum="G1",EmployerNum=5,FilingCode=3 };
			InsPlan insPlanOther=new InsPlan { PlanNum=3,GroupNum="G1",EmployerNum=6,FilingCode=3 };
			Assert.AreSame(insPlanFull,EtransL.GetInsPlanMatching834(new List<InsPlan> { insPlanBlank,insPlanOther,insPlanFull },insPlanNew));
			Assert.AreSame(insPlanBlank,EtransL.GetInsPlanMatching834(new List<InsPlan> { insPlanOther,insPlanBlank },insPlanNew));
			Assert.IsNull(EtransL.GetInsPlanMatching834(new List<InsPlan> { insPlanOther },insPlanNew));
			//The patient's own plan, edited in the program, is still the plan; not when the file has another group number or employer.
			InsPlan insPlanOwn=new InsPlan { PlanNum=4,GroupNum="G1",PlanType="p",FeeSched=9,PlanNote="Edited" };
			Assert.AreSame(insPlanOwn,EtransL.GetInsPlanMatching834(new List<InsPlan> { insPlanFull,insPlanOwn },insPlanNew,insPlanOwn));
			insPlanOwn.EmployerNum=6;
			Assert.AreSame(insPlanFull,EtransL.GetInsPlanMatching834(new List<InsPlan> { insPlanFull,insPlanOwn },insPlanNew,insPlanOwn));
			insPlanOwn.EmployerNum=0;
			insPlanOwn.GroupNum="G2";
			Assert.IsNull(EtransL.GetInsPlanMatching834(new List<InsPlan> { insPlanOwn },insPlanNew,insPlanOwn));
		}

		///<summary>TEXT-LENGTHS: the plan has the first 50 characters of the number, the file all of them: each import found another plan and edited or made one.</summary>
		[TestMethod]
		public void Import834_AGroupNumberLongerThanTheColumn_FindsItsPlan() {
			string groupNum=new string('7',30)+new string('8',30);
			InsPlan insPlan=NewPlan();
			insPlan.GroupNum=groupNum;
			InsPlans.Update(insPlan);
			InsPlan insPlanStored=InsPlans.GetPlan(insPlan.PlanNum,null);
			Assert.AreEqual(50,insPlanStored.GroupNum.Length);
			InsPlan insPlanNew=new InsPlan { GroupNum=InsPlans.FitGroupNum(groupNum),FilingCode=insPlanStored.FilingCode,EmployerNum=insPlanStored.EmployerNum };
			Assert.AreEqual(0,EtransL.GetContradictions834(insPlanStored,insPlanNew).Count);
			Assert.AreEqual(insPlan.PlanNum,InsPendings.GetPlanMatches(insPlanStored.CarrierNum,groupNum,"",onlyMatching:true).Single(x => x.PlanNum==insPlan.PlanNum).PlanNum);
		}
		#endregion 834 import (8 to 10)

		#region Sheet import (18)
		private static SheetImportInsurance NewSheetImport(InsPlan insPlanPicked,Patient patient) {
			return new SheetImportInsurance { InsPlanPicked=insPlanPicked,SubscriberPatNum=patient.PatNum,SubscriberID="SHEET1",
				CarrierNum=insPlanPicked.CarrierNum,GroupName=insPlanPicked.GroupName,GroupNum="Another",EmployerName="Synthetic Employer "+Next() };
		}

		[TestMethod]
		public void SheetImport_Cancel_LeavesNothingBehind() {
			InsPlan plan=NewPlan();
			Patient patient=NewPatient();
			SheetImportInsurance import=NewSheetImport(plan,patient);
			List<string> listAsked=new List<string>();
			Assert.IsFalse(import.Ask(x => { listAsked.Add(x); return x=="group num" ? DialogResult.Cancel : DialogResult.Yes; }));
			CollectionAssert.AreEqual(new List<string> { "employer","group num" },listAsked);
			Assert.AreEqual(0,Count("inssub WHERE Subscriber="+patient.PatNum));
			Assert.IsNull(Employers.GetByName(import.EmployerName));
		}

		[TestMethod]
		public void SheetImport_No_MakesOneSubscription_ToTheNewPlan() {
			InsPlan plan=NewPlan();
			Patient patient=NewPatient();
			SheetImportInsurance import=NewSheetImport(plan,patient);
			Assert.IsTrue(import.Ask(x => DialogResult.No));
			Assert.IsTrue(import.IsPlanNew);
			Assert.AreNotEqual(0,import.GetEmployerNumForNewPlan());
			InsPlan planNew=NewPlan();
			long insSubNum=import.SaveInsSub(planNew.PlanNum);
			Assert.AreEqual(insSubNum,InsSubs.GetListForSubscriber(patient.PatNum).Single().InsSubNum);
			Assert.AreEqual(planNew.PlanNum,GetSub(insSubNum).PlanNum);
		}

		[TestMethod]
		public void SheetImport_Yes_UsesTheSubscriptionThereIs() {
			InsPlan plan=NewPlan();
			Covered covered=Cover(plan.PlanNum);
			SheetImportInsurance import=NewSheetImport(plan,covered.Patient);
			Assert.IsTrue(import.Ask(x => DialogResult.Yes));
			Assert.IsFalse(import.IsPlanNew);
			Assert.AreEqual(covered.InsSub.InsSubNum,import.SaveInsSub(plan.PlanNum));
			Patient patient=NewPatient();
			SheetImportInsurance importNew=NewSheetImport(plan,patient);
			Assert.IsTrue(importNew.Ask(x => DialogResult.OK));
			Assert.AreEqual(plan.PlanNum,GetSub(importNew.SaveInsSub(plan.PlanNum)).PlanNum);
		}
		#endregion Sheet import (18)

		[TestMethod]
		public void DeletedClearinghouse_IsNoDefaultAnyMore() {
			PrefName[] arrayPrefNames={ PrefName.ClearinghouseDefaultDent,PrefName.ClearinghouseDefaultMed,PrefName.ClearinghouseDefaultEligibility };
			long[] arrayBefore=arrayPrefNames.Select(x => PrefC.GetLong(x)).ToArray();
			try {
				Prefs.UpdateLong(PrefName.ClearinghouseDefaultDent,771);
				Prefs.UpdateLong(PrefName.ClearinghouseDefaultMed,772);
				Prefs.UpdateLong(PrefName.ClearinghouseDefaultEligibility,771);
				Prefs.RefreshCache();
				Assert.IsTrue(Clearinghouses.ClearDefaults(771));
				Prefs.RefreshCache();
				CollectionAssert.AreEqual(new long[] { 0,772,0 },arrayPrefNames.Select(x => PrefC.GetLong(x)).ToArray());
				Assert.IsFalse(Clearinghouses.ClearDefaults(771));
			}
			finally {
				for(int i=0;i<arrayPrefNames.Length;i++) {
					Prefs.UpdateLong(arrayPrefNames[i],arrayBefore[i]);
				}
				Prefs.RefreshCache();
			}
		}

		[TestMethod]
		public void DiscountPlanDroppedForInsurance_TakesTheDiscountsOff() {
			Patient patient=NewPatient();
			long defNum=Defs.GetDefsForCategory(DefCat.AdjTypes,true).First().DefNum;
			DiscountPlan discountPlan=new DiscountPlan { Description="Synthetic Discount",DefNum=defNum,PlanNote="" };
			DiscountPlans.Insert(discountPlan);
			DiscountPlanSub discountPlanSub=new DiscountPlanSub { DiscountPlanNum=discountPlan.DiscountPlanNum,PatNum=patient.PatNum,SubNote="" };
			Procedure procedure=new Procedure { PatNum=patient.PatNum,ProcStatus=ProcStat.TP,ProcDate=DateTime.Today,ProcFee=100,
				CodeNum=ProcedureCodes.GetFirstOrDefault(x => true)?.CodeNum??0 };
			Procedures.Insert(procedure);
			DiscountPlanSubs.Insert(discountPlanSub);
			DataCore.NonQ("UPDATE procedurelog SET DiscountPlanAmt=30 WHERE ProcNum="+procedure.ProcNum);
			Assert.AreEqual(1,Count("procedurelog WHERE ProcNum="+procedure.ProcNum+" AND DiscountPlanAmt=30"));
			DiscountPlanSubs.DropForInsurance(discountPlanSub);
			Assert.AreEqual(0,Count("discountplansub WHERE PatNum="+patient.PatNum));
			Assert.AreEqual(1,Count("procedurelog WHERE ProcNum="+procedure.ProcNum+" AND DiscountPlanAmt=0"));
			Assert.AreEqual("The discount plan Synthetic Discount was automatically dropped due to patient having an insurance plan.",
				Scalar("SELECT LogText FROM securitylog WHERE PermType="+(int)EnumPermType.DiscountPlanAddDrop+" AND PatNum="+patient.PatNum));
		}
	}
}
