// RD-9 (docs/port-notes/READS-RD9.md, section 8; docs/specs/api-reads.md, 10): the program's start without a database, up to the lists of the user who signed in: no database settings are there, and the
// guard refuses every question to a database. So the program starts since version 1.0. Synthetic data only.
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
using OpenPmsDentalBusiness.Api.AppointmentsArea;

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
		///<summary>The server answers nothing at all.</summary>
		private volatile bool _isAway;
		///<summary>Who is linked to the one Windows account.</summary>
		private volatile string _userLinked="12 alpha";

		///<summary>A domain with one account, and one password for it.</summary>
		private sealed class Directory:IDomainDirectory {
			public DirectoryAccountState State=DirectoryAccountState.Active;
			public volatile bool IsAway;
			public string GuidOfDomain=GUID;
			public string DomainOfUser="DC=example,DC=local";
			///<summary>What the question about the account throws; null: it is answered.</summary>
			public Exception? ExceptionOfState;

			public DirectoryReply CheckPassword(string ldapPath,string accountName,string password) {
				return new DirectoryReply(accountName==Environment.UserName && password==PASSWORD ? DirectoryAnswer.Right : DirectoryAnswer.Wrong);
			}

			public DirectoryAccountState GetAccountState(string ldapPath,string accountName) {
				return ExceptionOfState==null ? State : throw ExceptionOfState;
			}

			public List<DirectoryAccount> GetAccounts(string ldapPath) {
				return new List<DirectoryAccount>();
			}

			public string GetDomainObjectGuid(string ldapPath) {
				if(IsAway) {
					throw new InvalidOperationException("The server is not operational.");
				}
				return GuidOfDomain;
			}

			public string GetDistinguishedName(string ldapPath) {
				return "DC=example,DC=local";
			}

			public string GetDefaultNamingContext() {
				return DomainOfUser;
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
			StartAgainL.FuncShowOverride=null;
			ApiLists.ForgetUser();
			ListsStandIn.SwitchOff();
			_transport.Dispose();
			_server.Dispose();
		}

		private FakeRawAnswer? Answer(RecordedRequest recordedRequest) {
			string path=recordedRequest.PathAndQuery;
			if(_isAway) {
				return new FakeRawAnswer { Status=503 };
			}
			object value;
			if(path.EndsWith("/auth/signinscreen")) {
				value=new AuthSignInScreen { IsBadgeAlone=false,Users=new List<AuthSignInScreenUser> { new AuthSignInScreenUser { UserNum=12,UserName="alpha" },new AuthSignInScreenUser { UserNum=15,UserName="zeta" } } };
			}
			else if(path.EndsWith("/auth/directory")) {
				value=new AuthDirectory { Enabled=true,IsUsable=true,Path="LDAP://DC=example,DC=local",DomainObjectGuid=GUID,Unusable="" };
			}
			else if(path.Contains("/auth/directory")) {
				string[] arrayLinked=_userLinked.Split(' ');
				List<AuthDirectoryUser> listUsers=new List<AuthDirectoryUser> { new AuthDirectoryUser { UserNum=long.Parse(arrayLinked[0]),UserName=arrayLinked[1],DisplayName=arrayLinked[1] } };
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

		///<summary>Whenever the start signs nobody in without asking, the log has one line with the step and the reason. It had none, and nobody could say why the log-on window came. No name in it.</summary>
		[TestMethod]
		public void WhyNobodyIsSignedInWithoutAsking_IsAlwaysInTheLog() {
			const string TEXT="RD-9: the start signs nobody in without asking: ";
			const string NAME="Sample account";
			foreach((string expected,Action action,string domainUserFromCmd,string userName) in new (string,Action,string,string)[] {
				("",() => { },"",""),
				("the identifier of the domain at the login path could not be read: InvalidOperationException 0x80131509.",() => _directory.IsAway=true,"",""),
				("the stored identifier of the domain is another one than the domain's.",() => _directory.GuidOfDomain="5f0c2a7e-1111-4c3b-9d2e-000000000002","",""),
				("the domain at the login path gives no identifier.",() => _directory.GuidOfDomain="","",""),
				("the login path is of another domain than the Windows user.",() => _directory.DomainOfUser="DC=other,DC=local","",""),
				("the domain of the Windows user is not known.",() => _directory.DomainOfUser="","",""),
				("the command line names another Windows account.",() => { },GUID+"\\"+NAME,""),
				("the user named on the command line is none of the Windows account's.",() => { },"",NAME),
				("the state of the Windows account is LockedOut.",() => _directory.State=DirectoryAccountState.LockedOut,"",""),
				("the state of the Windows account is NoAnswer: TargetInvocationException 0x80131604, in it COMException 0x8007203A.",
					() => _directory.ExceptionOfState=new TargetInvocationException(NAME,new System.Runtime.InteropServices.COMException(NAME,unchecked((int)0x8007203A))),"",""),
			}) {
				_directory.IsAway=false;
				_directory.GuidOfDomain=GUID;
				_directory.DomainOfUser="DC=example,DC=local";
				_directory.State=DirectoryAccountState.Active;
				_directory.ExceptionOfState=null;
				action();
				List<string> listLines=new List<string>();
				List<KeyValuePair<long,string>> listUserNames=StartWithoutDatabase.GetUsersOfWindowsAccount(domainUserFromCmd,userName,listLines.Add);
				Assert.AreEqual(expected=="" ? 1 : 0,listUserNames.Count,expected);
				Assert.AreEqual(expected=="" ? "" : TEXT+expected,string.Join("\r\n",listLines));
			}
			_isAway=true;
			List<string> listLinesAway=new List<string>();
			Assert.AreEqual(0,StartWithoutDatabase.GetUsersOfWindowsAccount("","",listLinesAway.Add).Count);
			StringAssert.StartsWith(listLinesAway.Single(),TEXT+"the users of the Windows account could not be read: ");
			StringAssert.Contains(listLinesAway.Single(),"status=503");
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

		///<summary>The log-on window's words, and what is wrong with the places of its parts: a text that is cut, one part over another, or a window smaller than it was designed.</summary>
		private static (string texts,string problems) ReadLogOnWindow(Form form) {
			OpenPmsDental.UI.CheckBox checkAccount=WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkUseDomainLogin");
			Label label1=WindowRig.Get<Label>(form,"label1");
			Label label2=WindowRig.Get<Label>(form,"label2");
			List<string> listProblems=new List<string>();
			void Check(string when) {
				foreach(Label label in new[] { label1,label2 }) {
					if(TextRenderer.MeasureText(label.Text,label.Font).Width>label.Width) {
						listProblems.Add(when+": \""+label.Text+"\" is cut");
					}
				}
				if(TextRenderer.MeasureText(checkAccount.Text,checkAccount.Font).Width+checkAccount.Height>checkAccount.Width) {
					listProblems.Add(when+": \""+checkAccount.Text+"\" is cut");
				}
				Control[] arrayControls=new[] { "label1","label2","textPassword","listUser","textUser","textFilterName","labelFilterName","labelSwipeBadge","checkUseDomainLogin","butOK" }
					.Select(x => WindowRig.Get<Control>(form,x)).Where(x => x.Visible).ToArray();
				foreach(Control control in arrayControls) {
					if(control.Left<0 || control.Right>control.Parent!.ClientSize.Width) {
						listProblems.Add(when+": "+control.Name+" is outside");
					}
					listProblems.AddRange(arrayControls.Where(x => x!=control && x.Bounds.IntersectsWith(control.Bounds)).Select(x => when+": "+control.Name+" over "+x.Name));
				}
			}
			if(form.ClientSize.Width<532*form.DeviceDpi/96) {
				listProblems.Add("The window is narrower than designed.");
			}
			Check("list");
			string texts=label1.Text+", "+label2.Text+", "+checkAccount.Text;
			checkAccount.Checked=true;
			Check("account");
			texts+="; ticked: "+label1.Text;
			checkAccount.Checked=false;
			return (texts,string.Join("\r\n",listProblems));
		}

		private JsonElement GetSessionAsked() {
			//On a busy computer the window closes before the session is asked for.
			Assert.IsTrue(System.Threading.SpinWait.SpinUntil(() => _server.GetRequests().Any(x => x.Method=="POST" && x.PathAndQuery.EndsWith("/auth/sessions")),TimeSpan.FromSeconds(20)),"No session was asked for.");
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
			string textsShown="";
			string problems="";
			(List<string> windows,List<string> messages)=Start(form => {
				if(!(form is FormLogOn)) {
					return false;
				}
				form.BeginInvoke(new Action(() => {
					(textsShown,problems)=ReadLogOnWindow(form);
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
			Assert.AreEqual(1,messages.Count(x => x.Contains("the password that you use to sign in to Windows, not your old Open PMS password")),string.Join(" | ",messages));
			Assert.AreEqual("User, Windows password, Type my Windows account; ticked: Windows account",textsShown);
			Assert.AreEqual("",problems);
			Assert.AreEqual(3,Security.CurUser.ProvNum);
			Assert.AreEqual("Directory",GetSessionAsked().GetProperty("AuthMethod").GetString());
			Assert.IsFalse(_server.GetRequests().Any(x => x.GetAllText().Contains(PASSWORD)),"No password reaches the API.");
			Assert.AreEqual(2,_server.GetRequests().Count(x => x.PathAndQuery.EndsWith("/Attempts")),"Both attempts are counted.");
		}

		#region Nobody is left without a way on
		///<summary>With the schedule read through the API, as in the release, and a folder of its own for the copy.</summary>
		private static void WithCopy(bool isForWindowsUser,Action action) {
			string folder=Path.Combine(Path.GetTempPath(),"opms-startcopy-"+Guid.NewGuid().ToString("N"));
			ScheduleCopyFiles.FolderOverride=folder;
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData || x==ApiArea.Appointments;
			try {
				ScheduleCopies.GetStore().Write(AppointmentsModuleTests.MakeCopy(12,DateTime.Today,isForWindowsUser),DateTime.Today);
				action();
			}
			finally {
				ScheduleCopyFiles.FolderOverride=null;
				if(System.IO.Directory.Exists(folder)) {
					System.IO.Directory.Delete(folder,recursive:true);
				}
			}
		}

		///<summary>The server is away in the morning: the copy stands beside Retry, for the Windows user it was made for and nobody else, and Retry goes on to the sign-in.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheStartWithoutAnAnswer_OffersTheCopyOfTheSchedule_BesideRetry() {
			foreach(bool isForWindowsUser in new[] { true,false }) {
				WithCopy(isForWindowsUser,() => {
					bool isAnswering=false;
					ApiConnection.ProgramGateCur=MakeGate(() => isAnswering ? Current() : throw new ApiUnavailableException("getProgramStatus","The OpenPMS API is not available right now."));
					_isAway=true;//the copy's window looks whether it is back
					List<string> listAsked=new List<string>();
					StartAgainL.FuncShowOverride=(text,arrayLabels) => {
						listAsked.Add(text+" ["+(arrayLabels==null ? "" : string.Join("|",arrayLabels))+"]");
						if(arrayLabels!=null && listAsked.Count==1) {
							return DialogResult.No;//the copy
						}
						isAnswering=true;
						_isAway=false;
						return arrayLabels==null ? DialogResult.Retry : DialogResult.Yes;
					};
					(List<string> windows,List<string> messages)=Start();
					Assert.IsFalse(messages.Any(x => x.Contains("Exception")),string.Join(" | ",messages));
					Assert.AreEqual(isForWindowsUser ? 2 : 1,listAsked.Count,"Asked again after the copy was closed.");
					Assert.IsTrue(listAsked.All(x => x.StartsWith("The OpenPMS API is not available right now.",StringComparison.Ordinal)),listAsked[0]);
					Assert.AreEqual(isForWindowsUser,listAsked[0].Contains("["+StartAgainL.TextRetry+"|Show the Copy of ",StringComparison.Ordinal),listAsked[0]);
					Assert.AreEqual(isForWindowsUser,listAsked[0].Contains("a copy of your schedule",StringComparison.Ordinal),listAsked[0]);
					Assert.AreEqual(isForWindowsUser ? 1 : 0,windows.Count(x => x==nameof(FormScheduleCopy)),string.Join(", ",windows));
					Assert.AreEqual(12,Security.CurUser.UserNum,"Retry goes on.");
				});
				ApiLists.GetErrorOfUser(isWait:true);
				ApiConnection.EndSession();
				Security.CurUser=null;
				Security.IsUserLoggedIn=false;
			}
		}

		///<summary>After a log-off, also the automatic one, with the server or the domain away: the log-on window offers the copy. It must not ask the service for what it needs to say so.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheLogOnWindow_OffersTheCopy_AlsoWithWindowsAccountsOnly() {
			SignInSource.Get().Open();//the program had started
			foreach((bool isAway,bool isDomainAway,bool isForWindowsUser,bool isOffered) in new[] { (true,false,true,true),(false,true,true,true),(false,false,true,false),(true,false,false,false) }) {
				string what="server away "+isAway+", domain away "+isDomainAway+", for this Windows user "+isForWindowsUser;
				WithCopy(isForWindowsUser,() => {
					_isAway=isAway;
					_directory.IsAway=isDomainAway;
					_server.ClearRequests();
					string[] arrayRefusals=Array.Empty<string>();
					try {
						WindowRig.Run(() => {
							WindowsFormsSynchronizationContext.AutoInstall=false;
							SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
							using DatabaseGuard.Scope scope=DatabaseGuard.On();
							using FormLogOn formLogOn=new FormLogOn(doClearCaches:true) { StartPosition=FormStartPosition.Manual,Location=new System.Drawing.Point(-6000,0),ShowInTaskbar=false };
							formLogOn.Show();
							Control butScheduleCopy=WindowRig.Get<Control>(formLogOn,"butScheduleCopy");
							DateTime dateTimeEnd=DateTime.Now.AddSeconds(isOffered ? 30 : 2);
							while(DateTime.Now<dateTimeEnd && !butScheduleCopy.Visible) {
								Application.DoEvents();
								Thread.Sleep(5);
							}
							Assert.AreEqual(isOffered,butScheduleCopy.Visible,what);
							formLogOn.Close();
							arrayRefusals=scope.Refusals;
						});
					}
					finally {
						_isAway=false;
						_directory.IsAway=false;
					}
					Assert.AreEqual("",string.Join("\r\n",arrayRefusals),"Something asked a database: "+what);
					if(isAway) {
						Assert.IsFalse(_server.GetRequests().Any(x => x.PathAndQuery.EndsWith("/auth/directory",StringComparison.Ordinal)),"Not asked where the domain is while the service is away: "+what);
					}
				});
			}
		}

		///<summary>The Windows user is signed in without being asked, and the service gives them no session. The window says why, and the newest reason after Retry; somebody else can sign in from there.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ARefusedSession_AtTheStart_LetsSomebodyElseLogOn() {
			_lists.FuncAnswer=x => {
				ApiConnection.GetSession();//as the service's lists, which come only with a session
				return x;
			};
			_server.RefuseSessionsCode="client_not_trusted_for_users";
			int step=0;
			string textOther="";
			string textFirst="";
			string textAfterRetry="";
			(List<string> windows,List<string> messages)=Start(form => {
				if(!(form is FormConnectionLost) && !(form is FormLogOn)) {
					return false;
				}
				System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=20 };
				timer.Tick+=(sender,e) => {
					if(!form.Visible) {
						timer.Dispose();
						return;
					}
					if(form is FormLogOn) {
						if(step!=2 || !WindowRig.Get<Control>(form,"butOK").Enabled) {
							return;
						}
						step=3;
						WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listUser").SelectedIndex=1;
						WindowRig.Get<Control>(form,"textPassword").Text=PASSWORD;
						WindowRig.Call(form,"butOK_Click");
						return;
					}
					Control labelErrMsg=WindowRig.Get<Control>(form,"labelErrMsg");
					if(step==0) {
						step=1;
						textFirst=labelErrMsg.Text;
						_server.RefuseSessionsCode="";
						_server.LockedSeconds=240;
						WindowRig.Call(form,"butRetry_Click");
						return;
					}
					if(step==1 && WindowRig.Get<Control>(form,"butRetry").Enabled) {
						step=2;
						textAfterRetry=labelErrMsg.Text;
						textOther=WindowRig.Get<Control>(form,"butOther").Visible+" "+WindowRig.Get<Control>(form,"butOther").Text;
						_server.LockedSeconds=0;
						_userLinked="15 zeta";
						WindowRig.Call(form,"butOther_Click");
					}
				};
				timer.Start();
				return true;
			});
			Assert.IsFalse(messages.Any(x => x.Contains("Exception")),string.Join(" | ",messages));
			Assert.AreEqual(3,step,string.Join(" | ",messages));
			Assert.AreEqual("True Log On as Somebody Else",textOther);
			StringAssert.Contains(textFirst,"has not registered this computer's certificate");
			StringAssert.Contains(textAfterRetry,"Your user is locked until about","The newest reason, not the first one.");
			StringAssert.EndsWith(textAfterRetry,"or let somebody else log on.","The start's own words.");
			CollectionAssert.AreEqual(new[] { nameof(FormConnectionLost),nameof(FormLogOn) },windows.Where(x => x==nameof(FormConnectionLost) || x==nameof(FormLogOn)).ToArray());
			Assert.AreEqual(15,Security.CurUser.UserNum);
			Assert.IsTrue(Security.IsUserLoggedIn);
		}

		///<summary>Change User with a typed Windows account while the server is away says so, and the window goes on; with the server back the same button signs them in.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ChangeUser_WithATypedAccount_WhileTheServerIsAway_SaysSo() {
			SignInSource.Get().Open();
			Userod? userodPicked=null;
			bool isDomainAuthenticated=false;
			List<string> listMessages=WindowRig.Run(() => {
				WindowsFormsSynchronizationContext.AutoInstall=false;
				SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
				_isAway=true;
				using FormLogOn formLogOn=new FormLogOn(isSimpleSwitch:true) { StartPosition=FormStartPosition.Manual,Location=new System.Drawing.Point(-6000,0),ShowInTaskbar=false };
				formLogOn.Show();
				void Press() {
					WindowRig.Get<Control>(formLogOn,"textUser").Text=Environment.UserName;
					WindowRig.Get<Control>(formLogOn,"textPassword").Text=PASSWORD;
					WindowRig.Call(formLogOn,"butOK_Click");
					DateTime dateTimeEnd=DateTime.Now.AddSeconds(60);
					while(DateTime.Now<dateTimeEnd && !WindowRig.Get<Control>(formLogOn,"butOK").Enabled) {
						Application.DoEvents();
						Thread.Sleep(5);
					}
				}
				WindowRig.Get<OpenPmsDental.UI.CheckBox>(formLogOn,"checkUseDomainLogin").Checked=true;
				Press();
				Assert.IsNull(formLogOn.UserodSimpleSwitch);
				_isAway=false;
				Press();
				userodPicked=formLogOn.UserodSimpleSwitch;
				isDomainAuthenticated=formLogOn.IsDomainAuthenticated;
			});
			Assert.IsTrue(listMessages.Count>=2,"When it opened, and at OK: "+string.Join(" | ",listMessages));
			Assert.IsFalse(listMessages.Any(x => x.Contains("Exception")),string.Join(" | ",listMessages));
			Assert.AreEqual(12,userodPicked?.UserNum);
			Assert.IsTrue(isDomainAuthenticated);
		}

		///<summary>IsSilentUpdate=true ended as if a word were missing on the command line (104), or as if the server were away (106). It has a code of its own, before any of the database's words are asked for.</summary>
		[TestMethod]
		public void ASilentUpdate_IsRefusedWithItsReason() {
			Assert.IsTrue(StartWithoutDatabase.IsOn);
			StringAssert.Contains(StartWithoutDatabase.GetRefusalOfSilentUpdate(),"IsSilentUpdate=true is not used any more");
			StartWithoutDatabase.FuncIsOnOverride=() => false;
			try {
				Assert.AreEqual("",StartWithoutDatabase.GetRefusalOfSilentUpdate(),"With a database it goes on as before.");
			}
			finally {
				StartWithoutDatabase.FuncIsOnOverride=null;
			}
			string source=File.ReadAllText(Path.Combine(ApiAreaTests.FindRepoRoot(),"OpenPmsDental","Main Modules","FormOpenDental.cs"));
			int refused=source.IndexOf("if(isSilentUpdate && RefuseSilentUpdate())",StringComparison.Ordinal);
			Assert.IsTrue(refused>0 && refused<source.IndexOf("ExitCode=104;",StringComparison.Ordinal));
			Assert.AreEqual(182,StartWithoutDatabase.EXIT_CODE_SILENT_UPDATE,"The guide names it.");
		}

		///<summary>The guides name the buttons as they are, for each way that the tests above go.</summary>
		[TestMethod]
		public void TheGuides_NameTheseWays() {
			string Read(string name) => File.ReadAllText(Path.Combine(ApiAreaTests.FindRepoRoot(),"docs","how-to",name));
			string guideCopy=Read("schedule-copy.md");
			string buttonCopy=ScheduleCopyTexts.GetButton(DateTime.Today.AddHours(10),DateTime.Today).Substring(0,"Show the Copy of".Length);
			StringAssert.Contains(guideCopy,"**"+buttonCopy+"**");
			StringAssert.Contains(guideCopy,"**"+StartAgainL.TextRetry+"**");
			string guideAway=Read("when-the-server-is-away.md");
			StringAssert.Contains(guideAway,"**"+buttonCopy+"**");
			StringAssert.Contains(guideAway,"**"+StartAgainL.TextRetry+"**");
			StringAssert.Contains(Read("sign-in.md"),"**Log On as Somebody Else**");
		}
		#endregion Nobody is left without a way on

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
					//This computer trusts no key, or not this test's: with signed releases only, as in this build, nothing is downloaded.
					Assert.AreNotEqual("",ForkReleases.DownloadAndVerify(folderDownload).CodeRefused);
					Assert.IsFalse(System.IO.Directory.Exists(folderDownload));
					SignedReleasesOnly.FuncIsOnOverride=() => false;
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
				SignedReleasesOnly.FuncIsOnOverride=null;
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

		private const string NOT_SAID="The OpenPMS API did not say which release is published.";

		///<summary>Presses the buttons, one for each message box, in this order; the last one for all that follow.</summary>
		private static Func<Form,bool> PressInTurn(params string[] arrayButtons) {
			int index=0;
			return form => {
				string text=arrayButtons[Math.Min(index,arrayButtons.Length-1)];
				Control? control=form.Controls.OfType<IButtonControl>().Cast<Control>().FirstOrDefault(x => x.Text.Replace("&","")==text);
				if(control==null) {
					return false;
				}
				index++;
				control.BeginInvoke(new Action(() => ((IButtonControl)control).PerformClick()));
				return true;
			};
		}

		///<summary>Not a progress window that was seen as it closed, which has only its name in parentheses.</summary>
		private static bool IsMessage(string text) => !text.StartsWith("(",StringComparison.Ordinal);

		///<summary>What the published release is asked with; null: no answer. Afterwards as before.</summary>
		private static void RunWithReleaseSource(Func<ApiReleaseSource?> funcOpen,Action action) {
			try {
				ReleaseFromApi.Forget();
				ReleaseFromApi.FuncOpenOverride=funcOpen;
				action();
			}
			finally {
				ReleaseFromApi.FuncOpenOverride=null;
				ReleaseFromApi.Forget();
				PublishedReleaseL.ActionShowOverride=null;
				PrefL.NotePublishAfterSignIn(null);
			}
		}

		///<summary>On the computer that publishes, right after the sign-in: when the service did not say what is published, the start ended in the middle with an error. It says so and asks; with No the start goes on,
		///with Yes it is asked again, and the publish goes on from there.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ThePublishAtTheStart_WithoutAnAnswer_IsSaid_AndTheStartGoesOn() {
			using ECDsa ecdsa=ECDsa.Create(ECCurve.NamedCurves.nistP256);
			using ReleaseServer releaseServer=new ReleaseServer();
			releaseServer.Release["ReleaseKey"]=ReleaseSigning.EncodeRow(ReleaseKeyRow.Create(ecdsa.ExportSubjectPublicKeyInfo(),ReleaseKeyProvider.Software,"SERVER-9",new DateTime(2026,12,1,0,0,0,DateTimeKind.Utc))
				.Serialize());
			foreach(bool isAnsweredLater in new[] { false,true }) {
				int countAsked=0;
				bool isGoneOn=false;
				List<string> listMessages=new List<string>();
				RunWithReleaseSource(() => ++countAsked<2 || !isAnsweredLater ? null
					: ApiReleaseSource.TryOpen(new HttpClient(releaseServer,false) { BaseAddress=new Uri("https://pms.example.com/api/v1/") },x => { },x => { }),() => {
						listMessages=WindowRig.Run(() => {
							PrefL.NotePublishAfterSignIn(new ReleaseDecision { Action=ReleaseAction.Publish,Message="Synthetic reason." });
							PrefL.PublishAfterSignIn();
							isGoneOn=true;
						},isAnsweredLater ? PressInTurn("Yes","OK") : PressInTurn("Yes","No")).FindAll(IsMessage);
					});
				string shown=string.Join(" | ",listMessages);
				Assert.IsTrue(isGoneOn);
				Assert.AreEqual(2,countAsked,shown);
				Assert.AreEqual(2,listMessages.Count,shown);
				StringAssert.Contains(listMessages[0],NOT_SAID);
				StringAssert.Contains(listMessages[0],"Try again now?");
				StringAssert.Contains(listMessages[1],isAnsweredLater ? "does not hold the practice's release key" : NOT_SAID);
				Assert.IsFalse(PrefL.IsPublishNoted,"Asked once for each start.");
			}
		}

		///<summary>Whatever stops a publish is said, also what is no refusal of the service: a file of this build that can't be read ended the start. And Recopy and Help > Update no longer say that it is published.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void APublishThatFails_SaysWhy_AndIsNotCalledPublished() {
			using ReleaseServer releaseServer=new ReleaseServer();//nothing is published, and there is no key
			Func<ApiSession>? funcGetSessionWas=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
			try {
				foreach(Exception exception in new Exception[] { new IOException("Synthetic: a file is in use."),new ApiException("publishReleasePart",0,"","","Synthetic: no answer.") }) {
					foreach(bool isRecopy in new[] { false,true }) {
						bool isPublished=false;
						bool isGoneOn=false;
						List<string> listMessages=new List<string>();
						OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride=() => throw exception;//the first step of the publish
						RunWithReleaseSource(() => ApiReleaseSource.TryOpen(new HttpClient(releaseServer,false) { BaseAddress=new Uri("https://pms.example.com/api/v1/") },x => { },x => { }),() => {
							listMessages=WindowRig.Run(() => {
								if(isRecopy) {
									isPublished=PrefL.CopyFromHereToUpdateFiles(ForkVersions.CompatVersion,isSilent:false,hasAtoZ:true,hasConcatFiles:true);
								}
								else {
									PrefL.NotePublishAfterSignIn(new ReleaseDecision { Action=ReleaseAction.Publish,Message="Synthetic reason." });
									PrefL.PublishAfterSignIn();
								}
								isGoneOn=true;
							},isRecopy ? PressInTurn("No") : PressInTurn("OK","No")).FindAll(IsMessage);
						});
						string shown=string.Join(" | ",listMessages);
						Assert.IsTrue(isGoneOn);
						Assert.IsFalse(isPublished,shown);
						Assert.AreEqual(isRecopy ? 1 : 2,listMessages.Count,shown);
						StringAssert.Contains(listMessages.Last(),exception.Message);
						StringAssert.Contains(listMessages.Last(),"The other workstations keep the previous release.");
					}
				}
			}
			finally {
				OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride=funcGetSessionWas;
			}
		}

		///<summary>Publish This Build and Recopy, when the service doesn't say what is published, or its answer is none.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Recopy_WithoutAnAnswer_SaysWhy() {
			foreach((Func<ApiReleaseSource?> funcOpen,string text) in new (Func<ApiReleaseSource?>,string)[] { (() => null,NOT_SAID),
				(() => throw new InvalidDataException("Synthetic."),"The OpenPMS API's answer about the published release could not be read.") })
			{
				List<string> listShown=new List<string>();
				RunWithReleaseSource(funcOpen,() => WindowRig.Run(() => {
					PublishedReleaseL.ActionShowOverride=x => listShown.Add(x);
					Assert.IsFalse(PrefL.CopyFromHereToUpdateFiles(ForkVersions.CompatVersion,isSilent:false,hasAtoZ:true,hasConcatFiles:true));
				}));
				Assert.AreEqual(text,string.Join(" | ",listShown));
			}
		}

		///<summary>This computer needs another release first, and the service doesn't give it: after one message the program closed without saying so. It says what is missing, and Retry begins the start again.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheStart_ThatCannotFetchThePublishedRelease_SaysSo_AndCanTryAgain() {
			SystemProgramStatus systemProgramStatus=Current();
			systemProgramStatus.ReleaseVersion="0.7";
			systemProgramStatus.BuildId="bbbbbbbbbbbb2222";
			systemProgramStatus.UpdateServerName="SERVER-2";
			SetStatus(systemProgramStatus);
			List<string> listTexts=new List<string>();
			StartAgainL.FuncShowOverride=(text,arrayLabels) => {
				listTexts.Add(text);
				SetStatus(Current());//published again meanwhile: this computer's own release
				return DialogResult.Retry;
			};
			bool isGoingOn=false;
			List<string> listMessages=new List<string>();
			RunWithReleaseSource(() => null,() => {
				listMessages=WindowRig.Run(() => {
					FormOpenDental formOpenDental=(FormOpenDental)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(FormOpenDental));//the question alone, without the main window
					GC.SuppressFinalize(formOpenDental);
					isGoingOn=(bool)Call(formOpenDental,"AskHowToStart")!;
				}).FindAll(IsMessage);
			});
			Assert.IsTrue(isGoingOn);
			Assert.AreEqual(0,listMessages.Count,"One message, not two: "+string.Join(" | ",listMessages));
			StringAssert.StartsWith(listTexts.Single(),NOT_SAID);
			StringAssert.Contains(listTexts.Single(),"This computer needs the published version before Open PMS can start here.");
		}

		private sealed class RunnerOf:IElevatedRunner {
			public Func<System.Diagnostics.Process?> FuncStart=() => null;

			public System.Diagnostics.Process? Start(string pathExe,IReadOnlyList<string> listArguments) {
				Assert.AreEqual("trust",listArguments.Single());
				return FuncStart();
			}
		}

		///<summary>A policy forbids the updater's window for the administrator: the start ended in the middle with an error. It is said, and the update goes on as after a No, which says nothing.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheTrustStep_ThatWindowsRefusesToStart_IsSaid_AndIsNotTrusted() {
			string pathUpdater=typeof(StartWithoutDatabaseTests).Assembly.Location;//any file that is there: nothing is started
			foreach(bool isRefused in new[] { true,false }) {
				bool isTrusted=true;
				List<string> listMessages=WindowRig.Run(() => isTrusted=PrefL.RunUpdaterTrustStep(pathUpdater,new RunnerOf {
					FuncStart=() => isRefused ? throw new System.ComponentModel.Win32Exception(1260,"Synthetic: blocked by group policy.") : (System.Diagnostics.Process?)null })).FindAll(IsMessage);
				string shown=string.Join(" | ",listMessages);
				Assert.IsFalse(isTrusted);
				Assert.AreEqual(isRefused ? 1 : 0,listMessages.Count,shown);
				if(isRefused) {
					StringAssert.Contains(shown,"Windows did not run the step");
					StringAssert.Contains(shown,"blocked by group policy");
				}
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
