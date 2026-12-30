// Bug 73 (docs/specs/api-insurance-setup.md, section 9): the employer an 834 file names for a member is made only when the member is imported, after the patient is saved: a member who is skipped or refused
// leaves none behind. On the scratch database, without the OpenPMS API and through it (against the fake API of OpenPmsApiTests). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsApi.Tests;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using static M2INSPLANTests.InsTestData;

namespace M2INSPLANTests {
	[TestClass]
	public class Import834EmployerDbTests {
		private string _folder="";

		[TestInitialize]
		public void TestInitialize() {
			InsPlanDb.Begin();
			_folder=Path.Combine(Path.GetTempPath(),"Import834Employer_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_folder);
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_folder!="") {
				Directory.Delete(_folder,true);
			}
		}

		#region The file
		///<summary>An enrollment file with new members, each with an employer of their own.</summary>
		private X834 Get834(string carrierName,params (string LName,string Employer)[] arrayMembers) {
			string text="ISA*00*          *00*          *ZZ*SENDER         *ZZ*RECEIVER       *201209*0602*=*00501*001423769*0*P*>~\n"
				+"GS*BE*SENDER*RECEIVER*20201209*0602*1*X*005010X220A1~\nST*834*1*005010X220A1~\nBGN*00*1*20201209*0602****2~\n"
				+"N1*P5*"+carrierName+"*FI*930000000~\nN1*IN*"+carrierName+"*FI*930000000~\n"
				+string.Concat(arrayMembers.Select(x => "INS*Y*18*001*33*A~\nREF*0F*"+x.LName+"~\nREF*1L*G1~\nREF*23*"+x.LName+"~\nNM1*IL*1*"+x.LName+"*Dana****34*000000000~\nN3*1 Example St~\n"
					+"N4*Salem*OR*97301~\nDMG*D8*19900506*F**N~\nNM1*36*2*"+x.Employer+"~\nPER*EP**TE*5035550188~\nN3*400 Fourth Street~\nN4*Salem*OR*97301~\n"
					+"HD*001**DEN*N*IND~\nDTP*348*D8*20200101~\nDTP*349*D8*20301231~\n"))
				+"SE*"+(5+15*arrayMembers.Length)+"*1~\nGE*1*1~\nIEA*1*001423769~";
			X834 x834=new X834(new X12object(text)) { FilePath=Path.Combine(_folder,"test.834") };
			File.WriteAllText(x834.FilePath,text);//the import moves it to an Archive folder beside it
			return x834;
		}

		private static EtransL.ImportInsurancePlansReturnData Import(X834 x834,bool doCreatePatient=true) {
			return EtransL.ImportInsurancePlansUsingPatientLimited(x834,new List<PatientFor834Import>(),doCreatePatient,doCreateEmployer:true,doDropExistingInsurance:false);
		}

		private static List<Employer> GetEmployers(string name) {
			return Employers.GetAllByName(name);
		}
		#endregion The file

		///<summary>Bug 45 of docs/specs/api-patients.md: of a masked number only its last four digits were left, and stored.</summary>
		[TestMethod]
		public void AMaskedNumberOfAMember_IsNone() {
			string text=File.ReadAllText(Get834("Import Dental "+Next(),("Newcomer"+Next(),"Example Mills")).FilePath);
			string GetSsn(string code) => new X834(new X12object(text.Replace("*34*000000000~","*34*"+code+"~"))).ListTransactions.Single().ListMembers.Single().Pat.SSN;
			Assert.AreEqual("",GetSsn("XXX-XX-1234"));
			Assert.AreEqual("",GetSsn("xxxxx1234"));
			Assert.AreEqual("000001234",GetSsn("000-00-1234"));
		}

