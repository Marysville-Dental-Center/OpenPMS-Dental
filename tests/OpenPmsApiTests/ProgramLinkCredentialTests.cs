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

		private static CardRun MakeRun(B.CreditCardSource creditCardSource) {
			return new CardRun(new CardStart(CardKinds.Sale,creditCardSource,0,5),77,"OP77","");
		}

		///<summary>READS-PAYMENTS P11: X-Charge's command line is made ready before the start. The password comes with the login of this one transaction.</summary>
		[TestMethod]
		public void ACardRunAtXCharge_GetsItsPasswordAfterTheStart() {
			_kit.Api.Serve(ApiOperations.ShowProgramLinkCredentials,call => MakeAnswer("Xcharge"));
			B.Program program=AddLink(B.ProgramName.Xcharge,"Password",("Username","shared"));
			CardRun cardRun=MakeRun(B.CreditCardSource.XServer);
			Assert.AreEqual(program.ProgramNum,CardLogins.GetLinkToAsk(cardRun)?.ProgramNum);
			string arguments="/PASSWORD:"+CardLogins.GetXChargePassword(program.ProgramNum,0)+" /AUTOCLOSE ";
			Assert.AreEqual("/PASSWORD: /AUTOCLOSE ",CardLogins.Fill(arguments,cardRun),"Without a login nothing is made up.");
			cardRun.Login=ProgramLinkCredentialsL.ShowForRun(program,0,cardRun.CardTransactionNum);
			Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse("{\"ClinicNum\":0,\"CardTransactionNum\":77}"),_kit.GetBody()));
			Assert.AreEqual("/PASSWORD:"+SECRET+" /AUTOCLOSE ",CardLogins.Fill(arguments,cardRun));
			Assert.IsNull(CardLogins.GetLinkToAsk(MakeRun(B.CreditCardSource.PayConnect)),"Its calls are the server's.");
		}

		///<summary>Global Payments V1's terminal and PaySimple take the login only while it is in use, and each its own.</summary>
		[TestMethod]
		public void TheLoginOfACardRun_IsUsedForItsOwnCallsOnly() {
			_kit.Api.Serve(ApiOperations.ShowProgramLinkCredentials,call => call.Values[0]=="1"
				? new JsonObject { ["ProgName"]="EdgeExpress",["ClinicNum"]=0,["XWebId"]="800000000001",["TerminalId"]="80000001",["AuthKey"]=SECRET }
				: new JsonObject { ["ProgName"]="PaySimple",["ClinicNum"]=0,["UserName"]="shared",["ApiKey"]=SECRET });
			B.Program programEdgeExpress=AddLink(B.ProgramName.EdgeExpress,B.ProgramProperties.PropertyDescs.EdgeExpress.AuthKey);
			B.Program programPaySimple=AddLink(B.ProgramName.PaySimple,B.PaySimple.PropertyDescs.PaySimpleApiKey,(B.PaySimple.PropertyDescs.PaySimpleApiUserName,"stored"));
			CardRun cardRunTerminal=MakeRun(B.CreditCardSource.EdgeExpressRCM);
			CardRun cardRunPaySimple=MakeRun(B.CreditCardSource.PaySimpleACH);
			foreach((CardRun cardRun,B.Program program) in new[] { (cardRunTerminal,programEdgeExpress),(cardRunPaySimple,programPaySimple) }) {
				Assert.AreEqual(program.ProgramNum,CardLogins.GetLinkToAsk(cardRun)?.ProgramNum);
				Assert.IsNull(CardLogins.Use(cardRun),"Not asked for yet.");
				cardRun.Login=ProgramLinkCredentialsL.ShowForRun(program,0,cardRun.CardTransactionNum);
			}
			string asked="";
			B.EdgeExpress.RCM.FuncDownloadForTests=x => {
				asked=x;
				return "{\"Description\":\"OK\",\"IsSuccessful\":true,\"RcmResponse\":\"{\\\"RESPONSE\\\":{\\\"RESULT\\\":\\\"0\\\"}}\"}";
			};
			try {
				using(CardLogins.Use(cardRunTerminal)) {
					Assert.IsTrue(B.EdgeExpress.RCM.VoidTransaction(new B.Patient { PatNum=5,LName="Example",FName="Pat" },0,"T-1",isWebPayment:false).IsSuccess);
					Assert.AreEqual("stored",B.PaySimple.GetCredentials(0).ApiUserName,"Another company's login is none for PaySimple.");
				}
			}
			finally {
				B.EdgeExpress.RCM.FuncDownloadForTests=null;
			}
			StringAssert.Contains(asked,"<XWEBID>800000000001</XWEBID><XWEBTERMINALID>80000001</XWEBTERMINALID><XWEBAUTHKEY>"+SECRET+"</XWEBAUTHKEY>");
			using(CardLogins.Use(cardRunPaySimple)) {
				Assert.AreEqual("shared "+SECRET,B.PaySimple.GetCredentials(0).ApiUserName+" "+B.PaySimple.GetCredentials(0).ApiKey);
			}
			Assert.AreEqual("stored",B.PaySimple.GetCredentials(0).ApiUserName);
			Assert.Throws<B.ColumnNotKnownException>(() => { _=B.PaySimple.GetCredentials(0).ApiKey; });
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

		#region The check of X-Charge's saved cards
		private static JsonObject MakeCard(long creditCardNum,string lastFour) {
			return new JsonObject { ["CreditCardNum"]=creditCardNum,["PatNum"]=creditCardNum+100,["LName"]="Example",["FName"]="Pat",["CCNumberMasked"]="XXXXXXXXXXXX"+lastFour,["CCExpiration"]="2029-05-31",
				["CCSource"]="XServer" };
		}

		private void ServeCards() {
			_kit.Api.Serve(ApiOperations.ListCreditCardsStoredAtXCharge,call => new JsonObject { ["Items"]=new JsonArray(MakeCard(1,"1111"),MakeCard(2,"2222"),MakeCard(3,"3333"),MakeCard(4,"4444")),["Count"]=4,
				["ServerDateTime"]="2026-12-29T12:00:00Z" });
			_kit.Api.Serve(ApiOperations.ShowCreditCardXChargeToken,call => call.Values[0]=="3" ? throw new FakeSetupListsApi.Refusal(409,"no_token","None") : new JsonObject { ["Token"]=TOKEN+call.Values[0] });
		}

		private static string[] MakeLines(string lastFour,string expiration="0529") {
			return new[] { "RESULT=SUCCESS","ACCOUNT=XXXXXXXXXXXX"+lastFour,"EXPIRATION="+expiration };
		}

		[TestMethod]
		public void TheCheck_AsksForEachTokenWhenItIsNeeded_AndKeepsNone() {
			ServeCards();
			List<XChargeCheckCard> listCards=XChargeTokenCheck.GetCards();
			CollectionAssert.AreEqual(new[] { "GET /creditcards/XChargeStored?Offset=0&Limit=1000" },_kit.TakeRequests());
			Assert.IsTrue(listCards.All(x => x.Token==null),"The list has no token, and the window no column for one.");
			List<string> listAsked=new List<string>();
			XChargeCheckResult xChargeCheckResult=new XChargeCheckResult();
			XChargeTokenCheck.Run(listCards,(xChargeCheckCard,token) => {
				listAsked.Add(token);
				return MakeLines(xChargeCheckCard.CreditCardNum==4 ? "9999" : xChargeCheckCard.CCNumberMasked.Substring(12));
			},xChargeCheckResult);
			CollectionAssert.AreEqual(new[] { TOKEN+"1",TOKEN+"2",TOKEN+"4" },listAsked,"X-Charge is not asked for a card that it holds under no token.");
			Assert.AreEqual(2,xChargeCheckResult.CountVerified);
			CollectionAssert.AreEqual(new[] { 3L,4L },xChargeCheckResult.ListInvalid.Select(x => x.CreditCardNum).ToArray());
			Assert.IsTrue(listCards.All(x => x.Token==null));
			Assert.AreEqual(4,_kit.TakeRequests().Count);
		}

		///<summary>A check that stops says nothing of the cards that it did not reach: they were shown as invalid.</summary>
		[TestMethod]
		public void ACheckThatStops_CallsNoCardInvalidThatItDidNotReach() {
			ServeCards();
			XChargeCheckResult xChargeCheckResult=new XChargeCheckResult();
			Assert.ThrowsExactly<System.IO.IOException>(() => XChargeTokenCheck.Run(XChargeTokenCheck.GetCards(),(xChargeCheckCard,token) => xChargeCheckCard.CreditCardNum==1 ? MakeLines("0000")
				: throw new System.IO.IOException("The result file can't be read."),xChargeCheckResult));
			Assert.AreEqual(0,xChargeCheckResult.CountVerified);
			CollectionAssert.AreEqual(new[] { 1L },xChargeCheckResult.ListInvalid.Select(x => x.CreditCardNum).ToArray());
		}

		[TestMethod]
		public void ACard_IsTheSame_ByItsLastFourDigitsAndItsMonth() {
			XChargeCheckCard xChargeCheckCard=new XChargeCheckCard { CCNumberMasked="XXXXXXXXXXXX1111",CCExpiration=new DateTime(2029,5,31) };
			Assert.IsTrue(XChargeTokenCheck.IsSameCard(xChargeCheckCard,MakeLines("1111")));
			Assert.IsFalse(XChargeTokenCheck.IsSameCard(xChargeCheckCard,MakeLines("1111","0530")));
			Assert.IsFalse(XChargeTokenCheck.IsSameCard(xChargeCheckCard,MakeLines("1112")));
			Assert.IsFalse(XChargeTokenCheck.IsSameCard(xChargeCheckCard,new[] { "RESULT=ERROR" }));
		}
		#endregion The check of X-Charge's saved cards
	}
}
