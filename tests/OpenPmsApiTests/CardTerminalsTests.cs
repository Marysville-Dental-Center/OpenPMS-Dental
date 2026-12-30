// The card windows (docs/specs/api-card-windows.md): what the setup windows of PayConnect and Global Payments V2 ask through the OpenPMS API: the terminals, a terminal's state, Test connection. Against the
// fake API; no card company is contacted. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CardTerminalsTests {
		private LedgerApiKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new LedgerApiKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			Assert.IsFalse(_kit.ListLog.Any(x => x.Contains("synthetic-secret")),"What was typed is in no log.");
			_kit.Dispose();
		}

		private void ServeTest(JsonObject jsonObject) {
			jsonObject["ProgramNum"]=5;
			jsonObject["ClinicNum"]=3;
			jsonObject["DateTimeTested"]="2026-12-01T09:00:00-08:00";
			_kit.Api.Serve(ApiOperations.TestSystemProgramLink,call => jsonObject.DeepClone());
		}

		[TestMethod]
		public void Terminals_AreAskedWithWhatIsTyped_AndABlankFieldIsLeftOut() {
			_kit.Api.Serve(ApiOperations.ListCardTerminals,call => new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["TerminalID"]="T-1",["Name"]="Front desk" }) });
			var listTerminals=CardTerminals.GetAtPayConnect(3,"synthetic-key"," ",isSandbox:true);
			Assert.AreEqual("T-1 Front desk",string.Join(",",listTerminals.Select(x => x.terminalID+" "+x.name)));
			JsonObject jsonObject=_kit.GetBody();
			Assert.AreEqual("3 synthetic-key True",jsonObject["ClinicNum"]+" "+jsonObject["ApiKey"]+" "+(bool)jsonObject["IsSandbox"]!);
			Assert.IsNull(jsonObject["Secret"],"the stored one");
		}

		[TestMethod]
		public void Check_GivesTheCompanysWordForTheTerminal() {
			_kit.Api.Serve(ApiOperations.CheckCardTerminal,call => new JsonObject { ["Status"]="online" });
			Assert.AreEqual("online",CardTerminals.Check(0,"T-2","","",isSandbox:false));
			Assert.AreEqual("T-2",(string?)_kit.GetBody()["TerminalID"]);
		}

		[TestMethod]
		public void Test_SendsWhatIsTyped_AndGivesTheMerchantAndTheAccounts() {
			ServeTest(new JsonObject { ["Passed"]=true,["IsSandbox"]=true,["Merchant"]=new JsonObject { ["MerchantID"]="41",["Name"]="Example Dental" },
				["Accounts"]=new JsonObject { ["Names"]=new JsonArray("cards","checks"),["NameForCharges"]="cards" } });
			SystemProgramLinkTest systemProgramLinkTest=CardTerminals.Test(5,3,true,("ApiKey"," synthetic-key "),("Secret","synthetic-secret"));
			Assert.AreEqual("41 Example Dental",systemProgramLinkTest.Merchant!.MerchantID+" "+systemProgramLinkTest.Merchant.Name);
			Assert.AreEqual("cards of cards,checks",systemProgramLinkTest.Accounts!.NameForCharges+" of "+string.Join(",",systemProgramLinkTest.Accounts.Names));
			JsonObject jsonObject=_kit.GetBody();
			Assert.AreEqual("synthetic-key synthetic-secret",jsonObject["Values"]!["ApiKey"]+" "+jsonObject["Values"]!["Secret"]);
			Assert.IsTrue((bool)jsonObject["IsSandbox"]!,"as ticked, saved or not");
		}

		///<summary>Without values the server tests the credentials it charges with.</summary>
		[TestMethod]
		public void Test_WithNothingTyped_SendsNoValues() {
			ServeTest(new JsonObject { ["Passed"]=true,["UsedStoredCredentials"]=true });
			Assert.IsTrue(CardTerminals.Test(5,3,false,("AppId",""),("AppKey","")).Passed);
			Assert.IsNull(_kit.GetBody()["Values"]);
		}

		[TestMethod]
		public void Test_RefusedValues_AreAnAnswerAndNoError() {
			ServeTest(new JsonObject { ["Passed"]=false,["FailureCode"]="credentials_missing",["Message"]="Enter the secret." });
			SystemProgramLinkTest systemProgramLinkTest=CardTerminals.Test(5,3,false,("ApiKey","synthetic-key"),("Secret",""));
			Assert.AreEqual("False Enter the secret.",systemProgramLinkTest.Passed+" "+systemProgramLinkTest.Message);
			Assert.IsFalse(_kit.GetBody()["Values"]!.AsObject().ContainsKey("Secret"));
		}
	}
}
