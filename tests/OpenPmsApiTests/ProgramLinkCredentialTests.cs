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
using OpenPmsDentalBusiness.Api.ProgramLinks;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.VendorDirect.ProgramLinks;
using B=OpenPmsDentalBusiness;
using B_DentalTek=OpenPmsDental.Bridges.DentalTek;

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
			PhoneCallL.ActionMessageOverride=_listMessages.Add;
			ProgramLinkCredentialsL.FuncShowOverride=(program,clinicNum) => ProgramLinkCredentialCalls.Show(program.ProgramNum,clinicNum);
		}

		[TestCleanup]
		public void TestCleanup() {
			bool isDialEnded=System.Threading.SpinWait.SpinUntil(() => !PhoneCallL.IsDialing,TimeSpan.FromSeconds(60));//with the server and the message's place still there
			ProgramLinkCredentialsL.ActionMessageOverride=null;
			PhoneCallL.ActionMessageOverride=null;
			ProgramLinkCredentialsL.FuncShowOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			_listPrograms.Clear();
			_listProperties.Clear();
			FillCaches();
			List<string> listLog=_kit.ListLog;
			_kit.Dispose();
			Assert.IsTrue(isDialEnded,"A call goes on beside the tests after this one.");
			foreach(string secret in new[] { SECRET,TOKEN,PHONE }) {
				Assert.IsFalse(listLog.Concat(_listMessages).Any(x => x.Contains(secret)),"A credential, or a telephone number, in the log or in a message.");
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
		private static B.Api.SystemCapabilities MakeCapabilities(IEnumerable<(string path,string feature)> enumerableFeatures) {
			SystemPart systemPart=new SystemPart { Name="cards",Enabled=true };
			systemPart.Resources.AddRange(enumerableFeatures.GroupBy(x => x.path).Select(x => new SystemPartResourcesItem { Path=x.Key,Since="1.0",Features=x.Select(y => y.feature).ToList() }));
			return new SystemCapabilities { Parts=new List<SystemPart> { systemPart } };
		}

		///<summary>Once the lists are read through the API, no computer has the logins of the card companies: whatever a server lacks of their calls, the lists are not read through it.</summary>
		[TestMethod]
		public void TheProgramLinks_AreNotReadThroughAServer_ThatDoesNotMakeTheCardCompaniesCalls() {
			CollectionAssert.AreEquivalent(new[] { "/cardtransactions CardCallsByServer","/cardtransactions CardWaitsByServer","/cardtransactions SignedByServer","/creditcards RemovedAtProcessor",
				"/creditcards ChangedAtProcessor" },ApiRouting.GetReadFeatures(ApiArea.ReferenceData).Select(x => x.path+" "+x.feature).ToArray());
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider());
			bool IsOn(IEnumerable<(string path,string feature)> enumerableFeatures) {
				SystemCapabilities systemCapabilities=MakeCapabilities(enumerableFeatures);
				systemCapabilities.ApiVersion=FakeApiServer.MakeCapabilities().ApiVersion;
				systemCapabilities.Parts[0].Resources.Add(new SystemPartResourcesItem { Path="/all",Since="1.0",Operations=ApiRouting.GetReadOperationIds(ApiArea.ReferenceData).ToList() });
				return ApiRouting.IsReadRouted(ApiArea.ReferenceData,new[] { ApiArea.ReferenceData },true,() => systemCapabilities,apiFailFast,"https://api.example.com");
			}
			IReadOnlyList<(string path,string feature)> listFeatures=ApiRouting.GetReadFeatures(ApiArea.ReferenceData);
			Assert.IsTrue(IsOn(listFeatures));
			foreach((string path,string feature) featureMissing in listFeatures) {
				Assert.AreEqual(ApiAreaUnavailableException.CODE_NOT_SERVED,Assert.ThrowsExactly<ApiAreaUnavailableException>(() => IsOn(listFeatures.Where(x => x!=featureMissing))).Code,featureMissing.feature);
			}
			foreach(ApiArea apiArea in Enum.GetValues<ApiArea>().Where(x => x!=ApiArea.ReferenceData)) {
				Assert.AreEqual(0,ApiRouting.GetReadFeatures(apiArea).Count,apiArea.ToString());
			}
		}

		///<summary>For each company alone: ready only with everything that it needs and once the practice has switched it over. Staff read which one it is.</summary>
		[TestMethod]
		public void ACompanyThatIsNotSwitchedOver_IsNamedBeforeTheFirstSale() {
			IReadOnlyList<(string path,string feature)> listFeatures=ApiRouting.GetReadFeatures(ApiArea.ReferenceData);
			foreach((CardCompany cardCompany,string name,string feature) in new[] { (CardCompany.GlobalPaymentsV1,"Global Payments V1","EdgeExpressCNP"),
				(CardCompany.GlobalPaymentsV2,"Global Payments V2","MeetInTheCloudTerminal"),(CardCompany.PayConnect,"PayConnect","PayConnect"),(CardCompany.PaySimple,"PaySimple","PaySimple"),(CardCompany.XWeb,"X-Web","XWeb") })
			{
				(string path,string feature) switchedOver=("/cardtransactions","CardCallsByServer."+feature);
				string Read(IEnumerable<(string path,string feature)> enumerableFeatures) => CardCompanyCheck.GetReasonNotToPublish(new[] { cardCompany },() => MakeCapabilities(enumerableFeatures));
				Assert.AreEqual("",Read(listFeatures.Append(switchedOver)),name);
				Assert.AreEqual("Card payments through "+name+" are not switched over to the OpenPMS API yet. Ask the administrator to switch them over in its settings."
					+" Until then this version can't charge, void or refund cards there.",Read(listFeatures));
				StringAssert.StartsWith(Read(new[] { switchedOver }),"The OpenPMS API of this practice can't run all card payments through "+name+" yet.","An older server.");
			}
			string both=CardCompanyCheck.GetReasonNotToPublish(new[] { CardCompany.PayConnect,CardCompany.PaySimple,CardCompany.XWeb },
				() => MakeCapabilities(listFeatures.Where(x => x.feature!="SignedByServer").Append(("/cardtransactions","CardCallsByServer.XWeb"))));
			StringAssert.StartsWith(both,"The OpenPMS API of this practice can't run all card payments through PayConnect yet.");
			StringAssert.Contains(both,"Card payments through PaySimple are not switched over");
			Assert.IsFalse(both.Contains("X-Web"));
		}

		///<summary>What can't be asked is no yes; a practice without these companies has nobody asked.</summary>
		[TestMethod]
		public void AnApiThatDoesNotAnswer_IsNoYes_AndWithoutACardCompanyNobodyIsAsked() {
			Assert.AreEqual("",CardCompanyCheck.GetReasonNotToPublish(Array.Empty<CardCompany>(),() => throw new InvalidOperationException("Not asked")));
			StringAssert.StartsWith(CardCompanyCheck.GetReasonNotToPublish(new[] { CardCompany.PayConnect,CardCompany.PaySimple },() => null),
				"The OpenPMS API could not be asked whether it can run card payments through PayConnect and PaySimple.");
			StringAssert.Contains(CardCompanyCheck.GetReasonNotToPublish(new[] { CardCompany.PaySimple },() => throw ApiAreaUnavailableException.MakeNoAddress(ApiArea.Ledger)),"could not be asked");
		}

		///<summary>By the program links: X-Web is part of X-Charge's, and X-Charge alone needs nothing of the server.</summary>
		[TestMethod]
		public void TheCompaniesInUse_AreThoseOfTheProgramLinks() {
			FillCaches();
			Assert.AreEqual("",string.Join(" ",CardCompanyCheck.GetInUse()));
			AddLink(B.ProgramName.Xcharge,"Password",("XWebID",""));
			AddLink(B.ProgramName.PaySimple,B.PaySimple.PropertyDescs.PaySimpleApiKey);
			AddLink(B.ProgramName.PayConnect,"API Secret").Enabled=false;
			FillCaches();
			Assert.AreEqual("PaySimple",string.Join(" ",CardCompanyCheck.GetInUse()));
			_listProperties.Find(x => x.PropertyDesc=="XWebID")!.PropertyValue="800000000001";
			AddLink(B.ProgramName.MeetInTheCloud,"AppKey");
			AddLink(B.ProgramName.EdgeExpress,"AuthKey");
			Assert.AreEqual("GlobalPaymentsV1 GlobalPaymentsV2 PaySimple XWeb",string.Join(" ",CardCompanyCheck.GetInUse()));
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

		///<summary>With the settings from the API the program has no login for a company's web service: what the server doesn't send is refused before the company is asked, and ends as not sent.</summary>
		[TestMethod]
		public void ACompanyWhoseCallsAreNotSwitchedOver_IsNotAskedFromHere() {
			foreach(B.CreditCardSource creditCardSource in new[] { B.CreditCardSource.EdgeExpressCNP,B.CreditCardSource.XWeb }) {
				Assert.IsTrue(CardLogins.IsWithoutSender(MakeRun(creditCardSource)),creditCardSource.ToString());
			}
			foreach(B.CreditCardSource creditCardSource in new[] { B.CreditCardSource.XServer,B.CreditCardSource.EdgeExpressRCM,B.CreditCardSource.PaySimple,B.CreditCardSource.PaySimpleACH }) {
				Assert.IsFalse(CardLogins.IsWithoutSender(MakeRun(creditCardSource)),creditCardSource+" is this computer's.");
			}
			ApiRouting.FuncIsReadRoutedOverride=x => x!=ApiArea.ReferenceData;
			Assert.IsFalse(CardLogins.IsWithoutSender(MakeRun(B.CreditCardSource.XWeb)),"The settings of the database have the login.");
		}

		///<summary>A card or account that staff type is PaySimple's by the patient's number there: the one that is kept, asked for by the patient and the kind of the link. Unread, nothing is sent.</summary>
		[TestMethod]
		public void PaySimplesCustomer_IsThePatientsLink_AndUnreadNothingIsSent() {
			string asked="";
			_kit.Api.Serve(OpenPmsDentalBusiness.Api.PatientsArea.PaySimpleCustomers.ListPatientLinks,call => {
				asked=string.Join("&",call.Query.Select(x => x.Key+"="+x.Value));
				return new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["PatientLinkNum"]=3,["PatNumFrom"]=21,["PatNumTo"]=440011,["LinkType"]="PaySimple" }) };
			});
			Assert.AreEqual(440011,OpenPmsDentalBusiness.Api.PatientsArea.PaySimpleCustomers.Get(21));
			Assert.AreEqual("PatNumFrom=21&LinkType=PaySimple",asked);
			_kit.Api.Serve(OpenPmsDentalBusiness.Api.PatientsArea.PaySimpleCustomers.ListPatientLinks,call => new JsonObject { ["Items"]=new JsonArray() });
			Assert.AreEqual(0,OpenPmsDentalBusiness.Api.PatientsArea.PaySimpleCustomers.Get(21));
			_kit.Api.Serve(OpenPmsDentalBusiness.Api.PatientsArea.PaySimpleCustomers.ListPatientLinks,call => throw new FakeSetupListsApi.Refusal(403,"forbidden","Not allowed"));
			string message=Assert.ThrowsExactly<CodeBase.ODException>(() => OpenPmsDentalBusiness.Api.PatientsArea.PaySimpleCustomers.Get(21)).Message;
			StringAssert.Contains(message,"nothing was sent to PaySimple");
			StringAssert.Contains(message,B.GroupPermissions.GetDesc(B.EnumPermType.FamilyModule),"Which one is missing, also when the API doesn't name it.");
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

		///<summary>After the patient's cards were open: which of them are still there. One question, with no token in it.</summary>
		[TestMethod]
		public void TheCardsOfAPatient_AfterOneWasDeleted() {
			JsonObject MakeSaved(long creditCardNum,string source) {
				return new JsonObject { ["CreditCardNum"]=creditCardNum,["PatNum"]=7,["CCNumberMasked"]="XXXXXXXXXXXX1111",["CCSource"]=source,["HasToken"]=true,["ItemOrder"]=0 };
			}
			_kit.Api.Serve(ApiOperations.ListCreditCards,call => new JsonObject { ["Items"]=new JsonArray(MakeSaved(1,"XServer"),MakeSaved(3,"XServerPayConnect")) });
			HashSet<long> hashSetNums=XChargeTokenCheck.GetNumsOfPatient(7);
			CollectionAssert.AreEquivalent(new[] { 1L,3L },hashSetNums.ToArray());
			CollectionAssert.AreEqual(new[] { "GET /creditcards?PatNum=7&WithPayPlans=true" },_kit.TakeRequests());
			_kit.Api.Serve(ApiOperations.ListCreditCards,call => throw new FakeSetupListsApi.Refusal(403,"permission_required","Needs a permission"));
			Assert.Throws<ApiException>(() => XChargeTokenCheck.GetNumsOfPatient(7),"The window says so and keeps its list: no card is taken for deleted.");
		}

		///<summary>Keys whose row has no mark are not told either: the service goes by the name. For a call that this computer makes it is asked for them; the two whose connection is still to be rebuilt (O-10)
		///ask nobody.</summary>
		[TestMethod]
		public void KeysThatAreHiddenByTheirName_AreAskedForWhenThisComputerMakesTheCall() {
			AddLink(B.ProgramName.DemandForce,ProgramLinkSecrets.DescDemandForceLicenseKey);
			AddLink(B.ProgramName.CallFire,ProgramLinkSecrets.DescCallFireKey);
			B.Program programDivvy=AddLink(B.ProgramName.Divvy,ProgramLinkSecrets.DescDivvyApiKey);
			_listProperties.Add(UntoldSettings.Make(_listProperties.Count+1,programDivvy.ProgramNum,ProgramLinkSecrets.DescDivvyPassword,0));
			FillCaches();
			_kit.Api.Serve(ApiOperations.ShowProgramLinkCredentials,call => new JsonObject { ["ProgName"]="Any",["ClinicNum"]=0,["ApiKey"]=SECRET });
			_kit.TakeRequests();
			Assert.AreEqual(SECRET,ProgramLinkSecrets.GetDemandForceLicenseKey());
			CollectionAssert.AreEqual(new[] { "POST /programs/1/Credentials" },_kit.TakeRequests());
			Assert.AreEqual("||",ProgramLinkSecrets.GetCallFireKey()+"|"+ProgramLinkSecrets.GetDivvyApiKey()+"|"+ProgramLinkSecrets.GetDivvyPassword());
			Assert.AreEqual(0,_kit.TakeRequests().Count);
			//A service that doesn't hand them out yet: the caller tells staff why.
			_kit.Api.Serve(ApiOperations.ShowProgramLinkCredentials,call => throw new FakeSetupListsApi.Refusal(409,"by_server","This link has no credentials here."));
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => ProgramLinkSecrets.GetDemandForceLicenseKey());
			Assert.AreEqual("by_server",apiException.Code);
			StringAssert.Contains(ProgramLinkCredentialCalls.GetText(apiException),"has to be updated first");
			StringAssert.Contains(ProgramLinkCredentialCalls.GetText(new ApiException("showProgramLinkCredentials",409,"link_off","","The link is off.")),"The link is off.");
		}

		#region Pearl
		///<summary>In place of Pearl: which token each call came with. The tokens of ListRefused are answered with 401.</summary>
		private sealed class PearlStandIn:B.WebBridges.IApiRequest {
			public readonly List<string> ListCalls=new List<string>();
			public readonly List<string> ListRefused=new List<string>();

			public T SendRequest<T>(string urlEndpoint,System.Net.Http.HttpMethod method,System.Net.Http.Headers.AuthenticationHeaderValue authHeaderVal,string body,B.HttpContentType contentType=B.HttpContentType.Json,
				System.Net.Http.HttpClient? clientOverride=null,List<string>? queryParameters=null,Newtonsoft.Json.JsonSerializerSettings? deserializeSettings=null)
			{
				string token=clientOverride!.DefaultRequestHeaders.Authorization!.ToString();
				ListCalls.Add(method+" "+token);
				if(ListRefused.Contains(token)) {
					throw new System.Net.Http.HttpRequestException("refused",new System.Net.Http.HttpRequestException("401",null,System.Net.HttpStatusCode.Unauthorized));
				}
				return (T)(object)new B.Pearl.ImageRequestIdResponse { result=new B.Pearl.Result() };
			}

			public T SendRequest<T,U>(string urlEndpoint,System.Net.Http.HttpMethod method,System.Net.Http.Headers.AuthenticationHeaderValue authHeaderVal,U body,B.HttpContentType contentType=B.HttpContentType.Json,
				System.Net.Http.HttpClient? clientOverride=null,List<string>? queryParameters=null,Newtonsoft.Json.JsonSerializerSettings? deserializeSettings=null) => throw new NotSupportedException();

			public System.Threading.Tasks.Task<T> GetRequestAsync<T>(string urlEndpoint,System.Net.Http.HttpClient? clientOverride=null) => throw new NotSupportedException();

			public System.Threading.Tasks.Task<T> PostRequestAsync<T>(string urlEndpoint,string body,B.HttpContentType contentType=B.HttpContentType.Json,System.Net.Http.HttpClient? clientOverride=null) => throw new NotSupportedException();

			public System.Threading.Tasks.Task<T> SendRequestAsync<T,U>(string urlEndpoint,System.Net.Http.HttpMethod method,System.Net.Http.Headers.AuthenticationHeaderValue authHeaderVal,U body,
				B.HttpContentType contentType=B.HttpContentType.Json,System.Net.Http.HttpClient? clientOverride=null,List<string>? queryParameters=null,Newtonsoft.Json.JsonSerializerSettings? deserializeSettings=null) => throw new NotSupportedException();
		}

		///<summary>The server signs in at Pearl. The token is asked for once and serves every call until an hour before its end; when Pearl refuses it, once more; the client secret is never asked for. No call
		///leaves this computer.</summary>
		[TestMethod]
		public void Pearl_TheServersTokenServesManyCalls_AndIsAskedForOnceMoreWhenRefused() {
			AddLink(B.ProgramName.Pearl,B.Bridges.Pearl.PEARL_CLIENT_SECRET_PROPERTY,(B.Bridges.Pearl.PEARL_ORGANIZATION_ID_PROPERTY,"org-1"));
			System.Reflection.FieldInfo fieldInfoEnd=typeof(B.Pearl.PearlApiClient).GetField("_dateTimeLastAuthTokenRefresh",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!;
			System.Reflection.FieldInfo fieldInfoClient=typeof(B.Pearl.PearlApiClient).GetField("_httpPearlClient",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!;
			object? endBefore=fieldInfoEnd.GetValue(null);
			object? clientBefore=fieldInfoClient.GetValue(null);
			B.WebBridges.IApiRequest apiRequestBefore=B.APIRequest.Inst;
			PearlStandIn pearlStandIn=new PearlStandIn();
			B.APIRequest.Inst=pearlStandIn;
			List<string> listAsked=new List<string>();
			DateTimeOffset dateTimeEnd=DateTimeOffset.Now.AddDays(7);
			_kit.Api.Serve(ApiOperations.GetProgramLinkToken,call => {
				listAsked.Add(call.Body.ToJsonString());
				return new JsonObject { ["Token"]=TOKEN+listAsked.Count,["TokenType"]="Bearer",["ExpiresAt"]=dateTimeEnd.ToString("yyyy-MM-ddTHH:mm:sszzz",System.Globalization.CultureInfo.InvariantCulture) };
			});
			try {
				fieldInfoEnd.SetValue(null,DateTime.MinValue);
				B.Pearl.PearlApiClient pearlApiClient=new B.Pearl.PearlApiClient();
				_kit.TakeRequests();
				Assert.IsNotNull(pearlApiClient.GetOneImageFromPearl("request-1"));
				pearlApiClient.GetOneImageFromPearl("request-1");
				CollectionAssert.AreEqual(new[] { "{}" },listAsked);
				CollectionAssert.AreEqual(new[] { "GET Bearer "+TOKEN+"1","GET Bearer "+TOKEN+"1" },pearlStandIn.ListCalls);
				Assert.AreEqual(dateTimeEnd.LocalDateTime.AddHours(-1).ToString("s"),((DateTime)fieldInfoEnd.GetValue(null)!).ToString("s"));
				//Refused: another one, and the call once more
				pearlStandIn.ListRefused.Add("Bearer "+TOKEN+"1");
				pearlStandIn.ListCalls.Clear();
				pearlApiClient.GetOneImageFromPearl("request-1");
				Assert.AreEqual("{\"WasRefused\":true}",listAsked.Last());
				CollectionAssert.AreEqual(new[] { "GET Bearer "+TOKEN+"1","GET Bearer "+TOKEN+"2" },pearlStandIn.ListCalls);
				//The new one is refused too, and so is the next: no third try
				pearlStandIn.ListRefused.AddRange(new[] { "Bearer "+TOKEN+"2","Bearer "+TOKEN+"3" });
				pearlStandIn.ListCalls.Clear();
				Assert.ThrowsExactly<System.Net.Http.HttpRequestException>(() => pearlApiClient.GetOneImageFromPearl("request-1"));
				Assert.AreEqual((2,3),(pearlStandIn.ListCalls.Count,listAsked.Count));
				Assert.IsTrue(_kit.TakeRequests().All(x => x=="POST /programs/1/Token"),"The client secret is not asked for.");
				//A server that doesn't have it yet
				fieldInfoEnd.SetValue(null,DateTime.MinValue);
				_kit.Api.Serve(ApiOperations.GetProgramLinkToken,call => throw new FakeSetupListsApi.Refusal(409,"no_token","This link has no token."));
				StringAssert.Contains(Assert.ThrowsExactly<CodeBase.ODException>(() => pearlApiClient.GetOneImageFromPearl("request-1")).Message,"has to be updated first");
			}
			finally {
				B.APIRequest.Inst=apiRequestBefore;
				fieldInfoEnd.SetValue(null,endBefore);
				fieldInfoClient.SetValue(null,clientBefore);
			}
		}
		#endregion Pearl

		#region DentalTek dials
		private const string PHONE="5550100";

		///<summary>One click: what was dialled from this computer (the token), and what the user was told. Exactly one request goes out, whatever comes of it, with a key of its own.</summary>
		private (string dialedHere,string told) Click(B.Program program,string textHere="") {
			List<string> listDialed=new List<string>();
			_kit.TakeRequests();
			_listMessages.Clear();
			Assert.IsTrue(PhoneCallL.CallAsync(program,PHONE,token => {
				listDialed.Add("'"+token+"'");
				return textHere;
			}).Wait(TimeSpan.FromSeconds(30)));
			CollectionAssert.AreEqual(new[] { "POST /programs/1/PhoneCall" },_kit.TakeRequests());
			return (string.Join(",",listDialed),string.Join("|",_listMessages));
		}

		///<summary>The server asks DentalTek. This computer dials only where the server says that it can't, and nothing is ever asked twice. The number is in no line of the log (TestCleanup).</summary>
		[TestMethod]
		public void AClickOnANumber_IsDialledByTheServer() {
			B.Program program=AddLink(B.ProgramName.DentalTekSmartOfficePhone,ProgramLinkSecrets.DescDentalTekApiToken);
			string result="Placed";
			List<string> listBodies=new List<string>();
			_kit.Api.Serve(ApiOperations.CallPhoneNumber,call => {
				listBodies.Add(call.Body.ToJsonString());
				return new JsonObject { ["Result"]=result };
			});
			Assert.AreEqual(("",""),Click(program));
			Assert.AreEqual("{\"PhoneNumber\":\""+PHONE+"\"}",listBodies.Single());
			result="Refused";
			Assert.AreEqual(("","Unable to place phone call."),Click(program));
			foreach(string unclear in new[] { "Unknown","SomethingNew" }) {
				result=unclear;
				(string dialedHere,string told)=Click(program);
				Assert.AreEqual("",dialedHere);
				StringAssert.Contains(told,"a phone may have rung already");
			}
			void Refuse(int status,string code) => _kit.Api.Serve(ApiOperations.CallPhoneNumber,call => throw new FakeSetupListsApi.Refusal(status,code,"In the server's words."));
			Refuse(409,PhoneCallCalls.CodeByWindowsUser);
			Assert.AreEqual(("''",""),Click(program));
			Refuse(409,PhoneCallCalls.CodeByLocalToken);
			Assert.AreEqual(("'premise'","Please login"),Click(program,"Please login"));
			//Nothing was sent: DentalTek doesn't answer the server, or a server that can't dial yet.
			foreach((int status,string code) in new[] { (502,PhoneCallCalls.CodeUnreachable),(404,"not_found"),(409,"not_configured") }) {
				Refuse(status,code);
				(string dialedHere,string told)=Click(program);
				Assert.AreEqual("",dialedHere,code);
				StringAssert.StartsWith(told,"Unable to place phone call.\r\n",code);
			}
			//An error of the server after it may have asked.
			Refuse(500,"internal_error");
			StringAssert.Contains(Click(program).told,"a phone may have rung already");
		}

		///<summary>The window goes on at once, and a second click on the number that is being dialled is no second call.</summary>
		[TestMethod]
		public void AClickOnANumber_DoesNotWaitForTheAnswer() {
			AddLink(B.ProgramName.DentalTekSmartOfficePhone,ProgramLinkSecrets.DescDentalTekApiToken);
			using System.Threading.ManualResetEventSlim manualResetEventSlim=new System.Threading.ManualResetEventSlim(false);
			using System.Threading.CountdownEvent countdownEvent=new System.Threading.CountdownEvent(2);
			_kit.Api.Serve(ApiOperations.CallPhoneNumber,call => {
				manualResetEventSlim.Wait(TimeSpan.FromSeconds(30));
				countdownEvent.Signal();
				return new JsonObject { ["Result"]="Placed" };
			});
			_kit.TakeRequests();
			Assert.IsTrue(B_DentalTek.PlaceCall("555-0100"));
			Assert.IsTrue(B_DentalTek.PlaceCall("(555) 0100"));
			Assert.IsTrue(B_DentalTek.PlaceCall("555-0101"));
			Assert.IsFalse(B_DentalTek.PlaceCall("none"));
			Assert.AreEqual(2,countdownEvent.CurrentCount,"No answer yet.");
			manualResetEventSlim.Set();
			Assert.IsTrue(countdownEvent.Wait(TimeSpan.FromSeconds(30)));
			Assert.IsTrue(System.Threading.SpinWait.SpinUntil(() => !PhoneCallL.IsDialing,TimeSpan.FromSeconds(30)),"The answers were taken.");
			CollectionAssert.AreEqual(new[] { "POST /programs/1/PhoneCall","POST /programs/1/PhoneCall" },_kit.TakeRequests());
			Assert.AreEqual(0,_listMessages.Count);
		}
		#endregion DentalTek dials

		///<summary>XVWeb: the server signs in and answers a token for the address, anew for each start. Without one the viewer is opened as well, and asks for its own sign-in.</summary>
		[TestMethod]
		public void AToken_IsAskedForEachStart_AndNoneStopsNothing() {
			B.Program program=AddLink(B.ProgramName.XVWeb,"Password");
			_kit.Api.Serve(ApiOperations.GetProgramLinkToken,call => new JsonObject { ["Token"]=TOKEN,["ExpiresAt"]="2026-03-04T08:05:00Z" });
			_kit.TakeRequests();
			Assert.AreEqual(TOKEN,ProgramLinkCredentialsL.GetTokenOrNone(program));
			Assert.AreEqual(TOKEN,ProgramLinkCredentialsL.GetTokenOrNone(program));
			CollectionAssert.AreEqual(new[] { "POST /programs/1/Token","POST /programs/1/Token" },_kit.TakeRequests());
			_kit.Api.Serve(ApiOperations.GetProgramLinkToken,call => throw new FakeSetupListsApi.Refusal(502,"link_unreachable","It did not answer."));
			Assert.AreEqual("",ProgramLinkCredentialsL.GetTokenOrNone(program));
			Assert.AreEqual(0,_listMessages.Count);
		}

		///<summary>The Consumer Secret is told to no computer, so the server asks the postal service. The answer is as USPS gave it to this computer before.</summary>
		[TestMethod]
		public void TheAddressCheck_IsTheServers_AndItsAnswerIsReadAsBefore() {
			AddLink(B.ProgramName.USPSAddresses,B.UspsAddresses.PropConsumerSecret,(B.UspsAddresses.PropConsumerKey,"key-1"));
			B.Address address=new B.Address { Address1="100 Sample St",Address2="Unit 2",City="Sampleville",State="CA",Zip="90001" };
			foreach((string confirmation,string code) in new[] { ("Confirmed","Y"),("UnitMissing","D"),("UnitNotConfirmed","S"),("NotConfirmed","N"),("Unknown","None") }) {
				_kit.Api.Serve(ApiOperations.CheckPostalAddress,call => {
					Assert.AreEqual("100 Sample St|Unit 2|Sampleville|CA|90001",string.Join("|",new[] { "Address","Address2","City","State","Zip" }.Select(x => (string?)call.Body[x])));
					return new JsonObject { ["Result"]="Found",["Confirmation"]=confirmation,["Message"]=null,
						["Address"]=new JsonObject { ["Address"]="100 SAMPLE ST",["Address2"]="",["City"]="SAMPLEVILLE",["State"]="CA",["Zip"]="90001-1234" } };
				});
				B.USPSAddressValidationResponse response=B.USPSAddressValidationDatas.GetUSPSAddressValidationResponse(address);
				Assert.AreEqual(("100 SAMPLE ST",null,"SAMPLEVILLE","CA","90001","1234",code),(response.address.streetAddress,response.address.secondaryAddress,response.address.city,response.address.state,
					response.address.ZIPCode,response.address.ZIPPlus4,response.additionalInfo.DPVConfirmation));
			}
			_kit.Api.Serve(ApiOperations.CheckPostalAddress,call => new JsonObject { ["Result"]="NotFound",["Address"]=null,["Confirmation"]=null,["Message"]="No such street." });
			B.USPSAddressValidationResponse responseNotFound=B.USPSAddressValidationDatas.GetUSPSAddressValidationResponse(address);
			Assert.IsNull(responseNotFound.address);
			Assert.AreEqual("No such street.",responseNotFound.ErrorMessage);
			_kit.TakeRequests();
			Assert.IsNull(B.USPSAddressValidationDatas.GetUSPSAddressValidationResponse(new B.Address { City="Sampleville" }).address,"Too little to check.");
			Assert.AreEqual(0,_kit.TakeRequests().Count);
			try {
				foreach((int status,string code,B.UspsErrorKind uspsErrorKind) in new[] { (409,"not_configured",B.UspsErrorKind.NotConfigured),(502,"address_check_refused",B.UspsErrorKind.Credentials),
					(502,"address_check_unreachable",B.UspsErrorKind.Offline),(503,"address_check_busy",B.UspsErrorKind.Quota) })
				{
					_kit.Api.Serve(ApiOperations.CheckPostalAddress,call => throw new FakeSetupListsApi.Refusal(status,code,"In the server's words."));
					Assert.AreEqual(uspsErrorKind,Assert.ThrowsExactly<B.UspsApiException>(() => B.USPSAddressValidationDatas.GetUSPSAddressValidationResponse(address)).Kind,code);
				}
				Assert.IsFalse(B.UspsAddresses.IsReadyToVerify(),"Over the limit: nobody is asked for some minutes, as before.");
			}
			finally {
				B.UspsAddresses.ClearQuotaCooldown();
			}
		}

		///<summary>With nothing typed the server tests the secret that it has.</summary>
		[TestMethod]
		public void TheTestOfTheAddressCheck_SendsOnlyWhatIsTyped() {
			List<string> listBodies=new List<string>();
			bool isAccepted=true;
			_kit.Api.Serve(ApiOperations.TestPostalAddressCheck,call => {
				listBodies.Add(call.Body.ToJsonString());
				return new JsonObject { ["IsAccepted"]=isAccepted,["Reason"]=isAccepted ? null : "The key was refused." };
			});
			PostalAddressCalls.Test("key-1","",B.UspsEnvironment.Testing);
			PostalAddressCalls.Test("key-1",SECRET,B.UspsEnvironment.Production);
			CollectionAssert.AreEqual(new[] { "{\"ConsumerKey\":\"key-1\",\"Environment\":\"Testing\"}","{\"ConsumerKey\":\"key-1\",\"ConsumerSecret\":\""+SECRET+"\",\"Environment\":\"Production\"}" },listBodies);
			isAccepted=false;
			Assert.AreEqual("The key was refused.",Assert.ThrowsExactly<B.UspsApiException>(() => PostalAddressCalls.Test("key-1","",B.UspsEnvironment.Testing)).Message);
		}

		///<summary>Test Latency measures the way that the program asks: with the lists from the OpenPMS API, a round trip to it, and no database.</summary>
		[TestMethod]
		public void TestLatency_AsksTheApi_AndStopsAtARefusal() {
			B.LatencyResult latencyResult=B.LatencyMeasure.MeasureDatabase(3);
			Assert.AreEqual(3,latencyResult.Count);
			CollectionAssert.AreEqual(new[] { "GET /health","GET /health","GET /health" },_kit.TakeRequests());
			_kit.Server.HealthRefuseCode="client_not_registered";
			Assert.Throws<ApiException>(() => B.LatencyMeasure.MeasureDatabase(3));
			Assert.AreEqual(1,_kit.TakeRequests().Count);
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
