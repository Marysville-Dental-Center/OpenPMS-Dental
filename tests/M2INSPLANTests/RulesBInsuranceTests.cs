// RULES-B (docs/specs/inventory-answers.md, section 2; docs/port-notes/RULES-B.md): who may hide unused plans and import an 834 file (B2), an 834 file
// that differs from the patient's plan (B8), the questions in place of the typed passwords (B9) and the note of a dropped discount plan (B10), on
// the scratch database. Windows are built in memory and never shown.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalTests;
using static M2INSPLANTests.InsTestData;

namespace M2INSPLANTests {
	[TestClass]
	public class RulesBInsuranceTests {
		[TestInitialize]
		public void TestInitialize() {
			InsPlanDb.Begin();
		}

		#region Permissions (B2)
		[TestMethod]
		public void HideUnused_NeedsInsPlanEdit() {
			InsPlan planUnused=NewPlan();
			BoxStop HideUnused() {
				return BoxlessWindow.Run(() => {
					using FormInsPlans formInsPlans=new FormInsPlans();
					Assert.AreNotEqual(IntPtr.Zero,formInsPlans.Handle);
					BoxlessWindow.Call(formInsPlans,"butHide_Click");
				});
			}
			using(TestUser testUser=new TestUser()) {
				Assert.AreEqual(BoxStop.NotAuthorized,HideUnused());
			}
			using(TestUser testUser=new TestUser(EnumPermType.InsPlanEdit)) {
				Assert.AreEqual(BoxStop.OtherBox,HideUnused(),"Allowed: it stands at its question.");
			}
			Assert.AreEqual(1,Count("insplan WHERE PlanNum="+planUnused.PlanNum+" AND IsHidden=0"));
		}

		[TestMethod]
		public void Import834_NeedsInsPlanEdit_InBothWindows() {
			string pathWas=PrefC.GetString(PrefName.Ins834ImportPath);
			string pathNew=Path.GetTempPath();
			BoxStop ClickImport() {
				return BoxlessWindow.Run(() => {
					using FormEtrans834Import formEtrans834Import=new FormEtrans834Import();
					Assert.AreNotEqual(IntPtr.Zero,formEtrans834Import.Handle);
					BoxlessWindow.Get<Control>(formEtrans834Import,"textImportPath").Text=pathNew;
					BoxlessWindow.Call(formEtrans834Import,"butSave_Click");
				});
			}
			using(TestUser testUser=new TestUser()) {
				Assert.AreEqual(BoxStop.NotAuthorized,ClickImport());
				Prefs.RefreshCache();
				Assert.AreEqual(pathWas,PrefC.GetString(PrefName.Ins834ImportPath),"Nothing is written.");
				Assert.AreEqual(BoxStop.NotAuthorized,BoxlessWindow.Run(() => {
					using FormEtrans834Preview formEtrans834Preview=new FormEtrans834Preview(null);
					Assert.AreNotEqual(IntPtr.Zero,formEtrans834Preview.Handle);
					BoxlessWindow.Call(formEtrans834Preview,"butSave_Click");
				}));
			}
			using(TestUser testUser=new TestUser(EnumPermType.InsPlanEdit)) {
				Assert.AreEqual(BoxStop.OtherBox,ClickImport(),"Allowed: no file was read, and it says so.");
			}
			Prefs.UpdateString(PrefName.Ins834ImportPath,pathWas);
			Prefs.RefreshCache();
		}
		#endregion Permissions

		#region An 834 file that differs from the patient's plan (B8)
		private static X834 Get834(Patient patient,string carrierName,string subscriberId,string groupNum,string maintenance="001",string medicare="",string employer="") {
			string text="ISA*00*          *00*          *ZZ*SENDER         *ZZ*RECEIVER       *201209*0602*=*00501*001423769*0*P*>~\n"
				+"GS*BE*SENDER*RECEIVER*20201209*0602*1*X*005010X220A1~\nST*834*1*005010X220A1~\nBGN*00*1*20201209*0602****2~\n"
				+"N1*P5*"+carrierName+"*FI*930000000~\nN1*IN*"+carrierName+"*FI*930000000~\n"
				+"INS*Y*18*001*33*A"+(medicare=="" ? "" : "*"+medicare)+"~\nREF*0F*"+subscriberId+"~\n"+(groupNum=="" ? "" : "REF*1L*"+groupNum+"~\n")
				+"REF*23*"+subscriberId+"~\n"
				+"NM1*IL*1*"+patient.LName+"*"+patient.FName+"****34*000000000~\nN3*1 Example St~\nN4*Salem*OR*99999~\n"
				+"DMG*D8*"+patient.Birthdate.ToString("yyyyMMdd")+"*F**N~\n"
				+(employer=="" ? "" : "NM1*36*2*"+employer+"~\n")
				+"HD*"+maintenance+"**DEN*N*IND~\nDTP*348*D8*20200101~\nDTP*349*D8*20301231~\nSE*15*1~\nGE*1*1~\nIEA*1*001423769~";
			X834 x834=new X834(new X12object(text));
			x834.FilePath=Path.Combine(Path.GetTempPath(),"RulesB_"+Guid.NewGuid().ToString("N"),"test.834");
			Directory.CreateDirectory(Path.GetDirectoryName(x834.FilePath)!);
			File.WriteAllText(x834.FilePath,text);
			return x834;
		}

