// MA-ROUTE-1 (docs/specs/api-setup-lists-1.md, sections 3.1, 3.4, 3.11, 3.12 and 7): definitions, workstations and languages through the business classes
// against the fake API: what goes out, the API's questions, refusals in the program's words, and what the program saves on its own, in the background. No
// database exists in this suite, so a routed writer that touches one fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SetupListsDefinitionTests {
		private SetupListsKit _kit=null!;
		private FakeSetupListsApi Lists => _kit.Lists;
		private Dictionary<string,JsonObject> Documents => Lists.Documents;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new SetupListsKit();
			Documents["/definitions/5"]=new JsonObject { ["DefNum"]=5,["Category"]="BillingTypes",["ItemOrder"]=1,["ItemName"]="Standard",["ItemValue"]="E",["ItemColor"]=-1,
				["IsHidden"]=false,["Supp"]="" };
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			_kit.Dispose();
		}

		private static B.Def MakeDef() {
			return new B.Def { DefNum=5,Category=B.DefCat.BillingTypes,ItemOrder=1,ItemName="Standard",ItemValue="E",ItemColor=Color.FromArgb(-1),Supp="" };
		}

		private void AssertRequests(params string[] arrayRequests) {
			CollectionAssert.AreEqual(arrayRequests,_kit.TakeRequests());
		}

		private static FakeSetupListsApi.Refusal Question(string reason) {
			return new FakeSetupListsApi.Refusal(409,"confirm_required","This needs an answer.",x => x["Reason"]=reason);
		}

		#region Definitions
		[TestMethod]
		public void HL7Msg_ItsNoteAlone_WithTheETagReadNow_WhateverItsStatusIsMeanwhile() {
			Documents["/hl7msgs/9"]=new JsonObject { ["HL7MsgNum"]=9,["HL7Status"]="OutSent",["MsgText"]="MSH|",["Note"]="" };
			Lists.Serve(ApiOperations.SetHL7MsgNote,call => {
				Documents["/hl7msgs/9"]["Note"]=(string)call.Body["Note"]!;
				return Documents["/hl7msgs/9"].DeepClone();
			},x => "/hl7msgs/9");
			B.HL7Msg hL7MsgShown=new B.HL7Msg { HL7MsgNum=9,HL7Status=B.HL7MessageStatus.OutPending,Note="" };
			B.HL7Msgs.UpdateNote(hL7MsgShown,"Synthetic note");
			Assert.AreEqual("{\"Note\":\"Synthetic note\"}",_kit.GetBody().ToJsonString());
			Assert.AreEqual("OutSent",(string)Documents["/hl7msgs/9"]["HL7Status"]!);
			Assert.AreEqual("Synthetic note",hL7MsgShown.Note);
			Documents["/hl7msgs/9"]["Note"]="Of somebody else";
			ApiFieldsChangedException ex=Assert.ThrowsExactly<ApiFieldsChangedException>(() => B.HL7Msgs.UpdateNote(hL7MsgShown,"Mine"));
			ex.Accept();
			B.HL7Msgs.UpdateNote(hL7MsgShown,"Mine");
			Assert.AreEqual("Mine",(string)Documents["/hl7msgs/9"]["Note"]!);
		}

		[TestMethod]
		public void Insert_IsLastInItsCategory_AndLoggedByTheApi() {
			Lists.Serve(ApiOperations.CreateDefinition,call => {
				JsonObject jsonObject=call.Body.DeepClone().AsObject();
				jsonObject["DefNum"]=8;
				jsonObject["ItemOrder"]=6;
				return jsonObject;
			});
			B.Def def=new B.Def { Category=B.DefCat.ImageCats,ItemName="Xray",ItemValue="X",ItemOrder=2 };
			B.Defs.MakeLogEntry(B.Defs.GetLogText(def,"Definition created:"));//no database: a line of the program's own would fail
			Assert.AreEqual(8L,B.Defs.Insert(def));
			Assert.AreEqual(6,def.ItemOrder);
			Assert.AreEqual("{\"Category\":\"ImageCats\",\"IsHidden\":false,\"ItemColor\":0,\"ItemName\":\"Xray\",\"ItemValue\":\"X\",\"Supp\":\"\"}",_kit.GetBody().ToJsonString());
		}

		[TestMethod]
		public void Update_SendsWhatChanged_AndRefusesSomeoneElsesChange() {
			Lists.Serve(ApiOperations.UpdateDefinition,call => Documents["/definitions/5"].DeepClone(),x => "/definitions/5");
			B.Def def=MakeDef();
			def.ItemName="Regular";
			def.ItemColor=Color.FromArgb(255,1,2,3);
			B.Defs.Update(def,MakeDef(),null);
			Assert.AreEqual("{\"ItemColor\":"+Color.FromArgb(255,1,2,3).ToArgb()+",\"ItemName\":\"Regular\"}",_kit.GetBody().ToJsonString());
			AssertRequests("GET /definitions/5","PUT /definitions/5");
			//OK with nothing changed is in the Audit Trail too, as the program has it: one field goes as it is, which the API logs.
			Documents["/definitions/5"]["ItemValue"]=MakeDef().ItemValue;
			B.Defs.Update(MakeDef(),MakeDef(),null);
			Assert.AreEqual("{\"ItemColor\":"+MakeDef().ItemColor.ToArgb()+"}",_kit.GetBody().ToJsonString());
			AssertRequests("GET /definitions/5","PUT /definitions/5");
			Documents["/definitions/5"]["ItemValue"]="C";
			Assert.AreEqual("This definition was changed on another computer. Close it and open it again to see the change.",
				Assert.ThrowsExactly<ApiPreconditionFailedException>(() => B.Defs.Update(def,MakeDef(),null)).Message);
			AssertRequests("GET /definitions/5");
		}

		///<summary>Setup Auto Notes, a category dragged to another: its name as the tree showed it was put back, when somebody else had changed it and this computer's lists knew that already.</summary>
		[TestMethod]
		public void AutoNoteCategory_Moved_DoesNotPutBackWhatSomebodyElseChanged() {
			Lists.Serve(ApiOperations.UpdateDefinition,call => Documents["/definitions/5"].DeepClone(),x => "/definitions/5");
			List<string> listShown=new List<string>();
			OpenPmsDental.SetupSaveL.ActionShowOverride=listShown.Add;
			try {
				B.Def defNow=MakeDef();
				defNow.ItemName="Renamed";
				Documents["/definitions/5"]["ItemName"]="Renamed";
				B.Defs.FillCacheFromTable(B.Crud.DefCrud.ListToTable(new List<B.Def> { defNow },"Def"));
				Assert.IsFalse(OpenPmsDental.FormAutoNotes.TryMoveCategory(MakeDef(),"7"));
				AssertRequests("GET /definitions/5");
				Assert.AreEqual(1,listShown.Count);
				Assert.IsTrue(OpenPmsDental.FormAutoNotes.TryMoveCategory(defNow.Copy(),"7"));
				Assert.AreEqual("{\"ItemValue\":\"7\"}",_kit.GetBody().ToJsonString());
			}
			finally {
				OpenPmsDental.SetupSaveL.ActionShowOverride=null;
				B.Defs.ClearCache();
			}
		}

		[TestMethod]
		public void Update_HiddenWhileInUse_AsksOnce_AndSendsTheAnswerWithTheSameETag() {
			Lists.Serve(ApiOperations.UpdateDefinition,call => {
				if(!call.Confirm.Contains("definition_in_use")) {
					throw Question("definition_in_use");
				}
				if(!call.Confirm.Contains("billing_type_in_use")) {
					throw Question("billing_type_in_use");
				}
				return Documents["/definitions/5"].DeepClone();
			},x => "/definitions/5");
			B.Def def=MakeDef();
			def.IsHidden=true;
			List<string> listAsked=new List<string>();
			B.Defs.Update(def,MakeDef(),x => { listAsked.Add(x); return true; });
			CollectionAssert.AreEqual(new[] { "definition_in_use","billing_type_in_use" },listAsked);
			AssertRequests("GET /definitions/5","PUT /definitions/5","PUT /definitions/5?Confirm=definition_in_use",
				"PUT /definitions/5?Confirm=definition_in_use,billing_type_in_use");
			//No: nothing is saved and nothing more is said.
			Assert.IsFalse(SetupListRefusal.TrySave(() => B.Defs.Update(def,MakeDef(),x => false),def,MakeDef(),out string refusal));
			Assert.AreEqual("",refusal);
			Assert.IsFalse(def.IsHidden);
			AssertRequests("GET /definitions/5","PUT /definitions/5");
		}

		[TestMethod]
		public void AQuestionWithoutAReason_IsARefusalLikeAnother() {
			Lists.Serve(ApiOperations.HideDefinition,x => throw new FakeSetupListsApi.Refusal(409,"confirm_required","This needs an answer."));
			Assert.IsFalse(SetupListRefusal.TrySave(() => B.Defs.HideDef(MakeDef(),x => true),out string refusal));
			Assert.AreEqual("This needs an answer.",refusal);
			AssertRequests("POST /definitions/5/Hide");
		}

		[TestMethod]
		public void Hide_ByTheApisRules() {
			Lists.Serve(ApiOperations.HideDefinition,x => Documents["/definitions/5"].DeepClone());
			B.Def def=MakeDef();
			B.Defs.HideDef(def);
			Assert.IsTrue(def.IsHidden);
			AssertRequests("POST /definitions/5/Hide");
			def=MakeDef();
			Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"last_one","You cannot hide the last definition in this category.");
			Assert.AreEqual("You cannot hide the last definition in this category.",Assert.ThrowsExactly<ApiException>(() => B.Defs.HideDef(def)).Message);
			Assert.IsFalse(def.IsHidden);
		}

		///<summary>READS-SETUP, Procedure Code Tools: the API deletes no definition of this category, so those that are there become the default ones, more are added, and what is left over is hidden.</summary>
		[TestMethod]
		public void QuickAddOfTheAppointments_TheOnesThere_BecomeTheDefaults() {
			string Reset(int countThere) {
				List<B.Def> listDefs=Enumerable.Range(11,countThere).Select(x => new B.Def { DefNum=x,Category=B.DefCat.ApptProcsQuickAdd,ItemOrder=x,ItemName="Own "+x,ItemValue="D0150",ItemColor=Color.FromArgb(0),Supp="",IsHidden=x==12 }).ToList();
				B.Defs.FillCacheFromTable(B.Crud.DefCrud.ListToTable(listDefs,"Def"));
				listDefs.ForEach(x => Documents["/definitions/"+x.DefNum]=new JsonObject { ["DefNum"]=x.DefNum,["Category"]="ApptProcsQuickAdd",["ItemOrder"]=x.ItemOrder,["ItemName"]=x.ItemName,["ItemValue"]=x.ItemValue,
					["ItemColor"]=0,["IsHidden"]=x.IsHidden,["Supp"]="" });
				B.ProcedureCodes.ResetApptProcsQuickAdd();
				return string.Join(",",_kit.TakeRequests().Where(x => !x.StartsWith("GET",StringComparison.Ordinal)));
			}
			JsonNode? Save(FakeSetupListsApi.Call call) {
				JsonObject jsonObject=Documents["/definitions/"+call.Values[0]];
				call.Body.ToList().ForEach(x => jsonObject[x.Key]=x.Value?.DeepClone());
				return jsonObject.DeepClone();
			}
			string Show(int defNum) => Documents["/definitions/"+defNum]["ItemName"]+" "+Documents["/definitions/"+defNum]["ItemValue"]+" "+Documents["/definitions/"+defNum]["IsHidden"];
			Lists.Serve(ApiOperations.UpdateDefinition,Save,x => "/definitions/"+x.Values[0]);
			Lists.Serve(ApiOperations.HideDefinition,x => Documents["/definitions/"+x.Values[0]].DeepClone());
			Lists.Serve(ApiOperations.CreateDefinition,call => {
				JsonObject jsonObject=call.Body.DeepClone().AsObject();
				jsonObject["DefNum"]=99;
				jsonObject["ItemOrder"]=9;
				Documents["/definitions/99"]=jsonObject.DeepClone().AsObject();
				return jsonObject;
			});
			try {
				B.ProcedureCodes.FillCacheFromTable(B.Crud.ProcedureCodeCrud.ListToTable(new[] { "D0150","D0120","D0140" }.Select((x,i) => new B.ProcedureCode { CodeNum=i+1,ProcCode=x }).ToList(),"ProcedureCode"));
				ApiRouting.FuncIsReadRoutedOverride=x => true;
				Assert.AreEqual("PUT /definitions/11,PUT /definitions/12,POST /definitions",Reset(2));
				Assert.AreEqual("Comp Exam D0150 false/Per Exam D0120 false/Lim Exam D0140 false",Show(11)+"/"+Show(12)+"/"+Show(99));
				Assert.AreEqual("PUT /definitions/11,PUT /definitions/12,PUT /definitions/13,POST /definitions/14/Hide",Reset(4));
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
				B.ProcedureCodes.ClearCache();
				B.Defs.ClearCache();
			}
		}

		[TestMethod]
		public void Delete_RefusalsAreTheProgramsMessages() {
			Lists.Serve(ApiOperations.DeleteDefinition,x => null,x => "/definitions/5");
			Dictionary<string,string> dictMessages=new Dictionary<string,string> {
				{ "in_use","Def is in use.  Not allowed to delete." },
				{ "last_one","Cannot delete the last definition from this category." },
				{ "not_allowed_for_category","NOT Allowed to delete this type of def." },
			};
			foreach(KeyValuePair<string,string> keyValuePair in dictMessages) {
				Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,keyValuePair.Key,"The API's own words.");
				Assert.AreEqual(keyValuePair.Value,Assert.ThrowsExactly<ApplicationException>(() => B.Defs.Delete(MakeDef(),x => true)).Message);
			}
			_kit.TakeRequests();
			Lists.RefusalNext=Question("auto_notes_uncategorized");
			B.Defs.Delete(MakeDef(),x => x==ApiDefinitions.ReasonAutoNotesUncategorized);
			AssertRequests("GET /definitions/5","DELETE /definitions/5","DELETE /definitions/5?Confirm=auto_notes_uncategorized");
		}

		[TestMethod]
		public void OrderAndMerge_OneRequestEach() {
			Lists.Serve(ApiOperations.SetDefinitionOrder,x => null);
			Lists.Serve(ApiOperations.MergeDefinitions,x => null);
			List<B.Def> listDefs=new List<B.Def> { new B.Def { DefNum=6,ItemOrder=1 },new B.Def { DefNum=5,ItemOrder=0 } };
			B.Defs.SetOrder(B.DefCat.BillingTypes,listDefs);
			Assert.AreEqual("{\"Category\":\"BillingTypes\",\"DefNums\":[6,5]}",_kit.GetBody().ToJsonString());
			CollectionAssert.AreEqual(new[] { 0,1 },listDefs.Select(x => x.ItemOrder).ToList());
			B.Defs.SetOrder(B.DefCat.BillingTypes,listDefs,isEachLogged:true);//Alphabetize: a line for every one
			Assert.IsTrue((bool)_kit.GetBody()["LogEach"]!);
			B.Defs.MergeBillingTypes(5,6);
			Assert.AreEqual("{\"DefNumFrom\":5,\"DefNumInto\":6}",_kit.GetBody().ToJsonString());
			Assert.IsFalse(B.Defs.MergeImageCats(7,8,x => true),"The folders shown for claims are done too.");
			AssertRequests("POST /definitions/SetOrder","POST /definitions/SetOrder","POST /definitions/Merge","POST /definitions/Merge");
		}

		[TestMethod]
		public void DefLinks_BecomeExactlyThese_NothingChanged_NothingSent() {
			Lists.Serve(ApiOperations.SetDefLinks,x => new JsonObject { ["Items"]=new JsonArray() });
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.SetupLists;
			Lists.Serve(ApiRowTables.Get<B.DefLink>().List!,call => new JsonObject { ["Items"]=new JsonArray(new[] { 11L,12L }.Select(x => (JsonNode?)ClinicalKit.ToJson(
				new B.DefLink { DefLinkNum=x,DefNum=x,FKey=3,LinkType=B.DefLinkType.ClinicSpecialty })).ToArray()),["Next"]=null });
			List<B.DefLink> listOld=new List<B.DefLink> { new B.DefLink { DefLinkNum=1,DefNum=11,FKey=3 },new B.DefLink { DefLinkNum=2,DefNum=12,FKey=3 } };
			Assert.IsTrue(B.DefLinks.SetLinks(B.DefLinkType.ClinicSpecialty,3,new List<long> { 12,13 },listOld));
			ClinicalKit.AssertJson("{\"DefNums\":[12,13],\"FKey\":3,\"LinkType\":\"ClinicSpecialty\"}",_kit.GetBody());
			string[] arrayRequests=_kit.TakeRequests().ToArray();
			Assert.AreEqual(2,arrayRequests.Length,"What is stored now, and the save.");
			Assert.AreEqual("POST /deflinks/Set",arrayRequests[1]);
			Assert.IsFalse(B.DefLinks.SetLinks(B.DefLinkType.ClinicSpecialty,3,new List<long> { 12,11 },listOld));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
			Assert.ThrowsExactly<InvalidOperationException>(() => B.DefLinks.Insert(new B.DefLink()),"A single link would be written beside the API.");
		}
		#endregion Definitions

		#region Workstations
		private const string COMPUTER="WORKSTATION-1";

		[TestMethod]
		public void Heartbeat_IsBackground_AndSaysWhoseComputerItIs() {
			JsonObject GetBodyWithoutVersion() {
				JsonObject body=_kit.GetBody();
				Assert.IsTrue(body.Remove("ProgramVersion"));//in every heartbeat (below)
				return body;
			}
			Lists.Serve(ApiOperations.RecordComputerHeartbeat,x => new JsonObject { ["ComputerNum"]=3,["CompName"]=COMPUTER });
			ApiWorkstations.RecordHeartbeat(COMPUTER,"workstation-1");
			Assert.AreEqual("{\"CompName\":\"WORKSTATION-1\"}",GetBodyWithoutVersion().ToJsonString());
			ApiWorkstations.RecordHeartbeat(COMPUTER,"APPSERVER-1");
			Assert.AreEqual("{\"CompName\":\"WORKSTATION-1\",\"CopyPrintersFrom\":\"APPSERVER-1\"}",GetBodyWithoutVersion().ToJsonString(),"A remote-desktop client.");
			B.Computers.ClearHeartBeat(COMPUTER);
			Assert.AreEqual("{\"CompName\":\"WORKSTATION-1\",\"Stopping\":true}",GetBodyWithoutVersion().ToJsonString());
			Assert.IsTrue(_kit.Server.GetRequests().All(x => x.GetHeader("Openpms-Background")=="true"),"None is the user's activity.");
			Assert.IsTrue(_kit.Server.GetRequests().All(x => x.GetHeader("Authorization")==""),"The computer's certificate alone: also at the log-on window.");
		}

		///<summary>The images on this computer that the server did not take. Only to a server that lists the feature.</summary>
		[TestMethod]
		public void Heartbeat_CanSayWhichImagesWereNotTaken() {
			B.ForkSettings.ClearCache();
			Lists.Serve(ApiOperations.RecordComputerHeartbeat,x => new JsonObject { ["ComputerNum"]=3,["CompName"]=COMPUTER });
			ApiWorkstations.SendHeartbeat(COMPUTER,"APPSERVER-1",imagesNotTaken:new RecordComputerHeartbeatRequestImagesNotTaken { Count=2,PatNums=new List<long> { 10,11 },
				Oldest=new DateTimeOffset(2026,3,4,10,15,0,TimeSpan.FromHours(-8)) });
			JsonObject body=_kit.GetBody();
			body.Remove("ProgramVersion");//in every heartbeat (below)
			Assert.AreEqual("{\"CompName\":\"WORKSTATION-1\",\"CopyPrintersFrom\":\"APPSERVER-1\",\"ImagesNotTaken\":{\"Count\":2,\"Oldest\":\"2026-03-04T10:15:00-08:00\",\"PatNums\":[10,11]}}",body.ToJsonString());
		}

		///<summary>KEPT-HERE: how many answers of a card company and punches wait on this computer, only to a server that takes the members. 0 is said once, after an answer, and again after there were some.</summary>
		[TestMethod]
		public void Heartbeat_SaysWhatIsKeptOnTheComputer() {
			using IDisposable played=ReleasedServer.PlayLater("recordComputerHeartbeat CardAnswersKept","recordComputerHeartbeat ClockPunchesKept","recordComputerHeartbeat KeptBy");
			Lists.Serve(ApiOperations.RecordComputerHeartbeat,x => new JsonObject { ["ComputerNum"]=3,["CompName"]=COMPUTER });
			SystemCapabilities MakeCapabilities(params string[] arrayFeatures) {
				SystemCapabilities systemCapabilities=new SystemCapabilities();
				systemCapabilities.Parts.Add(new SystemPart { Name="setup",Enabled=true });
				systemCapabilities.Parts[0].Resources.Add(new SystemPartResourcesItem { Path="/computers",Since="1.0",Features=arrayFeatures.ToList() });
				return systemCapabilities;
			}
			List<DateTime> listCards=new List<DateTime> { new DateTime(2026,3,4,11,0,0),new DateTime(2026,3,4,10,15,0),DateTime.MinValue };
			List<DateTime> listPunches=new List<DateTime>();
			bool isFolderAway=false;
			KeptOnComputerCounter keptOnComputerCounter=new KeptOnComputerCounter(() => listCards,() => isFolderAway ? throw new System.IO.IOException() : listPunches,() => @"EXAMPLE\frontdesk");
			string Say(SystemCapabilities? systemCapabilities,bool isAnswered=true) {
				ApiWorkstations.SendHeartbeat(COMPUTER,COMPUTER,dictKept:keptOnComputerCounter.Make(systemCapabilities));
				if(isAnswered) {
					keptOnComputerCounter.Answered();
				}
				JsonObject body=_kit.GetBody();
				Assert.IsTrue(body.Remove("CompName") && body.Remove("ProgramVersion"));
				Assert.AreEqual(body.Count>0 ? @"EXAMPLE\frontdesk" : null,(string?)body["KeptBy"],"The Windows account whose they are, with each count and never alone.");
				body.Remove("KeptBy");
				string oldest=(string?)body["CardAnswersKept"]?["Oldest"]??"";
				Assert.AreEqual(body["CardAnswersKept"]?["Count"]?.GetValue<int>()==3,oldest.StartsWith("2026-03-04T10:15:00",StringComparison.Ordinal),oldest);
				(body["CardAnswersKept"] as JsonObject)?.Remove("Oldest");
				return body.ToJsonString();
			}
			SystemCapabilities capabilities=MakeCapabilities("ImagesNotTaken","KeptOnComputer");
			Assert.AreEqual("{}",Say(null),"Nobody was signed in yet.");
			Assert.AreEqual("{}",Say(MakeCapabilities("ImagesNotTaken")),"An earlier server.");
			Assert.AreEqual("{\"CardAnswersKept\":{\"Count\":3},\"ClockPunchesKept\":{\"Count\":0}}",Say(capabilities,isAnswered:false));
			Assert.AreEqual("{\"CardAnswersKept\":{\"Count\":3},\"ClockPunchesKept\":{\"Count\":0}}",Say(capabilities),"No answer came.");
			Assert.AreEqual("{\"CardAnswersKept\":{\"Count\":3}}",Say(null),"Signed out: the server is the same.");
			listCards.Clear();
			isFolderAway=true;
			Assert.AreEqual("{\"CardAnswersKept\":{\"Count\":0}}",Say(capabilities));
			Assert.AreEqual("{}",Say(capabilities));
			isFolderAway=false;
			listPunches.Add(new DateTime(2026,3,4,8,0,0));
			StringAssert.StartsWith(Say(capabilities),"{\"ClockPunchesKept\":{\"Count\":1,\"Oldest\":\"2026-03-04T08:00:00");
			listPunches.Clear();
			Assert.AreEqual("{\"ClockPunchesKept\":{\"Count\":0}}",Say(capabilities));
		}

		///<summary>KEPT-HERE: a file that Windows can't unprotect any more is still an answer, or a punch, that the API does not have.</summary>
		[TestMethod]
		public void WhatIsKept_FilesThatCannotBeReadCount() {
			string folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"opms-kept-"+Guid.NewGuid().ToString("N"));
			string? folderBefore=OpenPmsDentalBusiness.Api.Ledger.CardResultsKept.FolderOverride;
			string? practiceBefore=OpenPmsDentalBusiness.Api.Ledger.CardResultsKept.PracticeOverride;
			try {
				System.IO.Directory.CreateDirectory(folder);
				OpenPmsDentalBusiness.Api.Ledger.CardResultsKept.FolderOverride=folder;
				OpenPmsDentalBusiness.Api.Ledger.CardResultsKept.PracticeOverride="server/practice";
				string suffix=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("server/practice"))).Substring(0,12);
				byte[] arrayBytes=new byte[] { 1,2,3,4 };
				System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder,"7-"+suffix+".json"),arrayBytes);
				System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder,"8-0123456789AB.json"),arrayBytes);//another practice's
				Assert.AreEqual(1,OpenPmsDentalBusiness.Api.Ledger.CardResultsKept.GetTimesKept().Count);
				Assert.AreEqual(0,OpenPmsDentalBusiness.Api.Ledger.CardResultsKept.GetKept().Count);
				System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder,Guid.NewGuid().ToString("N")+".punch"),arrayBytes);
				OpenPmsDentalBusiness.Api.TimeClock.Punches punches=new OpenPmsDentalBusiness.Api.TimeClock.Punches(folder,"server/practice",TimeProvider.System,() => new DateTime(2026,3,4));
				Assert.AreEqual(1,punches.GetTimesKept().Count);
				Assert.AreEqual(0,punches.GetWaiting().Count);
			}
			finally {
				OpenPmsDentalBusiness.Api.Ledger.CardResultsKept.FolderOverride=folderBefore;
				OpenPmsDentalBusiness.Api.Ledger.CardResultsKept.PracticeOverride=practiceBefore;
				System.IO.Directory.Delete(folder,recursive:true);
			}
		}

		///<summary>LEGACY-SEND, slice LS-4 (docs/specs/legacy-claims-sending.md, section 12, 6): a computer that says no version is taken for one that still writes claims itself, and closes the
		///claims area. The API also goes by the version at the save of an eForm. So every heartbeat says it, whatever the settings are, the last one too.</summary>
		[TestMethod]
		public void Heartbeat_AlwaysSaysTheVersion() {
			Lists.Serve(ApiOperations.RecordComputerHeartbeat,x => new JsonObject { ["ComputerNum"]=3,["CompName"]=COMPUTER });
			JsonObject Beat(bool isStopping,params (string key,string value)[] arrayRows) {
				B.ForkSettings.FillCacheFromTable(B.Crud.ForkSettingCrud.ListToTable(arrayRows.Select((x,i) => new B.ForkSetting { ForkSettingNum=i+1,SettingKey=x.key,SettingValue=x.value }).ToList(),
					"ForkSetting"));
				ApiWorkstations.RecordHeartbeat(COMPUTER,COMPUTER,isStopping);
				return _kit.GetBody();
			}
			try {
				foreach(JsonObject body in new[] { Beat(false),Beat(true),Beat(false,(B.ClaimsLegacySetting.KEY_LEGACY,"1")),Beat(false,(B.ClaimsLegacySetting.KEY_LEGACY,"0"),(B.ClaimsLegacySetting.KEY_SENDING_ONLY,"1")) }) {
					string version=(string)body["ProgramVersion"]!;
					Assert.IsTrue(version.Length>0 && version.Length<=50,version);
				}
			}
			finally {
				B.ForkSettings.ClearCache();
			}
		}

		///<summary>READS-L5, Shutdown Workstations: the open sessions of staff, page by page, the last used first; those chosen are told to close with one request.</summary>
		[TestMethod]
		public void StaffSessions_AllPages_AndTheChosenAreToldToClose() {
			JsonObject Session(long sessionNum,string dateTimeLastUsed) => new JsonObject { ["SessionNum"]=sessionNum,["ClientNum"]=1,["Kind"]="Staff",["State"]="Active",["UserNum"]=7,
				["SessionName"]="WORKSTATION-"+sessionNum,["DateTimeStart"]="2026-12-10T08:00:00Z",["ExpiresAt"]="2026-12-10T20:00:00Z",["DateTimeLastUsed"]=dateTimeLastUsed };
			int page=0;
			Lists.Serve(ApiOperations.ListAuthSessions,x => ++page==1
				? new JsonObject { ["Items"]=new JsonArray { Session(1,"2026-12-10T09:00:00Z"),Session(2,"2026-12-10T09:05:00Z") },["Next"]="more",["ServerDateTime"]="2026-12-10T10:00:00Z" }
				//one of the first page moved to the second meanwhile
				: new JsonObject { ["Items"]=new JsonArray { Session(2,"2026-12-10T09:05:00Z"),Session(3,"2026-12-10T09:30:00Z") },["Next"]=null,["ServerDateTime"]="2026-12-10T10:00:00Z" });
			CollectionAssert.AreEqual(new long[] { 3,2,1 },ApiWorkstations.GetStaffSessions().Select(x => x.SessionNum).ToArray());
			List<string> listRequests=_kit.TakeRequests().Where(x => x.StartsWith("GET",StringComparison.Ordinal)).ToList();
			Assert.AreEqual(2,listRequests.Count);
			Assert.IsTrue(listRequests.All(x => x.Contains("Kind=Staff") && x.Contains("State=Active")),string.Join(", ",listRequests));
			Lists.Serve(ApiOperations.CloseWorkstationSessions,x => null);
			ApiWorkstations.CloseSessions(new List<long> { 1,3 });
			Assert.AreEqual("{\"SessionNums\":[1,3]}",_kit.GetBody().ToJsonString());
		}

		[TestMethod]
		public void ComputerAndPrinters_OneRequestEach() {
			Documents["/computers/3"]=new JsonObject { ["ComputerNum"]=3,["CompName"]=COMPUTER };
			Lists.Serve(ApiOperations.DeleteComputer,x => null,x => "/computers/3");
			Lists.Serve(ApiOperations.ClearComputerHeartbeats,x => null);
			Lists.Serve(ApiOperations.SetPrinter,x => null);
			Lists.Serve(ApiOperations.UseSimplePrinterSetup,x => null);
			B.Computers.Delete(new B.Computer { ComputerNum=3,CompName=COMPUTER });
			B.Computers.ShutDownOthers(COMPUTER);
			Assert.AreEqual("{\"ExceptCompName\":\"WORKSTATION-1\"}",_kit.GetBody().ToJsonString());
			B.Printers.PutForSit(CodeBase.PrintSituation.TPPerio,COMPUTER,"Example Printer",true);
			Assert.AreEqual("{\"CompName\":\"WORKSTATION-1\",\"DisplayPrompt\":true,\"FileExtension\":\"\",\"IsVirtualPrinter\":false,\"PrintSit\":\"TPPerio\",\"PrinterName\":"
				+"\"Example Printer\"}",_kit.GetBody().ToJsonString());
			Assert.IsTrue(B.Printers.SetSimpleThroughApi(true,COMPUTER,"Example Printer"));
			Assert.IsTrue((bool)_kit.GetBody()["IsSimple"]!);
			AssertRequests("GET /computers/3","DELETE /computers/3","POST /computers/ClearHeartbeats","POST /printers/Set","POST /printers/UseSimple");
		}

		private static B.ComputerPref MakeSettings(long computerPrefNum) {
			return new B.ComputerPref { ComputerPrefNum=computerPrefNum,ComputerName=COMPUTER,SensorType="D",TaskX=900,TaskY=625,ScanDocResolution=150,ScanDocQuality=40 };
		}

		private long AddSettings() {
			return _kit.Rows.Add(ApiRowTables.Get(typeof(B.ComputerPref)),new JsonObject { ["ComputerName"]=COMPUTER,["TaskX"]=900,["TaskY"]=625,["ScanDocResolution"]=150,
				["ScanDocQuality"]=40 });
		}

		///<summary>RD-9: the program starts before anybody is signed in, and 107 windows ask for this computer's settings. They are asked for once, when somebody is; until then the defaults stand in, and are never
		///stored over what is there.</summary>
		[TestMethod]
		public void Settings_OfThisComputer_AreReadOnceAfterTheSignIn_AndTheDefaultsBeforeAreNotSaved() {
			System.Reflection.FieldInfo[] arrayFields=new[] { "_computerPrefLocal","_computerPrefLocalOld","_computerPrefWaiting" }
				.Select(x => typeof(B.ComputerPrefs).GetField(x,System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!).ToArray();
			object?[] arrayBefore=arrayFields.Select(x => x.GetValue(null)).ToArray();
			B.Userod? userodWas=B.Security.CurUser;
			Func<ApiSession>? funcSession=ApiRows.FuncGetSessionOverride;
			try {
				arrayFields.ToList().ForEach(x => x.SetValue(null,null));
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.SetupLists;
				long key=_kit.Rows.Add(ApiRowTables.Get(typeof(B.ComputerPref)),new JsonObject { ["ComputerName"]=CodeBase.ODEnvironment.MachineName,["Zoom"]=120,["TaskX"]=700 });
				_kit.Rows.Add(ApiRowTables.Get(typeof(B.ComputerPref)),new JsonObject { ["ComputerName"]="Another",["Zoom"]=90 });
				_kit.TakeRequests();
				B.Security.CurUser=null;
				B.ComputerPref computerPrefBefore=B.ComputerPrefs.LocalComputer;
				Assert.AreEqual((0L,0,900),(computerPrefBefore.ComputerPrefNum,computerPrefBefore.Zoom,computerPrefBefore.TaskX));
				Assert.IsTrue(B.ComputerPrefs.IsLocalComputerNull(),"The windows' zoom waits for it too.");
				computerPrefBefore.TaskX=5;
				B.ComputerPrefs.Update(computerPrefBefore);
				B.Security.CurUser=new B.Userod { UserNum=7 };
				ApiRows.FuncGetSessionOverride=() => throw new ApiException("listComputerPrefs",0,"","","No answer (synthetic)");
				Assert.AreEqual(0,B.ComputerPrefs.LocalComputer.Zoom,"The API is away: the program goes on.");
				Assert.ThrowsExactly<ApiException>(() => B.ComputerPrefs.GetForComputer("Another"),"A window never shows defaults, which it would save over what is there.");
				Assert.AreEqual(0,_kit.TakeRequests().Count);
				ApiRows.FuncGetSessionOverride=funcSession;
				Assert.AreEqual((key,120,700),(B.ComputerPrefs.LocalComputer.ComputerPrefNum,B.ComputerPrefs.LocalComputer.Zoom,B.ComputerPrefs.LocalComputer.TaskX));
				Assert.AreSame(B.ComputerPrefs.LocalComputer,B.ComputerPrefs.LocalComputer);
				string request=_kit.TakeRequests().Single().ToString()!;
				StringAssert.Contains(request,"/computerprefs?ComputerName=");
				Assert.AreEqual(90,B.ComputerPrefs.GetForComputer("Another").Zoom,"Another computer's, for Setup, Computers.");
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
				ApiRows.FuncGetSessionOverride=funcSession;
				B.Security.CurUser=userodWas;
				for(int i=0;i<arrayFields.Length;i++) {
					arrayFields[i].SetValue(null,arrayBefore[i]);
				}
			}
		}

		[TestMethod]
		public void Settings_InTheBackground_OnlyWhatChanged_TheLastValueWins() {
			long key=AddSettings();
			Action? actionWaiting=null;
			WorkstationSettingsQueue workstationSettingsQueue=new WorkstationSettingsQueue(x => actionWaiting=x);
			B.ComputerPref computerPrefOld=MakeSettings(key);
			B.ComputerPref computerPref=MakeSettings(key);
			computerPref.Zoom=110;
			workstationSettingsQueue.Save(computerPref,computerPrefOld);
			computerPref.Zoom=120;
			workstationSettingsQueue.Save(computerPref,computerPrefOld);
			Assert.AreEqual(0,_kit.TakeRequests().Count,"The window that changed it does not wait.");
			_kit.Rows.ChangeElsewhere(ApiRowTables.Get(typeof(B.ComputerPref)),key,"GraphicsSimple","Simple2D");
			actionWaiting!();
			AssertRequests("GET /computerprefs/"+key,"PUT /computerprefs/"+key);
			JsonObject jsonObjectStored=_kit.Rows.Get(ApiRowTables.Get(typeof(B.ComputerPref)),key)!;
			Assert.AreEqual(120,(int)jsonObjectStored["Zoom"]!);
			Assert.AreEqual("Simple2D",(string)jsonObjectStored["GraphicsSimple"]!,"What another computer set stays.");
			//The next change sends itself alone.
			computerPref.TaskDock=1;
			workstationSettingsQueue.Save(computerPref,computerPrefOld);
			actionWaiting!();
			Assert.AreEqual("{\"TaskDock\":1}",_kit.GetBody().ToJsonString());
		}

		///<summary>Parity: the program reads this computer's settings again after each save, so what another computer changed in them counts at once.</summary>
		[TestMethod]
		public void Settings_AfterASave_WhatAnotherComputerChangedIsTakenOver_WhatThisOneChangedSinceStays() {
			long key=AddSettings();
			_kit.Rows.ChangeElsewhere(ApiRowTables.Get(typeof(B.ComputerPref)),key,"Zoom",110);
			B.ComputerPref computerPref=MakeSettings(key);
			computerPref.Zoom=110;
			B.ComputerPref computerPrefOld=computerPref.Copy();
			Action? actionWaiting=null;
			B.ComputerPref? computerPrefSent=null;
			B.ComputerPref? computerPrefStored=null;
			WorkstationSettingsQueue workstationSettingsQueue=new WorkstationSettingsQueue(x => actionWaiting=x,(sent,stored) => {
				computerPrefSent=sent;
				computerPrefStored=stored;
			});
			computerPref.TaskDock=1;
			workstationSettingsQueue.Save(computerPref,computerPrefOld);
			_kit.Rows.ChangeElsewhere(ApiRowTables.Get(typeof(B.ComputerPref)),key,"Zoom",0);//Reset Zoom
			_kit.Rows.ChangeElsewhere(ApiRowTables.Get(typeof(B.ComputerPref)),key,"GraphicsSimple","Simple2D");
			actionWaiting!();
			computerPref.TaskX=50;//here, since the save
			ApiWorkstations.TakeStored(computerPref,computerPrefSent!,computerPrefStored!);
			Assert.AreEqual((0,B.DrawingMode.Simple2D,1,50),(computerPref.Zoom,computerPref.GraphicsSimple,computerPref.TaskDock,computerPref.TaskX));
			//A change that waited since before the save still has the old zoom, and does not bring it back.
			B.ComputerPref computerPrefWaited=computerPrefOld.Copy();
			computerPrefWaited.TaskDock=1;
			computerPrefWaited.TaskY=60;
			workstationSettingsQueue.Save(computerPrefWaited,computerPrefOld);
			actionWaiting!();
			Assert.AreEqual("{\"TaskY\":60}",_kit.GetBody().ToJsonString());
		}

		[TestMethod]
		public void Settings_WhileTheApiIsAway_WaitForTheNextHeartbeat_ARefusalIsDropped() {
			long key=AddSettings();
			Action? actionWaiting=null;
			WorkstationSettingsQueue workstationSettingsQueue=new WorkstationSettingsQueue(x => actionWaiting=x);
			B.ComputerPref computerPref=MakeSettings(key);
			computerPref.Zoom=120;
			ApiRouting.FuncIsRoutedOverride=x => throw ApiAreaUnavailableException.MakeNotAnswering(x,"");
			//A build whose area is routed and whose API does not answer: the window's call returns, and nothing is lost.
			workstationSettingsQueue.Save(computerPref,MakeSettings(key));
			actionWaiting!();
			Assert.AreEqual(0,_kit.TakeRequests().Count);
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.SetupLists;
			workstationSettingsQueue.Retry();
			actionWaiting!();
			Assert.AreEqual(120,(int)_kit.Rows.Get(ApiRowTables.Get(typeof(B.ComputerPref)),key)!["Zoom"]!);
			//Refused: said in the log, and it does not come back with the next change.
			Lists.RefusalNext=new FakeSetupListsApi.Refusal(403,"forbidden","Not permitted.");
			Lists.Serve(ApiOperations.UpdateComputerPref,x => new JsonObject());
			Documents["/computerprefs/"+key]=_kit.Rows.Get(ApiRowTables.Get(typeof(B.ComputerPref)),key)!;
			computerPref.GraphicsSimple=B.DrawingMode.Simple2D;
			workstationSettingsQueue.Save(computerPref,MakeSettings(key));
			actionWaiting!();
			Lists.Serve(ApiOperations.UpdateComputerPref,x => x.Body.DeepClone(),x => "/computerprefs/"+key);
			computerPref.TaskDock=1;
			workstationSettingsQueue.Save(computerPref,MakeSettings(key));
			actionWaiting!();
			Assert.AreEqual("{\"TaskDock\":1}",_kit.GetBody().ToJsonString());
		}

		///<summary>What could not be saved for a while goes later without undoing what somebody changed elsewhere since, such as a zoom that was reset. What was changed here after that wins.</summary>
		[TestMethod]
		public void Settings_ThatWaited_DoNotUndoANewerChangeFromElsewhere() {
			long key=AddSettings();
			Action? actionWaiting=null;
			B.ComputerPref? computerPrefStored=null;
			WorkstationSettingsQueue workstationSettingsQueue=new WorkstationSettingsQueue(x => actionWaiting=x,(sent,stored) => computerPrefStored=stored);
			B.ComputerPref computerPref=MakeSettings(key);
			computerPref.Zoom=120;
			computerPref.TaskDock=1;
			ApiRouting.FuncIsRoutedOverride=x => throw ApiAreaUnavailableException.MakeNotAnswering(x,"");
			workstationSettingsQueue.Save(computerPref,MakeSettings(key));
			actionWaiting!();
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.SetupLists;
			_kit.Rows.ChangeElsewhere(ApiRowTables.Get(typeof(B.ComputerPref)),key,"Zoom",90);
			workstationSettingsQueue.Retry();
			actionWaiting!();
			Assert.AreEqual("{\"TaskDock\":1}",_kit.GetBody().ToJsonString());
			Assert.AreEqual(90,computerPrefStored!.Zoom);
			computerPref.Zoom=130;
			workstationSettingsQueue.Save(computerPref,MakeSettings(key));
			actionWaiting!();
			Assert.AreEqual(130,(int)_kit.Rows.Get(ApiRowTables.Get(typeof(B.ComputerPref)),key)!["Zoom"]!);
		}

		///<summary>Another computer's value won, and is known here. Setting the value from before once more is a new change: it was taken for the stored one, and never saved.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void Settings_TheValueFromBefore_SetAgainOnceTheOtherOneIsKnown_IsSaved(bool isLate) {
			long key=AddSettings();
			Action? actionWaiting=null;
			B.ComputerPref? computerPrefSent=null;
			B.ComputerPref? computerPrefStored=null;
			WorkstationSettingsQueue workstationSettingsQueue=new WorkstationSettingsQueue(x => actionWaiting=x,(sent,stored) => {
				computerPrefSent=sent;
				computerPrefStored=stored;
			});
			B.ComputerPref computerPref=MakeSettings(key);
			computerPref.Zoom=120;
			if(isLate) {
				ApiRouting.FuncIsRoutedOverride=x => throw ApiAreaUnavailableException.MakeNotAnswering(x,"");
			}
			workstationSettingsQueue.Save(computerPref,MakeSettings(key));
			actionWaiting!();
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.SetupLists;
			_kit.Rows.ChangeElsewhere(ApiRowTables.Get(typeof(B.ComputerPref)),key,"Zoom",90);
			if(isLate) {
				workstationSettingsQueue.Retry();
			}
			else {
				computerPref.TaskDock=1;
				workstationSettingsQueue.Save(computerPref,MakeSettings(key));
			}
			actionWaiting!();
			Assert.AreEqual(90,computerPrefStored!.Zoom,"The other one is newer.");
			//As ComputerPrefs.TakeSaved
			ApiWorkstations.TakeStored(computerPref,computerPrefSent!,computerPrefStored);
			B.ComputerPref computerPrefOld=computerPrefStored.Copy();
			Assert.AreEqual(90,computerPref.Zoom);
			computerPref.Zoom=120;
			workstationSettingsQueue.Save(computerPref,computerPrefOld);
			actionWaiting!();
			Assert.AreEqual(120,(int)_kit.Rows.Get(ApiRowTables.Get(typeof(B.ComputerPref)),key)!["Zoom"]!);
		}

		///<summary>A server that is starting or in trouble refuses nothing: the settings go later.</summary>
		[TestMethod]
		public void Settings_WhileTheServerIsInTrouble_WaitToo() {
			long key=AddSettings();
			Action? actionWaiting=null;
			WorkstationSettingsQueue workstationSettingsQueue=new WorkstationSettingsQueue(x => actionWaiting=x);
			B.ComputerPref computerPref=MakeSettings(key);
			computerPref.Zoom=120;
			ApiRouting.FuncIsRoutedOverride=x => throw new ApiException("getComputerPref",500,"internal_error","","An error.");
			workstationSettingsQueue.Save(computerPref,MakeSettings(key));
			actionWaiting!();
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.SetupLists;
			workstationSettingsQueue.Retry();
			actionWaiting!();
			Assert.AreEqual(120,(int)_kit.Rows.Get(ApiRowTables.Get(typeof(B.ComputerPref)),key)!["Zoom"]!);
		}

		[TestMethod]
		public void Settings_OfAComputerThatHasNone_AreAdded_ThenChanged() {
			Action? actionWaiting=null;
			WorkstationSettingsQueue workstationSettingsQueue=new WorkstationSettingsQueue(x => actionWaiting=x);
			B.ComputerPref computerPref=MakeSettings(0);
			workstationSettingsQueue.Save(computerPref,computerPref);
			B.ComputerPref computerPrefZoomed=MakeSettings(0);
			computerPrefZoomed.Zoom=120;
			workstationSettingsQueue.Save(computerPrefZoomed,computerPref);
			actionWaiting!();
			long key=workstationSettingsQueue.GetComputerPrefNum();
			AssertRequests("POST /computerprefs","GET /computerprefs/"+key,"PUT /computerprefs/"+key);
			JsonObject jsonObjectStored=_kit.Rows.Get(ApiRowTables.Get(typeof(B.ComputerPref)),key)!;
			Assert.AreEqual(COMPUTER,(string)jsonObjectStored["ComputerName"]!);
			Assert.AreEqual(900,(int)jsonObjectStored["TaskX"]!);
			Assert.AreEqual(120,(int)jsonObjectStored["Zoom"]!);
		}

		[TestMethod]
		public void Settings_AWindowSavedSomeOfThem_WhatWaits_NeitherUndoesThem_NorIsLost() {
			long key=AddSettings();
			Action? actionWaiting=null;
			WorkstationSettingsQueue workstationSettingsQueue=new WorkstationSettingsQueue(x => actionWaiting=x);
			B.ComputerPref computerPref=MakeSettings(key);
			computerPref.Zoom=120;
			workstationSettingsQueue.Save(computerPref,MakeSettings(key));
			B.ComputerPref computerPrefBefore=computerPref.Copy();
			computerPref.GraphicsSimple=B.DrawingMode.Simple2D;
			_kit.Rows.ChangeElsewhere(ApiRowTables.Get(typeof(B.ComputerPref)),key,"GraphicsSimple","Simple2D");//as Graphics saved it
			workstationSettingsQueue.NoteStored(computerPref,computerPrefBefore);
			actionWaiting!();
			Assert.AreEqual("{\"Zoom\":120}",_kit.GetBody().ToJsonString());
			Assert.AreEqual("Simple2D",(string)_kit.Rows.Get(ApiRowTables.Get(typeof(B.ComputerPref)),key)!["GraphicsSimple"]!);
		}

		[TestMethod]
		public void Settings_OfAnotherComputer_AreSavedAtOnce_AndRefusedToItsWindow() {
			long key=AddSettings();
			B.ComputerPref computerPref=MakeSettings(key);
			computerPref.ComputerName="WORKSTATION-2";
			B.ComputerPref computerPrefOld=computerPref.Copy();
			computerPref.GraphicsUseDirectX11=B.YN.No;
			Assert.IsTrue(B.ComputerPrefs.Update(computerPref,computerPrefOld));
			Assert.AreEqual("{\"GraphicsUseDirectX11\":\"No\"}",_kit.GetBody().ToJsonString());
			_kit.Rows.DeleteElsewhere(ApiRowTables.Get(typeof(B.ComputerPref)),key);
			computerPref.GraphicsUseDirectX11=B.YN.Yes;
			Assert.AreEqual(404,Assert.ThrowsExactly<ApiException>(() => B.ComputerPrefs.Update(computerPref,computerPrefOld)).Status);
		}
		#endregion Workstations

		#region Languages
		[TestMethod]
		public void Phrases_AreCollected_AndSentTogether_AndWaitWhileTheApiIsAway() {
			Lists.Serve(ApiOperations.CreateLanguages,x => null);
			PhraseQueue phraseQueue=new PhraseQueue(new TimersClock());
			for(int i=0;i<ApiLanguages.PhrasesMax+1;i++) {
				phraseQueue.Add(new B.Language { ClassType="FormExample",English="Phrase "+i });
			}
			ApiRouting.FuncIsRoutedOverride=x => throw ApiAreaUnavailableException.MakeNotAnswering(x,"");
			phraseQueue.Send();
			Assert.AreEqual(ApiLanguages.PhrasesMax+1,phraseQueue.CountQueued());
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.SetupLists;
			phraseQueue.Send();
			Assert.AreEqual(0,phraseQueue.CountQueued());
			Assert.AreEqual("{\"Items\":[{\"ClassType\":\"FormExample\",\"English\":\"Phrase 500\"}]}",_kit.GetBody().ToJsonString());
			AssertRequests("POST /languages/Add","POST /languages/Add");
			//Refused: dropped, not sent every half minute for ever.
			phraseQueue.Add(new B.Language { ClassType="FormExample",English="Phrase" });
			Lists.RefusalNext=new FakeSetupListsApi.Refusal(400,"validation_failed","The request is invalid.");
			phraseQueue.Send();
			Assert.AreEqual(0,phraseQueue.CountQueued());
		}

		[TestMethod]
		public void PhrasesDeleted_AndTranslationsSet() {
			Lists.Serve(ApiOperations.DeleteLanguages,x => null);
			Lists.Serve(ApiOperations.SetLanguagePat,x => null);
			ApiLanguages.DeletePhrases("FormExample",new List<string> { "Save","Cancel" });
			Assert.AreEqual("{\"Items\":[{\"ClassType\":\"FormExample\",\"English\":\"Save\"},{\"ClassType\":\"FormExample\",\"English\":\"Cancel\"}]}",_kit.GetBody().ToJsonString());
			ApiLanguages.SetPrefTranslation("RecallPostcardMessage","spa","");
			Assert.AreEqual("{\"Language\":\"spa\",\"PrefName\":\"RecallPostcardMessage\",\"Translation\":\"\"}",_kit.GetBody().ToJsonString(),"An empty message is kept.");
			ApiLanguages.SetEFormFieldTranslation(9,"spa","Nombre");
			Assert.AreEqual("{\"EFormFieldDefNum\":9,\"Language\":\"spa\",\"Translation\":\"Nombre\"}",_kit.GetBody().ToJsonString());
			AssertRequests("POST /languages/Delete","POST /languagepats/Set","POST /languagepats/Set");
		}
		#endregion Languages
	}
}
