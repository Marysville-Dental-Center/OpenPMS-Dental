// API-2: the workflow part against the fake API (docs/specs/openpms-api-mode.md, 3.7.1): the adapter's calls, ETags and 412, the 409 codes,
// field errors, 403, paging, jobs on and off, settings generated from a job type's schema with unknown fields kept, preview and run, templates,
// the settings, calendar and sending switch (partial updates), runs, history, alerts and the count, what each user sees, and the alert monitor.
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
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	///<summary>A fake API serving workflow, a session for user 7 and an ApiWorkflow on it.</summary>
	public sealed class WorkflowHarness:IDisposable {
		public FakeApiServer Server { get; }
		public ApiTransport Transport { get; }
		public ApiSession Session { get; }
		public ApiETags ETags { get; }=new ApiETags();
		public List<string> ListLog { get; }=new List<string>();
		public SystemCapabilities Capabilities { get; }
		public ApiWorkflow Api { get; }

		public WorkflowHarness(int? maxPageSize=null,params string[] arrayOperationsNotServed)
			:this(maxPageSize,FakeWorkflowApi.MakePart(arrayOperationsNotServed))
		{
		}

		///<summary>OS-ALERTS: the capabilities list these alert features on /workflow/alerts.</summary>
		public static WorkflowHarness WithAlertFeatures(params string[] arrayFeatures) {
			return new WorkflowHarness(null,FakeWorkflowApi.MakePartWithAlertFeatures(arrayFeatures));
		}

		private WorkflowHarness(int? maxPageSize,SystemPart systemPart) {
			Server=ApiTestKit.StartServer();
			Server.ListPartsExtra.Add(systemPart);
			Transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
			Session=ApiSession.Open(Transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			Capabilities=Session.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
			if(maxPageSize!=null) {
				Capabilities.Limits.MaxPageSize=maxPageSize;
			}
			Api=new ApiWorkflow(Session,ETags,Capabilities);
		}

		public WorkflowAccess Access(params EnumPermType[] arrayPermissions) {
			return WorkflowAccess.FromCapabilities(Capabilities,x => arrayPermissions.Contains(x));
		}

		public void Dispose() {
			Transport.Dispose();
			Server.Dispose();
		}
	}

	[TestClass]
	public class WorkflowApiTests {
		private static readonly WorkflowTime _workflowTime=WorkflowTime.FromTimeZoneInfo(TimeZoneInfo.Utc,"Etc/UTC");

		[TestMethod]
		public void Generated_WorkflowOperations_HaveTheSpecificationsFlags() {
			Assert.AreEqual("PUT",ApiOperations.UpdateWorkflowJob.Method);
			Assert.IsTrue(ApiOperations.UpdateWorkflowJob.RequiresIfMatch);
			Assert.IsTrue(ApiOperations.DeleteWorkflowTemplate.RequiresIfMatch);
			Assert.IsTrue(ApiOperations.RunWorkflowJob.TakesIdempotencyKey);
			Assert.IsTrue(ApiOperations.PreviewWorkflowJob.TakesIdempotencyKey);
			Assert.IsNull(ApiOperations.CancelWorkflowRun.TypeRequest,"x-no-body");
			Assert.AreEqual("WorkflowSetup,FamilyModule",ApiOperations.ListWorkflowHistory.Permission);
			Assert.AreEqual("",ApiOperations.ListWorkflowAlerts.Permission);
			Assert.AreEqual(35,ApiOperations.All.Count(x => x.OperationId.Contains("Workflow")),"MA-ROUTE-9 adds the two of the catch-up's lease. The settings' two are the catalog's since API-SET-1; PREDET-2 adds the predeterminations' two, PREDET-4 the report of one not sent, PREDET-CATCHUP the list of those due, PAYER-FREQ the frequency checks' two.");
			Assert.AreEqual("TPModule,AppointmentsModule",ApiOperations.ListWorkflowFrequencyChecks.Permission);
			Assert.AreEqual("InsuranceVerification",ApiOperations.ReadWorkflowFrequencyCheck.Permission);
			Assert.IsTrue(ApiOperations.ReadWorkflowFrequencyCheck.TakesIdempotencyKey);
			Assert.AreEqual("TPModule,AppointmentsModule",ApiOperations.ListDueWorkflowPredeterminations.Permission);
			Assert.AreEqual("GET",ApiOperations.ListDueWorkflowPredeterminations.Method);
			Assert.AreEqual("/workflow/predeterminations/Due",ApiOperations.ListDueWorkflowPredeterminations.PathTemplate);
			Assert.AreEqual("TPModule",ApiOperations.ReportWorkflowPredeterminationNotSent.Permission);
			Assert.IsTrue(ApiOperations.ReportWorkflowPredeterminationNotSent.TakesIdempotencyKey);
			//The generator's fixes: a single allOf of an enum is its string, a oneOf with null its nullable schema.
			Assert.AreEqual(typeof(string),typeof(WorkflowJob).GetProperty(nameof(WorkflowJob.State))!.PropertyType);
			Assert.AreEqual(typeof(WorkflowSchedule),typeof(WorkflowTrigger).GetProperty(nameof(WorkflowTrigger.Schedule))!.PropertyType);
			Assert.AreEqual(typeof(string),typeof(WorkflowRunItem).GetProperty(nameof(WorkflowRunItem.Channel))!.PropertyType);
		}

		[TestMethod]
		public void EmbeddedSchemas_NameOnlyPropertiesOfTheGeneratedTypes() {
			List<Tuple<JsonObject,Type>> listSchemas=WorkflowSchemas.GetEmbedded().Select(x => Tuple.Create(WorkflowForm.ParseSchema(x.Item1),x.Item2)).ToList();
			WorkflowJobType workflowJobType=new WorkflowJobType { JobType="X",Triggers=new List<string> { "Schedule" },EventTypes=new List<string> { "appointment.created" },
				SettingsSchema=JsonDocument.Parse("{\"type\":\"object\"}").RootElement.Clone() };
			JsonObject jsonObjectJob=WorkflowSchemas.GetJob(workflowJobType,hasClinics:true,isActingUserEditable:true,isSettingsReadOnly:false);
			listSchemas.Add(Tuple.Create(jsonObjectJob,typeof(WorkflowJob)));
			JsonObject jsonObjectTrigger=(JsonObject)jsonObjectJob["properties"]!["Trigger"]!;
			listSchemas.Add(Tuple.Create(jsonObjectTrigger,typeof(WorkflowTrigger)));
			listSchemas.Add(Tuple.Create((JsonObject)jsonObjectTrigger["properties"]!["Schedule"]!,typeof(WorkflowSchedule)));
			listSchemas.Add(Tuple.Create(WorkflowSchemas.GetTemplate(isNew:true),typeof(WorkflowTemplateCreate)));
			listSchemas.Add(Tuple.Create((JsonObject)WorkflowForm.ParseSchema(WorkflowSchemas.Calendar)["properties"]!["QuietHours"]!["items"]!,typeof(WorkflowQuietHours)));
			foreach(Tuple<JsonObject,Type> tuple in listSchemas) {
				HashSet<string> hashSetNames=new HashSet<string>(tuple.Item2.GetProperties()
					.Select(x => x.GetCustomAttributes(typeof(System.Text.Json.Serialization.JsonPropertyNameAttribute),false)
					.Cast<System.Text.Json.Serialization.JsonPropertyNameAttribute>().First().Name));
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in (JsonObject)tuple.Item1["properties"]!) {
					Assert.IsTrue(hashSetNames.Contains(keyValuePair.Key),tuple.Item2.Name+" has no "+keyValuePair.Key+" in the pinned specification.");
				}
			}
		}

		[TestMethod]
		public void Jobs_ListGetAndUpdate_SendTheETag_And412IsTheJobMessage() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			WorkflowPage<WorkflowJob> workflowPage=workflowHarness.Api.ListJobs();
			Assert.AreEqual(3,workflowPage.Items.Count);
			Assert.IsFalse(workflowPage.IsMore);
			Assert.Throws<InvalidOperationException>(() => workflowHarness.Api.UpdateJob(1,new JsonObject { ["Name"]="x" }),"an update needs the job read first");
			WorkflowJob workflowJob=workflowHarness.Api.GetJob(1);
			Assert.AreEqual("Idle",workflowJob.State);
			Assert.AreEqual("\"j1-1\"",workflowHarness.ETags.Get("workflow/jobs/1"));
			WorkflowJob workflowJobUpdated=workflowHarness.Api.UpdateJob(1,new JsonObject { ["Name"]="Reminders for every visit" });
			Assert.AreEqual("Reminders for every visit",workflowJobUpdated.Name);
			Assert.AreEqual("\"j1-2\"",workflowHarness.ETags.Get("workflow/jobs/1"));
			RecordedRequest recordedRequest=workflowHarness.Server.GetRequests().Last(x => x.Method=="PUT");
			Assert.AreEqual("\"j1-1\"",recordedRequest.GetHeader("If-Match"));
			Assert.AreEqual("{\"Name\":\"Reminders for every visit\"}",recordedRequest.Body,"only the changed field");
			workflowHarness.Server.Workflow.ChangeJobElsewhere(1);
			ApiPreconditionFailedException apiPreconditionFailedException=Assert.Throws<ApiPreconditionFailedException>(
				() => workflowHarness.Api.UpdateJob(1,new JsonObject { ["Name"]="Again" }));
			Assert.AreEqual("This job was changed on another computer. Close it and open it again to see the change.",
				WorkflowView.GetMessage(apiPreconditionFailedException,"job"));
		}

		[TestMethod]
		public void Jobs_TurnOnAndOff_SendEnabledOnly_AndABillingEngineTypeCannotBeTurnedOn() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			WorkflowJob workflowJob=workflowHarness.Api.SetJobEnabled(2,true);
			Assert.IsTrue(workflowJob.Enabled);
			Assert.AreEqual("Idle",workflowJob.State);
			Assert.AreEqual("{\"Enabled\":true}",workflowHarness.Server.GetRequests().Last(x => x.Method=="PUT").Body);
			Assert.IsFalse(workflowHarness.Api.SetJobEnabled(2,false).Enabled);
			WorkflowJob workflowJobStatements=workflowHarness.Api.CreateJob(new JsonObject { ["JobType"]="Statements",["Name"]="Statements",["Enabled"]=false,
				["Trigger"]=new JsonObject { ["Kind"]="Schedule" } });
			Assert.AreEqual("WaitingForBillingEngine",workflowJobStatements.Availability);
			StringAssert.Contains(WorkflowView.GetWhyCannotTurnOn(workflowJobStatements.Availability),"billing engine");
			StringAssert.Contains(WorkflowView.GetWhyCannotTurnOn("Unconfigured"),"outside connection");
			Assert.AreEqual("",WorkflowView.GetWhyCannotTurnOn("Available"));
			ApiException apiException=Assert.Throws<ApiException>(() => workflowHarness.Api.SetJobEnabled(workflowJobStatements.JobNum,true));
			Assert.AreEqual("job_type_unavailable",apiException.Code);
			StringAssert.Contains(WorkflowView.GetMessage(apiException,"job"),"cannot run yet");
		}

		[TestMethod]
		public void Jobs_SettingsFromTheTypesSchema_EveryKind_AndAnUnknownSettingIsKept() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			WorkflowJobType workflowJobType=workflowHarness.Api.ListJobTypes().Items.Single(x => x.JobType=="AppointmentReminder");
			WorkflowJob workflowJob=workflowHarness.Api.GetJob(1);
			JsonObject jsonObjectSchema=WorkflowSchemas.GetJob(workflowJobType,hasClinics:false,isActingUserEditable:false,isSettingsReadOnly:false);
			JsonObject jsonObjectValue=new JsonObject { ["Name"]=workflowJob.Name,["Trigger"]=ApiWorkflow.ToJsonObject(workflowJob.Trigger),
				["Settings"]=WorkflowForm.ToJsonObject(workflowJob.Settings),["ActsAsUserNum"]=5 };
			WorkflowForm workflowForm=new WorkflowForm(jsonObjectSchema,jsonObjectValue,_workflowTime);
			Assert.AreEqual(WorkflowFieldKind.Choices,workflowForm.GetField("Settings.Channels")!.Kind);
			CollectionAssert.AreEqual(new[] { "Text","Email" },workflowForm.GetField("Settings.Channels")!.ListSelected);
			Assert.AreEqual(WorkflowFieldKind.TextList,workflowForm.GetField("Settings.HoursBefore")!.Kind);
			Assert.AreEqual(WorkflowFieldKind.Integer,workflowForm.GetField("Settings.HoursBefore")!.ItemKind);
			Assert.AreEqual(WorkflowFieldKind.Boolean,workflowForm.GetField("Settings.AskToConfirm")!.Kind);
			Assert.AreEqual(WorkflowFieldKind.Group,workflowForm.GetField("Settings.UnconfirmedTask")!.Kind);
			Assert.AreEqual(WorkflowReferenceKind.TaskList,workflowForm.GetField("Settings.UnconfirmedTask.TaskListNum")!.ReferenceKind);
			Assert.AreEqual(WorkflowFieldKind.TextMultiline,workflowForm.GetField("Settings.Note")!.Kind,"maxLength over 255");
			Assert.IsTrue(workflowForm.GetField("ActsAsUserNum")!.IsReadOnly,"only a Security Admin changes the acting user");
			WorkflowField workflowFieldUnknown=workflowForm.GetField("Settings.FutureOption")!;
			Assert.AreEqual(WorkflowFieldKind.ReadOnlyJson,workflowFieldUnknown.Kind);
			Assert.AreEqual("{\"Level\":3}",workflowFieldUnknown.Text);
			Assert.AreEqual(WorkflowFieldKind.Choice,workflowForm.GetField("Trigger.Kind")!.Kind);
			CollectionAssert.AreEqual(new[] { "Schedule","Manual" },workflowForm.GetField("Trigger.Kind")!.ListChoices,"the kinds the type allows");
			Assert.AreEqual(WorkflowFieldKind.TextList,workflowForm.GetField("Trigger.Schedule.Times")!.Kind);
			//Change two settings: Settings goes whole, the unknown one in it, and nothing else is sent.
			workflowForm.GetField("Settings.AskToConfirm")!.IsChecked=false;
			workflowForm.GetField("Settings.AskToConfirm")!.IsChanged=true;
			WorkflowField workflowFieldHours=workflowForm.GetField("Settings.HoursBefore")!;
			workflowFieldHours.Text="48\r\n4";
			workflowFieldHours.IsChanged=true;
			Assert.IsTrue(workflowForm.TryBuildChanges(out JsonObject jsonObjectChanges,out List<string> listProblems),string.Join(" ",listProblems));
			CollectionAssert.AreEqual(new[] { "Settings" },jsonObjectChanges.Select(x => x.Key).ToList());
			workflowHarness.Api.UpdateJob(1,jsonObjectChanges);
			JsonObject jsonObjectStored=workflowHarness.Server.Workflow.GetJobStored(1);
			Assert.AreEqual("{\"Level\":3}",jsonObjectStored["Settings"]!["FutureOption"]!.ToJsonString(),"kept");
			Assert.AreEqual("[48,4]",jsonObjectStored["Settings"]!["HoursBefore"]!.ToJsonString());
			Assert.IsFalse(jsonObjectStored["Settings"]!["AskToConfirm"]!.GetValue<bool>());
			Assert.AreEqual("[\"Text\",\"Email\"]",jsonObjectStored["Settings"]!["Channels"]!.ToJsonString());
		}

		[TestMethod]
		public void Jobs_SequenceSteps_AreRows_OfTheStepSchema_FromDefs() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			WorkflowJobType workflowJobType=workflowHarness.Api.ListJobTypes().Items.Single(x => x.JobType=="FollowUpSequence");
			WorkflowJob workflowJob=workflowHarness.Api.GetJob(2);
			JsonObject jsonObjectSchema=WorkflowSchemas.GetJob(workflowJobType,false,true,false);
			WorkflowForm workflowForm=new WorkflowForm(jsonObjectSchema,new JsonObject { ["Name"]=workflowJob.Name,["Trigger"]=new JsonObject { ["Kind"]="Schedule" },
				["Settings"]=WorkflowForm.ToJsonObject(workflowJob.Settings) },_workflowTime);
			WorkflowField workflowFieldSteps=workflowForm.GetField("Settings.Steps")!;
			Assert.AreEqual(WorkflowFieldKind.Rows,workflowFieldSteps.Kind);
			Assert.AreEqual(2,workflowFieldSteps.ListRows.Count);
			WorkflowForm workflowFormRow=new WorkflowForm(workflowFieldSteps.ItemSchema!,workflowFieldSteps.ListRows[0],_workflowTime,workflowFieldSteps.Depth+1);
			Assert.AreEqual(WorkflowFieldKind.Duration,workflowFormRow.GetField("Delay")!.Kind);
			Assert.AreEqual("72:00:00",workflowFormRow.GetField("Delay")!.Text);
			Assert.AreEqual(WorkflowReferenceKind.Template,workflowFormRow.GetField("TemplateNum")!.ReferenceKind);
			Assert.IsTrue(workflowFormRow.GetField("Step")!.IsRequired);
			Assert.AreEqual(WorkflowFieldKind.Boolean,workflowForm.GetField("Settings.OpenDaysOnly")!.Kind);
			Assert.IsTrue(workflowForm.GetField("Settings.OpenDaysOnly")!.IsChecked,"the default shown");
			Assert.IsTrue(workflowForm.TryBuild(out JsonObject jsonObjectResult,out _));
			Assert.IsFalse(((JsonObject)jsonObjectResult["Settings"]!).ContainsKey("OpenDaysOnly"),"a default not changed is left to the server");
		}

		[TestMethod]
		public void Jobs_FieldErrors_AreNamedByTheFormsTitles() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			WorkflowJobType workflowJobType=workflowHarness.Api.ListJobTypes().Items.Single(x => x.JobType=="AppointmentReminder");
			WorkflowForm workflowForm=new WorkflowForm(WorkflowSchemas.GetJob(workflowJobType,false,true,false),null,_workflowTime);
			workflowHarness.Server.Workflow.ListFieldErrorsNext=new List<FieldError> {
				new FieldError { Field="Settings.HoursBefore[1]",Code="out_of_range",Message="Must be 336 or less." },
				new FieldError { Field="Bad field!",Code="x",Message="dropped" },
			};
			ApiException apiException=Assert.Throws<ApiException>(() => workflowHarness.Api.CreateJob(new JsonObject { ["JobType"]="AppointmentReminder",
				["Name"]="x",["Trigger"]=new JsonObject { ["Kind"]="Manual" } }));
			Assert.AreEqual(400,apiException.Status);
			Assert.AreEqual(1,apiException.FieldErrors.Count,"a field name of other characters is dropped");
			string message=WorkflowView.GetMessage(apiException,"job",workflowForm);
			StringAssert.Contains(message,"Hours before the visit (Settings.HoursBefore[1]): Must be 336 or less.");
			Assert.IsFalse(workflowHarness.ListLog.Any(x => x.Contains("336")),"field errors are never logged");
		}

		[TestMethod]
		public void Jobs_PreviewOnePageAtATime_RunNow_AndTheirConflicts() {
			using WorkflowHarness workflowHarness=new WorkflowHarness(maxPageSize:5);
			Assert.AreEqual(5,workflowHarness.Api.PageSize,"the smaller of 100 and MaxPageSize");
			WorkflowPreview workflowPreview=workflowHarness.Api.PreviewJob(1,new JsonObject { ["Channels"]=new JsonArray("Text") },true,0);
			Assert.AreEqual(5,workflowPreview.Items.Count);
			Assert.IsNotNull(workflowPreview.Next);
			RecordedRequest recordedRequest=workflowHarness.Server.GetRequests().Last();
			StringAssert.Contains(recordedRequest.PathAndQuery,"Limit=5");
			Assert.AreEqual("{\"IncludeText\":true,\"Settings\":{\"Channels\":[\"Text\"]}}",recordedRequest.Body);
			Assert.AreNotEqual("",recordedRequest.GetHeader("Idempotency-Key"));
			WorkflowPreview workflowPreviewMore=workflowHarness.Api.PreviewJob(1,null,true,5);
			Assert.AreEqual(2,workflowPreviewMore.Items.Count);
			Assert.IsNull(workflowPreviewMore.Next);
			Assert.IsFalse(workflowHarness.Server.GetRequests().Any(x => x.Host.Contains("elsewhere")),"Next is never followed");
			WorkflowGrid workflowGrid=WorkflowView.GetPreview(workflowPreview.Items,_workflowTime,new Dictionary<long,string> { { 1,"Reminder text" } });
			Assert.AreEqual("Send",workflowGrid.ListRows[0].ListCells[5]);
			Assert.AreEqual("Skip",workflowGrid.ListRows[3].ListCells[5]);
			Assert.AreEqual("No text consent",workflowGrid.ListRows[3].ListCells[6]);
			WorkflowRun workflowRun=workflowHarness.Api.RunJob(1,"After the template change");
			Assert.AreEqual("Queued",workflowRun.State);
			Assert.AreEqual("After the template change",workflowRun.Note);
			ApiException apiException=Assert.Throws<ApiException>(() => workflowHarness.Api.RunJob(2,""));
			Assert.AreEqual(409,apiException.Status);
			StringAssert.Contains(WorkflowView.GetMessage(apiException,"job"),"turn it on first");
		}

		[TestMethod]
		public void Jobs_AddOnlyWhereTheTypeAllowsIt_AndDeleteReadsTheJobFirst() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			List<WorkflowJob> listJobs=workflowHarness.Api.ListJobs().Items;
			List<WorkflowJobType> listJobTypes=workflowHarness.Api.ListJobTypes().Items;
			Assert.IsFalse(WorkflowView.CanAdd(listJobTypes.Single(x => x.JobType=="StaffList"),listJobs),"one allowed, one there");
			Assert.IsTrue(WorkflowView.CanAdd(listJobTypes.Single(x => x.JobType=="AppointmentReminder"),listJobs));
			WorkflowGrid workflowGrid=WorkflowView.GetJobTypes(listJobTypes,listJobs);
			Assert.IsTrue(workflowGrid.ListRows.Single(x => ((WorkflowJobType)x.Tag!).JobType=="StaffList").IsDanger);
			workflowHarness.Api.DeleteJob(3);
			Assert.AreEqual(2,workflowHarness.Api.ListJobs().Items.Count);
			Assert.AreEqual("",workflowHarness.ETags.Get("workflow/jobs/3"),"forgotten");
		}

		[TestMethod]
		public void Templates_EditWithETag_Preview_AndAnUnknownVariableIsAFieldError() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			Assert.AreEqual(2,workflowHarness.Api.ListTemplates().Items.Count);
			WorkflowTemplate workflowTemplate=workflowHarness.Api.GetTemplate(1);
			WorkflowTemplate workflowTemplateUpdated=workflowHarness.Api.UpdateTemplate(1,new JsonObject { ["Body"]="Hello {PatientFirstName}." });
			Assert.AreEqual("Hello {PatientFirstName}.",workflowTemplateUpdated.Body);
			WorkflowTemplatePreview workflowTemplatePreview=workflowHarness.Api.PreviewTemplate(1,null,"See you soon, {PatientFirstName}.",null);
			Assert.AreEqual("See you soon, Alex.",workflowTemplatePreview.Body);
			WorkflowForm workflowForm=new WorkflowForm(WorkflowSchemas.GetTemplate(isNew:true),null,_workflowTime);
			ApiException apiException=Assert.Throws<ApiException>(() => workflowHarness.Api.CreateTemplate(new JsonObject { ["Channel"]="Text",
				["Body"]="Hi {Unknown}" }));
			StringAssert.Contains(WorkflowView.GetMessage(apiException,"template",workflowForm),"Text: {Unknown} is not a variable of this template.");
			Assert.AreEqual(WorkflowReferenceKind.Job,workflowForm.GetField("JobNum")!.ReferenceKind);
			workflowHarness.Api.DeleteTemplate(2);
			Assert.AreEqual(1,workflowHarness.Api.ListTemplates().Items.Count);
		}

		///<summary>API-SET-1: the Alert task section from the settings catalog (part Workflow), drawn as the window's schema form: only the keys changed
		///are sent, a cleared task list as an explicit null, with the values' ETag; 412 in staff words.</summary>
		[TestMethod]
		public void Settings_FromTheCatalog_AsAForm_OnlyTheKeysChangedSent_And412() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			ApiSettingsSection apiSettingsSection=workflowHarness.Api.GetSettings();
			ApiSettingsEditor apiSettingsEditor=ApiSettingsEditor.FromSection(apiSettingsSection,ApiSettingReferences.None);
			WorkflowSettingsCatalog workflowSettingsCatalog=new WorkflowSettingsCatalog(apiSettingsEditor,apiSettingsSection.DateTimeModified,x => true);
			Assert.IsTrue(workflowSettingsCatalog.CanEdit);
			WorkflowForm workflowForm=new WorkflowForm(workflowSettingsCatalog.Schema,workflowSettingsCatalog.Value,_workflowTime);
			Assert.IsTrue(workflowForm.GetField("DateTimeModified")!.IsReadOnly);
			WorkflowField workflowFieldTaskList=workflowForm.GetField("TaskListNum")!;
			Assert.AreEqual(WorkflowReferenceKind.TaskList,workflowFieldTaskList.ReferenceKind,"x-opms-reference names the picker.");
			Assert.AreEqual(WorkflowReferenceKind.User,workflowForm.GetField("ActsAsUserNum")!.ReferenceKind);
			Assert.AreEqual(WorkflowReferenceKind.TaskPriority,workflowForm.GetField("PriorityDefNum")!.ReferenceKind);
			Assert.AreEqual("4",workflowFieldTaskList.Text);
			workflowFieldTaskList.Text="";
			workflowFieldTaskList.IsChanged=true;
			Assert.IsTrue(workflowSettingsCatalog.TryGetChanges(workflowForm,out JsonObject jsonObjectChanges,out _));
			Assert.AreEqual("{\"Workflow.AlertTask.TaskListNum\":null}",jsonObjectChanges.ToJsonString(),"only the key changed, cleared as an explicit null");
			workflowHarness.Api.UpdateSettings(jsonObjectChanges,apiSettingsSection.Entries);
			Assert.AreEqual("{\"Values\":{\"Workflow.AlertTask.TaskListNum\":null}}",workflowHarness.Server.Settings.BodyLast);
			Assert.AreEqual(7,workflowHarness.Server.Settings.GetValue("Workflow","Workflow.ActsAsUserNum")!.GetValue<long>(),"not sent, not touched");
			Assert.IsNull(workflowHarness.Server.Settings.GetValue("Workflow","Workflow.AlertTask.TaskListNum"));
			workflowHarness.Server.Settings.ChangeElsewhere("Workflow");
			ApiPreconditionFailedException apiPreconditionFailedException=Assert.Throws<ApiPreconditionFailedException>(
				() => workflowHarness.Api.UpdateSettings(jsonObjectChanges,apiSettingsSection.Entries));
			Assert.AreEqual(ApiSettingsClient.MessageChanged,apiPreconditionFailedException.Message);
		}

		///<summary>API-SET-1: each entry's permission decides whether its field can be changed; the form says which permission it needs.</summary>
		[TestMethod]
		public void Settings_FieldWithoutItsPermission_ReadOnly_WithTheReason() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			ApiSettingsSection apiSettingsSection=workflowHarness.Api.GetSettings();
			ApiSettingsEditor apiSettingsEditor=ApiSettingsEditor.FromSection(apiSettingsSection,ApiSettingReferences.None);
			WorkflowSettingsCatalog workflowSettingsCatalog=new WorkflowSettingsCatalog(apiSettingsEditor,apiSettingsSection.DateTimeModified,x => false);
			Assert.IsFalse(workflowSettingsCatalog.CanEdit);
			JsonObject jsonObjectField=(JsonObject)workflowSettingsCatalog.Schema["properties"]!["Delay"]!;
			Assert.IsTrue(jsonObjectField["readOnly"]!.GetValue<bool>());
			Assert.AreEqual("Changing it needs the permission Workflow Setup.",jsonObjectField["description"]!.GetValue<string>());
		}

		[TestMethod]
		public void Calendar_PerClinic_HasItsOwnETag_AndQuietHoursAreRows() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			JsonObject jsonObjectPractice=workflowHarness.Api.GetCalendar(null);
			workflowHarness.Api.GetCalendar(2);
			Assert.AreEqual("\"s-calendar-1\"",workflowHarness.ETags.Get("workflow/calendar"));
			Assert.AreEqual("\"s-calendar?ClinicNum=2-1\"",workflowHarness.ETags.Get("workflow/calendar?ClinicNum=2"));
			WorkflowForm workflowForm=new WorkflowForm(WorkflowForm.ParseSchema(WorkflowSchemas.Calendar),jsonObjectPractice,_workflowTime);
			WorkflowField workflowFieldQuiet=workflowForm.GetField("QuietHours")!;
			Assert.AreEqual(WorkflowFieldKind.Rows,workflowFieldQuiet.Kind);
			Assert.AreEqual(7,workflowFieldQuiet.ListRows.Count);
			WorkflowForm workflowFormRow=new WorkflowForm(workflowFieldQuiet.ItemSchema!,workflowFieldQuiet.ListRows[0],_workflowTime,1);
			Assert.AreEqual(WorkflowFieldKind.TimeOfDay,workflowFormRow.GetField("Start")!.Kind);
			Assert.AreEqual("20:00",workflowFormRow.GetField("Start")!.Text);
			workflowFormRow.GetField("Start")!.Text="21:30";
			workflowFormRow.GetField("Start")!.IsChanged=true;
			Assert.IsTrue(workflowFormRow.TryBuild(out JsonObject jsonObjectRow,out _));
			workflowFieldQuiet.ListRows[0]=jsonObjectRow;
			workflowFieldQuiet.IsChanged=true;
			Assert.AreEqual(WorkflowFieldKind.TextList,workflowForm.GetField("QuietDates")!.Kind);
			Assert.IsTrue(workflowForm.TryBuildChanges(out JsonObject jsonObjectChanges,out _));
			CollectionAssert.AreEqual(new[] { "QuietHours" },jsonObjectChanges.Select(x => x.Key).ToList());
			workflowHarness.Api.UpdateCalendar(2,jsonObjectChanges);
			RecordedRequest recordedRequest=workflowHarness.Server.GetRequests().Last();
			StringAssert.Contains(recordedRequest.PathAndQuery,"ClinicNum=2");
			Assert.AreEqual("\"s-calendar?ClinicNum=2-1\"",recordedRequest.GetHeader("If-Match"),"the clinic's own ETag");
			Assert.AreEqual("21:30",workflowHarness.Server.Workflow.GetSingletonStored("calendar?ClinicNum=2")["QuietHours"]![0]!["Start"]!.GetValue<string>());
			Assert.AreEqual("20:00",workflowHarness.Server.Workflow.GetSingletonStored("calendar")["QuietHours"]![0]!["Start"]!.GetValue<string>(),"the practice's untouched");
		}

		[TestMethod]
		public void Sending_TheGlobalSwitchOff_SendsEnabledAndTheReason() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			WorkflowForm workflowForm=new WorkflowForm(WorkflowForm.ParseSchema(WorkflowSchemas.Sending),workflowHarness.Api.GetSending(),_workflowTime);
			Assert.AreEqual("+15555550142"+Environment.NewLine+"test@example.com",workflowForm.GetField("TestRecipients")!.Text);
			workflowForm.GetField("Enabled")!.IsChecked=false;
			workflowForm.GetField("Enabled")!.IsChanged=true;
			workflowForm.GetField("Reason")!.Text="Provider outage";
			workflowForm.GetField("Reason")!.IsChanged=true;
			Assert.IsTrue(workflowForm.TryBuildChanges(out JsonObject jsonObjectChanges,out _));
			workflowHarness.Api.UpdateSending(jsonObjectChanges);
			Assert.AreEqual("{\"Enabled\":false,\"Reason\":\"Provider outage\"}",workflowHarness.Server.GetRequests().Last().Body);
		}

		[TestMethod]
		public void Settings_APartNotServed_SaysSo_AndTheOthersShow() {
			using WorkflowHarness workflowHarness=new WorkflowHarness(null,"getWorkflowSending","updateWorkflowSending");
			WorkflowAccess workflowAccess=workflowHarness.Access(EnumPermType.WorkflowSetup);
			Assert.IsTrue(workflowAccess.IsSettingsShown);
			Assert.IsFalse(workflowAccess.IsSendingServed);
			WorkflowSettingsData workflowSettingsData=new WorkflowLoader(workflowHarness.Api,workflowAccess).LoadSettings(null);
			Assert.IsNull(workflowSettingsData.Sending);
			Assert.AreEqual(WorkflowSettingsData.LineNotOffered,workflowSettingsData.ProblemSending);
			Assert.IsNotNull(workflowSettingsData.Calendar);
			Assert.IsNotNull(workflowSettingsData.Settings);
			Assert.IsFalse(workflowHarness.Server.GetRequests().Any(x => x.PathAndQuery.Contains("/sending")),"not asked");
		}

		[TestMethod]
		public void Runs_ItemsOnePageAtATime_ARepeatedRowDropped_AndCancel() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			workflowHarness.Server.Workflow.IsItemsRepeated=true;
			WorkflowLoader workflowLoader=new WorkflowLoader(workflowHarness.Api,workflowHarness.Access(EnumPermType.WorkflowSetup));
			WorkflowListData<WorkflowRunItem> workflowListData=workflowLoader.LoadRunItems(1,0);
			Assert.AreEqual(100,workflowListData.ListItems.Count,"one page");
			Assert.IsTrue(workflowListData.IsMore);
			WorkflowListData<WorkflowRunItem> workflowListDataMore=workflowLoader.LoadRunItems(1,workflowListData.OffsetNext,workflowListData.HashSetKeys);
			Assert.AreEqual(50,workflowListDataMore.ListItems.Count,"the row the list moved back is not shown twice");
			Assert.IsFalse(workflowListDataMore.ListItems.Any(x => x.RunItemNum==100));
			Assert.AreEqual(151,workflowListDataMore.OffsetNext,"the offset counts what the server sent");
			WorkflowGrid workflowGrid=WorkflowView.GetItems(workflowListData.ListItems,_workflowTime,x => "Patient "+x,withJob:false);
			Assert.IsTrue(workflowGrid.ListRows[3].IsDanger,"failed");
			Assert.AreEqual("Provider rejected",workflowGrid.ListRows[3].ListCells[6]);
			List<WorkflowRun> listRuns=workflowHarness.Api.ListRuns(null).Items;
			Assert.IsTrue(WorkflowView.CanCancel(listRuns[0]));
			Assert.IsFalse(WorkflowView.CanCancel(listRuns[1]));
			Assert.AreEqual("Cancelled",workflowHarness.Api.CancelRun(listRuns[0].RunNum).State);
			Assert.AreEqual(409,Assert.Throws<ApiException>(() => workflowHarness.Api.CancelRun(listRuns[1].RunNum)).Status);
			Assert.AreEqual("9 sent, 3 skipped",WorkflowView.GetCounts(listRuns[1].Counts));
		}

		[TestMethod]
		public void History_OfOnePatient() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			WorkflowPage<WorkflowRunItem> workflowPage=workflowHarness.Api.ListHistory(101,0);
			Assert.AreEqual(30,workflowPage.Items.Count);
			Assert.IsTrue(workflowPage.Items.All(x => x.PatNum==101));
			StringAssert.Contains(workflowHarness.Server.GetRequests().Last().PathAndQuery,"PatNum=101");
		}

		[TestMethod]
		public void Alerts_OpenAndAcknowledged_AcknowledgeResolve_AndTheCount() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			List<WorkflowAlert> listAlerts=workflowHarness.Api.ListAlerts().Items;
			Assert.AreEqual(2,listAlerts.Count);
			Assert.AreEqual("Open",listAlerts[0].State,"open ones first");
			Assert.AreEqual(1,workflowHarness.Api.CountOpenAlerts(out bool isMore));
			Assert.IsFalse(isMore);
			StringAssert.Contains(workflowHarness.Server.GetRequests().Last().PathAndQuery,"State=Open");
			Assert.AreEqual("Acknowledged",workflowHarness.Api.AcknowledgeAlert(1,"Chose another task list.").State);
			Assert.AreEqual(0,workflowHarness.Api.CountOpenAlerts(out _));
			Assert.AreEqual("Resolved",workflowHarness.Api.ResolveAlert(1,"").State);
			Assert.AreEqual("{}",workflowHarness.Server.GetRequests().Last().Body,"an empty note is not sent");
			Assert.AreEqual(1,workflowHarness.Api.ListAlerts().Items.Count);
			string detail=WorkflowView.GetAlertDetail(listAlerts[1],_workflowTime,x => "user"+x);
			StringAssert.Contains(detail,"by user7: Called the provider.");
			for(int i=0;i<120;i++) {
				workflowHarness.Server.Workflow.ListAlerts.Add(new WorkflowAlert { AlertNum=100+i,Kind="JobFailed",Severity="Error",State="Open",Title="Failed",
					Occurrences=1,DateTimeRaised=DateTimeOffset.UtcNow });
			}
			Assert.AreEqual(100,workflowHarness.Api.CountOpenAlerts(out isMore));
			Assert.IsTrue(isMore);
			//ALERTS-ONE (consistency-fixes.md, section 4): the toolbar's Workflow alerts (n) is gone; the count is part of Alerts (n) (AlertListTests).
			Assert.AreEqual(" (99+)",AlertList.GetMenuText(0,new WorkflowAlertStatus(WorkflowAlertMonitorState.Counted,100,true,"")).Suffix);
			Assert.AreEqual(" (3)",AlertList.GetMenuText(0,new WorkflowAlertStatus(WorkflowAlertMonitorState.Counted,3,false,"")).Suffix);
			Assert.AreEqual(" (0?)",AlertList.GetMenuText(0,new WorkflowAlertStatus(WorkflowAlertMonitorState.Failed,0,false,"x")).Suffix);
		}

		[TestMethod]
		public void Access_TabsAndButtons_ForEachUser_AndNothingWithoutTheWorkflowPart() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			WorkflowAccess workflowAccessNone=workflowHarness.Access();
			Assert.IsTrue(workflowAccessNone.IsWorkflowShown,"everyone sees the alerts");
			Assert.IsTrue(workflowAccessNone.IsAlertsShown);
			Assert.IsTrue(workflowAccessNone.IsSettingsShown,"everyone may read the settings");
			Assert.IsFalse(workflowAccessNone.CanEditSettings);
			Assert.IsFalse(workflowAccessNone.CanActOnAlerts,"Workflow Setup acknowledges");
			Assert.IsFalse(workflowAccessNone.IsJobsShown);
			Assert.IsFalse(workflowAccessNone.IsRunsShown);
			Assert.IsFalse(workflowAccessNone.IsHistoryShown);
			Assert.IsFalse(workflowAccessNone.IsTemplatesShown);
			WorkflowAccess workflowAccessFamily=workflowHarness.Access(EnumPermType.FamilyModule);
			Assert.IsTrue(workflowAccessFamily.IsHistoryShown,"any one of x-permission");
			WorkflowAccess workflowAccessEmail=workflowHarness.Access(EnumPermType.EmailSend);
			Assert.IsTrue(workflowAccessEmail.IsTemplatesShown);
			Assert.IsFalse(workflowAccessEmail.CanEditTemplates);
			Assert.IsTrue(workflowAccessEmail.CanPreviewTemplates);
			WorkflowAccess workflowAccessSetup=workflowHarness.Access(EnumPermType.WorkflowSetup);
			Assert.IsTrue(workflowAccessSetup.CanEditJobs && workflowAccessSetup.CanRunJobs && workflowAccessSetup.CanPreviewJobs && workflowAccessSetup.CanCancelRuns
				&& workflowAccessSetup.CanActOnAlerts && workflowAccessSetup.CanEditSending && workflowAccessSetup.IsHistoryShown);
			Assert.IsFalse(workflowAccessSetup.IsSecurityAdmin);
			Assert.IsTrue(workflowHarness.Access(EnumPermType.SecurityAdmin).IsSecurityAdmin);
			Assert.IsFalse(WorkflowAccess.TryGetPermission("workflowsetup",out _),"exact names only");
			Assert.IsFalse(WorkflowAccess.TryGetPermission("NotAPermission",out _));
			Assert.IsFalse(new WorkflowAccess(new HashSet<string>(),x => true).IsWorkflowShown,"no workflow part: nothing");
			SystemCapabilities systemCapabilities=FakeApiServer.MakeCapabilities();
			Assert.IsFalse(WorkflowAccess.FromCapabilities(systemCapabilities,x => true).IsWorkflowShown);
		}

		[TestMethod]
		public void Forbidden_IsTheOperationsPermission() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			workflowHarness.Server.Workflow.HashSetForbidden.Add("listWorkflowJobs");
			ApiForbiddenException apiForbiddenException=Assert.Throws<ApiForbiddenException>(() => workflowHarness.Api.ListJobs());
			Assert.AreEqual("Not authorized for Workflow Setup.",apiForbiddenException.Message);
		}

		[TestMethod]
		public void Log_HasNoPatientData() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			workflowHarness.Api.ListHistory(101,0);
			workflowHarness.Api.PreviewJob(1,null,true,0);
			workflowHarness.Server.Workflow.HashSetForbidden.Add("listWorkflowRunItems");
			Assert.Throws<ApiForbiddenException>(() => workflowHarness.Api.ListRunItems(1,0));
			Assert.IsTrue(workflowHarness.ListLog.Count>0);
			Assert.IsFalse(workflowHarness.ListLog.Any(x => x.Contains("Example") || x.Contains("555") || x.Contains("PatNum") || x.Contains("/workflow")),
				string.Join(" | ",workflowHarness.ListLog));
		}
	}
}
