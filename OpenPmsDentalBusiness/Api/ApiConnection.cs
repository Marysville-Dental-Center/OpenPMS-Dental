// The process's OpenPMS API connection, Setup's Test, and saving the address through the connection settings tool. Package API-0
// (docs/specs/openpms-api-mode.md, sections 3.4, 3.5, 3.9 and 3.11).
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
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
		public const string MessageSignedOut="The user signed out while the OpenPMS API session was being opened.";
		///<summary>Counts the sign-ins' ends (EndSession), so a session opened outside the lock for a user who has since logged off is not kept.</summary>
		private static long _generationSignIn;

		///<summary>The ETags read in this sign-in's session; cleared when it ends.</summary>
		public static ApiETags ETags { get; }=new ApiETags();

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
			ApiTransport apiTransport;
			Userod? userod;
			long generation;
			lock(_lock) {
				if(_apiSession!=null) {
					if(!_apiSession.IsOpen) {
						throw new ApiException(ApiOperations.CreateAuthSession.OperationId,401,"session_ended","",ApiSession.MessageEnded);
					}
					return _apiSession;
				}
				ApiAddress apiAddress=GetAddress()??throw new ApiConfigurationException("No OpenPMS API address is set on this computer (Setup, OpenPMS API).");
				userod=Security.CurUser;
				if(userod==null || userod.UserNum<=0) {
					throw new ApiConfigurationException("No user is signed in.");
				}
				if(_apiTransport==null) {
					_apiTransport=ApiHttp.CreateTransportForThisComputer(apiAddress,TimeProvider.System);
				}
				apiTransport=_apiTransport;
				generation=_generationSignIn;
			}
			//API-2 (3.7.1): opened outside the lock, because opening is network I/O (up to the time-out against a server that is down) and log off
			//takes the lock on the UI thread. The sign-in generation says whether the user is still the one this session was opened for.
			ApiSession apiSessionOpened=ApiSession.Open(apiTransport,TimeProvider.System,userod.UserNum,GetAuthMethod(userod),ODEnvironment.MachineName,
				GetClinicNum());
			ApiSession? apiSessionKept=null;
			lock(_lock) {
				if(generation==_generationSignIn) {
					if(_apiSession==null) {
						_apiSession=apiSessionOpened;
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

		///<summary>Ends the signed-in user's session, if one is open (log off, user switch, exit): signs out within ApiSession.SignOutTimeout, forgets
		///the tokens and the ETags whatever the answer. Never throws; does nothing when no session was opened.</summary>
		public static void EndSession() {
			ApiSession? apiSession;
			lock(_lock) {
				apiSession=_apiSession;
				_apiSession=null;
				_generationSignIn++;
			}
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

	///<summary>What Setup's Test found (3.9): whether it worked, the lines to show, and the server's details (bounded, control characters removed).
	///</summary>
	public sealed class ApiSetupTestResult {
		public bool IsOk { get; set; }
		public List<string> ListLines { get; }=new List<string>();
		public string Implementation { get; set; }="";
		public string Version { get; set; }="";
		public string ApiVersion { get; set; }="";
		public string TimeZone { get; set; }="";
		public List<ApiArea> ListAreasServed { get; }=new List<ApiArea>();

		public string GetText() {
			return string.Join(Environment.NewLine,ListLines);
		}
	}

	///<summary>Setup's Test (3.9), with no window: the address as typed, a transport of its own (disposed after), GET /health, a session for the signed-in
	///user, GET /capabilities, and the end of that session by revokeAuthSession (no log-off entry). Synchronous: the window runs it on a background
	///thread.</summary>
	public static class ApiSetupTester {
		public const string LineNoAreas="Areas this version of Open PMS sends to the API: none. This version has no area that uses the API yet.";

		///<summary>funcCreateTransport makes the transport for the address (ApiHttp.CreateTransportForThisComputer in the program; the tests pass their
		///own). Never throws an ApiException: every failure is a line of the result.</summary>
		public static ApiSetupTestResult Test(string? addressText,long userNum,ApiAuthMethod apiAuthMethod,string sessionName,long? clinicNum,
			Func<ApiAddress,ApiTransport> funcCreateTransport,TimeProvider timeProvider)
		{
			ApiSetupTestResult apiSetupTestResult=new ApiSetupTestResult();
			ApiAddress? apiAddress=ApiAddress.TryParse(addressText,out string problem);
			if(apiAddress==null) {
				apiSetupTestResult.ListLines.Add(problem);
				return apiSetupTestResult;
			}
			ApiTransport apiTransport;
			try {
				apiTransport=funcCreateTransport(apiAddress);
			}
			catch(ApiConfigurationException ex) {
				apiSetupTestResult.ListLines.Add(ex.Message);
				return apiSetupTestResult;
			}
			using(apiTransport) {
				try {
					RunSteps(apiSetupTestResult,apiTransport,userNum,apiAuthMethod,sessionName,clinicNum,timeProvider);
				}
				catch(ApiException ex) {
					apiSetupTestResult.IsOk=false;
					apiSetupTestResult.ListLines.Add(ex.Message);
				}
			}
			return apiSetupTestResult;
		}

		private static void RunSteps(ApiSetupTestResult apiSetupTestResult,ApiTransport apiTransport,long userNum,ApiAuthMethod apiAuthMethod,
			string sessionName,long? clinicNum,TimeProvider timeProvider)
		{
			ApiCall apiCallHealth=new ApiCall(ApiOperations.GetHealth) { StatusesAsAnswer=new[] { 503 } };
			ApiResponse<SystemHealth> apiResponseHealth=apiTransport.Send<SystemHealth>(apiCallHealth);
			apiSetupTestResult.ListLines.Add("Connected to "+apiTransport.Address+" (TLS 1.3; this computer's certificate and the server's were accepted).");
			if(apiResponseHealth.Status==503) {
				List<string> listDown=apiResponseHealth.Value!.Dependencies.Where(x => x.Status!="Ok")
					.Select(x => ApiTransport.CleanText(x.Name,40)+" ("+ApiTransport.CleanText(x.Status,20)+")").ToList();
				apiSetupTestResult.ListLines.Add("The API is up, but something it needs is not: "+string.Join(", ",listDown)+".");
			}
			ApiSession apiSession=ApiSession.Open(apiTransport,timeProvider,userNum,apiAuthMethod,sessionName,clinicNum);
			try {
				SystemCapabilities systemCapabilities=apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
				apiSetupTestResult.Implementation=ApiTransport.CleanText(systemCapabilities.Implementation,100);
				apiSetupTestResult.Version=ApiTransport.CleanText(systemCapabilities.Version,50);
				apiSetupTestResult.ApiVersion=ApiTransport.CleanText(systemCapabilities.ApiVersion,20);
				apiSetupTestResult.TimeZone=ApiTransport.CleanText(systemCapabilities.TimeZone,64);
				apiSetupTestResult.ListLines.Add("Server: "+apiSetupTestResult.Implementation+" "+apiSetupTestResult.Version
					+", specification version "+apiSetupTestResult.ApiVersion+".");
				apiSetupTestResult.ListLines.Add("Practice time zone: "+apiSetupTestResult.TimeZone+".");
				apiSetupTestResult.ListAreasServed.AddRange(ApiRouting.GetAreasServed(systemCapabilities));
				if(ApiRouting.AreasInThisBuild.Count==0) {
					apiSetupTestResult.ListLines.Add(LineNoAreas);
				}
				else {
					apiSetupTestResult.ListLines.Add("Areas the server serves: "+(apiSetupTestResult.ListAreasServed.Count==0 ? "none"
						: string.Join(", ",apiSetupTestResult.ListAreasServed))+".");
				}
				if(!ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion)) {
					apiSetupTestResult.ListLines.Add("This version of Open PMS uses version 1 of the specification; the server implements another.");
					return;
				}
				apiSetupTestResult.IsOk=true;
			}
			finally {
				apiSession.Revoke();
			}
		}
	}

	///<summary>Saves the address (3.4): through the connection settings tool, as an administrator (/silent /apiaddress=, or /silent /apioff), because
	///the program never rewrites the file of an installed program; a Debug build writes the file itself, as it does its database connection.</summary>
	public static class ApiAddressSaver {
		///<summary>The Windows error of a cancelled prompt for administrator rights.</summary>
		public const int ErrorCancelled=1223;

		///<summary>The tool's switches for address ("" turns the API off). No /log: the elevated tool would append to a path a user chose.</summary>
		public static string GetArguments(string address) {
			if(string.IsNullOrWhiteSpace(address)) {
				return "/silent /apioff";
			}
			return "/silent /apiaddress="+ApiConnectionConfig.Normalize(address);
		}

		///<summary>How the program starts the tool: by its full path in the program folder, through the shell, as an administrator (runas).</summary>
		public static ProcessStartInfo GetStartInfo(string programFolder,string address) {
			ProcessStartInfo processStartInfo=new ProcessStartInfo(Path.Combine(programFolder,ProgramNames.DbSettingsExeFileName),GetArguments(address));
			processStartInfo.UseShellExecute=true;
			processStartInfo.Verb="runas";
			processStartInfo.WorkingDirectory=programFolder;
			return processStartInfo;
		}

		///<summary>The message for the tool's exit code (DbSettingsRunner.EXIT_*).</summary>
		public static string GetResultMessage(int exitCode,string address) {
			switch(exitCode) {
				case 0:
					return string.IsNullOrWhiteSpace(address) ? "The OpenPMS API is turned off on this computer. Start Open PMS again for it to take effect."
						: "Saved the OpenPMS API address "+ApiConnectionConfig.Normalize(address)+". Start Open PMS again for it to take effect.";
				case 1:
				case 2:
					return "The connection settings tool refused the address.";
				case 3:
					return "The connection settings tool could not write "+ProgramNames.ConfigFileName+".";
				default:
					return "The connection settings tool ended with code "+exitCode+"; nothing may have been saved.";
			}
		}

		///<summary>Saves the address and returns the message for the user; isSaved says whether it was saved. Waits for the tool: the window calls it on
		///a background thread. funcRunTool runs the tool and returns its exit code (the tests pass their own); a cancelled prompt is a Win32Exception
		///with ErrorCancelled.</summary>
		public static string Save(string address,string programFolder,Func<ProcessStartInfo,int>? funcRunTool,out bool isSaved) {
			isSaved=false;
			if(!string.IsNullOrWhiteSpace(address)) {
				string problem=ApiConnectionConfig.GetAddressProblem(address,out _,out _);
				if(problem!="") {
					return problem;
				}
			}
			if(funcRunTool==null && ODBuild.IsDebug()) {
				try {
					ApiConnectionConfig.SaveAddress(Path.Combine(programFolder,ProgramNames.ConfigFileName),address);
				}
				catch(Exception ex) when(ex is XmlException || ex is IOException || ex is UnauthorizedAccessException) {
					return ProgramNames.ConfigFileName+" could not be written: "+ex.Message;
				}
				isSaved=true;
				return GetResultMessage(0,address);
			}
			Func<ProcessStartInfo,int> funcRun=funcRunTool??RunTool;
			int exitCode;
			try {
				exitCode=funcRun(GetStartInfo(programFolder,address));
			}
			catch(Win32Exception ex) when(ex.NativeErrorCode==ErrorCancelled) {
				return "Nothing was saved: saving the address needs administrator rights on this computer, and the prompt was cancelled.";
			}
			catch(Win32Exception ex) {
				ApiLog.Write("The connection settings tool could not be started: "+ex.Message);
				return "The connection settings tool ("+ProgramNames.DbSettingsExeFileName+") could not be started: "+ex.Message;
			}
			isSaved=exitCode==0;
			return GetResultMessage(exitCode,address);
		}

		private static int RunTool(ProcessStartInfo processStartInfo) {
			using Process? process=ODFileUtils.ProcessStart(processStartInfo);
			if(process==null) {
				return -1;
			}
			process.WaitForExit();
			return process.ExitCode;
		}
	}

	///<summary>This computer's client certificate as Setup shows it: the SHA-256 fingerprint the API registers (lower-case hex), or "" with the reason.
	///</summary>
	public static class ApiCertificateInfo {
		public static string GetSha256(string? thumbprint,out string problem) {
			problem="";
			try {
				using X509Certificate2 x509Certificate2=ApiClientCertificate.FindInLocalMachine(thumbprint);
				return GetSha256(x509Certificate2);
			}
			catch(ApiConfigurationException ex) {
				problem=ex.Message;
				return "";
			}
			catch(CryptographicException ex) {
				problem="This computer's certificate store cannot be read: "+ex.Message;
				return "";
			}
		}

		public static string GetSha256(X509Certificate2 x509Certificate2) {
			byte[] arrayHash=SHA256.HashData(x509Certificate2.RawData);
			return Convert.ToHexString(arrayHash).ToLowerInvariant();
		}
	}
}
