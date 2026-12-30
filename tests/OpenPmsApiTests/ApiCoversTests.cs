// API-READS (docs/specs/api-reads.md, section 4.3): the two shapes of Covers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiCoversTests {
		private static IReadOnlyCollection<long> Read(ApiOperation apiOperation,string json) => ApiCovers.Read(apiOperation,JsonNode.Parse(json)!.AsObject());

		[TestMethod]
		public void BothShapes_AreTheSamePatients_ToAScreen() {
			ApiChangedBy apiChangedBy=new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.PatNum,"patient.*") });
			foreach((ApiOperation apiOperation,string json) in new[] {
				(ApiOperations.GetFamilyModule,"{\"Covers\":[4,7,9007199254740993]}"),
				(ApiOperations.GetAppointmentPeriod,"{\"Covers\":{\"PatNums\":[4,7,9007199254740993]}}"),
				(ApiOperations.GetWaitingRoom,"{\"Covers\":{\"PatNums\":[4,7,7,9007199254740993],\"Later\":true}}"),
			}) {
				IReadOnlyCollection<long> patNums=Read(apiOperation,json);
				CollectionAssert.AreEqual(new long[] { 4,7,9007199254740993 },patNums.OrderBy(x => x).ToArray(),apiOperation.OperationId);
				ApiScreenScope apiScreenScope=new ApiScreenScope(new long[] { 1 }).WithPatients(patNums);
				Assert.IsTrue(apiChangedBy.IsConcerned(new ApiEvent { Type="patient.updated",PatNum=7 },apiScreenScope),apiOperation.OperationId);
				Assert.IsFalse(apiChangedBy.IsConcerned(new ApiEvent { Type="patient.updated",PatNum=8 },apiScreenScope),apiOperation.OperationId);
			}
			Assert.AreEqual(0,Read(ApiOperations.GetFamilyModule,"{\"Covers\":[]}").Count);
			Assert.AreEqual(0,Read(ApiOperations.GetWaitingRoom,"{\"Covers\":{\"PatNums\":[]}}").Count);
		}

		[TestMethod]
		public void TaskListsAndUsers_AreAList_OrAny() {
			IReadOnlyCollection<long>? ReadLists(string json) => ApiCovers.ReadList(ApiOperations.GetTaskView,JsonNode.Parse(json)!.AsObject(),"TaskListNums");
			CollectionAssert.AreEqual(new long[] { 0,7654321 },ReadLists("{\"TaskListNums\":[7654321,0]}")!.OrderBy(x => x).ToArray());
			Assert.AreEqual(0,ReadLists("{\"TaskListNums\":[]}")!.Count);
			Assert.IsNull(ReadLists("{\"TaskListNums\":null}"));
			foreach(string json in new[] { "{}","{\"TaskListNums\":7654321}","{\"TaskListNums\":[null]}","{\"TaskListNums\":[\"7654321\"]}","{\"TaskListNums\":{}}" }) {
				ApiException apiException=Assert.ThrowsExactly<ApiException>(() => ReadLists(json),json);
				StringAssert.Contains(apiException.Message,"TaskListNums");
				Assert.IsFalse(apiException.Message.Contains("7654321",StringComparison.Ordinal),json);
			}
		}

		///<summary>Never read as nobody. The error names the member, not what stood in it.</summary>
		///<summary>Of a screen whose answer says nothing of patients, the path has to say who it is, or it would not hear of them.</summary>
		[TestMethod]
		public void AScreenWithoutCovers_HasItsPatientInThePath() {
			List<ApiOperation> listWithout=ApiOperations.All.Where(x => x.ChangedBy!=null && x.ChangedBy.ListEvents.Any(y => y.By==ApiChangedByMember.PatNum) && x.TypeResponse?.GetProperty("Covers")==null).ToList();
			//The reminders of a patient are asked for once by a plain reader (ReminderRules.GetRemindersForPatient): no window follows them, and their answer names no patient
			Assert.AreEqual("",string.Join(",",listWithout.Where(x => !ApiCovers.IsOfPatientInPath(x) && x!=ApiOperations.ListReminderRulesForPatient).Select(x => x.OperationId)));
			CollectionAssert.Contains(listWithout,ApiOperations.GetOrthoChartWindow);
			Assert.IsFalse(ApiCovers.IsOfPatientInPath(ApiOperations.GetAccountModule),"Its answer names all patients of the account.");
		}

		[TestMethod]
		public void AnotherShape_IsRefused() {
			foreach(string json in new[] {
				"{}","{\"Covers\":null}","{\"Covers\":7654321}","{\"Covers\":\"7654321\"}","{\"Covers\":{}}","{\"Covers\":{\"PatNums\":null}}","{\"Covers\":{\"PatNums\":7654321}}",
				"{\"Covers\":{\"PatNums\":{\"PatNums\":[7654321]}}}","{\"Covers\":{\"patNums\":[7654321]}}","{\"Covers\":[4,\"7654321\"]}","{\"Covers\":[4,null]}","{\"Covers\":[[7654321]]}",
				"{\"Covers\":[{\"PatNum\":7654321}]}","{\"Covers\":[7654321.5]}","{\"Covers\":[76543210000000000000]}",
			}) {
				ApiException apiException=Assert.ThrowsExactly<ApiException>(() => Read(ApiOperations.GetWaitingRoom,json),json);
				StringAssert.Contains(apiException.Message,"Covers");
				Assert.IsFalse(apiException.Message.Contains("7654321",StringComparison.Ordinal),json);
			}
		}
	}
}
