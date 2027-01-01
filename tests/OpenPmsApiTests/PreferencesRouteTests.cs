// MA-ROUTE-PREFS (docs/specs/api-preferences.md, sections 5 and 6.1; docs/port-notes/MA-ROUTE-PREFS.md): preferences through savePreferences: which go there, one request for a
// save, another computer's change, a lost answer, what is set with nobody signed in, and the area switched off. Against the fake OpenPMS API, in memory, made-up values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PreferencesArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PreferencesRouteTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private Userod? _userodWas;
		private readonly List<string> _listLog=new List<string>();
		private readonly List<string> _listShown=new List<string>();
		private readonly List<string> _listQuestions=new List<string>();
		///<summary>What the service has stored: preferences, and settings of the program's own.</summary>
		private readonly Dictionary<string,string> _dictStored=new Dictionary<string,string>(StringComparer.Ordinal);
		private readonly Dictionary<string,string> _dictSettings=new Dictionary<string,string>(StringComparer.Ordinal);
		private readonly List<JsonObject> _listBodies=new List<JsonObject>();
		private bool _isMine;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.SetupLists=new FakeSetupListsApi();
			_server.SetupLists.Serve(ApiOperations.SavePreferences,call => Save(call.Body));
			_transport=ApiTestKit.CreateTransport(_server.Address,_listLog);
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Preferences;
			PreferenceSave.ActionReadAgainOverride=ReadAgain;
			PreferenceSave.ActionRunInBackgroundOverride=x => x();
			PrefsL.ActionShowOverride=_listShown.Add;
			PrefsL.FuncAskOverride=x => {
				_listQuestions.Add(x);
				return _isMine;
			};
			_userodWas=Security.CurUser;
			UserGroupAttaches.FillCacheFromTable(B.Crud.UserGroupAttachCrud.ListToTable(new List<UserGroupAttach> {
				new UserGroupAttach { UserGroupAttachNum=1,UserNum=77,UserGroupNum=3 },new UserGroupAttach { UserGroupAttachNum=2,UserNum=78,UserGroupNum=4 } },"UserGroupAttach"));
			GroupPermissions.FillCacheFromTable(B.Crud.GroupPermissionCrud.ListToTable(new List<GroupPermission> {
				new GroupPermission { GroupPermNum=1,UserGroupNum=3,PermType=EnumPermType.Setup },
				new GroupPermission { GroupPermNum=2,UserGroupNum=4,PermType=EnumPermType.SecurityAdmin } },"GroupPermission"));
			Security.CurUser=new Userod { UserNum=77,UserName="Synthetic" };
			foreach(string prefName in Enum.GetNames(typeof(PrefName)).Where(x => x!=nameof(PrefName.TerminalClosePassword))) {
				_dictStored[prefName]="0";
			}
			_dictStored[nameof(PrefName.TerminalClosePassword)]="alpha";
			ReadAgain();
			PreferenceSave.IsSignalSentByApi();//what an earlier test left
			_server.ClearRequests();
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			PreferenceSave.ActionReadAgainOverride=null;
			PreferenceSave.ActionRunInBackgroundOverride=null;
			PrefsL.ActionShowOverride=null;
			PrefsL.FuncAskOverride=null;
			Security.IsUserLoggedIn=false;
			Security.CurUser=_userodWas;
			_transport.Dispose();
			_server.Dispose();
			Assert.IsFalse(_listLog.Any(x => x.Contains("alpha") || x.Contains("beta")),"A credential in the log.");
		}

		#region The service
		private void ReadAgain() {
			Prefs.FillCacheFromTable(B.Crud.PrefCrud.ListToTable(_dictStored.Select(x => new Pref { PrefName=x.Key,ValueString=x.Value }).ToList()));
			ForkSettings.FillCacheFromTable(B.Crud.ForkSettingCrud.ListToTable(_dictSettings.Select((x,i) => new ForkSetting { ForkSettingNum=i+1,SettingKey=x.Key,SettingValue=x.Value }).ToList(),
				"ForkSetting"));
		}

		///<summary>savePreferences as the specification says: all or nothing, ValueOld compared, and what follows from a status.</summary>
		private JsonObject Save(JsonObject body) {
			_listBodies.Add((JsonObject)body.DeepClone());
			JsonArray jsonArrayErrors=new JsonArray();
			void Check(string list,string name,string field,Dictionary<string,string> dictStored) {
				JsonArray jsonArray=body[list] as JsonArray??new JsonArray();
				for(int i=0;i<jsonArray.Count;i++) {
					JsonObject item=(JsonObject)jsonArray[i]!;
					string? stored=dictStored.TryGetValue((string)item[name]!,out string? value) ? value : null;
					if(PreferenceKeys.Find((string)item[name]!)?.Type!="secret" && stored!=(string?)item["ValueOld"] && stored!=(string)item[field]!) {
						jsonArrayErrors.Add(new JsonObject { ["field"]=list+"["+i+"].ValueOld",["code"]="changed_elsewhere",["message"]="It has another value by now." });
					}
				}
			}
			Check("Items","PrefName","ValueString",_dictStored);
			Check("ProgramSettings","SettingKey","SettingValue",_dictSettings);
			if(jsonArrayErrors.Count>0) {
				throw new FakeSetupListsApi.Refusal(409,"changed_elsewhere","Another computer changed these settings.",x => x["errors"]=jsonArrayErrors);
			}
			JsonArray jsonArrayChanged=new JsonArray();
			void Store(string prefName,string value,bool isSecret=false) {
				if(_dictStored.TryGetValue(prefName,out string? stored) && stored==value) {
					return;
				}
				_dictStored[prefName]=value;
				jsonArrayChanged.Add(new JsonObject { ["PrefName"]=prefName,["ValueString"]=isSecret ? null : value });
			}
			foreach(JsonNode? item in body["Items"] as JsonArray??new JsonArray()) {
				string prefName=(string)item!["PrefName"]!;
				Store(prefName,(string)item["ValueString"]!,PreferenceKeys.Find(prefName)?.Type=="secret");
				if(prefName==nameof(PrefName.AppointmentTimeArrivedTrigger)) {
					_dictStored[nameof(PrefName.ApptConfirmExcludeERemind)]+=","+(string)item["ValueString"]!;//not in Changed: read again
				}
			}
			JsonArray jsonArraySettings=new JsonArray();
			foreach(JsonNode? item in body["ProgramSettings"] as JsonArray??new JsonArray()) {
				_dictSettings[(string)item!["SettingKey"]!]=(string)item["SettingValue"]!;
				jsonArraySettings.Add((string)item["SettingKey"]!);
			}
			return new JsonObject { ["Changed"]=jsonArrayChanged,["ProgramSettingsChanged"]=jsonArraySettings };
		}

		private static string Items(params string[] arrayItems) {
			return "{\"Items\":["+string.Join(",",arrayItems)+"]}";
		}

		private static string Item(PrefName prefName,string value,string? valueOld) {
			return "{\"PrefName\":\""+prefName+"\",\"ValueString\":\""+value+"\",\"ValueOld\":"+(valueOld==null ? "null" : "\""+valueOld+"\"")+"}";
		}
		#endregion The service

		#region Which way
		///<summary>docs/specs/api-preferences.tsv is what the API's own list is made from: each preference goes where the service expects it.</summary>
		[TestMethod]
		public void EveryPreferenceOfTheList_GoesTheRightWay() {
			string[] arrayLines=File.ReadAllLines(Path.Combine(FindRepoRoot(),"docs","specs","api-preferences.tsv"));
			string[] arrayColumns=arrayLines[0].Split('\t');
			Dictionary<string,PreferenceWay> dictWays=new Dictionary<string,PreferenceWay>();
			string[] arrayOperations=new[] { "useSimplePrinterSetup","replaceAppointmentTypes","saveInsBlueBookRules","saveProgramLink","saveAccountingSetup","setAccountingLockDate",
				"createPayPeriods" };
			foreach(string[] arrayCells in arrayLines.Skip(1).Select(x => x.Split('\t'))) {
				string Cell(string column) {
					return arrayCells[Array.IndexOf(arrayColumns,column)];
				}
				string prefName=Cell("PrefName");
				string operationId=arrayOperations.FirstOrDefault(x => Regex.IsMatch(Cell("WrittenBy"),"^"+x+@"\b"))??"";
				if(Cell("Kind")=="program" || prefName==nameof(PrefName.AccountingSoftware)) {
					operationId="";//the first (the time of the last Transworld run) follows from what the operation saves. savePreferences has it as well: Setup > Preferences saves it, and QuickBooks Online's window until saveProgramLink takes it
				}
				string way;
				if(operationId!="" || Cell("Allowed")=="set by a run") {
					way="OtherOperation";
				}
				else if(Regex.IsMatch(prefName,"^(ReadOnlyServer|ReportingServer|Replication|Archive|ConnGroupCEMT|UpdateInProgress|CentralManager(PassHash|IsAutoLogon|UseDynamicMode|SecurityLock))")) {
					way="StaysWithTheProgram";
				}
				else {
					way=Cell("Kind")=="program" ? "ProgramAlone" : "SavePreferences";
				}
				Assert.AreEqual(way,PreferenceKeys.GetWay(prefName).ToString(),prefName);
				if(operationId!="") {
					Assert.AreEqual(operationId,PreferenceKeys.GetOperation(prefName),prefName);
				}
				dictWays.Add(prefName,PreferenceKeys.GetWay(prefName));
				Assert.IsTrue(way!="SavePreferences" || Cell("Words")!="" || prefName=="MedLabReconcileDone" || prefName=="SupplementalBackupEnabled",prefName+" has no words for a question.");
			}
			//The figures of the specification's docs/reference/preference-keys.md.
			Assert.AreEqual(783,dictWays.Count);
			Assert.AreEqual(703,dictWays.Count(x => x.Value==PreferenceWay.SavePreferences));
			Assert.AreEqual(27,dictWays.Count(x => x.Value==PreferenceWay.OtherOperation));
			Assert.AreEqual(28,dictWays.Count(x => x.Value==PreferenceWay.StaysWithTheProgram));
			Assert.AreEqual(25,dictWays.Count(x => x.Value==PreferenceWay.ProgramAlone));
			Assert.AreEqual(PreferenceWay.Unknown,PreferenceKeys.GetWay("APlugInsRow"));
		}

		///<summary>A writer added later is known to the list, and a window that saves a preference of the API shows its refusal (PrefsL) instead of stopping with an error.</summary>
		[TestMethod]
		public void EveryWriterInTheSource_IsInTheList_AndItsWindowShowsARefusal() {
			Regex regexWrite=new Regex(@"(?:Prefs\.Update\w*|PrefC\.UpsertRaw\w*|SecuritySettings\.Update\w*|_?[eE]ditedPrefs\.Update\w*|SaveSyncedPref|KeepUntilSignIn)\(\s*PrefName\.(\w+)");
			List<string> listProblems=new List<string>();
			string root=FindRepoRoot();
			foreach(string folder in new[] { "OpenPmsDental","WpfControlsOD","OpenPmsDentalBusiness","ImagingCapture" }) {
				foreach(string path in Directory.EnumerateFiles(Path.Combine(root,folder),"*.cs",SearchOption.AllDirectories).Where(x => !x.Contains(Path.DirectorySeparatorChar+"obj"+Path.DirectorySeparatorChar))) {
					string source=string.Join("\n",File.ReadLines(path).Where(x => !x.TrimStart().StartsWith("//")));
					List<string> listNames=regexWrite.Matches(source).Select(x => x.Groups[1].Value).Distinct().ToList();
					if(source.Contains("RiskyStepL.UpdateClinics(")) {
						listNames.Add(nameof(PrefName.EasyNoClinics));//its windows show the refusal
					}
					foreach(string prefName in listNames.Where(x => PreferenceKeys.GetWay(x)==PreferenceWay.Unknown)) {
						listProblems.Add(Path.GetFileName(path)+": "+prefName+" is not in docs/specs/api-preferences.tsv");
					}
					bool isWindow=folder=="OpenPmsDental" || folder=="WpfControlsOD";
					bool isPage=path.Contains(Path.Combine("User Controls","Preferences"));//FormPreferences shows it
					if(isWindow && !isPage && listNames.Any(x => PreferenceKeys.GetWay(x)==PreferenceWay.SavePreferences) && !source.Contains("PrefsL.TrySave")
						&& !_arrayWithoutRefusal.Contains(Path.GetFileName(path)))
					{
						listProblems.Add(Path.GetFileName(path)+" saves "+string.Join(", ",listNames.Where(x => PreferenceKeys.GetWay(x)==PreferenceWay.SavePreferences))+" without PrefsL.TrySave");
					}
				}
			}
			CollectionAssert.AreEqual(new string[0],listProblems,string.Join("\r\n",listProblems));
		}

		///<summary>Files that write such a preference without a window's save, each for the reason said.</summary>
		private static readonly string[] _arrayWithoutRefusal=new[] {
			"FormLogOn.cs",//KeepUntilSignIn: sent in the background
			"FormOpenDental.cs",//the same
			"ToothChartRelay.cs",//its caller, FormGraphics, shows it
			"RiskyStepL.cs",//its callers, Show Features and the Setup Wizard, show it
			"DefL.cs",//only while the setup lists are not the API's (hideDefinition moves it)
			"FormDefEditImages.cs",//the same (updateDefinition clears it)
		};

		///<summary>The value as a box's tick gives it, with the "!" of a box that is stored the other way round.</summary>
		private const string TICK=@"(!?)\s*(?:\(bool\))?(?:POut\.Bool\()?(!?)\s*(?:\(bool\))?\w+\.Checked\b";
		private static readonly Regex _regexTickSaved=new Regex(@"(?:Update\w*|UpsertRaw\w*|SaveSecurity)\(\s*PrefName\.(\w+)(?:\.ToString\(\))?\s*,\s*"+TICK);
		///<summary>A setting that two pages of Preferences show.</summary>
		private static readonly Regex _regexTickSynced=new Regex(@"PrefName_==PrefName\.(\w+)\s*\);\s*\w+\.PrefVal=\s*"+TICK);

		///<summary>The functions that store a setting for its window, each with the window's call, which passes the tick as it is.</summary>
		private static readonly (string prefName,Action<bool> actionSave,string call)[] _arrayTickFunctions=new (string,Action<bool>,string)[] {
			(ModuleSwitchBlur.PREF_NAME,x => ModuleSwitchBlur.Save(x),"ModuleSwitchBlur.Save(checkModuleSwitchBlur.Checked)"),
			(nameof(PrefName.EasyNoClinics),x => RiskyStepL.UpdateClinics(x),"RiskyStepL.UpdateClinics(checkEnableClinics.Checked)"),
			(ApptTimeBars.PREF_PROV_TIME_ON_OP_BACKGROUND,x => ApptTimeBars.UpdateBoolPref(ApptTimeBars.PREF_PROV_TIME_ON_OP_BACKGROUND,x),
				"ApptTimeBars.UpdateBoolPref(ApptTimeBars.PREF_PROV_TIME_ON_OP_BACKGROUND,checkProvTimeOnOpBackground.Checked)"),
			(ApptTimeBars.PREF_SECONDARY_COLOR_NO_PROV_TIME,x => ApptTimeBars.UpdateBoolPref(ApptTimeBars.PREF_SECONDARY_COLOR_NO_PROV_TIME,x),
				"ApptTimeBars.UpdateBoolPref(ApptTimeBars.PREF_SECONDARY_COLOR_NO_PROV_TIME,checkTimeBarSecondaryColor.Checked)"),
			(ClaimAttaches.PREF_NAME_MEDICAL_EOB_PROMPT,x => ClaimAttaches.SetMedicalEobPromptEnabled(x),"SetMedicalEobPromptEnabled(checkClaimMedReceivedPromptForMedicalEob.Checked)"),
			(ClaimFeeForSecondary.PREF_NAME,x => ClaimFeeForSecondary.SetEnabled(x),"ClaimFeeForSecondary.SetEnabled(checkClaimUpdateFeeForSecondary.Checked)"),
			(EraAutoSplit.PREF_NAME,x => EraAutoSplit.SetEnabled(x),"bool isAutoSplit=checkEraAutoSplitCarcDenials.Checked && "),
			(PerioMeasures.PrefNameUseRecessionTerm,x => PerioMeasures.SetUseRecessionTerm(x),"PerioMeasures.SetUseRecessionTerm(checkUseRecessionTerm.Checked)"),
			(EFormImport.PREF_ALLERGIES_AS_OTHER,x => EFormImport.SetAllergiesAsOther(x),"bool isAllergiesAsOther=checkImportAllergiesAsOther.Checked==true;"),
			(EFormImport.PREF_PROBLEMS_AS_OTHER,x => EFormImport.SetProblemsAsOther(x),"bool isProblemsAsOther=checkImportProblemsAsOther.Checked==true;"),
			(DomainLogin.PREF_FOR_SIG_BOXES,x => DomainLogin.SetForSigBoxesSetting(x),"DomainLogin.SetForSigBoxesSetting(checkDomainLoginForSigBoxes.Checked)"),
			(PayPlanGlobalLock.PREF_NAME,x => PayPlanGlobalLock.Save(x),"PayPlanGlobalLock.Save(checkPayPlansExcluded.Checked)"),
			(nameof(PrefName.DirectX11ToothChartUseIfAvail),x => ToothChartRelay.SetChart3DOnAllComputers(x),"bool isChart3DOnAllComputers=radioChart3DAllUse.Checked;"),
			(nameof(PrefName.BillingEmailIncludeAutograph),x => Prefs.UpdateString(PrefName.BillingEmailIncludeAutograph,
				BillingDefaultsByClinic.GetValues(new BillingDefaultsSettings { IncludeAutograph=x }).Single(y => y.Key==PrefName.BillingEmailIncludeAutograph).Value),
				"settings.IncludeAutograph=checkBillingEmailIncludeAutograph.Checked;"),
		};

		///<summary>Settings that no box of a window ticks: a button, a list, or Central Manager's own. The wiki's two were saved only in Wiki Setup, which is gone; what is stored stays.</summary>
		private static readonly string[] _arrayWithoutTick=new[] { "EhrEmergencyNow","StatementAccountsUseChartNumber","ApptPrintIsLandscape","PayPeriodPayDateBeforeWeekend",
			"AllocatorProvider1_ToolHasRun","AllocatorProvider1_Use","ReplicationWriteReadDelayEnabled","CentralManagerSecurityLock","CentralManagerIsAutoLogon",
			"CentralManagerUseDynamicMode","WikiDetectLinks","WikiCreatePageFromLink" };

		///<summary>Reversed of docs/specs/api-preferences.tsv, by which the API's log line turns on and off round: held against what the code stores for a ticked box. A yes-or-no
		///setting this test does not find in the code has to be added to one of the two lists above.</summary>
		[TestMethod]
		public void EachBox_IsStoredAsTheListSays() {
			string[] arrayLines=File.ReadAllLines(Path.Combine(FindRepoRoot(),"docs","specs","api-preferences.tsv"));
			string[] arrayColumns=arrayLines[0].Split('\t');
			StringBuilder stringBuilderSource=new StringBuilder();
			foreach(string folder in new[] { "OpenPmsDental","WpfControlsOD" }) {
				foreach(string path in Directory.EnumerateFiles(Path.Combine(FindRepoRoot(),folder),"*.cs",SearchOption.AllDirectories)
					.Where(x => !x.Contains(Path.DirectorySeparatorChar+"obj"+Path.DirectorySeparatorChar)))
				{
					stringBuilderSource.Append(string.Join("\n",File.ReadLines(path).Where(x => !x.TrimStart().StartsWith("//")))).Append('\n');
				}
			}
			string source=stringBuilderSource.ToString();
			ILookup<string,bool> lookupReversed=_regexTickSaved.Matches(source).Concat(_regexTickSynced.Matches(source))
				.ToLookup(x => x.Groups[1].Value,x => (x.Groups[2].Value=="!")!=(x.Groups[3].Value=="!"));
			List<string> listProblems=new List<string>();
			int countReversed=0;
			foreach(string[] arrayCells in arrayLines.Skip(1).Select(x => x.Split('\t'))) {
				string Cell(string column) {
					return arrayCells[Array.IndexOf(arrayColumns,column)];
				}
				string prefName=Cell("PrefName");
				bool isReversed=Cell("Reversed")=="1";
				if(isReversed) {
					countReversed++;
					StringAssert.Contains(Cell("Notes"),"the other way round",prefName);
				}
				if(Cell("Type")!="bool" || Cell("Kind")=="program" || Cell("Words")=="") {
					Assert.IsFalse(isReversed,prefName);
					continue;
				}
				List<bool> listReversed=lookupReversed[prefName].ToList();
				foreach((string _,Action<bool> actionSave,string call) in _arrayTickFunctions.Where(x => x.prefName==prefName)) {
					StringAssert.Contains(source,call,prefName);
					_dictStored[prefName]=isReversed ? "1" : "0";//as the list says a box without a tick is stored
					ReadAgain();
					actionSave(false);
					actionSave(true);
					listReversed.Add(_dictStored[prefName]=="0");
				}
				if(listReversed.Count==0 && !_arrayWithoutTick.Contains(prefName)) {
					listProblems.Add(prefName+" is not found in the code");
				}
				if(listReversed.Any(x => x!=isReversed)) {
					listProblems.Add(prefName+": a ticked box is stored as "+(isReversed ? "1" : "0"));
				}
			}
			CollectionAssert.AreEqual(new string[0],listProblems,string.Join("\r\n",listProblems));
			Assert.AreEqual(12,countReversed);
		}

		///<summary>A value that the API does not take is named as its page names it, not by its name in the database.</summary>
		[TestMethod]
		public void ARefusedValue_IsNamedInTheWindowsWords() {
			_server.SetupLists!.Serve(ApiOperations.SavePreferences,call => throw new FakeSetupListsApi.Refusal(422,"validation_failed","Some fields are not right.",
				x => x["errors"]=new JsonArray(new JsonObject { ["field"]="Items[0].ValueString",["code"]="invalid",["message"]="ApptAutoRefreshRange: a whole number from -1 to 600" })));
			Assert.IsFalse(PrefsL.TrySave(() => Prefs.UpdateString(PrefName.ApptAutoRefreshRange,"")));
			StringAssert.Contains(_listShown.Single(),"Number of days out to automatically refresh Appointments Module: a whole number from -1 to 600");
			Assert.IsFalse(_listShown[0].Contains("ApptAutoRefreshRange",StringComparison.Ordinal));
		}

		[TestMethod]
		public void SwitchedOff_NothingIsAskedOfTheApi() {
			Assert.IsFalse(ApiRouting.AreasInThisBuild.Contains(ApiArea.Preferences));
			ApiRouting.FuncIsRoutedOverride=null;
			Assert.IsFalse(PreferenceSave.IsOn());
			InsuranceKit.AssertTouchesTheDatabase(() => Prefs.UpdateBool(PrefName.ShowFeatureEhr,true));
			InsuranceKit.AssertTouchesTheDatabase(() => PrefC.UpsertRaw(nameof(PrefName.ShowFeatureEhr),"1"));
			int count=0;
			Assert.IsTrue(PrefsL.TrySave(new PrefsShown(),() => count++));
			Assert.AreEqual(1,count);
			Assert.IsFalse(PreferenceSave.KeepUntilSignIn(PrefName.DomainObjectGuid,"g"));
			Assert.AreEqual(0,_server.GetRequests().Count);
		}

		[TestMethod]
		public void AnotherProgram_AndWhatStaysWithTheProgram_WriteTheDatabase() {
			InsuranceKit.AssertTouchesTheDatabase(() => Prefs.UpdateString(PrefName.ReportingServerDbName,"synthetic"));
			InsuranceKit.AssertTouchesTheDatabase(() => Prefs.UpdateString(PrefName.AgingBeginDateTime,"2026-01-01 00:00:00"));
			InsuranceKit.AssertTouchesTheDatabase(() => Prefs.UpdateBool(PrefName.AppointmentTypeShowPrompt,true));
			PreferenceSave.IsOtherProgram=true;//Central Manager
			try {
				InsuranceKit.AssertTouchesTheDatabase(() => Prefs.UpdateInt(PrefName.SecurityLockDays,5));
			}
			finally {
				PreferenceSave.IsOtherProgram=false;
			}
			Assert.AreEqual(0,_server.GetRequests().Count);
		}
		#endregion Which way

		#region One save
		[TestMethod]
		public void EachWriter_SendsItsPreference_AndThisComputerHasIt() {
			void AssertSends(Func<bool> funcSave,string body) {
				_listBodies.Clear();
				Assert.IsTrue(funcSave(),body);
				Assert.AreEqual(body,_listBodies.Single().ToJsonString());
				Assert.IsFalse(funcSave(),"The same again changes nothing: "+body);
				Assert.AreEqual(1,_listBodies.Count);
			}
			AssertSends(() => Prefs.UpdateBool(PrefName.ShowFeatureEhr,true),Items(Item(PrefName.ShowFeatureEhr,"1","0")));
			Assert.IsTrue(PrefC.GetBool(PrefName.ShowFeatureEhr));
			AssertSends(() => Prefs.UpdateInt(PrefName.UnschedDaysPast,-1),Items(Item(PrefName.UnschedDaysPast,"-1","0")));
			AssertSends(() => Prefs.UpdateLong(PrefName.DefaultClaimForm,5),Items(Item(PrefName.DefaultClaimForm,"5","0")));
			AssertSends(() => Prefs.UpdateYN(PrefName.PrePayAllowedForTpProcs,YN.No),Items(Item(PrefName.PrePayAllowedForTpProcs,"2","0")));
			AssertSends(() => Prefs.UpdateString(PrefName.PracticeTitle,"Synthetic Dental"),Items(Item(PrefName.PracticeTitle,"Synthetic Dental","0")));
			AssertSends(() => Prefs.UpdateRaw(nameof(PrefName.PracticeCity),"Exampleton"),Items(Item(PrefName.PracticeCity,"Exampleton","0")));
			AssertSends(() => Prefs.UpdateDouble(PrefName.SalesTaxPercentage,7.125,doRounding:false),Items(Item(PrefName.SalesTaxPercentage,"7.125","0")));
			AssertSends(() => Prefs.UpdateDateT(PrefName.DynamicPayPlanRunTime,new DateTime(2026,12,24,9,30,0)),Items(Item(PrefName.DynamicPayPlanRunTime,"2026-12-24 09:30:00","0")));
			AssertSends(() => Prefs.UpdateDateT(PrefName.BackupReminderLastDateRun,new DateTime(2026,12,24)),Items(Item(PrefName.BackupReminderLastDateRun,"2026-12-24","0")));
			AssertSends(() => EraAutoSplit.SetEnabled(true),"{\"Items\":[{\"PrefName\":\""+EraAutoSplit.PREF_NAME+"\",\"ValueString\":\"1\",\"ValueOld\":null}]}");
			AssertSends(() => PayPlanGlobalLock.Save(true),"{\"Items\":[{\"PrefName\":\""+PayPlanGlobalLock.PREF_NAME+"\",\"ValueString\":\"0\",\"ValueOld\":null}]}".Replace("null",
				_dictStored.ContainsKey(PayPlanGlobalLock.PREF_NAME) ? "\"0\"" : "null"));
			CollectionAssert.AllItemsAreUnique(_server.GetRequests().Select(x => x.GetHeader("Idempotency-Key")).ToList());
		}

		[TestMethod]
		public void ANumberHasAPoint_InEveryCulture() {
			CultureInfo cultureInfoWas=CultureInfo.CurrentCulture;
			try {
				CultureInfo.CurrentCulture=new CultureInfo("de-DE");
				Prefs.UpdateDouble(PrefName.SalesTaxPercentage,7.125,doRounding:false);
				Prefs.UpdateString(PrefName.LateChargeMin,"5,50");
				Assert.AreEqual("7.125",_dictStored[nameof(PrefName.SalesTaxPercentage)]);
				Assert.AreEqual("5.5",_dictStored[nameof(PrefName.LateChargeMin)]);
			}
			finally {
				CultureInfo.CurrentCulture=cultureInfoWas;
			}
		}

		///<summary>api-preferences.md, section 6: an amount was stored as it was typed, and the API's statements read "1,000" as 0.</summary>
		[TestMethod]
		public void AnAmount_IsStoredAsAPlainNumber() {
			CultureInfo cultureInfoWas=CultureInfo.CurrentCulture;
			try {
				CultureInfo.CurrentCulture=new CultureInfo("en-US");
				foreach((string text,string stored) in new[] { ("1,000","1000"),("1,234.5","1234.5"),(" 25 ","25"),("5.00","5.00"),(".5","0.5"),("-1,000","-1000"),("",""),("+3","3"),("abc","abc") }) {
					Assert.AreEqual(stored,PrefC.ToStoredDouble(text),text);
				}
				CultureInfo.CurrentCulture=new CultureInfo("de-DE");
				foreach((string text,string stored,double number) in new[] { ("1.000","1000",1000),("1.234,5","1234.5",1234.5),("5,00","5",5),("1,125","1.1250",1.125),("25.50","25.50",25.5) }) {
					Assert.AreEqual(stored,PrefC.ToStoredDouble(text),text);
					ApiRouting.FuncIsRoutedOverride=x => false;
					Assert.AreEqual(number,PrefC.ParseStoredDouble(stored),text);
				}
				Assert.AreEqual("1234,5",PrefC.GetDoubleText("1234.5"),"A clinic's own, in its box.");
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Preferences;
				CultureInfo.CurrentCulture=new CultureInfo("en-US");
				foreach(PrefName prefName in new[] { PrefName.BillingExcludeLessThan,PrefName.BillingChargeAmount,PrefName.FinanceChargeAtLeast,PrefName.FinanceChargeOnlyIfOver,PrefName.LateChargeMin }) {
					Prefs.UpdateString(prefName,"1,000");
					Assert.AreEqual("1000",_dictStored[prefName.ToString()],prefName.ToString());
				}
				Prefs.UpdateString(PrefName.PracticeTitle,"1,000 Smiles");
				Assert.AreEqual("1,000 Smiles",_dictStored[nameof(PrefName.PracticeTitle)]);
			}
			finally {
				CultureInfo.CurrentCulture=cultureInfoWas;
			}
		}

		///<summary>Bug 22: a stored number is the number it is, whatever the culture; the area may be off.</summary>
		[TestMethod]
		public void AStoredNumber_IsReadInEveryCulture() {
			CultureInfo cultureInfoWas=CultureInfo.CurrentCulture;
			try {
				foreach(string culture in new[] { "en-US","fr-CA","de-DE" }) {
					CultureInfo.CurrentCulture=new CultureInfo(culture);
					Assert.AreEqual(25.5,PrefC.ParseStoredDouble("25.50"),culture);
					Assert.AreEqual(-3,PrefC.ParseStoredDouble("-3"),culture);
					Assert.AreEqual(0,PrefC.ParseStoredDouble(""),culture);
					Assert.AreEqual(7.125,PrefC.ParseStoredDouble("7.125"),culture);//the area is on: the API stores a point
				}
				Assert.AreEqual(5.5,PrefC.ParseStoredDouble("5,5"),"As it was typed.");
				ApiRouting.FuncIsRoutedOverride=x => false;
				Assert.AreEqual(1000,PrefC.ParseStoredDouble("1.000"),"The program itself may have stored it so in this culture.");
				CultureInfo.CurrentCulture=new CultureInfo("fr-CA");
				_dictStored[nameof(PrefName.TreatPlanDiscountPercent)]="7.50";
				_dictStored[nameof(PrefName.LateChargeMin)]="";
				ReadAgain();
				Assert.AreEqual(7.5,PrefC.GetDouble(PrefName.TreatPlanDiscountPercent));
				Assert.AreEqual("7,5",PrefC.GetDoubleText(PrefName.TreatPlanDiscountPercent));
				Assert.AreEqual("",PrefC.GetDoubleText(PrefName.LateChargeMin));
			}
			finally {
				CultureInfo.CurrentCulture=cultureInfoWas;
			}
		}

		///<summary>The sign-ins of the statement service that are typed again go with the same save. Cancel saves nothing, and says nothing more.</summary>
		[TestMethod]
		public void AnotherStatementService_ItsSignIns_GoWithTheSameSave() {
			_server.SetupLists!.Serve(ApiOperations.SavePreferences,call => call.Body["EbillSignIns"]!=null ? Save(call.Body) : throw new FakeSetupListsApi.Refusal(409,"secret_needed_again","The server was changed.",
				x => x["errors"]=new JsonArray(new JsonObject { ["field"]="EbillSignIns",["code"]="secret_needed_again",["message"]="Enter it again: the server was changed." })));
			IReadOnlyList<EbillSignIn>? listSignIns=null;
			bool save() => PrefsL.TrySave(new PrefsShown(),() => Prefs.UpdateString(PrefName.BillingElectStmtUploadURL,"https://new.example.com"),() => listSignIns);
			Assert.IsFalse(save());
			Assert.AreEqual((0,0),(_listShown.Count,_listBodies.Count));
			B.Ebill ebillKept=new B.Ebill { EbillNum=8 };
			B.Ebill ebillNew=new B.Ebill { ClinicNum=5 };
			EbillSignIns ebillSignIns=new EbillSignIns(new long[] { 8 });
			Assert.AreSame(ebillKept,ebillSignIns.GetNotTyped(new[] { ebillKept,ebillNew }).Single());
			ebillSignIns.SetTyped(ebillKept,"jane.example","beta");
			ebillSignIns.SetTyped(ebillNew,"sam.example","beta");
			Assert.AreEqual(0,ebillSignIns.GetNotTyped(new[] { ebillKept,ebillNew }).Count);
			listSignIns=ebillSignIns.GetTypedOfKept();
			Assert.IsTrue(save());
			Assert.AreEqual("[{\"EbillNum\":8,\"UserName\":\"jane.example\",\"Password\":\"beta\"}]",_listBodies.Single()["EbillSignIns"]!.ToJsonString(),"A row without a stored one has its number later.");
			Assert.AreEqual("https://new.example.com",_dictStored[nameof(PrefName.BillingElectStmtUploadURL)]);
		}

		[TestMethod]
		public void AWindowsSave_IsOneRequest_WithWhatTheUserChanged_AndTheValueShown() {
			PrefsShown prefsShown=new PrefsShown();
			_dictStored[nameof(PrefName.ShowFeatureEhr)]="1";//another computer changed it, and this one has heard of it: the box still shows it off
			ReadAgain();
			bool isChanged=false;
			bool isAfter=false;
			Assert.IsTrue(PrefsL.TrySave(prefsShown,() => {
				isChanged|=Prefs.UpdateBool(PrefName.ShowFeatureEhr,false);//not touched
				Assert.IsFalse(isChanged);
				isChanged|=Prefs.UpdateBool(PrefName.ShowFeatureEnterprise,true);
				isChanged|=Prefs.UpdateLong(PrefName.PracticeDefaultProv,3);
				isChanged|=Prefs.UpdateLong(PrefName.PracticeDefaultProv,4);//the last value of a save counts
				isChanged|=ForkSettings.Save(new List<ForkSetting> { new ForkSetting { SettingKey="ClaimEditLockFreeMinutes",SettingValue="30" } },EnumPermType.Setup,ClaimEditLocks.LOG_PREFIX).Count>0;
				PreferenceSave.AfterSaved(() => isAfter=true);
				Assert.IsFalse(isAfter);
				Assert.AreEqual(0,_listBodies.Count);
			}));
			Assert.IsTrue(isChanged && isAfter);
			Assert.AreEqual("{\"Items\":["+Item(PrefName.ShowFeatureEnterprise,"1","0")+","+Item(PrefName.PracticeDefaultProv,"4","0")
				+"],\"ProgramSettings\":[{\"SettingKey\":\"ClaimEditLockFreeMinutes\",\"SettingValue\":\"30\",\"ValueOld\":null}]}",_listBodies.Single().ToJsonString());
			Assert.AreEqual("30",ForkSettings.GetCachedOrDefault("ClaimEditLockFreeMinutes",null));
			Assert.AreEqual("1",_dictStored[nameof(PrefName.ShowFeatureEhr)]);
			//The window is still open: its next save starts from what is saved now.
			Assert.IsTrue(PrefsL.TrySave(prefsShown,() => Prefs.UpdateLong(PrefName.PracticeDefaultProv,4)));
			Assert.AreEqual(1,_listBodies.Count);
			Assert.AreEqual(0,_listQuestions.Count+_listShown.Count);
		}

		[TestMethod]
		public void WithoutAChange_NothingIsSent() {
			Assert.IsTrue(PrefsL.TrySave(new PrefsShown(),() => Prefs.UpdateBool(PrefName.ShowFeatureEhr,false)));
			Assert.AreEqual(0,_server.GetRequests().Count);
		}

		[TestMethod]
		public void APageThatRefuses_SavesNothingOfTheOthers() {
			Assert.IsFalse(PrefsL.TrySave(null,this,() => {
				Prefs.UpdateBool(PrefName.ShowFeatureEhr,true);
				PreferenceSave.AfterSaved(() => Assert.Fail("Nothing was saved."));
				return false;
			}));
			Assert.AreEqual(0,_server.GetRequests().Count);
			Assert.IsFalse(PrefC.GetBool(PrefName.ShowFeatureEhr));
			Assert.IsFalse(PreferenceSave.IsCollecting);
		}

		[TestMethod]
		public void WhatFollowsFromASave_IsKnownHere() {
			Prefs.UpdateLong(PrefName.AppointmentTimeArrivedTrigger,22);
			ApptStatusTriggers.AddToLists(PrefName.AppointmentTimeArrivedTrigger,22);//the service has added it
			Assert.AreEqual(1,_listBodies.Count);
			Assert.AreEqual("0,22",PrefC.GetString(PrefName.ApptConfirmExcludeERemind));
		}

		[TestMethod]
		public void ACredential_GoesInWithoutTheOldOne() {
			Assert.IsTrue(Prefs.UpdateString(PrefName.TerminalClosePassword,"beta"));
			Assert.AreEqual("{\"Items\":[{\"PrefName\":\"TerminalClosePassword\",\"ValueString\":\"beta\"}]}",_listBodies.Single().ToJsonString());
			Assert.AreEqual("beta",PrefC.GetString(PrefName.TerminalClosePassword));
		}
		#endregion One save

		#region Another computer, refusals, a lost answer
		private bool SaveBoth(PrefsShown prefsShown) {
			return PrefsL.TrySave(prefsShown,() => {
				Prefs.UpdateString(PrefName.PracticeTitle,"Mine");
				Prefs.UpdateString(PrefName.PracticeCity,"Exampleton");
				ForkSettings.Save(new List<ForkSetting> { new ForkSetting { SettingKey="ClaimEditLockFreeMinutes",SettingValue="30" } },EnumPermType.Setup,ClaimEditLocks.LOG_PREFIX);
			});
		}

		[TestMethod]
		public void AnotherComputerChangedIt_TheWindowAsks_YesSavesMine() {
			PrefsShown prefsShown=new PrefsShown();
			_dictStored[nameof(PrefName.PracticeTitle)]="Theirs";
			_dictSettings["ClaimEditLockFreeMinutes"]="20";
			_isMine=true;
			Assert.IsTrue(SaveBoth(prefsShown));
			StringAssert.Contains(_listQuestions.Single(),"Provider Name or Practice Title\r\n"+"Account - Claim Receive preferences: ClaimEditLockFreeMinutes");
			Assert.IsFalse(_listQuestions[0].Contains("City"));
			Assert.AreEqual(2,_listBodies.Count);
			StringAssert.Contains(_listBodies[1].ToJsonString(),Item(PrefName.PracticeTitle,"Mine","Theirs"));
			Assert.AreEqual("Mine",_dictStored[nameof(PrefName.PracticeTitle)]);
			Assert.AreEqual("30",_dictSettings["ClaimEditLockFreeMinutes"]);
		}

		[TestMethod]
		public void AnotherComputerChangedIt_NoKeepsTheirs_AndSavesTheRest() {
			PrefsShown prefsShown=new PrefsShown();
			_dictStored[nameof(PrefName.PracticeTitle)]="Theirs";
			Assert.IsTrue(SaveBoth(prefsShown));
			Assert.AreEqual("Theirs",_dictStored[nameof(PrefName.PracticeTitle)]);
			Assert.AreEqual("Theirs",PrefC.GetString(PrefName.PracticeTitle));
			Assert.AreEqual("Exampleton",_dictStored[nameof(PrefName.PracticeCity)]);
			Assert.AreEqual(1,_listQuestions.Count);
		}

		[TestMethod]
		public void ARefusal_IsShown_AndNothingIsSaved() {
			_server.SetupLists!.RefusalNext=new FakeSetupListsApi.Refusal(403,"not_granted","Not allowed.",x => x["errors"]=new JsonArray(
				new JsonObject { ["field"]="Items[0].PrefName",["code"]="not_granted",["message"]="Provider Name or Practice Title needs the permission Setup." }));
			Assert.IsFalse(SaveBoth(new PrefsShown()));
			StringAssert.Contains(_listShown.Single(),"needs the permission Setup.");
			Assert.AreEqual("0",PrefC.GetString(PrefName.PracticeTitle));
			Assert.IsFalse(PreferenceSave.IsSignalSentByApi());
		}

		[TestMethod]
		public void TheApiIsAway_TheProgramGoesOn_AndSaysWhy() {
			_server.Dispose();
			Assert.IsFalse(SaveBoth(new PrefsShown()));
			StringAssert.Contains(_listShown.Single(),"Nothing was saved. The program goes on with the settings as they are.");
			Assert.AreEqual("0",PrefC.GetString(PrefName.PracticeTitle));
			_isMine=true;
			Assert.IsTrue(PrefsL.TrySaveClosing(new PrefsShown(),() => Prefs.UpdateBool(PrefName.SpellCheckIsEnabled,true),"Spell Check"),"The window can be closed without saving.");
			StringAssert.Contains(_listQuestions.Single(),"Close it without saving them?");
		}

		#region The program logs off by itself while a settings window is open (TYPED-TEXT)
		///<summary>What this user reads after the sign-in: "" when nothing waited.</summary>
		private static string SignInAgain(long userNum) {
			List<string> listTold=new List<string>();
			PatientNoteL.ActionShowOverride=listTold.Add;
			try {
				Security.CurUser=new Userod { UserNum=userNum,UserName="Synthetic" };
				PatientNoteL.TellWaiting();
			}
			finally {
				PatientNoteL.ActionShowOverride=null;
			}
			return string.Join(" | ",listTold);
		}

		///<summary>A refusal and a question stood on the screen, one after the other, before the log-off went on, and nobody heard of it. The window closes, and its user reads it at the next sign-in; nobody else does.</summary>
		[TestMethod]
		public void TheProgramLogsOff_ASettingsWindowThatCannotSave_ClosesWithoutAWord_AndItsUserIsToldLater() {
			_server.Dispose();
			bool Close() => PrefsL.TrySaveClosing(new PrefsShown(),() => Prefs.UpdateBool(PrefName.SpellCheckIsEnabled,true),"Spell Check");
			bool isClosed=LogOffL.CloseWindows(true,() => Close() && Close());//twice, as when a message of the window stood already
			Assert.IsTrue(isClosed);
			Assert.IsFalse(LogOffL.IsClosingWindows,"The log-on window's messages have to be seen.");
			Assert.AreEqual(0,_listShown.Count+_listQuestions.Count,string.Join(" | ",_listShown.Concat(_listQuestions)));
			Assert.AreEqual("",SignInAgain(78));
			string told=SignInAgain(77);
			StringAssert.Contains(told,"Nothing was saved. The program goes on with the settings as they are.");
			Assert.AreEqual(2,told.Split("Spell Check: The last changes in this window may not be saved.").Length,"One line: "+told);
			Assert.AreEqual("",SignInAgain(77),"Once.");
		}

		[TestMethod]
		public void TheProgramLogsOff_AnotherComputersSetting_StaysWithoutAQuestion_AndTheRestIsSaved() {
			PrefsShown prefsShown=new PrefsShown();
			_dictStored[nameof(PrefName.PracticeTitle)]="Theirs";
			_isMine=true;
			Assert.IsTrue(LogOffL.CloseWindows(true,() => SaveBoth(prefsShown)));
			Assert.AreEqual(0,_listQuestions.Count);
			Assert.AreEqual("Theirs",_dictStored[nameof(PrefName.PracticeTitle)]);
			Assert.AreEqual("Exampleton",_dictStored[nameof(PrefName.PracticeCity)]);
			StringAssert.Contains(SignInAgain(77),"Another computer changed these settings, and yours were not saved:\r\nProvider Name or Practice Title");
		}

		///<summary>The other ways that windows save as they close: clinics and dashboards, operatories and appointment types, problems.</summary>
		[TestMethod]
		public void TheProgramLogsOff_TheOtherWindows_AskNothingEither() {
			void Refuse() => throw new ApiException("saveOperatories",403,"not_granted","","Not allowed.");
			SecurityAreaL.ActionShowOverride=_listShown.Add;
			SecurityAreaL.FuncAskOverride=x => {
				_listQuestions.Add(x);
				return false;
			};
			SetupListsL.ActionShowOverride=_listShown.Add;
			try {
				Assert.IsTrue(LogOffL.CloseWindows(true,() => {
					using System.Windows.Forms.Form form=new System.Windows.Forms.Form { Text="Operatories" };
					return SecurityAreaL.TrySaveClosing(Refuse,"Clinics") && !AppointmentL.TrySave(form,Refuse) && AppointmentL.IsClosedUnsaved(form)
						&& !ClinicalL.TrySave(Refuse) && ClinicalL.IsClosedUnsaved("Problems");
				}));
				Assert.AreEqual(0,_listShown.Count+_listQuestions.Count);
				string told=SignInAgain(77);
				foreach(string window in new[] { "Clinics","Operatories","Problems" }) {
					StringAssert.Contains(told,window+": The last changes in this window may not be saved.");
				}
				Assert.IsFalse(SecurityAreaL.TrySaveClosing(Refuse,"Clinics"),"By hand it asks, and No goes back.");
				Assert.AreEqual((1,1),(_listShown.Count,_listQuestions.Count));
				Assert.AreEqual("",SignInAgain(77));
			}
			finally {
				SecurityAreaL.ActionShowOverride=null;
				SecurityAreaL.FuncAskOverride=null;
				SetupListsL.ActionShowOverride=null;
			}
		}

		///<summary>The question stands already when the program logs off: closing it is no answer, and the program closes the window next. That closing can save it after all, and then nothing waits; else one line does.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void TheProgramLogsOff_WhileTheQuestionStands_TheNextClosingSavesOrTells(bool isSavedThen) {
			using System.Threading.ManualResetEventSlim manualResetEventClosing=new System.Threading.ManualResetEventSlim();
			using System.Threading.ManualResetEventSlim manualResetEventEnd=new System.Threading.ManualResetEventSlim();
			System.Threading.Thread thread=new System.Threading.Thread(() => LogOffL.CloseWindows(true,() => {
				manualResetEventClosing.Set();
				return manualResetEventEnd.Wait(TimeSpan.FromSeconds(60));
			})) { IsBackground=true };
			int countAsked=0;
			bool Ask() {
				countAsked++;
				thread.Start();
				Assert.IsTrue(manualResetEventClosing.Wait(TimeSpan.FromSeconds(60)));
				return false;
			}
			Assert.IsFalse(LogOffL.IsClosedUnsaved("Spell Check",Ask));
			Assert.IsTrue(isSavedThen || LogOffL.IsClosedUnsaved("Spell Check",Ask));
			manualResetEventEnd.Set();
			Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(60)));
			Assert.AreEqual(1,countAsked);
			Assert.AreEqual(isSavedThen ? "" : "Spell Check: The last changes in this window may not be saved. Please look at it.",SignInAgain(77).Replace("From before you were logged off:\r\n\r\n",""));
		}
		#endregion The program logs off by itself while a settings window is open (TYPED-TEXT)

		[TestMethod]
		public void TheAnswerIsLost_SaveAgainSendsTheSame_AndNothingIsDoneTwice() {
			PrefsShown prefsShown=new PrefsShown();
			_server.SetupLists!.CountAnswersToLose=1000;
			Assert.IsFalse(SaveBoth(prefsShown));
			Assert.AreEqual(1,_listShown.Count);
			_server.SetupLists.CountAnswersToLose=0;
			Assert.IsTrue(SaveBoth(prefsShown));
			Assert.AreEqual(1,_listBodies.Count,"Carried out once.");
			Assert.AreEqual(1,_server.GetRequests().Select(x => x.GetHeader("Idempotency-Key")).Distinct().Count());
			Assert.AreEqual("Mine",PrefC.GetString(PrefName.PracticeTitle));
			Assert.AreEqual(0,_listQuestions.Count);
		}
		#endregion Another computer, refusals, a lost answer

		#region Signals, lines and what is set with nobody signed in
		[TestMethod]
		public void TheApiSignals_AndTheProgramOnlyWhatItWroteItself() {
			Prefs.UpdateBool(PrefName.ShowFeatureEhr,true);
			Assert.IsTrue(SetupListSignals.IsSentByApi(InvalidType.Prefs));
			Assert.IsFalse(SetupListSignals.IsSentByApi(InvalidType.Prefs),"Once for a save.");
			Prefs.UpdateBool(PrefName.ShowFeatureEhr,false);
			InsuranceKit.AssertTouchesTheDatabase(() => Prefs.UpdateString(PrefName.ReportingServerDbName,"synthetic"));
			Assert.IsFalse(SetupListSignals.IsSentByApi(InvalidType.Prefs),"The program wrote one itself since.");
			//Two parts of one save that each tell of it.
			List<bool> listSent=new List<bool>();
			PrefsL.TrySave(new PrefsShown(),() => {
				Prefs.UpdateBool(PrefName.ShowFeatureEhr,true);
				PreferenceSave.AfterSaved(() => listSent.Add(SetupListSignals.IsSentByApi(InvalidType.Prefs)));
				PreferenceSave.AfterSaved(() => listSent.Add(SetupListSignals.IsSentByApi(InvalidType.Prefs)));
			});
			CollectionAssert.AreEqual(new[] { true,true },listSent);
			Assert.IsTrue(SetupListSignals.IsSentByApi(InvalidType.Prefs),"The window's own, as it closes.");
		}

		[TestMethod]
		public void TheApiWritesTheLine() {
			OdOptions.LogChange(EnumPermType.Setup,"Time card security enabled",nameof(PrefName.TimecardSecurityEnabled),"off","on");
			InsuranceKit.AssertTouchesTheDatabase(() => OdOptions.LogChange(EnumPermType.Setup,"A server",nameof(PrefName.ReportingServerDbName),"a","b"));
		}

		[TestMethod]
		public void WhatIsSetBeforeTheSignIn_IsSentAfterIt() {
			_dictStored[nameof(PrefName.SupplementalBackupEnabled)]="1";
			ReadAgain();
			Security.CurUser=null;
			Assert.IsTrue(PreferenceSave.KeepUntilSignIn(PrefName.SupplementalBackupEnabled,"0"));
			Assert.IsTrue(PreferenceSave.KeepUntilSignIn(PrefName.BackupReminderLastDateRun,"2026-12-24 00:00:00"));
			Assert.AreEqual(new DateTime(2026,12,24),PrefC.GetDate(PrefName.BackupReminderLastDateRun),"This computer uses it.");
			Assert.AreEqual(0,_listBodies.Count);
			Security.IsUserLoggedIn=true;//nobody yet
			Assert.AreEqual(0,_listBodies.Count);
			Security.CurUser=new Userod { UserNum=77,UserName="Synthetic" };
			Security.IsUserLoggedIn=true;
			CollectionAssert.AreEquivalent(new[] { Items(Item(PrefName.SupplementalBackupEnabled,"0","1")),Items(Item(PrefName.BackupReminderLastDateRun,"2026-12-24","0")) },
				_listBodies.Select(x => x.ToJsonString()).ToList(),"Each by itself.");
			Security.IsUserLoggedIn=true;
			Assert.AreEqual(2,_listBodies.Count);
		}

		///<summary>Whoever stores the domain's identifier decides which domain the practice trusts.</summary>
		[TestMethod]
		public void TheDomainsIdentifier_IsUsedAtOnce_AndSentOnlyBySomeoneWithSecurityAdmin() {
			DomainGuid.Forget();
			_dictStored[nameof(PrefName.DomainObjectGuid)]="";
			_dictStored[nameof(PrefName.DomainLoginPath)]="LDAP://DC=example,DC=local";
			ReadAgain();
			Security.CurUser=null;
			Assert.AreEqual("synthetic-guid",DomainGuid.GetOrTake("synthetic-guid"));
			Security.CurUser=new Userod { UserNum=77,UserName="Synthetic" };//Setup alone
			Security.IsUserLoggedIn=true;
			ReadAgain();//another computer's change
			Assert.AreEqual("synthetic-guid",DomainGuid.Get(),"Still used here.");
			Assert.AreEqual("synthetic-guid",DomainLoginSettings.FromPrefs().DomainObjectGuid);
			Assert.AreEqual(0,_listBodies.Count);
			Security.IsUserLoggedIn=false;
			Security.CurUser=new Userod { UserNum=78,UserName="Synthetic-2" };//SecurityAdmin; the API refuses it
			_server.SetupLists!.RefusalNext=new FakeSetupListsApi.Refusal(403,"not_granted","Not allowed.");
			Security.IsUserLoggedIn=true;
			Assert.AreEqual("",_dictStored[nameof(PrefName.DomainObjectGuid)]);
			Assert.AreEqual(0,_listShown.Count,"Never a message.");
			ReadAgain();
			Assert.AreEqual("synthetic-guid",DomainGuid.Get());
			Security.IsUserLoggedIn=true;
			Assert.AreEqual(Items(Item(PrefName.DomainObjectGuid,"synthetic-guid","")),_listBodies.Single().ToJsonString());
			Assert.AreEqual("synthetic-guid",PrefC.GetString(PrefName.DomainObjectGuid));
			Security.IsUserLoggedIn=true;
			Assert.AreEqual("synthetic-guid",DomainGuid.GetOrTake("another-guid"),"The stored one counts.");
			Assert.AreEqual(1,_listBodies.Count);
			DomainGuid.Forget();
		}

		[TestMethod]
		public void WhatTheStartSets_NeverStopsIt() {
			Security.IsUserLoggedIn=true;
			_server.Dispose();
			Assert.IsTrue(PreferenceSave.KeepUntilSignIn(PrefName.BackupReminderLastDateRun,"2026-12-24 00:00:00"));
			Assert.AreEqual(new DateTime(2026,12,24),PrefC.GetDate(PrefName.BackupReminderLastDateRun),"Not asked again while the program runs.");
			Assert.AreEqual(0,_listShown.Count);
		}
		#endregion Signals, lines and what is set with nobody signed in

		private static string FindRepoRoot() {
			DirectoryInfo? directoryInfo=new DirectoryInfo(AppContext.BaseDirectory);
			while(directoryInfo!=null && !Directory.Exists(Path.Combine(directoryInfo.FullName,"db","migrations"))) {
				directoryInfo=directoryInfo.Parent;
			}
			return directoryInfo?.FullName??throw new InvalidOperationException("The repository root was not found.");
		}
	}
}
