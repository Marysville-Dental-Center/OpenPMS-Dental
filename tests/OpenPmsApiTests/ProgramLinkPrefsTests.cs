// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, section 8): the preferences that five program links' setup windows save go with the link in one request (Preferences of
// saveProgramLink), and are the window's own again without the feature or with the area off. The caches are filled here; no database exists in this suite, so a preference
// written beside the link would fail.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ProgramLinkPrefsTests {
		private const long NUM_LINK=20;
		private const BindingFlags MEMBER=BindingFlags.Instance|BindingFlags.NonPublic;
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private PrefsFilled _prefsFilled=null!;
		private readonly List<Pref> _listPrefsBefore=new List<Pref>();
		private readonly List<string> _listShown=new List<string>();
		private SynchronizationContext? _synchronizationContext;
		private JsonObject _jsonObjectWhole=null!;

		[TestInitialize]
		public void TestInitialize() {
			_synchronizationContext=SynchronizationContext.Current;
			_server=ApiTestKit.StartServer();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.SetupLists;
			ProgramLinkPrefs.FuncIsServedOverride=() => true;
			SetupListsL.ActionShowOverride=_listShown.Add;
			_prefsFilled=new PrefsFilled();
			SetPref(PrefName.HL7FolderOut,"C:\\Out");
			SetPref(PrefName.HL7FolderIn,"C:\\In");
			SetPref(PrefName.AccountingSoftware,"0");
			SetPref(PrefName.CareCreditBatchProcessDateTime,"2000-01-01 07:20:00");
			SetPref(PrefName.CareCreditBatchPullbackDateTime,"0001-01-01 00:00:00");
			SetPref(PrefName.TransworldServiceTimeDue,"18:00:00");
			SetPref(PrefName.TransworldServiceSendFrequency,"1 Days");
			SetPref(PrefName.TransworldPaidInFullBillingType,"41");
			_server.SetupWholes=new FakeSetupWholesApi { FuncAnswerOther=(method,path) => (method+" "+path) switch {
				"GET /programs/20/Whole" => (200,_jsonObjectWhole),
				"POST /programs/Save" => (200,new JsonObject { ["ProgramNum"]=NUM_LINK }),
				_ => null } };
			FillLink("");
			_server.ClearRequests();
		}

		[TestCleanup]
		public void TestCleanup() {
			_listPrefsBefore.ForEach(x => Prefs.UpdateValueForKey(x));
			_prefsFilled.Dispose();
			ProgramLinkPrefs.FuncIsServedOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			SetupListsL.ActionShowOverride=null;
			_transport.Dispose();
			_server.Dispose();
			SynchronizationContext.SetSynchronizationContext(_synchronizationContext);
		}

		private void SetPref(PrefName prefName,string value) {
			_listPrefsBefore.Add(new Pref { PrefName=prefName.ToString(),ValueString=PrefC.GetString(prefName) });
			Prefs.UpdateValueForKey(new Pref { PrefName=prefName.ToString(),ValueString=value });
		}

		private void FillLink(string progName) {
			Programs.FillCacheFromTable(B.Crud.ProgramCrud.ListToTable(new List<B.Program> { new B.Program { ProgramNum=NUM_LINK,ProgName=progName,ProgDesc="Link",Path="",
				CommandLine="",Note="",PluginDllName="",ButtonImage="",FileTemplate="",FilePath="",CustErr="" } },"Program"));
			ProgramProperties.FillCacheFromTable(B.Crud.ProgramPropertyCrud.ListToTable(new List<ProgramProperty>(),"ProgramProperty"));
			ToolButItems.FillCacheFromTable(B.Crud.ToolButItemCrud.ListToTable(new List<ToolButItem>(),"ToolButItem"));
			_jsonObjectWhole=new JsonObject { ["ProgramNum"]=NUM_LINK,["ProgDesc"]="Link",["Enabled"]=false,["Path"]="",["Properties"]=new JsonArray() };
		}

		private static B.Program GetLink() {
			return Programs.GetFirstOrDefault(x => x.ProgramNum==NUM_LINK);
		}

		///<summary>The bodies sent since the last call.</summary>
		private List<string> TakeBodies() {
			List<string> listBodies=_server.GetRequests().Where(x => x.Method!="GET").Select(x => x.Body).ToList();
			_server.ClearRequests();
			return listBodies;
		}

		///<summary>Saves the link with these preferences. Returns whether they went with it, and whether the API wrote the link's lines.</summary>
		private (bool isPrefSaved,bool isLoggedByApi) Save(ProgramLinkPreferences preferences,bool isEnabled=false) {
			bool isPrefSaved=false;
			B.Program program=GetLink();
			Assert.IsTrue(SetupListsL.TrySaveProgramLink(program,() => {
				program.Enabled=isEnabled;
				Programs.Update(program);
				isPrefSaved=ProgramLinkSave.SavePreferences(preferences);
			},out bool isLoggedByApi),string.Join("|",_listShown));
			return (isPrefSaved,isLoggedByApi);
		}

		[TestMethod]
		public void ThoseThatDiffer_GoWithTheLink_InOneRequest() {
			ProgramLinkPreferences preferences=new ProgramLinkPreferences { TransworldServiceTimeDue="19:30:00",TransworldServiceSendFrequency="1 Days",TransworldPaidInFullBillingType=42 };
			Assert.AreEqual((true,true),Save(preferences,isEnabled:true));
			Assert.AreEqual("{\"Enabled\":true,\"Preferences\":{\"TransworldServiceTimeDue\":\"19:30:00\",\"TransworldPaidInFullBillingType\":42},\"ProgramNum\":20}",TakeBodies().Single());
			FillLink("");
			//The preferences alone: the link was not changed, so its window has no line to write.
			Assert.AreEqual((true,true),Save(new ProgramLinkPreferences { CareCreditBatchProcessDateTime="07:20",CareCreditBatchPullbackDateTime="00:00" }));
			Assert.AreEqual("{\"Preferences\":{\"CareCreditBatchPullbackDateTime\":\"00:00\"},\"ProgramNum\":20}",TakeBodies().Single());
			Save(new ProgramLinkPreferences { AccountingSoftware="QuickBooksOnline" });
			Assert.AreEqual("{\"Preferences\":{\"AccountingSoftware\":\"QuickBooksOnline\"},\"ProgramNum\":20}",TakeBodies().Single());
			Assert.AreEqual((true,true),Save(new ProgramLinkPreferences { HL7FolderIn="C:\\In",HL7FolderOut="C:\\Out",TransworldPaidInFullBillingType=41 }));
			Assert.AreEqual(0,TakeBodies().Count,"Nothing differs.");
			Assert.AreEqual("07:05",ProgramLinkPrefs.ToTime(new TimeSpan(7,5,30)));
		}

		///<summary>An API without the feature would refuse them, and with the area off nothing goes there.</summary>
		[TestMethod]
		public void WithoutTheFeature_OrTheArea_TheyAreTheWindowsToWrite() {
			SystemCapabilities systemCapabilities=FakeApiServer.MakeCapabilities();
			Assert.IsFalse(ProgramLinkPrefs.IsServed(systemCapabilities) || ProgramLinkPrefs.IsServed(null));
			SystemPart systemPart=new SystemPart { Name="setup",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/programs",Since="1.0",Features=new List<string> { "LinkPreferences" } });
			systemCapabilities.Parts.Add(systemPart);
			Assert.IsTrue(ProgramLinkPrefs.IsServed(systemCapabilities));
			ProgramLinkPrefs.FuncIsServedOverride=() => false;
			Assert.AreEqual((false,true),Save(new ProgramLinkPreferences { HL7FolderOut="C:\\New" },isEnabled:true));
			Assert.AreEqual("{\"Enabled\":true,\"ProgramNum\":20}",TakeBodies().Single());
			ProgramLinkPrefs.FuncIsServedOverride=() => true;
			Assert.IsFalse(ProgramLinkSave.SavePreferences(new ProgramLinkPreferences { HL7FolderOut="C:\\New" }),"No link is being saved.");
			ApiRouting.FuncIsRoutedOverride=x => false;
			Assert.IsFalse(ProgramLinkPrefs.IsSentWithTheLink());
			Assert.IsFalse(ProgramLinkSave.Run(GetLink(),() => Assert.IsFalse(ProgramLinkSave.SavePreferences(new ProgramLinkPreferences { HL7FolderOut="C:\\New" }))));
			Assert.AreEqual(0,TakeBodies().Count);
		}

		///<summary>Refused, neither the link nor its preferences are saved, and Save pressed again sends both.</summary>
		[TestMethod]
		public void Refused_NothingIsSaved_AndBothGoAgain() {
			ProgramLinkPreferences preferences=new ProgramLinkPreferences { HL7FolderOut="" };
			_server.SetupWholes!.NextRefusal=FakeSetupWholesApi.MakeProblem(500,"internal","Stopped.");
			B.Program program=GetLink();
			void Write() {
				program.Enabled=true;
				Programs.Update(program);
				ProgramLinkSave.SavePreferences(preferences);
			}
			Assert.IsFalse(SetupListsL.TrySaveProgramLink(program,Write));
			Assert.AreEqual(1,_listShown.Count);
			TakeBodies();
			Assert.IsTrue(SetupListsL.TrySaveProgramLink(program,Write));
			Assert.AreEqual("{\"Enabled\":true,\"Preferences\":{\"HL7FolderOut\":\"\"},\"ProgramNum\":20}",TakeBodies().Single());
		}

		private static T Get<T>(Form form,string name) {
			return (T)form.GetType().GetField(name,MEMBER)!.GetValue(form)!;
		}

		///<summary>The two windows' own Save. A preference written beside the link would need a database.</summary>
		[TestMethod]
		public void Mountainside_AndEClinicalWorks_SaveTheirFoldersWithTheLink() {
			FillLink(ProgramName.Mountainside.ToString());
			using(FormMountainside formMountainside=new FormMountainside { ProgramCur=GetLink() }) {
				Get<Control>(formMountainside,"textProgDesc").Text="Mountainside";
				Get<Control>(formMountainside,"textHL7FolderOut").Text="C:\\New";
				Assert.IsTrue((bool)typeof(FormMountainside).GetMethod("SaveToDb",MEMBER)!.Invoke(formMountainside,null)!,string.Join("|",_listShown));
			}
			Assert.AreEqual("{\"ProgDesc\":\"Mountainside\",\"Preferences\":{\"HL7FolderOut\":\"C:\\\\New\"},\"ProgramNum\":20}",TakeBodies().Single());
			FillLink(ProgramName.eClinicalWorks.ToString());
			using(FormEClinicalWorks formEClinicalWorks=new FormEClinicalWorks { ProgramCur=GetLink() }) {
				Get<Control>(formEClinicalWorks,"textProgDesc").Text="Link";
				Get<Control>(formEClinicalWorks,"textHL7FolderIn").Text="C:\\Typed";
				Get<Control>(formEClinicalWorks,"textHL7FolderOut").Text="C:\\Out";
				Get<RadioButton>(formEClinicalWorks,"radioModeStandalone").Checked=true;
				Assert.IsTrue((bool)typeof(FormEClinicalWorks).GetMethod("SaveToDb",MEMBER)!.Invoke(formEClinicalWorks,null)!,string.Join("|",_listShown));
			}
			Assert.AreEqual("{\"Preferences\":{\"HL7FolderIn\":\"\"},\"ProgramNum\":20}",TakeBodies().Single(),"Standalone has no folder in.");
		}

		///<summary>eClinicalWorks makes no users and no HL7 program runs on a computer any more (docs/specs/api-hl7.md, section 6): the window neither asks for the group of new users, the server and the
		///service, nor touches what is stored of them.</summary>
		[TestMethod]
		public void EClinicalWorks_InTightMode_NeedsNoGroupNoServerAndNoService() {
			FillLink(ProgramName.eClinicalWorks.ToString());
			Dictionary<string,string> dictStored=new Dictionary<string,string> { ["DefaultUserGroup"]="7",["HL7Server"]="OLD-SERVER",["HL7ServiceName"]="OldService",["eClinicalWorksMode"]="1" };
			ProgramProperties.FillCacheFromTable(B.Crud.ProgramPropertyCrud.ListToTable(dictStored.Select((x,i) => new ProgramProperty { ProgramPropertyNum=i+1,ProgramNum=NUM_LINK,PropertyDesc=x.Key,
				PropertyValue=x.Value,ComputerName="" }).ToList(),"ProgramProperty"));
			_jsonObjectWhole["Properties"]=new JsonArray(dictStored.Select(x => (JsonNode)new JsonObject { ["PropertyDesc"]=x.Key,["ClinicNum"]=0,["Value"]=x.Value,["IsSet"]=true,["IsMasked"]=false,["IsHighSecurity"]=false }).ToArray());
			using(FormEClinicalWorks formEClinicalWorks=new FormEClinicalWorks { ProgramCur=GetLink() }) {
				Get<Control>(formEClinicalWorks,"textProgDesc").Text="Link";
				Get<Control>(formEClinicalWorks,"textHL7FolderIn").Text="\\\\server\\in";
				Get<Control>(formEClinicalWorks,"textHL7FolderOut").Text="C:\\Out";
				Get<RadioButton>(formEClinicalWorks,"radioModeTight").Checked=true;
				Assert.IsTrue((bool)typeof(FormEClinicalWorks).GetMethod("SaveToDb",MEMBER)!.Invoke(formEClinicalWorks,null)!,string.Join("|",_listShown));
			}
			string body=TakeBodies().Single();
			StringAssert.Contains(body,"eClinicalWorksMode");
			foreach(string name in new[] { "DefaultUserGroup","HL7Server","HL7ServiceName" }) {
				Assert.IsFalse(body.Contains(name),body);
			}
		}

		///<summary>The other three need clinics, definitions or a connection to open: in each every write of a preference stands under the question whether it went with the link.</summary>
		[TestMethod]
		public void TheOtherWindows_WriteAPreferenceOnlyWhenItDidNotGoWithTheLink() {
			foreach((string file,string[] arrayPrefNames) in new[] { ("FormCareCreditSetup.cs",new[] { "CareCreditBatchProcessDateTime","CareCreditBatchPullbackDateTime" }),
				("FormTransworldSetup.cs",new[] { "TransworldServiceTimeDue","TransworldServiceSendFrequency","TransworldPaidInFullBillingType" }),
				("FormQuickBooksOnlineSetup.cs",new[] { "AccountingSoftware" }) })
			{
				string source=ApiAreaTests.ReadSource("OpenPmsDental","Forms",file);
				string sent=source.Substring(source.IndexOf("isPrefSaved=ProgramLinkSave.SavePreferences(",StringComparison.Ordinal));
				sent=sent.Substring(0,sent.IndexOf("});",StringComparison.Ordinal));
				int indexElse=source.IndexOf("else",source.IndexOf("if(isPrefSaved) {",StringComparison.Ordinal),StringComparison.Ordinal);
				foreach(string prefName in arrayPrefNames) {
					StringAssert.Contains(sent,prefName+"=");
					int index=source.IndexOf("(PrefName."+prefName+",",StringComparison.Ordinal);
					Assert.IsTrue(index>indexElse && indexElse>0,file+": "+prefName);
				}
			}
		}
	}
}
