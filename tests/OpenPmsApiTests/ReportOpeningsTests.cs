// API-READS, piece RD-8 (docs/port-notes/READS-REPORTS.md, "The lines of the Audit Trail"): when the OpenPMS API is told that one of the two reports with an operation of their own was opened. Synthetic data
// only; no database exists in this suite.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ReportsArea;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ReportOpeningsTests {
		private static readonly ApiOperation[] _arrayOperations=new[] { ApiOperations.ListProceduresReferred,ApiOperations.GetEraAutoProcessedReport };

		[TestInitialize]
		public void TestInitialize() {
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			ReportOpenings.FuncHasDatabaseOverride=() => false;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			ReportOpenings.FuncIsServedOverride=null;
			ReportOpenings.FuncHasDatabaseOverride=null;
			ReportLists.FuncAnswerOverride=null;
		}

		///<summary>One name stands for both reads. An API that has none is not told, since it would refuse the question.</summary>
		[TestMethod]
		public void OnlyAnApiWithTheFeature_IsTold() {
			SystemCapabilities systemCapabilities=FakeApiServer.MakeCapabilities();
			Assert.IsFalse(ReportOpenings.IsServed(systemCapabilities) || ReportOpenings.IsServed(null));
			SystemPart systemPart=new SystemPart { Name="openings",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/procedurelogs",Since="1.0",Features=new List<string> { "OpenedReports" } });
			systemCapabilities.Parts.Add(systemPart);
			Assert.IsTrue(ReportOpenings.IsServed(systemCapabilities));
			foreach(ApiOperation apiOperation in _arrayOperations) {
				ReportOpenings.FuncIsServedOverride=() => true;
				Assert.IsTrue(ReportOpenings.IsTold(apiOperation),apiOperation.OperationId);
				ReportOpenings.FuncIsServedOverride=() => false;
				Assert.IsFalse(ReportOpenings.IsTold(apiOperation),apiOperation.OperationId);
				ReportOpenings.FuncIsServedOverride=() => true;
				ApiRouting.FuncIsReadRoutedOverride=x => false;
				Assert.IsFalse(ReportOpenings.IsTold(apiOperation),"Read from the database: the API is not asked at all.");
				ApiRouting.FuncIsReadRoutedOverride=x => true;
			}
			Assert.ThrowsExactly<ArgumentException>(() => ReportOpenings.IsTold(ApiOperations.GetEraList));
		}

		[TestMethod]
		public void ReferredProcedures_OnlyTheFirstPage_IsTheOpening() {
			List<string> listOpened=new List<string>();
			ReportLists.FuncAnswerOverride=apiCall => {
				Dictionary<string,string> dictQuery=apiCall.Query!.ToDictionary(x => x.Key,x => x.Value);
				listOpened.Add(dictQuery["Offset"]+" "+dictQuery.GetValueOrDefault("Opened","-"));
				return new ProceduresReferred { Count=2,Items=new List<ProcedureReferred> { new ProcedureReferred() } };
			};
			DateTime date=new DateTime(2026,11,20);
			Assert.AreEqual(2,ReportLists.GetProceduresReferred(date,date,withCompleted:false,isOpening:true).Count);
			Assert.AreEqual(2,ReportLists.GetProceduresReferred(date,date,withCompleted:false).Count);
			Assert.AreEqual("0 true,1 -,0 -,1 -",string.Join(",",listOpened));
		}

		///<summary>Neither told nor written: the report goes on.</summary>
		[TestMethod]
		public void WithoutTheFeature_AndWithoutADatabase_ThereIsNoLine_AndNoError() {
			using DatabaseGuard.Scope scope=DatabaseGuard.On();
			ReportOpenings.Enter(EnumPermType.Reports,"ReferredProcTracking report run.");
			OpenPmsDental.ReportRunL.LogOpened(DisplayReports.ReportNames.EraAutoProcessed,"ERAs Automatically Processed report run.");
			Assert.AreEqual("",string.Join("\r\n",scope.Refusals));
		}
	}
}
