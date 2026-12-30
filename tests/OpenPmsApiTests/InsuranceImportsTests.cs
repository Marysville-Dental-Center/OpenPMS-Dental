// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, S13 to S16 and 3.13): what enters insurance from outside once insurance setup is routed (the 834 file's members, Trojan,
// the Canadian carrier list, pending insurance) and Database Maintenance's fixes, against the fake API. Fictional patients and carriers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class InsuranceImportsTests {
		private InsuranceKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new InsuranceKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		#region Pending insurance
		[TestMethod]
		public void PendingInsurance_IsSavedChangedAndDeleted() {
			InsPending insPending=InsuranceKit.Filled(new InsPending { PatNum=10,PatNumSubscriber=10,Ordinal=1,CarrierName="Example Dental",SubscriberID="A1",Phone="(555)555-0140" });
			InsPendings.Insert(insPending);
			Assert.AreNotEqual(0,insPending.InsPendingNum);
			InsPending insPendingNew=insPending.Copy();
			insPendingNew.GroupNum="100";
			InsPendings.Update(insPendingNew,insPending);
			Assert.AreEqual("{\"GroupNum\":\"100\"}",_kit.GetBody());
			_kit.Rows.ChangeElsewhere(ApiRowTables.Get<InsPending>(),insPending.InsPendingNum,"GroupNum","300");
			InsPending insPendingNewer=insPendingNew.Copy();
			insPendingNewer.GroupNum="200";
			Assert.Throws<ApiPreconditionFailedException>(() => InsPendings.Update(insPendingNewer,insPendingNew));
			InsPendings.Delete(insPending.InsPendingNum);
			Assert.IsNull(_kit.Get<InsPending>(insPending.InsPendingNum));
		}

		///<summary>READS-SETUP: what an eForm asks for goes with the form's number, and the API writes the one line of it. The program's own would go to the database.</summary>
		[TestMethod]
		public void PendingInsurance_OfAnEForm_NamesTheForm_AndHasOneLine() {
			List<JsonObject> listBodies=_kit.Serve(ApiRowTables.Get<InsPending>().Create!,"{\"InsPendingNum\":41}");
			InsPending insPending=InsuranceKit.Filled(new InsPending { PatNum=10,PatNumSubscriber=10,Ordinal=1,CarrierName="Example Dental",SubscriberID="A 1" });
			using(DataConnectionBase.DatabaseGuard.Scope scope=DataConnectionBase.DatabaseGuard.On()) {
				EFormImport.InsertPending(insPending,new EForm { EFormNum=55,Description="Sample form" },10,null!);
				CollectionAssert.AreEqual(new string[0],scope.Refusals);
			}
			Assert.AreEqual(41L,insPending.InsPendingNum);
			Assert.AreEqual((55L,"Example Dental"),((long)listBodies.Single()["EFormNum"]!,(string)listBodies.Single()["CarrierName"]!));
			//a server before it: the row alone, and the line is the program's
			OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailMembers.FuncAreTakenOverride=() => false;
			try {
				insPending=InsuranceKit.Filled(new InsPending { PatNum=10,PatNumSubscriber=10,Ordinal=2,CarrierName="Example Dental",SubscriberID="A1" });
				Assert.IsFalse(InsPendings.InsertOfEForm(insPending,55));
			}
			finally {
				OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailMembers.FuncAreTakenOverride=null;
			}
			Assert.IsFalse(listBodies[1].ContainsKey("EFormNum"));
			Assert.IsFalse(ApiAreaTests.ReadSource("OpenPmsDental","Forms","FormSheetImport.cs").Contains("Pending insurance created from eForm"),"The line is written in one place.");
		}

		[TestMethod]
		public void PendingInsurance_IsConvertedWithItsFamily_OrRefused() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.ConvertInsPending,"{\"CarrierNum\":3,\"PlanNum\":5,\"InsSubNum\":7,\"IsCarrierCreated\":false,\"IsPlanCreated\":true,"
				+"\"IsInsSubCreated\":true,\"PatPlanNums\":[31,32],\"PatNumsChanged\":[10,11],\"Notes\":[\"A synthetic note.\"]}");
			InsPendingConvertResult result=InsPendings.Convert(new InsPending { InsPendingNum=41 },3,0,2,new List<InsPending> { new InsPending { InsPendingNum=42 } });
			_kit.AssertRequests("POST /inspendings/41/Convert");
			Assert.AreEqual("{\"AlsoInsPendingNums\":[42],\"CarrierNum\":3,\"Ordinal\":2,\"PlanNum\":0}",InsuranceKit.Sorted(listBodies.Single()));
			Assert.AreEqual((5L,7L,true,2,"A synthetic note."),(result.PlanNum,result.InsSubNum,result.IsPlanCreated,result.ListPatPlanNums.Count,result.ListNotes.Single()));
			_kit.Lists.RefusalNext=InsuranceKit.Refused(409,"conflict","The patient has this insurance already.");
			ApplicationException ex=Assert.Throws<ApplicationException>(() => InsPendings.Convert(new InsPending { InsPendingNum=41 },3,0,2));
			InsuranceKit.AssertSays("The patient has this insurance already.",ex);
		}

		[TestMethod]
		public void PendingInsurance_ItsNotesNameThePatient_AsTheProgramsOwn() {
			List<string> listNotes=ImportCalls.NamePatients(new List<string> { "patient #12: already had this insurance; pending row removed.","patient #13: already had this insurance.",
				"A note about patient #12." },x => x==12 ? "Alex Sampleton" : "");
			CollectionAssert.AreEqual(new[] { "Alex Sampleton: already had this insurance; pending row removed.","patient #13: already had this insurance.","A note about patient #12." },listNotes);
		}

		[TestMethod]
		public void PendingInsurance_IsCheckedInTheProgramsWords_BeforeAnythingIsSent() {
			InsuranceCalls.IsCheckFirstSkipped=false;
			ApplicationException ex=Assert.Throws<ApplicationException>(() => InsPendings.Convert(new InsPending { InsPendingNum=41 },3,0,2));
			Assert.AreEqual("A patient is required.",ex.Message);
			_kit.AssertRequests();
		}
		#endregion Pending insurance

		#region 834
		[TestMethod]
		public void Member_WhoIsAPatient_OnlyTheChanges_AndTheEmailRuleIsTheImports() {
			Patient patient=PatientsKit.MakePatient();
			_kit.Lists.Documents["/patients/10"]=PatientsKit.ToJson(patient);
			List<JsonObject> listBodies=new List<JsonObject>();
			_kit.Lists.Serve(ApiOperations.UpdatePatient,call => {
				listBodies.Add(call.Body);
				return PatientsKit.ToJson(patient);
			},call => "/patients/10");
			Patient patientOld=patient.Copy();
			ImportCalls.SavePatient(patient,patientOld);
			_kit.AssertRequests();
			patient.City="Newtown";
			ImportCalls.SavePatient(patient,patientOld);
			Assert.AreEqual("{\"City\":\"Newtown\",\"SameForFamily\":[],\"Source\":\"Ins834\",\"WhenEmailTaken\":\"LeaveOut\"}",InsuranceKit.Sorted(listBodies.Single()));
		}

		[TestMethod]
		public void Member_WhoIsNew_IsMadeInOneRequest() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.CreatePatient,PatientsKit.ToJson(PatientsKit.MakePatient(51)).ToJsonString());
			Patient patient=new Patient { LName="Example",FName="Bea",Birthdate=new DateTime(1960,1,2),PatStatus=PatientStatus.Patient,Gender=PatientGender.Female,PriProv=4,BillingType=40 };
			Assert.IsFalse(ImportCalls.CreatePatient(patient),"No address, none left out.");
			Assert.AreEqual((51L,"Example"),(patient.PatNum,patient.LName));
			Assert.AreEqual("{\"BillingType\":40,\"Birthdate\":\"1960-01-02\",\"DuplicateOk\":true,\"FName\":\"Bea\",\"Gender\":\"Female\",\"LName\":\"Example\",\"PatStatus\":\"Patient\","
				+"\"PriProv\":4,\"Source\":\"Ins834\",\"WhenEmailTaken\":\"LeaveOut\"}",InsuranceKit.Sorted(listBodies.Single()));
		}

		///<summary>The API looks whether another patient has the address, not the program, and its answer says that it was left out.</summary>
		[TestMethod]
		public void Member_WithAnotherPatientsEmail_IsSavedWithoutIt_AndThatIsKnown() {
			Patient patient=PatientsKit.MakePatient();
			patient.Email="old@example.com";
			Patient patientOld=patient.Copy();
			_kit.Lists.Documents["/patients/10"]=PatientsKit.ToJson(patientOld);
			string emailAnswered="new@example.com";
			_kit.Lists.Serve(ApiOperations.UpdatePatient,call => {
				JsonObject jsonObject=PatientsKit.ToJson(patientOld);
				jsonObject["Email"]=emailAnswered;
				return jsonObject;
			},call => "/patients/10");
			patient.Email="new@example.com";
			Assert.IsFalse(ImportCalls.SavePatient(patient,patientOld));
			Assert.AreEqual("new@example.com",patient.Email);
			_kit.Lists.Documents["/patients/10"]=PatientsKit.ToJson(patientOld);
			emailAnswered="old@example.com";
			Assert.IsTrue(ImportCalls.SavePatient(patient,patientOld));
			Assert.AreEqual("old@example.com",patient.Email);
			Patient patientStored=PatientsKit.MakePatient(51);
			patientStored.Email="";
			_kit.Serve(ApiOperations.CreatePatient,PatientsKit.ToJson(patientStored).ToJsonString());
			Assert.IsTrue(ImportCalls.CreatePatient(new Patient { LName="Example",FName="Bea",PatStatus=PatientStatus.Patient,Email="new@example.com" }));
		}

		[TestMethod]
		public void MembersCoverage_InOneRequest() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.ImportInsPlanMember,"{\"CarrierNum\":3,\"IsCarrierCreated\":true,\"DroppedPatPlanNums\":[9],\"Coverages\":[{\"Differs\":[\"GroupNum\"],"
				+"\"InsSubNum\":null,\"IsInsSubCreated\":false,\"IsPatPlanCreated\":false,\"IsPlanCreated\":false,\"PatPlanNum\":null,\"PlanNum\":5,\"Result\":\"PlanDiffers\"}]}");
			InsPlanMemberImport insPlanMemberImport=ImportCalls.ImportMember(new ImportInsPlanMemberRequest { PatNum=10,CarrierName="Example Dental",SubscriberID="A1",Relationship="Self",DropOthers=true,
				MedicarePart="A",Coverages=new List<ImportInsPlanMemberRequestCoveragesItem> { new ImportInsPlanMemberRequestCoveragesItem { DateEffective=new DateOnly(2026,1,1) } } });
			Assert.AreEqual(("GroupNum",9L),(insPlanMemberImport.Coverages.Single().Differs.Single(),insPlanMemberImport.DroppedPatPlanNums.Single()));
			Assert.AreEqual(("A",true,"2026-01-01"),((string?)listBodies[0]["MedicarePart"],(bool)listBodies[0]["DropOthers"]!,(string?)listBodies[0]["Coverages"]![0]!["DateEffective"]));
		}
		#endregion 834

		#region Trojan and the Canadian list
		[TestMethod]
		public void TrojanPlan_IsAppliedWhole_AndDropped() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.ApplyTrojanPlan,"{\"PlanNum\":5}");
			TrojanObject trojanObject=new TrojanObject { TROJANID="T100",ENAME="Example Works",PLANDESC="Group",POLICYNO="100",BenefitNotes="Synthetic.",
				BenefitList=new List<Benefit> { new Benefit { BenefitType=InsBenefitType.CoInsurance,CovCatNum=6,Percent=80,MonetaryAmt=-1 } } };
			Assert.IsTrue(ImportCalls.ApplyTrojan(trojanObject,new Carrier { CarrierName="Example Dental" },isUpdatingBenefits:false,planNote:null));
			Assert.IsFalse(listBodies[0].ContainsKey("Benefits"),"Left as they are.");
			Assert.IsFalse(listBodies[0].ContainsKey("PlanNote"));
			ImportCalls.ApplyTrojan(trojanObject,new Carrier { CarrierName="Example Dental" },isUpdatingBenefits:true,planNote:"New note.");
			Assert.AreEqual((80,"New note.","Example Dental"),((int)listBodies[1]["Benefits"]![0]!["Percent"]!,(string?)listBodies[1]["PlanNote"],(string?)listBodies[1]["Carrier"]!["CarrierName"]));
			_kit.Serve(ApiOperations.ApplyTrojanPlan,"{\"PlanNum\":null}");
			Assert.IsFalse(ImportCalls.ApplyTrojan(trojanObject,new Carrier { CarrierName="Example Dental" },false,null),"No plan has the ID.");
			listBodies=_kit.Serve(ApiOperations.DropTrojanPlan,"{}");
			ImportCalls.DropTrojan("T100");
			Assert.AreEqual("{\"TrojanID\":\"T100\"}",listBodies.Single().ToJsonString());
			_kit.TakeRequests();
			foreach(string? trojanID in new[] { "","  ",null }) {
				ImportCalls.DropTrojan(trojanID!);
				trojanObject.TROJANID=trojanID;
				Assert.IsFalse(ImportCalls.ApplyTrojan(trojanObject,new Carrier { CarrierName="Example Dental" },true,"Note."));
			}
			_kit.AssertRequests();//a blank ID is that of every plan that is not Trojan's
		}

		[TestMethod]
		public void CanadianCarriers_AreSentAsTheListHasThem() {
			ItransNCpl itransNCpl=JsonConvert.DeserializeObject<ItransNCpl>("{\"Carriers\":[{\"Name\":{\"En\":\"Example Life\",\"Fr\":\"Exemple Vie\"},\"Bin\":\"000001\",\"Versions\":[\"04\"],\"Claim_11\":\"Y\","
				+"\"Telephone\":[],\"Address\":[{\"Street1\":\"1 Test St\",\"City\":\"Sampletown\",\"Province\":\"ON\",\"Postal_Code\":\"A1A 1A1\"}],\"Network\":[{\"Network_Folder\":\"TEST\"}]},"
				+"{\"Name\":{\"En\":\"No version\"},\"Bin\":\"000002\",\"Versions\":[]},{\"Name\":{\"En\":\"No version either\"},\"Bin\":\"000003\",\"Versions\":[\"new\",\"123\"]},"
				+"{\"Name\":{\"Fr\":\"Sans nom\"},\"Bin\":\"000004\",\"Versions\":[\"04\"]},{\"Name\":{\"En\":\"No number\"},\"Versions\":[\"04\"]},null]}")!;
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.ImportCanadianCarriers,"{\"Created\":1,\"Updated\":0,\"Skipped\":0}");
			ItransNCpl.UpdateCarriersFromJsonList(itransNCpl,isAutomatic:false,ItransImportFields.Phone|ItransImportFields.AddMissing);
			JsonObject body=listBodies.Single();
			CollectionAssert.AreEqual(new[] { "Phone","AddMissing" },body["Import"]!.AsArray().Select(x => (string?)x).ToList());
			Assert.AreEqual(1,body["Carriers"]!.AsArray().Count,"One without a version, a name or a number is left out: the service would refuse the whole list.");
			JsonNode carrier=body["Carriers"]![0]!;
			Assert.AreEqual(("000001","Example Life","Exemple Vie","ON","TEST",4),((string?)carrier["ElectID"],(string?)carrier["CarrierName"],(string?)carrier["CarrierNameFrench"],(string?)carrier["State"],
				(string?)carrier["NetworkFolders"]![0],(int)carrier["Versions"]![0]!));
			Assert.AreEqual("ClaimAckEmbedded_11e",(string?)carrier["SupportedTypes"]!.AsArray().Single());
			Assert.IsFalse((bool)body["IsAutomatic"]!);
		}

		///<summary>Where insurance setup is read through the API: it keeps the list and says that it was imported last, so nothing is asked of a database, which this suite does not have.</summary>
		[TestMethod]
		public void CanadianList_IsKeptByTheApi_WhereItIsReadThroughIt() {
			const string JSON="{\"Carriers\":[{\"Name\":{\"En\":\"Example Life\"},\"Bin\":\"000001\",\"Versions\":[\"04\"]}]}";
			bool isSameList=false;
			int countSkipped=0;
			List<JsonObject> listBodies=new List<JsonObject>();
			_kit.Server.FuncRaw=x => {
				if(!x.PathAndQuery.EndsWith("/carriers/ImportCanadian",StringComparison.Ordinal)) {
					return null;
				}
				listBodies.Add(JsonNode.Parse(x.Body)!.AsObject());
				return new FakeRawAnswer { Body=System.Text.Encoding.UTF8.GetBytes("{\"Created\":0,\"Updated\":1,\"Skipped\":"+countSkipped+",\"IsSameList\":"+(isSameList ? "true" : "false")+"}") };
			};
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(ApiPracticeTime.FromName("America/Toronto").TimeZone,true);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.InsuranceSetup;
			try {
				Assert.AreEqual("",ItransNCpl.ImportList(JSON,new DateTime(2026,9,1,8,0,0),7,isAutomatic:true,ItransImportFields.None));
				Assert.AreEqual((JSON,"2026-09-01T08:00:00-04:00",true),((string)listBodies[0]["ListText"]!,(string)listBodies[0]["ListDateTime"]!,(bool)listBodies[0]["IsAutomatic"]!));
				Assert.AreEqual(1,listBodies[0]["Carriers"]!.AsArray().Count);
				isSameList=true;
				StringAssert.Contains(ItransNCpl.ImportList(JSON,new DateTime(2026,9,1,9,0,0),7,isAutomatic:true,ItransImportFields.None),"has not changed");
				isSameList=false;
				countSkipped=2;
				StringAssert.Contains(ItransNCpl.ImportList(JSON,new DateTime(2026,9,1,9,0,0),7,isAutomatic:false,ItransImportFields.None),"could not be saved: 2.");
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
				PracticeClock.FuncGetPracticeTimeOverride=null;
			}
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			try {
				Assert.IsFalse(ImportCalls.IsCanadianListKept(),"Only saved through the API: it can be older than ListText.");
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}
		#endregion Trojan and the Canadian list

		#region Database Maintenance
		[TestMethod]
		public void MaintenanceFixes_AreTheApis_AndOneItCannotDoSaysSo() {
			List<string> listChecks=new List<string>();
			_kit.Lists.Serve(ApiOperations.RunInsuranceMaintenanceCheck,call => {
				listChecks.Add((string)call.Body["Check"]!);
				Assert.AreEqual("Fix",(string?)call.Body["Mode"]);
				return new JsonObject { ["Check"]=call.Body["Check"]!.DeepClone(),["Mode"]="Fix",["Log"]="done\r\n",["NumberFound"]=1 };
			});
			Func<bool,DbmMode,string>[] arrayChecks=new Func<bool,DbmMode,string>[] { DatabaseMaintenances.BenefitsWithExactDuplicatesForInsPlan,DatabaseMaintenances.CanadaCarriersCdaMissingInfo,
				DatabaseMaintenances.DiscountPlanSubWithInvalidDiscountPlanNum,DatabaseMaintenances.FeeDeleteDuplicates,DatabaseMaintenances.FeeDeleteForInvalidProc,
				DatabaseMaintenances.FeeScheduleHiddenWithPatient,DatabaseMaintenances.InsPlanInvalidCarrier,DatabaseMaintenances.InsPlanNoClaimForm,DatabaseMaintenances.PatPlanDeleteWithInvalidInsSubNum,
				DatabaseMaintenances.PatPlanDeleteWithInvalidPatNum,DatabaseMaintenances.PatPlanOrdinalTwoToOne,DatabaseMaintenances.PatPlanOrdinalZeroToOne,
				DatabaseMaintenances.InsVerifyRedundantEntries,DatabaseMaintenances.InsPendingWithInvalidPatient };
			foreach(Func<bool,DbmMode,string> funcCheck in arrayChecks) {
				Assert.AreEqual("done\r\n",funcCheck(true,DbmMode.Fix));
			}
			CollectionAssert.AreEqual(arrayChecks.Select(x => x.Method.Name).ToList(),listChecks);
			InsuranceKit.AssertTouchesTheDatabase(() => DatabaseMaintenances.InsPlanNoClaimForm(true,DbmMode.Check),"Finding stays the program's.");
			Assert.AreEqual(arrayChecks.Length,listChecks.Count);
			_kit.Lists.RefusalNext=InsuranceKit.Refused(403,"forbidden","");
			StringAssert.StartsWith(DatabaseMaintenances.InsPlanNoClaimForm(true,DbmMode.Fix),"InsPlanNoClaimForm: not fixed:");
		}
		#endregion Database Maintenance
	}
}
