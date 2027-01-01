// One side's process: it signs in to its database and runs the actions the trial names, direct or through the OpenPMS API. Two processes, because the program keeps much
// in static memory (caches, ETags, kept saves, the signed-in user): two sides in one would meet. Started by SideProcess through TestProbeHost.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using DataConnectionBase;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests {
	///<summary>What Act gives back to the trial.</summary>
	public sealed class ActAnswer {
		public DateTime Start { get; set; }
		public DateTime End { get; set; }
		public List<string> Said { get; set; }=new List<string>();
		///<summary>Routed: each request with its operation, status and request ID, for the message about a difference.</summary>
		public List<string> Requests { get; set; }=new List<string>();
		///<summary>Routed: the operations that answered with success.</summary>
		public List<string> OperationIds { get; set; }=new List<string>();
		///<summary>Routed: whether the service was asked to save anything, and did.</summary>
		public bool HasSaved { get; set; }
		///<summary>False when the user may not do it, so the window would not have let the action begin.</summary>
		public bool IsDone { get; set; }=true;
		///<summary>The drawing handles (GDI) that the process has now. It may have 10000.</summary>
		public int DrawingHandles { get; set; }
	}

	public static class SideHost {
		public const string CONNECT="Connect";
		public const string SIGN_IN="SignIn";
		public const string NOT_SERVED="NotServed";
		public const string ARRANGE="Arrange";
		public const string READ="Read";
		public const string BETWEEN="Between";
		public const string IS_ALLOWED="IsAllowed";
		public const string CHANGE_BACK="ChangeBack";
		public const string ACT="Act";
		public const string SEND_AGAIN="SendAgain";
		public const string SEND_STALE="SendStale";
		public const string SEND_WITHOUT_PERMISSION="SendWithoutPermission";
		public const string ACT_REFUSED="ActRefused";
		public const string ACT_TOGETHER="ActTogether";
		public const string SEND_REFUSED="SendRefused";
		public const string SEND_BY_HAND="SendByHand";
		public const string RACE_ARRANGE="RaceArrange";
		public const string RACE_FIRST="RaceFirst";
		public const string RACE_SECOND="RaceSecond";
		public const string RACE_SAY="RaceSay";
		///<summary>READS-G10: the reads, both ways in this one process (Reads/ReadsHost).</summary>
		public const string READS_NOT_SERVED="ReadsNotServed";
		public const string READS_SIGN_IN="ReadsSignIn";
		public const string READS_COMPARE="ReadsCompare";
		public const string READS_MEASURE="ReadsMeasure";
		public const string READS_FOLLOW="ReadsFollow";
		public const string READS_PARTS="ReadsParts";
		///<summary>What begins the line of an action that did not refuse but broke.</summary>
		public const string FAILED="FAILED with ";
		///<summary>The name both sides give for this computer.</summary>
		private const string COMPUTER="TRIAL-COMPUTER";
		private static TrialContext _trialContext=new TrialContext();
		///<summary>Of this process; SideProcess deletes it.</summary>
		private static string _folder="";
		///<summary>Null on the direct side.</summary>
		private static RequestRecorder? _requestRecorder;
		private static TrialSettings? _trialSettings;
		private static ApiArea[] _arrayAreasRouted=Array.Empty<ApiArea>();
		private static TrialDatabaseAddress? _trialDatabaseAddress;
		///<summary>Made at the first read: it reads the whole database once.</summary>
		private static Reads.ReadsHost? _readsHost;

		///<summary>Made when a side is told something, never before: it answers every window of its process, and the process of the complete run (Windows/WindowCrawlHost) has windows of its own.</summary>
		private static readonly Lazy<WindowThread> _lazyWindowThread=new Lazy<WindowThread>(() => new WindowThread(() => _trialContext));

		public static string Handle(string command,string[] args) {
			return _lazyWindowThread.Value.Run(() => HandleOnThread(command,args));
		}

		private static string HandleOnThread(string command,string[] args) {
			switch(command) {
				case CONNECT:
					_folder=args[2];
					Connect(JsonSerializer.Deserialize<TrialDatabaseAddress>(args[0])!,args[1],args[3]);
					return "";
				case NOT_SERVED:
					SignIn(TrialUser.Administrator);
					return RoutedConnection.GetNotServed(_arrayAreasRouted,args.Length>0 && args[0]==nameof(ApiArea.Claims));
				case SIGN_IN:
					SignIn(args[0]);
					return "";
				case ARRANGE:
					TrialAction trialAction=Actions.ActionLists.Find(args[0],args[1]);
					SetContext(new TrialContext(_folder) { Kind=args[2] });
					if(trialAction.KindsOf!="") {
						_trialContext.Keys[trialAction.KindsOf]=long.Parse(args[3],CultureInfo.InvariantCulture);
					}
					Arrange(trialAction.Arrange);
					return "";
				case READ:
					Actions.ActionLists.Find(args[0],args[1]).Read?.Invoke(_trialContext);
					return "";
				case BETWEEN:
					Action<TrialContext>? between=Actions.ActionLists.Find(args[0],args[1]).Between;
					if(between!=null) {
						Arrange(between);
					}
					return "";
				case CHANGE_BACK:
					Arrange(Actions.ActionLists.Find(args[0],args[1]).ChangeBack??throw new InvalidOperationException("The action has no ChangeBack."));
					return "";
				case IS_ALLOWED:
					TrialRace? trialRace=Actions.ActionLists.Get(args[0]).Races.SingleOrDefault(x => x.Name==args[1]);
					return (trialRace==null ? IsAllowed(Actions.ActionLists.Find(args[0],args[1])) : trialRace.Permission==EnumPermType.None || Security.IsAuthorized(trialRace.Permission,true)) ? "1" : "0";
				case ACT:
					NameRunning=args[1];
					_collectionOpen=Actions.ActionLists.Find(args[0],args[1]).OpenToAnybody;
					_permTypeOfAction=Actions.ActionLists.Find(args[0],args[1]).Permission;
					return JsonSerializer.Serialize(Act(Actions.ActionLists.Find(args[0],args[1])));
				case ACT_REFUSED:
					return JsonSerializer.Serialize(ActRefused(Actions.ActionLists.Find(args[0],args[1]),args[2],JsonSerializer.Deserialize<List<string>>(args[3])!));
				case ACT_TOGETHER:
					return JsonSerializer.Serialize(ActTogether(Actions.ActionLists.Find(args[0],args[1])));
				case SEND_REFUSED:
					return JsonSerializer.Serialize(SendRefused(args[0],args[1]));
				case SEND_BY_HAND:
					return JsonSerializer.Serialize(SendByHand(JsonSerializer.Deserialize<RefusalByHand>(args[0])!));
				case SEND_AGAIN:
					return JsonSerializer.Serialize(_requestRecorder?.SendAgain());
				case SEND_STALE:
					return JsonSerializer.Serialize(_requestRecorder?.SendStale());
				case SEND_WITHOUT_PERMISSION:
					return JsonSerializer.Serialize(SendWithoutPermission());
				case RACE_ARRANGE:
					SetContext(new TrialContext(_folder));
					Arrange(Actions.ActionLists.FindRace(args[0],args[1]).Arrange);
					return JsonSerializer.Serialize(_trialContext.Keys);
				case RACE_FIRST:
				case RACE_SECOND:
				case RACE_SAY:
					NameRunning=args[1]+" ("+command+")";
					TrialRace trialRaceRun=Actions.ActionLists.FindRace(args[0],args[1]);
					string[] arrayMeetAt=trialRaceRun.MeetAt.Skip(command==RACE_FIRST ? 0 : 1).Take(command==RACE_SAY ? 0 : 1).ToArray();
					if(trialRaceRun.SavedBefore!="" && command!=RACE_SAY) {
						_requestRecorder?.SaveBetween(args.Length>3 ? args[3] : "",command==RACE_FIRST,arrayMeetAt[0],trialRaceRun.SavedBefore,trialRaceRun.TimesAsked);
					}
					else {
						_requestRecorder?.MeetTheOther(args.Length>3 ? args[3] : "",command==RACE_FIRST,arrayMeetAt);
					}
					return JsonSerializer.Serialize(Race(command,Actions.ActionLists.FindRace(args[0],args[1]),args[2]));
				case READS_NOT_SERVED:
					SignIn(TrialUser.Administrator);
					return JsonSerializer.Serialize(GetOperationsNotServed(Reads.ReadLists.All.SelectMany(x => x.Operations)));
				case READS_SIGN_IN:
					SignIn(args[0]);
					_readsHost??=new Reads.ReadsHost(_requestRecorder,_trialSettings?.Address.BaseUri,_trialDatabaseAddress!);
					_readsHost.NoteSignIn();
					return "";
				case READS_COMPARE:
					return JsonSerializer.Serialize(_readsHost!.Compare(Reads.ReadLists.Find(args[0]),int.Parse(args[1],CultureInfo.InvariantCulture),int.Parse(args[2],CultureInfo.InvariantCulture),
						AllowedList.ReadFolder(args[3]),AllowedList.ReadIfThere(args[4])));
				case READS_MEASURE:
					return JsonSerializer.Serialize(_readsHost!.Measure(Reads.ReadLists.Find(args[0]),int.Parse(args[1],CultureInfo.InvariantCulture),int.Parse(args[2],CultureInfo.InvariantCulture)));
				case READS_PARTS:
					return _readsHost!.MeasureParts(args[0],int.Parse(args[1],CultureInfo.InvariantCulture),_trialSettings!,() => SignIn(args[2]));
				case READS_FOLLOW:
					return JsonSerializer.Serialize(_readsHost!.Follow());
				default:
					throw new ArgumentException("Unknown command "+command);
			}
		}

		///<summary>As the program's start: the database first, then the culture, the computer's name and nobody signed in. areasRouted: comma-separated, "" for the direct side; the
		///routed one reads the settings file itself, so that nothing of it is passed on.</summary>
		private static void Connect(TrialDatabaseAddress trialDatabaseAddress,string areasRouted,string pathSettings) {
			TrialGuard.CheckDatabase(trialDatabaseAddress);
			_trialDatabaseAddress=trialDatabaseAddress;
			TrialCulture.Set();
			RemotingClient.MiddleTierRole=MiddleTierRole.ClientDirect;
			//The direct side is the program without the API in every area, for saving and for reading; ApiRouting.AreasInThisBuild stays as it is. The routed side switches its areas' saves on
			//(RoutedConnection) and reads the database, whatever the release reads through the API: what is compared is the saves. The reads have a trial of their own (ReadsHost); one run with both on is
			//for whoever asks for it (RoutedConnection.VARIABLE_READS_ON).
			ApiRouting.FuncIsRoutedOverride=x => false;
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			new DataConnection().SetDb(trialDatabaseAddress.Host+":"+trialDatabaseAddress.Port.ToString(CultureInfo.InvariantCulture),trialDatabaseAddress.Name,trialDatabaseAddress.User,
				trialDatabaseAddress.Password,"","",DatabaseType.MySql,true,trialDatabaseAddress.Port==DevDbTls.PORT ? DevDbTls.GetSslCa(trialDatabaseAddress.Host) : "");
			Security.CurComputerName=COMPUTER;
			PdfSharpSetup.Init();//as ProgramEntry
			OpenPmsDental.FormLauncher.EventLaunch+=OpenPmsDental.FormLauncherHelper.Launch;//as the main window does: a WPF window opens the others through it
			DataValid.EventInvalid+=(sender,validEventArgs) => TellOthers(validEventArgs);
			if(areasRouted!="") {
				_arrayAreasRouted=areasRouted.Split(',').Select(x => (ApiArea)Enum.Parse(typeof(ApiArea),x)).ToArray();
				if(RoutedConnection.IsReadsOn) {//as the release: with the reads of every area its saves too, whatever the list of actions names. Without e-mail, as in the lists (ActionLists).
					_arrayAreasRouted=_arrayAreasRouted.Union(ApiRouting.AreasOfRelease.Where(x => x!=ApiArea.Email)).ToArray();
				}
				_trialSettings=(pathSettings=="" ? TrialSettings.ReadFromVariable() : TrialSettings.ReadFile(pathSettings))??throw new TrialRefusedException(TrialSettings.VARIABLE_FILE+" is not set.");
				_requestRecorder=RoutedConnection.Connect(_trialSettings,_arrayAreasRouted);
				if(RoutedConnection.IsReadsOn) {
					RequestRecorder requestRecorder=_requestRecorder;
					WindowParts.FuncGetRequests=() => (requestRecorder.CountSent,requestRecorder.IsWaiting);
				}
			}
		}

		///<summary>What the main window does with it (FormOpenDental.DataValid_BecameInvalid): the lists are read again and the other computers told. A task's signals are sent by the task.
		///</summary>
		private static void TellOthers(ValidEventArgs validEventArgs) {
			if(validEventArgs.OnlyLocal || validEventArgs.ITypes.Contains(InvalidType.Task) || validEventArgs.ITypes.Contains(InvalidType.TaskPopup)) {
				return;
			}
			if(!validEventArgs.ITypes.Contains(InvalidType.Appointment)) {
				Cache.Refresh(validEventArgs.ITypes);
			}
			if(validEventArgs.IsSignalSent) {
				return;
			}
			foreach(InvalidType invalidType in validEventArgs.ITypes.Where(x => !OpenPmsDentalBusiness.Api.SetupLists.SetupListSignals.IsSentByApi(x))) {
				Signalod signalod=new Signalod { IType=invalidType };
				if(invalidType==InvalidType.UserOdPrefs) {
					signalod.FKey=Security.CurUser?.UserNum??0;
					signalod.FKeyType=KeyType.UserOd;
				}
				Signalods.Insert(signalod);
			}
		}

		///<summary>Those that the service does not list; empty without a service.</summary>
		private static List<string> GetOperationsNotServed(IEnumerable<ApiOperation> operations) {
			if(_requestRecorder==null) {
				return new List<string>();
			}
			SystemCapabilities systemCapabilities=ApiConnection.GetCapabilitiesOpening()??throw new TrialRefusedException("The service's capabilities could not be read.");
			HashSet<string> hashSetListed=ApiRouting.GetOperationsListed(systemCapabilities);
			return operations.Select(x => x.OperationId).Distinct().Where(x => !hashSetListed.Contains(x)).ToList();
		}

		private static void SignIn(string userName) {
			long securityLogNumBefore=0;
			if(_requestRecorder!=null) {
				_requestRecorder.IsRecording=false;
				RoutedConnection.Arrange(() => securityLogNumBefore=PIn.Long(DataCore.GetScalar("SELECT IFNULL(MAX(SecurityLogNum),0) FROM securitylog")));
				ApiConnection.EndSession();
			}
			Userod? userod=null;
			if(_requestRecorder==null) {
				userod=Userods.GetUserByName(userName,false);
			}
			else {
				RoutedConnection.Arrange(() => userod=Userods.GetUserByName(userName,false));//of the database, also with the reads on: nobody is signed in yet
			}
			Security.CurUser=userod??throw new InvalidOperationException("The start has no user "+userName+".");
			Clinics.SetClinicNum(Security.CurUser.ClinicNum);
			if(_requestRecorder!=null) {
				ApiConnection.NoteSignIn(Security.CurUser,ApiAuthMethod.Password);
				ApiConnection.GetSession();//now, so that its requests are not the action's
				_requestRecorder.ThrowIfRefused();
				if(RoutedConnection.IsReadsOn) {//the service then writes who logs on and off, as such a program has no database: the other side has none, and it isn't the action's
					RoutedConnection.Arrange(() => DataCore.NonQ("DELETE FROM securitylog WHERE SecurityLogNum>"+POut.Long(securityLogNumBefore)+" AND PermType="+POut.Enum(EnumPermType.UserLogOnOff)));
				}
			}
		}

		///<summary>TrialAction.OpenToAnybody of the action that acted last: SendWithoutPermission sends its requests.</summary>
		private static IReadOnlyCollection<string> _collectionOpen=Array.Empty<string>();

		///<summary>TrialAction.Permission of the action that acted last.</summary>
		private static EnumPermType _permTypeOfAction=EnumPermType.None;

		///<summary>Who has no right to a save often has none to read the record either. The administrator then reads its ETag of now, in a session of their own beside the user's.</summary>
		private static List<string>? SendWithoutPermission() {
			if(_requestRecorder==null) {
				return null;
			}
			ApiSession? apiSessionReader=null;
			try {
				return _requestRecorder.SendWithoutPermission(() => {
					apiSessionReader??=ApiSession.Open(ApiConnection.GetSession().Transport,TimeProvider.System,Userods.GetUserByName(TrialUser.Administrator,false)!.UserNum,ApiAuthMethod.Password,
						CodeBase.ODEnvironment.MachineName);
					return apiSessionReader.GetAccessToken();
				},x => Security.IsAuthorized(x,true),_collectionOpen,isRefusedByDateOnly:_permTypeOfAction!=EnumPermType.None
					&& GroupPermissions.HasPermission(Security.CurUser,_permTypeOfAction,0));
			}
			finally {
				apiSessionReader?.SignOut();//never throws
			}
		}

		private static void Arrange(Action<TrialContext> action) {
			RoutedConnection.Arrange(() => {
				action(_trialContext);
				WaitUntilQuiet();
			});
		}

		///<summary>As the window asks before it lets the action begin.</summary>
		private static bool IsAllowed(TrialAction trialAction) {
			return (trialAction.PermissionBefore==EnumPermType.None || Security.IsAuthorized(trialAction.PermissionBefore,true))
				&& (trialAction.Permission==EnumPermType.None || Security.IsAuthorized(trialAction.Permission,DateTime.Today.AddDays(-trialAction.DaysAgo),true));
		}

		private static ActAnswer Act(TrialAction trialAction) {
			if(!IsAllowed(trialAction)) {
				_requestRecorder?.Clear();//what the action before sent is not this one's to send again
				return new ActAnswer { IsDone=false,Start=DateTime.Now,End=DateTime.Now };
			}
			return Run(trialAction.Act,_trialContext);
		}

		private static DatabaseWatcher? _databaseWatcher;
		private static FileWatcher? _fileWatcher;
		private static ApiSession? _apiSessionRefused;

		///<summary>The action as its own user, and before each of its saves the same request in the session of the user named, who may not do it.</summary>
		private static RefusalAnswer ActRefused(TrialAction trialAction,string userName,IEnumerable<string> kindsLeftOut) {
			RequestRecorder requestRecorder=_requestRecorder??throw new InvalidOperationException("Refusals are tried on the routed side.");
			RefusalTries refusalTries=MakeRefusalTries(userName,kindsLeftOut);
			requestRecorder.Refusals=refusalTries;
			try {
				return new RefusalAnswer { Act=Act(trialAction),Tries=refusalTries.Tries };
			}
			finally {
				requestRecorder.Refusals=null;
			}
		}

		///<summary>The action as its own user, and each of its saves that names an ETag several times at once.</summary>
		private static TogetherAnswer ActTogether(TrialAction trialAction) {
			RequestRecorder requestRecorder=_requestRecorder??throw new InvalidOperationException("Only the routed side asks the API.");
			List<TogetherTry> listTogetherTries=new List<TogetherTry>();
			requestRecorder.Together=listTogetherTries;
			try {
				return new TogetherAnswer { Act=Act(trialAction),Tries=listTogetherTries };
			}
			finally {
				requestRecorder.Together=null;
			}
		}

		///<summary>An operation that no action sends, on the newest row that is there. Somebody who may do everything is signed in and reads that row first.</summary>
		private static RefusalAnswer SendRefused(string operationId,string userName) {
			RequestRecorder requestRecorder=_requestRecorder??throw new InvalidOperationException("Refusals are tried on the routed side.");
			ApiOperation apiOperation=RequestRecorder._arrayOperations.First(x => x.OperationId==operationId);
			RefusalTries refusalTries=MakeRefusalTries(userName,Array.Empty<string>());
			refusalTries.Begin("");//the rows as they are now
			ApiOperation? apiOperationRead=RefusalRequest.FindRead(apiOperation,RequestRecorder._arrayOperations);
			(string answer,string eTag)=apiOperationRead==null ? ("","") : requestRecorder.ReadFor(RefusalRequest.GetPath(apiOperationRead.PathTemplate,GetKey),ApiConnection.GetSession().GetAccessToken(),refusalTries.UriBase);
			string body=apiOperation.TypeRequest==null ? "" : RefusalRequest.MakeBody(apiOperation.TypeRequest,answer=="" ? null : System.Text.Json.Nodes.JsonNode.Parse(answer) as System.Text.Json.Nodes.JsonObject,GetKey).ToJsonString();
			requestRecorder.Refusals=refusalTries;
			try {
				requestRecorder.SendRefused(apiOperation,RefusalRequest.GetPath(apiOperation.PathTemplate,GetKey),eTag,body,RefusalRights.AllBut(apiOperation.Permission));
				requestRecorder.ThrowIfRefused();
			}
			finally {
				requestRecorder.Refusals=null;
			}
			return new RefusalAnswer { Tries=refusalTries.Tries };
		}

		///<summary>The newest row's key. The column's own table: PatNum is patient's key, and the last word of ProvNumBill's column names none.</summary>
		private static long GetKey(string name) {
			return _databaseWatcher!.Shapes.Values.Where(x => x.KeyPositions.Count==1 && string.Equals(x.Columns[x.KeyPositions[0]],name,StringComparison.OrdinalIgnoreCase))
				.SelectMany(x => _databaseWatcher.GetRows(x.Name).Rows.Keys).Select(x => long.TryParse(x,NumberStyles.None,CultureInfo.InvariantCulture,out long key) ? key : 0).DefaultIfEmpty(0).Max();
		}

		///<summary>A request that somebody wrote. Somebody who may do everything is signed in and sends what comes before it.</summary>
		private static RefusalAnswer SendByHand(RefusalByHand refusalByHand) {
			RequestRecorder requestRecorder=_requestRecorder??throw new InvalidOperationException("Refusals are tried on the routed side.");
			RefusalTries refusalTries=MakeRefusalTries(TrialUser.AllButNamed,Array.Empty<string>());
			refusalTries.Begin("");
			List<string> listAnswers=new List<string>();
			string Fill(string text) => RefusalByHand.Fill(text,GetKey,x => PrefC.GetString((PrefName)Enum.Parse(typeof(PrefName),x)),listAnswers);
			requestRecorder.Refusals=refusalTries;
			try {
				foreach(RefusalStep refusalStep in refusalByHand.Steps) {
					ApiOperation apiOperation=RequestRecorder.FindOperation(refusalStep.OperationId)??throw new InvalidOperationException("There is no operation "+refusalStep.OperationId+".");
					(string path,string body)=(Fill(refusalStep.Path),refusalStep.Body==null ? "" : Fill(refusalStep.Body.ToJsonString()));
					if(refusalStep!=refusalByHand.Steps.Last()) {
						listAnswers.Add(requestRecorder.SendFirst(apiOperation,path,body,ApiConnection.GetSession().GetAccessToken(),refusalTries.UriBase));
						continue;
					}
					//With the ETag of now, the right alone can refuse it.
					string eTag=apiOperation.RequiresIfMatch ? requestRecorder.ReadFor(path,ApiConnection.GetSession().GetAccessToken(),refusalTries.UriBase).ETag : "";
					requestRecorder.SendRefused(apiOperation,path,eTag,body,refusalByHand.Rights??RefusalRights.AllBut(apiOperation.Permission),refusalByHand.MustBeDone);
				}
				requestRecorder.ThrowIfRefused();
			}
			finally {
				requestRecorder.Refusals=null;
			}
			return new RefusalAnswer { Tries=refusalTries.Tries };
		}

		private static RefusalTries MakeRefusalTries(string userName,IEnumerable<string> kindsLeftOut) {
			DatabaseWatcher databaseWatcher=_databaseWatcher??=new DatabaseWatcher(_trialSettings!.DatabaseRouted);
			FileWatcher fileWatcher=_fileWatcher??=new FileWatcher(_trialSettings!.FolderImagesRouted);
			if(_apiSessionRefused==null) {
				Userod userod=Userods.GetUserByName(userName==TrialUser.AllButNamed ? TrialUser.NoPermission : userName,false)??throw new InvalidOperationException("The start has no user "+userName+".");
				_apiSessionRefused=ApiSession.Open(ApiConnection.GetSession().Transport,TimeProvider.System,userod.UserNum,ApiAuthMethod.Password,CodeBase.ODEnvironment.MachineName,
					userod.ClinicNum==0 ? (long?)null : userod.ClinicNum);
			}
			ApiSession apiSession=_apiSessionRefused;
			return new RefusalTries(() => {
				SideResult sideResult=new SideResult();
				databaseWatcher.AddChanges(sideResult,databaseWatcher.FindChanged());
				fileWatcher.AddChanges(sideResult);
				return sideResult;
			},() => databaseWatcher.GetRows("patient"),() => apiSession.GetAccessToken(),_trialSettings!.Address.BaseUri,kindsLeftOut,
				userName==TrialUser.AllButNamed ? rights => RefusalRights.Set(_trialSettings!.DatabaseRouted,rights) : (Action<string>?)null);
		}

		private static ActAnswer Race(string command,TrialRace trialRace,string keys) {
			if(command!=RACE_SAY) {
				Cache.Refresh(InvalidType.AllLocal);//what Arrange made or set, in the process of the other one: as a signal tells another computer
			}
			SetContext(new TrialContext(_folder) { Keys=JsonSerializer.Deserialize<Dictionary<string,long>>(keys)!,IsOneOfTwo=command!=RACE_SAY });
			return Run(command==RACE_FIRST ? trialRace.First : command==RACE_SECOND ? trialRace.Second : trialRace.SayAfter,_trialContext);
		}

		///<summary>For a read that is made in a window (Reads/ReportReads): what is done in each window that opens, by the name of its class. Gives the windows and messages in their order.</summary>
		internal static List<string> RunInWindows(Dictionary<string,Action<System.Windows.Forms.Form>> dictWindows,Action action) {
			TrialContext trialContext=new TrialContext(_folder);
			foreach(KeyValuePair<string,Action<System.Windows.Forms.Form>> window in dictWindows) {
				trialContext.Windows[window.Key]=window.Value;
			}
			SetContext(trialContext);
			action();
			return trialContext.Said;
		}

		private static void SetContext(TrialContext trialContext) {
			_trialContext.DeleteFolder();
			_trialContext=trialContext;
		}

		///<summary>"" for images that are kept elsewhere, and when there is no such folder.</summary>
		private static string GetFolderImages() {
			return PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ ? ImageStore.GetPreferredAtoZpath()??"" : "";
		}

		private static ActAnswer Run(Action<TrialContext> action,TrialContext trialContext) {
			if(_requestRecorder!=null) {
				_requestRecorder.Clear();
				_requestRecorder.IsRecording=true;
			}
			string folderImages=GetFolderImages();//before the action, which may set another
			ActAnswer actAnswer=new ActAnswer { Start=DateTime.Now };
			(int gdi,int user)=CountHandles();
			trialContext.Said.Clear();
			try {
				action(trialContext);
			}
			catch(Exception ex) when(ex is ApplicationException || ex is ApiException) {
				trialContext.Said.Add("Refused with "+ex.GetType().Name+": "+ex.Message);//staff see it, so both sides must say the same
			}
			catch(Exception ex) {
				//Both sides may well fail alike, which would look as if they were the same.
				trialContext.Said.Add(DescribeFailure(ex,""));
			}
			WaitUntilQuiet();
			if(_requestRecorder!=null) {
				string notMet=_requestRecorder.EndBetween();
				if(notMet!="") {
					trialContext.Said.Add(FAILED+"two who did not meet: "+notMet);
				}
				_requestRecorder.IsRecording=false;
				_requestRecorder.ThrowIfRefused();
				_requestRecorder.WaitUntilIdle(_trialSettings!.Address.BaseUri);
			}
			actAnswer.End=DateTime.Now;
			actAnswer.Said=trialContext.Said.Select(x => trialContext.WithoutFolder(x,folderImages)).ToList();
			actAnswer.Requests=_requestRecorder?.GetRequests()??new List<string>();
			actAnswer.HasSaved=_requestRecorder?.HasSaved()??false;
			actAnswer.OperationIds=_requestRecorder?.GetOperationIds()??new List<string>();
			WriteHandles(gdi,user);
			actAnswer.DrawingHandles=CountHandles().Gdi;
			return actAnswer;
		}

		///<summary>With the first places in the code, for whoever puts it right.</summary>
		public static string DescribeFailure(Exception ex,string where) {
			return FAILED+ex.GetType().Name+": "+ex.Message+where+string.Concat((ex.StackTrace??"").Split('\n').Take(4).Select(x => " | "+x.Trim()));
		}

		[System.Runtime.InteropServices.DllImport("user32.dll")]
		private static extern int GetGuiResources(IntPtr process,int kind);

		private static (int Gdi,int User) CountHandles() {
			using System.Diagnostics.Process process=System.Diagnostics.Process.GetCurrentProcess();
			return (GetGuiResources(process.Handle,0),GetGuiResources(process.Handle,1));
		}

		///<summary>What runs now, for handles-*.tsv and who-sends-*.tsv.</summary>
		public static string NameRunning { get; private set; }="";

		///<summary>A process may have 10000 drawing handles, and a window that nobody disposed of keeps its own until it is collected. handles-*.tsv, beside the result, has a line for each
		///action that kept some: how many there were before it, after it, and after a collection. What a collection does not free either is held by something that stays.</summary>
		private static void WriteHandles(int gdi,int user) {
			(int gdiAfter,int userAfter)=CountHandles();
			if(gdiAfter<=gdi && userAfter<=user) {
				return;
			}
			GC.Collect();
			GC.WaitForPendingFinalizers();
			GC.Collect();
			(int gdiCollected,int userCollected)=CountHandles();
			string path=Path.Combine(TrialResult.GetFolder(),"handles-"+(_requestRecorder==null ? "direct" : "routed")+"-"
				+Environment.ProcessId.ToString(CultureInfo.InvariantCulture)+".tsv");
			if(!File.Exists(path)) {
				File.WriteAllText(path,"action\tGDI before\tGDI after\tGDI after a collection\tUSER before\tUSER after\tUSER after a collection\r\n");
			}
			File.AppendAllText(path,NameRunning+"\t"+string.Join("\t",new[] { gdi,gdiAfter,gdiCollected,user,userAfter,userCollected }.Select(x => x.ToString(CultureInfo.InvariantCulture)))+"\r\n");
		}

		///<summary>What the program saves in the background belongs to the action.</summary>
		private static void WaitUntilQuiet() {
			DateTime dateTimeLimit=DateTime.Now.AddSeconds(60);
			while(OpenPmsDentalBusiness.Api.PatientsArea.BackgroundSaves.Shared.IsBusy() || OpenPmsDentalBusiness.Api.ImagesArea.ImagesCalls.Background.IsBusy()
				|| OpenPmsDentalBusiness.Api.TasksArea.TaskSaves.Background.IsBusy() || ApiConnection.RecallSyncs.CountQueued()>0)
			{
				if(DateTime.Now>dateTimeLimit) {
					throw new TimeoutException("The program still saves in the background after a minute.");
				}
				Thread.Sleep(20);
			}
			OpenPmsDentalBusiness.Api.AppointmentsArea.AppointmentSetupSaves.WaitForUserView(TimeSpan.FromMinutes(1));
		}
	}
}