		#region Without the API
		[TestMethod]
		public void Direct_AMemberWhoIsSkipped_LeavesNoEmployer_AndOneWhoIsImportedHasTheirs() {
			string carrierName="Import Dental "+Next();
			string lName="Newcomer"+Next();
			string employer="Example Mills "+Next();
			EtransL.ImportInsurancePlansReturnData returnData=Import(Get834(carrierName,(lName,employer)),doCreatePatient:false);
			Assert.AreEqual((1,0,0),(returnData.skippedPatsCount,returnData.createdPatsCount,returnData.createdEmployerCount));
			Assert.AreEqual(0,GetEmployers(employer).Count,"The member is no patient, and none is made.");
			returnData=Import(Get834(carrierName,(lName,employer)));
			Assert.AreEqual((0,1,1),(returnData.skippedPatsCount,returnData.createdPatsCount,returnData.createdEmployerCount));
			Employer employerNew=GetEmployers(employer).Single();
			Assert.AreEqual(("5035550188","400 Fourth Street","Salem","OR","97301"),(employerNew.Phone,employerNew.Address,employerNew.City,employerNew.State,employerNew.Zip));
			Assert.AreEqual(employerNew.EmployerNum,InsPlans.GetByCarrierName(carrierName).Single().EmployerNum);
		}

		#region Whom a member is
		private static List<PatientFor834Import> GetPatientsSorted() {
			List<PatientFor834Import> listPatients=Patients.GetAllPatsFor834Imports();
			listPatients.Sort();
			return listPatients;
		}

		private static (int skipped,int created,int updated) ImportCounted(X834 x834) {
			EtransL.ImportInsurancePlansReturnData returnData=EtransL.ImportInsurancePlansUsingPatientLimited(x834,GetPatientsSorted(),doCreatePatient:true,doCreateEmployer:false,doDropExistingInsurance:false);
			return (returnData.skippedPatsCount,returnData.createdPatsCount,returnData.updatedPatsCount);
		}

		///<summary>With only a deleted patient of that name and birth date the member is a new patient; with a living one beside it the member is that one.</summary>
		[TestMethod]
		public void Direct_ADeletedPatient_IsNotTheMember() {
			string carrierName="Import Dental "+Next();
			string lName="Newcomer"+Next();
			long patNumDeleted=NewPatient(lName:lName).PatNum;
			DataCore.NonQ("UPDATE patient SET FName='Dana',Birthdate='1990-05-06',Address='Old Road',PatStatus="+(int)PatientStatus.Deleted+" WHERE PatNum="+patNumDeleted);
			Assert.IsFalse(Patients.GetAllPatsFor834Imports().Exists(x => x.PatNum==patNumDeleted));
			Assert.AreEqual((0,1,0),ImportCounted(Get834(carrierName,(lName,"Example Mills"))));
			Assert.AreEqual((0,0,1),ImportCounted(Get834(carrierName,(lName,"Example Mills"))));
			Assert.AreEqual("Old Road",Scalar("SELECT Address FROM patient WHERE PatNum="+patNumDeleted));
			Assert.AreEqual(2,Count("patient WHERE LName='"+lName+"'"));
		}

		///<summary>Nobody is matched without a birth date, so each time it is a new patient. The second one stopped the import with an error, after the patient was made.</summary>
		[TestMethod]
		public void Direct_AMemberWithoutABirthDate_DoesNotStopTheImport() {
			string carrierName="Import Dental "+Next();
			string lName="Newcomer"+Next();
			for(int i=0;i<2;i++) {
				X834 x834=Get834(carrierName,(lName,"Example Mills"));
				string text=File.ReadAllText(x834.FilePath).Replace("DMG*D8*19900506*F**N~\n","").Replace("SE*20*1~","SE*19*1~");
				File.WriteAllText(x834.FilePath,text);
				Assert.AreEqual((0,1,0),ImportCounted(new X834(new X12object(text)) { FilePath=x834.FilePath }));
			}
		}

		///<summary>The user chose somebody who is not in the list that the window has: a patient added since.</summary>
		[TestMethod]
		public void Direct_APatientChosenByHand_WhoIsNotInTheList_IsImported() {
			string lName="Newcomer"+Next();
			X834 x834=Get834("Import Dental "+Next(),(lName,"Example Mills"));
			long patNum=NewPatient(lName:lName).PatNum;
			x834.ListTransactions.Single().ListMembers.Single().Pat.PatNum=patNum;
			EtransL.ImportInsurancePlansReturnData returnData=Import(x834);
			Assert.AreEqual((0,0,1),(returnData.skippedPatsCount,returnData.createdPatsCount,returnData.updatedPatsCount));
			Assert.AreEqual("1 Example St",Scalar("SELECT Address FROM patient WHERE PatNum="+patNum));
		}
		#endregion Whom a member is