		private static EtransL.ImportInsurancePlansReturnData Import(X834 x834,Patient patient,bool doCreateEmployer=false,bool doDropExisting=false) {
			try {
				return EtransL.ImportInsurancePlansUsingPatientLimited(x834,new List<PatientFor834Import> { new PatientFor834Import(patient) },
					doCreatePatient:false,doCreateEmployer:doCreateEmployer,doDropExistingInsurance:doDropExisting);
			}
			finally {
				Directory.Delete(Path.GetDirectoryName(x834.FilePath)!,true);
			}
		}

		///<summary>A patient who is on the plan of a first import of group G1.</summary>
		private static (Patient Patient,string CarrierName,string SubscriberId,InsPlan Plan) NewImported(string medicare="") {
			Patient patient=NewPatient();
			string carrierName="Import Dental "+Next();
			string subscriberId="IMP"+Next();
			Import(Get834(patient,carrierName,subscriberId,"G1",medicare:medicare),patient);
			return (patient,carrierName,subscriberId,InsPlans.GetByCarrierName(carrierName).Single());
		}

		///<summary>Everything the import could have changed of the patient's insurance.</summary>
		private static string GetState(Patient patient,string carrierName) {
			return string.Join(";",InsPlans.GetByCarrierName(carrierName).Select(x => x.PlanNum+","+x.GroupNum+","+x.FilingCode+","+x.EmployerNum))+"|"
				+Scalar("SELECT GROUP_CONCAT(InsSubNum,':',PlanNum,':',DateEffective,':',DateTerm ORDER BY InsSubNum) FROM inssub WHERE Subscriber="+patient.PatNum)+"|"
				+Scalar("SELECT GROUP_CONCAT(PatPlanNum,':',InsSubNum,':',Ordinal ORDER BY PatPlanNum) FROM patplan WHERE PatNum="+patient.PatNum)+"|"
				+Count("securitylog WHERE LogSource="+(int)LogSources.InsPlanImport834+" AND PermType<>"+(int)EnumPermType.CarrierCreate);
		}

		[TestMethod]
		public void Import834_AnotherGroupNumber_MakesNoPlan_AndTellsStaff() {
			(Patient patient,string carrierName,string subscriberId,InsPlan plan)=NewImported();
			string stateBefore=GetState(patient,carrierName);
			foreach(string maintenance in new[] { "001","002" }) {//also a file that ends another group's coverage: the patient stays on theirs
				EtransL.ImportInsurancePlansReturnData returnData=Import(Get834(patient,carrierName,subscriberId,"G2",maintenance),patient,doDropExisting:true);
				Assert.AreEqual(stateBefore,GetState(patient,carrierName),"No plan, no change, no log line; also not dropped as a coverage that is not in the file.");
				Assert.AreEqual(0,returnData.createdInsPlanCount+returnData.updatedInsPlanCount+returnData.updatedInsSubCount+returnData.droppedPatPlanCount
					+returnData.createdPatPlanCount);
				Assert.AreEqual(patient.LName+", "+patient.FName+", "+carrierName+": group number G1 (in the file G2)",returnData.listContradictions.Single());
				StringAssert.Contains(returnData.GetContradictionsText(),returnData.listContradictions.Single());
			}
			//Staff changed the plan's group number: the next file is taken again.
			DataCore.NonQ("UPDATE insplan SET GroupNum='G2' WHERE PlanNum="+plan.PlanNum);
			EtransL.ImportInsurancePlansReturnData returnDataAgain=Import(Get834(patient,carrierName,subscriberId,"G2"),patient);
			Assert.AreEqual("",returnDataAgain.GetContradictionsText());
			Assert.AreEqual(1,returnDataAgain.updatedPatPlanCount);
		}

		[TestMethod]
		public void Import834_AnotherFilingCode_MakesNoPlan() {
			(Patient patient,string carrierName,string subscriberId,InsPlan plan)=NewImported("A");
			Assert.AreNotEqual(0,plan.FilingCode);
			string stateBefore=GetState(patient,carrierName);
			EtransL.ImportInsurancePlansReturnData returnData=Import(Get834(patient,carrierName,subscriberId,"G1",medicare:"B"),patient);
			Assert.AreEqual(stateBefore,GetState(patient,carrierName));
			StringAssert.Contains(returnData.listContradictions.Single(),"filing code MedicarePartA (in the file MedicarePartB)");
		}

