// API-READS, RD-2 (docs/port-notes/READS-RECALLS.md, sections 4 and 5): what the Billing List asks the OpenPMS API, and the answers of getBillingList and getStatementEdit made into what the windows draw. No
// database exists in this suite, so a read that still goes there fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.StatementsArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class BillingReadTests {
		private TasksKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(ApiPracticeTime.FromName("America/Los_Angeles").TimeZone,true);
			TasksKit.FillDefs(new B.Def { DefNum=21,Category=B.DefCat.BillingTypes,ItemName="Standard" });
		}

		[TestCleanup]
		public void TestCleanup() {
			TasksKit.FillDefs();
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_kit.Dispose();
		}

		private static string ToText(IEnumerable<(string name,string? value)> parameters) => string.Join("&",parameters.Select(x => x.name+"="+x.value));

		///<summary>Without dates the window asks from the year 1 to 2200, which is no limit.</summary>
		[TestMethod]
		public void TheQuestion_SaysOnlyWhatIsAsked() {
			Assert.AreEqual("Order=BillingType",ToText(BillingReads.OfBilling(false,0,DateTime.MinValue,new DateTime(2200,1,1),new List<long>())));
			Assert.AreEqual("IsSent=true&DateFrom=2026-03-01&DateTo=2026-03-02&ClinicNums=0,3&Order=Name",
				ToText(BillingReads.OfBilling(true,1,new DateTime(2026,3,1),new DateTime(2026,3,2),new List<long> { 0,3,3 })));
		}

		private static JsonObject MakeRow(long statementNum,decimal balTotal,decimal insEst,decimal payPlanDue,string? dateLastStatement=null,long? superFamily=null) {
			return new JsonObject { ["StatementNum"]=statementNum,["ETag"]="\"s1\"",["PatNum"]=5,["LName"]="Sample",["FName"]="Ann",["MiddleI"]="",["Preferred"]="Annie",["ClinicNum"]=null,["BillingType"]=21,
				["IsSent"]=false,["DateSent"]="2026-03-01",["Mode_"]="Email",["StatementType"]="NotSet",["LimitedCustomFamily"]="None",["SuperFamily"]=superFamily,["DateLastStatement"]=dateLastStatement,
				["BalTotal"]=balTotal,["InsEst"]=insEst,["PayPlanDue"]=payPlanDue };
		}

		private static JsonObject MakeAnswer(params JsonObject[] arrayRows) {
			return FakeTasksApi.FromNetwork(new JsonObject { ["Items"]=new JsonArray(arrayRows.Select(x => (JsonNode?)x).ToArray()),["Next"]=null,["Count"]=arrayRows.Length,
				["Covers"]=new JsonObject { ["PatNums"]=new JsonArray() },["ServerDateTime"]="2026-03-02T10:00:00-08:00" });
		}

		[TestMethod]
		public void TheBillingList_IsTheRowsOfToday() {
			DataTable table=BillingReads.ReadBilling(MakeAnswer(MakeRow(70,120.5m,20.25m,15m,"2026-02-01",superFamily:9),MakeRow(71,-3m,0m,0m)));
			string[] arrayNames=new[] { "StatementNum","PatNum","ClinicNum","SuperFamily","IsSent","mode","name","billingType","balTotal","insEst","amountDue","payPlanDue","lastStatement" };
			Assert.AreEqual("70|5|0|9|0|Email|Sample, 'Annie' Ann|Standard|120.50|20.25|100.25|15.00|"+new DateTime(2026,2,1).ToShortDateString(),string.Join("|",arrayNames.Select(x => table.Rows[0][x])));
			Assert.AreEqual("71|5|0|0|0|Email|Sample, 'Annie' Ann|Standard|-3.00||-3.00||",string.Join("|",arrayNames.Select(x => table.Rows[1][x])));
		}

		private static JsonObject MakeStatementEdit() {
			return FakeTasksApi.FromNetwork(new JsonObject {
				["Statement"]=new JsonObject { ["StatementNum"]=70,["PatNum"]=5,["ETag"]="\"s1\"",["DateSent"]="2026-03-01",["DateRangeFrom"]=null,["DateRangeTo"]=null,["Note"]="Thank you",["Mode_"]="Email",
					["IsSent"]=false,["SuperFamily"]=null,["DocNum"]=null,["StatementType"]="NotSet" },
				["Patient"]=new JsonObject { ["PatNum"]=5,["LName"]="Sample",["FName"]="Ann",["MiddleI"]="",["Preferred"]="",["Salutation"]="Ms. Sample",["Email"]="ann@example.com",["ClinicNum"]=null,["PriProv"]=3,
					["BillingType"]=21,["Guarantor"]=9 },
				["Guarantor"]=new JsonObject { ["PatNum"]=9,["SuperFamily"]=12,["HasSuperBilling"]=true },
				["SuperHead"]=null,["Document"]=null,["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(5) } });
		}

		[TestMethod]
		public void OneStatement_ComesWithItsPatientAndHeads() {
			StatementEditAnswer statementEditAnswer=BillingReads.ReadStatementEdit(MakeStatementEdit());
			Assert.AreEqual("70 Thank you Email \"s1\"",string.Join(" ",statementEditAnswer.Statement.StatementNum,statementEditAnswer.Statement.Note,statementEditAnswer.Statement.Mode_,statementEditAnswer.ETag));
			Assert.AreEqual("5 ann@example.com Ms. Sample 9",string.Join(" ",statementEditAnswer.Patient!.PatNum,statementEditAnswer.Patient.Email,statementEditAnswer.Patient.Salutation,statementEditAnswer.Patient.Guarantor));
			Assert.AreEqual("9 12 True",string.Join(" ",statementEditAnswer.Guarantor!.PatNum,statementEditAnswer.Guarantor.SuperFamily,statementEditAnswer.Guarantor.HasSuperBilling));
			Assert.IsNull(statementEditAnswer.SuperHead);
			Assert.AreEqual(0,statementEditAnswer.DocNum);
		}

		///<summary>Never an empty list, or a statement of 0, in place of an answer that cannot be read.</summary>
		[TestMethod]
		public void AnAnswerThatCannotBeUsed_IsRefused() {
			JsonObject jsonObjectList=MakeAnswer();
			jsonObjectList.Remove("Items");
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => BillingReads.ReadBilling(jsonObjectList)).Code);
			JsonObject jsonObjectRow=MakeAnswer(MakeRow(70,1m,0m,0m));
			jsonObjectRow["Items"]![0]!.AsObject().Remove("BalTotal");
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => BillingReads.ReadBilling(jsonObjectRow)).Code);
			JsonObject jsonObjectStatement=MakeStatementEdit();
			jsonObjectStatement.Remove("Statement");
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => BillingReads.ReadStatementEdit(jsonObjectStatement)).Code);
		}
	}
}
