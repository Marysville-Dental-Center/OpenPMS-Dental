// A save that the API takes whole, put together from what the window showed, what is there, and what is stored now (ChangedWhole; docs/port-notes/LOST-CHANGES.md). Against the fake API, without a database.
// Synthetic data only.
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
	public class ChangedWholeTests {
		private static readonly ApiOperation _apiOperation=ApiOperations.SetRecallTypeTriggers;

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiRecalls.FuncGetSessionOverride=null;
		}

		private static JsonObject Parse(string json) {
			return JsonNode.Parse(json.Replace('\'','"'))!.AsObject();
		}

		private static string Merge(string typed,string shown,string stored) {
			return ChangedWhole.Merge(_apiOperation,"item",Parse(typed),Parse(shown),Parse(stored)).ToJsonString().Replace('"','\'');
		}

		#region Merging
		[TestMethod]
		public void ASet_WhatWasAddedAndTakenOutHere_ComesToWhatIsStoredNow() {
			Assert.AreEqual("{'Codes':[2,9,3]}",Merge("{'Codes':[2,3]}","{'Codes':[1,2]}","{'Codes':[1,2,9]}"));
			Assert.AreEqual("{'Codes':[1,2]}",Merge("{'Codes':[1,2]}","{'Codes':[1,2]}","{'Codes':[1,2]}"));
			Assert.AreEqual("{'Codes':[9]}",Merge("{'Codes':[1]}","{'Codes':[1]}","{'Codes':[9]}"),"Not touched here.");
			Assert.AreEqual("{'Codes':[3]}",Merge("{'Codes':[2,3]}","{'Codes':[1,2]}","{'Codes':[]}"),"What somebody else took out stays out.");
			Assert.AreEqual("{'Codes':[3,9]}",Merge("{'Codes':[1,3]}","{'Codes':[1]}","{'Codes':[3,9]}"),"Both added the same.");
		}

		[TestMethod]
		public void AValue_ChangedByOne_IsTheirs_ChangedByBoth_IsAskedAbout() {
			Assert.AreEqual("{'Note':'Theirs','Count':2}",Merge("{'Note':'Old','Count':2}","{'Note':'Old','Count':1}","{'Note':'Theirs','Count':1}"));
			Assert.AreEqual("{'Note':'Same'}",Merge("{'Note':'Same'}","{'Note':'Old'}","{'Note':'Same'}"));
			JsonObject shown=Parse("{'Note':'Old','Count':1}");
			JsonObject typed=Parse("{'Note':'Mine','Count':1}");
			JsonObject stored=Parse("{'Note':'Theirs','Count':5}");
			List<string> listTaken=new List<string>();
			ApiFieldsChangedException ex=Assert.ThrowsExactly<ApiFieldsChangedException>(() => ChangedWhole.Merge(_apiOperation,"item",typed,shown,stored,(name,value) => listTaken.Add(name+" "+value)));
			Assert.AreEqual("Note: Theirs",string.Join(", ",ex.Stored.Select(x => x.Key+": "+x.Value)));
			ex.Accept();
			Assert.AreEqual("Note Theirs",listTaken.Single());
			Assert.AreEqual("{\"Note\":\"Mine\",\"Count\":5}",ChangedWhole.Merge(_apiOperation,"item",typed,shown,stored).ToJsonString());
			stored["Note"]="Theirs again";
			Assert.ThrowsExactly<ApiFieldsChangedException>(() => ChangedWhole.Merge(_apiOperation,"item",typed,shown,stored));
		}

		[TestMethod]
		public void Records_AreMergedOneByOne() {
			const string SHOWN="{'Rows':[{'Num':1,'Qty':1},{'Num':2,'Qty':1},{'Num':3,'Qty':1}]}";
			//here: the first changed, the second taken out, one added without a number; there: the third changed, one added
			Assert.AreEqual("{'Rows':[{'Num':1,'Qty':5},{'Num':3,'Qty':7},{'Num':4,'Qty':1},{'Num':null,'Qty':2}]}",Merge("{'Rows':[{'Num':1,'Qty':5},{'Num':3,'Qty':1},{'Num':null,'Qty':2}]}",SHOWN,
				"{'Rows':[{'Num':1,'Qty':1},{'Num':2,'Qty':1},{'Num':3,'Qty':7},{'Num':4,'Qty':1}]}"));
			//the order changed here, a value there
			Assert.AreEqual("{'Rows':[{'Num':3,'Qty':7},{'Num':1,'Qty':1},{'Num':2,'Qty':1}]}",Merge("{'Rows':[{'Num':3,'Qty':1},{'Num':1,'Qty':1},{'Num':2,'Qty':1}]}",SHOWN,
				"{'Rows':[{'Num':1,'Qty':1},{'Num':2,'Qty':1},{'Num':3,'Qty':7}]}"));
		}

		///<summary>"Yes" writes over the record that was asked about, and over nothing else that somebody else did.</summary>
		[TestMethod]
		public void ARecord_ChangedByBoth_IsAskedAbout_AndYesLeavesTheirOthers() {
			JsonObject shown=Parse("{'Rows':[{'Num':1,'Qty':1},{'Num':2,'Qty':1}]}");
			JsonObject typed=Parse("{'Rows':[{'Num':1,'Qty':5},{'Num':2,'Qty':1}]}");
			JsonObject stored=Parse("{'Rows':[{'Num':1,'Qty':3},{'Num':2,'Qty':8},{'Num':4,'Qty':1}]}");
			ApiFieldsChangedException ex=Assert.ThrowsExactly<ApiFieldsChangedException>(() => ChangedWhole.Merge(_apiOperation,"item",typed,shown,stored));
			Assert.AreEqual("Rows",ex.Stored.Single().Key);
			ex.Accept();
			Assert.AreEqual("{\"Rows\":[{\"Num\":1,\"Qty\":5},{\"Num\":2,\"Qty\":8},{\"Num\":4,\"Qty\":1}]}",ChangedWhole.Merge(_apiOperation,"item",typed,shown,stored).ToJsonString());
			//changed here, taken out there
			stored=Parse("{'Rows':[{'Num':2,'Qty':1}]}");
			shown=Parse("{'Rows':[{'Num':1,'Qty':1},{'Num':2,'Qty':1}]}");
			ex=Assert.ThrowsExactly<ApiFieldsChangedException>(() => ChangedWhole.Merge(_apiOperation,"item",typed,shown,stored));
			ex.Accept();
			Assert.AreEqual("{\"Rows\":[{\"Num\":1,\"Qty\":5},{\"Num\":2,\"Qty\":1}]}",ChangedWhole.Merge(_apiOperation,"item",typed,shown,stored).ToJsonString());
		}

		///<summary>A window makes the request as it was shown anew at each try: without what "Yes" took over, it asked again and again.</summary>
		[TestMethod]
		public void ARecord_AfterYes_IsNotAskedAboutAgain() {
			JsonNode? rowsShown=Parse("{'Rows':[{'Num':1,'Qty':1},{'Num':2,'Qty':1}]}")["Rows"]!.DeepClone();
			List<string> listSent=new List<string>();
			void Save() => ChangedWhole.Save(_apiOperation,"item",Parse("{'Rows':[{'Num':1,'Qty':5},{'Num':2,'Qty':1}]}"),new JsonObject { ["Rows"]=rowsShown!.DeepClone() },
				() => Parse("{'Rows':[{'Num':1,'Qty':3},{'Num':2,'Qty':8}]}"),x => listSent.Add(x.ToJsonString()),(name,value) => rowsShown=value!.DeepClone());
			ApiFieldsChangedException ex=Assert.ThrowsExactly<ApiFieldsChangedException>(Save);
			ex.Accept();
			Save();
			Assert.AreEqual("{\"Rows\":[{\"Num\":1,\"Qty\":5},{\"Num\":2,\"Qty\":8}]}",listSent.Single());
		}

		[TestMethod]
		public void TwoRecordsWithOneNumber_AreOneValue() {
			Assert.AreEqual("{'Rows':[{'Num':1,'Qty':1},{'Num':1,'Qty':2}]}",Merge("{'Rows':[{'Num':1,'Qty':1},{'Num':1,'Qty':2}]}","{'Rows':[{'Num':1,'Qty':1}]}","{'Rows':[{'Num':1,'Qty':1}]}"));
			Assert.ThrowsExactly<ApiFieldsChangedException>(() => Merge("{'Rows':[{'Num':1,'Qty':1},{'Num':1,'Qty':2}]}","{'Rows':[{'Num':1,'Qty':1}]}","{'Rows':[{'Num':3,'Qty':1}]}"));
		}

		[TestMethod]
		public void TheOrder_ChangedByBoth_IsAskedAbout() {
			JsonObject shown=Parse("{'Rows':[{'Num':1},{'Num':2},{'Num':3}]}");
			JsonObject typed=Parse("{'Rows':[{'Num':3},{'Num':1},{'Num':2}]}");
			JsonObject stored=Parse("{'Rows':[{'Num':2},{'Num':1},{'Num':3}]}");
			ApiFieldsChangedException ex=Assert.ThrowsExactly<ApiFieldsChangedException>(() => ChangedWhole.Merge(_apiOperation,"item",typed,shown,stored));
			ex.Accept();
			Assert.AreEqual(typed.ToJsonString(),ChangedWhole.Merge(_apiOperation,"item",typed,shown,stored).ToJsonString());
		}
		#endregion Merging

		#region Saves
		[TestMethod]
		public void ASave_ReadsAndSendsOnlyWhatIsNeeded() {
			int countRead=0;
			List<string> listSent=new List<string>();
			JsonObject stored=Parse("{'Codes':[1,2]}");
			JsonObject? Save(string typed,string shown) {
				return ChangedWhole.Save(_apiOperation,"item",Parse(typed),Parse(shown),() => {
					countRead++;
					return stored;
				},x => listSent.Add(x.ToJsonString()));
			}
			Assert.IsNull(Save("{'Codes':[1,2]}","{'Codes':[1,2]}"));
			Assert.AreEqual(0,countRead);
			Assert.AreEqual("{\"Codes\":[1,2,3]}",Save("{'Codes':[1,2,3]}","{'Codes':[1,2]}")!.ToJsonString());
			Assert.AreEqual("{\"Codes\":[1,2,3]}",listSent.Single());
			stored=Parse("{'Codes':[1,2,3]}");
			Assert.IsNotNull(Save("{'Codes':[1,2,3]}","{'Codes':[1,2]}"),"The answer was lost.");
			Assert.AreEqual(1,listSent.Count,"It is stored already.");
		}

		///<summary>The API's own comparison as it writes: read again, and merged again. Not for ever.</summary>
		[TestMethod]
		public void ChangedBetweenTheReadingAndTheSave_IsReadAgain() {
			JsonObject stored=Parse("{'Codes':[1]}");
			List<string> listSent=new List<string>();
			int countRefused=1;
			void Send(JsonObject jsonObject) {
				listSent.Add(jsonObject.ToJsonString());
				if(countRefused-->0) {
					stored=Parse("{'Codes':[1,9]}");
					throw new ApiException(_apiOperation.OperationId,409,ChangedWhole.CodeChangedElsewhere,"req-1","It was changed.");
				}
			}
			ChangedWhole.Save(_apiOperation,"item",Parse("{'Codes':[1,2]}"),Parse("{'Codes':[1]}"),() => stored,Send);
			Assert.AreEqual("{\"Codes\":[1,2]} {\"Codes\":[1,9,2]}",string.Join(" ",listSent));
			countRefused=9;
			listSent.Clear();
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => ChangedWhole.Save(_apiOperation,"item",Parse("{'Codes':[1,2]}"),Parse("{'Codes':[1]}"),() => stored,Send));
			Assert.AreEqual(3,listSent.Count);
			ApiException exOther=new ApiException(_apiOperation.OperationId,409,"in_use","req-1","It is used.");
			Assert.AreSame(exOther,Assert.ThrowsExactly<ApiException>(() => ChangedWhole.Try("item",() => throw exOther)));
		}

		[TestMethod]
		public void TheValueAsItWasRead_GoesBesideEachMemberThatIsTakenWithIt() {
			JsonObject body=Parse("{'EmployeeNum':5,'Note':'Mine','Codes':[1]}");
			JsonObject stored=Parse("{'EmployeeNum':5,'Note':null}");
			Assert.AreEqual("{\"EmployeeNum\":5,\"Note\":\"Mine\",\"Codes\":[1],\"NoteOld\":null}",ChangedWhole.WithOld(body,stored,x => x=="NoteOld" || x=="CodesOld").ToJsonString());
			Assert.AreEqual(body.ToJsonString(),ChangedWhole.WithOld(body,stored,x => false).ToJsonString());
			Assert.AreEqual(3,body.Count,"The body itself stays.");
		}

		///<summary>Server 1.0.0 refuses a member that it does not know.</summary>
		[TestMethod]
		public void TheValueAsItWasRead_IsSentOnlyToAServerThatTakesIt() {
			try {
				foreach(ApiOperation apiOperation in new[] { ApiOperations.SetPayPeriodNote,ApiOperations.SaveMedicalHistory,ApiOperations.SetLanguagePat }) {
					string name=apiOperation==ApiOperations.SetPayPeriodNote ? "Note" : (apiOperation==ApiOperations.SaveMedicalHistory ? "Medical" : "Translation");
					JsonObject Sent() {
						return ChangedWhole.WithOld(apiOperation,new JsonObject { [name]="Mine" },new JsonObject { [name]="Old" });
					}
					ChangedWhole.FuncIsAsReadComparedOverride=null;
					Assert.AreEqual("{\""+name+"\":\"Mine\"}",Sent().ToJsonString(),"Nobody knows what the server takes.");
					ChangedWhole.FuncIsAsReadComparedOverride=() => false;
					Assert.AreEqual("{\""+name+"\":\"Mine\"}",Sent().ToJsonString());
					ChangedWhole.FuncIsAsReadComparedOverride=() => true;
					Assert.AreEqual("{\""+name+"\":\"Mine\",\""+name+"Old\":\"Old\"}",Sent().ToJsonString());
				}
			}
			finally {
				ChangedWhole.FuncIsAsReadComparedOverride=null;
			}
		}
		#endregion Saves

		#region The windows' saves
		[TestMethod]
		public void RecallTriggers_WhatSomebodyElseAdded_Stays() {
			using ClinicalKit kit=new ClinicalKit();
			ApiRecalls.FuncGetSessionOverride=ApiRows.FuncGetSessionOverride;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Recalls;
			kit.Api.Serve(ApiOperations.SetRecallTypeTriggers,call => new JsonObject { ["Items"]=new JsonArray(),["Next"]=null,["ServerDateTime"]="2026-12-28T09:00:00Z" });
			ApiRecalls.SetTriggers(3,new long[] { 11,13 },new long[] { 11,12 },() => new long[] { 11,12,14 });
			Assert.AreEqual("11,14,13",string.Join(",",kit.GetBody()["CodeNums"]!.AsArray().Select(x => (long)x!)));
			Assert.AreEqual("POST /recalltypes/3/Triggers",string.Join(" | ",kit.TakeRequests()));
			ApiRecalls.SetTriggers(3,new long[] { 12,11 },new long[] { 12,11 },() => throw new InvalidOperationException("Nothing was changed."));
			Assert.AreEqual(0,kit.TakeRequests().Count);
		}

		[TestMethod]
		public void LinkedDefinitions_WhatSomebodyElseAdded_Stays() {
			using ClinicalKit kit=new ClinicalKit();
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.SetupLists;
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.SetupLists;
			kit.Api.Serve(ApiRowTables.Get<B.DefLink>().List!,call => new JsonObject { ["Items"]=new JsonArray(new[] { 11L,12L,14L }.Select(x => (JsonNode?)ClinicalKit.ToJson(
				new B.DefLink { DefLinkNum=x,DefNum=x,FKey=3,LinkType=B.DefLinkType.RecallType })).ToArray()),["Next"]=null });
			kit.Api.Serve(ApiOperations.SetDefLinks,call => new JsonObject { ["Items"]=new JsonArray() });
			List<B.DefLink> listShown=new List<B.DefLink> { new B.DefLink { DefNum=11,FKey=3 },new B.DefLink { DefNum=12,FKey=3 } };
			Assert.IsTrue(B.DefLinks.SetLinks(B.DefLinkType.RecallType,3,new List<long> { 12,13 },listShown));
			ClinicalKit.AssertJson("{\"LinkType\":\"RecallType\",\"FKey\":3,\"DefNums\":[12,14,13]}",kit.GetBody());
		}
		#endregion The windows' saves
	}
}