		[TestMethod]
		public void Import834_AnotherEmployer_MakesNoPlan_ButOneOfTheSameNameIsTheSame() {
			(Patient patient,string carrierName,string subscriberId,InsPlan plan)=NewImported();
			string employerName="Example Works "+Next();
			Employer employer=new Employer { EmpName=employerName,Address="1 Example St",Address2="",City="",State="",Zip="",Phone="" };
			Employers.Insert(employer);
			Employers.RefreshCache();
			DataCore.NonQ("UPDATE insplan SET EmployerNum="+employer.EmployerNum+" WHERE PlanNum="+plan.PlanNum);
			//The file has no address, so the import makes an employer of its own with the same name: still the plan's employer.
			EtransL.ImportInsurancePlansReturnData returnData=Import(Get834(patient,carrierName,subscriberId,"G1",employer:employerName),patient,doCreateEmployer:true);
			Assert.AreEqual("",returnData.GetContradictionsText());
			Assert.AreEqual(employer.EmployerNum,InsPlans.GetByCarrierName(carrierName).Single().EmployerNum);
			string stateBefore=GetState(patient,carrierName);
			returnData=Import(Get834(patient,carrierName,subscriberId,"G1",employer:"Another Works"),patient,doCreateEmployer:true);
			Assert.AreEqual(stateBefore,GetState(patient,carrierName));
			StringAssert.Contains(returnData.listContradictions.Single(),"employer "+employerName+" (in the file Another Works)");
		}

		[TestMethod]
		public void Import834_WithoutAGroupNumber_DiffersFromNothing_AndKeepsThePlans() {
			(Patient patient,string carrierName,string subscriberId,InsPlan plan)=NewImported();
			EtransL.ImportInsurancePlansReturnData returnData=Import(Get834(patient,carrierName,subscriberId,""),patient);
			Assert.AreEqual("",returnData.GetContradictionsText());
			Assert.AreEqual("G1",InsPlans.GetByCarrierName(carrierName).Single().GroupNum);
		}

		///<summary>Staff gave the patient a new subscription for the new group and dropped the old one, whose row stays in the family.</summary>
		[TestMethod]
		public void Import834_OldSubscriptionWithTheSameId_IsNotThePlanOfThePatient() {
			(Patient patient,string carrierName,string subscriberId,InsPlan plan)=NewImported();
			InsPlan planNew=NewPlan(x => x.GroupNum="G2",plan.CarrierNum);
			InsSub insSubNew=new InsSub { PlanNum=planNew.PlanNum,Subscriber=patient.PatNum,SubscriberID=subscriberId,BenefitNotes="",SubscNote="" };
			InsSubs.Insert(insSubNew);
			PatPlans.Delete(PatPlans.GetPatPlansForPat(patient.PatNum).Single().PatPlanNum);
			NewPatPlan(patient.PatNum,insSubNew.InsSubNum);
			EtransL.ImportInsurancePlansReturnData returnData=Import(Get834(patient,carrierName,subscriberId,"G2"),patient);
			Assert.AreEqual("",returnData.GetContradictionsText());
			Assert.AreEqual(insSubNew.InsSubNum,PatPlans.GetPatPlansForPat(patient.PatNum).Single().InsSubNum);
			Assert.AreEqual(new DateTime(2030,12,31),GetSub(insSubNew.InsSubNum).DateTerm,"The file's dates go to the new subscription.");
		}
		#endregion An 834 file that differs

