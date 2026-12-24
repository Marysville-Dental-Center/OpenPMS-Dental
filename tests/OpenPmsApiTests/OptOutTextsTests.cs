// THREE-SETTINGS (docs/specs/settings-made-to-work.md, section 2): what staff are told about the text that confirms to a patient that their texts are off, and the two saves that
// bring the answer. Against the fake OpenPMS API, in memory; fictional patients and 555-01xx numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class OptOutTextsTests {
		private const string NOT_SENT="Texts are off for this patient. The text that confirms it was not sent";

		[TestMethod]
		public void EachReason_HasTheDesignsWords() {
			foreach((string state,string reason,string words) in new[] {
				("NotSent","QuietHours","it is outside the hours for texts"),("NotSent","SendingDisabled","texts are stopped for the practice"),
				("NotSent","NotOnTestAllowlist","only the test numbers can be texted now"),("NotSent","DailyLimit","the practice has sent the most texts it sends in a day"),
				("NotSent","NotTextable","the number cannot take texts"),("NotSent","TooLate","it is too late, more than five minutes after the change"),
				("NotSent","CheckUnavailable","Open PMS could not check whether a text may go"),("Failed","ProviderRejected","the text service refused it"),
				("Failed","ProviderUnavailable","the text service could not be reached") })
			{
				Assert.AreEqual(NOT_SENT+": "+words+".",OptOutTexts.GetMessage(state,reason),reason);
			}
			foreach(string state in new[] { "NotSent","Failed" }) {
				foreach(string? reason in new[] { "SomethingNew",null }) {
					Assert.AreEqual(NOT_SENT+".",OptOutTexts.GetMessage(state,reason),"A reason this version does not know: never nothing.");
				}
			}
			foreach((string state,string? reason) in new[] { ("Unknown",(string?)"NoAnswer"),("Unknown","SomethingNew"),("Unknown",null),("SomethingNew",null),("",null) }) {
				Assert.AreEqual("Texts are off for this patient. The text that confirms it was handed over, but the text service has not answered yet. "
					+"The patient's texts show whether it went. Do not send another.",OptOutTexts.GetMessage(state,reason),state);
			}
		}

		[TestMethod]
		public void WhenItWent_OrNoneWasDue_NothingIsSaid() {
			Assert.AreEqual("",OptOutTexts.GetMessage(null,null),"The answer has no OptOutText.");
			Assert.AreEqual("",OptOutTexts.GetMessage("Sent",null));
			foreach(string reason in new[] { "SettingOff","AlreadyStopped","NoChartSaidYes","NoNumber","NewNumber","ConfirmedToday","AnsweredMeanwhile","Deceased","ChartDeleted","SomethingNew" }) {
				Assert.AreEqual("",OptOutTexts.GetMessage("NotDue",reason),reason);
			}
		}

		[TestMethod]
		public void TheApiSaysWhetherItSendsTheText() {
			Assert.IsFalse(OptOutTexts.IsServed(null));
			SystemCapabilities systemCapabilities=FakeApiServer.MakeCapabilities();
			Assert.IsFalse(OptOutTexts.IsServed(systemCapabilities));
			systemCapabilities.Parts[0].Resources.Add(new SystemPartResourcesItem { Path="/comm/optouts",Since="1.0",Operations=new List<string> { "createCommOptOut" },
				Features=new List<string> { "OptOutText" } });
			Assert.IsTrue(OptOutTexts.IsServed(systemCapabilities));
		}

		#region Edit Patient
		private static JsonObject Text(string state,string? reason,long? textNum) {
			return new JsonObject { ["State"]=state,["Reason"]=reason,["TextNum"]=textNum };
		}

		///<summary>Edit Patient saved with Text OK turned to No, and the API's answer about the text; returns the request afterwards.</summary>
		private static PatientEditRequest SavePatient(PatientsKit patientsKit,JsonNode? optOutText) {
			Patient patient=PatientsKit.MakePatient();
			patient.TxtMsgOk=YN.Yes;
			PatientNote patientNote=new PatientNote { PatNum=10,FamFinancial="",ApptPhone="",Medical="",Service="",MedicalComp="",Treatment="",ICEName="",ICEPhone="" };
			EhrPatient ehrPatient=new EhrPatient { PatNum=10,MotherMaidenFname="",MotherMaidenLname="",MedicaidState="",SexualOrientation="",GenderIdentity="",SexualOrientationNote="",
				GenderIdentityNote="" };
			patientsKit.Lists.Documents["/patients/10/Edit"]=new JsonObject { ["Patient"]=PatientsKit.ToJson(patient),["EmployerName"]="",
				["Note"]=ApiRowValues.ToJson(ApiRowTables.Get<PatientNote>(),patientNote),["EhrPatient"]=ApiRowValues.ToJson(ApiRowTables.Get<EhrPatient>(),ehrPatient),
				["Races"]=new JsonArray(),["Guardians"]=new JsonArray(),["IsApptScheduleRestricted"]=false,["SpecialtyDefNum"]=null,
				["CommOptOuts"]=new JsonObject { ["Text"]=new JsonArray(),["Email"]=new JsonArray() } };
			int countSaves=0;
			patientsKit.Lists.Serve(ApiOperations.SavePatientEdit,call => {
				countSaves++;
				Assert.AreEqual("{\"Patient\":{\"TxtMsgOk\":\"No\"}}",call.Body.ToJsonString());
				JsonObject jsonObject=patientsKit.Lists.Documents["/patients/10/Edit"].DeepClone().AsObject();
				jsonObject["MembersChanged"]=new JsonArray();
				if(optOutText!=null) {
					jsonObject["OptOutText"]=optOutText.DeepClone();
				}
				return jsonObject;
			},call => "/patients/10/Edit");
			PatientEditRequest patientEditRequest=new PatientEditRequest { Patient=patient,PatientOld=patient.Copy(),PatientNote=patientNote,PatientNoteOld=patientNote.Copy(),
				EhrPatient=ehrPatient,EhrPatientOld=ehrPatient.Clone() };
			patientEditRequest.Patient.TxtMsgOk=YN.No;
			PatientEditRouted.Save(patientEditRequest,x => false);
			Assert.AreEqual(1,countSaves,"Saved, whatever became of the text.");
			return patientEditRequest;
		}

		[TestMethod]
		public void EditPatient_ASaveWhoseTextDidNotGo_IsSaved_AndSaysSo() {
			List<string> listShown=new List<string>();
			OptOutTextL.ActionShowOverride=listShown.Add;
			try {
				foreach((JsonNode? optOutText,string expected) in new (JsonNode?,string)[] {
					(Text("NotSent","QuietHours",null),NOT_SENT+": it is outside the hours for texts."),(Text("Sent",null,501),""),(null,""),(Text("NotDue","SettingOff",null),""),
					(new JsonObject { ["State"]="NotSent" },"Do not send another."),(JsonValue.Create("not an object"),"Do not send another.") })
				{
					using PatientsKit patientsKit=new PatientsKit();
					listShown.Clear();
					PatientEditRequest patientEditRequest=SavePatient(patientsKit,optOutText);
					OptOutTextL.Show(patientEditRequest.OptOutText?.State,patientEditRequest.OptOutText?.Reason);
					Assert.AreEqual(expected=="" ? 0 : 1,listShown.Count,optOutText?.ToJsonString());
					if(expected!="") {
						StringAssert.EndsWith(listShown[0],expected);
					}
				}
			}
			finally {
				OptOutTextL.ActionShowOverride=null;
			}
		}
		#endregion Edit Patient
	}
}
