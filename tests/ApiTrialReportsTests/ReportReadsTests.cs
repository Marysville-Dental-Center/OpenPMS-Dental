// READS-G10: the reports of the groups 1 and 2 (ReadGroup.Reports; tests/ApiTrialTests/ReadsTests.cs has what the three projects of the reads share).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using System.Text.Json.Nodes;
using ApiTrialTests;
using ApiTrialTests.Reads;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: DoNotParallelize]

namespace ApiTrialReportsTests {
	[TestClass]
	public class ReportReadsTests:ReadsTests {
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			MakeDatabases();
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			DropDatabases();
		}

		[TestMethod]
		public void DirectAgainstDirect_EveryReadAndUser_NoDifference() {
			CompareDirect(ReadGroup.Reports);
		}

		[TestMethod]
		public void DirectAgainstDirect_EveryReport_WithoutClinics() {
			CompareDirectWithoutClinics(ReadGroup.Reports);
		}

		[TestMethod]
		public void ThroughTheStandIn_EveryReadAndUser_NoDifference_AndTimes() {
			CompareThroughTheStandIn(ReadGroup.Reports);
		}

		#region One fault of each kind
		///<summary>An amount in a row, and a sum that does not fit the rows: each is told by its place.</summary>
		[TestMethod]
		public void AReport_AnAmount_AndASum_AreFound() {
			AssertFound(ReportReads.ADJUSTMENTS,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				JsonNode? jsonNodeRow=jsonObject["Tables"]![0]!["Rows"]!.AsArray().FirstOrDefault();
				if(jsonNodeRow!=null) {//the month without any has none
					jsonNodeRow[6]=0.01m;
				}
			},"DIFFERENT",@"result\.Date: [^:]*Amount");//a table by its title, which is the day here
			AssertFound(ReportReads.ADJUSTMENTS,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => jsonObject["Tables"]![0]!["Sums"]!["Amount"]=0.01m,"DIFFERENT",@"result\.Texts\.Text.*sums");
		}

		///<summary>A name in a row, and the second page.</summary>
		[TestMethod]
		public void AListOfTheReports_AName_AndTheNextPage_AreFound() {
			AssertFound(ReportReads.REFERRED,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				foreach(JsonNode? jsonNode in jsonObject["Items"]!.AsArray().Where(y => (long?)y!["RefAttachNum"]==8000001)) {
					jsonNode!["ReferralLName"]="Another";
				}
			},"DIFFERENT",@"result\.List\..*Referred To");
			AssertFound(ReportReads.REFERRED,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => jsonObject["Count"]=jsonObject["Items"]!.AsArray().Count,"DIFFERENT",@"Missing result\.List");
		}

		///<summary>A run that fails is told in a message, and no page opens.</summary>
		[TestMethod]
		public void AReportThatFails_IsFound() {
			AssertFound(ReportReads.ADJUSTMENTS,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => jsonObject["State"]="Failed","DIFFERENT",@"result\.Said",@"Column result\.Date: .*not there");
		}
		#endregion One fault of each kind
	}
}