		#region Questions in place of passwords (B9)
		[TestMethod]
		public void CheckInsurancePlanFees_AsksWhatWillHappen_AndNoPassword() {
			InsPlan plan=NewPlan(x => x.PlanType="p");
			//Chooses the plan type and presses a button with the one plan selected.
			BoxStop Click(int planType,string method) {
				return BoxlessWindow.Run(() => {
					using FormFeesForIns formFeesForIns=new FormFeesForIns();
					Assert.AreNotEqual(IntPtr.Zero,formFeesForIns.Handle);
					BoxlessWindow.Call(formFeesForIns,"FormFeesForIns_Load");
					BoxlessWindow.Get<Control>(formFeesForIns,"textCarrier").Text=Carriers.GetCarrier(plan.CarrierNum).CarrierName;
					BoxlessWindow.Call(formFeesForIns,"FillGrid");
					GridOD gridMain=BoxlessWindow.Get<GridOD>(formFeesForIns,"gridMain");
					Assert.AreEqual(1,gridMain.ListGridRows.Count);
					gridMain.SetAll(true);
					BoxlessWindow.Get<OpenPmsDental.UI.ComboBox>(formFeesForIns,"comboInsPlanType").SetSelected(planType);
					BoxlessWindow.Call(formFeesForIns,method);
				});
			}
			using(TestUser testUser=new TestUser(EnumPermType.InsPlanEdit)) {
				Assert.AreEqual(BoxStop.OtherBox,Click(2,"butChangeInsPlanType_Click"),"It stands at its question.");
				Assert.AreEqual(BoxStop.OtherBox,Click(1,"butChangeFeeSchedule_Click"));
			}
			using(TestUser testUser=new TestUser()) {
				Assert.AreEqual(BoxStop.NotAuthorized,Click(2,"butChangeInsPlanType_Click"));
				Assert.AreEqual(BoxStop.NotAuthorized,Click(1,"butChangeFeeSchedule_Click"));
			}
			Assert.AreEqual("Insurance plans that will change: 3\r\nTheir new plan type: Category Percentage\r\nContinue?",
				FormFeesForIns.GetPlanTypeQuestion(3,"Category Percentage"));
			Assert.AreEqual("Insurance plans that will change: 12\r\nTheir new fee schedule: Synthetic Fees\r\nContinue?",
				FormFeesForIns.GetFeeSchedQuestion(12,"Synthetic Fees",false));
			Assert.AreEqual("Insurance plans that will change: 12\r\nThey will have no fee schedule of this type. Continue?",
				FormFeesForIns.GetFeeSchedQuestion(12,"none",true));
			Assert.AreEqual("p",InsPlans.GetPlan(plan.PlanNum,new List<InsPlan>()).PlanType,"Nothing is written before the question is answered.");
		}

		[TestMethod]
		public void PlanTypeTools_NeedSecurityAdmin_AndAskWhatWillHappen() {
			InsPlan plan=NewPlan(x => x.PlanType="p");
			BoxStop Click(string method) {
				return BoxlessWindow.Run(() => {
					using FormDatabaseMaintenance formDatabaseMaintenance=new FormDatabaseMaintenance();
					Assert.AreNotEqual(IntPtr.Zero,formDatabaseMaintenance.Handle);
					BoxlessWindow.Call(formDatabaseMaintenance,method);
				});
			}
			foreach(string method in new[] { "ChangeToCategoryInsurancePlanType","ChangeToPercentageInsurancePlanType" }) {
				using(TestUser testUser=new TestUser(EnumPermType.Setup)) {
					Assert.AreEqual(BoxStop.NotAuthorized,Click(method));
				}
				using(TestUser testUser=new TestUser(EnumPermType.SecurityAdmin)) {
					Assert.AreEqual(BoxStop.OtherBox,Click(method),"It stands at its question.");
				}
			}
			Assert.AreEqual("p",InsPlans.GetPlan(plan.PlanNum,new List<InsPlan>()).PlanType);
		}
		#endregion Questions in place of passwords

		#region The note of a dropped discount plan (B10)
		[TestMethod]
		public void DiscountPlanDroppedForInsurance_KeepsItsNoteAsACommlog() {
			long defNum=Defs.GetDefsForCategory(DefCat.AdjTypes,true).First().DefNum;
			DiscountPlan discountPlan=new DiscountPlan { Description="Synthetic Discount",DefNum=defNum,PlanNote="" };
			DiscountPlans.Insert(discountPlan);
			foreach((string note,int count) in new[] { ("Pays in January.",1),("  \r\n",0),("",0) }) {
				Patient patient=NewPatient();
				DiscountPlanSub discountPlanSub=new DiscountPlanSub { DiscountPlanNum=discountPlan.DiscountPlanNum,PatNum=patient.PatNum,SubNote="" };
				DiscountPlanSubs.Insert(discountPlanSub);
				DataCore.NonQ("UPDATE discountplansub SET SubNote='"+POut.String(note)+"' WHERE PatNum="+patient.PatNum);//typed after the module was read
				DiscountPlanSubs.DropForInsurance(discountPlanSub);
				DiscountPlanSubs.DropForInsurance(discountPlanSub);//a second computer that shows the patient
				Assert.AreEqual(0,Count("discountplansub WHERE PatNum="+patient.PatNum));
				Assert.AreEqual(count,Count("commlog WHERE PatNum="+patient.PatNum),"'"+note+"'");
				if(count==1) {
					Assert.AreEqual("Subscriber note from dropped discount plan, saved copy: "+note,Scalar("SELECT Note FROM commlog WHERE PatNum="+patient.PatNum));
				}
			}
		}
		#endregion The note of a dropped discount plan
	}
}