		[TestMethod]
		public void Direct_APatientWhoCannotBeSaved_LeavesNoEmployer() {
			string lName="Newcomer"+Next();
			string employer="Example Mills "+Next();
			DataCore.NonQ("CREATE TRIGGER import834_refuses BEFORE INSERT ON patient FOR EACH ROW BEGIN IF NEW.LName='"+lName+"' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='refused by the test'; END IF; END");
			try {
				Exception ex=Assert.Throws<Exception>(() => Import(Get834("Import Dental "+Next(),(lName,employer))));
				StringAssert.Contains(ex.ToString(),"refused by the test");
			}
			finally {
				DataCore.NonQ("DROP TRIGGER import834_refuses");
			}
			Assert.AreEqual(0,GetEmployers(employer).Count);
		}
		#endregion Without the API

		#region Through the API
		///<summary>With patients and insurance setup saved through the fake API. The program still reads from the scratch database.</summary>
		private static void WithApi(Action<InsuranceKit> action) {
			Func<ApiArea,bool>? funcWas=ApiRouting.FuncIsRoutedOverride;
			ApiTestKit.MakeCertificates();
			try {
				using InsuranceKit kit=new InsuranceKit();
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.InsuranceSetup || x==ApiArea.Patients;
				long patNum=900000;
				kit.Lists.Serve(ApiOperations.CreatePatient,call => PatientsKit.ToJson(PatientsKit.MakePatient(++patNum)));
				kit.Lists.Serve(ApiOperations.CreateEmployer,call => {
					call.Body.Remove("Source");
					call.Body["EmployerNum"]=5100;
					return call.Body.DeepClone();
				});
				kit.Serve(ApiOperations.ImportInsPlanMember,"{\"CarrierNum\":3,\"IsCarrierCreated\":false,\"DroppedPatPlanNums\":[],\"Coverages\":[{\"Differs\":[],\"InsSubNum\":7,\"IsInsSubCreated\":true,"
					+"\"IsPatPlanCreated\":true,\"IsPlanCreated\":true,\"PatPlanNum\":9,\"PlanNum\":5,\"Result\":\"Written\"}]}");
				action(kit);
			}
			finally {
				ApiTestKit.AssemblyCleanup();
				ApiRouting.FuncIsRoutedOverride=funcWas;
				UserGroupAttaches.RefreshCache();//the kit has filled them
				GroupPermissions.RefreshCache();
			}
		}

		private const string CREATE_PATIENT="POST /patients";
		private const string CREATE_EMPLOYER="POST /employers";
		private const string IMPORT_MEMBER="POST /insplans/ImportMember";

		[TestMethod]
		public void Routed_TheEmployerIsMadeAfterThePatient_AndGoesWithTheCoverage() {
			WithApi(kit => {
				EtransL.ImportInsurancePlansReturnData returnData=Import(Get834("Import Dental "+Next(),("Newcomer"+Next(),"Example Mills "+Next())));
				Assert.AreEqual((0,1,1,1),(returnData.skippedPatsCount,returnData.createdPatsCount,returnData.createdEmployerCount,returnData.createdPatPlanCount));
				StringAssert.Contains(kit.GetBody(),"\"EmployerNum\":5100");
				kit.AssertRequests(CREATE_PATIENT,CREATE_EMPLOYER,IMPORT_MEMBER);
			});
		}

		[TestMethod]
		public void Routed_AMemberWhoIsSkippedOrRefused_LeavesNoEmployer_AndTheNextOneIsImported() {
			WithApi(kit => {
				EtransL.ImportInsurancePlansReturnData returnData=Import(Get834("Import Dental "+Next(),("Newcomer"+Next(),"Example Mills "+Next())),doCreatePatient:false);
				Assert.AreEqual((1,0),(returnData.skippedPatsCount,returnData.createdEmployerCount));
				kit.AssertRequests();
				kit.Lists.RefusalNext=InsuranceKit.Refused(403,"not_granted","You do not have permission for this.");
				returnData=Import(Get834("Import Dental "+Next(),("Newcomer"+Next(),"Example Mills "+Next()),("Newcomer"+Next(),"Example Works "+Next())));
				Assert.AreEqual((1,1,1,1),(returnData.skippedPatsCount,returnData.listRefused.Count,returnData.createdPatsCount,returnData.createdEmployerCount));
				kit.AssertRequests(CREATE_PATIENT,CREATE_PATIENT,CREATE_EMPLOYER,IMPORT_MEMBER);
			});
		}

