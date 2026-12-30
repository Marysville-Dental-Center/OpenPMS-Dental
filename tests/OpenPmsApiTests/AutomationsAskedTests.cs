// PLAIN-READS (docs/port-notes/PLAIN-READS.md, "What the automations ask"): the one question that says which automations are to happen, when it is asked and what is sent, and the status
// that an automation gives a patient. The rules of the conditions are tested by AutomationCases.json (tests/ODOPTSTests). No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;
using Crud=OpenPmsDentalBusiness.Crud;
using Automation=OpenPmsDentalBusiness.Automation;
using AutomationCondition=OpenPmsDentalBusiness.AutomationCondition;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using RxPat=OpenPmsDentalBusiness.RxPat;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AutomationsAskedTests {
		private PatientsKit _kit=null!;
		private readonly List<Automation> _listAutomations=new List<Automation>();
		private readonly List<AutomationCondition> _listAutomationConditions=new List<AutomationCondition>();
		private readonly List<string> _listShown=new List<string>();
		///<summary>What the stand-in of the operation answers.</summary>
		private readonly List<long> _listAutomationNumsMet=new List<long>();

		[TestInitialize]
		public void TestInitialize() {
			_kit=new PatientsKit();
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Patients || x==ApiArea.Appointments;
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Clinical || x==ApiArea.Patients || x==ApiArea.ReferenceData;
			AutomationsAsked.IsOnInTest=true;
			_kit.Lists.Serve(AutomationsAsked.Operation,call => new JsonObject { ["Items"]=new JsonArray(_listAutomationNumsMet.Select(x => (JsonNode)new JsonObject { ["AutomationNum"]=x,["ReferralNum"]=x*10 }).ToArray()) });
		}

		[TestCleanup]
		public void TestCleanup() {
			AutomationsAsked.IsOnInTest=false;
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiLists.ListsOverride=null;
			_listAutomations.Clear();
			_listAutomationConditions.Clear();
			FillCaches();
			_kit.Dispose();
		}

		///<summary>The conditions are a list in memory that comes from the API (AutomationConditions.GetListByAutomationNum), here from a stand-in that has no other list.</summary>
		private void FillCaches() {
			Automations.FillCacheFromTable(Crud.AutomationCrud.ListToTable(_listAutomations,"Automation"));
			AutomationConditions.FillCacheFromTable(Crud.AutomationConditionCrud.ListToTable(_listAutomationConditions,"AutomationCondition"));
			if(ApiRouting.FuncIsReadRoutedOverride==null) {
				return;
			}
			ListsStandIn listsStandIn=new ListsStandIn();
			listsStandIn.Add(nameof(AutomationConditions),false,"automationcondition.*");
			listsStandIn.Set(nameof(AutomationConditions),_listAutomationConditions.ToArray());
			ApiLists.ListsOverride=new ListsInMemory(listsStandIn,() => null);
			ApiLists.ListsOverride.Use(nameof(AutomationConditions),isAnew:true);
		}

		private Automation Add(EnumAutomationTrigger automationTrigger,AutoCondField? autoCondField=null,string procCodes="",AutomationAction automationAction=AutomationAction.PopUp,
			PatientStatus patientStatus=PatientStatus.Patient)
		{
			long automationNum=_listAutomations.Count+1;
			Automation automation=new Automation { AutomationNum=automationNum,Description="A"+automationNum,Autotrigger=automationTrigger,ProcCodes=procCodes,AutoAction=automationAction,MessageContent="A"+automationNum,
				PatStatus=patientStatus };
			_listAutomations.Add(automation);
			if(autoCondField!=null) {
				_listAutomationConditions.Add(new AutomationCondition { AutomationConditionNum=automationNum,AutomationNum=automationNum,CompareField=autoCondField.Value,CompareString="x" });
			}
			FillCaches();
			return automation;
		}

		private string Trigger(EnumAutomationTrigger automationTrigger,List<string>? listProcCodes=null,object? triggerObj=null,bool isYes=false) {
			_listShown.Clear();
			_kit.TakeRequests();
			Automations.Trigger<object?>(automationTrigger,listProcCodes,10,new Dictionary<long,Dictionary<long,DateTime>>(),x => _listShown.Add(x),(message,title) => {
				_listShown.Add("? "+message.Replace("\r\n","|"));
				return isYes;
			},null,null,null,0,triggerObj);
			return string.Join(",",_listShown);
		}

		private string TakeRequests() {
			return string.Join(" ",_kit.TakeRequests().Select(x => Uri.UnescapeDataString(x.Replace("GET /automations/ToRun?PatNum=10&",""))));
		}

		#region When it is asked
		[TestMethod]
		public void WithoutConditions_NothingIsAsked() {
			Add(EnumAutomationTrigger.PatientOpen);
			Add(EnumAutomationTrigger.ApptBreak,AutoCondField.Gender);
			Assert.AreEqual("A1",Trigger(EnumAutomationTrigger.PatientOpen));
			Assert.AreEqual("",TakeRequests());
			Assert.AreEqual("",Trigger(EnumAutomationTrigger.ApptCreate));
			Assert.AreEqual("",TakeRequests());
		}

		[TestMethod]
		public void OneQuestionForAll_AndTheirOrderStays() {
			Add(EnumAutomationTrigger.PatientOpen,AutoCondField.Gender);
			Add(EnumAutomationTrigger.PatientOpen);
			Add(EnumAutomationTrigger.PatientOpen,AutoCondField.Problem);
			Add(EnumAutomationTrigger.PatientOpen,AutoCondField.Allergy);
			_listAutomationNumsMet.AddRange(new long[] { 1,4 });
			Assert.AreEqual("A1,A2,A4",Trigger(EnumAutomationTrigger.PatientOpen));
			Assert.AreEqual("Trigger=PatientOpen",TakeRequests());
		}

		///<summary>An automation for other codes has nothing to look at.</summary>
		[TestMethod]
		public void TheCodes_AreSent_WhenOneOfThemHasAnAutomation() {
			Add(EnumAutomationTrigger.ProcedureComplete,AutoCondField.PatientProcedureClinicMismatch,"D1110,D1206");
			_listAutomationNumsMet.Add(1);
			Assert.AreEqual("",Trigger(EnumAutomationTrigger.ProcedureComplete,new List<string> { "D2740" }));
			Assert.AreEqual("",TakeRequests());
			Assert.AreEqual("A1",Trigger(EnumAutomationTrigger.ProcedureComplete,new List<string> { "D0120","D1110","D1110" }));
			Assert.AreEqual("Trigger=ProcedureComplete&ProcCodes=D0120,D1110",TakeRequests());
		}

		///<summary>A medication that the patient reported has no number; that it is controlled is said instead.</summary>
		[TestMethod]
		public void PrescriptionsAndClaims_AreSentByTheirNumbers() {
			Add(EnumAutomationTrigger.RxCreate,AutoCondField.IsControlled);
			Add(EnumAutomationTrigger.ClaimCreate,AutoCondField.ClaimContainsProcCode);
			Trigger(EnumAutomationTrigger.RxCreate,new List<string>(),new List<RxPat> { new RxPat { RxNum=31 },new RxPat { RxNum=32,IsControlled=true },new RxPat() });
			Assert.AreEqual("Trigger=RxCreate&RxNums=31,32",TakeRequests());
			Trigger(EnumAutomationTrigger.RxCreate,new List<string>(),new List<RxPat> { new RxPat { IsControlled=true } });
			Assert.AreEqual("Trigger=RxCreate&HasControlledWithoutRx=true",TakeRequests());
			Trigger(EnumAutomationTrigger.ClaimCreate,null,new List<ClaimProc> { new ClaimProc { ClaimNum=41 },new ClaimProc { ClaimNum=41 } });
			Assert.AreEqual("Trigger=ClaimCreate&ClaimNum=41",TakeRequests());
		}

		///<summary>What staff saved in it counts for the ones after it, as when each automation looked for itself.</summary>
		[TestMethod]
		public void AfterASheet_ItIsAskedAgain_ForOneThatNeedsASheet() {
			Automation automation=Add(EnumAutomationTrigger.PatientOpen,AutoCondField.Gender);
			Automation automationSheet=Add(EnumAutomationTrigger.PatientOpen,AutoCondField.NeedsSheet);
			_listAutomationNumsMet.AddRange(new long[] { 1,2 });
			AutomationsAsked automationsAsked=new AutomationsAsked(10,EnumAutomationTrigger.PatientOpen,null,null);
			Assert.IsTrue(automationsAsked.IsMet(automation,AutomationConditions.GetListByAutomationNum(1)));
			Assert.AreEqual(10L,automationsAsked.GetReferralNum(1));
			automationsAsked.NoteSheetShown();
			_listAutomationNumsMet.Remove(2);
			Assert.IsTrue(automationsAsked.IsMet(automation,AutomationConditions.GetListByAutomationNum(1)));
			Assert.AreEqual(1,_kit.TakeRequests().Count);
			Assert.IsFalse(automationsAsked.IsMet(automationSheet,AutomationConditions.GetListByAutomationNum(2)));
			Assert.IsFalse(automationsAsked.IsMet(automationSheet,AutomationConditions.GetListByAutomationNum(2)));
			Assert.AreEqual(1,_kit.TakeRequests().Count);
		}

		///<summary>The caller goes on without them and shows why (AutomationL).</summary>
		[TestMethod]
		public void WithoutAnAnswer_ItThrows() {
			Add(EnumAutomationTrigger.PatientOpen,AutoCondField.Gender);
			_kit.Lists.RefusalNextRead=new FakeSetupListsApi.Refusal(404,"not_found","No such patient.");
			Assert.ThrowsExactly<ApiException>(() => Trigger(EnumAutomationTrigger.PatientOpen));
		}
		#endregion When it is asked

		#region The status
		///<summary>The same members with the same values, in any order.</summary>
		private static void AssertBody(string expected,JsonObject jsonObject) {
			Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse(expected),jsonObject),"expected "+expected+", sent "+jsonObject.ToJsonString());
		}

		private static FakeSetupListsApi.Refusal MakeFutureAppointments() {
			return new FakeSetupListsApi.Refusal(409,"future_appointments","This patient has scheduled appointments in the future",x => {
				x["AptNums"]=new JsonArray(61,62);
				x["Appointments"]=new JsonArray(new JsonObject { ["AptNum"]=61,["AptDateTime"]="2031-03-04T09:00:00-08:00" },new JsonObject { ["AptNum"]=62,["AptDateTime"]="2031-04-04T09:00:00-07:00" });
			});
		}

		///<summary>Nothing is read before the save, which refuses a merged patient itself.</summary>
		[TestMethod]
		public void Status_IsSentWithoutReading_AndItsRefusalIsShown() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.SetPatientStatus,PatientsKit.ToJson(PatientsKit.MakePatient()));
			Add(EnumAutomationTrigger.PatientOpen,automationAction:AutomationAction.ChangePatStatus,patientStatus:PatientStatus.Inactive);
			Assert.AreEqual("",Trigger(EnumAutomationTrigger.PatientOpen));
			AssertBody("{\"PatStatus\":\"Inactive\",\"Reason\":\"Automation\"}",listBodies.Single());
			_kit.AssertRequests("POST /patients/10/SetStatus");
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"patient_merged","The patient was merged");
			StringAssert.Contains(Trigger(EnumAutomationTrigger.PatientOpen),"The patient was merged");
			Assert.AreEqual(1,listBodies.Count);
		}

		[TestMethod]
		public void Deceased_AsksAboutTheAppointmentsThatTheRefusalNames() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.SetPatientStatus,PatientsKit.ToJson(PatientsKit.MakePatient()));
			Add(EnumAutomationTrigger.PatientOpen,automationAction:AutomationAction.ChangePatStatus,patientStatus:PatientStatus.Deceased);
			_kit.Lists.RefusalNext=MakeFutureAppointments();
			string shown=Trigger(EnumAutomationTrigger.PatientOpen);
			StringAssert.StartsWith(shown,"? This patient has scheduled appointments in the future:|");
			Assert.AreEqual(4,shown.Split('|').Length,shown);
			Assert.AreEqual(0,listBodies.Count,"No: the status stays");
			_kit.AssertRequests("POST /patients/10/SetStatus");
		}

		///<summary>Yes deletes the appointments that were named, those of them that still are in the future.</summary>
		[TestMethod]
		public void Deceased_Yes_DeletesTheAppointmentsNamed() {
			FakeRowsApi fakeRowsApi=new FakeRowsApi(ApiRowTables.All.ToArray());
			_kit.Server.Rows=fakeRowsApi;
			long Insert(string aptDateTime) {
				return fakeRowsApi.Add(ApiRowTables.Get<OpenPmsDentalBusiness.Appointment>(),new JsonObject { ["PatNum"]=10,["AptStatus"]="Scheduled",["AptDateTime"]=aptDateTime });
			}
			long aptNumNamed=Insert("2031-03-04T09:00:00-08:00");
			Insert("2031-05-04T09:00:00-07:00");//made since the question
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.SetPatientStatus,PatientsKit.ToJson(PatientsKit.MakePatient()));
			List<JsonObject> listBodiesDelete=_kit.Serve(ApiOperations.DeleteAppointments,new JsonObject { ["AptNums"]=new JsonArray(aptNumNamed),["ProcNumsCompleted"]=new JsonArray() });
			Add(EnumAutomationTrigger.PatientOpen,automationAction:AutomationAction.ChangePatStatus,patientStatus:PatientStatus.Deceased);
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"future_appointments","This patient has scheduled appointments in the future",x => {
				x["AptNums"]=new JsonArray(aptNumNamed);
				x["Appointments"]=new JsonArray(new JsonObject { ["AptNum"]=aptNumNamed,["AptDateTime"]="2031-03-04T09:00:00-08:00" });
			});
			Trigger(EnumAutomationTrigger.PatientOpen,isYes:true);
			Assert.AreEqual(1,_listShown.Count);
			AssertBody("{\"PatStatus\":\"Deceased\",\"Reason\":\"Automation\",\"DeleteFutureAppointments\":true}",listBodies.Single());
			Assert.AreEqual(aptNumNamed,listBodiesDelete.Single()["AptNums"]!.AsArray().Single()!.GetValue<long>());
		}
		#endregion The status
	}
}
