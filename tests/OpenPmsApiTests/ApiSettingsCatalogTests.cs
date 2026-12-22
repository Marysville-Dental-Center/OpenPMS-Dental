// API-SET-1 (docs/specs/api-practice-settings.md, sections 3 and 7): the settings catalog's client and the rows drawn from it, against the fake API
// (FakeSettingsApi) and without a server: read with the ETag, save with If-Match and only the keys changed, 412, 422 by the settings' labels, a
// part not served or turned off, each type of entry and each reference kind, Derived entries with where they are set, Constant entries hidden, an
// entry kind, type or record kind this build does not know read only, the hint, the edit window's options, the permission checked before a save, the
// speech review assistants' list, and maintenance's work days as weekday names. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiSettingsCatalogTests {
		private const long UserNum=7;

		///<summary>A server with the catalog and a session on it.</summary>
		private sealed class Rig:IDisposable {
			public FakeApiServer Server { get; }
			public ApiTransport Transport { get; }
			public ApiSession Session { get; }
			public ApiETags ETags { get; }=new ApiETags();
			public ApiSettingsClient Client { get; }
			public List<string> ListLog { get; }=new List<string>();

			public Rig() {
				Server=ApiTestKit.StartServer();
				Transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
				Session=ApiSession.Open(Transport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"WS-EXAMPLE");
				Client=new ApiSettingsClient(() => Session,ETags);
			}

			public ApiSettingsSection Read(string part) {
				return ApiSettingsClient.Read(() => Session,ETags,part,"api.example.com");
			}

			public void Dispose() {
				Transport.Dispose();
				Server.Dispose();
			}
		}

		///<summary>The practice's records the tests pick from (fictional names).</summary>
		private static ApiSettingReferences References() {
			return ApiSettingReferences.FromLists(new Dictionary<string,List<ApiSettingChoice>> {
				{ "User",new List<ApiSettingChoice> { new ApiSettingChoice(7,"alex"),new ApiSettingChoice(9,"sam",isHidden:true) } },
				{ "TaskList",new List<ApiSettingChoice> { new ApiSettingChoice(4,"Front desk"),new ApiSettingChoice(5,"Billing") } },
				{ "Definition:TaskPriorities",new List<ApiSettingChoice> { new ApiSettingChoice(21,"High"),new ApiSettingChoice(22,"Normal") } },
				{ "Definition:ImageCats",new List<ApiSettingChoice> { new ApiSettingChoice(61,"Insurance"),new ApiSettingChoice(62,"Treatment Plans") } },
				{ "Carrier",new List<ApiSettingChoice> { new ApiSettingChoice(12,"Example Dental Plan") } },
				{ "DiseaseDef",new List<ApiSettingChoice> { new ApiSettingChoice(31,"Bruxism"),new ApiSettingChoice(32,"Dry mouth"),
					new ApiSettingChoice(33,"Old condition",isHidden:true) } },
				{ "Provider",new List<ApiSettingChoice> { new ApiSettingChoice(1,"DOC1") } },
				{ "Clinic",new List<ApiSettingChoice> { new ApiSettingChoice(2,"North") } },
				{ "Operatory",new List<ApiSettingChoice> { new ApiSettingChoice(3,"Op 1") } },
				{ "AppointmentType",new List<ApiSettingChoice> { new ApiSettingChoice(8,"Cleaning") } },
				{ "EFormDef",new List<ApiSettingChoice> { new ApiSettingChoice(40,"Registration") } },
			});
		}

		private static ApiSettingsEditor Editor(string part,FakeSettingsApi? fakeSettingsApi=null) {
			return ApiSettingsEditor.FromSection((fakeSettingsApi??new FakeSettingsApi()).MakeSection(part),References());
		}

		private static JsonElement J(string json) {
			return JsonDocument.Parse(json).RootElement.Clone();
		}

		#region The client against the fake API
		[TestMethod]
		public void Read_CatalogThenValues_ETagKept_ConstantsInTheCatalog() {
			using Rig rig=new Rig();
			ApiSettingsSection apiSettingsSection=rig.Read(ApiSettingsParts.Forms);
			Assert.IsTrue(apiSettingsSection.IsServed);
			Assert.AreEqual(rig.Server.Settings.GetETag("Forms"),apiSettingsSection.ETag);
			Assert.AreEqual(apiSettingsSection.ETag,rig.ETags.Get(ApiSettingsClient.GetValuesResource("Forms")));
			Assert.AreEqual(18,apiSettingsSection.Values["Forms.MinorAge"]!.GetValue<long>());
			Assert.IsTrue(apiSettingsSection.Entries.Any(x => x.Kind=="Constant"),"The catalog lists the constants; the rows leave them out.");
			Assert.AreEqual(rig.Server.Settings.DateTimeModified,apiSettingsSection.DateTimeModified);
			List<RecordedRequest> listRequests=rig.Server.GetRequests();
			Assert.IsTrue(listRequests.Any(x => x.Method=="GET" && x.PathAndQuery=="/api/v1/settings/catalog?Part=Forms"));
			Assert.IsTrue(listRequests.Any(x => x.Method=="GET" && x.PathAndQuery=="/api/v1/settings/values?Part=Forms"));
		}

		[TestMethod]
		public void Read_NotServed_TurnedOff_NothingToChange_SaidInStaffWords() {
			using Rig rig=new Rig();
			rig.Server.Settings.IsServed=false;
			Assert.AreEqual("The OpenPMS API at api.example.com does not offer the practice settings this version of Open PMS edits.",
				rig.Read(ApiSettingsParts.PatientMe).NotServedMessage);
			Assert.IsFalse(rig.Server.GetRequests().Any(x => x.PathAndQuery.StartsWith("/api/v1/settings/",StringComparison.Ordinal)),
				"Nothing asked of a server that does not list the catalog.");
			rig.Server.Settings.IsServed=true;
			rig.Server.ListPartsExtra.Add(new SystemPart { Name="patient",Enabled=false });
			Assert.AreEqual("The OpenPMS API at api.example.com has the patient app part turned off.",rig.Read(ApiSettingsParts.PatientMe).NotServedMessage);
			Assert.AreEqual("The OpenPMS API at api.example.com has no online scheduling settings to change.",
				rig.Read(ApiSettingsParts.Scheduling).NotServedMessage,"Only constants: nothing to show.");
			rig.Server.Settings.RemovePart("Speech");
			StringAssert.Contains(rig.Read(ApiSettingsParts.Speech).NotServedMessage,"has no speech settings to change");
		}

		[TestMethod]
		public void Save_OnlyTheKeysChanged_WithIfMatch_NewETagKept_412() {
			using Rig rig=new Rig();
			ApiSettingsSection apiSettingsSection=rig.Read(ApiSettingsParts.Forms);
			ApiSettingsEditor apiSettingsEditor=ApiSettingsEditor.FromSection(apiSettingsSection,References());
			Assert.AreEqual("",apiSettingsEditor.SetValue("Forms.MinorAge","16"));
			Assert.AreEqual("",apiSettingsEditor.SetValue("Forms.MinorsSignRemotely","false"),"Unchanged: not sent.");
			ApiSettingsSection apiSettingsSectionSaved=rig.Client.SaveValues("Forms",apiSettingsEditor.GetChanges(),apiSettingsSection.ETag,apiSettingsSection.Entries);
			Assert.AreEqual("{\"Values\":{\"Forms.MinorAge\":16}}",rig.Server.Settings.BodyLast);
			RecordedRequest recordedRequest=rig.Server.GetRequests().Last(x => x.Method=="PUT");
			Assert.AreEqual("/api/v1/settings/values?Part=Forms",recordedRequest.PathAndQuery);
			Assert.AreEqual(apiSettingsSection.ETag,recordedRequest.GetHeader("If-Match"));
			Assert.AreNotEqual(apiSettingsSection.ETag,apiSettingsSectionSaved.ETag);
			Assert.AreEqual(apiSettingsSectionSaved.ETag,rig.ETags.Get(ApiSettingsClient.GetValuesResource("Forms")));
			Assert.AreSame(apiSettingsSection.Entries,apiSettingsSectionSaved.Entries,"The entries are kept; only the values are read back.");
			Assert.AreEqual("Practice settings changed: Patients younger than this need a guardian's signature",rig.Server.Settings.ListAudit.Last().text);
			ApiPreconditionFailedException apiPreconditionFailedException=Assert.ThrowsExactly<ApiPreconditionFailedException>(
				() => rig.Client.SaveValues("Forms",new JsonObject { ["Forms.MinorAge"]=17 },apiSettingsSection.ETag,apiSettingsSection.Entries));
			Assert.AreEqual(ApiSettingsClient.MessageChanged,apiPreconditionFailedException.Message);
			Assert.AreEqual("",rig.ETags.Get(ApiSettingsClient.GetValuesResource("Forms")),"Forgotten: a reload reads it again.");
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => rig.Client.SaveValues("Forms",new JsonObject { ["Forms.MinorAge"]=17 },"",
				apiSettingsSection.Entries),"Never sent without the ETag of a read.");
			Assert.ThrowsExactly<ArgumentException>(() => rig.Client.SaveValues("Forms",new JsonObject(),apiSettingsSectionSaved.ETag,apiSettingsSection.Entries));
			Assert.AreEqual(16,rig.Server.Settings.GetValue("Forms","Forms.MinorAge")!.GetValue<long>(),"Nothing saved by the refusals.");
		}

		[TestMethod]
		public void Save_422_EachKeyByItsLabel_NothingSaved() {
			using Rig rig=new Rig();
			ApiSettingsSection apiSettingsSection=rig.Read(ApiSettingsParts.Forms);
			ApiSettingsEditor apiSettingsEditor=ApiSettingsEditor.FromSection(apiSettingsSection,References());
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.SaveValues("Forms",new JsonObject {
				["Forms.MinorAge"]=40,["Forms.DraftHours"]=12,["Forms.Unknown"]=1 },apiSettingsSection.ETag,apiSettingsSection.Entries));
			Assert.AreEqual(422,apiException.Status);
			Assert.AreEqual(3,apiException.FieldErrors.Count);
			Assert.AreEqual("Patients younger than this need a guardian's signature: Out of range. Forms.DraftHours: It is not changed here. "
				+"Forms.Unknown: No such setting.",apiSettingsEditor.GetSaveProblem(apiException),"A constant has no row: its key is named.");
			Assert.AreEqual(18,rig.Server.Settings.GetValue("Forms","Forms.MinorAge")!.GetValue<long>());
		}

		[TestMethod]
		public void Save_WithoutThePermission_403_AndSaidBeforeSending() {
			using Rig rig=new Rig();
			rig.Server.Settings.SetPermissions(UserNum,"Setup");
			ApiSettingsSection apiSettingsSection=rig.Read(ApiSettingsParts.PatientMe);
			ApiSettingsEditor apiSettingsEditor=ApiSettingsEditor.FromSection(apiSettingsSection,References());
			Assert.AreEqual("",apiSettingsEditor.SetValue("PatientMe.Feedback.PositiveFrom","5"));
			Assert.AreEqual("Saving these settings needs the permission Patient Services Setup.",
				apiSettingsEditor.GetMissingPermission(x => x==EnumPermType.Setup));
			CollectionAssert.AreEqual(new[] { "PatientServicesSetup" },apiSettingsEditor.GetPermissionsNeeded());
			Assert.ThrowsExactly<ApiForbiddenException>(() => rig.Client.SaveValues("PatientMe",apiSettingsEditor.GetChanges(),apiSettingsSection.ETag,
				apiSettingsSection.Entries));
		}

		[TestMethod]
		public void ReviewAssistants_ListedAndSetWithTheirETag_412() {
			using Rig rig=new Rig();
			List<SpeechReviewAssistant> listAssistants=rig.Client.ListReviewAssistants(out string eTag);
			Assert.AreEqual(7,listAssistants.Single().UserNum);
			CollectionAssert.AreEqual(new long[] { 1,2 },listAssistants.Single().ProvNums);
			Assert.AreEqual(eTag,rig.ETags.Get(ApiSettingsClient.ReviewAssistantsResource));
			listAssistants.Add(new SpeechReviewAssistant { UserNum=9,ProvNums=new List<long> { 1,1 } });
			List<SpeechReviewAssistant> listSaved=rig.Client.SetReviewAssistants(listAssistants,eTag,out string eTagNew);
			Assert.AreEqual(2,listSaved.Count);
			Assert.AreNotEqual(eTag,eTagNew);
			StringAssert.Contains(rig.Server.Settings.BodyAssistantsLast,"{\"ProvNums\":[1],\"UserNum\":9}","A provider once.");
			Assert.AreEqual(eTag,rig.Server.GetRequests().Last(x => x.Method=="PUT").GetHeader("If-Match"));
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => rig.Client.SetReviewAssistants(listAssistants,eTag,out _));
			Assert.ThrowsExactly<ArgumentException>(() => rig.Client.SetReviewAssistants(new List<SpeechReviewAssistant> {
				new SpeechReviewAssistant { UserNum=9 },new SpeechReviewAssistant { UserNum=9 } },eTagNew,out _),"A user listed twice.");
		}
		#endregion The client against the fake API

		#region The rows
		[TestMethod]
		public void Rows_GroupsInOrder_ConstantsHidden_DerivedShownWithWhereTheyAreSet() {
			ApiSettingsEditor apiSettingsEditor=Editor("Forms");
			CollectionAssert.AreEqual(new[] { "Signing","Where documents are filed" },apiSettingsEditor.Groups.ToList(),"No group of constants only.");
			Assert.IsNull(apiSettingsEditor.FindRow("Forms.DraftHours"));
			ApiSettingRow apiSettingRowDerived=apiSettingsEditor.GetRow("Forms.ImageCategory.TreatmentPlans");
			Assert.IsTrue(apiSettingRowDerived.IsDerived && apiSettingRowDerived.IsReadOnly);
			Assert.AreEqual("Treatment Plans (set in Setup > Definitions > Image Categories, the category flagged Treatment Plans)",
				apiSettingsEditor.GetValueText(apiSettingRowDerived));
			Assert.AreEqual("",apiSettingsEditor.GetDefaultText(apiSettingRowDerived));
			Assert.AreEqual("Signed treatment plans: Treatment Plans. It is set in Setup > Definitions > Image Categories, the category flagged Treatment "
				+"Plans. Change it there.",apiSettingsEditor.GetReadOnlyMessage(apiSettingRowDerived));
			Assert.AreNotEqual("",apiSettingsEditor.SetValue("Forms.ImageCategory.TreatmentPlans","61"),"A derived value is not changed here.");
			Assert.AreEqual("eng, spa (set in Setup > Miscellaneous, Languages used by patients)",
				apiSettingsEditor.GetValueText(apiSettingsEditor.GetRow("Forms.Languages")));
			Assert.IsFalse(apiSettingsEditor.HasChanges);
			Assert.AreEqual(0,apiSettingsEditor.GetChanges().Count);
		}

		[TestMethod]
		public void Rows_EachType_ValueDefaultHintAndEdit() {
			ApiSettingsEditor apiSettingsEditor=Editor("Forms");
			//Integer, with its unit and limits.
			ApiSettingRow apiSettingRowAge=apiSettingsEditor.GetRow("Forms.MinorAge");
			Assert.AreEqual(ApiSettingKind.Integer,apiSettingRowAge.Kind);
			Assert.AreEqual("18 years",apiSettingsEditor.GetValueText(apiSettingRowAge));
			Assert.AreEqual("1 to 21 years; default 18 years.",apiSettingsEditor.GetHint(apiSettingRowAge));
			Assert.AreEqual("Patients younger than this need a guardian's signature: at most 21.",apiSettingsEditor.SetValue("Forms.MinorAge","22"));
			Assert.AreEqual("Patients younger than this need a guardian's signature: type a whole number.",apiSettingsEditor.SetValue("Forms.MinorAge","x"));
			Assert.AreEqual("18",apiSettingsEditor.GetEditText(apiSettingRowAge),"A refused value keeps the old one.");
			//Boolean.
			ApiSettingRow apiSettingRowRemote=apiSettingsEditor.GetRow("Forms.MinorsSignRemotely");
			Assert.AreEqual(ApiSettingKind.Boolean,apiSettingRowRemote.Kind);
			Assert.AreEqual("Off",apiSettingsEditor.GetValueText(apiSettingRowRemote));
			Assert.AreEqual("",apiSettingsEditor.SetValue("Forms.MinorsSignRemotely","true"));
			Assert.AreEqual("On",apiSettingsEditor.GetValueText(apiSettingRowRemote));
			Assert.IsTrue(apiSettingRowRemote.IsChanged);
			//Duration.
			ApiSettingsEditor apiSettingsEditorDesk=Editor("Frontdesk");
			ApiSettingRow apiSettingRowIdle=apiSettingsEditorDesk.GetRow("Frontdesk.Idle.Staff");
			Assert.AreEqual("0:20:00 (h:mm:ss)",apiSettingsEditorDesk.GetValueText(apiSettingRowIdle));
			Assert.AreEqual("Type as h:mm:ss; default 0:20:00 (h:mm:ss).",apiSettingsEditorDesk.GetHint(apiSettingRowIdle));
			Assert.AreNotEqual("",apiSettingsEditorDesk.SetValue("Frontdesk.Idle.Staff","20 minutes"));
			Assert.AreNotEqual("",apiSettingsEditorDesk.SetValue("Frontdesk.Idle.Staff","0:60:00"));
			Assert.AreEqual("",apiSettingsEditorDesk.SetValue("Frontdesk.Idle.Staff","1:05:30"));
			Assert.AreEqual("01:05:30",apiSettingsEditorDesk.GetChanges()["Frontdesk.Idle.Staff"]!.GetValue<string>());
			//Text list.
			ApiSettingsEditor apiSettingsEditorComm=Editor("Comm");
			Assert.AreEqual("Website, A friend",apiSettingsEditorComm.GetValueText(apiSettingsEditorComm.GetRow("Comm.LeadSources")));
			CollectionAssert.AreEqual(new[] { "Website","A friend" },apiSettingsEditorComm.GetItems("Comm.LeadSources"));
			Assert.AreEqual("Lead sources, in the order offered: Website is listed twice.",
				apiSettingsEditorComm.SetValue("Comm.LeadSources","Website\nwebsite"));
			Assert.AreEqual("",apiSettingsEditorComm.SetValue("Comm.LeadSources","Website\n\n Billboard \n"));
			Assert.AreEqual("[\"Website\",\"Billboard\"]",apiSettingsEditorComm.GetChanges()["Comm.LeadSources"]!.ToJsonString());
			Assert.AreEqual("One per line; at most 100.",apiSettingsEditorComm.GetHint(apiSettingsEditorComm.GetRow("Comm.LeadSources")),
				"An empty default list is left unsaid.");
			//OS-OPTOUT: the unsubscribe page comes from the catalog with no change to the window: a text row of its own group, edited under Setup;
			//its link's lifetime is a constant, which the window does not list.
			ApiSettingRow apiSettingRowPage=apiSettingsEditorComm.GetRow("Comm.Email.UnsubscribePageUrl");
			Assert.AreEqual(ApiSettingKind.Text,apiSettingRowPage.Kind);
			Assert.AreEqual("Email",apiSettingRowPage.Group);
			Assert.AreEqual("Setup",apiSettingRowPage.Permission);
			CollectionAssert.Contains(apiSettingsEditorComm.Groups.ToList(),"Email");
			Assert.AreEqual("",apiSettingsEditorComm.SetValue("Comm.Email.UnsubscribePageUrl","https://www.example.com/unsubscribe"));
			Assert.AreEqual("\"https://www.example.com/unsubscribe\"",apiSettingsEditorComm.GetChanges()["Comm.Email.UnsubscribePageUrl"]!.ToJsonString());
			Assert.IsFalse(apiSettingsEditorComm.Rows.Any(x => x.Key=="Comm.Email.UnsubscribeLinkDays"),"A constant is not a row.");
		}

		///<summary>The patient website's two portal invitation settings (API 83419fb) moved into the API's catalog: the Patient App tab lists them in their
		///own group with no change to the window, each with its unit, limits and default, and saves them through updateSettingValues.</summary>
		[TestMethod]
		public void Rows_PortalInvitationSettings_FromTheCatalog() {
			ApiSettingsEditor apiSettingsEditor=Editor("PatientMe");
			CollectionAssert.Contains(apiSettingsEditor.Groups.ToList(),"Patient portal");
			ApiSettingRow apiSettingRowDays=apiSettingsEditor.GetRow("PatientMe.Portal.InvitationDays");
			Assert.AreEqual(ApiSettingKind.Integer,apiSettingRowDays.Kind);
			Assert.AreEqual("Patient portal",apiSettingRowDays.Group);
			Assert.AreEqual("PatientServicesSetup",apiSettingRowDays.Permission);
			Assert.AreEqual("60 days",apiSettingsEditor.GetValueText(apiSettingRowDays));
			Assert.AreEqual("1 to 365 days; default 60 days.",apiSettingsEditor.GetHint(apiSettingRowDays));
			ApiSettingRow apiSettingRowMinutes=apiSettingsEditor.GetRow("PatientMe.Portal.InvitationCheckMinutes");
			Assert.AreEqual("15 minutes",apiSettingsEditor.GetValueText(apiSettingRowMinutes));
			Assert.AreEqual("1 to 1440 minutes; default 15 minutes.",apiSettingsEditor.GetHint(apiSettingRowMinutes));
			Assert.AreNotEqual("",apiSettingsEditor.SetValue("PatientMe.Portal.InvitationDays","366"));
			Assert.AreNotEqual("",apiSettingsEditor.SetValue("PatientMe.Portal.InvitationCheckMinutes","0"));
			Assert.IsFalse(apiSettingsEditor.HasChanges,"A refused value changes nothing.");
			Assert.AreEqual("",apiSettingsEditor.SetValue("PatientMe.Portal.InvitationDays","90"));
			Assert.AreEqual("",apiSettingsEditor.SetValue("PatientMe.Portal.InvitationCheckMinutes","30"));
			Assert.AreEqual("90",apiSettingsEditor.GetChanges()["PatientMe.Portal.InvitationDays"]!.ToJsonString());
			Assert.AreEqual("30",apiSettingsEditor.GetChanges()["PatientMe.Portal.InvitationCheckMinutes"]!.ToJsonString());
		}

		[TestMethod]
		public void Rows_ChoiceWeekdaysAndText() {
			ApiSettingsEditor apiSettingsEditor=Editor("PatientMe");
			ApiSettingRow apiSettingRowAnxiety=apiSettingsEditor.GetRow("PatientMe.HealthHistory.DentalAnxietyChartedFrom");
			Assert.AreEqual(ApiSettingKind.Choice,apiSettingRowAnxiety.Kind);
			Assert.AreEqual("Tense",apiSettingsEditor.GetValueText(apiSettingRowAnxiety));
			List<ApiSettingOption> listOptions=apiSettingsEditor.GetOptions(apiSettingRowAnxiety);
			CollectionAssert.AreEqual(new[] { "Relaxed","Uneasy","Tense","Anxious","Very anxious" },listOptions.Select(x => x.Text).ToList());
			Assert.AreEqual("Tense",listOptions.Single(x => x.IsSelected).Value);
			Assert.AreEqual("",apiSettingsEditor.SetValue(apiSettingRowAnxiety.Key,"VeryAnxious"));
			Assert.AreEqual("Very anxious",apiSettingsEditor.GetValueText(apiSettingRowAnxiety));
			Assert.AreNotEqual("",apiSettingsEditor.SetValue(apiSettingRowAnxiety.Key,"Calm"));
			Assert.AreNotEqual("",apiSettingsEditor.SetValue(apiSettingRowAnxiety.Key,""),"No none where the entry is not nullable.");
			//Weekdays, written as names in the week's order.
			ApiSettingsEditor apiSettingsEditorMaint=Editor("Maintenance");
			ApiSettingRow apiSettingRowDays=apiSettingsEditorMaint.GetRow("Maintenance.WorkDays");
			Assert.AreEqual(ApiSettingKind.Weekdays,apiSettingRowDays.Kind);
			Assert.AreEqual("Monday, Tuesday, Wednesday, Thursday, Friday",apiSettingsEditorMaint.GetValueText(apiSettingRowDays));
			Assert.AreEqual(7,apiSettingsEditorMaint.GetOptions(apiSettingRowDays).Count);
			Assert.AreEqual(5,apiSettingsEditorMaint.GetOptions(apiSettingRowDays).Count(x => x.IsSelected));
			Assert.AreEqual("Weekdays maintenance falls on past the schedule: Funday is not a day of the week.",
				apiSettingsEditorMaint.SetValue(apiSettingRowDays.Key,"Monday,Funday"));
			Assert.AreEqual("",apiSettingsEditorMaint.SetValue(apiSettingRowDays.Key,"Saturday,Monday"));
			Assert.AreEqual("[\"Monday\",\"Saturday\"]",apiSettingsEditorMaint.GetChanges()["Maintenance.WorkDays"]!.ToJsonString());
			//Text, with its length.
			FakeSettingsApi fakeSettingsApi=new FakeSettingsApi();
			fakeSettingsApi.AddEntry(new SystemSetting { Part="Speech",Key="Speech.Ambient.ResumeLine",Label="Said when recording again",Type="Text",
				Kind="Setting",MaxLength=10,Permission="SecurityAdmin",Order=1,Default=J("\"Again.\"") },JsonValue.Create("Again."));
			ApiSettingsEditor apiSettingsEditorSpeech=Editor("Speech",fakeSettingsApi);
			Assert.AreEqual("Said when recording again: at most 10 characters.",apiSettingsEditorSpeech.SetValue("Speech.Ambient.ResumeLine","Recording again."));
			Assert.AreEqual("Said when recording again: a character that is not allowed.",apiSettingsEditorSpeech.SetValue("Speech.Ambient.ResumeLine","On\u0007"));
			Assert.AreEqual("",apiSettingsEditorSpeech.SetValue("Speech.Ambient.ResumeLine","On again."));
			//SCRIBE-8b: the practice's consent text is longer than a line, and may have several.
			ApiSettingsEditor apiSettingsEditorLong=new ApiSettingsEditor(new[] { new SystemSetting { Part="Speech",Key="Speech.Ambient.ConsentText",Label="Consent text",Type="Text",
				Kind="Setting",MaxLength=4000,Permission="SecurityAdmin",Order=1 } },new JsonObject { ["Speech.Ambient.ConsentText"]="" },ApiSettingReferences.None);
			Assert.IsTrue(apiSettingsEditorLong.Rows.Single().IsLongText);
			Assert.AreEqual("",apiSettingsEditorLong.SetValue("Speech.Ambient.ConsentText","May we record?\r\n"+new string('a',3900)));
			StringAssert.StartsWith((string?)apiSettingsEditorLong.GetChanges()["Speech.Ambient.ConsentText"],"May we record?\na");
			Assert.AreEqual("Consent text: a character that is not allowed.",apiSettingsEditorLong.SetValue("Speech.Ambient.ConsentText","One\u0007"));
			Assert.AreEqual("Consent text: at most 4000 characters.",apiSettingsEditorLong.SetValue("Speech.Ambient.ConsentText",new string('a',4001)));
		}

		[TestMethod]
		public void Rows_References_ByNameHiddenMarked_NoneWhereAllowed_ListsChecked() {
			FakeSettingsApi fakeSettingsApi=new FakeSettingsApi();
			fakeSettingsApi.SetValue("Workflow","Workflow.ActsAsUserNum",9);
			ApiSettingsEditor apiSettingsEditor=Editor("Workflow",fakeSettingsApi);
			ApiSettingRow apiSettingRowUser=apiSettingsEditor.GetRow("Workflow.ActsAsUserNum");
			Assert.AreEqual(ApiSettingKind.Reference,apiSettingRowUser.Kind);
			Assert.AreEqual("sam (hidden)",apiSettingsEditor.GetValueText(apiSettingRowUser));
			Assert.AreEqual("None",apiSettingsEditor.GetDefaultText(apiSettingRowUser));
			CollectionAssert.AreEqual(new[] { "None","alex","sam (hidden)" },apiSettingsEditor.GetOptions(apiSettingRowUser).Select(x => x.Text).ToList(),
				"The visible users, and the hidden one the setting names.");
			Assert.AreEqual("Front desk",apiSettingsEditor.GetValueText(apiSettingsEditor.GetRow("Workflow.AlertTask.TaskListNum")));
			ApiSettingRow apiSettingRowPriority=apiSettingsEditor.GetRow("Workflow.AlertTask.PriorityDefNum");
			Assert.AreEqual(ApiSettingKind.Reference,apiSettingRowPriority.Kind,"A definition category this computer has.");
			Assert.AreEqual("None",apiSettingsEditor.GetValueText(apiSettingRowPriority));
			Assert.AreEqual("",apiSettingsEditor.SetValue(apiSettingRowPriority.Key,"21"));
			Assert.AreEqual("High",apiSettingsEditor.GetValueText(apiSettingRowPriority));
			Assert.AreEqual("",apiSettingsEditor.SetValue(apiSettingRowUser.Key,""));
			Assert.AreEqual("{\"Workflow.AlertTask.PriorityDefNum\":21,\"Workflow.ActsAsUserNum\":null}",apiSettingsEditor.GetChanges().ToJsonString(),
				"In the catalog's order.");
			//The acting user is the catalog entry's own permission, Security Admin (owner, 2026-12-07): Workflow Setup alone does not save it.
			CollectionAssert.AreEquivalent(new[] { "WorkflowSetup","SecurityAdmin" },apiSettingsEditor.GetPermissionsNeeded());
			Assert.AreNotEqual("",apiSettingsEditor.GetMissingPermission(x => x==EnumPermType.WorkflowSetup));
			Assert.AreEqual("",apiSettingsEditor.GetMissingPermission(x => x==EnumPermType.WorkflowSetup || x==EnumPermType.SecurityAdmin));
			//A list of problems: the visible ones and any the setting names, checked.
			ApiSettingsEditor apiSettingsEditorMe=Editor("PatientMe");
			ApiSettingRow apiSettingRowConditions=apiSettingsEditorMe.GetRow("PatientMe.HealthHistory.DentalConditions");
			Assert.AreEqual(ApiSettingKind.ReferenceList,apiSettingRowConditions.Kind);
			Assert.AreEqual("Bruxism, Old condition (hidden)",apiSettingsEditorMe.GetValueText(apiSettingRowConditions));
			List<ApiSettingOption> listOptions=apiSettingsEditorMe.GetOptions(apiSettingRowConditions);
			CollectionAssert.AreEqual(new[] { "Bruxism","Dry mouth","Old condition (hidden)" },listOptions.Select(x => x.Text).ToList());
			CollectionAssert.AreEqual(new[] { "31","33" },listOptions.Where(x => x.IsSelected).Select(x => x.Value).ToList());
			Assert.AreEqual("",apiSettingsEditorMe.SetValue(apiSettingRowConditions.Key,"32,31,32"));
			Assert.AreEqual("[32,31]",apiSettingsEditorMe.GetChanges()["PatientMe.HealthHistory.DentalConditions"]!.ToJsonString());
			Assert.AreNotEqual("",apiSettingsEditorMe.SetValue(apiSettingRowConditions.Key,"Bruxism"));
			//A record this computer does not have is named by its kind and number.
			Assert.AreEqual("Example Dental Plan (set in Lists > Insurance Carriers, the carrier made for payers that match none)",
				apiSettingsEditorMe.GetValueText(apiSettingsEditorMe.GetRow("PatientMe.Registration.PlaceholderCarrierNum")));
			Assert.AreEqual("Task list 77",References().GetName("TaskList","",77));
		}

		[TestMethod]
		public void Rows_EveryReferenceKindKnown_OthersReadOnly() {
			ApiSettingReferences apiSettingReferences=References();
			foreach(string kind in new[] { "User","Provider","Clinic","Operatory","AppointmentType","TaskList","Carrier","EFormDef","DiseaseDef" }) {
				Assert.IsTrue(apiSettingReferences.IsKnown(kind,null),kind);
				Assert.AreEqual(ApiSettingKind.Reference,ApiSettingsEditor.GetKind("Reference",kind,"",0,apiSettingReferences),kind);
				Assert.AreEqual(ApiSettingKind.ReferenceList,ApiSettingsEditor.GetKind("ReferenceList",kind,"",0,apiSettingReferences),kind);
				Assert.IsTrue(apiSettingReferences.GetChoices(kind,null).Count>0,kind+": its records offered.");
			}
			Assert.IsTrue(apiSettingReferences.IsKnown("Definition","TaskPriorities"));
			Assert.IsTrue(apiSettingReferences.IsKnown("Definition","ImageCats"));
			Assert.IsFalse(apiSettingReferences.IsKnown("Definition",""),"A definition needs its category.");
			Assert.IsFalse(apiSettingReferences.IsKnown("Definition","NoSuchCategory"));
			Assert.IsFalse(apiSettingReferences.IsKnown("BlockoutType",null),"A kind this build does not pick.");
			Assert.IsTrue(ApiSettingReferences.None.IsKnown("Definition","TaskPriorities"),"A category of this build, without the database.");
			FakeSettingsApi fakeSettingsApi=new FakeSettingsApi();
			fakeSettingsApi.AddEntry(new SystemSetting { Part="Forms",Group="Signing",Key="Forms.Future.Blockout",Label="Blockout for signing",
				Type="Reference",ReferenceKind="BlockoutType",Kind="Setting",Permission="PatientServicesSetup",Order=9 },JsonValue.Create(5L));
			fakeSettingsApi.AddEntry(new SystemSetting { Part="Forms",Group="Signing",Key="Forms.Future.Shape",Label="A newer type",Type="Polygon",
				Kind="Setting",Permission="PatientServicesSetup",Order=10 },JsonNode.Parse("[[0,0],[1,1]]"));
			fakeSettingsApi.AddEntry(new SystemSetting { Part="Forms",Group="Signing",Key="Forms.Future.Kind",Label="A newer kind of entry",
				Type="Integer",Kind="Computed",Value=J("3"),Order=11 });
			ApiSettingsEditor apiSettingsEditor=Editor("Forms",fakeSettingsApi);
			foreach(string key in new[] { "Forms.Future.Blockout","Forms.Future.Shape","Forms.Future.Kind" }) {
				ApiSettingRow apiSettingRow=apiSettingsEditor.GetRow(key);
				Assert.AreEqual(ApiSettingKind.ReadOnly,apiSettingRow.Kind,key);
				Assert.AreEqual(ApiSettingsEditor.ReasonUnknown,apiSettingRow.ReadOnlyReason,key);
				Assert.AreNotEqual("",apiSettingsEditor.SetValue(key,"1"),key);
			}
			Assert.AreEqual("Record 5",apiSettingsEditor.GetValueText(apiSettingsEditor.GetRow("Forms.Future.Blockout")));
			Assert.AreEqual("[[0,0],[1,1]]",apiSettingsEditor.GetValueText(apiSettingsEditor.GetRow("Forms.Future.Shape")),"Shown as it came.");
			Assert.AreEqual("3",apiSettingsEditor.GetValueText(apiSettingsEditor.GetRow("Forms.Future.Kind")));
		}

		[TestMethod]
		public void Rows_AValueNotOfItsType_KeptReadOnly_TextCleaned() {
			FakeSettingsApi fakeSettingsApi=new FakeSettingsApi();
			fakeSettingsApi.SetValue("Forms","Forms.MinorAge","eighteen");
			fakeSettingsApi.AddEntry(new SystemSetting { Part="Forms",Group="Signing",Key="Forms.Future.Note",Label="Note\u0007 for\tstaff",Type="Text",
				Kind="Setting",Permission="PatientServicesSetup",Order=12 },JsonValue.Create(new string('x',300)));
			ApiSettingsEditor apiSettingsEditor=Editor("Forms",fakeSettingsApi);
			ApiSettingRow apiSettingRowAge=apiSettingsEditor.GetRow("Forms.MinorAge");
			Assert.AreEqual(ApiSettingKind.ReadOnly,apiSettingRowAge.Kind);
			Assert.AreEqual("Its value is not what the catalog describes; it is kept as it is.",apiSettingRowAge.ReadOnlyReason);
			ApiSettingRow apiSettingRowNote=apiSettingsEditor.GetRow("Forms.Future.Note");
			Assert.AreEqual("Note forstaff",apiSettingRowNote.Label,"Control characters removed.");
			Assert.AreEqual(ApiSettingsEditor.MaxShownLength,apiSettingsEditor.GetValueText(apiSettingRowNote).Length);
		}
		#endregion The rows

		#region Maintenance's work days
		[TestMethod]
		public void WorkDays_BitMaskAndNames_BothWays() {
			Assert.AreEqual("[\"Monday\",\"Tuesday\",\"Wednesday\",\"Thursday\",\"Friday\"]",ApiMaintenance.ToWeekdayNames(62).ToJsonString());
			Assert.AreEqual("[\"Sunday\",\"Saturday\"]",ApiMaintenance.ToWeekdayNames(65).ToJsonString());
			Assert.AreEqual(62,ApiMaintenance.ToWeekdays(JsonNode.Parse("[\"Friday\",\"Monday\",\"Tuesday\",\"Wednesday\",\"Thursday\"]")));
			Assert.AreEqual(0,ApiMaintenance.ToWeekdays(JsonNode.Parse("[\"Funday\"]")));
			Assert.AreEqual(0,ApiMaintenance.ToWeekdays(JsonValue.Create(62)),"A bit mask is not the catalog's form.");
			for(int weekdays=0;weekdays<=127;weekdays++) {
				Assert.AreEqual(weekdays,ApiMaintenance.ToWeekdays(ApiMaintenance.ToWeekdayNames(weekdays)));
			}
		}
		#endregion Maintenance's work days
	}
}
