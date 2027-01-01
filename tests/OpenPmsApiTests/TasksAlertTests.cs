// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, section 11): alerts, their categories and subscriptions, staff messages and the maintenance checks through the OpenPMS
// API; an alert never stops the work that raises it; the writers no save uses stop. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TasksArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class TasksAlertTests {
		private TasksKit _kit=null!;
		private readonly IReadOnlyList<TimeSpan> _arrayTimesWere=AlertSaves.ArrayTimesRaiseAgain;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			_kit.Api.Serve(ApiOperations.CreateAlertItem,call => new JsonObject { ["AlertItemNum"]=_kit.Api.NextKey(),["Type"]=call.Body["Type"]!.DeepClone() });
		}

		[TestCleanup]
		public void TestCleanup() {
			AlertSaves.ArrayTimesRaiseAgain=_arrayTimesWere;
			_kit.Dispose();
		}

		private static B.AlertItem NewAlert() {
			return new B.AlertItem { ClinicNum=-1,Description="Procedure Note Changed for PatNum: 5",Type=B.AlertType.SignatureCleared,Severity=B.SeverityType.Low,
				Actions=B.ActionType.MarkAsRead|B.ActionType.Delete,UserNum=8 };
		}

		#region Alerts
		[TestMethod]
		public void AnAlert_IsRaisedWithEveryField() {
			B.AlertItem alertItem=NewAlert();
			Assert.AreEqual(901,B.AlertItems.Insert(alertItem));
			_kit.AssertBody("{'ClinicNum':-1,'Description':'Procedure Note Changed for PatNum: 5','Type':'SignatureCleared','Severity':'Low','Actions':['MarkAsRead','Delete'],"
				+"'FormToOpen':'None','ItemValue':'','UserNum':8}");
		}

		[TestMethod]
		public void AnAlertTheApiRefuses_StopsNothing_AndOneWithoutAnAnswerIsRaisedOnceLater() {
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"validation_failed","No");
			Assert.AreEqual(0,B.AlertItems.Insert(NewAlert()));
			Assert.IsFalse(_kit.ListLog.Exists(x => x.Contains("PatNum")));
			_kit.TakeRequests();
			AlertSaves.ArrayTimesRaiseAgain=new[] { TimeSpan.FromMilliseconds(1),TimeSpan.FromMilliseconds(1) };
			_kit.Api.CountAnswersToLose=2;
			B.AlertItem alertItem=NewAlert();
			B.AlertItems.Insert(alertItem);
			Assert.IsTrue(System.Threading.SpinWait.SpinUntil(() => alertItem.AlertItemNum!=0,TimeSpan.FromSeconds(20)));
			Assert.AreEqual(901,alertItem.AlertItemNum,"carried out once");
		}

		[TestMethod]
		public void AlertsReadAndDeleted_AreOneCall() {
			_kit.Api.Serve(ApiOperations.MarkAlertItemsRead,call => null);
			_kit.Api.Serve(ApiOperations.DeleteAlertItems,call => null);
			AlertSaves.MarkRead(new List<long> { 5,6,5 });
			_kit.AssertBody("{'AlertItemNums':[5,6]}");
			B.AlertItems.Delete(new List<long> { 5,6 });
			_kit.AssertRequests("POST /alertitems/MarkRead","POST /alertitems/DeleteMany");
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"not_deletable","No");
			Assert.ThrowsExactly<ApiException>(() => B.AlertItems.Delete(new List<long> { 5 }));
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"not_deletable","No");
			AlertSaves.DeleteBeside(new List<long> { 5 });//an appointment's save goes on
		}
		#endregion Alerts

		#region Categories, subscriptions
		[TestMethod]
		public void ACategory_IsSavedWithTheTypesItWasShownWith() {
			void StoreCategory(string description) {
				_kit.Api.Documents["/alertcategories/5"]=new JsonObject { ["AlertCategoryNum"]=5,["Description"]=description,["InternalName"]="",["IsHQCategory"]=false };
			}
			StoreCategory("Clinical");
			_kit.Api.Serve(ApiOperations.SaveAlertCategory,call => _kit.Api.Documents["/alertcategories/5"].DeepClone(),call => "/alertcategories/5");
			_kit.Api.Serve(ApiOperations.CopyAlertCategory,call => _kit.Api.Documents["/alertcategories/5"].DeepClone());
			_kit.Api.Serve(ApiOperations.DeleteAlertCategory,call => null,call => "/alertcategories/5");
			B.AlertCategory alertCategory=new B.AlertCategory { AlertCategoryNum=5,Description="Clinical notes" };
			AlertSaves.SaveCategory(alertCategory,"Clinical",new List<B.AlertType> { B.AlertType.SignatureCleared },new List<B.AlertType> { B.AlertType.Generic });
			_kit.AssertBody("{'Description':'Clinical notes','AlertTypes':['SignatureCleared'],'ShownAlertTypes':['Generic']}");
			_kit.TakeRequests();
			AlertSaves.CopyCategory(new object(),5);
			AlertSaves.DeleteCategory(5);
			_kit.AssertRequests("POST /alertcategories/5/Copy","GET /alertcategories/5","DELETE /alertcategories/5");
			StoreCategory("Theirs");
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => AlertSaves.SaveCategory(alertCategory,"Clinical",new List<B.AlertType>(),new List<B.AlertType>()));
			_kit.AssertRequests("GET /alertcategories/5");
		}

		///<summary>Alert types that nothing raises any more are not listed; a category that has one keeps it when it is saved, and an alert of such a type that is still stored is listed in the
		///Alerts window.</summary>
		[TestMethod]
		public void AnAlertTypeThatNothingRaises_IsNotListed_AndStaysInItsCategory() {
			B.AlertCategory alertCategory=new B.AlertCategory { AlertCategoryNum=5,Description="Front desk",InternalName="" };
			_kit.Api.Documents["/alertcategories/5"]=new JsonObject { ["AlertCategoryNum"]=5,["Description"]="Front desk",["InternalName"]="",["IsHQCategory"]=false };
			_kit.Api.Serve(ApiOperations.SaveAlertCategory,call => _kit.Api.Documents["/alertcategories/5"].DeepClone(),call => "/alertcategories/5");
			ListsStandIn listsStandIn=new ListsStandIn();
			listsStandIn.Add(nameof(B.AlertCategoryLinks),false,"alertcategorylink.*");
			listsStandIn.Set(nameof(B.AlertCategoryLinks),new B.AlertCategoryLink(5,B.AlertType.CallbackRequested) { AlertCategoryLinkNum=1 },
				new B.AlertCategoryLink(5,B.AlertType.Generic) { AlertCategoryLinkNum=2 });
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData;
			ApiLists.ListsOverride=new ListsInMemory(listsStandIn,() => null);
			try {
				ApiLists.ListsOverride.Use(nameof(B.AlertCategoryLinks),isAnew:true);
				WindowRig.Run(() => {
					FrmAlertCategoryEdit frmAlertCategoryEdit=new FrmAlertCategoryEdit(alertCategory);
					WindowRig.Call(frmAlertCategoryEdit,"FrmAlertCategoryEdit_Load");
					List<B.AlertType> listAlertTypesShown=WindowRig.Get<List<B.AlertType>>(frmAlertCategoryEdit,"_listAlertTypesShown");
					WpfControls.UI.ListBox listBoxAlertTypes=WindowRig.Get<WpfControls.UI.ListBox>(frmAlertCategoryEdit,"listBoxAlertTypes");
					Assert.AreEqual(listAlertTypesShown.Count,listBoxAlertTypes.Items.Count);
					CollectionAssert.DoesNotContain(listAlertTypesShown,B.AlertType.CallbackRequested);
					listBoxAlertTypes.SetSelected(listAlertTypesShown.IndexOf(B.AlertType.Generic),false);
					listBoxAlertTypes.SetSelected(listAlertTypesShown.IndexOf(B.AlertType.Pearl),true);
					_kit.TakeRequests();
					WindowRig.Call(frmAlertCategoryEdit,"butSave_Click");
				});
				_kit.AssertBody("{'Description':'Front desk','AlertTypes':['Pearl','CallbackRequested'],'ShownAlertTypes':['CallbackRequested','Generic']}");
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
				ApiLists.ListsOverride=null;
				OpenPmsDentalBusiness.AlertCategoryLinks.ClearCache();//the other tests have none
			}
			B.AlertItem alertItem=new B.AlertItem { AlertItemNum=7,Type=B.AlertType.CallbackRequested,Description="PatNum: 12" };
			Assert.AreSame(alertItem,B.AlertLines.Make(new List<B.AlertItem> { alertItem },new List<long>(),8).Items.Single());
		}

		///<summary>Setup, Users and Security, Alert Categories: no answer came, and Copy is pressed again: the same key goes, so there is one copy. After an answer the next press is another copy.</summary>
		[TestMethod]
		public void CopyPressedAgainAfterALostAnswer_IsTheSameCopy() {
			OpenPmsDentalBusiness.AlertCategories.FillCacheFromTable(OpenPmsDentalBusiness.Crud.AlertCategoryCrud.ListToTable(new List<B.AlertCategory> {
				new B.AlertCategory { AlertCategoryNum=5,Description="Clinical",InternalName="Clinical",IsHQCategory=true } },"AlertCategory"));
			_kit.Api.Serve(ApiOperations.CopyAlertCategory,call => new JsonObject { ["AlertCategoryNum"]=_kit.Api.NextKey(),["Description"]="Clinical(Copy)",["InternalName"]="",["IsHQCategory"]=false });
			try {
				WindowRig.Run(() => {
					using FormAlertCategorySetup formAlertCategorySetup=new FormAlertCategorySetup();
					void PressCopy() {
						WindowRig.Get<OpenPmsDental.UI.GridOD>(formAlertCategorySetup,"gridInternal").SetSelected(0,true);
						WindowRig.Call(formAlertCategorySetup,"butCopy_Click");
					}
					WindowRig.Call(formAlertCategorySetup,"FormAlertCategorySetup_Load");
					_kit.Server.ClearRequests();
					_kit.Api.CountAnswersToLose=10;
					PressCopy();
					Assert.AreEqual(1,_kit.ListShown.Count,"staff are told that no answer came");
					_kit.Api.CountAnswersToLose=0;
					PressCopy();
					List<string> listKeys=_kit.Server.GetRequests().Select(x => x.GetHeader("Idempotency-Key")).ToList();
					Assert.IsTrue(listKeys.Count>1);
					Assert.AreEqual(1,listKeys.Distinct().Count(),"one copy, however often it was sent");
					PressCopy();
					Assert.AreNotEqual(listKeys[0],_kit.Server.GetRequests().Last().GetHeader("Idempotency-Key"),"another copy");
				});
			}
			finally {
				OpenPmsDentalBusiness.AlertCategories.ClearCache();//the other tests have none
			}
		}

		[TestMethod]
		public void AUsersSubscriptions_AreReplaced_AndARefusalNeverUndoesANewUser() {
			_kit.Api.Serve(ApiOperations.ReplaceAlertSubs,call => new JsonObject { ["Items"]=new JsonArray(),["Next"]=null,["ServerDateTime"]="2026-03-04T09:30:00-08:00" });
			CollectionAssert.AreEqual(new List<long> { 1,3 },AlertSaves.AddHiddenClinics(new List<long> { 1 },new List<OpenPmsDentalBusiness.AlertSub> { new OpenPmsDentalBusiness.AlertSub(9,1,5),new OpenPmsDentalBusiness.AlertSub(9,3,5),new OpenPmsDentalBusiness.AlertSub(9,0,5),
				new OpenPmsDentalBusiness.AlertSub(9,-1,5) },x => x!=3),"A hidden clinic stays with the user.");
			AlertSaves.ReplaceSubs(9,new List<long> { 5,6,5 },new List<long> { -1 },new List<long> { 71 });
			JsonObject body=_kit.GetBody();
			CollectionAssert.AreEqual(new long[] { 5,6 },body["AlertCategoryNums"]!.AsArray().Select(x => (long)x!).ToArray());
			CollectionAssert.AreEqual(new long[] { 71 },body["AlertSubNums"]!.AsArray().Select(x => (long)x!).ToArray());
			Assert.IsNull(body["ClinicNums"],"a practice without clinics");
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"changed","No");
			AlertSaves.CopySubs(9,new List<B.AlertSub> { new B.AlertSub(9,0,5) });
			_kit.TakeRequests();
			AlertSaves.CopySubs(9,new List<B.AlertSub>());
			_kit.AssertRequests();
		}
		#endregion Categories, subscriptions

		#region Staff messages, maintenance
		[TestMethod]
		public void StaffMessages_AreSentAndAcknowledged() {
			_kit.Api.Serve(ApiOperations.CreateSigMessage,call => new JsonObject { ["SigMessageNum"]=_kit.Api.NextKey(),["MessageDateTime"]="2026-03-04T09:30:00-08:00" });
			_kit.Api.Serve(ApiOperations.AckSigMessages,call => new JsonObject { ["Items"]=new JsonArray(call.Body["SigMessageNums"]!.AsArray().Select(x => (JsonNode)new JsonObject {
				["SigMessageNum"]=(long)x!,["AckDateTime"]="2026-03-04T09:31:00-08:00" }).ToArray()),["Next"]=null,["ServerDateTime"]="2026-03-04T09:31:00-08:00" });
			_kit.Api.Serve(ApiOperations.AckSigMessageButton,call => new JsonObject { ["Items"]=new JsonArray(),["Next"]=null,["ServerDateTime"]="2026-03-04T09:31:00-08:00" });
			B.SigMessage sigMessage=new B.SigMessage { SigText="Room 2 is ready",ToUser="Doctor",FromUser="Desk",SigElementDefNumUser=3 };
			Assert.AreEqual(901,B.SigMessages.Insert(sigMessage));
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("Room 2 is ready",(string?)body["SigText"]);
			Assert.AreEqual("Doctor",(string?)body["ToUser"]);
			Assert.AreEqual("Desk",(string?)body["FromUser"]);
			Assert.AreEqual(3,(long)body["SigElementDefNumUser"]!);
			Assert.AreEqual(2026,sigMessage.MessageDateTime.Year);
			B.SigMessages.AckSigMessage(sigMessage);
			_kit.AssertBody("{'SigMessageNums':[901]}");
			Assert.AreEqual(2026,sigMessage.AckDateTime.Year);
			B.SigMessages.AckButton(4,new DateTime(2026,3,4,9,32,0));
			Assert.AreEqual(3,(int)_kit.GetBody()["ButtonIndex"]!,"the API counts the lit buttons from 0, the program its rows from 1");
		}

		[TestMethod]
		public void TheMaintenanceChecks_FixThroughTheApi_AndSayARefusal() {
			_kit.Api.Serve(ApiOperations.RunTasksMaintenanceCheck,call => new JsonObject { ["Check"]=call.Body["Check"]!.DeepClone(),["Log"]="Fixed: 2\r\n",["Mode"]="Fix",["NumberFound"]=2 });
			foreach((string name,Func<bool,B.DbmMode,string> func) in new (string,Func<bool,B.DbmMode,string>)[] {
				("SignalInFuture",B.DatabaseMaintenances.SignalInFuture),("SigMessageInFuture",B.DatabaseMaintenances.SigMessageInFuture),
				("TaskListsAbandonedRepeating",B.DatabaseMaintenances.TaskListsAbandonedRepeating),("TaskListsWithCircularParentChild",B.DatabaseMaintenances.TaskListsWithCircularParentChild),
				("TasksCompletedWithInvalidFinishDateTime",B.DatabaseMaintenances.TasksCompletedWithInvalidFinishDateTime),
				("TaskSubscriptionsInvalid",B.DatabaseMaintenances.TaskSubscriptionsInvalid),("TaskUnreadsWithoutTasksAttached",B.DatabaseMaintenances.TaskUnreadsWithoutTasksAttached) }) {
				Assert.AreEqual("Fixed: 2\r\n",func(true,B.DbmMode.Fix),name);
				Assert.AreEqual(name,(string?)_kit.GetBody()["Check"]);
				Assert.AreEqual("Fix",(string?)_kit.GetBody()["Mode"]);
			}
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"forbidden","No");
			StringAssert.StartsWith(B.DatabaseMaintenances.SignalInFuture(false,B.DbmMode.Fix),"SignalInFuture: not fixed:");
		}

		///<summary>The checks and tools that write nearly every table: each routed area's part through its own operation, for a Fix alone.</summary>
		[TestMethod]
		public void TheChecksOverEveryTable_GoToEachRoutedArea() {
			ApiRouting.FuncIsRoutedOverride=x => x!=ApiArea.Claims && x!=ApiArea.Email;//e-mail: EmailApiTests
			Assert.AreEqual(0,WideMaintenance.GetAreas(B.DbmMode.Check).Count+WideMaintenance.GetAreas(B.DbmMode.Breakdown).Count,"they only read");
			List<WideArea> listWideAreas=WideMaintenance.GetAreas(B.DbmMode.Fix);
			CollectionAssert.AreEqual(new[] { ApiArea.Patients,ApiArea.Procedures,ApiArea.Appointments,ApiArea.Clinical,ApiArea.Images,ApiArea.Ledger,ApiArea.TasksCommlog,
				ApiArea.TimeClock,ApiArea.Accounting,ApiArea.Supplies,ApiArea.TreatmentPlans,ApiArea.SetupLists,ApiArea.Security },listWideAreas.Select(x => x.Area).ToArray());
			foreach(WideArea wideArea in listWideAreas) {
				_kit.Api.Serve(wideArea.Operation,call => new JsonObject { ["Check"]=call.Body["Check"]!.DeepClone(),["Mode"]="Fix",["Log"]="Fixed",["NumberFound"]=3 });
				List<string> listChecks=new List<string> { "DatesNoZeros" };
				if(new[] { "appointment","patient","procedurelog","payment","smstomobile","clockevent" }.Any(wideArea.HasTable)) {
					listChecks.Add("TablesWithClinicNumNegative");
				}
				if(wideArea.HasNotesCheck) {
					listChecks.Add("SpecialCharactersInNotes");
				}
				foreach(string checkName in listChecks) {
					WideFix wideFix=WideMaintenance.RunFix(wideArea,checkName);
					Assert.AreEqual("Fixed 3 False",wideFix.Log+" "+wideFix.NumberFixed+" "+wideFix.IsRefused);
					_kit.AssertBody("{'Check':'"+checkName+"','Mode':'Fix'}");
				}
				Assert.AreEqual(0,listWideAreas.Where(x => x!=wideArea).SelectMany(x => x.Tables).Intersect(wideArea.Tables).Count(),"no table twice");
			}
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"forbidden","No");
			WideFix wideFixRefused=WideMaintenance.RunFix(listWideAreas.Single(x => x.Area==ApiArea.TasksCommlog),"DatesNoZeros");
			Assert.IsTrue(wideFixRefused.IsRefused);
			StringAssert.StartsWith(wideFixRefused.Log,"DatesNoZeros (tasks, commlogs and alerts): not fixed:");
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.TasksCommlog || x==ApiArea.InsuranceSetup;
			Assert.AreEqual("True True False False False",string.Join(" ",new[] { "commlog","insplan","patient","definition","sheetfield" }.Select(WideMaintenance.IsColumnRouted)));
		}

		[TestMethod]
		public void TheToolsOverNotes_NameTheColumns() {
			_kit.Api.Serve(ApiOperations.CleanNotesWhiteSpace,call => new JsonObject { ["Mode"]="Fix",["NumberFound"]=2,["Log"]="",["Columns"]=new JsonArray(new JsonObject {
				["Column"]="commlog.Note",["Tabs"]=2,["Newlines"]=0,["Spaces"]=0,["Mixed"]=0,["RowsSigned"]=1,["RowsChanged"]=0 }) });
			WhiteSpaceResult whiteSpaceResult=WideMaintenance.CleanWhiteSpace(new List<string> { "commlog.Note" });
			_kit.AssertBody("{'Columns':['commlog.Note'],'Mode':'Fix'}");
			Assert.AreEqual("2 1",whiteSpaceResult.NumberFound+" "+whiteSpaceResult.Columns.Single().RowsSigned);
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"not_served","No");
			Assert.ThrowsExactly<ApiException>(() => WideMaintenance.CleanInvalidCharacters(new List<string> { "commlog.Note" }));
		}
		#endregion Staff messages, maintenance

		#region The whole area
		///<summary>Every operation a save of the area can call, so that a server without one is not used. What the screens read stands in ApiRouting.GetReadOperationIds once they are switched on.</summary>
		[TestMethod]
		public void TheServerMustListEveryOperationTheAreaCalls() {
			string folder=System.IO.Path.Combine(FrontDeskTests.FindRoot(),"OpenPmsDentalBusiness","Api","Tasks");
			List<string> listNames=System.IO.Directory.GetFiles(folder,"*.cs").Where(x => !x.EndsWith("TaskOperations.cs",StringComparison.Ordinal) && !x.EndsWith("Reads.cs",StringComparison.Ordinal)
					&& !x.EndsWith("Screen.cs",StringComparison.Ordinal) && !x.EndsWith("Follower.cs",StringComparison.Ordinal))
				.SelectMany(x => Regex.Matches(System.IO.File.ReadAllText(x),@"ApiOperations\.(\w+)").Select(y => y.Groups[1].Value)).Distinct().ToList();
			Assert.IsTrue(listNames.Count>30);
			foreach(string name in listNames) {
				CollectionAssert.Contains(TaskOperations.OperationIds.ToList(),char.ToLowerInvariant(name[0])+name.Substring(1));
			}
		}

		///<summary>Each would write the database beside the API: it stops and names itself.</summary>
		[TestMethod]
		public void AWriterNoSaveUses_Stops() {
			B.Task task=new B.Task { TaskNum=31,Descript="Example" };
			foreach((string name,Action action) in new (string,Action)[] {
				("Tasks.Insert",() => B.Tasks.Insert(task)),
				("Tasks.Update",() => B.Tasks.Update(task)),
				("Tasks.Update",() => B.Tasks.Update(task,task.Copy())),
				("Tasks.Delete",() => B.Tasks.Delete(31)),
				("AlertItems.Update",() => B.AlertItems.Update(new B.AlertItem())),
				("AlertItems.Sync",() => B.AlertItems.Sync(new List<B.AlertItem>(),new List<B.AlertItem>())),
				("AlertReads.Insert",() => B.AlertReads.Insert(new B.AlertRead(1,2))),
				("AlertSubs.Sync",() => B.AlertSubs.Sync(new List<B.AlertSub>(),new List<B.AlertSub>())),
				("AlertCategories.Update",() => B.AlertCategories.Update(new B.AlertCategory())),
				("AlertCategoryLinks.DeleteForCategory",() => B.AlertCategoryLinks.DeleteForCategory(1)),
				("SigMessages.Update",() => B.SigMessages.Update(new B.SigMessage())),
			}) {
				InvalidOperationException ex=Assert.ThrowsExactly<InvalidOperationException>(action,name);
				StringAssert.StartsWith(ex.Message,name+" ");
			}
			_kit.AssertRequests();
		}

		///<summary>Every public writer of the area's tables is routed or stops: a method of these classes that runs a write without asking first is a new way past the API.</summary>
		[TestMethod]
		public void EveryWriterOfTheAreasTables_AsksWhetherTheAreaIsRouted() {
			string folder=System.IO.Path.Combine(FrontDeskTests.FindRoot(),"OpenPmsDentalBusiness","Data Interface");
			int countWriters=0;
			foreach(string name in new[] { "Commlogs","Tasks","TaskNotes","TaskLists","TaskAttachments","TaskSubscriptions","TaskUnreads","TaskHists","TaskAncestors","AlertItems","AlertReads",
				"AlertSubs","AlertCategories","AlertCategoryLinks","SigMessages" })
			{
				string text=System.IO.File.ReadAllText(System.IO.Path.Combine(folder,name+".cs")).Replace("\r\n","\n");
				text=Regex.Replace(text,@"/\*.*?\*/","",RegexOptions.Singleline);
				foreach(string method in Regex.Split(text,@"\n(?=\t\t(?:public|private|internal) static )").Skip(1)) {
					if(method.TrimStart().StartsWith("private",StringComparison.Ordinal)) {//its public callers ask
						continue;
					}
					if(!Regex.IsMatch(method,@"Crud\.\w+Crud\.(Insert|InsertMany|Update|Delete|DeleteMany|Sync)\(|Db\.NonQ")) {
						continue;
					}
					countWriters++;
					Assert.IsTrue(Regex.IsMatch(method,@"TaskCalls\.(IsRouted|IsOn|CheckDirect)\("),name+": "+method.Split('\n')[0].Trim());
				}
			}
			Assert.IsTrue(countWriters>40,countWriters.ToString());
		}
		#endregion The whole area
	}
}
