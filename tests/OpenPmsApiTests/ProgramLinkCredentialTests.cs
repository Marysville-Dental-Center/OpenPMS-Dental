// READS-L1 (docs/port-notes/READS-L1.md, "Credentials of program links"): the credentials that this computer needs for one call of its own, asked for each time and kept nowhere, and the check of
// X-Charge's saved cards. No other program is started. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.VendorDirect.ProgramLinks;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ProgramLinkCredentialTests {
		private const string SECRET="alpha-secret";
		private const string TOKEN="tok-synthetic-1";
		private AreaKit _kit=null!;
		private readonly List<B.Program> _listPrograms=new List<B.Program>();
		private readonly List<B.ProgramProperty> _listProperties=new List<B.ProgramProperty>();
		private readonly List<string> _listMessages=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			_kit=new AreaKit(ApiArea.Ledger);
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			ProgramLinkCredentialsL.ActionMessageOverride=_listMessages.Add;
			ProgramLinkCredentialsL.FuncShowOverride=(program,clinicNum) => ProgramLinkCredentialCalls.Show(program.ProgramNum,clinicNum);
		}

		[TestCleanup]
		public void TestCleanup() {
			ProgramLinkCredentialsL.ActionMessageOverride=null;
			ProgramLinkCredentialsL.FuncShowOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			_listPrograms.Clear();
			_listProperties.Clear();
			FillCaches();
			List<string> listLog=_kit.ListLog;
			_kit.Dispose();
			foreach(string secret in new[] { SECRET,TOKEN }) {
				Assert.IsFalse(listLog.Concat(_listMessages).Any(x => x.Contains(secret)),"A credential in the log or in a message.");
			}
		}

		private void FillCaches() {
			B.Programs.FillCacheFromTable(B.Crud.ProgramCrud.ListToTable(_listPrograms,"Program"));
			UntoldSettings.FillCache(_listProperties);
		}

		private B.Program AddLink(B.ProgramName programName,string propertyDescUntold,params (string desc,string value)[] arrayTold) {
			B.Program program=new B.Program { ProgramNum=_listPrograms.Count+1,ProgName=programName.ToString(),ProgDesc=programName+" viewer",Enabled=true };
			_listPrograms.Add(program);
			_listProperties.Add(UntoldSettings.Make(_listProperties.Count+1,program.ProgramNum,propertyDescUntold,0));
			foreach((string desc,string value) in arrayTold) {
				_listProperties.Add(new B.ProgramProperty { ProgramPropertyNum=_listProperties.Count+1,ProgramNum=program.ProgramNum,PropertyDesc=desc,PropertyValue=value,ComputerName="" });
			}
			FillCaches();
			return program;
		}

		private static JsonObject MakeAnswer(string progName) {
			return new JsonObject { ["ProgName"]=progName,["ClinicNum"]=0,["UserName"]="shared",["Password"]=SECRET };
		}

		#region The rule for switching on
		///<summary>Once the lists are read through the API, no computer has the credentials of these links: each of their calls has to be the server's by then.</summary>
		[TestMethod]
		public void TheProgramLinks_AreNotReadThroughTheApi_WhileACallIsNotServed() {
			Assert.AreEqual("",ProgramLinkCredentialCalls.GetReasonNotToRead(ApiRouting.AreasReadInThisBuild,ProgramLinkCredentialCalls.NotServed));
			StringAssert.Contains(ProgramLinkCredentialCalls.GetReasonNotToRead(new[] { ApiArea.Patients,ApiArea.ReferenceData },new[] { "One","Two" }),"One; Two");
			Assert.AreEqual("",ProgramLinkCredentialCalls.GetReasonNotToRead(new[] { ApiArea.ReferenceData },Array.Empty<string>()));
			Assert.AreEqual("",ProgramLinkCredentialCalls.GetReasonNotToRead(new[] { ApiArea.Patients },new[] { "One" }));
		}

		[TestMethod]
		public void TheNote_SaysOfTheSameLinks_ThatTheirCallsHaveNoOperationYet() {
			string[] arrayLinks=System.IO.File.ReadAllLines(System.IO.Path.Combine(ApiAreaTests.FindRepoRoot(),"docs","port-notes","READS-L1.md")).Where(x => x.StartsWith("| ") && x.Contains("**No operation yet:**"))
				.Select(x => x.Split('|')[1].Trim()).ToArray();
			CollectionAssert.AreEquivalent(ProgramLinkCredentialCalls.NotServed.ToArray(),arrayLinks);
		}
		#endregion The rule for switching on

		#region The credentials
		[TestMethod]
		public void EachStart_AsksAnew_AndNothingIsKept() {
			_kit.Api.Serve(ApiOperations.ShowProgramLinkCredentials,call => MakeAnswer("PreXionViewer"));
			B.Program program=AddLink(B.ProgramName.PreXionViewer,"Password");
			Assert.AreEqual(SECRET,ProgramLinkCredentialsL.GetPassword(program,"Password"));
			Assert.AreEqual(SECRET,ProgramLinkCredentialsL.GetPassword(program,"Password"));
			CollectionAssert.AreEqual(new[] { "POST /programs/1/Credentials","POST /programs/1/Credentials" },_kit.TakeRequests());
			Assert.IsFalse(_listProperties[0].IsValueTold(),"The settings in memory stay without it.");
		}

		[TestMethod]
		public void TheBody_HasTheClinic_AndTheCardOnlyWhenThereIsOne() {
			_kit.Api.Serve(ApiOperations.ShowProgramLinkCredentials,call => MakeAnswer("Xcharge"));
			ProgramLinkCredentialCalls.Show(3,5);
			Assert.AreEqual("{\"ClinicNum\":5}",_kit.GetBody().ToJsonString());
			ProgramLinkCredentialCalls.Show(3,5,cardTransactionNum:77);
			Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse("{\"ClinicNum\":5,\"CardTransactionNum\":77}"),_kit.GetBody()));
			ProgramLinkCredentialCalls.Show(3,5,creditCardNum:41);
			Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse("{\"ClinicNum\":5,\"CreditCardNum\":41}"),_kit.GetBody()));
		}

		[TestMethod]
		public void ALinkWhosePasswordIsKnownHere_AsksNobody() {
			B.Program program=AddLink(B.ProgramName.DentalStudio,"Other",("UserPassword","typed"));
			Assert.AreEqual("typed",ProgramLinkCredentialsL.GetPassword(program,"UserPassword"));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		///<summary>Each bridge that has a password: refused, the user reads why, and the other program is not started without it.</summary>
		[TestMethod]
		public void ARefusal_IsTold_AndNothingIsStarted() {
			_kit.Api.Serve(ApiOperations.ShowProgramLinkCredentials,call => throw new FakeSetupListsApi.Refusal(409,"link_off","The link is switched off."));
			OpenPmsDental.Bridges.PreXion.SendDataViewer(AddLink(B.ProgramName.PreXionViewer,"Password",("Username","shared")),null);
			OpenPmsDental.Bridges.DentalStudio.SendData(AddLink(B.ProgramName.DentalStudio,"UserPassword",
				(B.ForkMigrations.FeatureSteps.ProgramPropertyDescRenames.DentalStudioUserName,"Admin")),new B.Patient { PatNum=5,LName="Example",FName="Pat" });
			OpenPmsDental.Bridges.Clerri.SendData(AddLink(B.ProgramName.Clerri,ClerriProgram.PropClientKey,(ClerriProgram.PropDashboardAddress,"https://clerri.example.com/?k=[ClientKey]")),null);
			Assert.AreEqual(3,_kit.TakeRequests().Count);
			CollectionAssert.AreEqual(new[] { "PreXionViewer viewer was not started: The link is switched off.","DentalStudio viewer was not started: The link is switched off.",
				"Clerri viewer was not started: The link is switched off." },_listMessages);
		}

		[TestMethod]
		public void Clerri_AsksOnlyWhenItsAddressHasTheKey() {
			B.Program program=AddLink(B.ProgramName.Clerri,ClerriProgram.PropClientKey,(ClerriProgram.PropDashboardAddress,"https://clerri.example.com/?k=[ClientKey]&p=[PatNum]"));
			Assert.IsTrue(ClerriProgram.IsClientKeyToAskFor(program.ProgramNum,0));
			Assert.IsTrue(ClerriProgram.IsClientKeyToAskFor(program.ProgramNum,5),"A clinic without its own uses the practice's.");
			Assert.AreEqual("https://clerri.example.com/?k=a%26b&p=5",ClerriProgram.GetDashboardUrl(program.ProgramNum,"a&b",5,out string error));
			Assert.IsNull(error);
			_listProperties[1].PropertyValue="https://clerri.example.com/?p=[PatNum]";
			FillCaches();
			Assert.IsFalse(ClerriProgram.IsClientKeyToAskFor(program.ProgramNum,0));
		}
		#endregion The credentials
	}
}
