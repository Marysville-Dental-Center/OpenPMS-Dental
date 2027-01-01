// READS-SETUP (docs/port-notes/READS-SETUP.md, section 13): the setup windows of X-Charge, Global Payments V1, PayConnect and PaySimple as a practice has them, with a password or key that is stored and that
// the OpenPMS API does not tell: each opens, a save sends nothing of it untouched, and exactly what is typed. No window is shown and no card company is asked. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;
using EdgeDescs=OpenPmsDentalBusiness.ProgramProperties.PropertyDescs.EdgeExpress;
using PayConnectDescs=OpenPmsDentalBusiness.PayConnect.ProgramProperties;
using PaySimpleDescs=OpenPmsDentalBusiness.PaySimple.PropertyDescs;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CardSetupWindowTests {
		private const string KEY_NEW="AbCdEfGh12345678AbCdEfGh12345678";
		private const long PAY_TYPE=44;
		private static readonly ProgramName[] _arrayLinks={ ProgramName.Xcharge,ProgramName.EdgeExpress,ProgramName.PayConnect,ProgramName.PaySimple,ProgramName.MeetInTheCloud };
		private AreaKit _kit=null!;
		private List<Pref>? _listPrefsBefore;
		private readonly List<string> _listShown=new List<string>();
		///<summary>The bodies of saveProgramLink.</summary>
		private readonly List<string> _listSaves=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			_kit=new AreaKit(ApiArea.SetupLists);
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			SetupListsL.ActionShowOverride=_listShown.Add;
			_listPrefsBefore=UntoldSettings.FillPrefs();
			Defs.FillCacheFromTable(B.Crud.DefCrud.ListToTable(new List<Def> { new Def { DefNum=PAY_TYPE,Category=DefCat.PaymentTypes,ItemName="Card" } },"Def"));
			UserGroupAttaches.FillCacheFromTable(B.Crud.UserGroupAttachCrud.ListToTable(new List<UserGroupAttach> {
				new UserGroupAttach { UserGroupAttachNum=1,UserNum=AreaKit.UserNumMe,UserGroupNum=3 } },"UserGroupAttach"));
			GroupPermissions.FillCacheFromTable(B.Crud.GroupPermissionCrud.ListToTable(new[] { EnumPermType.Setup,EnumPermType.ManageHighSecurityProgProperties }
				.Select((x,i) => new GroupPermission { GroupPermNum=i+1,UserGroupNum=3,PermType=x }).ToList(),"GroupPermission"));
			//The save compares the link's buttons too. Without a class before that left the list, it would be asked for, and no address is set here.
			ToolButItems.FillCacheFromTable(B.Crud.ToolButItemCrud.ListToTable(new List<ToolButItem>(),"ToolButItem"));
			_kit.Api.Serve(ApiOperations.EnsureProgramLinks,call => new JsonObject { ["Changed"]=new JsonArray() });
		}

		[TestCleanup]
		public void TestCleanup() {
			SetupListsL.ActionShowOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			Defs.FillCacheFromTable(B.Crud.DefCrud.ListToTable(new List<Def>(),"Def"));
			Clinics.FillCacheFromTable(B.Crud.ClinicCrud.ListToTable(new List<Clinic>()));
			UntoldSettings.RestorePrefs(_listPrefsBefore);
			List<string> listLog=_kit.ListLog;
			_kit.Dispose();
			Assert.IsFalse(listLog.Any(x => x.Contains(KEY_NEW)),"A credential in the log.");
		}

		#region The kit
		private static long NumOf(ProgramName programName) {
			return Array.IndexOf(_arrayLinks,programName)+1;
		}

		///<summary>The link with these settings, in the lists and at the API; value null: stored and not told.</summary>
		private void SetLink(ProgramName programName,bool isEnabled,params (string desc,string? value,long clinicNum)[] arrayProperties) {
			long programNum=NumOf(programName);
			Programs.FillCacheFromTable(B.Crud.ProgramCrud.ListToTable(_arrayLinks.Select(x => new B.Program { ProgramNum=NumOf(x),ProgName=x.ToString(),ProgDesc=x+" cards",
				Enabled=isEnabled && x==programName,Path=x==ProgramName.Xcharge ? typeof(CardSetupWindowTests).Assembly.Location : "" }).ToList(),"Program"));
			UntoldSettings.FillCache(arrayProperties.Select((x,i) => x.value==null ? UntoldSettings.Make(i+1,programNum,x.desc,x.clinicNum)
				: new ProgramProperty { ProgramPropertyNum=i+1,ProgramNum=programNum,PropertyDesc=x.desc,PropertyValue=x.value,ComputerName="",ClinicNum=x.clinicNum }).ToList());
			string path="/programs/"+programNum+"/Whole";
			_kit.Api.Documents[path]=new JsonObject { ["ProgramNum"]=programNum,["ProgDesc"]=programName+" cards",["Enabled"]=isEnabled,["Properties"]=new JsonArray(arrayProperties
				.Select(x => (JsonNode?)new JsonObject { ["PropertyDesc"]=x.desc,["ClinicNum"]=x.clinicNum,["Value"]=x.value,["IsSet"]=x.value!="",["IsMasked"]=x.value==null,
					["IsHighSecurity"]=x.value==null }).ToArray()) };
			_listSaves.Clear();
			_kit.Api.Serve(ApiOperations.SaveProgramLink,call => {
				_listSaves.Add(call.Body.ToJsonString());
				return new JsonObject { ["ProgramNum"]=programNum };
			},call => path);
		}

		///<summary>Opens the window, does something in it and saves. What it says while that happens, "" for nothing.</summary>
		private string Save<T>(Action<T> actionType,DialogResult dialogResultExpected=DialogResult.OK) where T:Form,new() {
			Userod userod=Security.CurUser;
			List<string> listMessages=WindowRig.Run(() => {
				Security.CurUser=userod;
				using T form=new T();
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				WindowRig.Call(form,form.Name+"_Load");
				actionType(form);
				WindowRig.Call(form,"butSave_Click");
				Assert.AreEqual(dialogResultExpected,form.DialogResult,"What it said: "+string.Join(" | ",_listShown));
			});
			return string.Join(" | ",listMessages.Concat(_listShown));
		}

		private static void AssertNotShown(Form form,string textBoxName) {
			TextBox textBox=WindowRig.Get<TextBox>(form,textBoxName);
			Assert.AreEqual(("","(not shown)"),(textBox.Text,textBox.PlaceholderText),textBoxName);
		}

		private static string Secret(string desc,string value,long clinicNum=0) {
			return "{\"PropertyDesc\":\""+desc+"\",\"ClinicNum\":"+clinicNum+",\"Value\":\""+value+"\"}";
		}

		private static string SecretsOnly(ProgramName programName,params string[] arraySecrets) {
			return "{\"Secrets\":["+string.Join(",",arraySecrets)+"],\"ProgramNum\":"+NumOf(programName)+"}";
		}
		#endregion The kit

		[TestMethod]
		public void XCharge_WithAPasswordAndAKeyThatAreNotTold() {
			void Set() => SetLink(ProgramName.Xcharge,true,("Username","shared",0),("Password",null,0),("XWebID","123456789012",0),("AuthKey",null,0),("TerminalID","12345678",0),
				("PaymentType","44",0),("PromptSignature","1",0),("PrintReceipt","0",0),("IsOnlinePaymentsEnabled","0",0));
			Set();
			//Enabled, so everything has to be filled in: what is stored counts.
			Assert.AreEqual("",Save<FormXchargeSetup>(form => {
				AssertNotShown(form,"textPassword");
				AssertNotShown(form,"textAuthKey");
			}));
			Assert.AreEqual(0,_listSaves.Count);
			Set();
			Assert.AreEqual("",Save<FormXchargeSetup>(form => WindowRig.Get<TextBox>(form,"textPassword").Text="delta"));
			CollectionAssert.AreEqual(new[] { SecretsOnly(ProgramName.Xcharge,Secret("Password","delta")) },_listSaves);
			Set();
			Assert.AreEqual("",Save<FormXchargeSetup>(form => WindowRig.Get<TextBox>(form,"textAuthKey").Text=KEY_NEW));
			CollectionAssert.AreEqual(new[] { SecretsOnly(ProgramName.Xcharge,Secret("AuthKey",KEY_NEW)) },_listSaves);
			//Taken away with the Delete key: then it is missing.
			Set();
			StringAssert.Contains(Save<FormXchargeSetup>(form => WindowRig.Get<NotShownBox>(form,"_notShownBoxPassword").Clear(),DialogResult.None),"username and password");
			Assert.AreEqual(0,_listSaves.Count);
		}

		///<summary>The window holds the keys plain and encrypts them for the save. After a refusal they stayed encrypted, so a clinic chosen then showed one that is too long, and could not be left.</summary>
		[TestMethod]
		public void XCharge_AfterARefusal_TheKeysArePlainAgain() {
			SetLink(ProgramName.Xcharge,false,("Username","shared",0),("Password",null,0),("XWebID","123456789012",0),("AuthKey",KEY_NEW,0),("TerminalID","12345678",0),
				("PaymentType","44",0),("PromptSignature","1",0),("PrintReceipt","0",0),("IsOnlinePaymentsEnabled","0",0));
			_kit.Api.Serve(ApiOperations.SaveProgramLink,x => throw new FakeSetupListsApi.Refusal(409,"not_now","Not now."));
			Save<FormXchargeSetup>(form => WindowRig.Get<TextBox>(form,"textPassword").Text="delta",DialogResult.None);
			_listShown.Clear();
			string? keyAfter=null;
			Save<FormXchargeSetup>(form => {
				WindowRig.Get<TextBox>(form,"textPassword").Text="delta";
				WindowRig.Call(form,"butSave_Click");
				keyAfter=WindowRig.Get<List<ProgramProperty>>(form,"_listProgramProperties").Single(x => x.PropertyDesc=="AuthKey").PropertyValue;
			},DialogResult.None);
			Assert.AreEqual(KEY_NEW,keyAfter);
			Assert.AreEqual(2,_listShown.Count,string.Join(" | ",_listShown));
		}

		[TestMethod]
		public void GlobalPaymentsV1_WithAKeyThatIsNotTold() {
			void Set() => SetLink(ProgramName.EdgeExpress,true,(EdgeDescs.PromptSignature,"1",0),(EdgeDescs.PrintReceipt,"0",0),(EdgeDescs.XWebID,"123456789012",0),(EdgeDescs.AuthKey,null,0),
				(EdgeDescs.TerminalID,"12345678",0),(EdgeDescs.PaymentType,"44",0),(EdgeDescs.ForceRecurringCharge,"0",0),(EdgeDescs.PreventSavingNewCC,"0",0),(EdgeDescs.IsOnlinePaymentsEnabled,"0",0),
				(EdgeExpress.PropertyDescs.ReturnMode,EdgeExpressReturnMode.Embedded.ToString(),0),(EdgeExpress.PropertyDescs.ReturnUrl,"",0),(EdgeExpress.PropertyDescs.UseTestGateway,"0",0));
			Set();
			Assert.AreEqual("",Save<FormEdgeExpressSetup>(form => AssertNotShown(form,"textAuthKey")));
			Assert.AreEqual(0,_listSaves.Count);
			Set();
			Assert.AreEqual("",Save<FormEdgeExpressSetup>(form => WindowRig.Get<TextBox>(form,"textAuthKey").Text=KEY_NEW));
			CollectionAssert.AreEqual(new[] { SecretsOnly(ProgramName.EdgeExpress,Secret(EdgeDescs.AuthKey,KEY_NEW)) },_listSaves);
			Set();
			StringAssert.Contains(Save<FormEdgeExpressSetup>(form => WindowRig.Get<TextBox>(form,"textAuthKey").Text="short",DialogResult.None),"32 alphanumeric");
			Assert.AreEqual(0,_listSaves.Count);
		}

		[TestMethod]
		public void PayConnect_WithAKeyAndASecretThatAreNotTold() {
			void Set() => SetLink(ProgramName.PayConnect,true,(PayConnectDescs.ApiKey,null,0),(PayConnectDescs.ApiSecret,null,0),(PayConnectDescs.UseSandbox,"0",0),("PaymentType","44",0),
				(PayConnectDescs.DefaultProcessingMethod,"0",0),(PayConnectDescs.ProgramVersion,PayConnect.Version2,0),(PayConnectDescs.PatientPortalPaymentsToken,null,0));
			Set();
			Assert.AreEqual("",Save<FormPayConnectSetup>(form => {
				AssertNotShown(form,"textAPIKey");
				AssertNotShown(form,"textAPISecret");
			}));
			Assert.AreEqual(0,_listSaves.Count);
			Set();
			Assert.AreEqual("",Save<FormPayConnectSetup>(form => WindowRig.Get<TextBox>(form,"textAPISecret").Text="delta"));
			CollectionAssert.AreEqual(new[] { SecretsOnly(ProgramName.PayConnect,Secret(PayConnectDescs.ApiSecret,"delta")) },_listSaves);
			//The test: by the server with what is typed, the rest from what is stored; this computer by itself can't, and says so.
			List<string> listTests=new List<string>();
			_kit.Api.Serve(ApiOperations.TestSystemProgramLink,call => {
				listTests.Add(call.Body.ToJsonString());
				return new JsonObject { ["ProgramNum"]=NumOf(ProgramName.PayConnect),["ClinicNum"]=0,["Passed"]=true,["DateTimeTested"]="2026-03-04T08:00:00Z" };
			});
			try {
				foreach(bool isByServer in new[] { true,false }) {
					Set();
					OpenPmsDentalBusiness.Api.Ledger.CardTerminals.FuncIsTestOfferedOverride=() => isByServer;
					string said=Save<FormPayConnectSetup>(form => {
						WindowRig.Get<TextBox>(form,"textAPISecret").Text="delta";
						WindowRig.Call(form,"butMerchantInfo_Click");
					});
					StringAssert.Contains(said,isByServer ? "Connected." : "Type both again first.");
				}
			}
			finally {
				OpenPmsDentalBusiness.Api.Ledger.CardTerminals.FuncIsTestOfferedOverride=null;
			}
			CollectionAssert.AreEqual(new[] { "{\"ClinicNum\":0,\"IsSandbox\":false,\"Values\":{\"Secret\":\"delta\"}}" },listTests);
		}

		private static (string desc,string? value,long clinicNum)[] MakePaySimple(string userName,long clinicNum) {
			return new (string,string?,long)[] { (PaySimpleDescs.PaySimpleApiUserName,userName,clinicNum),(PaySimpleDescs.PaySimpleApiKey,null,clinicNum),(PaySimpleDescs.PaySimplePayTypeCC,"44",clinicNum),
				(PaySimpleDescs.PaySimplePayTypeACH,"44",clinicNum),(PaySimpleDescs.PaySimplePreventSavingNewCC,"0",clinicNum),(PaySimpleDescs.PaySimplePrintReceipt,"0",clinicNum),
				(PaySimpleDescs.PaySimpleIsOnlinePaymentsEnabled,"0",clinicNum),(PaySimpleDescs.PaySimpleEnvironment,PaySimple.Environments.Production,clinicNum) };
		}

		[TestMethod]
		public void PaySimple_WithAKeyThatIsNotTold() {
			void Set() => SetLink(ProgramName.PaySimple,false,MakePaySimple("shared",0).Append((PaySimpleDescs.PaySimpleAchStatusCheck,"1",0L)).ToArray());
			Set();
			Assert.AreEqual("",Save<FormPaySimpleSetup>(form => AssertNotShown(form,"textKey")));
			Assert.AreEqual(0,_listSaves.Count);
			Set();
			Assert.AreEqual("",Save<FormPaySimpleSetup>(form => WindowRig.Get<TextBox>(form,"textKey").Text="delta"));
			CollectionAssert.AreEqual(new[] { SecretsOnly(ProgramName.PaySimple,Secret(PaySimpleDescs.PaySimpleApiKey,"delta")) },_listSaves);
			Set();
			Assert.AreEqual("",Save<FormPaySimpleSetup>(form => WindowRig.Get<NotShownBox>(form,"_notShownBoxKey").Clear()));
			CollectionAssert.AreEqual(new[] { SecretsOnly(ProgramName.PaySimple,Secret(PaySimpleDescs.PaySimpleApiKey,"")) },_listSaves,"Taken away with the Delete key.");
			Set();
			StringAssert.Contains(Save<FormPaySimpleSetup>(form => {
				WindowRig.Get<TextBox>(form,"textUsername").Text="another";
				WindowRig.Call(form,"butTestConnection_Click");
			}),"Type it again to test it");
		}

		///<summary>Headquarters gets another key: a clinic with the same username follows, one with another doesn't, and one without settings of its own gets no key, since it uses Headquarters'.</summary>
		[TestMethod]
		public void PaySimple_AClinicOfTheSameAccount_FollowsHeadquarters_AlsoWhenNeitherKeyIsTold() {
			UntoldSettings.RestorePrefs(Enum.GetNames<PrefName>().Select(x => new Pref { PrefName=x,ValueString="0" }).ToList());//clinics on
			Clinics.FillCacheFromTable(B.Crud.ClinicCrud.ListToTable(new[] { 5,6,7 }.Select(x => new Clinic { ClinicNum=x,Abbr="C"+x,Description="Clinic "+x }).ToList()));
			SetLink(ProgramName.PaySimple,false,MakePaySimple("shared",0).Append((PaySimpleDescs.PaySimpleAchStatusCheck,"1",0L)).Concat(MakePaySimple("shared",5)).Concat(MakePaySimple("another",6)).ToArray());
			Assert.AreEqual("",Save<FormPaySimpleSetup>(form => WindowRig.Get<TextBox>(form,"textKey").Text="delta"));
			JsonObject jsonObject=JsonNode.Parse(_listSaves.Single())!.AsObject();
			Assert.AreEqual("["+Secret(PaySimpleDescs.PaySimpleApiKey,"delta")+","+Secret(PaySimpleDescs.PaySimpleApiKey,"delta",5)+"]",jsonObject["Secrets"]!.ToJsonString());
			CollectionAssert.AreEqual(new[] { 7L },jsonObject["Properties"]!.AsArray().Select(x => (long)x!["ClinicNum"]!).Distinct().ToArray());
		}
	}
}
