// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, sections 3.14 and 3.15): a program link's setup window saved as one request (ProgramLinkSave), its
// credentials apart from its settings, the rows a link needs, the program's own settings, and the credentials the program reads in both ways they can be
// stored. The rows are the caches', filled here; no database exists in this suite. Every credential is a made-up word, and none may reach the log.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.VendorDirect;
using OpenPmsDentalBusiness.VendorDirect.ProgramLinks;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ProgramLinkSaveTests {
		private const long NUM_PAYCONNECT=10;
		private const long NUM_XCHARGE=11;
		private const long NUM_OWN=12;
		private const long NUM_USPS=13;
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private readonly List<string> _listLog=new List<string>();
		private readonly List<string> _listShown=new List<string>();
		private List<ProgramProperty> _listProperties=null!;
		private JsonObject _jsonObjectWhole=null!;
		///<summary>The API answers that every link has its rows (Ensure).</summary>
		private bool _isNothingMissing;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_transport=ApiTestKit.CreateTransport(_server.Address,_listLog);
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.SetupLists;
			SetupListsL.ActionShowOverride=_listShown.Add;
			_server.SetupWholes=new FakeSetupWholesApi { FuncAnswerOther=AnswerPrograms };
			_listProperties=new List<ProgramProperty> {
				MakeProperty(1,NUM_PAYCONNECT,"Program Version","2",0),
				MakeProperty(2,NUM_PAYCONNECT,"API Secret",Protect("alpha"),0,isSecret:true),
				MakeProperty(3,NUM_PAYCONNECT,"Program Version","1",5),
				MakeProperty(4,NUM_PAYCONNECT,"API Secret",Protect("beta"),5,isSecret:true),
				MakeProperty(5,NUM_PAYCONNECT,"IsOnlinePaymentsEnabled","0",0),
				MakeProperty(6,NUM_XCHARGE,"IsOnlinePaymentsEnabled","1",0),
				MakeProperty(7,NUM_XCHARGE,"Password",MiscUtils.Encrypt("gamma"),0,isSecret:true),
			};
			FillCaches();
			_server.ClearRequests();
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			SetupListsL.ActionShowOverride=null;
			SetupListsL.FuncAskOverride=null;
			SetupListsL.FuncTypeAgainOverride=null;
			Clinics.ClearCache();
			_transport.Dispose();
			_server.Dispose();
			foreach(string secret in new[] { "alpha","beta","gamma","delta","osd1$","epsilon","zeta" }) {
				Assert.IsFalse(_listLog.Any(x => x.Contains(secret)),"A credential in the log.");
			}
		}

		#region The rows
		private static ProgramProperty MakeProperty(long key,long programNum,string desc,string value,long clinicNum,bool isSecret=false) {
			return new ProgramProperty { ProgramPropertyNum=key,ProgramNum=programNum,PropertyDesc=desc,PropertyValue=value,ComputerName="",ClinicNum=clinicNum,
				IsMasked=isSecret,IsHighSecurity=isSecret };
		}

		private static string Protect(string plain) {
			Assert.IsTrue(Secrets.Encrypt(plain,out string stored));
			return stored;
		}

		private void FillCaches() {
			Programs.FillCacheFromTable(B.Crud.ProgramCrud.ListToTable(new List<B.Program> {
				new B.Program { ProgramNum=NUM_PAYCONNECT,ProgName=ProgramName.PayConnect.ToString(),ProgDesc="PayConnect",Path="",CommandLine="",Note="",PluginDllName="",
					ButtonImage="",FileTemplate="",FilePath="",CustErr="" },
				new B.Program { ProgramNum=NUM_XCHARGE,ProgName=ProgramName.Xcharge.ToString(),ProgDesc="X-Charge",Enabled=true },
				new B.Program { ProgramNum=NUM_OWN,ProgName="",ProgDesc="Viewer",Path="viewer.exe" },
				new B.Program { ProgramNum=NUM_USPS,ProgName=ProgramName.USPSAddresses.ToString(),ProgDesc="USPS",Enabled=true } },"Program"));
			Clinics.FillCacheFromTable(B.Crud.ClinicCrud.ListToTable(new List<B.Clinic> { new B.Clinic { ClinicNum=5,Abbr="North" } }));
			ProgramProperties.FillCacheFromTable(B.Crud.ProgramPropertyCrud.ListToTable(_listProperties,"ProgramProperty"));
			ToolButItems.FillCacheFromTable(B.Crud.ToolButItemCrud.ListToTable(new List<ToolButItem> {
				new ToolButItem { ToolButItemNum=1,ProgramNum=NUM_OWN,ToolBar=EnumToolBar.ChartModule,ButtonText="View" } },"ToolButItem"));
			_jsonObjectWhole=new JsonObject { ["ProgramNum"]=NUM_PAYCONNECT,["ProgDesc"]="PayConnect",["Enabled"]=false,["Path"]="",["Note"]=null,
				["Properties"]=new JsonArray(_listProperties.Where(x => x.ProgramNum==NUM_PAYCONNECT).Select(x => (JsonNode?)new JsonObject { ["PropertyDesc"]=x.PropertyDesc,
					["ClinicNum"]=x.ClinicNum,["Value"]=x.IsMasked ? null : x.PropertyValue,["IsSet"]=true,["IsMasked"]=x.IsMasked,["IsHighSecurity"]=x.IsHighSecurity }).ToArray()) };
		}

		///<summary>The fake API's program links: their read, and what every other operation of theirs answers.</summary>
		private (int status,JsonObject? jsonObject)? AnswerPrograms(string method,string path) {
			switch(method+" "+path) {
				case "GET /programs/10/Whole":
					return (200,_jsonObjectWhole);
				case "GET /programs/13/Whole":
					return (200,new JsonObject { ["ProgramNum"]=NUM_USPS,["ProgDesc"]="USPS",["Enabled"]=true,["Properties"]=new JsonArray(MakeSetting(UspsAddresses.PropConsumerKey,"key-1"),
						MakeSetting(UspsAddresses.PropConsumerSecret,null),MakeSetting(UspsAddresses.PropEnvironment,UspsEnvironment.Production.ToString())) });
				case "GET /programs/12/Whole":
					return (200,new JsonObject { ["ProgramNum"]=NUM_OWN,["ProgDesc"]="Viewer",["Path"]="viewer.exe",["Enabled"]=false,["Properties"]=new JsonArray() });
				case "POST /programs/Save":
					return (200,new JsonObject { ["ProgramNum"]=31 });
				case "DELETE /programs/12":
				case "POST /programs/12/SetHiddenClinics":
				case "POST /programs/10/RotateSecret":
					return (204,null);
				case "POST /programs/Ensure":
				case "POST /programs/CopyToClinics":
					return (200,new JsonObject { ["Changed"]=_isNothingMissing ? new JsonArray() : new JsonArray("PayConnect") });
				case "POST /programs/MaintenanceCheck":
					return (200,new JsonObject { ["Check"]="AutoCodesDeleteWithNoItems",["Mode"]="Fix",["NumberFound"]=2,["Log"]="Autocodes deleted due to no items: 2" });
				case "POST /preferences/UpdateProgramSettings":
				case "POST /preferences/UpdateUserProgramSetting":
					return (200,new JsonObject { ["Changed"]=new JsonArray("CrmRefreshSeconds") });
				case "POST /providererxs/SetEnabled":
					return (200,new JsonObject { ["ProviderErxNum"]=1 });
				default:
					return null;
			}
		}

		private static JsonObject MakeSetting(string desc,string? value) {
			return new JsonObject { ["PropertyDesc"]=desc,["ClinicNum"]=0,["Value"]=value,["IsSet"]=true,["IsMasked"]=value==null,["IsHighSecurity"]=value==null };
		}

		private List<string> TakeRequests() {
			List<string> listRequests=_server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Substring("/api/v1".Length)).ToList();
			_server.ClearRequests();
			return listRequests;
		}

		private JsonObject GetBodySent() {
			return JsonNode.Parse(_server.GetRequests().Last(x => x.Method!="GET").Body)!.AsObject();
		}

		private static B.Program GetProgram(long programNum) {
			return Programs.GetFirstOrDefault(x => x.ProgramNum==programNum);
		}
		#endregion The rows

		#region One save
		[TestMethod]
		public void AWindowsWrites_AreOneRequest_WithOnlyWhatChanged_CredentialsApart() {
			B.Program program=GetProgram(NUM_PAYCONNECT);
			List<ProgramProperty> listProperties=ProgramProperties.GetForProgram(NUM_PAYCONNECT);
			ProgramProperty programPropertyXCharge=ProgramProperties.GetWhere(x => x.ProgramNum==NUM_XCHARGE && x.PropertyDesc=="IsOnlinePaymentsEnabled")[0];
			Assert.IsTrue(SetupListsL.TrySaveProgramLink(program,() => {
				program.Enabled=true;
				Programs.Update(program);
				listProperties.Find(x => x.ClinicNum==5 && x.PropertyDesc=="API Secret").PropertyValue=Protect("delta");
				listProperties.Find(x => x.PropertyDesc=="IsOnlinePaymentsEnabled").PropertyValue="1";
				listProperties.Add(new ProgramProperty { ProgramNum=NUM_PAYCONNECT,PropertyDesc="PaymentType",PropertyValue="44",ClinicNum=5,ComputerName="" });
				ProgramProperties.Sync(listProperties,NUM_PAYCONNECT);
				ProgramProperties.UpdateProgramPropertyWithValue(programPropertyXCharge,"0");
			}));
			JsonObject jsonObject=GetBodySent();
			Assert.AreEqual("{\"Enabled\":true,\"Properties\":[{\"PropertyDesc\":\"IsOnlinePaymentsEnabled\",\"ClinicNum\":0,\"Value\":\"1\"},"
				+"{\"PropertyDesc\":\"PaymentType\",\"ClinicNum\":5,\"Value\":\"44\"}],\"Secrets\":[{\"PropertyDesc\":\"API Secret\",\"ClinicNum\":5,\"Value\":\"delta\"}],"
				+"\"TurnOffOnlinePayments\":[{\"ProgramNum\":11,\"ClinicNum\":0}],\"ProgramNum\":10}",jsonObject.ToJsonString());
			Assert.AreNotEqual("",_server.GetRequests().Last().GetHeader("If-Match"));
			CollectionAssert.AreEqual(new[] { "GET /programs/10/Whole","POST /programs/Save" },TakeRequests());
		}

		[TestMethod]
		public void TheSameValues_AlsoACredentialEncryptedAgain_SendNothing() {
			ProgramProperty programProperty=ProgramProperties.GetWhere(x => x.ProgramPropertyNum==2)[0];
			B.Program program=GetProgram(NUM_PAYCONNECT);
			ProgramLinkSave.Run(program,() => {
				Programs.Update(program);
				VendorCredentials.WriteSecret(NUM_PAYCONNECT,"API Secret",0,"alpha");
				VendorCredentials.WriteSetting(NUM_PAYCONNECT,"Program Version",0,"2");
				ProgramProperties.Update(programProperty);
			});
			CollectionAssert.AreEqual(new[] { "GET /programs/10/Whole" },TakeRequests());
		}

		///<summary>The credentials as the API's list gives them, without their values.</summary>
		private List<ProgramProperty> TellNoCredentials() {
			List<ProgramProperty> listProperties=_listProperties.Select(x => x.IsMasked ? UntoldSettings.Make(x.ProgramPropertyNum,x.ProgramNum,x.PropertyDesc,x.ClinicNum) : x).ToList();
			UntoldSettings.FillCache(listProperties);
			return ProgramProperties.GetForProgram(NUM_PAYCONNECT);
		}

		///<summary>Saving anything else of the link sends nothing of a credential that was not told: an empty value would empty the one that is stored.</summary>
		[TestMethod]
		public void ACredentialThatWasNotTold_IsNeverSentAsEmpty_AlsoWhenTheWholeLinkIsSaved() {
			List<ProgramProperty> listProperties=TellNoCredentials();
			listProperties.Find(x => x.PropertyDesc=="IsOnlinePaymentsEnabled").PropertyValue="1";
			ProgramProperties.Sync(listProperties,NUM_PAYCONNECT);
			Assert.AreEqual("{\"Properties\":[{\"PropertyDesc\":\"IsOnlinePaymentsEnabled\",\"ClinicNum\":0,\"Value\":\"1\"}],\"ProgramNum\":10}",GetBodySent().ToJsonString());
			TakeRequests();
			ProgramProperties.Update(ProgramProperties.GetWhere(x => x.ProgramPropertyNum==2)[0]);
			Assert.IsFalse(TakeRequests().Any(x => !x.StartsWith("GET ",StringComparison.Ordinal)));
			//Its security level can't be saved without the value: refused here, and nothing is sent.
			ProgramProperty programProperty=ProgramProperties.GetWhere(x => x.ProgramPropertyNum==2)[0];
			programProperty.IsHighSecurity=false;
			Assert.ThrowsExactly<ColumnNotKnownException>(() => ProgramProperties.Update(programProperty));
			Assert.IsFalse(TakeRequests().Any(x => !x.StartsWith("GET ",StringComparison.Ordinal)));
		}

		[TestMethod]
		public void ACredentialThatWasNotTold_IsReplacedByOneThatIsTyped_AndEmptiedOnlyOnPurpose() {
			TellNoCredentials();
			ProgramLinkSave.Run(GetProgram(NUM_PAYCONNECT),() => {
				Assert.IsTrue(VendorCredentials.WriteSecret(NUM_PAYCONNECT,"API Secret",0,"delta"));
				Assert.IsTrue(VendorCredentials.WriteSecret(NUM_PAYCONNECT,"API Secret",5,""));
			});
			Assert.AreEqual("[{\"PropertyDesc\":\"API Secret\",\"ClinicNum\":0,\"Value\":\"delta\"},{\"PropertyDesc\":\"API Secret\",\"ClinicNum\":5,\"Value\":\"\"}]",
				GetBodySent()["Secrets"]!.ToJsonString());
		}

		///<summary>After a refusal the window's row does not know the value again, and the next Save sends what is typed again.</summary>
		[TestMethod]
		public void Refused_ACredentialThatWasNotTold_IsNotKnownAgain() {
			ProgramProperty programProperty=TellNoCredentials().Find(x => x.ProgramPropertyNum==2);
			B.Program program=GetProgram(NUM_PAYCONNECT);
			Action actionWrites=() => {
				ProgramProperties.UpdateProgramPropertyWithValue(programProperty,Protect("delta"));
			};
			_server.SetupWholes!.NextRefusal=FakeSetupWholesApi.MakeProblem(403,"forbidden","Not allowed.");
			Assert.IsFalse(SetupListsL.TrySaveProgramLink(program,actionWrites));
			Assert.IsFalse(programProperty.IsValueTold());
			Assert.IsTrue(SetupListsL.TrySaveProgramLink(program,actionWrites));
			Assert.AreEqual("delta",(string)GetBodySent()["Secrets"]![0]!["Value"]!);
		}

		///<summary>The program's own windows, opened with a credential that was not told. Returns the writes that Save sent, without what a window asks when it opens (Ensure).</summary>
		private List<string> SaveInWindow(Func<Form> funcOpen,Action<Form> actionType,DialogResult dialogResultExpected) {
			_isNothingMissing=true;
			_server.ClearRequests();
			List<Pref>? listPrefsBefore=UntoldSettings.FillPrefs();
			try {
				RunAsUser(() => {
					Userod userod=Security.CurUser;
					List<string> listMessages=WindowRig.Run(() => {
						Security.CurUser=userod;
						using Form form=funcOpen();
						WindowRig.Call(form,form.Name+"_Load");
						actionType(form);
						WindowRig.Call(form,"butSave_Click");
						Assert.AreEqual(dialogResultExpected,form.DialogResult);
					});
					Assert.AreEqual("",string.Join(" | ",listMessages.Concat(_listShown)));
				},EnumPermType.Setup,EnumPermType.ManageHighSecurityProgProperties);
			}
			finally {
				UntoldSettings.RestorePrefs(listPrefsBefore);
			}
			return _server.GetRequests().Where(x => x.Method!="GET" && !x.PathAndQuery.EndsWith("/programs/Ensure",StringComparison.Ordinal))
				.Select(x => x.Method+" "+x.PathAndQuery.Substring("/api/v1".Length)+" "+x.Body).ToList();
		}

		[TestMethod]
		public void ProgramProperty_WithACredentialThatWasNotTold_SavesNothingUntouched_AndExactlyWhatIsTyped() {
			Form Open() {
				ProgramProperty programProperty=TellNoCredentials().Find(x => x.ProgramPropertyNum==2)!;
				return new FormProgramProperty(ProgramProperties.IsStoredEncrypted(programProperty)) { ProgramPopertyCur=programProperty };
			}
			string shown="";
			List<string> listWrites=SaveInWindow(Open,form => shown=WindowRig.Get<Control>(form,"textValue").Text,DialogResult.Cancel);
			Assert.AreEqual("********",shown);
			CollectionAssert.AreEqual(new string[0],listWrites);
			listWrites=SaveInWindow(Open,form => WindowRig.Get<Control>(form,"textValue").Text="delta",DialogResult.OK);
			CollectionAssert.AreEqual(new[] { "POST /programs/Save {\"Secrets\":[{\"PropertyDesc\":\"API Secret\",\"ClinicNum\":0,\"Value\":\"delta\"}],\"ProgramNum\":10}" },listWrites);
			//Emptied on purpose: that is typed too.
			listWrites=SaveInWindow(Open,form => WindowRig.Get<Control>(form,"textValue").Text="",DialogResult.OK);
			CollectionAssert.AreEqual(new[] { "POST /programs/Save {\"Secrets\":[{\"PropertyDesc\":\"API Secret\",\"ClinicNum\":0,\"Value\":\"\"}],\"ProgramNum\":10}" },listWrites);
		}

		///<summary>USPS address validation, as the setup window of a link that has one credential.</summary>
		[TestMethod]
		public void ASetupWindow_WithACredentialThatWasNotTold_SavesNothingOfItUntouched_AndExactlyWhatIsTyped() {
			Form Open() {
				UntoldSettings.FillCache(new List<ProgramProperty> { MakeProperty(21,NUM_USPS,UspsAddresses.PropConsumerKey,"key-1",0),
					UntoldSettings.Make(22,NUM_USPS,UspsAddresses.PropConsumerSecret,0),
					MakeProperty(23,NUM_USPS,UspsAddresses.PropEnvironment,UspsEnvironment.Production.ToString(),0) });
				return new FormUspsAddressSetup();
			}
			string shown="";
			string status="";
			CollectionAssert.AreEqual(new string[0],SaveInWindow(Open,form => {
				shown=WindowRig.Get<Control>(form,"textConsumerSecret").Text;
				status=WindowRig.Get<Control>(form,"labelSecretStatus").Text;
			},DialogResult.OK));
			Assert.AreEqual("",shown);
			Assert.AreEqual("A secret is saved. Leave blank to keep it.",status);
			CollectionAssert.AreEqual(new[] { "POST /programs/Save {\"Properties\":[{\"PropertyDesc\":\"Consumer Key\",\"ClinicNum\":0,\"Value\":\"key-2\"}],\"ProgramNum\":13}" },
				SaveInWindow(Open,form => WindowRig.Get<Control>(form,"textConsumerKey").Text="key-2",DialogResult.OK));
			CollectionAssert.AreEqual(new[] { "POST /programs/Save {\"Secrets\":[{\"PropertyDesc\":\"Consumer Secret\",\"ClinicNum\":0,\"Value\":\"delta\"}],\"ProgramNum\":13}" },
				SaveInWindow(Open,form => WindowRig.Get<Control>(form,"textConsumerSecret").Text="delta",DialogResult.OK));
		}

		[TestMethod]
		public void AClinicWithoutRows_FollowsThePractice_AndPartOfAClinicIsRefused() {
			List<ProgramProperty> listProperties=ProgramProperties.GetForProgram(NUM_PAYCONNECT);
			ProgramProperties.Sync(listProperties.FindAll(x => x.ClinicNum==0),NUM_PAYCONNECT,new List<long> { 0,5 });
			Assert.AreEqual("{\"RemoveClinicNums\":[5],\"ProgramNum\":10}",GetBodySent().ToJsonString());
			TakeRequests();
			Assert.ThrowsExactly<InvalidOperationException>(() => ProgramProperties.Sync(listProperties.FindAll(x => x.ProgramPropertyNum!=3),NUM_PAYCONNECT));
			Assert.AreEqual(0,TakeRequests().Count);
		}

		[TestMethod]
		public void Refused_TheWindowsRowsAreAsTheyWere_SoSaveCanBePressedAgain() {
			B.Program program=GetProgram(NUM_PAYCONNECT);
			ProgramProperty programProperty=ProgramProperties.GetWhere(x => x.ProgramPropertyNum==1)[0];
			int countLogged=0;
			Action actionWrites=() => {
				program.Enabled=true;
				Programs.Update(program);
				ProgramProperties.UpdateProgramPropertyWithValue(programProperty,"3");
				ProgramLinkSave.Log(() => countLogged++,isWrittenByApi:false);
				ProgramLinkSave.Log(() => countLogged+=100,isWrittenByApi:true);
			};
			_server.SetupWholes!.NextRefusal=FakeSetupWholesApi.MakeProblem(403,"forbidden","Not allowed.");
			Assert.IsFalse(SetupListsL.TrySaveProgramLink(program,actionWrites));
			Assert.IsFalse(program.Enabled);
			Assert.AreEqual("2",programProperty.PropertyValue);
			Assert.AreEqual(1,_listShown.Count);
			Assert.AreEqual(0,countLogged,"Nothing was saved, so nothing is logged.");
			Assert.IsTrue(SetupListsL.TrySaveProgramLink(program,actionWrites));
			Assert.AreEqual("3",(string)GetBodySent()["Properties"]![0]!["Value"]!);
			Assert.AreEqual(1,countLogged,"The API writes the lines of credentials itself.");
		}

		///<summary>The API asks whether a stored SSH host key is the server's: No saves nothing and leaves the window open; Yes sends the same request with the answer.</summary>
		[TestMethod]
		public void AStoredHostKey_IsAsked_NoSavesNothing_YesSendsTheSameRequestWithTheAnswer() {
			B.Program program=GetProgram(NUM_PAYCONNECT);
			Action actionWrites=() => {
				program.Enabled=true;
				Programs.Update(program);
			};
			JsonObject MakeQuestion() {
				JsonObject problem=FakeSetupWholesApi.MakeProblem(409,"confirm_required","Accept the stored key?");
				problem["Reason"]="stored_host_key";
				problem["detail"]="sftp.example.com: ssh-ed25519 SHA256:exampleFingerprint";
				return problem;
			}
			List<string> listAsked=new List<string>();
			bool isYes=false;
			SetupListsL.FuncAskOverride=x => {
				listAsked.Add(x);
				return isYes;
			};
			_server.SetupWholes!.NextRefusal=MakeQuestion();
			Assert.IsFalse(SetupListsL.TrySaveProgramLink(program,actionWrites));
			Assert.AreEqual((1,0,false),(listAsked.Count,_listShown.Count,program.Enabled));
			StringAssert.Contains(listAsked[0],"SHA256:exampleFingerprint");
			StringAssert.Contains(listAsked[0],"by telephone");
			JsonObject jsonObjectFirst=GetBodySent();
			isYes=true;
			_server.SetupWholes!.NextRefusal=MakeQuestion();
			_server.ClearRequests();
			Assert.IsTrue(SetupListsL.TrySaveProgramLink(program,actionWrites));
			List<RecordedRequest> listSaves=_server.GetRequests().Where(x => x.Method=="POST").ToList();
			Assert.AreEqual(2,listSaves.Count);
			Assert.AreEqual(jsonObjectFirst.ToJsonString(),listSaves[0].Body);
			jsonObjectFirst["Confirm"]=new JsonArray("stored_host_key");
			Assert.AreEqual(jsonObjectFirst.ToJsonString(),listSaves[1].Body);
			Assert.AreNotEqual(listSaves[0].GetHeader("Idempotency-Key"),listSaves[1].GetHeader("Idempotency-Key"));
			Assert.AreEqual(listSaves[0].GetHeader("If-Match"),listSaves[1].GetHeader("If-Match"));
		}

		///<summary>Each stored password that the API needs again is typed again, the practice's and a clinic's, and goes with the same save. Cancel saves nothing, and one that the API
		///needs again although it was sent isn't asked for twice.</summary>
		[TestMethod]
		public void AChangedServer_AsksForEachPasswordOnce_AndSendsThemWithTheSameSave() {
			B.Program program=GetProgram(NUM_PAYCONNECT);
			Action actionWrites=() => {
				program.Path="https://new.example.com";
				Programs.Update(program);
			};
			List<string> listAsked=new List<string>();
			IReadOnlyList<string>? listTyped=null;
			SetupListsL.FuncTypeAgainOverride=(text,listLabels) => {
				listAsked.Add(string.Join("|",listLabels));
				return listTyped;
			};
			_server.SetupWholes!.NextRefusal=FakeSetupWholesApi.MakeSecretNeeded("Secrets.API Secret","Secrets.API Secret.5","Secrets.Server 1.2 key");
			Assert.IsFalse(SetupListsL.TrySaveProgramLink(program,actionWrites));
			Assert.AreEqual((1,0,""),(listAsked.Count,_listShown.Count,program.Path),"Cancel: nothing is saved, and nothing more is said.");
			Assert.AreEqual("API Secret (practice)|API Secret (North)|Server 1.2 key (practice)",listAsked[0],"Digits alone after the last dot are a clinic.");
			JsonObject jsonObjectFirst=GetBodySent();
			listTyped=new[] { "epsilon","zeta","epsilon" };
			_server.SetupWholes!.NextRefusal=FakeSetupWholesApi.MakeSecretNeeded("Secrets.API Secret","Secrets.API Secret.5","Secrets.Server 1.2 key");
			_server.ClearRequests();
			Assert.IsTrue(SetupListsL.TrySaveProgramLink(program,actionWrites));
			List<RecordedRequest> listSaves=_server.GetRequests().Where(x => x.Method=="POST").ToList();
			Assert.AreEqual(2,listSaves.Count);
			Assert.AreEqual(jsonObjectFirst.ToJsonString(),listSaves[0].Body);
			jsonObjectFirst["Secrets"]=new JsonArray(new JsonObject { ["PropertyDesc"]="API Secret",["ClinicNum"]=0,["Value"]="epsilon" },
				new JsonObject { ["PropertyDesc"]="API Secret",["ClinicNum"]=5,["Value"]="zeta" },new JsonObject { ["PropertyDesc"]="Server 1.2 key",["ClinicNum"]=0,["Value"]="epsilon" });
			Assert.AreEqual(jsonObjectFirst.ToJsonString(),listSaves[1].Body);
			Assert.AreNotEqual(listSaves[0].GetHeader("Idempotency-Key"),listSaves[1].GetHeader("Idempotency-Key"));
			Assert.AreEqual(listSaves[0].GetHeader("If-Match"),listSaves[1].GetHeader("If-Match"));
			//Needed again although it was sent: said, and not asked for a second time.
			FillCaches();//the link as it was
			program=GetProgram(NUM_PAYCONNECT);
			int countAsked=listAsked.Count;
			SetupListsL.FuncTypeAgainOverride=(text,listLabels) => {
				listAsked.Add(string.Join("|",listLabels));
				_server.SetupWholes!.NextRefusal=FakeSetupWholesApi.MakeSecretNeeded("Secrets.SftpPassword");
				return new[] { "epsilon" };
			};
			_server.SetupWholes!.NextRefusal=FakeSetupWholesApi.MakeSecretNeeded("Secrets.SftpPassword");
			Assert.IsFalse(SetupListsL.TrySaveProgramLink(program,actionWrites));
			Assert.AreEqual((countAsked+1,"SFTP password",1,""),(listAsked.Count,listAsked.Last(),_listShown.Count,program.Path));
		}

		///<summary>A password that is typed in the window goes in its own place; one that is typed again takes the place of the one in the save.</summary>
		[TestMethod]
		public void AChangedServer_APasswordTypedAgain_ReplacesTheOneInTheSave() {
			SetupListsL.FuncTypeAgainOverride=(text,listLabels) => new[] { "zeta" };
			_server.SetupWholes!.NextRefusal=FakeSetupWholesApi.MakeSecretNeeded("Secrets.API Secret.5");
			Assert.IsTrue(SetupListsL.TrySaveProgramLink(NUM_PAYCONNECT,() => {
				ProgramProperty programProperty=ProgramProperties.GetForProgram(NUM_PAYCONNECT).Find(x => x.ClinicNum==5 && x.PropertyDesc=="API Secret")!;
				ProgramProperties.UpdateProgramPropertyWithValue(programProperty,Protect("delta"));
			}));
			JsonArray jsonArraySecrets=GetBodySent()["Secrets"]!.AsArray();
			Assert.AreEqual("zeta",(string)jsonArraySecrets.Single()!["Value"]!);
		}

		///<summary>A program whose users each have a password: the question says how many, and Yes goes back as its Reason.</summary>
		[TestMethod]
		public void AChangedServerOfUsersPasswords_IsAsked_WithTheirNumber() {
			B.Program program=GetProgram(NUM_PAYCONNECT);
			List<string> listAsked=new List<string>();
			SetupListsL.FuncAskOverride=x => {
				listAsked.Add(x);
				return true;
			};
			JsonObject problem=FakeSetupWholesApi.MakeProblem(409,"confirm_required","Two users type theirs again.");
			problem["Reason"]="users_type_again";
			problem["count"]=2;
			_server.SetupWholes!.NextRefusal=problem;
			Assert.IsTrue(SetupListsL.TrySaveProgramLink(program,() => {
				program.Path="https://new.example.com";
				Programs.Update(program);
			}));
			StringAssert.Contains(listAsked.Single(),"Users with a stored password: 2");
			Assert.AreEqual("[\"users_type_again\"]",GetBodySent()["Confirm"]!.ToJsonString());
		}

		///<summary>The lines the API writes with a save are there once, and there is none of what nobody changed.</summary>
		[TestMethod]
		public void TheApisLines_AreItsOwn_AndThereIsNoneWhenNothingWasSent() {
			B.Program program=GetProgram(NUM_PAYCONNECT);
			int countLogged=0;
			Assert.IsTrue(SetupListsL.TrySaveProgramLink(program,() => {
				program.Enabled=true;
				Programs.Update(program);
				ProgramLinkSave.Log(() => countLogged++,isWrittenByApi:true);
			},out bool isLoggedByApi));
			Assert.AreEqual((true,0),(isLoggedByApi,countLogged));
			FillCaches();//the link again, as it is stored here
			program=GetProgram(NUM_PAYCONNECT);
			Assert.IsTrue(SetupListsL.TrySaveProgramLink(program,() => {
				Programs.Update(program);
				ProgramLinkSave.Log(() => countLogged++,isWrittenByApi:true);
			},out isLoggedByApi));
			Assert.AreEqual((true,0),(isLoggedByApi,countLogged),"Nothing to save: the API was not asked, and nobody changed anything.");
			//Writes made together outside a window's save, whose line follows them.
			bool isWrittenByApi=ProgramLinkSave.RunTogether(NUM_PAYCONNECT,() => VendorCredentials.WriteSetting(NUM_PAYCONNECT,"Program Version",0,"7"));
			ProgramLinkSave.Log(() => countLogged++,isWrittenByApi);
			Assert.AreEqual((true,0),(isWrittenByApi,countLogged));
			ApiRouting.FuncIsRoutedOverride=null;
			isWrittenByApi=ProgramLinkSave.RunTogether(NUM_PAYCONNECT,() => { });
			ProgramLinkSave.Log(() => countLogged++,isWrittenByApi);
			Assert.AreEqual((false,1),(isWrittenByApi,countLogged),"The area off: as ever.");
		}

		///<summary>Every line of a setup window that the service writes with the save (setup_programs.rs) waits for what the save says; none is written beside it.</summary>
		[TestMethod]
		public void TheWindowsThatTheApiWritesFor_WriteNoLineBesideIt() {
			string root=FrontDeskTests.FindRoot();
			foreach((string file,string[] arrayTexts) in new[] {
				("FormAdvertisingPostcardsSetup.cs",new[] { "PostcardMania API secret changed for ","PostcardMania: business associate agreement ","PostcardMania program link " }),
				("FormGlidewellSetup.cs",new[] { "_program.ProgDesc+\" \"+(_program.Enabled ? \"enabled.\"","Glidewell lab cases: business associate agreement " }),
				("FormGlobalPaymentsV2Setup.cs",new[] { "GlobalPaymentsV2.DisplayName+\" \"" }) })
			{
				string text=System.IO.File.ReadAllText(System.IO.Path.Combine(root,"OpenPmsDental","Forms",file));
				foreach(string line in arrayTexts) {
					int index=text.IndexOf(line,StringComparison.Ordinal);
					Assert.IsTrue(index>0,line);
					int indexFlag=text.IndexOf("isWrittenByApi:",index,StringComparison.Ordinal);
					Assert.IsTrue(text.Substring(indexFlag).StartsWith("isWrittenByApi:true",StringComparison.Ordinal),line);
				}
			}
			foreach((string file,string line) in new[] { ("FormMicrosoft365Setup.cs","Microsoft 365 email setup saved. Enabled: "),
				("FormCareCreditSetup.cs","'s connection settings were altered. ") })
			{
				string text=System.IO.File.ReadAllText(System.IO.Path.Combine(root,"OpenPmsDental","Forms",file));
				int index=text.IndexOf(line,StringComparison.Ordinal);
				StringAssert.Contains(text.Substring(index-250,250),"!isLoggedByApi",line);
			}
		}

		[TestMethod]
		public void ChangedElsewhere_IsRefused_ButNotAnotherSettingsChange() {
			B.Program program=GetProgram(NUM_PAYCONNECT);
			_jsonObjectWhole["Properties"]![0]!["Value"]="9";
			ProgramLinkSave.Run(program,() => {
				program.Note="Call the vendor first.";
				Programs.Update(program);
			});
			Assert.AreEqual("{\"Note\":\"Call the vendor first.\",\"ProgramNum\":10}",GetBodySent().ToJsonString());
			TakeRequests();
			ApiPreconditionFailedException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => ProgramProperties.SetProperty(NUM_PAYCONNECT,"Program Version","3"));
			StringAssert.StartsWith(ex.Message,"This program link was changed on another computer.");
			CollectionAssert.AreEqual(new[] { "GET /programs/10/Whole" },TakeRequests());
		}

		[TestMethod]
		public void OneWriteAlone_IsASaveOfItsOwn_ForEveryClinic_AndAPathOverride() {
			Assert.AreEqual(2,ProgramProperties.SetProperty(NUM_PAYCONNECT,"Program Version","3"));
			Assert.AreEqual(2,GetBodySent()["Properties"]!.AsArray().Count);
			Assert.IsTrue(VendorCredentials.WriteSecret(NUM_PAYCONNECT,"API Secret",7,"delta"),"A clinic that had no row of its own.");
			Assert.AreEqual("[{\"PropertyDesc\":\"API Secret\",\"ClinicNum\":7,\"Value\":\"delta\"}]",GetBodySent()["Secrets"]!.ToJsonString());
			ProgramProperties.InsertOrUpdateLocalOverridePath(NUM_OWN,@"D:\Viewer\viewer.exe");
			JsonObject jsonObject=GetBodySent()["PathOverride"]!.AsObject();
			Assert.AreEqual(ODEnvironment.MachineName.ToUpper(),(string)jsonObject["ComputerName"]!);
			Assert.AreEqual(@"D:\Viewer\viewer.exe",(string)jsonObject["Path"]!);
			CollectionAssert.AreEqual(Enumerable.Repeat(new[] { "GET /programs/10/Whole","POST /programs/Save" },2).SelectMany(x => x)
				.Concat(new[] { "GET /programs/12/Whole","POST /programs/Save" }).ToArray(),TakeRequests());
		}

		[TestMethod]
		public void ALinkOfThePracticesOwn_AddedWithItsButtonsAndPath_ThenChangedAndDeleted() {
			B.Program program=new B.Program { ProgName="",ProgDesc="Planner",Path="planner.exe" };
			Assert.IsTrue(SetupListsL.TrySaveProgramLink(program,() => {
				Programs.Insert(program);
				ProgramProperties.InsertOrUpdateLocalOverridePath(program.ProgramNum,"other.exe");
				ToolButItems.DeleteAllForProgram(program.ProgramNum);
				ToolButItems.Insert(new ToolButItem { ProgramNum=program.ProgramNum,ButtonText="Plan",ToolBar=EnumToolBar.TreatmentPlanModule });
			}));
			Assert.AreEqual(31,program.ProgramNum,"The new key is put into the row.");
			JsonObject jsonObject=GetBodySent();
			Assert.IsNull(jsonObject["ProgramNum"]);
			Assert.AreEqual("planner.exe other.exe Plan [\"TreatmentPlanModule\"]",jsonObject["Path"]+" "+jsonObject["PathOverride"]!["Path"]+" "+jsonObject["ButtonText"]+" "
				+jsonObject["ToolBars"]!.ToJsonString());
			CollectionAssert.AreEqual(new[] { "POST /programs/Save" },TakeRequests());
			//The same buttons made again are no change.
			ProgramLinkSave.Run(NUM_OWN,() => {
				ToolButItems.DeleteAllForProgram(NUM_OWN);
				ToolButItems.Insert(new ToolButItem { ProgramNum=NUM_OWN,ButtonText="View",ToolBar=EnumToolBar.ChartModule });
			});
			CollectionAssert.AreEqual(new[] { "GET /programs/12/Whole" },TakeRequests());
			Programs.Delete(GetProgram(NUM_OWN));
			Programs.Delete(new B.Program());//a new one that nothing has saved
			CollectionAssert.AreEqual(new[] { "GET /programs/12/Whole","DELETE /programs/12" },TakeRequests());
		}

		[TestMethod]
		public void XChargesPassword_WhichIsEncryptedInAnotherWay_IsReadAsItWasTyped() {
			ProgramProperty programProperty=ProgramProperties.GetWhere(x => x.ProgramPropertyNum==7)[0];
			_server.SetupWholes!.FuncAnswerOther=(method,path) => path=="/programs/11/Whole" ? (200,new JsonObject { ["ProgramNum"]=NUM_XCHARGE,
				["Properties"]=new JsonArray(new JsonObject { ["PropertyDesc"]="Password",["ClinicNum"]=0,["Value"]=null,["IsSet"]=true,["IsMasked"]=true }) })
				: AnswerPrograms(method,path);
			programProperty.PropertyValue=MiscUtils.Encrypt("delta");
			ProgramProperties.Update(programProperty);
			Assert.AreEqual("[{\"PropertyDesc\":\"Password\",\"ClinicNum\":0,\"Value\":\"delta\"}]",GetBodySent()["Secrets"]!.ToJsonString());
		}
		#endregion One save

		#region The other operations
		///<summary>Program Links opens with one question for every link, not one for each and another for each setting; a setup window with one for its own.</summary>
		[TestMethod]
		public void TheRowsOfEveryLink_AreEnsuredInOneQuestion() {
			_isNothingMissing=true;
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			try {
				Assert.IsFalse(OpenPmsDental.VendorDirect.ProgramLinkSetupRegistry.EnsureAllPrograms());
				Assert.AreEqual("{}",GetBodySent().ToJsonString(),"Every link.");
				CollectionAssert.AreEqual(new[] { "POST /programs/Ensure" },TakeRequests());
				Assert.IsFalse(UspsAddresses.EnsureProgram());
				Assert.AreEqual("{\"ProgNames\":[\"USPSAddresses\"]}",GetBodySent().ToJsonString());
				CollectionAssert.AreEqual(new[] { "POST /programs/Ensure" },TakeRequests());
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		///<summary>A refusal that has one word for a field names the field.</summary>
		[TestMethod]
		public void ARefusalOfOneWord_NamesItsField() {
			JsonObject problem=FakeSetupWholesApi.MakeProblem(400,"validation_failed","The request is not valid");
			problem["errors"]=new JsonArray(new JsonObject { ["field"]="ProgDesc",["code"]="required",["message"]="required" },
				new JsonObject { ["field"]="Path",["code"]="invalid",["message"]="Please enter a full address." });
			_server.SetupWholes!.NextRefusal=problem;
			Assert.IsFalse(SetupListsL.TrySave(() => ProgramLinkSave.SaveHiddenClinics(NUM_OWN,new List<long> { 5 },new List<long>(),() => new long[0])));
			Assert.AreEqual("The request is not valid\r\nProgDesc: required\r\nPlease enter a full address.",_listShown.Single());
		}

		[TestMethod]
		public void EnsuredRows_HiddenClinics_Copies_Rotation_ErxAndTheChecksFix() {
			Assert.IsTrue(Programs.InsertIfMissing(ProgramName.PostcardMania,"PostcardMania"));
			Assert.AreEqual("{\"ProgNames\":[\"PostcardMania\"]}",GetBodySent().ToJsonString());
			Assert.IsTrue(ProgramLinkSave.Ensure(null));
			ProgramLinkSave.SaveHiddenClinics(NUM_OWN,new List<long> { 0,5 },new List<long> { 7 },() => new long[] { 7 });
			Assert.AreEqual("{\"ClinicNums\":[0,5]}",GetBodySent().ToJsonString());
			ProgramLinkSave.SaveHiddenClinics(NUM_OWN,new List<long> { 0,5 },new List<long> { 0 },() => new long[] { 0,9 });
			Assert.AreEqual("{\"ClinicNums\":[0,9,5]}",GetBodySent().ToJsonString(),"Somebody else hid it for 9 meanwhile.");
			Assert.IsTrue(ProgramProperties.InsertForClinic(NUM_PAYCONNECT,new List<long> { 8 }));
			Assert.IsFalse(ProgramProperties.InsertForClinic(NUM_PAYCONNECT,new List<long>()),"Nothing is asked for no clinic.");
			ProgramPropertyRefreshTokenStore programPropertyRefreshTokenStore=new ProgramPropertyRefreshTokenStore(NUM_PAYCONNECT,"Refresh Token");
			Assert.IsTrue(programPropertyRefreshTokenStore.TryReplace("alpha","beta"));
			Assert.AreEqual("beta",(string)GetBodySent()["ValueNew"]!,"As it is: the API encrypts it.");
			_server.SetupWholes!.NextRefusal=FakeSetupWholesApi.MakeProblem(409,"changed_elsewhere","Another computer was first.");
			Assert.IsFalse(programPropertyRefreshTokenStore.TryReplace("alpha","beta"));
			//QuickBooks Online's expiry goes with the token, which any user's call stores (no read of the link, which asks for Setup).
			Assert.IsTrue(ProgramLinkSave.RotateSecret(NUM_PAYCONNECT,"Refresh Token","beta","beta",new DateTime(2027,3,1,8,30,0)));
			JsonObject jsonObject=GetBodySent();
			Assert.AreEqual(("beta","beta"),((string)jsonObject["ValueOld"]!,(string)jsonObject["ValueNew"]!));
			Assert.AreEqual(new DateTimeOffset(2027,3,1,8,30,0,TimeSpan.Zero),DateTimeOffset.Parse((string)jsonObject["RefreshTokenExpires"]!,
				System.Globalization.CultureInfo.InvariantCulture));
			Assert.AreEqual("Autocodes deleted due to no items: 2\r\n",DatabaseMaintenances.AutoCodesDeleteWithNoItems(false,DbmMode.Fix));
			CollectionAssert.AreEqual(new[] { "POST /programs/Ensure","POST /programs/Ensure","POST /programs/12/SetHiddenClinics","POST /programs/12/SetHiddenClinics","POST /programs/CopyToClinics",
				"POST /programs/10/RotateSecret","POST /programs/10/RotateSecret","POST /programs/10/RotateSecret","POST /programs/MaintenanceCheck" },TakeRequests());
		}

		///<summary>Parity: three checks of Database Maintenance whose fix the API has now; no database is here.</summary>
		[TestMethod]
		public void MaintenanceChecksOfTheSetupLists_AreFixedByTheApi() {
			foreach((string check,Func<bool,DbmMode,string> funcFix) in new (string,Func<bool,DbmMode,string>)[] {
				(nameof(DatabaseMaintenances.AutomationTriggersWithNoSheetDefs),DatabaseMaintenances.AutomationTriggersWithNoSheetDefs),
				(nameof(DatabaseMaintenances.ComputerPrefDuplicates),DatabaseMaintenances.ComputerPrefDuplicates),
				(nameof(DatabaseMaintenances.QuickPasteNoteWithInvalidCatNum),DatabaseMaintenances.QuickPasteNoteWithInvalidCatNum) })
			{
				Assert.AreEqual("Autocodes deleted due to no items: 2\r\n",funcFix(true,DbmMode.Fix),"The API's words.");
				JsonObject jsonObject=GetBodySent();
				Assert.AreEqual((check,"Fix",true),((string)jsonObject["Check"]!,(string)jsonObject["Mode"]!,(bool)jsonObject["Verbose"]!));
			}
			CollectionAssert.AreEqual(Enumerable.Repeat("POST /programs/MaintenanceCheck",3).ToArray(),TakeRequests());
		}

		[TestMethod]
		public void Ensure_WhenTheApiCannotBeUsed_StopsNothing() {
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.SetupLists;
			_server.SetupWholes!.NextRefusal=FakeSetupWholesApi.MakeProblem(500,"internal","Stopped.");
			Assert.IsFalse(Programs.InsertIfMissing(ProgramName.PostcardMania,"PostcardMania"));
			Assert.IsTrue(_listLog.Count>0);
		}

		[TestMethod]
		public void ProgramSettings_WithTheValueRead_AndTheApisWordsWhenRefused() {
			ForkSettings.FillCacheFromTable(B.Crud.ForkSettingCrud.ListToTable(new List<ForkSetting> { new ForkSetting { SettingKey="CrmRefreshSeconds",SettingValue="30" } },
				"ForkSetting"));
			List<ForkSetting> listSettings=new List<ForkSetting> { new ForkSetting { SettingKey="CrmRefreshSeconds",SettingValue="60" } };
			RunAsSetupUser(() => {
				CollectionAssert.AreEqual(new[] { "CrmRefreshSeconds" },ForkSettings.Save(listSettings,EnumPermType.Setup,"CRM settings"));
				Assert.AreEqual("{\"Items\":[{\"SettingKey\":\"CrmRefreshSeconds\",\"SettingValue\":\"60\",\"ValueOld\":\"30\"}]}",GetBodySent().ToJsonString());
				Assert.AreEqual("60",ForkSettings.GetCachedOrDefault("CrmRefreshSeconds",null),"This computer reads the new value.");
				_server.SetupWholes!.NextRefusal=FakeSetupWholesApi.MakeProblem(409,"use_other_operation","This setting is changed elsewhere.");
				Assert.AreEqual("This setting is changed elsewhere.",
					Assert.ThrowsExactly<ApplicationException>(() => ForkSettings.Save(listSettings,EnumPermType.Setup,"CRM settings")).Message);
				//The record of an import of EHR value sets: what it did begins the API's line, on one line; no other setting takes it.
				CollectionAssert.AreEqual(new[] { "CrmRefreshSeconds" },ForkSettings.Save(new List<ForkSetting> {
					new ForkSetting { SettingKey=EhrValueSetImport.KEY_RELEASE,SettingValue="{}" } },EnumPermType.Setup,"EHR value sets imported:\r\nSynthetic release"),
					"The stand-in's answer.");
				Assert.AreEqual("EHR value sets imported:  Synthetic release",(string)GetBodySent()["Items"]![0]!["LogText"]!);
				//A user's own setting, compared and set.
				string key="DictationShowFirst"+Security.CurUser.UserNum;
				Assert.IsTrue(ForkSettings.UpdateValueIfUnchanged(key,null,"Text"));
				Assert.AreEqual("Text",ForkSettings.GetCachedOrDefault(key,null),"This computer reads the new value.");
				Assert.AreEqual("{\"Setting\":\"DictationShowFirst\",\"SettingValue\":\"Text\",\"ValueOld\":null}",GetBodySent().ToJsonString());
				_server.SetupWholes!.NextRefusal=FakeSetupWholesApi.MakeProblem(409,"changed_elsewhere","Changed.");
				Assert.IsFalse(ForkSettings.UpdateValueIfUnchanged(key,"Text","Note"));
				Assert.IsTrue(ForkSettings.UpdateOwnValueIfUnchanged(key,"Text","Note"),"Dictation's way.");
				Assert.AreEqual("{\"Setting\":\"DictationShowFirst\",\"SettingValue\":\"Note\",\"ValueOld\":\"Text\"}",GetBodySent().ToJsonString());
			});
		}

		///<summary>CRASH-FOLDER: an API from before the setting refuses it, and the user reads that; one that knows it stores it.</summary>
		[TestMethod]
		public void TheFolderForCrashReports_WithAnApiThatDoesNotKnowIt_AndWithOneThatDoes() {
			ForkSettings.FillCacheFromTable(B.Crud.ForkSettingCrud.ListToTable(new List<ForkSetting>(),"ForkSetting"));
			RunAsSetupUser(() => {
				_server.SetupWholes!.NextRefusal=FakeSetupWholesApi.MakeProblem(422,"unknown_setting","Some keys are not settings.");
				StringAssert.Contains(CrashFolder.Save("\\\\server\\share"),"doesn't know this setting yet");
				Assert.AreEqual("",CrashFolder.GetStored());
				_server.SetupWholes!.NextRefusal=FakeSetupWholesApi.MakeProblem(409,"changed_elsewhere","Changed.");
				Assert.AreNotEqual("",CrashFolder.Save("\\\\server\\share"));
				Assert.AreEqual("",CrashFolder.Save("\\\\server\\share"));
				Assert.AreEqual("{\"Items\":[{\"SettingKey\":\"CrashReportFolder\",\"SettingValue\":\"\\\\\\\\server\\\\share\",\"ValueOld\":null}]}",GetBodySent().ToJsonString());
			});
		}

		///<summary>With a made-up user who has Setup, from the caches.</summary>
		private static void RunAsSetupUser(Action action) {
			RunAsUser(action,EnumPermType.Setup);
		}

		private static void RunAsUser(Action action,params EnumPermType[] arrayPermTypes) {
			Userod userodWas=Security.CurUser;
			UserGroupAttaches.FillCacheFromTable(B.Crud.UserGroupAttachCrud.ListToTable(new List<UserGroupAttach> {
				new UserGroupAttach { UserGroupAttachNum=1,UserNum=77,UserGroupNum=3 } },"UserGroupAttach"));
			GroupPermissions.FillCacheFromTable(B.Crud.GroupPermissionCrud.ListToTable(arrayPermTypes.Select((x,i) =>
				new GroupPermission { GroupPermNum=i+1,UserGroupNum=3,PermType=x }).ToList(),"GroupPermission"));
			try {
				Security.CurUser=new Userod { UserNum=77,UserName="Synthetic" };
				action();
			}
			finally {
				Security.CurUser=userodWas;
				ForkSettings.ClearCache();
			}
		}
		#endregion The other operations

		#region Credentials read in both ways they can be stored
		[TestMethod]
		public void CredentialsStoredAsTyped_AreReadEncryptedToo() {
			(ProgramName programName,string desc,Func<string> funcRead)[] arrayReaders=new (ProgramName,string,Func<string>)[] {
				(ProgramName.CallFire,"Key From CallFire",ProgramLinkSecrets.GetCallFireKey),
				(ProgramName.DemandForce,"Enter your DemandForce license key (required)",ProgramLinkSecrets.GetDemandForceLicenseKey),
				(ProgramName.DentalTekSmartOfficePhone,"Enter your API Token",() => ProgramLinkSecrets.TryGetDentalTekApiToken(out string apiToken) ? apiToken : "not told"),
				(ProgramName.Divvy,"API Key",ProgramLinkSecrets.GetDivvyApiKey),
				(ProgramName.Divvy,"Password",ProgramLinkSecrets.GetDivvyPassword),
				(ProgramName.Pearl,"Client Secret",() => ProgramLinkSecrets.TryGetPearlClientSecret(out string clientSecret) ? clientSecret : "not told"),
				(ProgramName.PayConnect,"Patient Portal Payments Token",() => {
					ProgramProperties.GetPayConnectPatPortalCreds(0,out PayConnect.WebPaymentProperties webPaymentProperties);
					return webPaymentProperties.Token;
				}),
			};
			foreach((ProgramName programName,string desc,Func<string> funcRead) in arrayReaders) {
				foreach(string stored in new[] { "alpha",Protect("alpha"),"" }) {
					Programs.FillCacheFromTable(B.Crud.ProgramCrud.ListToTable(new List<B.Program> {
						new B.Program { ProgramNum=1,ProgName=programName.ToString(),Enabled=true } },"Program"));
					ProgramProperties.FillCacheFromTable(B.Crud.ProgramPropertyCrud.ListToTable(new List<ProgramProperty> { MakeProperty(1,1,desc,stored,0) },"ProgramProperty"));
					Assert.AreEqual(stored=="" ? "" : "alpha",funcRead(),programName+", "+desc);
				}
			}
			Assert.AreEqual(0,TakeRequests().Count);
		}
		#endregion Credentials read in both ways they can be stored
	}
}
