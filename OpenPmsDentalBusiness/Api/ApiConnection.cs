// The process's OpenPMS API connection, and what Help > About shows of it. Package API-0 (docs/specs/openpms-api-mode.md, sections 3.4, 3.5 and
// 3.11); API-0b (section 3.9) moved Setup's Test and the saving of the address to the connection settings tool and added the About summary.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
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
		private static ApiSession? _apiSession;
		///<summary>What the server serves, read when the session opened (GET /capabilities); null when it could not be read.</summary>
		private static SystemCapabilities? _systemCapabilities;
		///<summary>API-EVENTS: this sign-in's event stream (GetEvents), ended with the session.</summary>
		private static ApiEventStream? _apiEventStream;
		public const string MessageSignedOut="The user signed out while the OpenPMS API session was being opened.";
		///<summary>Counts the sign-ins' ends (EndSession), so a session opened outside the lock for a user who has since logged off is not kept.</summary>
		private static long _generationSignIn;

		///<summary>The ETags read in this sign-in's session; cleared when it ends.</summary>
		public static ApiETags ETags { get; }=new ApiETags();
		///<summary>Fail fast after the API did not answer (MAINT-API-1), for every routed area of this workstation; the transport notes every call's
		///answer or its absence, and a background getHealth finds the API again (PERF-FIX, docs/specs/performance-fixes.md, 2.1).</summary>
		public static ApiFailFast FailFast { get; }=new ApiFailFast(TimeProvider.System);
		///<summary>PERF-FIX (docs/specs/performance-fixes.md, 2.4): the recall syncs that follow the program's writes, run in the background in the
		///sign-in they were asked in; EndSession lets them finish first.</summary>
		public static RecallSyncQueue RecallSyncs { get; }=new RecallSyncQueue(ApiRecalls.RunQueuedSync,GetGenerationSignIn);

		///<summary>Which sign-in this is: changes at each EndSession. A job that carries it (RecallSyncs) uses this sign-in's session only.</summary>
		public static long GetGenerationSignIn() {
			lock(_lock) {
				return _generationSignIn;
			}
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
		///ApiException (the API refused or is down), and ApiException with ApiSession.MessageEnded once this sign-in's session has ended: the program
		///never opens another for the same sign-in, which would undo a revocation (3.5).</summary>
		public static ApiSession GetSession() {
			return GetSessionOfSignIn(null);
		}

		///<summary>PERF-FIX: GetSession for work asked in the sign-in generationSignIn (GetGenerationSignIn): once that sign-in has ended it throws
		///ApiException signed_out and never opens a session for whoever is signed in now.</summary>
		public static ApiSession GetSession(long generationSignIn) {
			return GetSessionOfSignIn(generationSignIn);
		}

		private static ApiSession GetSessionOfSignIn(long? generationSignIn) {
			ApiTransport apiTransport;
			Userod? userod;
			long generation;
			lock(_lock) {
				if(generationSignIn!=null && generationSignIn.Value!=_generationSignIn) {
					throw new ApiException(ApiOperations.CreateAuthSession.OperationId,0,"signed_out","",MessageSignedOut);
				}
				if(_apiSession!=null) {
					if(!_apiSession.IsOpen) {
						throw new ApiException(ApiOperations.CreateAuthSession.OperationId,401,"session_ended","",ApiSession.MessageEnded);
					}
					return _apiSession;
				}
				ApiAddress apiAddress=GetAddress()??throw new ApiConfigurationException("No OpenPMS API address is set on this computer (the connection settings tool, OpenPMS API).");
				userod=Security.CurUser;
				if(userod==null || userod.UserNum<=0) {
					throw new ApiConfigurationException("No user is signed in.");
				}
				if(_apiTransport==null) {
					_apiTransport=ApiHttp.CreateTransportForThisComputer(apiAddress,TimeProvider.System,FailFast);
					FailFast.SetRecheck(ApiFailFast.MakeHealthCheck(_apiTransport));//PERF-FIX: the background recheck while the API does not answer
				}
				apiTransport=_apiTransport;
				generation=_generationSignIn;
			}
			//API-2 (3.7.1): opened outside the lock, because opening is network I/O (up to the time-out against a server that is down) and log off
			//takes the lock on the UI thread. The sign-in generation says whether the user is still the one this session was opened for.
			ApiSession apiSessionOpened=ApiSession.Open(apiTransport,TimeProvider.System,userod.UserNum,GetAuthMethod(userod),ODEnvironment.MachineName,
				GetClinicNum());
			//3.9: what the server serves, read once when the session opens, also outside the lock; null (logged) when it cannot be read.
			SystemCapabilities? systemCapabilities=ReadCapabilities(apiSessionOpened);
			ApiSession? apiSessionKept=null;
			lock(_lock) {
				if(generation==_generationSignIn) {
					if(_apiSession==null) {
						_apiSession=apiSessionOpened;
						_systemCapabilities=systemCapabilities;
						return apiSessionOpened;
					}
					apiSessionKept=_apiSession;//another thread opened one meanwhile: that one is kept
				}
			}
			try {
				apiSessionOpened.Revoke();
			}
			catch(ApiException ex) {
				ApiLog.Write("An extra OpenPMS API session could not be revoked; the API ends it by inactivity: "+ex.ToLogLine());
			}
			if(apiSessionKept==null) {
				throw new ApiException(ApiOperations.CreateAuthSession.OperationId,0,"signed_out","",MessageSignedOut);
			}
			return apiSessionKept;
		}

		///<summary>3.9: what the server serves, read once when the session opens; null (logged) when it cannot be read: the session still works.</summary>
		private static SystemCapabilities? ReadCapabilities(ApiSession apiSession) {
			try {
				return apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value;
			}
			catch(ApiException ex) {
				ApiLog.Write("The OpenPMS API's capabilities could not be read: "+ex.ToLogLine());
				return null;
			}
		}

		///<summary>The capabilities read when this sign-in's session opened, while it is open; null when the API is off, no session was opened (API-0b
		///routes no area, so nothing opens one at sign-in yet), it has ended, or they could not be read. Never sends anything.</summary>
		public static SystemCapabilities? GetCapabilities() {
			lock(_lock) {
				if(_apiSession==null || !_apiSession.IsOpen) {
					return null;
				}
				return _systemCapabilities;
			}
		}

		///<summary>API-EVENTS (docs/specs/clearinghouse-followups.md, section 7): the sign-in's event stream, made (not started) once this sign-in's
		///session is open and its capabilities list streamEvents; null otherwise. Kept beside the session it uses and ended with it (EndSession).
		///Never sends anything.</summary>
		public static ApiEventStream? GetEvents() {
			lock(_lock) {
				if(_apiSession==null || !_apiSession.IsOpen || !ApiEventStream.IsServed(_systemCapabilities)) {
					return null;
				}
				if(_apiEventStream==null) {
					ApiSession apiSession=_apiSession;
					_apiEventStream=new ApiEventStream(apiSession.OpenEventStreamAsync,TimeProvider.System);
				}
				return _apiEventStream;
			}
		}

		///<summary>How the program signed the user in: the Windows sign-in when domain log-in is on and the user has a domain account, else its own.
		///</summary>
		public static ApiAuthMethod GetAuthMethod(Userod userod) {
			bool isDomain=false;
			ODException.SwallowAnyException(() => isDomain=PrefC.GetBool(PrefName.DomainLoginEnabled) && !string.IsNullOrEmpty(userod.DomainUser));
			return isDomain ? ApiAuthMethod.OperatingSystem : ApiAuthMethod.Password;
		}

		///<summary>The clinic the program works in, when clinics are on; null otherwise.</summary>
		public static long? GetClinicNum() {
			long clinicNum=0;
			ODException.SwallowAnyException(() => clinicNum=PrefC.HasClinicsEnabled ? Clinics.ClinicNum : 0);
			return clinicNum>0 ? (long?)clinicNum : null;
		}

		///<summary>Ends the signed-in user's session, if one is open (log off, user switch, exit): lets the queued recall syncs finish (RecallSyncs,
		///capped), then signs out within ApiSession.SignOutTimeout, forgets the tokens and the ETags whatever the answer. Never throws; does nothing
		///more when no session was opened.</summary>
		public static void EndSession() {
			//PERF-FIX (2.4): the sign-in's queued recall syncs run in its session first, at most a call's time limit (at once with the API failing).
			try {
				RecallSyncs.EndSignIn(RecallSyncQueue.EndSignInLimit);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("The queued recall syncs could not be finished before the sign-in ended: "+ex.GetType().Name);
			}
			ApiSession? apiSession;
			ApiEventStream? apiEventStream;
			lock(_lock) {
				apiSession=_apiSession;
				_apiSession=null;
				_systemCapabilities=null;
				apiEventStream=_apiEventStream;
				_apiEventStream=null;
				_generationSignIn++;
			}
			apiEventStream?.Dispose();//API-EVENTS: the stream ends before its session (never waits)
			ETags.Clear();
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