		///<summary>With the insurance setup read through the API the list in memory knows only the names: the employer is found by its telephone and address with one question for the file, and not made again.</summary>
		[TestMethod]
		public void Read_AnEmployerThatIsThere_IsFound_WithOneQuestionForAllMembers() {
			string name="Example Mills "+Next();
			long employerNum=OpenPmsDentalBusiness.Crud.EmployerCrud.Insert(new Employer { EmpName=name,Phone="(503)555-0188",Address="400 Fourth Street",Address2="",City="Salem",State="OR",Zip="97301" });
			Employers.RefreshCache();
			WithApi(kit => {
				kit.Lists.Serve(ApiRowTables.Get<Employer>().List!,call => {
					System.Text.Json.Nodes.JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<Employer>(),OpenPmsDentalBusiness.Crud.EmployerCrud.SelectOne(employerNum));
					jsonObject[nameof(Employer.EmployerNum)]=employerNum;
					System.Text.Json.Nodes.JsonNode jsonLonger=jsonObject.DeepClone();//the operation answers every name that begins so
					jsonLonger[nameof(Employer.EmployerNum)]=employerNum+1000;
					jsonLonger[nameof(Employer.EmpName)]=name+" West";
					return new System.Text.Json.Nodes.JsonObject { ["Items"]=new System.Text.Json.Nodes.JsonArray(jsonLonger,jsonObject) };
				});
				Func<ApiArea,bool>? funcReadWas=ApiRouting.FuncIsReadRoutedOverride;
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.InsuranceSetup;
				try {
					EtransL.ImportInsurancePlansReturnData returnData=Import(Get834("Import Dental "+Next(),("Newcomer"+Next(),name),("Newcomer"+Next(),name)));
					Assert.AreEqual((0,2,0),(returnData.skippedPatsCount,returnData.createdPatsCount,returnData.createdEmployerCount),string.Join("|",returnData.listRefused));
				}
				finally {
					ApiRouting.FuncIsReadRoutedOverride=funcReadWas;
				}
				StringAssert.Contains(kit.GetBody(),"\"EmployerNum\":"+employerNum);
				List<string> listRequests=kit.TakeRequests();
				Assert.AreEqual(1,listRequests.Count(x => x.StartsWith("GET /employers",StringComparison.Ordinal)));
				Assert.AreEqual(0,listRequests.Count(x => x==CREATE_EMPLOYER));
				Assert.AreEqual(2,listRequests.Count(x => x==IMPORT_MEMBER));
			});
		}

		///<summary>Before, the import broke at the employer, outside the part that names who was not imported.</summary>
		[TestMethod]
		public void Routed_TheApiStopsAtTheEmployer_TheMemberIsNamed_AndTheRestIsLeftInTheFile() {
			WithApi(kit => {
				kit.Lists.Serve(ApiOperations.CreateEmployer,call => throw InsuranceKit.Refused(503,"unavailable","The service is stopping."));
				X834 x834=Get834("Import Dental "+Next(),("Newcomer"+Next(),"Example Mills "+Next()),("Newcomer"+Next(),"Example Works "+Next()));
				EtransL.ImportInsurancePlansReturnData returnData=Import(x834);
				Assert.IsTrue(returnData.isStopped);
				Assert.AreEqual((2,1,0),(returnData.skippedPatsCount,returnData.listRefused.Count,returnData.createdEmployerCount));
				Assert.IsTrue(File.Exists(x834.FilePath),"The file stays where it is, for another try.");
				List<string> listRequests=kit.TakeRequests();
				Assert.AreEqual(1,listRequests.Count(x => x==CREATE_PATIENT),"Nothing is sent for the second member.");
				Assert.AreEqual(0,listRequests.Count(x => x==IMPORT_MEMBER));
			});
		}
		#endregion Through the API
	}
}
