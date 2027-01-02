// The process's OpenPMS API connection, and what Help > About shows of it. Package API-0 (docs/specs/openpms-api-mode.md, sections 3.4, 3.5 and
// 3.11); API-0b (section 3.9) moved Setup's Test and the saving of the address to the connection settings tool and added the About summary.
// API-RECONNECT (section 3.13): the sign-in's session is kept by ApiSignInSession, which reopens a session that timed out at the user's next activity.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Threading;
using System.Xml;
using CodeBase;
using DataConnectionBase;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The process's connection to the OpenPMS API (3.11): the address of FreeDentalConfig.xml in the program folder, read on first use; one
	///transport (one HttpClient) for it; the signed-in user's session, opened on first use (API-0 routes no area, so sign-in never waits for the API)
	///and ended at log off, user switch and exit; and the ETags read in that session. The one static of the design: the address and the certificate
	///are per computer, the HttpClient one per process, and one user signs in to a process at a time. Nothing here runs unless something asks for the
	///API, so with no address the program behaves exactly as before.</summary>
	public static class ApiConnection {
		private static readonly object _lock=new object();
		private static bool _isAddressRead;
		private static ApiAddress? _apiAddress;
		private static ApiTransport? _apiTransport;
		public const string MessageSignedOut=ApiSignInSession.MessageSignedOut;
		///<summary>API-RECONNECT (3.13): the signed-in user's session, sign-in after sign-in: its capabilities, its event stream, and the reopen after
		///a time-out on the user's activity (Security.DateTimeLastActivity).</summary>
		private static readonly ApiSignInSession _apiSignInSession=new ApiSignInSession(OpenForUserSignedIn,TimeProvider.System,GetLastActivity,ApiLog.Write,
			GetUserNumSignedIn,EndOfFormerUser);
		///<summary>How the user signed in, as the log-on window or the start of the program said (NoteSignIn); null when nobody said it.</summary>
		private static Tuple<long,ApiAuthMethod>? _tupleSignedInWith;
		///<summary>RD-9: the API is to write the log-on line with the next session, as this program has no database to write it into (AccessLog.SignInOrOut).</summary>
		private static volatile bool _isSignInLineDue;

		///<summary>Tests only: the transport, in place of this computer's address and certificate.</summary>
		public static ApiTransport? TransportOverride { get; set; }

		///<summary>The ETags read in this sign-in's session; cleared when it ends.</summary>
		public static ApiETags ETags { get; }=new ApiETags();
		///<summary>Fail fast after the API did not answer (MAINT-API-1), for every routed area of this workstation; the transport notes every call's
		///answer or its absence, and a background getHealth finds the API again (PERF-FIX, docs/specs/performance-fixes.md, 2.1).</summary>
		public static ApiFailFast FailFast { get; }=new ApiFailFast(TimeProvider.System);
		///<summary>PARITY-WEB: what this program has asked, for Diagnostics.</summary>
		public static ApiRequestLog RequestLog { get; }=new ApiRequestLog();
		///<summary>READS-RD9: the server's time, from every answer and from the event stream. ServerNow gives it to the program.</summary>
		public static ApiServerClock ServerClock { get; }=new ApiServerClock(TimeProvider.System);
		///<summary>PERF-FIX (docs/specs/performance-fixes.md, 2.4): the recall syncs that follow the program's writes, run in the background in the
		///sign-in they were asked in; EndSession lets them finish first.</summary>
		public static RecallSyncQueue RecallSyncs { get; }=new RecallSyncQueue(ApiRecalls.RunQueuedSync,GetGenerationSignIn);
		///<summary>PRINT-LOG (docs/port-notes/PRINT-LOG.md): the lines of what was printed that are not sent yet.</summary>
		public static SecurityArea.PrintLogQueue PrintLogs { get; }=new SecurityArea.PrintLogQueue(SecurityArea.PrintLogQueue.Send,GetGenerationSignIn,TimeProvider.System);
		///<summary>READS-SETUP: the other lines of the audit trail that no save has. Nothing in this build.</summary>
		public static SecurityArea.AuditTrailLines AuditLines { get; }=new SecurityArea.AuditTrailLines(new SecurityArea.PrintLogQueue(SecurityArea.AuditTrailLines.Send,GetGenerationSignIn,TimeProvider.System,
			name:"AUDIT-LINES"));

		///<summary>Which sign-in this is: changes at each EndSession. A job that carries it (RecallSyncs) uses this sign-in's session only.</summary>
		public static long GetGenerationSignIn() {
			return _apiSignInSession.GetGenerationSignIn();
		}

		///<summary>Of the program, not of the thread that asks (Security.CurUser): no thread ends the session, or opens one, for somebody who isn't signed in.</summary>
		private static long GetUserNumSignedIn() {
			return Security.CurUserOfProgram?.UserNum??0;
		}

		///<summary>The session of a user who is no longer the one signed in: ended in the background, with what was kept of it.</summary>
		private static void EndOfFormerUser(ApiSession apiSession,ApiEventStream? apiEventStream) {
			ETags.Clear();
			ApiLists.ForgetUser();
			Clinical.ErxKeys.Forget();
			System.Threading.Tasks.Task.Run(() => {
				ApiLists.ClearCachesOfUser();//not here: this runs under the sign-in's lock, and a thread that reads one of these caches may be waiting for that
				apiEventStream?.Dispose();
				apiSession.SignOut();//never throws
			});
		}

		///<summary>3.13: the user's last input in the program (key press or mouse move in any of its windows), MinValue before any.</summary>
		private static DateTimeOffset GetLastActivity() {
			DateTime dateTimeLastActivity=Security.DateTimeLastActivity;
			if(dateTimeLastActivity.Year<2) {
				return DateTimeOffset.MinValue;
			}
			return new DateTimeOffset(DateTime.SpecifyKind(dateTimeLastActivity,DateTimeKind.Local));
		}

		///<summary>For ApiRouting.IsRouted: opens this sign-in's session when it is not open (GetSession's exceptions), then what the server serves.
		///</summary>
		public static SystemCapabilities? GetCapabilitiesOpening() {
			GetSession();
			return GetCapabilities();
		}

		///<summary>The configured address for a message, or "" when none is set or it cannot be read.</summary>
		public static string GetAddressText() {
			try {
				return GetAddress()?.ToString()??"";
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("The OpenPMS API address could not be read for a message: "+ex.GetType().Name);
				return "";
			}
		}

		///<summary>The configured address, or null when the API is off (no element, an empty one, or one that is not an address, which is logged).</summary>
		public static ApiAddress? GetAddress() {
			lock(_lock) {
				if(!_isAddressRead) {
					_apiAddress=ReadAddressFromProgramFolder();
					_isAddressRead=true;
				}
				return _apiAddress;
			}
		}

		private static ApiAddress? ReadAddressFromProgramFolder() {
			string path=ODFileUtils.CombinePaths(System.Windows.Forms.Application.StartupPath,ProgramNames.ConfigFileName);
			string text;
			try {
				text=ApiConnectionConfig.ReadAddressFromFile(path);
			}
			catch(Exception ex) when(ex is XmlException || ex is IOException || ex is UnauthorizedAccessException) {
				ApiLog.Write("The OpenPMS API address could not be read from "+ProgramNames.ConfigFileName+": "+ex.Message);
				return null;
			}
			if(text=="") {
				return null;
			}
			ApiAddress? apiAddress=ApiAddress.TryParse(text,out string problem);
			if(apiAddress==null) {
				ApiLog.Write("The OpenPMS API address in "+ProgramNames.ConfigFileName+" is not used: "+problem);
			}
			return apiAddress;
		}

		///<summary>The signed-in user's session, opened on first use. Throws ApiConfigurationException (no address, no user, no certificate or CA),
		///ApiException (the API refused or is down), and ApiException 401 once this sign-in's session has ended: ApiSession.MessageEnded when the API
		///ended it early (final for the sign-in: a revocation is never undone), ApiSession.MessageTimedOut when it timed out (its 12 hours, or idle)
		///and the user has not used the program since; at the user's next activity a new session is opened for the same sign-in (3.13).</summary>
		public static ApiSession GetSession() {
			return _apiSignInSession.GetSession(_asyncLocalGenerationSignIn.Value);
		}

		///<summary>The sign-in whose work runs here (RunInSignIn); null: whoever is signed in when the session is asked for.</summary>
		private static readonly AsyncLocal<long?> _asyncLocalGenerationSignIn=new AsyncLocal<long?>();

		///<summary>Runs work that was asked for in the sign-in generationSignIn (GetGenerationSignIn) and may run later: every GetSession in it is that sign-in's. Once it has ended, the work gets the ApiException
		///signed_out, and never the session of whoever is signed in by then.</summary>
		public static void RunInSignIn(long generationSignIn,Action action) {
			long? generationWas=_asyncLocalGenerationSignIn.Value;
			_asyncLocalGenerationSignIn.Value=generationSignIn;
			try {
				action();
			}
			finally {
				_asyncLocalGenerationSignIn.Value=generationWas;
			}
		}

		///<summary>PERF-FIX: GetSession for work asked in the sign-in generationSignIn (GetGenerationSignIn): once that sign-in has ended it throws
		///ApiException signed_out and never opens a session for whoever is signed in now.</summary>
		public static ApiSession GetSession(long generationSignIn) {
			return _apiSignInSession.GetSession(generationSignIn);
		}

		///<summary>READS-L5: GetSession for whoever awaits (ScreenLoader's funcLoad, a window's async method): opened in the background, so no window waits for a sign-in or an API that is
		///down. The same exceptions, with the task.</summary>
		public static System.Threading.Tasks.Task<ApiSession> GetSessionAsync(System.Threading.CancellationToken cancellationToken=default) {
			return _apiSignInSession.GetSessionAsync(null,cancellationToken);
		}

		///<summary>For what the computer says by its certificate alone, whoever is signed in and also when nobody is (its heartbeat). Throws ApiConfigurationException when no
		///address is set or this computer has no certificate.</summary>
		public static ApiTransport GetTransport() {
			lock(_lock) {
				return TransportOverride??GetTransport(GetAddress()??throw new ApiConfigurationException(MESSAGE_NO_ADDRESS));
			}
		}

		///<summary>Under _lock.</summary>
		private static ApiTransport GetTransport(ApiAddress apiAddress) {
			if(_apiTransport==null) {
				_apiTransport=ApiHttp.CreateTransportForThisComputer(apiAddress,TimeProvider.System,FailFast,ServerClock);
				FailFast.SetRecheck(ApiFailFast.MakeHealthCheck(_apiTransport));//PERF-FIX: the background recheck while the API does not answer
			}
			return _apiTransport;
		}

		private const string MESSAGE_NO_ADDRESS="No OpenPMS API address is set on this computer (the connection settings tool, OpenPMS API).";

		///<summary>A session of its own for the user signed in now, for work that has to end what it began after the user signed out (the lease of the predeterminations'
		///catch-up). Whoever opens it signs it out. Throws ApiException.</summary>
		public static ApiSession OpenApart() {
			return OpenForUserSignedIn();
		}

		///<summary>MA-ROUTE-SECURITY: a new session for the signed-in user, whom the program has just checked again as apiAuthMethod says; it takes the place of the open one, which is ended in the
		///background. Throws ApiException, with the open one still in its place.</summary>
		public static ApiSession OpenAgain(ApiAuthMethod apiAuthMethod) {
			ApiSession apiSession=_apiSignInSession.OpenAgain(() => OpenForUserSignedIn(apiAuthMethod),out ApiSession? apiSessionFormer);
			if(apiSessionFormer!=null && apiSessionFormer.IsOpen) {
				System.Threading.Tasks.Task.Run(async () => {
					await System.Threading.Tasks.Task.Delay(FORMER_SESSION_ENDS_AFTER).ConfigureAwait(false);//for the calls that are under way in it
					apiSessionFormer.Revoke();//nothing when the API ended it with the new password
				});
			}
			return apiSession;
		}

		private static readonly TimeSpan FORMER_SESSION_ENDS_AFTER=TimeSpan.FromSeconds(30);

		private static ApiSession OpenForUserSignedIn() {
			return OpenForUserSignedIn(null);
		}

		///<summary>Opens a session for the user signed in now (ApiSignInSession calls it outside its lock): the address, the user and the transport
		///read under this class's lock, then createAuthSession. apiAuthMethod: null for how the program signed the user in.</summary>
		private static ApiSession OpenForUserSignedIn(ApiAuthMethod? apiAuthMethod) {
			ApiTransport apiTransport;
			Userod? userod;
			lock(_lock) {
				ApiAddress? apiAddress=TransportOverride!=null ? null : GetAddress()??throw new ApiConfigurationException(MESSAGE_NO_ADDRESS);
				userod=Security.CurUserOfProgram;
				if(userod==null || userod.UserNum<=0) {
					throw new ApiConfigurationException("No user is signed in.");
				}
				apiTransport=TransportOverride??GetTransport(apiAddress!);
			}
			bool isSignInLogged=_isSignInLineDue;
			ApiSession apiSession=ApiSession.Open(apiTransport,TimeProvider.System,userod.UserNum,apiAuthMethod??GetAuthMethod(userod),ODEnvironment.MachineName,GetClinicNum(),
				Security.GetComplexComputerName(),withCapabilities:ApiRouting.IsReadOn(),isSignInLogged:isSignInLogged);
			if(isSignInLogged) {
				_isSignInLineDue=false;//a later session of the same sign-in is no log-on
			}
			return apiSession;
		}

		///<summary>The capabilities read when this sign-in's session opened, while it is open; null when the API is off, no session was opened (API-0b
		///routes no area, so nothing opens one at sign-in yet), it has ended, or they could not be read. Never sends anything.</summary>
		public static SystemCapabilities? GetCapabilities() {
			return _apiSignInSession.GetCapabilities();
		}

		///<summary>The capabilities as the server says them now: what it does by itself can change while the program is open, which keeps what it read at its sign-in (GetCapabilities). Throws GetSession's exceptions, and
		///ApiException when no answer came.</summary>
		public static SystemCapabilities AskCapabilities() {
			return GetSession().Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
		}

		///<summary>The saves of this sign-in that got no answer; null when no session was opened. Never sends anything: a window that closes while the API is not there asks for them.</summary>
		public static Rows.ApiKeptSaves? GetKeptSaves() {
			return _apiSignInSession.GetKeptSaves();
		}

		///<summary>The practice's time as this sign-in's session read it (PracticeClock asks for it), null when it is not known. Never sends anything.</summary>
		public static ApiPracticeTime? GetPracticeTime() {
			return _apiSignInSession.GetPracticeTime();
		}

		///<summary>API-EVENTS (docs/specs/clearinghouse-followups.md, section 7): the sign-in's event stream, made (not started) once this sign-in's
		///session is open and its capabilities list streamEvents; null otherwise. The sign-in's, ended with it (EndSession); API-RECONNECT (3.13): it
		///opens through the sign-in's current session, so after a reopen it connects again by itself. Never sends anything.
		///READS-L5: while this build reads through the API it is there as soon as somebody is signed in, whatever the API answers: no area is read from a server without it (ApiRouting.GetReadOperationIds).
		///</summary>
		public static ApiEventStream? GetEvents() {
			if(ApiRouting.IsReadOn()) {
				return TransportOverride==null && GetAddress()==null ? null : _apiSignInSession.GetEventsBeforeSession(generation => MakeEvents(isPosition:true,
					async (apiEventStreamRequest,cancellationToken) => {
						if(_programGate is ProgramGate programGate) {
							await programGate.PassAsync(isUserAway:!apiEventStreamRequest.IsBackground,isFirst:apiEventStreamRequest.LastEventId=="",cancellationToken).ConfigureAwait(false);
						}
						ApiSession apiSession=await _apiSignInSession.GetSessionAsync(generation,cancellationToken).ConfigureAwait(false);
						return await apiSession.OpenEventsAsync(apiEventStreamRequest,cancellationToken).ConfigureAwait(false);
					}));
			}
			return _apiSignInSession.GetEvents(generation => MakeEvents(ApiEventStream.IsPositionServed(GetCapabilities()),
				(apiEventStreamRequest,cancellationToken) => GetSession(generation).OpenEventsAsync(apiEventStreamRequest,cancellationToken)));
		}

		private static ApiEventStream MakeEvents(bool isPosition,Func<ApiEventStreamRequest,System.Threading.CancellationToken,System.Threading.Tasks.Task<ApiEventConnection>> funcOpen) {
			ApiEventStream apiEventStream=new ApiEventStream(funcOpen,TimeProvider.System,isPosition,apiServerClock:ServerClock);
			ApiLists.FollowIfOn(apiEventStream,GetUserNumSignedIn,TimeProvider.System);
			return apiEventStream;
		}

		///<summary>At a sign-in, before anything is asked of the API: how the user showed who they are.</summary>
		public static void NoteSignIn(Userod userod,ApiAuthMethod apiAuthMethod) {
			_tupleSignedInWith=Tuple.Create(userod.UserNum,apiAuthMethod);
			_isSignInLineDue=StartWithoutDatabase.IsOn;
		}

		///<summary>READS-L5: the main window's (ProgramGate.ForThisProgram), while this build reads through the API: asked before the event stream is opened. Null: no question, as in a test.</summary>
		public static ProgramGate? ProgramGateCur {
			get => _programGate;
			set => _programGate=value;
		}
		private static volatile ProgramGate? _programGate;

		///<summary>READS-L5: whether this program opened the session.</summary>
		public static bool IsSessionOfThisProgram(long sessionNum) {
			return _apiSignInSession.HasOpened(sessionNum);
		}

		///<summary>READS-L5: as soon as Security.CurUser is the user who signs in and NoteSignIn said how: opens the session in the background, for the stream, the lists and the first screen, which all
		///await the same one. Nothing while this build reads nothing through the API. Never waits and never throws; whoever needs the session gets the reason why there is none.</summary>
		public static void OpenSessionSoon() {
			if(!ApiRouting.IsReadOn() || (TransportOverride==null && GetAddress()==null)) {
				return;
			}
			_apiSignInSession.GetSessionAsync(null,System.Threading.CancellationToken.None);//its exception is looked at there
			ApiLists.LoadForUserSoon();
		}

		///<summary>How the program signed the user in, as NoteSignIn has it. Where nobody noted it: the Windows sign-in when domain log-in is on and the user has a domain account, else its own.
		///</summary>
		public static ApiAuthMethod GetAuthMethod(Userod userod) {
			Tuple<long,ApiAuthMethod>? tupleSignedInWith=_tupleSignedInWith;
			if(tupleSignedInWith!=null && tupleSignedInWith.Item1==userod.UserNum) {
				return tupleSignedInWith.Item2;
			}
			if(ApiRouting.IsReadOn()) {
				return ApiAuthMethod.Password;//the preference is a list of the API's, and this is asked to open its session; every sign-in with a Windows account is noted
			}
			bool isDomain=false;
			try {
				isDomain=PrefC.GetBool(PrefName.DomainLoginEnabled) && DomainLogin.IsLinked(userod.DomainUser);
			}
			catch(Exception ex) when(!(ex is ColumnNotKnownException)) {//a user of the lists in memory: whoever signs somebody in notes how
				ex.DoNothing();
			}
			return isDomain ? ApiAuthMethod.OperatingSystem : ApiAuthMethod.Password;
		}

		///<summary>The clinic the program works in, when clinics are on; null otherwise, before the sign-in is done (the clinic is still the former user's, or none), and for a user who is restricted to clinics and has none: such a user works in no clinic, and a session that
		///named their default one would be refused.</summary>
		public static long? GetClinicNum() {
			long clinicNum=0;
			Userod? userod=Security.CurUserOfProgram;
			if(ApiRouting.IsReadOn()) {//the lists come through the session that this is asked for
				clinicNum=Clinics.GetClinicNumChosen(userod);
				return clinicNum>0 ? (long?)clinicNum : null;
			}
			ODException.SwallowAnyException(() => clinicNum=PrefC.HasClinicsEnabled && !IsRestrictedWithoutClinic(userod) ? Clinics.GetClinicNumOf(userod) : 0);
			return clinicNum>0 ? (long?)clinicNum : null;
		}

		private static bool IsRestrictedWithoutClinic(Userod? userod) {
			return userod!=null && userod.ClinicIsRestricted && Clinics.GetForUserod(userod).Count==0;
		}

		///<summary>Ends the signed-in user's session, if one is open (log off, user switch, exit): lets the queued recall syncs finish (RecallSyncs,
		///capped), then signs out within ApiSession.SignOutTimeout, forgets the tokens and the ETags whatever the answer. Never throws; does nothing
		///more when no session was opened.</summary>
		public static void EndSession() {
			_tupleSignedInWith=null;
			SecurityArea.UserSettings.EndSignIn();//MA-ROUTE-SECURITY: the user's own settings that are not sent yet; never throws
			//PERF-FIX (2.4): the sign-in's queued recall syncs run in its session first, at most a call's time limit (at once with the API failing).
			try {
				ApiWaitLimit.Wait(RecallSyncQueue.EndSignInLimit,x => RecallSyncs.EndSignIn(x));
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("The queued recall syncs could not be finished before the sign-in ended: "+ex.GetType().Name);
			}
			//Both queues at once, and at a log-off with a wait of their own beside its limit: a line that is not sent now is lost.
			TimeSpan timeSpanLines=ApiWaitLimit.IsHeld ? ApiWaitLimit.OfLines : SecurityArea.PrintLogQueue.EndSignInLimit;
			System.Threading.Tasks.Task taskPrintLogs=System.Threading.Tasks.Task.Run(() => PrintLogs.EndSignIn(timeSpanLines));
			AuditLines.EndSignIn(timeSpanLines);
			taskPrintLogs.Wait();//neither throws
			ApiSession? apiSession=_apiSignInSession.EndSignIn(out ApiEventStream? apiEventStream);
			apiEventStream?.Dispose();//API-EVENTS: the stream ends before its session (never waits)
			ETags.Clear();
			ApiLists.ForgetUser();
			Clinical.ErxKeys.Forget();
			ApiLists.ClearCachesOfUser();
			if(apiSession==null) {
				return;
			}
			try {
				if(!apiSession.SignOut()) {
					ApiLog.Write("The OpenPMS API session could not be signed out; the API ends it by inactivity.");
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("The OpenPMS API session could not be signed out: "+ex.GetType().Name);
			}
		}
	}

	///<summary>Help > About's read-only summary of the OpenPMS API (3.9): what the server serves, from the capabilities read when the session opened.
	///No window: FormAbout shows the lines; nothing when the API is off or no session is open.</summary>
	public static class ApiAboutSummary {
		public const string Title="OpenPMS API";
		public const string LineNoAreas="Areas of this version that use the API: none yet.";

		///<summary>The lines for this sign-in's session (ApiConnection.GetCapabilities): empty when there is none. Never sends anything.</summary>
		public static List<string> GetLinesForThisSession() {
			return GetLines(ApiConnection.GetCapabilities());
		}

		///<summary>The lines for the capabilities: the implementation and its version, the specification's version, the practice's time zone, and the
		///areas of this build the server serves. Every text from the server is bounded and without control characters. Empty for null.</summary>
		public static List<string> GetLines(SystemCapabilities? systemCapabilities) {
			List<string> listLines=new List<string>();
			if(systemCapabilities==null) {
				return listLines;
			}
			listLines.Add("Server: "+ApiTransport.CleanText(systemCapabilities.Implementation,100)+" "+ApiTransport.CleanText(systemCapabilities.Version,50));
			listLines.Add("Specification version: "+ApiTransport.CleanText(systemCapabilities.ApiVersion,20));
			listLines.Add("Practice time zone: "+ApiTransport.CleanText(systemCapabilities.TimeZone,64));
			if(ApiRouting.AreasInThisBuild.Count==0) {
				listLines.Add(LineNoAreas);
			}
			else {
				List<ApiArea> listAreasServed=ApiRouting.GetAreasServed(systemCapabilities);
				listLines.Add("Areas of this version that use the API: "+(listAreasServed.Count==0 ? "none served" : string.Join(", ",listAreasServed))+".");
			}
			return listLines;
		}
	}
}
