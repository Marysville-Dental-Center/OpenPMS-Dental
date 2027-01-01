// The windows whose save compares what it changes with what is stored (docs/port-notes/LOST-CHANGES.md): their own steps, one after the other, never bring the question; somebody else's change beside the window's
// stays; and with the same changed by both the window stays open with what was typed. The practice is a scratch database, the records come from the stand-in of the API. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.StatementsArea;
using static OpenPmsApi.Tests.ListWindowRig;
using Crud=OpenPmsDentalBusiness.Crud;
using Patient=OpenPmsDentalBusiness.Patient;
using Reactivation=OpenPmsDentalBusiness.Reactivation;
using Recall=OpenPmsDentalBusiness.Recall;
using RecallTrigger=OpenPmsDentalBusiness.RecallTrigger;
using RecallType=OpenPmsDentalBusiness.RecallType;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ChangedElsewhereWindowTests {
		private const string STATEMENT="/statements/71";
		private const string RECALL="/recalls/72";
		private const string REACTIVATION="/reactivations/73";
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static Patient _patient=null!;
		private readonly List<string> _listAsked=new List<string>();
		private bool _isYes;

		private sealed class Rig:ListWindowRig {
			public Rig(ApiArea apiArea):base(_dbName,apiArea,isApi:true) {
			}

			public JsonObject this[string path] => Kit!.Api.Documents[path];

			///<summary>An update that changes the fields sent, and how often it was called.</summary>
			public List<string> ServeUpdate(ApiOperation apiOperation,string path,Action<JsonObject>? action=null) {
				List<string> listNames=new List<string>();
				Kit!.Api.Serve(apiOperation,call => {
					listNames.Add(string.Join(",",call.Body.Select(x => x.Key).OrderBy(x => x,StringComparer.Ordinal)));
					JsonObject jsonObject=Kit.Api.Documents[path].DeepClone().AsObject();
					foreach(KeyValuePair<string,JsonNode?> keyValuePair in call.Body.Where(x => jsonObject.ContainsKey(x.Key))) {
						jsonObject[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
					}
					action?.Invoke(jsonObject);
					Kit.Api.Documents[path]=jsonObject;
					return jsonObject.DeepClone();
				},apiOperation.RequiresIfMatch ? call => path : (Func<FakeSetupListsApi.Call,string>?)null);
				return listNames;
			}
		}

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsChangedElsewhere").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,true);
			Cache.Refresh(InvalidType.AllLocal);
			_patient=new Patient { LName="Alder",FName="Pat",PatStatus=PatientStatus.Patient };
			_patient.PatNum=Crud.PatientCrud.Insert(_patient);
			_patient.Guarantor=_patient.PatNum;
			Crud.PatientCrud.Update(_patient);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ChangedElsewhereL.FuncAskOverride=text => {
				_listAsked.Add(text);
				return _isYes;
			};
		}

		[TestCleanup]
		public void TestCleanup() {
			ChangedElsewhereL.FuncAskOverride=null;
			QueryMonitor.Monitor=null;
			SetupListsL.ActionShowOverride=null;
		}

		private static T Do<T>(object window,string method,params object[] arrayArgs) {
			return (T)window.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)!.Invoke(window,arrayArgs)!;
		}

		#region Statement
		private Rig MakeStatementRig(out List<string> listUpdates) {
			Rig rig=new Rig(ApiArea.Statements);
			rig.Kit!.Api.Documents[STATEMENT]=new JsonObject { ["StatementNum"]=71,["PatNum"]=_patient.PatNum,["SuperFamily"]=0,["DateSent"]="2026-12-01",["DateRangeFrom"]="2026-11-01",["DateRangeTo"]=null,
				["Note"]="Thank you",["NoteBold"]="",["Mode_"]="InPerson",["HidePayment"]=false,["SinglePatient"]=false,["Intermingled"]=true,["IsSent"]=false,["DocNum"]=null,["IsReceipt"]=false,["IsInvoice"]=false,
				["IsInvoiceCopy"]=false,["EmailSubject"]="",["EmailBody"]="",["StatementType"]="NotSet",["SmsSendStatus"]="DoNotSend",["LimitedCustomFamily"]="None",["ShowTransSinceBalZero"]=false,
				["IsServiceDateView"]=false,["BalTotal"]=10,["InsEst"]=0,["IsBalValid"]=true };
			rig.Practice.DictLists["/api/v1"+STATEMENT+"/Edit"]=x => {
				JsonObject jsonObjectStatement=rig[STATEMENT].DeepClone().AsObject();
				jsonObjectStatement["ETag"]="\"s1\"";
				return new JsonObject { ["Statement"]=jsonObjectStatement,["Patient"]=null,["Guarantor"]=new JsonObject { ["PatNum"]=_patient.PatNum,["SuperFamily"]=null,["HasSuperBilling"]=false },["SuperHead"]=null,
					["Document"]=null,["Covers"]=new JsonObject { ["PatNums"]=new JsonArray() } };
			};
			listUpdates=rig.ServeUpdate(ApiOperations.UpdateStatement,STATEMENT);
			rig.ServeUpdate(ApiOperations.CreateStatementDocument,STATEMENT,x => {
				x["DocNum"]=77;
				x["DateSent"]="2026-12-30";//the document's
			});
			rig.ServeUpdate(ApiOperations.DeleteStatementDocument,STATEMENT,x => x["DocNum"]=null);
			return rig;
		}

		private static FormStatementOptions MakeStatementWindow() {
			StatementEditAnswer statementEditAnswer=BillingReads.GetStatementEdit(71)!;
			return new FormStatementOptions(true) { StatementCur=statementEditAnswer.Statement,StatementEditAnswerCur=statementEditAnswer };
		}

		///<summary>Preview, print, e-mail and Save go through these saves, some twice, and the server gives the statement a document and its date in between.</summary>
		[TestMethod]
		public void TheStatementWindow_ItsOwnSteps_AreNoChangeOfSomebodyElse() {
			using Rig rig=MakeStatementRig(out List<string> listUpdates);
			List<string> listCommands=new List<string>();
			QueryMonitor.Monitor=new QueryMonitor { IsMonitoring=true };
			QueryMonitor.Monitor.Fired+=e => {
				if(e.Tag is DbQueryObj dbQueryObj) {
					lock(listCommands) {
						listCommands.Add(dbQueryObj.Command);
					}
				}
			};
			InWindow(MakeStatementWindow,"FormStatementOptions_Load",form => {
				Control textNote=WindowRig.Get<Control>(form,"textNote");
				Assert.IsTrue(Do<bool>(form,"SaveToDb"));
				Assert.AreEqual(0,listUpdates.Count,"Nothing was changed, so nothing is sent.");
				textNote.Text="First";
				WindowRig.Get<Control>(form,"textDate").Text=new DateTime(2026,12,15).ToShortDateString();
				Assert.IsTrue(Do<bool>(form,"SaveToDb"));
				Assert.AreEqual("DateSent,Note",listUpdates.Last());
				Assert.IsTrue(Do<bool>(form,"ArchiveThroughApi"));
				form.StatementCur.IsSent=true;
				Assert.IsTrue(Do<bool>(form,"SaveThroughApi"));
				Assert.AreEqual("IsSent",listUpdates.Last(),"The document's date stays.");
				Assert.AreEqual("2026-12-30",(string?)rig[STATEMENT]["DateSent"]);
				WindowRig.Get<dynamic>(form,"checkIsSent").Checked=true;
				textNote.Text="Second";
				WindowRig.Get<Control>(form,"textDateEnd").Text=new DateTime(2026,12,31).ToShortDateString();
				Assert.IsTrue(Do<bool>(form,"SaveToDb"));
				//The Sent box cleared again: the document goes, and the statement is changed and saved
				form.StatementCur.DocNum=ApiStatements.DeleteDocument(71,77).DocNum;
				WindowRig.Get<dynamic>(form,"checkIsSent").Checked=false;
				WindowRig.Get<Control>(form,"textDateEnd").Text="";
				WindowRig.Get<Control>(form,"textDate").Text=new DateTime(2026,12,16).ToShortDateString();
				Assert.IsTrue(Do<bool>(form,"SaveToDb"));
			});
			QueryMonitor.Monitor=null;
			Assert.AreEqual("",string.Join("\n",listCommands.Where(x => x.Contains("statement",StringComparison.OrdinalIgnoreCase) || x.Contains("stmtlink",StringComparison.OrdinalIgnoreCase))),"The database is not asked.");
			Assert.AreEqual(0,_listAsked.Count,string.Join("\n",_listAsked));
			Assert.AreEqual(("Second","2026-12-16",false),((string?)rig[STATEMENT]["Note"],(string?)rig[STATEMENT]["DateSent"],(bool)rig[STATEMENT]["IsSent"]!));
		}

		[TestMethod]
		public void TheStatementWindow_SentMeanwhile_AndTheNoteOfSomebodyElse() {
			using Rig rig=MakeStatementRig(out List<string> listUpdates);
			InWindow(MakeStatementWindow,"FormStatementOptions_Load",form => {
				Control textNote=WindowRig.Get<Control>(form,"textNote");
				rig[STATEMENT]["IsSent"]=true;//the billing run
				rig[STATEMENT]["DateSent"]="2026-12-30";
				rig[STATEMENT]["Mode_"]="Mail";
				textNote.Text="Mine";
				Assert.IsTrue(Do<bool>(form,"SaveToDb"));
				Assert.AreEqual("Note",listUpdates.Single());
				Assert.AreEqual((true,"2026-12-30","Mail"),((bool)rig[STATEMENT]["IsSent"]!,(string?)rig[STATEMENT]["DateSent"],(string?)rig[STATEMENT]["Mode_"]));
				rig[STATEMENT]["Note"]="Theirs";
				textNote.Text="Mine again";
				Assert.IsFalse(Do<bool>(form,"SaveToDb"));
				StringAssert.Contains(_listAsked.Single(),"Note: Theirs");
				Assert.AreEqual("Mine again",textNote.Text);
				Assert.AreEqual("Theirs",(string?)rig[STATEMENT]["Note"]);
				_isYes=true;
				Assert.IsTrue(Do<bool>(form,"SaveToDb"));
				Assert.AreEqual("Mine again",(string?)rig[STATEMENT]["Note"]);
				Assert.IsTrue(Do<bool>(form,"SaveToDb"),"And nothing is asked again.");
				Assert.AreEqual(2,_listAsked.Count);
			});
		}

		///<summary>The e-mail is out and the API doesn't answer: it is said, the window stays open, and Save marks the statement as sent.</summary>
		[TestMethod]
		public void TheStatementWindow_EmailedWithoutAnAnswer_IsSaid_AndSaveMarksItSent() {
			using Rig rig=MakeStatementRig(out List<string> listUpdates);
			List<string> listMessages=InWindow(MakeStatementWindow,"FormStatementOptions_Load",form => {
				WindowRig.Get<dynamic>(form,"checkIsSent").Checked=true;
				form.StatementCur.IsSent=true;
				rig.Kit!.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"in_use","Not now.");
				Assert.IsFalse(Do<bool>(form,"Saves_TryUpdateEmailed"));
				Assert.AreEqual((DialogResult.None,true),(form.DialogResult,(bool)WindowRig.Get<dynamic>(form,"checkIsSent").Checked));
				Assert.IsFalse((bool)rig[STATEMENT]["IsSent"]!);
				Assert.IsTrue(Do<bool>(form,"SaveToDb"));
			});
			StringAssert.Contains(listMessages.Single(),"The e-mail was sent. Press Save to mark the statement as sent.");
			Assert.AreEqual(("IsSent",true),(listUpdates.Single(),(bool)rig[STATEMENT]["IsSent"]!));
			Assert.AreEqual(0,_listAsked.Count);
			string text=File.ReadAllText(Path.Combine(FrontDeskTests.FindRoot(),"OpenPmsDental","Forms","FormStatementOptions.cs"));
			int index=text.IndexOf("private void butEmail_Click",StringComparison.Ordinal);
			StringAssert.Contains(text.Substring(index,text.IndexOf("private bool CreatePdfForSheet",StringComparison.Ordinal)-index),"if(!Saves_TryUpdateEmailed()) {");
		}
		#endregion Statement

		#region Edit Recall Type
		///<summary>The type is stored and its codes are refused: the window stays open. Save made a second type, and a code that was taken out again after its save stayed stored.</summary>
		[TestMethod]
		public void TheRecallTypeWindow_RefusedHalfway_MakesNoSecondType_AndKeepsNoCodeThatWasTakenOut() {
			using Rig rig=new Rig(ApiArea.Recalls);
			ApiRouting.FuncIsReadRoutedOverride=x => false;//the window reads from the scratch database
			int countMade=0;
			List<string> listCodes=new List<string>();
			rig.Kit!.Api.Serve(ApiOperations.CreateRecallType,call => {
				countMade++;
				JsonObject jsonObject=call.Body.DeepClone().AsObject();
				jsonObject["RecallTypeNum"]=79;
				rig.Kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"in_use","Not now.");//of the codes, which come next
				return jsonObject;
			});
			rig.Kit.Api.Serve(ApiOperations.SetRecallTypeTriggers,call => {
				listCodes.Add(string.Join(",",call.Body["CodeNums"]!.AsArray().Select(x => (long)x!)));
				return new JsonObject { ["Items"]=new JsonArray(),["Next"]=null,["ServerDateTime"]="2026-12-28T09:00:00Z" };
			});
			List<string> listMessages=InWindow(() => new FormRecallTypeEdit { RecallTypeCur=new RecallType { IsNew=true,Description="",TimePattern="",Procedures="" } },"FormRecallTypeEdit_Load",form => {
				WindowRig.Get<Control>(form,"textDescription").Text="Example";
				List<RecallTrigger> listRecallTriggers=WindowRig.Get<List<RecallTrigger>>(form,"_listRecallTriggers");
				listRecallTriggers.Add(new RecallTrigger { CodeNum=13 });
				Do<object>(form,"butSave_Click",form,EventArgs.Empty);
				Assert.AreEqual((DialogResult.None,false),(form.DialogResult,form.RecallTypeCur.IsNew));
				Do<object>(form,"butSave_Click",form,EventArgs.Empty);
				Assert.AreEqual(DialogResult.OK,form.DialogResult);
				Assert.AreEqual("13",listCodes.Single());
				CollectionAssert.AreEqual(new[] { 13L },WindowRig.Get<List<RecallTrigger>>(form,"_listRecallTriggersOld").Select(x => x.CodeNum).ToList(),"What is stored now, for a Save after the blockouts were refused.");
			});
			Assert.AreEqual(1,countMade);
			Assert.AreEqual(1,listMessages.Count,string.Join("/",listMessages));
		}
		#endregion Edit Recall Type

		#region Edit Recall, Edit Reactivation
		[TestMethod]
		public void EditRecall_SavesWhatWasChanged_AndAsksAboutTheSame() {
			using Rig rig=new Rig(ApiArea.Recalls);
			long recallTypeNum=ListsPractice.FromDatabase(() => RecallTypes.GetDeepCopy()[0].RecallTypeNum);
			rig.Kit!.Api.Documents[RECALL]=new JsonObject { ["RecallNum"]=72,["PatNum"]=_patient.PatNum,["RecallTypeNum"]=recallTypeNum,["DateDue"]="2027-01-15",["DateDueCalc"]="2027-01-15",
				["RecallInterval"]=new JsonObject { ["Years"]=0,["Months"]=6,["Weeks"]=0,["Days"]=1 },["RecallStatus"]=null,["Note"]="",["IsDisabled"]=false,["DisableUntilBalance"]=0,["DisableUntilDate"]=null,
				["Priority"]="Normal",["TimePatternOverride"]="" };
			List<string> listUpdates=rig.ServeUpdate(ApiOperations.UpdateRecall,RECALL);
			Recall ReadRecall() => ApiRecalls.ToDb(System.Text.Json.JsonSerializer.Deserialize<OpenPmsDentalBusiness.Api.Recall>(rig[RECALL].ToJsonString(),ApiJson.Options)!);
			void InRecall(Action<FormRecallEdit> action) => InWindow(() => new FormRecallEdit { RecallCur=ReadRecall() },"FormRecallEdit_Load",action);
			InRecall(form => {
				WindowRig.Call(form,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,form.DialogResult);
			});
			Assert.AreEqual(0,listUpdates.Count,"Opened and saved: nothing was changed.");
			InRecall(form => {
				rig[RECALL]["DateDue"]="2027-02-01";//the server's own work
				WindowRig.Get<Control>(form,"textNote").Text="Prefers mornings";
				WindowRig.Call(form,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,form.DialogResult);
			});
			Assert.AreEqual(("Note","2027-02-01"),(listUpdates.Single(),(string?)rig[RECALL]["DateDue"]));
			InRecall(form => {
				rig[RECALL]["Note"]="Theirs";
				WindowRig.Get<Control>(form,"textNote").Text="Mine";
				WindowRig.Call(form,"butSave_Click");
				Assert.AreEqual(DialogResult.None,form.DialogResult,"It stays open.");
				Assert.AreEqual("Mine",WindowRig.Get<Control>(form,"textNote").Text);
				_isYes=true;
				WindowRig.Call(form,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,form.DialogResult);
			});
			Assert.AreEqual((2,"Mine"),(_listAsked.Count,(string?)rig[RECALL]["Note"]));
		}

		[TestMethod]
		public void EditReactivation_TheSameChangedElsewhere_StaysOpenWithWhatWasTyped() {
			using Rig rig=new Rig(ApiArea.Patients);
			Reactivation reactivation=new Reactivation { ReactivationNum=73,PatNum=_patient.PatNum,ReactivationNote="Called" };
			rig.Kit!.Api.Documents[REACTIVATION]=ApiRowValues.ToJson(ApiRowTables.Get<Reactivation>(),reactivation);
			List<string> listUpdates=rig.ServeUpdate(ApiRowTables.Get<Reactivation>().Update!,REACTIVATION);
			List<string> listShown=new List<string>();
			SetupListsL.ActionShowOverride=listShown.Add;
			InWindow(() => new FormReactivationEdit(reactivation),"FormReactivationEdit_Load",form => {
				rig[REACTIVATION]["ReactivationNote"]="Called twice";
				WindowRig.Get<Control>(form,"textNote").Text="Mine";
				WindowRig.Call(form,"butSave_Click");
				Assert.AreEqual((DialogResult.None,"Mine"),(form.DialogResult,WindowRig.Get<Control>(form,"textNote").Text));
				Assert.AreEqual(0,listUpdates.Count);
				_isYes=true;
				WindowRig.Call(form,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,form.DialogResult);
			});
			Assert.AreEqual(("ReactivationNote","Mine",0),(listUpdates.Single(),(string?)rig[REACTIVATION]["ReactivationNote"],listShown.Count));
		}
		#endregion Edit Recall, Edit Reactivation
	}
}
