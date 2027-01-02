// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, section 11): prescriptions, and what an electronic prescribing service answered, through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClinicalRxTests {
		private ClinicalKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new ClinicalKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			PrescriptionSaves.FuncIsAllergyAskedOverride=null;
			_kit.Dispose();
		}

		private static B.RxPat MakeRx() {
			return new B.RxPat { PatNum=5,RxDate=new DateTime(2026,3,4),Drug="Example 500 mg",Sig="1 daily",Disp="10",Refills="0",ProvNum=3,PharmacyNum=2 };
		}

		private void ServeCreate(string erxGuid) {
			_kit.Api.Serve(ApiRowTables.Get<B.RxPat>().Create!,call => {
				B.RxPat rxPat=MakeRx();
				rxPat.RxNum=51;
				rxPat.ErxGuid=erxGuid;
				return ClinicalKit.ToJson(rxPat);
			});
		}

		[TestMethod]
		public void New_FromATemplate_BringsItsMedication() {
			ServeCreate("Unsent44");
			B.RxPat rxPat=MakeRx();
			Assert.AreEqual(44,PrescriptionSaves.Insert(rxPat,rxDefNum:8));
			JsonObject body=_kit.GetBody();
			Assert.AreEqual(8,(long)body["RxDefNum"]!);
			Assert.AreEqual("2026-03-04",(string)body["RxDate"]!);
			Assert.IsFalse(body.ContainsKey("ErxGuid"));
			Assert.AreEqual(51,rxPat.RxNum);
			Assert.AreEqual("Unsent44",rxPat.ErxGuid);
			CollectionAssert.AreEqual(new[] { "POST /rxpats" },_kit.TakeRequests());
		}

		[TestMethod]
		public void New_Blank_HasNoMedication_AndALostAnswerAddsItOnce() {
			ServeCreate("");
			_kit.Api.CountAnswersToLose=1;
			B.RxPat rxPat=MakeRx();
			try {
				PrescriptionSaves.Insert(rxPat,rxDefNum:0);
			}
			catch(ApiException) {//the transport may have sent it again by itself
				Assert.AreEqual(0,rxPat.RxNum);
				PrescriptionSaves.Insert(rxPat,rxDefNum:0);
			}
			Assert.AreEqual(51,rxPat.RxNum);
			Assert.IsFalse(_kit.GetBody().ContainsKey("RxDefNum"));
			Assert.AreEqual(1,_kit.Server.GetRequests().Select(x => x.GetHeader("Idempotency-Key")).Distinct().Count());
		}

		[TestMethod]
		public void Update_SendsWhatChanged_AndDeleteIsOneRow() {
			B.RxPat rxPatOld=MakeRx();
			rxPatOld.RxNum=51;
			_kit.Store(rxPatOld);
			_kit.ServeRow<B.RxPat>(ApiRowTables.Get<B.RxPat>().Update!);
			_kit.Api.Serve(ApiRowTables.Get<B.RxPat>().Delete!,call => null,call => "/rxpats/51");
			B.RxPat rxPat=rxPatOld.Copy();
			Assert.IsFalse(B.RxPats.Update(rxPat,rxPatOld));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
			rxPat.SendStatus=B.RxSendStatus.Printed;
			Assert.IsTrue(B.RxPats.Update(rxPat,rxPatOld));
			ClinicalKit.AssertJson("{\"SendStatus\":\"Printed\"}",_kit.GetBody());
			_kit.TakeRequests();
			B.RxPats.Delete(51);
			CollectionAssert.AreEqual(new[] { "GET /rxpats/51","DELETE /rxpats/51" },_kit.TakeRequests());
		}

		[TestMethod]
		public void Refused_ByTheTermDate_InTheProgramsWords() {
			ServeCreate("");
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"provider_term","The provider selected has a Term Date prior to today. Please select another provider.");
			B.RxPat rxPat=MakeRx();
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => PrescriptionSaves.Insert(rxPat,0));
			Assert.AreEqual("The provider selected has a Term Date prior to today. Please select another provider.",ex.Message);
			Assert.AreEqual(0,rxPat.RxNum);
		}

		[TestMethod]
		public void Printed_AllInOneCall() {
			B.RxPat rxPat1=MakeRx();
			rxPat1.RxNum=51;
			B.RxPat rxPat2=MakeRx();
			rxPat2.RxNum=52;
			rxPat2.SendStatus=B.RxSendStatus.SentElect;
			_kit.Api.Serve(ApiOperations.PrintRxPats,call => {
				B.RxPat rxPatPrinted=rxPat1.Copy();
				rxPatPrinted.SendStatus=B.RxSendStatus.Printed;
				return new JsonObject { ["Items"]=new JsonArray(ClinicalKit.ToJson(rxPatPrinted),ClinicalKit.ToJson(rxPat2)),["Skipped"]=new JsonArray() };
			});
			PrescriptionSaves.SavePrinted(new List<B.RxPat> { rxPat1,rxPat2 });
			ClinicalKit.AssertJson("{\"RxNums\":[51,52]}",_kit.GetBody());
			Assert.AreEqual(B.RxSendStatus.Printed,rxPat1.SendStatus);
			Assert.AreEqual(B.RxSendStatus.SentElect,rxPat2.SendStatus);
		}

		#region RX-ALLERGIES
		private const string QUESTION="Codeine 30 mg: this patient is allergic to Codeine (Hives) and Opioids. Prescribe it anyway?";

		///<summary>As the API refuses a prescription until somebody has answered.</summary>
		private static FakeSetupListsApi.Refusal MakeQuestion(string text=QUESTION) {
			JsonObject MakeAllergy(long allergyNum,string name,string reaction) => new JsonObject { ["rxNum"]=null,["drug"]="Codeine 30 mg",["allergyNum"]=allergyNum,["name"]=name,["reaction"]=reaction,["rxAlertNums"]=new JsonArray() };
			return new FakeSetupListsApi.Refusal(409,"question","A question",x => x["question"]=new JsonObject { ["code"]="rx_allergy",["text"]=text,
				["choices"]=new JsonArray(new JsonObject { ["label"]="Yes",["value"]="Yes" },new JsonObject { ["label"]="No",["value"]="No" }),["wordsVersion"]=1,
				["allergies"]=new JsonArray(MakeAllergy(11,"Codeine","Hives"),MakeAllergy(12,"Opioids","")) });
		}

		private static RxAllergyAsk MakeAsk(List<string> listAsked,bool isYes,params long[] arraySeen) {
			return new RxAllergyAsk(arraySeen,new long[] { 801 },x => {
				listAsked.Add(x.Text);
				return isYes;
			});
		}

		private List<string> TakeBodies() {
			List<string> listBodies=_kit.Server.GetRequests().Where(x => x.Body!="").Select(x => {
				JsonObject jsonObject=JsonNode.Parse(x.Body)!.AsObject();
				Assert.AreEqual(jsonObject["Answers"]==null ? null : "[801]",jsonObject["RxAlertsSeen"]?.ToJsonString());
				return jsonObject["Answers"]?.ToJsonString()+" "+jsonObject["AllergiesSeen"]?.ToJsonString();
			}).ToList();
			_kit.Server.ClearRequests();
			return listBodies;
		}

		///<summary>Server 1.0.0 refuses a request with a member that it doesn't know.</summary>
		[TestMethod]
		public void Allergies_AServerThatDoesNotAsk_IsSentNothingOfThem() {
			Assert.IsFalse(PrescriptionSaves.IsAllergyAsked());
			ServeCreate("");
			B.RxPat rxPat=MakeRx();
			PrescriptionSaves.Insert(rxPat,0);
			CollectionAssert.AreEqual(new[] { " " },TakeBodies());
			_kit.Store(rxPat);
			_kit.ServeRow<B.RxPat>(ApiRowTables.Get<B.RxPat>().Update!);
			B.RxPat rxPatNew=rxPat.Copy();
			rxPatNew.Drug="Codeine 30 mg";
			Assert.IsTrue(PrescriptionSaves.Update(rxPatNew,rxPat,null));
			CollectionAssert.AreEqual(new[] { " " },TakeBodies());
		}

		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void Allergies_ANewPrescription_IsAskedAboutOnce_AndNoSavesNothing(bool isYes) {
			PrescriptionSaves.FuncIsAllergyAskedOverride=() => true;
			ServeCreate("");
			_kit.Api.RefusalNext=MakeQuestion();
			B.RxPat rxPat=MakeRx();
			List<string> listAsked=new List<string>();
			RxAllergyAsk rxAllergyAsk=MakeAsk(listAsked,isYes,13);
			if(isYes) {
				PrescriptionSaves.Insert(rxPat,0,rxAllergyAsk);
			}
			else {
				Assert.ThrowsExactly<OpenPmsDentalBusiness.Api.SetupLists.ApiConfirmDeclinedException>(() => PrescriptionSaves.Insert(rxPat,0,rxAllergyAsk));
			}
			Assert.AreEqual(isYes ? 51 : 0,rxPat.RxNum);
			CollectionAssert.AreEqual(new[] { QUESTION },listAsked);
			Assert.AreEqual(isYes ? 2 : 1,_kit.Server.GetRequests().Select(x => x.GetHeader("Idempotency-Key")).Distinct().Count());
			CollectionAssert.AreEqual(isYes ? new[] { "{} [13]","{\"rx_allergy\":\"Yes\"} [13]" } : new[] { "{} [13]" },TakeBodies());
		}

		///<summary>Save pressed again sends the same request with its key: the prescription is there once.</summary>
		[TestMethod]
		public void Allergies_TheAnswerToAYesIsLost_SaveAgain_AsksAndAddsNothingTwice() {
			PrescriptionSaves.FuncIsAllergyAskedOverride=() => true;
			ServeCreate("");
			_kit.Api.RefusalNext=MakeQuestion();
			B.RxPat rxPat=MakeRx();
			List<string> listAsked=new List<string>();
			PrescriptionSaves.Insert(rxPat,0,new RxAllergyAsk(new List<long>(),new List<long>(),x => {
				listAsked.Add(x.Text);
				_kit.Api.CountAnswersToLose=1;
				return true;
			}));
			Assert.AreEqual(51,rxPat.RxNum);
			Assert.AreEqual(1,listAsked.Count);
			Assert.AreEqual(1,_kit.Server.GetRequests().Where(x => x.Body.Contains("rx_allergy")).Select(x => x.GetHeader("Idempotency-Key")).Distinct().Count());
		}

		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void Allergies_AnotherDrug_IsAskedAbout_AndNoSavesNothing(bool isYes) {
			PrescriptionSaves.FuncIsAllergyAskedOverride=() => true;
			B.RxPat rxPatOld=MakeRx();
			rxPatOld.RxNum=51;
			_kit.Store(rxPatOld);
			_kit.Api.Serve(ApiRowTables.Get<B.RxPat>().Update!,call => ClinicalKit.ToJson(rxPatOld),call => "/rxpats/51");
			_kit.Api.RefusalNext=MakeQuestion();
			B.RxPat rxPat=rxPatOld.Copy();
			rxPat.Drug="Codeine 30 mg";
			List<string> listAsked=new List<string>();
			RxAllergyAsk rxAllergyAsk=MakeAsk(listAsked,isYes);
			if(isYes) {
				Assert.IsTrue(PrescriptionSaves.Update(rxPat,rxPatOld,rxAllergyAsk));
			}
			else {
				Assert.ThrowsExactly<OpenPmsDentalBusiness.Api.SetupLists.ApiConfirmDeclinedException>(() => PrescriptionSaves.Update(rxPat,rxPatOld,rxAllergyAsk));
			}
			CollectionAssert.AreEqual(new[] { QUESTION },listAsked);
			CollectionAssert.AreEqual(isYes ? new[] { "{} []","{\"rx_allergy\":\"Yes\"} []" } : new[] { "{} []" },TakeBodies());
		}

		///<summary>A rule of the practice's list counts at the API however the drug was typed, and whatever its code is, the question is shown.</summary>
		[TestMethod]
		public void Allergies_WhateverTheServerAsks_IsShownInItsWords() {
			PrescriptionSaves.FuncIsAllergyAskedOverride=() => true;
			ServeCreate("");
			const string TEXT="Example 500 mg: your list has an alert for this patient. Prescribe it anyway?";
			_kit.Api.RefusalNext=MakeQuestion(TEXT);
			_kit.Api.RefusalNext.Problem["question"]!["code"]="rx_alert";
			List<string> listAsked=new List<string>();
			PrescriptionSaves.Insert(MakeRx(),0,MakeAsk(listAsked,isYes:true));
			CollectionAssert.AreEqual(new[] { TEXT },listAsked);
			CollectionAssert.AreEqual(new[] { "{} []","{\"rx_alert\":\"Yes\"} []" },TakeBodies());
		}

		///<summary>A detail of the question that is missing or is not what the specification says takes that detail away, and never the question: staff saw "A question" as an error in place of the allergy.</summary>
		[TestMethod]
		[DataRow("missing")]
		[DataRow("another kind")]
		public void Allergies_AQuestionWithADetailThatIsWrong_IsAskedAllTheSame(string way) {
			PrescriptionSaves.FuncIsAllergyAskedOverride=() => true;
			ServeCreate("");
			_kit.Api.RefusalNext=MakeQuestion();
			if(way=="missing") {
				_kit.Api.RefusalNext.Problem["question"]!["allergies"]![1]!.AsObject().Remove("rxAlertNums");
			}
			else {
				_kit.Api.RefusalNext.Problem["question"]!["wordsVersion"]="four";
			}
			B.RxPat rxPat=MakeRx();
			List<string> listAsked=new List<string>();
			PrescriptionSaves.Insert(rxPat,0,MakeAsk(listAsked,isYes:true));
			CollectionAssert.AreEqual(new[] { QUESTION },listAsked);
			Assert.AreEqual(51,rxPat.RxNum);
		}

		///<summary>Before the printer the API is asked, and after it only told.</summary>
		[TestMethod]
		public void Allergies_BeforeThePrinter_OneQuestionForAll_ThatIsNotCut() {
			PrescriptionSaves.FuncIsAllergyAskedOverride=() => true;
			_kit.Api.Serve(ApiOperations.PrintRxPats,call => new JsonObject { ["Items"]=new JsonArray(),["Skipped"]=new JsonArray() });
			string text=string.Concat(Enumerable.Repeat(QUESTION+" ",30)).Trim();
			_kit.Api.RefusalNext=MakeQuestion(text);
			B.RxPat rxPat1=MakeRx();
			rxPat1.RxNum=51;
			B.RxPat rxPat2=MakeRx();
			rxPat2.RxNum=52;
			List<string> listAsked=new List<string>();
			RxAllergyAsk rxAllergyAsk=MakeAsk(listAsked,true,13);
			PrescriptionSaves.AskBeforePrint(new List<B.RxPat> { rxPat1,rxPat2 },rxAllergyAsk);
			CollectionAssert.AreEqual(new[] { text },listAsked);
			ClinicalKit.AssertJson("{\"RxNums\":[51,52],\"CheckOnly\":true,\"Answers\":{\"rx_allergy\":\"Yes\"},\"AllergiesSeen\":[13]}",_kit.GetBody());
			_kit.TakeRequests();
			PrescriptionSaves.SavePrinted(new List<B.RxPat> { rxPat1,rxPat2 },rxAllergyAsk);
			ClinicalKit.AssertJson("{\"RxNums\":[51,52],\"AllergiesSeen\":[13]}",_kit.GetBody());
			_kit.Api.RefusalNext=MakeQuestion();
			Assert.ThrowsExactly<OpenPmsDentalBusiness.Api.SetupLists.ApiConfirmDeclinedException>(() => PrescriptionSaves.AskBeforePrint(new List<B.RxPat> { rxPat1 },MakeAsk(listAsked,false)));
		}
		#endregion RX-ALLERGIES

		[TestMethod]
		public void MonitoringReport_ErxOpened_AndTheServicesNumbers() {
			_kit.Api.Serve(ApiOperations.RecordPdmpAccess,call => ClinicalKit.ToJson(new B.RxPat { RxNum=60 }));
			B.RxPats.CreatePdmpAccessLog(new B.Patient { PatNum=5 },new B.Userod(),new B.Program { ProgName=B.ProgramName.PDMP.ToString() });
			ClinicalKit.AssertJson("{\"PatNum\":5,\"RxType\":\"LogicoyAccess\"}",_kit.GetBody());
			_kit.Api.Serve(ApiOperations.RecordErxOpened,call => null);
			PrescriptionSaves.RecordErxOpened(5,3,B.ErxOption.NewCrop,"request");
			ClinicalKit.AssertJson("{\"PatNum\":5,\"ProvNum\":3,\"Service\":\"NewCrop\",\"MsgText\":\"request\"}",_kit.GetBody());
			_kit.Api.Serve(ApiOperations.SetErxGuids,call => null);
			B.MedicationPat medicationPat=new B.MedicationPat { MedicationPatNum=7,PatNum=5,ErxGuid="Unsent7" };
			PrescriptionSaves.SetErxGuid(medicationPat,901);
			ClinicalKit.AssertJson("{\"PatNum\":5,\"Medications\":[{\"MedicationPatNum\":7,\"ExternalId\":901}]}",_kit.GetBody());
			Assert.AreEqual("OD_SelfReported901",medicationPat.ErxGuid);
			_kit.Api.Serve(ApiOperations.SetOidExternal,call => null);
			PrescriptionSaves.SetDoseSpotPatId(5,"8844");
			ClinicalKit.AssertJson("{\"PatNum\":5,\"IDExternal\":\"8844\"}",_kit.GetBody());
		}

		#region DoseSpot
		private static B.DoseSpotMedicationWrapper MakePrescription(int id,B.DoseSpotREST.PrescriptionStatus prescriptionStatus,int prescriberId=70,
			B.DoseSpotREST.MedicationStatus medicationStatus=B.DoseSpotREST.MedicationStatus.Active)
		{
			return new B.DoseSpotMedicationWrapper(new B.DoseSpotPrescription { PrescriptionId=id,Status=prescriptionStatus,MedicationStatus=medicationStatus,PrescriberId=prescriberId,
				DisplayName="Example "+id,Directions="1 daily",Quantity="0",WrittenDate=new DateTime(2026,3,4,9,30,0),PharmacyId=6,RxCUI="723",Schedule="2" },null);
		}

		[TestMethod]
		public void DoseSpotsAnswer_IsTurnedIntoOneRequest_AndNewOnesStartTheAutomation() {
			List<B.DoseSpotMedicationWrapper> listDoseSpotMedicationWrappers=new List<B.DoseSpotMedicationWrapper> {
				MakePrescription(1,B.DoseSpotREST.PrescriptionStatus.eRxSent),
				MakePrescription(2,B.DoseSpotREST.PrescriptionStatus.Deleted),
				MakePrescription(3,B.DoseSpotREST.PrescriptionStatus.Error),
				MakePrescription(4,B.DoseSpotREST.PrescriptionStatus.Entered,prescriberId:99),
				MakePrescription(5,B.DoseSpotREST.PrescriptionStatus.Printed,medicationStatus:B.DoseSpotREST.MedicationStatus.Inactive),
				MakePrescription(6,B.DoseSpotREST.PrescriptionStatus.Deleted,prescriberId:99),
				new B.DoseSpotMedicationWrapper(null,new B.DoseSpotSelfReported { SelfReportedMedicationId=8,DisplayName="Vitamin",MedicationStatus=B.DoseSpotREST.MedicationStatus.Active }),
			};
			_kit.Api.Serve(ApiOperations.SyncErxPrescriptions,call => new JsonObject { ["Changed"]=true,["DeletedRxNums"]=new JsonArray(),["StoppedMedicationPatNums"]=new JsonArray(),
				["New"]=new JsonArray(new JsonObject { ["ExternalId"]="1",["RxNum"]=301,["MedicationPatNum"]=401 },
					new JsonObject { ["ExternalId"]="8",["RxNum"]=null,["MedicationPatNum"]=402 }) });
			List<B.RxPat> listRxPatsNew=new List<B.RxPat>();
			int countPharmacies=0;
			bool isChanged=B.DoseSpot.SyncRouted(new B.Patient { PatNum=5,PriProv=3 },listDoseSpotMedicationWrappers,x => {
				countPharmacies++;
				return "Example Pharmacy";
			},(prescriberId,patient) => prescriberId=="99" ? ((long,bool)?)null : (4L,true),x => listRxPatsNew.AddRange(x));
			Assert.IsTrue(isChanged);
			Assert.AreEqual(1,countPharmacies,"Each pharmacy is asked for once.");
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("DoseSpot",(string)body["Service"]!);
			JsonArray jsonArray=body["Prescriptions"]!.AsArray();
			CollectionAssert.AreEqual(new[] { "1 Save","2 Delete","3 Ignore","4 Ignore","5 Save","6 Delete","8 Save" },jsonArray.Select(x => x!["ExternalId"]+" "+x["Do"]).ToList());
			Assert.AreEqual("SentElect",(string)jsonArray[0]!["SendStatus"]!);
			Assert.AreEqual(4,(long)jsonArray[0]!["ProvNum"]!);
			Assert.IsTrue((bool)jsonArray[0]!["IsProvOrder"]!);
			Assert.AreEqual("2026-03-04",(string)jsonArray[0]!["RxDate"]!);
			Assert.AreEqual("Example Pharmacy",(string)jsonArray[0]!["ErxPharmacyInfo"]!);
			Assert.IsFalse(jsonArray[0]!.AsObject().ContainsKey("Refills"),"What the service left out keeps its stored value.");
			Assert.IsFalse((bool)jsonArray[4]!["IsNew"]!);
			Assert.IsFalse((bool)jsonArray[4]!["IsActive"]!);
			Assert.IsTrue((bool)jsonArray[6]!["IsSelfReported"]!);
			CollectionAssert.AreEqual(new[] { "301 Example 1","0 Vitamin" },listRxPatsNew.Select(x => x.RxNum+" "+x.Drug).ToList());
		}

		///<summary>With the lists read through the API this computer has the signed-in user's own numbers alone. Another user's prescriptions were left out without a word; the server asks DoseSpot then.</summary>
		[TestMethod]
		public void AnotherUsersPrescriber_IsNeverTakenForUnknown() {
			System.Reflection.MethodInfo methodInfo=typeof(B.DoseSpot).GetMethod("GetPrescriber",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!;
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData || x==ApiArea.Clinical;
			try {
				Assert.IsTrue(ErxServer.IsAlwaysByServer());
				Exception? exception=Assert.ThrowsExactly<System.Reflection.TargetInvocationException>(() => methodInfo.Invoke(null,new object[] { "70",new B.Patient { PatNum=5 } })).InnerException;
				StringAssert.Contains(exception!.Message,"were not taken over");
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		///<summary>The API ends the medication of what is not active: one whose cancellation is only asked for, or was denied, goes on.</summary>
		[TestMethod]
		public void OnlyWhatEndedAtDoseSpot_IsNotActive() {
			B.DoseSpotREST.MedicationStatus[] arrayStatuses=Enum.GetValues<B.DoseSpotREST.MedicationStatus>();
			_kit.Api.Serve(ApiOperations.SyncErxPrescriptions,call => new JsonObject { ["Changed"]=true,["DeletedRxNums"]=new JsonArray(),["StoppedMedicationPatNums"]=new JsonArray(),["New"]=new JsonArray() });
			B.DoseSpot.SyncRouted(new B.Patient { PatNum=5,PriProv=3 },arrayStatuses.Select((x,i) => MakePrescription(i+1,B.DoseSpotREST.PrescriptionStatus.eRxSent,medicationStatus:x)).ToList(),
				x => "Example Pharmacy",(prescriberId,patient) => (4L,true),x => { });
			JsonArray jsonArray=_kit.GetBody()["Prescriptions"]!.AsArray();
			CollectionAssert.AreEqual(new[] { B.DoseSpotREST.MedicationStatus.Unknown,B.DoseSpotREST.MedicationStatus.Active,B.DoseSpotREST.MedicationStatus.CancelRequested,
				B.DoseSpotREST.MedicationStatus.CancelPending,B.DoseSpotREST.MedicationStatus.CancelDenied },arrayStatuses.Where((x,i) => (bool)jsonArray[i]!["IsActive"]!).ToList());
		}

		///<summary>One bad entry refused the whole list, so nothing newer came in for the patient until the service's list changed.</summary>
		[TestMethod]
		public void AnEntryWithoutANumber_OrTwice_IsLeftOut_AndTheRestComesIn() {
			_kit.Api.Serve(ApiOperations.SyncErxPrescriptions,call => new JsonObject { ["Changed"]=true,["DeletedRxNums"]=new JsonArray(),["StoppedMedicationPatNums"]=new JsonArray(),["New"]=new JsonArray() });
			ErxPrescription Make(string externalId,string drug,bool isSelfReported=false) {
				ErxPrescription erxPrescription=PrescriptionSaves.MakeErxPrescription(externalId,new B.RxPat { Drug=drug },0,drug,"",isProvOrder:true);
				erxPrescription.IsSelfReported=isSelfReported;
				return erxPrescription;
			}
			PrescriptionSaves.Sync(5,B.ErxOption.DoseSpot,new List<ErxPrescription> { Make("7","First"),Make("","None"),Make("0","Zero"),Make("7","Later"),Make("7","The patient's",true),Make("abc","Letters"),Make("8","Other") });
			CollectionAssert.AreEqual(new[] { "7 Later","7 The patient's","8 Other" },_kit.GetBody()["Prescriptions"]!.AsArray().Select(x => x!["ExternalId"]+" "+x["Drug"]).ToList());
			const string GUID="ba4d4a84-af0a-4cbf-9437-36feda97d1b6";
			PrescriptionSaves.Sync(5,B.ErxOption.NewCrop,new List<ErxPrescription> { Make(GUID,"First"),Make("7","No GUID"),Make(Guid.Empty.ToString("D"),"Empty") });
			CollectionAssert.AreEqual(new[] { GUID+" First" },_kit.GetBody()["Prescriptions"]!.AsArray().Select(x => x!["ExternalId"]+" "+x["Drug"]).ToList());
		}
		#endregion DoseSpot
	}
}
