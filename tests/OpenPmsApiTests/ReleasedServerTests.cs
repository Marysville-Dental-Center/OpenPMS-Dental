// Server 1.0.0 (ReleasedServers/1.0.0.txt) with this program's client: after each new generation of the client these tests say what the released server would refuse, or leave out of an answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ReleasedServerTests {
		private const string WhatToDo="The server of a practice may be that one. ";

		///<summary>An operation of a later server needs a feature that the program asks for before it uses it.</summary>
		[TestMethod]
		public void EachOperation_IsServedAsItIsAsked_OrKnownAsLater() {
			List<string> listLater=ApiOperations.All.Select(x => x.OperationId).Where(x => !ReleasedServer.Oldest.IsKnown(x)).ToList();
			CollectionAssert.AreEquivalent(new[] { "postCanadianEob","retryHL7Msg","saveImageShares","sendHl7Charges" },listLater,WhatToDo+"Use a new operation only behind its feature, and name it here.");
			string[] arrayMoved=ApiOperations.All.Where(x => ReleasedServer.Oldest.IsKnown(x.OperationId) && ReleasedServer.Oldest.GetCall(x.OperationId)!=x.Method+" "+x.PathTemplate).Select(x => x.OperationId).ToArray();
			Assert.AreEqual("",string.Join(", ",arrayMoved),"At another address.");
			//Such a save needs the version from a read, and that server's answer may have none.
			Assert.AreEqual("",string.Join(", ",ApiOperations.All.Where(x => x.RequiresIfMatch && ReleasedServer.Oldest.IsKnown(x.OperationId) && !ReleasedServer.Oldest.IsIfMatchTaken(x.OperationId)).Select(x => x.OperationId)),
				WhatToDo+"It knows no version (If-Match) for these.");
		}

		///<summary>PatientSiteNum (2027-01-01): Edit Procedure would not have opened.</summary>
		[TestMethod]
		public void NoAnswer_IsRefusedForWhatCameLater() {
			Assert.AreEqual("",Find(ReleasedServer.Oldest.FindDemanded),WhatToDo+"Its answer could not be read. The specification says of such a member \"Left out by a server from before it\", which the generator knows (LEFT_OUT_BEFORE).");
		}

		[TestMethod]
		public void NoRequest_AlwaysHasWhatCameLater() {
			Assert.AreEqual("",Find(ReleasedServer.Oldest.FindAlwaysSent),WhatToDo+"It would refuse each of these requests.");
		}

		///<summary>ChangedWhole puts the value as it was read beside each member that the client has one for, by itself.</summary>
		[TestMethod]
		public void WhatIsPutBesideAValue_IsTakenByThatServer() {
			List<string> listFound=new List<string>();
			foreach(ApiOperation apiOperation in ApiOperations.All.Where(x => x.TypeRequest!=null && ReleasedServer.Oldest.IsKnown(x.OperationId))) {
				JsonObject Make(string value) {
					return new JsonObject(apiOperation.TypeRequest!.GetProperties().Where(x => apiOperation.TypeRequest!.GetProperty(x.Name+"Old")!=null)
						.Select(x => new KeyValuePair<string,JsonNode?>(x.Name,value)));
				}
				JsonObject body=ChangedWhole.WithOld(apiOperation,Make("new"),Make("old"));
				if(body.Count>0) {
					listFound.AddRange(ReleasedServer.Oldest.FindProblems(new ApiCall(apiOperation) { Body=body }));
				}
			}
			Assert.AreEqual("",string.Join("\r\n",listFound),WhatToDo+"It refuses a member that it does not know: name the operation in ChangedWhole's list of what only a later server takes.");
		}

		private static string Find(Func<ApiOperation,IEnumerable<string>> funcFind) {
			return string.Join("\r\n",ApiOperations.All.Where(x => ReleasedServer.Oldest.IsKnown(x.OperationId)).SelectMany(x => funcFind(x).Select(y => x.OperationId+" "+y)));
		}

		///<summary>A made-up server that knows less of one save.</summary>
		[TestMethod]
		public void AClientThatCameLater_IsFound() {
			ReleasedServer releasedServer=new ReleasedServer(new[] { "# made up",
				"{\"Operation\":\"setPayPeriodNote\",\"Call\":\"POST /x\",\"Body\":{\"members\":{\"Note\":\"\"},\"required\":[]},\"Answer\":{\"members\":{\"Note\":\"\",\"EmployeeNum\":\"\"},\"required\":[\"Note\"]}}" });
			CollectionAssert.Contains(releasedServer.FindAlwaysSent(ApiOperations.SetPayPeriodNote).ToList(),"EmployeeNum");
			CollectionAssert.DoesNotContain(releasedServer.FindAlwaysSent(ApiOperations.SetPayPeriodNote).ToList(),"Note");
			CollectionAssert.DoesNotContain(releasedServer.FindAlwaysSent(ApiOperations.SetPayPeriodNote).ToList(),"NoteOld","Only when somebody sets it.");
			CollectionAssert.Contains(releasedServer.FindDemanded(ApiOperations.SetPayPeriodNote).ToList(),"EmployeeNum","It may leave it out.");
			CollectionAssert.DoesNotContain(releasedServer.FindDemanded(ApiOperations.SetPayPeriodNote).ToList(),"Note");
		}

		///<summary>The check itself, and that it stands at the place where every request goes out.</summary>
		[TestMethod]
		public void WhatThatServerDoesNotKnow_IsFound_WhereverItStands() {
			string Problems(ApiOperation apiOperation,object? body,params (string name,string value)[] arrayQuery) {
				return string.Join(", ",ReleasedServer.Oldest.FindProblems(new ApiCall(apiOperation) { Body=body,Query=arrayQuery.Select(x => KeyValuePair.Create(x.name,x.value)).ToList() }));
			}
			Assert.AreEqual("",Problems(ApiOperations.SaveMedicalHistory,new SaveMedicalHistoryRequest { Medical="New" }));
			Assert.AreEqual("saveMedicalHistory MedicalOld",Problems(ApiOperations.SaveMedicalHistory,new SaveMedicalHistoryRequest { Medical="New",MedicalOld="Old" }));
			Assert.AreEqual("getEtransMessageText ?ForClaim",Problems(ApiOperations.GetEtransMessageText,null,("ForPrint","true"),("ForClaim","true")));
			Assert.AreEqual("createProcedures Entries[].Visit",Problems(ApiOperations.CreateProcedures,new JsonObject { ["Entries"]=new JsonArray(new JsonObject(),new JsonObject { ["Visit"]=1 }) }));
			Assert.AreEqual("beginLegacyRequest Kind=ClaimReversal",Problems(ApiOperations.BeginLegacyRequest,new JsonObject { ["Kind"]="ClaimReversal" }));
			Assert.AreEqual("postCanadianEob",Problems(ApiOperations.PostCanadianEob,new PostCanadianEobRequest()));
			try {
				ChangedWhole.FuncIsAsReadComparedOverride=() => true;
				Assert.AreEqual("",Problems(ApiOperations.SaveMedicalHistory,new SaveMedicalHistoryRequest { Medical="New",MedicalOld="Old" }),"A test that plays a later server.");
			}
			finally {
				ChangedWhole.FuncIsAsReadComparedOverride=null;
			}
			Assert.IsNotNull(ApiTransport.ActionSendingForTests,"Every request of this suite is looked at.");
		}
	}
}
