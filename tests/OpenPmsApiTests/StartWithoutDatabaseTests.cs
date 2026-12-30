// RD-9 (docs/port-notes/READS-RD9.md, section 8; docs/specs/api-reads.md, 10): the program's start without a database, up to the lists of the user who signed in: no database settings are there, and the
// guard refuses every question to a database. Off in this build. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Win32;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class StartWithoutDatabaseTests {
		private const string GUID="5f0c2a7e-1111-4c3b-9d2e-000000000001";
		private const string PASSWORD="Synthetic-Horse-7";
		private const string BUILD="aaaaaaaaaaaa1111";
		private static readonly ReleaseIdentity _releaseIdentityRunning=new ReleaseIdentity { ReleaseVersion="0.6",BuildId=BUILD };
		private readonly Directory _directory=new Directory();
		private readonly List<string> _listLog=new List<string>();
		private readonly ListsStandIn _lists=ListsStandIn.MakeWithAll();
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private Userod? _userodWas;

		///<summary>A domain with one account, and one password for it.</summary>
		private sealed class Directory:IDomainDirectory {
			public DirectoryAccountState State=DirectoryAccountState.Active;

			public DirectoryReply CheckPassword(string ldapPath,string accountName,string password) {
				return new DirectoryReply(accountName==Environment.UserName && password==PASSWORD ? DirectoryAnswer.Right : DirectoryAnswer.Wrong);
			}

			public DirectoryAccountState GetAccountState(string ldapPath,string accountName) {
				return State;
			}

			public List<DirectoryAccount> GetAccounts(string ldapPath) {
				return new List<DirectoryAccount>();
			}

			public string GetDomainObjectGuid(string ldapPath) {
				return GUID;
			}

			public string GetDistinguishedName(string ldapPath) {
				return "DC=example,DC=local";
			}

			public string GetDefaultNamingContext() {
				return "DC=example,DC=local";
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			_userodWas=Security.CurUser;
			_server=ApiTestKit.StartServer();
			_server.FuncRaw=Answer;
			_transport=ApiTestKit.CreateTransport(_server.Address,_listLog);
			_lists.Set("Userods",new Userod { UserNum=12,UserName="alpha",ProvNum=3 },new Userod { UserNum=15,UserName="zeta" });
			_lists.Set("Prefs",Enum.GetNames(typeof(PrefName)).Select(x => (TableBase)new Pref { PrefName=x,ValueString="0" }).ToArray());
			_lists.SwitchOn();
			ApiLists.ForgetUser();
			ApiConnection.TransportOverride=_transport;
			DomainLogin.Directory=_directory;
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => true;
			Security.CurUser=null;
			Security.IsUserLoggedIn=false;
			SetStatus(Current());
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiLists.GetErrorOfUser(isWait:true);
			ApiConnection.EndSession();
			Security.CurUser=_userodWas;
			Security.IsUserLoggedIn=_userodWas!=null;
			ApiConnection.ProgramGateCur=null;
			ApiConnection.TransportOverride=null;
			DomainLogin.Directory=null;
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=null;
			ApiLists.ForgetUser();
			ListsStandIn.SwitchOff();
			_transport.Dispose();
			_server.Dispose();
		}

		private FakeRawAnswer? Answer(RecordedRequest recordedRequest) {
			string path=recordedRequest.PathAndQuery;
			object value;
			if(path.EndsWith("/auth/signinscreen")) {
				value=new AuthSignInScreen { IsBadgeAlone=false,Users=new List<AuthSignInScreenUser> { new AuthSignInScreenUser { UserNum=12,UserName="alpha" },new AuthSignInScreenUser { UserNum=15,UserName="zeta" } } };
			}
			else if(path.EndsWith("/auth/directory")) {
				value=new AuthDirectory { Enabled=true,IsUsable=true,Path="LDAP://DC=example,DC=local",DomainObjectGuid=GUID,Unusable="" };
			}
			else if(path.Contains("/auth/directory")) {
				List<AuthDirectoryUser> listUsers=new List<AuthDirectoryUser> { new AuthDirectoryUser { UserNum=12,UserName="alpha",DisplayName="alpha" } };
				value=path.EndsWith("/Attempts") ? (object)new AuthDirectoryAttempt { Outcome="Recorded",Items=listUsers } : new AuthDirectoryUsers { Account=Environment.UserName,Items=listUsers };
			}
			else {
				return null;
			}
			return new FakeRawAnswer { Body=Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value,value.GetType(),ApiJson.Options)) };
		}

		private static SystemProgramStatus Current() {
			IForkMigrationRunner runner=ForkMigrationHandOff.Runner;
			return new SystemProgramStatus { DataBaseVersion="99.0.0.0",ProgramVersion="99.0.0.0",SchemaLevel=runner.LatestLevel,SchemaCompat="25.3.48",
				AdoptedFrom="source=25.3.48.0;started=2026-10-19T00:00:00Z;adopted=2026-10-19T00:01:00Z",MigrationsApplied=runner.GetLevels(),ReleaseVersion="0.6",BuildId=BUILD,UpdateServerName="",
				UpdateComputerName="",ServerDateTime=new DateTimeOffset(2026,12,10,9,0,0,TimeSpan.Zero) };
		}

		private static ProgramGate MakeGate(Func<SystemProgramStatus> funcAsk) {
			return new ProgramGate(x => System.Threading.Tasks.Task.FromResult(funcAsk()),x => RunningProgramCheck.Judge(ProgramGate.GetFacts(x,y => y=="SERVER-1"),_releaseIdentityRunning,"Open PMS - Dental"),
				(x,y) => { },TimeProvider.System,x => { });
		}

		private static void SetStatus(SystemProgramStatus systemProgramStatus) {
			ApiConnection.ProgramGateCur=MakeGate(() => systemProgramStatus);
		}

		private static StartAnswer Ask() {
			return StartWithoutDatabase.Ask(ApiConnection.ProgramGateCur,_releaseIdentityRunning,x => x=="SERVER-1",CancellationToken.None);
		}

		///<summary>RD-9, eClinicalWorks: a name that is handed over chooses among the users of the Windows account, and never signs in anybody else.</summary>
		[TestMethod]
		public void ANameHandedOver_SignsInOnlyAUserOfTheWindowsAccount() {
			Dictionary<long,string> dictUserNames=new Dictionary<long,string> { [7]="Sample Ann",[8]="Sample Ben" };
			string Get(string userName) => string.Join(",",StartWithoutDatabase.GetUsersToSignIn(dictUserNames,userName).Select(x => x.Key));
			Assert.AreEqual("7,8",Get(""),"The person chooses.");
			Assert.AreEqual("8",Get("sample ben"),"As the database compares names.");
			Assert.AreEqual("",Get("Sample Cat"),"Somebody else: the log-on window.");
			dictUserNames.Clear();
			Assert.AreEqual("",Get("Sample Ann"),"An account that is linked to nobody.");
		}

		///<summary>RD-9: the image folder is known after the sign-in, when the plug-ins are loaded: a newer copy goes beside the program under its versioned name, which the next start takes.</summary>
		[TestMethod]
		public void PlugIns_NewerCopiesAreFetched_UnderTheirVersionedName_AndNothingElse() {
			string folder=Path.Combine(Path.GetTempPath(),"rd9-"+Guid.NewGuid().ToString("N"));
			string folderFrom=System.IO.Directory.CreateDirectory(Path.Combine(folder,"Plugins")).FullName;
			string folderTo=System.IO.Directory.CreateDirectory(Path.Combine(folder,"Program")).FullName;
			try {
				List<SignInPlugIn> listPlugIns=new[] { "Sample[VersionMajMin].dll","Plain.dll","NotThere[VersionMajMin].dll","..\\Outside[VersionMajMin].dll" }
					.Select((x,i) => new SignInPlugIn { ProgramNum=i+1,PluginDllName=x }).ToList();
				File.WriteAllText(Path.Combine(folderFrom,"Sample26.3.dll"),"new");
				File.WriteAllText(Path.Combine(folderFrom,"Sample26.2.dll"),"of another version");
				File.WriteAllText(Path.Combine(folderFrom,"Plain.dll"),"new");
				File.WriteAllText(Path.Combine(folder,"Outside26.3.dll"),"outside");
				File.WriteAllText(Path.Combine(folderTo,"Sample.dll"),"loaded");
				List<string> Fetch() => OpenPmsDental.PluginLoader.FetchNewer(listPlugIns,folderFrom,folderTo,new Version(26,3,1));
				CollectionAssert.AreEqual(new[] { "Sample26.3.dll" },Fetch());
				CollectionAssert.AreEquivalent(new[] { "Sample.dll","Sample26.3.dll" },System.IO.Directory.GetFiles(folderTo).Select(x => Path.GetFileName(x)).ToArray());
				Assert.AreEqual("loaded",File.ReadAllText(Path.Combine(folderTo,"Sample.dll")));
				Assert.AreEqual(0,Fetch().Count,"The same file is not copied again.");
				File.WriteAllText(Path.Combine(folderFrom,"Sample26.3.dll"),"newer");
				CollectionAssert.AreEqual(new[] { "Sample26.3.dll" },Fetch());
				File.WriteAllText(Path.Combine(folderFrom,"Sample26.3.dll"),"newest!");
				using(new FileStream(Path.Combine(folderTo,"Sample26.3.dll"),FileMode.Open,FileAccess.Read,FileShare.Read)) {
					Assert.AreEqual(0,Fetch().Count,"In use: the next sign-in tries again, and nobody is stopped.");
				}
				CollectionAssert.AreEqual(new[] { "Sample26.3.dll" },Fetch());
			}
			finally {
				System.IO.Directory.Delete(folder,recursive:true);
			}
		}

		[TestMethod]
		public void InThisBuild_TheProgramStartsWithItsDatabase() {
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=null;
			Assert.IsFalse(StartWithoutDatabase.IsOn,"Windows accounts only is a part of it: without a database no password can be checked.");
			ApiRouting.FuncIsReadRoutedOverride=null;//not SwitchOff: the cleanup does that, and it puts back what other tests filled only once
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => true;
			Assert.IsFalse(StartWithoutDatabase.IsOn);
		}

		[TestMethod]
		public void HowTheStartGoesOn() {
			Assert.AreEqual(StartOutcome.GoOn,Ask().Outcome);
			Assert.IsNull(Ask().DecisionPublish,"This build is the published one.");
			SystemProgramStatus systemProgramStatus=Current();
			systemProgramStatus.UpdateComputerName="SERVER-1";
			SetStatus(systemProgramStatus);
			Assert.AreEqual(StartOutcome.Wait,Ask().Outcome);
			StringAssert.Contains(Ask().Message,"SERVER-1");
			systemProgramStatus=Current();
			systemProgramStatus.SchemaLevel="2999123101";
			systemProgramStatus.MigrationsApplied=systemProgramStatus.MigrationsApplied.Append("2999123101").ToList();
			SetStatus(systemProgramStatus);
			Assert.AreEqual(StartOutcome.Refused,Ask().Outcome);
			systemProgramStatus=Current();
			systemProgramStatus.BuildId="bbbbbbbbbbbb2222";
			systemProgramStatus.UpdateServerName="SERVER-2";
			SetStatus(systemProgramStatus);
			Assert.AreEqual(StartOutcome.Update,Ask().Outcome);
			systemProgramStatus.UpdateServerName="SERVER-1";//this computer: it runs what it is about to publish
			Assert.AreEqual(StartOutcome.GoOn,Ask().Outcome);
			ApiConnection.ProgramGateCur=MakeGate(() => throw new ApiException("getProgramStatus",0,"","","The OpenPMS API is not available right now."));
			Assert.AreEqual(StartOutcome.NoAnswer,Ask().Outcome);
			StringAssert.Contains(Ask().Message,"not available");
			ApiConnection.ProgramGateCur=null;
			Assert.AreEqual(StartOutcome.NoAddress,Ask().Outcome);
			StringAssert.Contains(Ask().Message,"OpenPmsDentalDbSettings.exe");
		}

		///<summary>The new release was installed on a computer that does not publish, before it was published: the start says which computer publishes and ends with 174. It closed without a word.</summary>
		[TestMethod]
		public void ANewerBuildThanThePublishedOne_OnAnotherComputer_SaysWhy_AndEnds() {
			SystemProgramStatus systemProgramStatus=Current();
			systemProgramStatus.ReleaseVersion="0.5.3";
			systemProgramStatus.BuildId="bbbbbbbbbbbb2222";
			systemProgramStatus.UpdateServerName="SERVER-2";
			SetStatus(systemProgramStatus);
			StartAnswer startAnswer=Ask();
			Assert.AreEqual(StartOutcome.Refused,startAnswer.Outcome,"There is nothing to fetch.");
			Assert.AreEqual(174,startAnswer.ExitCode);
			StringAssert.Contains(startAnswer.Message,"newer than the published release");
			StringAssert.Contains(startAnswer.Message,"SERVER-2");
			systemProgramStatus.UpdateServerName="SERVER-1";//the computer that publishes: it runs, and is asked after the sign-in
			Assert.AreEqual(StartOutcome.GoOn,Ask().Outcome);
			systemProgramStatus.UpdateServerName="SERVER-2";
			systemProgramStatus.ReleaseVersion="0.7";
			Assert.AreEqual(StartOutcome.Update,Ask().Outcome,"A newer one is published: it is fetched.");
			systemProgramStatus.ReleaseVersion=null;
			systemProgramStatus.BuildId=null;
			Assert.AreEqual(StartOutcome.GoOn,Ask().Outcome,"Nothing is published yet.");
		}

		///<summary>READS-TP: the check for a new version while somebody works (UPDATE-CHECK) asks the service only, and says what the startup rules would do.</summary>
		[TestMethod]
		public void ANewVersionWhileSomebodyWorks_IsToldFromTheServicesAnswer() {
			string GetNotice(bool isDebugBuild=false) => ApiConnection.ProgramGateCur!.AskUpdateNoticeAsync(_releaseIdentityRunning,x => x=="SERVER-1",isDebugBuild,CancellationToken.None)
				.GetAwaiter().GetResult();
			using DatabaseGuard.Scope scope=DatabaseGuard.On();
			Assert.AreEqual("",GetNotice(),"This build is the published one.");
			SystemProgramStatus systemProgramStatus=Current();
			systemProgramStatus.ReleaseVersion="0.7";
			systemProgramStatus.BuildId="bbbbbbbbbbbb2222";
			systemProgramStatus.UpdateServerName="SERVER-2";
			SetStatus(systemProgramStatus);
			Assert.AreEqual(UpdateCheck.GetNoticeText("0.7"),GetNotice());
			Assert.AreSame(systemProgramStatus,ApiConnection.ProgramGateCur!.StatusLast);
			Assert.AreEqual("",GetNotice(isDebugBuild:true));
			systemProgramStatus.UpdateServerName="SERVER-1";//this computer publishes: it takes a newer version all the same, and publishes over another build of its own version
			Assert.AreEqual(UpdateCheck.GetNoticeText("0.7"),GetNotice());
			systemProgramStatus.ReleaseVersion="0.6";
			Assert.AreEqual("",GetNotice());
			systemProgramStatus.ReleaseVersion=null;
			systemProgramStatus.BuildId=null;
			Assert.AreEqual("",GetNotice(),"Nothing is published.");
			ApiConnection.ProgramGateCur=MakeGate(() => throw new ApiException("getProgramStatus",0,"","","The OpenPMS API is not available right now."));
			Assert.ThrowsExactly<ApiException>(() => GetNotice(),"The main window keeps what it showed.");
			Assert.AreEqual("",string.Join("\r\n",scope.Refusals));
		}

		///<summary>The main window goes through its start with every question to a database refused. Returns the windows that opened.</summary>
		private static (List<string> windows,List<string> messages) Start(Func<Form,bool>? funcActOn=null) {
			List<string> listWindows=new List<string>();
			string[] arrayRefusals=Array.Empty<string>();
			List<string> listMessages=WindowRig.Run(() => {
				//The main window listens to events for as long as the program runs: here only until the test is over.
				List<FieldInfo> listFieldInfos=new[] { typeof(DataValid),typeof(GlobalFormOpenDental),typeof(FormLauncher) }
					.SelectMany(x => x.GetFields(BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic)).Where(x => typeof(Delegate).IsAssignableFrom(x.FieldType)).ToList();
				listFieldInfos.Add(typeof(FormOpenDental).GetField("_formOpenDentalSingleton",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic)!);
				List<object?> listValues=listFieldInfos.Select(x => x.GetValue(null)).ToList();
				using DatabaseGuard.Scope scope=DatabaseGuard.On();
				using FormOpenDental formOpenDental=new FormOpenDental(new[] { "PatNum=0" });//an argument: no splash window
				try {
					Call(formOpenDental,"LayoutMenu");//as when the window loads
					ToolStripMenuItem menuItemFile=((OpenPmsDental.UI.MenuOD)typeof(FormOpenDental).GetField("menuMain",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(formOpenDental)!).GetMenuItems()
						.OfType<ToolStripMenuItem>().Single(x => x.Text=="&File");
					Assert.IsTrue(menuItemFile.DropDownItems.OfType<ToolStripMenuItem>().Any(x => x.Text=="User Settings"));
					Assert.AreEqual(!DomainLogin.IsWindowsAccountsOnly,menuItemFile.DropDownItems.OfType<ToolStripMenuItem>().Any(x => x.Text=="User Password"),"With Windows accounts only nobody has a password here.");
					listFieldInfos.Single(y => y.Name=="EventInvalid").SetValue(null,null);//its modules are not loaded, so there is nothing to refresh
					Assert.IsTrue((bool)Call(formOpenDental,"PrepareWithoutDatabase",new object?[] { null })!);
					Call(formOpenDental,"LogOnOpenDentalUser","","","");
					Assert.IsTrue((bool)Call(formOpenDental,"WaitForListsOfUser")!);
				}
				finally {
					for(int i=0;i<listFieldInfos.Count;i++) {
						listFieldInfos[i].SetValue(null,listValues[i]);
					}
					SystemEvents.SessionSwitch-=(SessionSwitchEventHandler)Delegate.CreateDelegate(typeof(SessionSwitchEventHandler),formOpenDental,"SystemEvents_SessionSwitch");
					SystemEvents.PowerModeChanged-=(PowerModeChangedEventHandler)Delegate.CreateDelegate(typeof(PowerModeChangedEventHandler),formOpenDental,"Visits_PowerModeChanged");
					Userods.SetIsCacheAllowed(true);
					arrayRefusals=scope.Refusals;
				}
			},form => {
				listWindows.Add(form.GetType().Name);
				return funcActOn?.Invoke(form)??false;
			});
			Assert.AreEqual("",string.Join("\r\n",arrayRefusals),"Something still asked a database.");
			return (listWindows,listMessages);
		}

		private static object? Call(object window,string method,params object?[] arrayArgs) {
			try {
				return window.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)!.Invoke(window,arrayArgs);
			}
			catch(TargetInvocationException ex) when(ex.InnerException!=null) {
				System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
				throw;
			}
		}

		private JsonElement GetSessionAsked() {
			RecordedRequest recordedRequest=_server.GetRequests().Single(x => x.Method=="POST" && x.PathAndQuery.EndsWith("/auth/sessions"));
			return JsonDocument.Parse(recordedRequest.Body).RootElement;
		}

		[TestMethod]
		public void WhoIsLinked_IsSignedInWithoutAWindow_AndNoDatabaseIsAsked() {
			(List<string> windows,List<string> messages)=Start();
			Assert.IsFalse(messages.Any(x => x.Contains("Exception")),string.Join(" | ",messages));
			Assert.IsFalse(windows.Contains(nameof(FormLogOn)),string.Join(", ",windows));
			Assert.AreEqual(12,Security.CurUser.UserNum);
			Assert.AreEqual(3,Security.CurUser.ProvNum,"The whole row came with the lists.");
			Assert.IsTrue(Security.IsUserLoggedIn);
			JsonElement session=GetSessionAsked();
			Assert.AreEqual("OperatingSystem",session.GetProperty("AuthMethod").GetString());
			Assert.IsTrue(session.GetProperty("LogSignIn").GetBoolean(),"The service writes the log-on into the Audit Trail.");
		}

		[TestMethod]
		public void AnybodyElse_PicksTheirName_AndTypesTheirWindowsPassword() {
			_directory.State=DirectoryAccountState.Off;//whoever runs the program is not signed in by themselves
			int countTries=0;
			bool isKept=false;
			(List<string> windows,List<string> messages)=Start(form => {
				if(!(form is FormLogOn)) {
					return false;
				}
				form.BeginInvoke(new Action(() => {
					WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listUser").SelectedIndex=0;
					System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=20 };
					timer.Tick+=(sender,e) => {
						if(!form.Visible) {
							timer.Dispose();
							return;
						}
						if(countTries>=2 || !WindowRig.Get<Control>(form,"butOK").Enabled || Application.OpenForms.Cast<Form>().Any(x => x.GetType().Name=="FormUiMessageBox")) {
							return;//the first is still being checked in the background, or its message is read
						}
						WindowRig.Get<Control>(form,"textPassword").Text=countTries++==0 ? "wrong" : PASSWORD;
						WindowRig.Call(form,"butOK_Click");
						isKept|=WindowRig.Get<Control>(form,"textPassword").Text!="";
					};
					timer.Start();
				}));
				return true;
			});
			Assert.AreEqual(2,countTries);
			Assert.IsFalse(isKept,"The password is not kept in the window.");
			Assert.AreEqual(1,windows.Count(x => x==nameof(FormLogOn)));
			Assert.IsFalse(messages.Any(x => x.Contains("Exception")),string.Join(" | ",messages));
			Assert.AreEqual(1,messages.Count(x => x.Contains("The name or the password is wrong")),string.Join(" | ",messages));
			Assert.AreEqual(3,Security.CurUser.ProvNum);
			Assert.AreEqual("Directory",GetSessionAsked().GetProperty("AuthMethod").GetString());
			Assert.IsFalse(_server.GetRequests().Any(x => x.GetAllText().Contains(PASSWORD)),"No password reaches the API.");
			Assert.AreEqual(2,_server.GetRequests().Count(x => x.PathAndQuery.EndsWith("/Attempts")),"Both attempts are counted.");
		}

		#region The published release
		///<summary>The service's two operations for a release, as an updater asks them.</summary>
		private sealed class ReleaseServer:HttpMessageHandler {
			public Dictionary<string,object?> Release=new Dictionary<string,object?>();
			public byte[] Archive=Array.Empty<byte>();
			public int CountAsked;

			protected override HttpResponseMessage Send(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
				string path=httpRequestMessage.RequestUri!.PathAndQuery;
				if(path.EndsWith("/programrelease")) {
					CountAsked++;
					return new HttpResponseMessage(HttpStatusCode.OK) { Content=new StringContent(JsonSerializer.Serialize(Release),Encoding.UTF8,"application/json") };
				}
				Assert.IsTrue(path.Contains("/programrelease/Files?Sha256="),path);
				RangeItemHeaderValue range=httpRequestMessage.Headers.Range!.Ranges.Single();
				HttpResponseMessage httpResponseMessage=new HttpResponseMessage(HttpStatusCode.PartialContent) {
					Content=new ByteArrayContent(Archive,(int)range.From!.Value,(int)(range.To!.Value-range.From.Value+1)) };
				httpResponseMessage.Content.Headers.ContentRange=new ContentRangeHeaderValue(range.From.Value,range.To.Value,Archive.Length);
				return httpResponseMessage;
			}

			protected override System.Threading.Tasks.Task<HttpResponseMessage> SendAsync(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
				return System.Threading.Tasks.Task.FromResult(Send(httpRequestMessage,cancellationToken));
			}
		}

		///<summary>What reads the release for the program (Help > Update, the update at the start) gets it from the service: one answer for all rows, and the files in parts.</summary>
		[TestMethod]
		public void ThePublishedRelease_ComesFromTheService() {
			string folder=Path.Combine(Path.GetTempPath(),"relapi_"+Guid.NewGuid().ToString("N"));
			string folderBuild=Path.Combine(folder,"build");
			string folderDownload=Path.Combine(folder,"ForkRelease");
			System.IO.Directory.CreateDirectory(folderBuild);
			try {
				File.WriteAllText(Path.Combine(folderBuild,"OpenPmsDental.exe"),"synthetic program");
				File.WriteAllText(Path.Combine(folderBuild,"UpdateFileCopier.exe"),"synthetic copier");
				ReleaseManifest releaseManifest=ForkReleases.BuildRelease(folderBuild,new ReleaseIdentity { ReleaseVersion="0.7",BuildId=ForkReleases.ComputeBuildId(folderBuild) },"SERVER-1",
					new DateTime(2026,12,20,0,0,0,DateTimeKind.Utc),out byte[] arrayArchive);
				using ECDsa ecdsa=ECDsa.Create(ECCurve.NamedCurves.nistP256);
				byte[] arrayManifest=Encoding.UTF8.GetBytes(releaseManifest.Serialize());
				byte[] arrayKey=ecdsa.ExportSubjectPublicKeyInfo();
				string signature=ReleaseSignatureRow.Create(arrayManifest,ReleaseSigning.SignManifest(ecdsa,arrayManifest),arrayKey).Serialize();
				using ReleaseServer releaseServer=new ReleaseServer { Archive=arrayArchive };
				releaseServer.Release["Manifest"]=Convert.ToBase64String(arrayManifest);
				releaseServer.Release["Signature"]=ReleaseSigning.EncodeRow(signature);
				releaseServer.Release["RuntimeManifest"]=null;
				releaseServer.Release["ReleaseKey"]=ReleaseSigning.EncodeRow(ReleaseKeyRow.Create(arrayKey,ReleaseKeyProvider.Software,"SERVER-1",new DateTime(2026,12,1,0,0,0,DateTimeKind.Utc)).Serialize());
				releaseServer.Release["Program"]=new { Sha256=releaseManifest.ArchiveSha256,Size=arrayArchive.Length };
				releaseServer.Release["Runtime"]=null;
				ReleaseFromApi.FuncOpenOverride=() => ApiReleaseSource.TryOpen(new HttpClient(releaseServer,false) { BaseAddress=new Uri("https://pms.example.com/api/v1/") },x => { },x => { });
				using(DatabaseGuard.Scope scope=DatabaseGuard.On()) {
					Assert.AreEqual("0.7",ForkReleases.GetPublishedManifest(out string error)?.ReleaseVersion,error);
					Assert.AreEqual(ReleaseSigning.ComputeFingerprint(arrayKey),ReleaseKeys.GetPublishedKeyRow()!.Fingerprint);
					ReleaseDownloadResult releaseDownloadResult=ForkReleases.DownloadAndVerify(folderDownload);
					Assert.IsTrue(releaseDownloadResult.IsOk,string.Join(" ",releaseDownloadResult.ListProblems));
					Assert.AreEqual(0,scope.Refusals.Length);
				}
				Assert.AreEqual("synthetic program",File.ReadAllText(Path.Combine(folderDownload,"OpenPmsDental.exe")));
				Assert.AreEqual(signature,File.ReadAllText(SignedReleasesOnly.GetPathSignature(folderDownload)),"For the elevated copier.");
				Assert.AreEqual(1,releaseServer.CountAsked,"All of one answer.");
				ReleaseFromApi.Forget();
				ReleaseFromApi.FuncOpenOverride=() => null;
				Assert.Throws<IOException>(() => ForkReleases.GetPublishedManifest(out _),"Never the database in its place.");
			}
			finally {
				ReleaseFromApi.FuncOpenOverride=null;
				ReleaseFromApi.Forget();
				System.IO.Directory.Delete(folder,true);
			}
		}

		///<summary>Help > Update and Update Setup ask before they show anything: no answer is said, and doesn't end the program.</summary>
		[TestMethod]
		public void ThePublishedRelease_ForAWindow_IsLoadedFirst_OrItSaysWhyNot() {
			List<string> listShown=new List<string>();
			using ReleaseServer releaseServer=new ReleaseServer();
			try {
				PublishedReleaseL.ActionShowOverride=x => listShown.Add(x);
				ReleaseFromApi.FuncOpenOverride=() => ApiReleaseSource.TryOpen(new HttpClient(releaseServer,false) { BaseAddress=new Uri("https://pms.example.com/api/v1/") },x => { },x => { });
				WindowRig.Run(() => {
					using Form form=new Form();
					Assert.IsTrue(PublishedReleaseL.TryLoad(form));
					Assert.IsTrue(PublishedReleaseL.TryLoad(form));
					Assert.AreEqual(1,releaseServer.CountAsked,"The answer is kept for the window.");
					ReleaseFromApi.Forget();
					ReleaseFromApi.FuncOpenOverride=() => null;
					Assert.IsFalse(PublishedReleaseL.TryLoad(form));
				});
				Assert.AreEqual("The OpenPMS API did not say which release is published.",listShown.Single());
			}
			finally {
				PublishedReleaseL.ActionShowOverride=null;
				ReleaseFromApi.FuncOpenOverride=null;
				ReleaseFromApi.Forget();
			}
		}

		[TestMethod]
		public void WithoutADatabase_ReleasesArePublishedThroughTheApiToo() {
			Assert.IsTrue(ReleasesThroughApi.IsOn);
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=null;
			Assert.IsFalse(ReleasesThroughApi.IsOn);
		}
		#endregion The published release
	}
}
