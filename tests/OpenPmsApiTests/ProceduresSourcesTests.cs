// Procedures entered or changed from elsewhere than the chart, through the OpenPMS API (docs/specs/api-procedures.md, 7.1): the account, dictation, a school screening,
// a repeating charge, Edit Claim, Canada's lab fees, Database Maintenance and the merge of providers: what each sends, that the program logs and computes nothing of it
// again, and the refusal of several procedures that names them as staff know them. No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;
using B=OpenPmsDentalBusiness;
using static OpenPmsApi.Tests.ProceduresApiKit;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ProceduresSourcesTests {
		private ProceduresApiKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new ProceduresApiKit();
			B.ProcedureCodes.FillCacheFromTable(B.Crud.ProcedureCodeCrud.ListToTable(new List<B.ProcedureCode> {
				new B.ProcedureCode { CodeNum=31,ProcCode="Z0001" },new B.ProcedureCode { CodeNum=32,ProcCode="Z0002" } },"ProcedureCode"));
		}

		[TestCleanup]
		public void TestCleanup() {
			B.ProcedureCodes.ClearCache();
			_kit.Dispose();
		}

		private B.Procedure Store(long procNum,Action<B.Procedure>? action=null) {
			B.Procedure procedure=MakeProcedure(procNum,action);
			_kit.Store(procedure);
			return procedure;
		}

		private static string ETagOf(ProceduresApiKit kit,long procNum) {
			return FakeSetupListsApi.ETagOf(kit.GetStored(procNum));
		}

		#region Several at once: someone else's change
		[TestMethod]
		public void Several_EachGoesWithItsETag_AndAChangedOneRefusesThemAll_ByItsName() {
			B.Procedure procedure1=Store(41);
			B.Procedure procedure2=Store(42,x => { x.CodeNum=32; x.ToothNum="14"; });
			_kit.ServeMany(ApiOperations.UpdateProcedures,(body,jsonObject) => jsonObject["ProvNum"]=body["ProvNum"]!.DeepClone());
			List<B.Procedure> listProcedures=new List<B.Procedure> { procedure1,procedure2 };
			string eTag1=ETagOf(_kit,41);
			string eTag2=ETagOf(_kit,42);
			ProcedureSaves.EditAll(listProcedures,null,4,null,new Dictionary<string,string>(),null);
			Assert.AreEqual((eTag1,eTag2),((string?)_kit.GetBody()["ETags"]!["41"],(string?)_kit.GetBody()["ETags"]!["42"]));
			_kit.AssertRequests("GET /procedurelogs/41","GET /procedurelogs/42","POST /procedurelogs/EditAll");
			//Changed since the window read them, in what this save changes: nothing is sent.
			Store(41);
			Store(42,x => { x.CodeNum=32; x.ToothNum="14"; x.ProvNum=9; });
			ApiException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => ProcedureSaves.EditAll(listProcedures,null,4,null,new Dictionary<string,string>(),null));
			string name=new DateTime(2026,12,1).ToShortDateString()+" Z0002 #14";
			Assert.AreEqual("These procedures were changed on another computer. Nothing was saved. Look at them again:\r\n"+name,ProcedureCalls.GetUserText(ex));
			Assert.IsFalse(ex.Message.Contains("Z0002") || ex.Message.Contains("42"),"The message, which the logs write, names none.");
			_kit.AssertRequests("GET /procedurelogs/41","GET /procedurelogs/42");
			//In something else: it stays.
			Store(42,x => { x.CodeNum=32; x.ToothNum="14"; x.Prognosis=77; });
			ProcedureSaves.EditAll(listProcedures,null,4,null,new Dictionary<string,string>(),null);
			_kit.TakeRequests();
			//Between the read and the save the API says which: staff read its date, code and tooth, never its number.
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(412,"changed","Procedures changed since you read them",x => x["ProcNums"]=new JsonArray(42));
			Store(41);
			Store(42,x => { x.CodeNum=32; x.ToothNum="14"; });
			ApiPreconditionFailedException exChanged=Assert.ThrowsExactly<ApiPreconditionFailedException>(
				() => ProcedureSaves.EditAll(listProcedures,null,4,null,new Dictionary<string,string>(),null));
			StringAssert.EndsWith(ProcedureCalls.GetUserText(exChanged),"\r\n"+name);
			CollectionAssert.AreEqual(new List<long> { 42 },exChanged.ProcNums.ToList());
			_kit.AssertNotLogged("Z0002");
		}

		[TestMethod]
		public void Several_ByTheirNumbersAlone_AreNamedByWhatIsStored() {
			Store(41);
			_kit.Api.Serve(ApiOperations.DeleteProcedures,call => new JsonObject { ["Deleted"]=new JsonArray(41),["AptNumsDeleted"]=new JsonArray(),["Skipped"]=new JsonArray() });
			B.TreatPlanProcDelete.Delete(5,new List<long> { 41 });
			Assert.AreEqual(ETagOf(_kit,41),(string?)_kit.GetBody()["ETags"]!["41"]);
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(412,"changed","Procedures changed since you read them",x => x["ProcNums"]=new JsonArray(41));
			StringAssert.EndsWith(B.TreatPlanProcDelete.Delete(5,new List<long> { 41 }).Refusal,new DateTime(2026,12,1).ToShortDateString()+" Z0001 #3");
		}

		///<summary>The Treatment Plan read through the API has each row's version: none is read again for a delete.</summary>
		[TestMethod]
		public void DeleteFromTheTreatmentPlan_GoesWithTheVersionsOfItsRows() {
			List<B.Procedure> listShown=new List<B.Procedure> { Store(41),Store(42,x => { x.CodeNum=32; x.ToothNum="14"; }),Store(43) };
			List<long> listProcNums=new List<long> { 41,42,43 };
			Dictionary<long,string> dictETags=listProcNums.ToDictionary(x => x,x => ETagOf(_kit,x));
			//As the service: it knows the newest version of each, and names those that are not.
			_kit.Api.Serve(ApiOperations.DeleteProcedures,call => {
				List<long> listOld=call.Body["ProcNums"]!.AsArray().Select(x => (long)x!).Where(x => (string?)call.Body["ETags"]![ProcedureCalls.ToText(x)]!=ETagOf(_kit,x)).ToList();
				if(listOld.Count>0) {
					throw new FakeSetupListsApi.Refusal(412,"changed","Procedures changed since you read them",x => x["ProcNums"]=new JsonArray(listOld.Select(y => (JsonNode?)JsonValue.Create(y)).ToArray()));
				}
				return new JsonObject { ["Deleted"]=call.Body["ProcNums"]!.DeepClone(),["AptNumsDeleted"]=new JsonArray(),["Skipped"]=new JsonArray() };
			});
			CollectionAssert.AreEqual(listProcNums,B.TreatPlanProcDelete.Delete(5,listProcNums,listShown,dictETags).ListProcNumsDeleted);
			_kit.AssertRequests("POST /procedurelogs/Remove");
			//A row without a version is read as before, by itself.
			dictETags.Remove(42);
			CollectionAssert.AreEqual(listProcNums,B.TreatPlanProcDelete.Delete(5,listProcNums,listShown,dictETags).ListProcNumsDeleted);
			_kit.AssertRequests("GET /procedurelogs/42","POST /procedurelogs/Remove");
			//Changed since in what the delete does not look at: it goes, as before. All are read then, for the versions of now.
			dictETags[42]=ETagOf(_kit,42);
			_kit.ChangeElsewhere(42,"Prognosis",77);
			CollectionAssert.AreEqual(listProcNums,B.TreatPlanProcDelete.Delete(5,listProcNums,listShown,dictETags).ListProcNumsDeleted);
			_kit.AssertRequests("POST /procedurelogs/Remove","GET /procedurelogs/41","GET /procedurelogs/42","GET /procedurelogs/43","POST /procedurelogs/Remove");
			//Deleted since: it is left out, without a word.
			_kit.ChangeElsewhere(43,"ProcStatus","D");
			CollectionAssert.AreEqual(new List<long> { 41,42 },B.TreatPlanProcDelete.Delete(5,listProcNums,listShown,dictETags).ListProcNumsDeleted);
			_kit.TakeRequests();
			//Completed since: nothing is deleted, and staff read which one.
			_kit.ChangeElsewhere(42,"ProcStatus","C");
			B.TpDeleteResult tpDeleteResult=B.TreatPlanProcDelete.Delete(5,listProcNums,listShown,dictETags);
			Assert.AreEqual(0,tpDeleteResult.ListProcNumsDeleted.Count);
			Assert.AreEqual("These procedures were changed on another computer. Nothing was saved. Look at them again:\r\n"+new DateTime(2026,12,1).ToShortDateString()+" Z0002 #14",tpDeleteResult.Refusal);
			_kit.AssertRequests("POST /procedurelogs/Remove","GET /procedurelogs/41","GET /procedurelogs/42","GET /procedurelogs/43");
			//Any other refusal is said at once.
			_kit.Api.RefusalNext=Refused(409,"appointment_empty","At least one procedure must be attached to the appointment.");
			Assert.AreEqual("At least one procedure must be attached to the appointment.",B.TreatPlanProcDelete.Delete(5,new List<long> { 41 },listShown,dictETags).Refusal);
			_kit.AssertRequests("POST /procedurelogs/Remove");
		}

		[TestMethod]
		public void Several_AfterALostAnswer_GoAgainWithTheSameETags() {
			B.Procedure procedure=Store(41);
			List<B.Procedure> listProcedures=new List<B.Procedure> { procedure };
			int countSaved=0;
			_kit.ServeMany(ApiOperations.UpdateProcedures,(body,jsonObject) => { countSaved++; jsonObject["ProvNum"]=4; });
			_kit.Api.CountAnswersToLose=5;
			Assert.ThrowsExactly<ApiUnavailableException>(() => ProcedureSaves.EditAll(listProcedures,null,4,null,new Dictionary<string,string>(),null));
			_kit.Api.CountAnswersToLose=0;
			_kit.TakeRequests();
			ProcedureSaves.EditAll(listProcedures,null,4,null,new Dictionary<string,string>(),null);
			_kit.AssertRequests("POST /procedurelogs/EditAll");
			Assert.AreEqual(1,countSaved);
		}
		#endregion Several at once: someone else's change

		#region Sources
		[TestMethod]
		public void AccountsQuickChargeAndSalesTax_SayWhoEntersThem_AndWhatIsTaxed() {
			_kit.ServeCreate();
			B.Procedure procedure=MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED,x => x.ProcStatus=B.ProcStat.C);
			ProcedureSaves.Create(new ProcedureSave(procedure,procedure.Copy()) { IsQuickAdd=true,Source=ProcedureSources.QuickCharge },null);
			Assert.AreEqual("QuickCharge",(string?)_kit.GetBody()["Source"]);
			Assert.IsFalse(_kit.GetBody().ContainsKey("SalesTaxProcNums"));
			procedure=MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED,x => x.ProcStatus=B.ProcStat.C);
			ProcedureSave procedureSave=new ProcedureSave(procedure,procedure.Copy()) { IsQuickAdd=true,Source=ProcedureSources.SalesTax,SalesTaxProcNums=new List<long> { 41,42 } };
			procedureSave.Answers["sales_tax_exists"]="Yes";
			ProcedureSaves.Create(procedureSave,null);
			AssertJson("[41,42]",_kit.GetBody()["SalesTaxProcNums"]);
			AssertJson("{'Answers':{'sales_tax_exists':'Yes'},'IsQuickAdd':true}",_kit.GetBody()["Edited"]);
			Assert.AreEqual("SalesTax",(string?)_kit.GetBody()["Source"]);
		}

		///<summary>Ortho Auto Claims wrote its monthly procedure to the database itself, which stops once the area is saved through the API.</summary>
		[TestMethod]
		public void OrthoAuto_TheMonthlyProcedure_IsEnteredThroughTheApi_AndTakenBackThroughIt() {
			_kit.ServeCreate();
			B.Procedure procedure=new B.Procedure { PatNum=5,CodeNum=31,ProvNum=4,ClinicNum=3,ProcStatus=B.ProcStat.C,ProcDate=new DateTime(2026,12,1),ProcFee=0,Surf="",ToothNum="" };
			ProcedureSaves.EnterOrthoAuto(procedure);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("OrthoAuto",(string?)body["Source"]);
			JsonObject jsonObjectEntry=body["Entries"]!.AsArray().Single()!.AsObject();
			Assert.AreEqual(("C","2026-12-01",31L,4L,3L),((string?)jsonObjectEntry["ProcStatus"],(string?)jsonObjectEntry["ProcDate"],(long)jsonObjectEntry["CodeNum"]!,
				(long)jsonObjectEntry["ProvNum"]!,(long)jsonObjectEntry["ClinicNum"]!));
			CollectionAssert.AreEquivalent(new[] { "ClinicNum","CodeNum","ProcDate","ProcStatus","ProvNum" },jsonObjectEntry.Select(x => x.Key).ToArray(),
				"The API refuses any other field of it (400 not_allowed), and stores it without a fee.");
			Assert.IsTrue(procedure.ProcNum>0);
			_kit.AssertRequests("POST /procedurelogs/Batch");
		}

		///<summary>The API does not take the procedure: no claim is asked for, and nothing is taken back.</summary>
		[TestMethod]
		public void OrthoAuto_TheProcedureIsRefused_NoClaimIsAskedFor() {
			_kit.ServeCreate(call => throw Refused(403,"not_granted","Not authorized for Complete Procedure Create."));
			B.OrthoAutoMade orthoAutoMade=B.OrthoAutoClaims.Make(new B.OrthoAutoEarlier(null,false),() => {
				B.Procedure procedure=new B.Procedure { PatNum=5,CodeNum=31,ProvNum=4,ProcStatus=B.ProcStat.C,ProcDate=new DateTime(2026,12,1),Surf="",ToothNum="" };
				ProcedureSaves.EnterOrthoAuto(procedure);
				return procedure;
			},x => throw new AssertFailedException("A claim."),x => throw new AssertFailedException("Taken back."));
			Assert.IsFalse(orthoAutoMade.IsMade);
			Assert.IsFalse(orthoAutoMade.IsUnknown);
			StringAssert.Contains(orthoAutoMade.Reason,"Not authorized for Complete Procedure Create.");
		}

		[TestMethod]
		public void Dictation_IsSaidOfNewOnes_AndOfThoseItCompletes() {
			_kit.ServeCreate();
			ProcedureSaves.Add(5,new List<B.Procedure> { MakeProcedure(0) },new List<long>(),null,ProcedureSources.Dictation,null);
			Assert.AreEqual("Dictation",(string?)_kit.GetBody()["Source"]);
			B.Procedure procedure=Store(41);
			_kit.ServeMany(ApiOperations.ChangeProcedureStatuses,(body,jsonObject) => jsonObject["ProcStatus"]="C");
			ProcedureSaves.ChangeStatuses(new List<B.Procedure> { procedure },B.ProcStat.C,DateTime.MinValue,4,null,ProcedureSources.Dictation);
			Assert.AreEqual("Dictation",(string?)_kit.GetBody()["Source"]);
		}

		[TestMethod]
		public void RepeatingCharge_TheManualOne_IsSentWithItsNumber_AndOnceForAClick() {
			int countCreated=0;
			_kit.ServeCreate(call => countCreated++);
			object window=new object();
			B.Procedure procedure=MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED,x => { x.ProcStatus=B.ProcStat.C; x.BillingNote="Monthly"; });
			_kit.Api.CountAnswersToLose=5;
			Assert.ThrowsExactly<ApiUnavailableException>(() => ProcedureSaves.AddRepeatingCharge(window,procedure,61));
			_kit.Api.CountAnswersToLose=0;
			procedure=procedure.Copy();//the second click makes it again
			ProcedureSaves.AddRepeatingCharge(window,procedure,61);
			Assert.AreEqual(1,countCreated);
			JsonObject jsonObjectEntry=_kit.GetBody()["Entries"]![0]!.AsObject();
			Assert.AreEqual(("RepeatingCharge",61L,"Monthly"),((string?)_kit.GetBody()["Source"],(long)jsonObjectEntry["RepeatChargeNum"]!,(string?)jsonObjectEntry["BillingNote"]));
			Assert.IsFalse(_kit.GetBody().ContainsKey("Edited"));
			Assert.AreEqual(901,procedure.ProcNum);
			ProcedureSaves.AddRepeatingCharge(window,MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED),61);
			Assert.AreEqual(2,countCreated,"A click after an answer is another charge.");
		}

		[TestMethod]
		public void Screening_PlansAndCompletes_EachWithItsSource_AndARefusalNamesWhatIsNotInTheChart() {
			_kit.ServeCreate();
			B.Procedure procedurePlanned=Store(41,x => { x.CodeNum=31; x.ToothNum="3"; x.Surf="O"; });
			_kit.ServeMany(ApiOperations.ChangeProcedureStatuses,(body,jsonObject) => jsonObject["ProcStatus"]="C");
			long GetCodeNum(string procCode) {
				return procCode=="Z0001" ? 31 : procCode=="Z0002" ? 32 : 0;
			}
			B.Procedure? Find(ScreeningProcedure screeningProcedure) {
				return screeningProcedure.ToothNum=="3" ? procedurePlanned : null;
			}
			List<ScreeningProcedure> listScreeningProcedures=new List<ScreeningProcedure> {
				new ScreeningProcedure("Z0001",B.ProcStat.TP,"3","O"),//planned already
				new ScreeningProcedure("Z0001",B.ProcStat.TP,"14","OL"),
				new ScreeningProcedure("Z0001",B.ProcStat.C,"3","O"),//where it is planned
				new ScreeningProcedure("Z0002",B.ProcStat.C),
				new ScreeningProcedure("Z9999",B.ProcStat.C),//a code the practice does not have
			};
			Assert.AreEqual("The screening is saved, but these procedures were not entered in the chart. Enter them there:\r\nZ9999\r\nThe practice has no such procedure code.",
				ScreeningApi.Enter(5,4,3,listScreeningProcedures,Find,GetCodeNum));
			List<JsonObject> listBodies=_kit.GetBodies();
			AssertJson("{'PatNum':5,'Entries':[{'CodeNum':31,'ProcStatus':'TP','ClinicNum':3,'ProvNum':4,'ToothNum':'14','Surf':'OL'}],'Source':'Screening'}",listBodies[0]);
			listBodies[1].Remove("ETags");
			AssertJson("{'ProcNums':[41],'ProcStatus':'C','ProvNum':4,'Source':'Screening'}",listBodies[1]);
			AssertJson("{'PatNum':5,'Entries':[{'CodeNum':32,'ProcStatus':'C','ClinicNum':3,'ProvNum':4}],'Source':'Screening'}",listBodies[2]);
			_kit.AssertRequests("POST /procedurelogs/Batch","GET /procedurelogs/41","POST /procedurelogs/ChangeStatus","POST /procedurelogs/Batch");
			//A user who may not complete: the others are entered, and staff read which are not.
			int countCreated=0;
			_kit.ServeCreate(call => {
				countCreated++;
				if((string?)call.Body["Entries"]![0]!["ProcStatus"]=="C") {
					throw Refused(403,"not_granted","Not authorized for Complete Procedure Create.");
				}
			});
			listScreeningProcedures=new List<ScreeningProcedure> { new ScreeningProcedure("Z0001",B.ProcStat.C,"14","OL"),new ScreeningProcedure("Z0001",B.ProcStat.TP,"19","O"),
				new ScreeningProcedure("Z0002",B.ProcStat.C) };
			Assert.AreEqual("The screening is saved, but these procedures were not entered in the chart. Enter them there:\r\nZ0001 #14 OL, Z0002\r\n"
				+"Not authorized for Complete Procedure Create.",ScreeningApi.Enter(5,0,0,listScreeningProcedures,Find,GetCodeNum));
			Assert.AreEqual(3,countCreated);
			AssertJson("{'CodeNum':32,'ProcStatus':'C','ClinicNum':null}",_kit.GetBody()["Entries"]![0]);
		}
		#endregion Sources

		#region Edit Claim
		///<summary>Edit Claim may mark the claim as sent with the save that changes its place of service: the procedures go first, while it is not sent. A claim that is not saved leaves
		///them as they were, and a place that is refused leaves the claim.</summary>
		[TestMethod]
		public void EditClaim_ThePlaceOfService_GoesBeforeTheClaim_AndBackWhenTheClaimIsNotSaved() {
			B.Procedure procedure1=Store(41,x => x.PlaceService=B.PlaceOfService.Office);
			B.Procedure procedure2=Store(42,x => x.PlaceService=B.PlaceOfService.InpatHospital);
			List<B.Procedure> listProcedures=new List<B.Procedure> { procedure1,procedure2 };
			string GetPlaces() {
				Assert.IsTrue(listProcedures.All(x => (string?)_kit.GetStored(x.ProcNum)["PlaceService"]==x.PlaceService.ToString()),"The window has what is stored.");
				return string.Join(" ",listProcedures.Select(x => x.PlaceService));
			}
			bool isClaimSent=false;
			_kit.ServeMany(ApiOperations.UpdateProcedures,(body,jsonObject) => {
				if(isClaimSent) {
					throw Refused(403,"permission_denied","Not authorized for: Claim Sent Edit");
				}
				jsonObject["PlaceService"]=body["PlaceService"]!.DeepClone();
			});
			Assert.IsFalse(ProcedureSaves.SaveClaimWithPlace(listProcedures,B.PlaceOfService.PatientsHome,() => {
				Assert.AreEqual("PatientsHome PatientsHome",GetPlaces());
				return false;//refused, or a question of it cancelled
			}));
			Assert.AreEqual("Office InpatHospital",GetPlaces());
			Assert.IsTrue(ProcedureSaves.SaveClaimWithPlace(listProcedures,B.PlaceOfService.PatientsHome,() => isClaimSent=true));
			Assert.AreEqual("PatientsHome PatientsHome",GetPlaces());
			Assert.ThrowsExactly<ApiForbiddenException>(() => ProcedureSaves.SaveClaimWithPlace(listProcedures,B.PlaceOfService.Office,() => {
				Assert.Fail("The claim is not saved.");
				return true;
			}));
			Assert.AreEqual("PatientsHome PatientsHome",GetPlaces());
			//The window
			string source=ApiAreaTests.ReadSource("OpenPmsDental","Forms","FormClaimEdit.ClaimsMove.cs");
			StringAssert.Contains(source,"ProcedureSaves.SaveClaimWithPlace(listProceduresToUpdatePlaceOfService,");
		}

		[TestMethod]
		public void EditClaim_PlaceOfServiceAndProsthesis_AreOneCallForThoseThatGetTheSame() {
			B.Procedure procedure1=Store(41);
			B.Procedure procedure2=Store(42);
			B.Procedure procedure3=Store(43);
			_kit.ServeMany(ApiOperations.UpdateProcedures,(body,jsonObject) => {
				foreach(string column in new[] { "PlaceService","Prosthesis","DateOriginalProsth" }.Where(x => body.ContainsKey(x))) {
					jsonObject[column]=body[column]?.DeepClone();
				}
			});
			List<B.Procedure> listProcedures=new List<B.Procedure> { procedure1,procedure2 };
			B.Procedures.UpdatePlaceServiceOfClaim(listProcedures,B.PlaceOfService.PatientsHome);
			JsonObject body=_kit.GetBody();
			body.Remove("ETags");
			AssertJson("{'ProcNums':[41,42],'Source':'EditClaim','PlaceService':'PatientsHome'}",body);
			Assert.IsTrue(listProcedures.All(x => x.PlaceService==B.PlaceOfService.PatientsHome));
			B.Procedures.UpdatePlaceServiceOfClaim(new List<B.Procedure>(),B.PlaceOfService.Office);
			_kit.AssertRequests("GET /procedurelogs/41","GET /procedurelogs/42","POST /procedurelogs/EditAll");
			//Refused: they keep what is stored.
			_kit.Api.RefusalNext=Refused(409,"not_on_claim","A procedure is not on a claim.");
			Assert.ThrowsExactly<ApiException>(() => B.Procedures.UpdatePlaceServiceOfClaim(listProcedures,B.PlaceOfService.Office));
			Assert.IsTrue(listProcedures.All(x => x.PlaceService==B.PlaceOfService.PatientsHome));
			//The prosthesis: two replacements of one date, an initial one.
			(B.Procedure,B.Procedure) Change(B.Procedure procedureOld,string prosthesis,DateTime date) {
				B.Procedure procedureNew=procedureOld.Copy();
				procedureNew.Prosthesis=prosthesis;
				procedureNew.DateOriginalProsth=date;
				return (procedureNew,procedureOld);
			}
			List<(B.Procedure,B.Procedure)> listChanges=new List<(B.Procedure,B.Procedure)> { Change(procedure1,"R",new DateTime(2015,4,3)),
				Change(procedure2,"R",new DateTime(2015,4,3)),Change(procedure3,"I",DateTime.MinValue) };
			List<(B.Procedure,B.Procedure)> listSaved=new List<(B.Procedure,B.Procedure)>();
			_kit.TakeRequests();
			ProcedureSaves.EditClaimProsthesis(listChanges,listSaved);
			Assert.AreEqual(3,listSaved.Count);
			List<JsonObject> listBodies=_kit.GetBodies();
			listBodies.ForEach(x => x.Remove("ETags"));
			AssertJson("{'ProcNums':[41,42],'Source':'EditClaim','Prosthesis':'R','DateOriginalProsth':'2015-04-03'}",listBodies[0]);
			AssertJson("{'ProcNums':[43],'Source':'EditClaim','Prosthesis':'I','DateOriginalProsth':null}",listBodies[1]);
		}
		[TestMethod]
		public void AnEstimateBilledAgain_ClearsTheProceduresOwnMark_AndNoOther() {
			B.Procedure procedure=Store(41,x => x.NoBillIns=true);
			_kit.ServeSave((call,jsonObject) => jsonObject["NoBillIns"]=call.Body["NoBillIns"]!.DeepClone());
			B.ClaimProc claimProcOld=new B.ClaimProc { ClaimProcNum=1,ProcNum=41,Status=B.ClaimProcStatus.Estimate,NoBillIns=true };
			B.ClaimProc claimProcNew=claimProcOld.Copy();
			claimProcNew.NoBillIns=false;
			Assert.IsTrue(B.Procedures.ClearNoBillInsForBilledClaimProc(procedure,claimProcOld,claimProcNew));
			AssertJson("{'NoBillIns':false,'IsNoBillInsOwnOnly':true}",_kit.GetBody());
			_kit.AssertRequests("GET /procedurelogs/41","POST /procedurelogs/41/Save");
			Assert.IsFalse(procedure.NoBillIns);
			procedure=Store(41,x => x.NoBillIns=true);
			_kit.Api.RefusalNext=Refused(409,"not_billed","None of its estimates is billed.");
			Assert.ThrowsExactly<ApiException>(() => ProcedureSaves.ClearNoBillIns(procedure));
			Assert.IsTrue(procedure.NoBillIns);
		}
		#endregion Edit Claim

		#region Canada's lab fees
		[TestMethod]
		public void Labs_AreAttachedAndDetached_WithWhatWasLeft() {
			_kit.Api.Serve(ApiOperations.AttachProcedureLab,call => new JsonObject { ["Items"]=new JsonArray(),["Warnings"]=new JsonArray("One is on a claim.") });
			_kit.Api.Serve(ApiOperations.DetachProcedureLab,call => new JsonObject { ["ProcNum"]=43 });
			CollectionAssert.AreEqual(new List<string> { "One is on a claim." },ProcedureSaves.AttachLabs(41,new List<long> { 42,43 }));
			AssertJson("{'ProcNums':[42,43]}",_kit.GetBody());
			ProcedureSaves.DetachLab(43);
			_kit.AssertRequests("POST /procedurelogs/41/AttachLab","POST /procedurelogs/43/DetachLab");
		}

		[TestMethod]
		public void LabFeesOfEditProcedure_GoWithItsSave_AndWithANewOne() {
			B.Procedure procedure=Store(41);
			B.Procedure procedureOld=procedure.Copy();
			List<B.Procedure> listLabs=new List<B.Procedure> { new B.Procedure { ProcNum=42,ProcFee=50,ProcNumLab=41 } };
			Assert.IsTrue(LabFeesApi.IsAdding(listLabs,60,20));
			Assert.IsFalse(LabFeesApi.IsAdding(listLabs,0,0));
			_kit.ServeSave();
			ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld) { LabFees=new List<decimal> { 60,0 } },null);
			AssertJson("{'LabFees':[60,0]}",_kit.GetBody());
			_kit.AssertRequests("GET /procedurelogs/41","POST /procedurelogs/41/Save");
			_kit.ServeCreate();
			B.Procedure procedureNew=MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED);
			ProcedureSaves.Create(new ProcedureSave(procedureNew,procedureNew.Copy()) { LabFees=new List<decimal> { 25.5m,0 } },null);
			AssertJson("{'LabFees':[25.5,0]}",_kit.GetBody()["Edited"]);
			_kit.AssertRequests("POST /procedurelogs/Batch");
		}
		#endregion Canada's lab fees

		#region Database Maintenance and the merge of providers
		[TestMethod]
		public void Maintenance_TheFixIsTheApis_AndItsLogComesBack() {
			_kit.Api.Serve(ApiOperations.RunProceduresMaintenanceCheck,call => new JsonObject { ["Check"]=call.Body["Check"]!.DeepClone(),["Mode"]="Fix",["NumberFound"]=2,
				["Log"]="Procedures changed from UnitQty=0 to UnitQty=1: 2\r\n" });
			Assert.AreEqual("Procedures changed from UnitQty=0 to UnitQty=1: 2\r\n",B.DatabaseMaintenances.ProcedurelogUnitQtyZero(verbose:true,B.DbmMode.Fix));
			AssertJson("{'Check':'ProcedurelogUnitQtyZero','Mode':'Fix','Verbose':true}",_kit.GetBody());
			B.DatabaseMaintenances.ProcedurelogCodeNumInvalid(verbose:false,B.DbmMode.Fix,patNum:5);
			AssertJson("{'Check':'ProcedurelogCodeNumInvalid','Mode':'Fix','PatNum':5}",_kit.GetBody());
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"no_default_provider","There is no default provider");
			Assert.AreEqual("ProcedurelogWithInvalidProvNum: not fixed: There is no default provider\r\n",
				B.DatabaseMaintenances.ProcedurelogWithInvalidProvNum(verbose:false,B.DbmMode.Fix));
			//Each name is one the specification has, and only a Fix goes there.
			Assert.IsTrue(ProcedureMaintenance.IsRouted(B.DbmMode.Fix));
			Assert.IsFalse(ProcedureMaintenance.IsRouted(B.DbmMode.Check) || ProcedureMaintenance.IsRouted(B.DbmMode.Breakdown));
			ApiRouting.FuncIsRoutedOverride=null;
			Assert.IsFalse(ProcedureMaintenance.IsRouted(B.DbmMode.Fix));
		}

		[TestMethod]
		public void MergeProviders_IsOneCall_WithAnyOfTheAreasOn_AndNoneOtherwise() {
			_kit.Api.Serve(ApiOperations.MergeProviders,call => new JsonObject { ["ProvNum"]=2 });
			foreach(ApiArea apiArea in new[] { ApiArea.Procedures,ApiArea.Patients,ApiArea.Appointments,ApiArea.InsuranceSetup,ApiArea.SetupLists }) {
				ApiRouting.FuncIsRoutedOverride=x => x==apiArea;
				B.Providers.Merge(4,2);
				AssertJson("{'ProvNumFrom':4,'ProvNumInto':2}",_kit.GetBody());
				_kit.AssertRequests("POST /providers/Merge");
			}
			_kit.Api.RefusalNext=Refused(409,"claims_owned_by_program","The program sends and keeps the claims.");
			Assert.AreEqual("The program sends and keeps the claims.",ProcedureCalls.GetUserText(Assert.ThrowsExactly<ApiException>(() => B.Providers.Merge(4,2))));
			_kit.TakeRequests();
			foreach(ApiArea? apiArea in new ApiArea?[] { null,ApiArea.Statements }) {
				ApiRouting.FuncIsRoutedOverride=null;//as in the program
				if(apiArea!=null) {
					ApiRouting.FuncIsRoutedOverride=x => x==apiArea;
				}
				Assert.IsFalse(ProviderMergeApi.IsOn());
			}
		}
		#endregion Database Maintenance and the merge of providers

		#region The area off
		[TestMethod]
		public void AreaOff_TheseSavesAreTheProgramsOwn() {
			ApiRouting.FuncIsRoutedOverride=null;
			B.Procedure procedure=MakeProcedure(41);
			foreach(Action action in new Action[] {//each waits for a database that is not there
				() => B.Procedures.UpdatePlaceServiceOfClaim(new List<B.Procedure> { procedure },B.PlaceOfService.PatientsHome),
				() => B.Providers.Merge(4,2),
				() => B.DatabaseMaintenances.ProcedurelogUnitQtyZero(verbose:false,B.DbmMode.Fix),
			}) {
				Exception? exception=null;
				try {
					action();
				}
				catch(Exception ex) {
					exception=ex;
				}
				Assert.IsNotNull(exception);
				Assert.IsNotInstanceOfType<ApiException>(exception);
			}
			_kit.AssertRequests();
		}
		#endregion The area off
	}
}
