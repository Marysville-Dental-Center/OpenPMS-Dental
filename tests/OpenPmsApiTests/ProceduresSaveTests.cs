// MA-ROUTE-PROC (docs/specs/api-procedures.md, 4.1 to 4.3): saves of procedures through the OpenPMS API against the fake one: Edit Procedure's save, a new
// procedure, chart entry, several at once and the deletes: the request, what the program's row holds afterwards, a question, a refusal, someone else's change and an
// answer lost. No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;
using static OpenPmsApi.Tests.ProceduresApiKit;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ProceduresSaveTests {
		private ProceduresApiKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new ProceduresApiKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private static JsonArray Nums(params long[] arrayNums) {
			return new JsonArray(arrayNums.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
		}

		private JsonObject GetBodyBesideETags() {
			JsonObject jsonObject=_kit.GetBody();
			Assert.IsTrue(jsonObject.Remove("ETags"));
			return jsonObject;
		}

		///<summary>The procedure stored, as the window loaded it, and the window's own copy to change.</summary>
		private (B.Procedure procedure,B.Procedure procedureOld) Open(long procNum=41,Action<B.Procedure>? action=null) {
			B.Procedure procedureOld=MakeProcedure(procNum,action);
			_kit.Store(procedureOld);
			return (procedureOld.Copy(),procedureOld);
		}

		#region The area
		[TestMethod]
		public void Area_ItsOperationsAreServed_OnlyWithItsFeature_AndItIsOff() {
			SystemPart systemPart=new SystemPart { Name="core",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path=ProceduresArea.ResourcePath,Since="1.0",Operations=ApiRouting.GetOperationIds(ApiArea.Procedures).ToList() });
			SystemCapabilities systemCapabilities=new SystemCapabilities { ApiVersion="1.0" };
			systemCapabilities.Parts.Add(systemPart);
			Assert.IsFalse(ApiRouting.IsAreaServed(systemCapabilities,ApiArea.Procedures),"Without ProceduresArea the API does not do every write.");
			systemPart.Resources[0].Features=new List<string> { ProceduresArea.FeatureProceduresArea };
			Assert.IsTrue(ApiRouting.IsAreaServed(systemCapabilities,ApiArea.Procedures));
			CollectionAssert.DoesNotContain(ApiRouting.AreasInThisBuild.ToList(),ApiArea.Procedures);
		}
		#endregion The area

		#region Edit Procedure
		[TestMethod]
		public void Save_SendsOnlyWhatChanged_AndTheRowHoldsWhatIsStored() {
			(B.Procedure procedure,B.Procedure procedureOld)=Open();
			_kit.ServeSave((call,jsonObject) => jsonObject["TaxAmt"]=9.6);//with the estimates
			procedure.ProcFee=130;
			procedure.Surf="MOD";
			ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld) { IsFeeTyped=true,ClaimNumsSeen=new List<long>() },null);
			AssertJson("{'ClaimNumsSeen':[],'IsFeeTyped':true,'Procedure':{'ProcFee':130,'Surf':'MOD'}}",_kit.GetBody());
			_kit.AssertRequests("GET /procedurelogs/41","POST /procedurelogs/41/Save");
			Assert.AreEqual(9.6,procedure.TaxAmt);
			Assert.AreEqual(130,procedure.ProcFee);
			Assert.AreEqual(0,_kit.CountMultiVisitsRefreshed,"No status changed.");
		}

		///<summary>CLICKS: the window was filled with an answer that says its version.</summary>
		[TestMethod]
		public void Save_WithTheVersionShown_IsOneRequest_AndReadsOnlyWhenSomebodyChangedTheProcedure() {
			(B.Procedure procedure,B.Procedure procedureOld)=Open();
			string eTagShown=FakeSetupListsApi.ETagOf(_kit.GetStored(41));
			_kit.ServeSave();
			procedure.ProcFee=130;
			ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld) { ETagShown=eTagShown },null);
			_kit.AssertRequests("POST /procedurelogs/41/Save");
			(procedure,procedureOld)=Open();
			_kit.ChangeElsewhere(41,"Prognosis",77);//beside what is saved: it stays, and the save is done
			procedure.ProcFee=130;
			ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld) { ETagShown=eTagShown },null);
			_kit.AssertRequests("POST /procedurelogs/41/Save","GET /procedurelogs/41","POST /procedurelogs/41/Save");
			Assert.AreEqual(77,procedure.Prognosis);
			(procedure,procedureOld)=Open();
			_kit.ChangeElsewhere(41,"ProcFee",150);
			procedure.ProcFee=130;
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld) { ETagShown=eTagShown },null));
			_kit.AssertRequests("POST /procedurelogs/41/Save","GET /procedurelogs/41");
		}

		[TestMethod]
		public void Save_ToComplete_TellsThisComputer_AndKeepsTheNoteOfTheWindow() {
			(B.Procedure procedure,B.Procedure procedureOld)=Open();
			_kit.ServeSave((call,jsonObject) => jsonObject["DateComplete"]="2026-12-22");
			procedure.ProcStatus=B.ProcStat.C;
			procedure.Note="Two carpules.";
			ProcNoteSignature procNoteSignature=new ProcNoteSignature { BoxWidth=362,BoxHeight=79,
				Strokes=new List<List<List<decimal>>> { new List<List<decimal>> { new List<decimal> { 1,2 } } } };
			ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld) { Note="Two carpules.",ProcNoteNumSeen=0,Signature=procNoteSignature },null);
			AssertJson("{'Note':'Two carpules.','ProcNoteNumSeen':0,'Signature':{'BoxHeight':79,'BoxWidth':362,'Strokes':[[[1,2]]]},'Procedure':{'ProcStatus':'C','ProcDate':'2026-12-01'}}",_kit.GetBody());
			CollectionAssert.AreEqual(new List<long> { 41 },_kit.ListProcNumsCompleted);
			Assert.AreEqual(1,_kit.CountMultiVisitsRefreshed);
			Assert.AreEqual(new DateTime(2026,12,22),procedure.DateComplete);
			Assert.AreEqual("Two carpules.",procedure.Note);
		}

		[TestMethod]
		public void Save_AQuestion_IsAskedInTheApisWords_AndAnsweredInTheSameRequest() {
			(B.Procedure procedure,B.Procedure procedureOld)=Open();
			procedure.ProvNum=4;
			_kit.ServeSave((call,jsonObject) => {
				if(call.Body["Answers"]?["provider_fee"]==null) {
					throw Question("provider_fee","The provider will change the fee.");
				}
				if(call.Body["Answers"]?["auto_code"]==null) {
					throw Question("auto_code","Z0002 is the recommended procedure code.",("CodeNum",32),("Entry",null));
				}
				jsonObject["ProcFee"]=99;
			});
			List<string> listAsked=new List<string>();
			ProcedureSave procedureSave=new ProcedureSave(procedure,procedureOld);
			procedureSave.Answers["split_provider"]="Yes";//the window asked
			ProcedureSaves.Save(procedureSave,apiQuestion => {
				listAsked.Add(apiQuestion.Text+" "+apiQuestion.CodeNum);
				return apiQuestion.Code=="provider_fee" ? "Yes" : "No";
			});
			CollectionAssert.AreEqual(new List<string> { "The provider will change the fee. 0","Z0002 is the recommended procedure code. 32" },listAsked);
			AssertJson("{'Answers':{'split_provider':'Yes','provider_fee':'Yes','auto_code':'No'},'Procedure':{'ProvNum':4}}",_kit.GetBody());
			List<string> listKeys=_kit.Server.GetRequests().Where(x => x.Method=="POST").Select(x => x.GetHeader("Idempotency-Key")).ToList();
			Assert.AreEqual(3,listKeys.Distinct().Count(),"An answered request is another request.");
			_kit.AssertRequests("GET /procedurelogs/41","POST /procedurelogs/41/Save","POST /procedurelogs/41/Save","POST /procedurelogs/41/Save");
			Assert.AreEqual(99,procedure.ProcFee);
		}

		[TestMethod]
		public void Save_ANoThatStopsIt_SendsNothingMore_AndNeedsNoMessage() {
			(B.Procedure procedure,B.Procedure procedureOld)=Open();
			procedure.ProvNum=4;
			_kit.ServeSave((call,jsonObject) => throw Question("split_provider","The provider for the payment splits will be changed."));
			ApiException ex=Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld),x => "No"));
			Assert.AreEqual("",ProcedureCalls.GetUserText(ex));
			_kit.AssertRequests("GET /procedurelogs/41","POST /procedurelogs/41/Save");
			Assert.AreEqual(4,procedure.ProvNum,"The window keeps what was typed.");
			Assert.AreEqual(2L,(long?)_kit.GetStored(41)["ProvNum"]);
		}

		[TestMethod]
		public void Save_ARefusal_IsShownInTheProgramsWords_WhichTheLogNeverHas() {
			(B.Procedure procedure,B.Procedure procedureOld)=Open();
			procedure.ProcStatus=B.ProcStat.C;
			_kit.ServeSave();
			_kit.Api.RefusalNext=Refused(409,"future_appointment","Not allowed because of a future appointment.");
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld),null));
			Assert.AreEqual("Not allowed because of a future appointment.",ProcedureCalls.GetUserText(ex));
			_kit.AssertNotLogged("future appointment.");
			Assert.AreEqual("Not allowed because of a future appointment.",ProcedureCalls.GetTextShown(new CodeBase.ODException(ProcedureCalls.GetPlainText(ex),ex)));
			Assert.AreEqual("Not typed.",ProcedureCalls.GetTextShown(new CodeBase.ODException("Not typed.")));
			_kit.Api.RefusalNext=Refused(403,"date_locked","Locked by Administrator before 12/01/2026");
			ex=Assert.ThrowsExactly<ApiForbiddenException>(() => ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld),null));
			Assert.AreEqual("Locked by Administrator before 12/01/2026",ProcedureCalls.GetUserText(ex));
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(400,"validation_failed","The request is not valid",x => {
				x.Remove("detail");
				x["errors"]=new JsonArray(new JsonObject { ["field"]="Procedure.UnitQty",["code"]="invalid",["message"]="Qty not valid. Typical value is 1." });
			});
			ex=Assert.ThrowsExactly<ApiException>(() => ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld),null));
			Assert.AreEqual("Qty not valid. Typical value is 1.",ProcedureCalls.GetUserText(ex));
			Assert.AreEqual(0,_kit.ListProcNumsCompleted.Count);
		}

		[TestMethod]
		public void Save_SomeoneElsesChange_IsNeverOverwritten_AndWhatTheyChangedBesideItStays() {
			(B.Procedure procedure,B.Procedure procedureOld)=Open();
			_kit.ServeSave();
			//Another column, and the plans' audit: planned on an inactive plan only.
			_kit.ChangeElsewhere(41,"Prognosis",77);
			_kit.ChangeElsewhere(41,"ProcStatus","TPi");
			procedure.ProcFee=130;
			ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld),null);
			Assert.AreEqual(77,procedure.Prognosis);
			Assert.AreEqual(B.ProcStat.TPi,procedure.ProcStatus);
			_kit.TakeRequests();
			foreach((string column,JsonNode value) in new (string,JsonNode)[] { ("ProcFee",150),("ProcStatus","C"),("CodeNum",55),("IsLocked",true) }) {
				(procedure,procedureOld)=Open();
				_kit.ChangeElsewhere(41,column,value);
				procedure.ProcFee=130;
				ApiException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld),null),column);
				Assert.AreEqual("This procedure was changed on another computer. Close it and open it again to see the change.",ex.Message);
				_kit.AssertRequests("GET /procedurelogs/41");
			}
			//Between the read and the save: the API's own 412.
			(procedure,procedureOld)=Open();
			procedure.ProcFee=130;
			_kit.Api.ActionBeforeWrite=() => _kit.ChangeElsewhere(41,"ProcFee",160);
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld),null));
			Assert.AreEqual("160",_kit.GetStored(41)["ProcFee"]!.ToJsonString());
		}

		[TestMethod]
		public void Save_AfterALostAnswer_GoesAgainWithItsKey_AndIsNotDoneTwice() {
			(B.Procedure procedure,B.Procedure procedureOld)=Open();
			int countSaved=0;
			_kit.ServeSave((call,jsonObject) => countSaved++);
			procedure.ProcFee=130;
			_kit.Api.CountAnswersToLose=5;//the transport sends it again by itself
			Assert.ThrowsExactly<ApiUnavailableException>(() => ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld),null));
			_kit.Api.CountAnswersToLose=0;
			_kit.TakeRequests();
			ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld),null);
			_kit.AssertRequests("POST /procedurelogs/41/Save");
			Assert.AreEqual(1,countSaved);
			Assert.AreEqual(130,procedure.ProcFee);
		}

		[TestMethod]
		public void Save_WhatTheOperationDoesNotTake_IsNeverDroppedInSilence() {
			(B.Procedure procedure,B.Procedure procedureOld)=Open();
			procedure.ProcNumLab=42;
			Assert.ThrowsExactly<InvalidOperationException>(() => ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld),null));
			procedure.ProcNumLab=0;
			procedureOld.IsLocked=true;//nothing unlocks
			Assert.ThrowsExactly<InvalidOperationException>(() => ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld),null));
			_kit.AssertRequests();
		}

		[TestMethod]
		public void UpdateFields_OfAnotherWindow_SavesThoseAlone() {
			(B.Procedure procedure,B.Procedure procedureOld)=Open();
			_kit.ServeSave();
			B.Procedures.UpdateFields(procedure,procedureOld);
			_kit.AssertRequests();
			procedure.PlaceService=B.PlaceOfService.PatientsHome;
			B.Procedures.UpdateFields(procedure,procedureOld);
			AssertJson("{'Procedure':{'PlaceService':'PatientsHome'}}",_kit.GetBody());
		}

		[TestMethod]
		public void Create_StoresTheWindowsNewProcedure_OnceAtItsSave() {
			_kit.ServeCreate();
			B.Procedure procedureOld=MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED);
			B.Procedure procedure=procedureOld.Copy();
			procedure.ProvNum=4;
			ProcedureSave procedureSave=new ProcedureSave(procedure,procedureOld) { Note="First.",IsQuickAdd=true,TreatPlanNums=new List<long> { 61,62 } };
			procedureSave.Answers["drug_quantity"]="Yes";
			_kit.Api.CountAnswersToLose=5;
			Assert.ThrowsExactly<ApiUnavailableException>(() => ProcedureSaves.Create(procedureSave,null));
			_kit.Api.CountAnswersToLose=0;
			Assert.AreEqual(ProcedureSaves.PROCNUM_UNSAVED,procedure.ProcNum);
			ProcedureSaves.Create(procedureSave,null);
			JsonObject body=_kit.GetBody();
			JsonObject jsonObjectEntry=body["Entries"]![0]!.AsObject();
			Assert.AreEqual("TP|3|MO|First.|2026-12-01",string.Join("|",new[] { "ProcStatus","ToothNum","Surf","Note","ProcDate" }.Select(x => (string?)jsonObjectEntry[x])));
			Assert.IsTrue(jsonObjectEntry.ContainsKey("SiteNum") && jsonObjectEntry["SiteNum"]==null,"No site is said, or the API would take the patient's.");
			foreach(string column in new[] { "ProcNum","PatNum","AptNum","PlannedAptNum","ProcNumLab","IsCpoe","DateEntryC" }) {
				Assert.IsFalse(jsonObjectEntry.ContainsKey(column),column);
			}
			AssertJson("{'Answers':{'drug_quantity':'Yes'},'IsQuickAdd':true,'ProvNumOpened':2}",body["Edited"]);
			AssertJson("[61,62]",body["TreatPlanNums"]);
			Assert.AreEqual(901,procedure.ProcNum);
			Assert.AreEqual(12.5,procedure.DiscountPlanAmt);
			Assert.AreEqual(1,_kit.Api.Documents.Count,"Stored once.");
		}

		[TestMethod]
		public void Create_ChangedAfterALostAnswer_IsNotAddedTwice() {
			_kit.ServeCreate();
			B.Procedure procedure=MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED);
			B.Procedure procedureOld=procedure.Copy();
			_kit.Api.CountAnswersToLose=5;
			Assert.ThrowsExactly<ApiUnavailableException>(() => ProcedureSaves.Create(new ProcedureSave(procedure,procedureOld),null));
			_kit.Api.CountAnswersToLose=0;
			procedure.Surf="MOD";
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => ProcedureSaves.Create(new ProcedureSave(procedure,procedureOld),null));
			Assert.AreEqual("idempotency_mismatch",ex.Code);
			Assert.AreEqual(1,_kit.Api.Documents.Count);
			//The window stays open, and Save is pressed once more: the same answer, and still one. With what was sent first, it is that one.
			Assert.AreEqual("idempotency_mismatch",Assert.ThrowsExactly<ApiException>(() => ProcedureSaves.Create(new ProcedureSave(procedure,procedureOld),null)).Code);
			Assert.AreEqual(1,_kit.Api.Documents.Count);
			procedure.Surf=procedureOld.Surf;
			ProcedureSaves.Create(new ProcedureSave(procedure,procedureOld),null);
			Assert.AreEqual(ProceduresApiKit.PathOf(procedure.ProcNum),_kit.Api.Documents.Keys.Single());
		}

		[TestMethod]
		public void DeleteAndInvalidate_NeedTheProcedureAsItIs() {
			(B.Procedure _,B.Procedure procedureOld)=Open();
			foreach(ApiOperation apiOperation in new[] { ApiOperations.DeleteProcedure,ApiOperations.InvalidateProcedure }) {
				_kit.Api.Serve(apiOperation,call => null,call => "/procedurelogs/"+call.Values[0]);
			}
			Assert.IsTrue(B.Procedures.DeleteProcedure(procedureOld,procedureOld).IsSuccess);
			_kit.AssertRequests("GET /procedurelogs/41","DELETE /procedurelogs/41");
			_kit.Api.RefusalNext=Refused(409,"last_of_preauth","Not allowed to delete the last procedure from a preauthorization.");
			Assert.AreEqual("Not allowed to delete the last procedure from a preauthorization.",B.Procedures.DeleteProcedure(procedureOld,procedureOld).Msg);
			_kit.TakeRequests();
			ProcedureSaves.Invalidate(procedureOld);
			_kit.AssertRequests("GET /procedurelogs/41","POST /procedurelogs/41/Invalidate");
			Assert.AreEqual(2,_kit.CountMultiVisitsRefreshed);
		}

		[TestMethod]
		public void Prompts_AYesOfTheWindow_IsNotAskedAgain() {
			ProcedurePrompts procedurePrompts=new ProcedurePrompts("FormProcEdit");
			Assert.IsTrue(procedurePrompts.Keep(x => true)("Prosthesis date not entered. Continue anyway?"));
			Assert.IsFalse(procedurePrompts.Keep(x => false)("Drug quantity and unit are not entered.  Continue anyway?"));
			Assert.IsTrue(procedurePrompts.Keep(x => true)("Another question?"));
			AssertJson("{'prosthesis_date':'Yes'}",ProcedureCalls.ToBody(procedurePrompts.Answers));
		}
		#endregion Edit Procedure

		#region Chart entry
		[TestMethod]
		public void Add_OneClickIsOneRequest_WithItsGroups_AndEachRowGetsItsNumber() {
			_kit.ServeCreate(call => {
				if(call.Body["Entries"]![1]!["AutoCode"]==null) {
					throw Question("auto_code","Z0002 is the recommended procedure code.",("CodeNum",32),("Entry",1));
				}
			});
			List<B.Procedure> listProcedures=new List<B.Procedure> { MakeProcedure(0),MakeProcedure(0,x => { x.ProcStatus=B.ProcStat.C; x.ToothNum="4"; x.Note="Words."; }) };
			int entryAsked=-1;
			ProcedureSaves.Add(5,listProcedures,new List<long> { 61 },new List<List<int>> { new List<int> { 0,1 } },null,apiQuestion => {
				entryAsked=apiQuestion.Entry;
				return "Yes";
			});
			Assert.AreEqual(1,entryAsked);
			JsonObject body=_kit.GetBody();
			AssertJson("[[0,1]]",body["MultiVisitGroups"]);
			AssertJson("[61]",body["TreatPlanNums"]);
			Assert.AreEqual("Yes",(string?)body["Entries"]![1]!["AutoCode"]);
			Assert.AreEqual("Words.",(string?)body["Entries"]![1]!["Note"]);
			Assert.IsFalse(body.ContainsKey("Source") || body.ContainsKey("Edited"));
			CollectionAssert.AreEqual(new List<long> { 901,902 },listProcedures.Select(x => x.ProcNum).ToList());
			CollectionAssert.AreEqual(new List<long> { 902 },_kit.ListProcNumsCompleted);
			Assert.AreEqual(1,_kit.CountMultiVisitsRefreshed);
			_kit.AssertRequests("POST /procedurelogs/Batch","POST /procedurelogs/Batch");
			ProcedureSaves.Add(5,new List<B.Procedure>(),null,null,null,null);
			_kit.AssertRequests();
		}

		///<summary>READS-TP: what nobody typed is left out, whichever window enters it, and comes with the answer; what was typed goes, a fee of 0 too.</summary>
		[TestMethod]
		public void WithTheColumnsTyped_NothingElseIsSent_AndTheRowsHaveWhatIsStored() {
			_kit.ServeCreate(call => {
				foreach(JsonNode? jsonNode in call.Body["Entries"]!.AsArray()) {
					jsonNode!["ProcFee"]??=88.5;//as the API works it out
				}
			});
			B.Procedure Make() => MakeProcedure(0,x => { x.ProvNum=3; x.ClinicNum=2; x.ProcFee=0; x.SiteNum=6; x.Note="Words."; });
			void AssertSent(string[] arrayAlso,B.Procedure procedure) {
				string[] arraySent=_kit.GetBody()["Entries"]!.AsArray().Single()!.AsObject().Select(x => x.Key).ToArray();
				CollectionAssert.IsSubsetOf(arraySent,ProcedureSaves.GetColumnsTyped(arrayAlso).Append("Note").ToArray());
				CollectionAssert.IsSubsetOf(new[] { "CodeNum","ProcStatus","Note" }.Concat(arrayAlso).ToArray(),arraySent);
				Assert.AreEqual(arrayAlso.Contains("ProcFee") ? 0 : 88.5,procedure.ProcFee);
				Assert.IsTrue(procedure.ProcNum>0);
			}
			List<B.Procedure> listProcedures=new List<B.Procedure> { Make() };
			ProcedureSaves.EnterClick(5,listProcedures,null,x => null,(x,procedure) => null,arrayColumnsTyped:ProcedureSaves.GetColumnsTyped());
			AssertSent(new string[0],listProcedures[0]);
			listProcedures=new List<B.Procedure> { Make() };
			OpenPmsDentalBusiness.Api.AppointmentsArea.AppointmentProcedures.Add(5,listProcedures,DateTime.Today,ProcedureSaves.GetColumnsTyped("ProvNum","ClinicNum"));
			AssertSent(new[] { "ProvNum","ClinicNum" },listProcedures[0]);
			listProcedures=new List<B.Procedure> { Make() };
			ProcedureSaves.Add(5,listProcedures,null,null,ProcedureSources.Dictation,null,arrayColumnsTyped:ProcedureSaves.GetColumnsTyped("ProvNum","ProcFee"));
			AssertSent(new[] { "ProvNum","ProcFee" },listProcedures[0]);
		}

		///<summary>READS-CLINICAL: what the Chart sends of a click: what was typed or chosen, and "existing, other practice" without a date.</summary>
		[TestMethod]
		public void ChartingAClick_SendsWhatWasTyped() {
			_kit.ServeCreate();
			DateTime date=new DateTime(2026,3,4);
			List<B.Procedure> listProcedures=new[] { B.ProcStat.TP,B.ProcStat.EO }.Select(x => {
				B.Procedure procedure=new B.Procedure { CodeNum=11,ToothNum="3",Surf="MO",DateTP=date };
				ChartEntry.SetFieldsTyped(procedure,5,x,priorityNum:71,diagnosisNum:81,prognosisNum:91);
				return procedure;
			}).ToList();
			ProcedureSaves.EnterClick(5,listProcedures,null,x => null,(x,procedure) => null,arrayColumnsTyped:ProcedureSaves.GetColumnsTyped("Dx","Prognosis"));
			JsonArray jsonArray=_kit.GetBody()["Entries"]!.AsArray();
			Assert.AreEqual("71 81 91 TP | 71 81 91 EO",string.Join(" | ",jsonArray.Select(x => x!["Priority"]+" "+x["Dx"]+" "+x["Prognosis"]+" "+x["ProcStatus"])));
			Assert.AreEqual("2026-03-04",(string?)jsonArray[0]!["ProcDate"]);
			Assert.IsNull(jsonArray[1]!["ProcDate"]);
			foreach(string column in new[] { "ProvNum","ClinicNum","ProcFee","PlaceService","MedicalCode" }) {
				Assert.IsFalse(jsonArray[0]!.AsObject().ContainsKey(column),column);
			}
		}

		///<summary>LINGUAL-V: the mark that an L is a Class V goes with the procedure, and the program writes its table no longer. Left out, it stays as it is.</summary>
		[TestMethod]
		public void ALingualClassV_GoesWithTheProcedure() {
			_kit.ServeCreate();
			List<B.Procedure> listProcedures=new List<B.Procedure> { MakeProcedure(0,x => x.Surf="L"),MakeProcedure(0,x => x.Surf="L") };
			ProcedureSaves.EnterClick(5,listProcedures,null,x => null,(x,procedure) => null,null,new List<B.Procedure> { listProcedures[1] });
			JsonArray jsonArrayEntries=_kit.GetBody()["Entries"]!.AsArray();
			Assert.IsFalse(jsonArrayEntries[0]!.AsObject().ContainsKey("IsLingualClassV"));
			Assert.IsTrue((bool)jsonArrayEntries[1]!["IsLingualClassV"]!);
			B.Procedure procedureNew=MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED,x => x.Surf="L");
			ProcedureSaves.Create(new ProcedureSave(procedureNew,procedureNew.Copy()) { IsLingualClassV=true },null);
			Assert.IsTrue((bool)_kit.GetBody()["Entries"]![0]!["IsLingualClassV"]!);
			B.Procedure procedure=MakeProcedure(41,x => x.Surf="MOL");
			_kit.Store(procedure);
			_kit.ServeSave();
			ProcedureSaves.Save(new ProcedureSave(procedure,procedure.Copy()) { IsLingualClassV=false },null);
			AssertJson("{'IsLingualClassV':false}",_kit.GetBody()["Procedure"]);
			ProcedureSaves.Save(new ProcedureSave(procedure,procedure.Copy()) { Note="Words" },null);
			Assert.IsFalse(_kit.GetBody().ContainsKey("Procedure"));
			Assert.ThrowsExactly<InvalidOperationException>(() => B.ProcLingualClassVs.Set(41,true));
		}

		[TestMethod]
		public void MultiVisitButton_GroupsByTooth_ThoseWithNone_OrAllOfABridge() {
			B.ProcedureCodes.FillCacheFromTable(B.Crud.ProcedureCodeCrud.ListToTable(new List<B.ProcedureCode> {
				new B.ProcedureCode { CodeNum=31,ProcCode="Z0001",TreatArea=B.TreatmentArea.Tooth },new B.ProcedureCode { CodeNum=32,ProcCode="Z0002",TreatArea=B.TreatmentArea.Mouth } },
				"ProcedureCode"));
			try {
				List<B.Procedure> listProcedures=new[] { (31,"3"),(31,"4"),(31,"3"),(32,"3"),(32,"") }
					.Select(x => MakeProcedure(0,y => { y.CodeNum=x.Item1; y.ToothNum=x.Item2; })).ToList();
				string Groups(bool hasAutoCodes,params string[] arrayTeeth) {
					return string.Join(" ",ChartEntry.GetMultiVisitGroups(listProcedures,hasAutoCodes,arrayTeeth.ToList()).Select(x => string.Join(",",x)));
				}
				Assert.AreEqual("0,2 3,4",Groups(false));//tooth 4 is alone
				Assert.AreEqual("3,4",Groups(false,"4"));
				Assert.AreEqual("0,1,2,3,4",Groups(true));
			}
			finally {
				B.ProcedureCodes.ClearCache();
			}
		}
		#endregion Chart entry

		#region Several at once
		[TestMethod]
		public void ChangeStatuses_AreOneRequest_AndTheCompletedAreTold() {
			(B.Procedure procedure1,B.Procedure _)=Open(41);
			(B.Procedure procedure2,B.Procedure _)=Open(42);
			_kit.ServeMany(ApiOperations.ChangeProcedureStatuses,(body,jsonObject) => jsonObject["ProcStatus"]=body["ProcStatus"]!.DeepClone(),"One warning.");
			(List<B.Procedure> listProcedures,List<string> listWarnings)=ProcedureSaves.ChangeStatuses(new List<B.Procedure> { procedure1,procedure2 },B.ProcStat.C,
				new DateTime(2026,12,20),4,null);
			AssertJson("{'ProcNums':[41,42],'ProcStatus':'C','ProcDate':'2026-12-20','ProvNum':4}",GetBodyBesideETags());
			CollectionAssert.AreEqual(new List<long> { 41,42 },_kit.ListProcNumsCompleted);
			Assert.IsTrue(listProcedures.All(x => x.ProcStatus==B.ProcStat.C));
			CollectionAssert.AreEqual(new List<string> { "One warning." },listWarnings);
			//Typed without a date: the API's own today.
			ProcedureSaves.ChangeStatuses(listProcedures,B.ProcStat.EO,DateTime.MinValue,0,null);
			AssertJson("{'ProcNums':[41,42],'ProcStatus':'EO'}",GetBodyBesideETags());
			Assert.AreEqual(2,_kit.ListProcNumsCompleted.Count);
		}

		[TestMethod]
		public void EditAll_Discount_Fees_Cpoe_AndLock_SendWhatTheirWindowsSay() {
			(B.Procedure procedure,B.Procedure _)=Open();
			List<B.Procedure> listProcedures=new List<B.Procedure> { procedure };
			_kit.ServeMany(ApiOperations.UpdateProcedures,(body,jsonObject) => jsonObject["ProvNum"]=body["ProvNum"]!.DeepClone());
			ProcedureSaves.EditAll(listProcedures,new DateTime(2026,12,20),4,0,new Dictionary<string,string> { ["appointment_date"]="Yes" },null);
			AssertJson("{'ProcNums':[41],'ProcDate':'2026-12-20','ProvNum':4,'ClinicNum':0,'Answers':{'appointment_date':'Yes'}}",GetBodyBesideETags());
			_kit.ServeMany(ApiOperations.DiscountProcedures,(body,jsonObject) => jsonObject["Discount"]=12);
			ProcedureSaves.Discount(listProcedures,12.5m,null);
			AssertJson("{'ProcNums':[41],'Percent':12.5}",GetBodyBesideETags());
			_kit.Api.Serve(ApiOperations.UpdateTreatPlanFees,call => new JsonObject { ["Items"]=new JsonArray(),["Warnings"]=new JsonArray() });
			ProcedureSaves.UpdateTreatPlanFees(5,61);
			AssertJson("{'PatNum':5,'TreatPlanNum':61}",_kit.GetBody());
			_kit.Api.Serve(ApiOperations.SetProceduresCpoe,call => new JsonObject { ["ProcNums"]=call.Body["ProcNums"]!.DeepClone() });
			B.Procedures.UpdateCpoeForProcs(new List<long> { 41,41,42 },true);
			AssertJson("{'ProcNums':[41,42]}",_kit.GetBody());
			_kit.Api.Serve(ApiOperations.LockProcedures,call => new JsonObject { ["Locked"]=3 });
			B.Procedures.Lock(new DateTime(2026,12,1),new DateTime(2026,12,7));
			AssertJson("{'DateFrom':'2026-12-01','DateTo':'2026-12-07'}",_kit.GetBody());
		}

		[TestMethod]
		public void MarkCpoeInBackground_AFailure_IsOnlyLogged() {
			ProcedureSaves.MarkCpoeInBackground(41).Wait();//no operation is served: 404
			_kit.AssertRequests("POST /procedurelogs/Cpoe");
		}

		[TestMethod]
		public void TreatPlanDelete_SkipsWithTheProgramsReasons_OrRefusesTheWhole() {
			_kit.Api.Serve(ApiOperations.DeleteProcedures,call => new JsonObject { ["Deleted"]=Nums(41),["AptNumsDeleted"]=new JsonArray(),
				["Skipped"]=new JsonArray(new JsonObject { ["ProcNum"]=42,["Reason"]="OrthoCase",["Detail"]="Linked." },
					new JsonObject { ["ProcNum"]=43,["Reason"]="Refused",["Detail"]="Not allowed to delete a procedure with referrals attached." }) });
			foreach(long procNum in new[] { 41L,42L,43L }) {
				_kit.Store(MakeProcedure(procNum));
			}
			B.TpDeleteResult result=B.TreatPlanProcDelete.Delete(5,new List<long> { 41,42,43 });
			AssertJson("{'ProcNums':[41,42,43],'Source':'TreatmentPlan'}",GetBodyBesideETags());
			CollectionAssert.AreEqual(new List<long> { 41 },result.ListProcNumsDeleted);
			Assert.AreEqual(1,result.DictSkipped[B.EnumTpDeleteSkip.OrthoCase]);
			Assert.AreEqual(1,result.DictSkipped[B.EnumTpDeleteSkip.Refused]);
			CollectionAssert.AreEqual(new List<string> { "Not allowed to delete a procedure with referrals attached." },result.ListRefusedMessages);
			B.Procedure procedureShown=MakeProcedure(43);
			B.ProcedureCodes.FillCacheFromTable(B.Crud.ProcedureCodeCrud.ListToTable(new List<B.ProcedureCode> { new B.ProcedureCode { CodeNum=procedureShown.CodeNum,ProcCode="Z0001" } },"ProcedureCode"));
			result=B.TreatPlanProcDelete.Delete(5,new List<long> { 41,42,43 },new List<B.Procedure> { procedureShown });
			CollectionAssert.AreEqual(new List<string> { "Z0001: Not allowed to delete a procedure with referrals attached." },
				result.ListRefusedMessages,"Which of them stayed.");
			_kit.Api.RefusalNext=Refused(409,"appointment_empty","At least one procedure must be attached to the appointment.");
			Assert.AreEqual("At least one procedure must be attached to the appointment.",B.TreatPlanProcDelete.Delete(5,new List<long> { 41 }).Refusal);
		}

		///<summary>READS-CHART: the Chart's own answer has the ETags, so its rows are deleted by one call; a row without one is read first.</summary>
		[TestMethod]
		public void ChartDelete_WithTheETagsOfItsRows_ReadsOnlyTheOthers_AndAllWhenOneIsNoLongerAsShown() {
			_kit.Api.Serve(ApiOperations.DeleteProcedures,call => new JsonObject { ["Deleted"]=call.Body["ProcNums"]!.DeepClone(),["AptNumsDeleted"]=new JsonArray(),["Skipped"]=new JsonArray() });
			foreach(long procNum in new[] { 41L,42L,43L }) {
				_kit.Store(MakeProcedure(procNum));
			}
			Dictionary<long,string> dictETags=new Dictionary<long,string> { [41]="\"shown41\"",[42]="\"shown42\"",[77]="\"another row\"" };
			List<B.Procedure> Rows(params long[] arrayProcNums) => arrayProcNums.Select(x => new B.Procedure { ProcNum=x }).ToList();
			CollectionAssert.AreEqual(new List<long> { 41,42 },ProcedureSaves.DeleteMany(Rows(41,42),"Chart",dictETags).Deleted);
			JsonObject jsonObject=_kit.GetBody();
			CollectionAssert.AreEqual(new[] { "41","42" },jsonObject["ETags"]!.AsObject().Select(x => x.Key).ToList());
			Assert.AreEqual("\"shown42\"",(string?)jsonObject["ETags"]!["42"]);
			_kit.AssertRequests("POST /procedurelogs/Remove");
			CollectionAssert.AreEqual(new List<long> { 41,43 },ProcedureSaves.DeleteMany(Rows(41,43),"Chart",dictETags).Deleted);
			_kit.AssertRequests("GET /procedurelogs/43","POST /procedurelogs/Remove");
			//Somebody changed one and deleted the other since the Chart was read: as without the ETags, the one that is left is deleted.
			_kit.Api.Documents.Remove(PathOf(42));
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(412,"changed","Procedures changed since you read them",x => x["ProcNums"]=Nums(41,42));
			CollectionAssert.AreEqual(new List<long> { 41 },ProcedureSaves.DeleteMany(Rows(41,42),"Chart",dictETags).Deleted);
			Assert.AreNotEqual("\"shown41\"",(string?)_kit.GetBody()["ETags"]!["41"]);
			_kit.AssertRequests("POST /procedurelogs/Remove","GET /procedurelogs/41","GET /procedurelogs/42","POST /procedurelogs/Remove");
			//Another refusal is said, and nothing is tried again.
			_kit.Api.RefusalNext=Refused(409,"appointment_empty","At least one procedure must be attached to the appointment.");
			Assert.AreEqual(409,Assert.ThrowsExactly<ApiException>(() => ProcedureSaves.DeleteMany(Rows(41),"Chart",dictETags)).Status);
			_kit.AssertRequests("POST /procedurelogs/Remove");
		}
		#endregion Several at once

		#region An appointment
		[TestMethod]
		public void CompleteAppointment_FollowsTheAppointmentTheUserSees() {
			B.Appointment appointment=AppointmentsApiKit.MakeAppointment(81,x => x.ClinicNum=3);
			_kit.Api.Documents["/appointments/81"]=ApiRowValues.ToJson(ApiRowTables.Get<B.Appointment>(),appointment);
			_kit.Api.Serve(ApiOperations.CompleteAppointment,call => {
				_kit.Api.Documents["/appointments/81"]["AptStatus"]="Complete";
				_kit.Api.Documents["/appointments/81"]["ProcDescript"]="Exam, BWX";
				return new JsonObject { ["Appointment"]=_kit.Api.Documents["/appointments/81"].DeepClone(),["Procedures"]=new JsonArray(),["ProcNumsCompleted"]=Nums(41,42),
					["GroupNoteProcNums"]=new JsonArray(),["Warnings"]=new JsonArray("Left alone.") };
			},call => "/appointments/81");
			CollectionAssert.AreEqual(new List<string> { "Left alone." },AppointmentCompletion.Complete(appointment,isChangingCompletedProviders:true));
			AssertJson("{'ChangeCompletedProviders':true}",_kit.GetBody());
			Assert.AreEqual(B.ApptStatus.Complete,appointment.AptStatus);
			Assert.AreEqual("Exam, BWX",appointment.ProcDescript,"as it is stored");
			CollectionAssert.AreEqual(new List<long> { 41,42 },_kit.ListProcNumsCompleted);
			_kit.AssertRequests("GET /appointments/81","POST /appointments/81/Complete");
			//As the schedule drew it, with its version: nothing is read before
			appointment.ETagShown=FakeSetupListsApi.ETagOf(_kit.Api.Documents["/appointments/81"]);
			AppointmentCompletion.Complete(appointment,false);
			_kit.AssertRequests("POST /appointments/81/Complete");
			//Another version, but nothing that the completion goes by
			appointment.ETagShown="\"before\"";
			AppointmentCompletion.Complete(appointment,false);
			_kit.AssertRequests("POST /appointments/81/Complete","GET /appointments/81","POST /appointments/81/Complete");
			//Another procedure on it than the screen shows: the API would complete, and charge, what the user has not seen.
			appointment.ETagShown="\"before\"";
			_kit.Api.Documents["/appointments/81"]["ProcDescript"]="Exam, Crown";
			string message=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => AppointmentCompletion.Complete(appointment,false)).Message;
			StringAssert.Contains(message,"This screen showed: Exam, BWX");
			StringAssert.Contains(message,"The appointment has now: Exam, Crown");
			_kit.AssertRequests("POST /appointments/81/Complete","GET /appointments/81");
			appointment.ProcDescript="Exam, Crown";//the screen drawn anew
			appointment.ETagShown="";
			AppointmentCompletion.Complete(appointment,false);
			_kit.AssertRequests("GET /appointments/81","POST /appointments/81/Complete");
			//Moved elsewhere since.
			_kit.Api.Documents["/appointments/81"]["AptDateTime"]="2026-12-23T09:00:00-08:00";
			Assert.AreEqual("This appointment was changed on another computer. Close it and open it again to see the change.",
				Assert.ThrowsExactly<ApiPreconditionFailedException>(() => AppointmentCompletion.Complete(appointment,false)).Message);
			_kit.AssertRequests("GET /appointments/81");
		}
		#endregion An appointment

		#region Nothing beside the API
		///<summary>Every writer that no routed path calls stops before it writes, and names itself.</summary>
		[TestMethod]
		public void DirectWriters_Routed_Stop_AndSendNothing() {
			B.Procedure procedure=MakeProcedure(41);
			Dictionary<string,Action> dictWriters=new Dictionary<string,Action> {
				["Procedures.Insert"]=() => B.Procedures.Insert(procedure),
				["Procedures.Update"]=() => B.Procedures.Update(procedure,procedure.Copy()),
				["Procedures.Delete"]=() => B.Procedures.Delete(41),
				["Procedures.FormProcEditUpdate"]=() => B.Procedures.FormProcEditUpdate(procedure,procedure,new B.ProcedureCode(),false),
				["Procedures.UpdateAptNums"]=() => B.Procedures.UpdateAptNums(new List<long> { 41 },81),
				["Procedures.SetTPActive"]=() => B.Procedures.SetTPActive(5,new List<long> { 41 }),
				["Procedures.UpdateDiscountPlanAmt"]=() => B.Procedures.UpdateDiscountPlanAmt(41,1),
				["Procedures.Sync"]=() => B.Procedures.Sync(new List<B.Procedure>(),new List<B.Procedure>()),
				["ProcNotes.Insert"]=() => B.ProcNotes.Insert(new B.ProcNote()),
				["ProcGroupItems.Insert"]=() => B.ProcGroupItems.Insert(new B.ProcGroupItem()),
				["ProcGroupItems.SyncForGroup"]=() => B.ProcGroupItems.SyncForGroup(41,new List<long>()),
				["ProcMultiVisits.Insert"]=() => B.ProcMultiVisits.Insert(new B.ProcMultiVisit()),
				["ProcMultiVisits.Delete"]=() => B.ProcMultiVisits.Delete(1),
				["OrthoCases.Insert"]=() => B.OrthoCases.Insert(new B.OrthoCase()),
				["OrthoCases.Update"]=() => B.OrthoCases.Update(new B.OrthoCase(),new B.OrthoCase()),
				["OrthoSchedules.Insert"]=() => B.OrthoSchedules.Insert(new B.OrthoSchedule()),
				["OrthoPlanLinks.Insert"]=() => B.OrthoPlanLinks.Insert(new B.OrthoPlanLink()),
				["OrthoProcLinks.Insert"]=() => B.OrthoProcLinks.Insert(new B.OrthoProcLink()),
				["ProcedureCodes.InsertMany"]=() => B.ProcedureCodes.InsertMany(new List<B.ProcedureCode> { new B.ProcedureCode() }),
				["CodeGroups.Insert"]=() => B.CodeGroups.Insert(new B.CodeGroup()),
				["Appointments.CompleteClick"]=() => B.Appointments.CompleteClick(new B.Appointment(),new List<B.Procedure>(),false),
			};
			foreach(KeyValuePair<string,Action> keyValuePair in dictWriters) {
				StringAssert.StartsWith(Assert.ThrowsExactly<InvalidOperationException>(keyValuePair.Value,keyValuePair.Key).Message,keyValuePair.Key+" ");
			}
			_kit.AssertRequests();
		}

		[TestMethod]
		public void AreaOff_TheDirectCodeRuns_AndTheApiIsNotCalled() {
			ApiRouting.FuncIsRoutedOverride=null;//as in the program: the area is not in AreasInThisBuild
			Assert.IsFalse(ProceduresArea.IsOn());
			Assert.IsFalse(ProceduresArea.IsRouted());
			B.Procedure procedure=MakeProcedure(41);
			Action[] arrayWriters=new Action[] {//each waits for a database that is not there
				() => B.Procedures.UpdateCpoeForProcs(new List<long> { 41 },true),
				() => B.Procedures.Lock(new DateTime(2026,12,1),new DateTime(2026,12,7)),
				() => B.ProcNoteEditing.Save(41,null,"Words.",7,isAuditMode:false),
				() => B.ProcMultiVisits.CreateGroup(new List<B.Procedure> { procedure,MakeProcedure(42) }),
				() => B.OrthoCases.Insert(new B.OrthoCase()),
				() => B.ProcedureCodes.Insert(new B.ProcedureCode { ProcCode="Z0001" }),
				() => B.ProcCodeNotes.Insert(new B.ProcCodeNote()),
				() => B.CodeGroups.Insert(new B.CodeGroup()),
			};
			for(int i=0;i<arrayWriters.Length;i++) {
				Exception? exception=null;
				try {
					arrayWriters[i]();
				}
				catch(Exception ex) {
					exception=ex;
				}
				Assert.IsNotNull(exception,i+": the direct code writes to a database, and this suite has none.");
				Assert.IsNotInstanceOfType<ApiException>(exception);
				Assert.IsNotInstanceOfType<InvalidOperationException>(exception,i+": the guard is for the area on.");
			}
			_kit.AssertRequests();
		}
		#endregion Nothing beside the API
	}
}
