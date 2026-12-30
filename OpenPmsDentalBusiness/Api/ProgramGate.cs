// READS-L5 (docs/specs/api-reads.md, sections 9 and 15.2): what a program asks before it goes on: which release the practice runs and whether an update is under way (getProgramStatus, with this
// computer's certificate alone). It asks at its start, and before each time that its event stream is opened again: Windows woke, the API was away, the user is back. The rule is the program's own
// (RunningProgramCheck). Used only while this build reads through the API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using CodeBase;

namespace OpenPmsDentalBusiness.Api {
	///<summary>For one program. Any thread.</summary>
	public sealed class ProgramGate {
		public const string CODE_MUST_CLOSE="program_must_close";
		private readonly Func<CancellationToken,System.Threading.Tasks.Task<SystemProgramStatus>> _funcAsk;
		private readonly Func<SystemProgramStatus,RunningProgramCheck> _funcJudge;
		private readonly Action<RunningProgramCheck,bool> _actionMustClose;
		private readonly TimeProvider _timeProvider;
		private readonly Action<string> _actionLog;
		///<summary>An answer is new enough for the first stream of a sign-in that follows the program's start.</summary>
		private static readonly TimeSpan AgeMax=TimeSpan.FromMinutes(1);
		private readonly object _lock=new object();
		private long? _timestampPassed;
		private volatile SystemProgramStatus? _statusLast;
		private bool _isTold;

		///<summary>actionMustClose(why,isUserAway): this program may not go on; told once, on any thread. isUserAway: nobody was at work, so there is nothing to save.</summary>
		public ProgramGate(Func<CancellationToken,System.Threading.Tasks.Task<SystemProgramStatus>> funcAsk,Func<SystemProgramStatus,RunningProgramCheck> funcJudge,
			Action<RunningProgramCheck,bool> actionMustClose,TimeProvider timeProvider,Action<string> actionLog)
		{
			_funcAsk=funcAsk;
			_funcJudge=funcJudge;
			_actionMustClose=actionMustClose;
			_timeProvider=timeProvider;
			_actionLog=actionLog;
		}

		///<summary>The program's own: by this computer's certificate, whoever is signed in. funcGetSoftwareName: the program's name in the messages, asked for on any thread.</summary>
		public static ProgramGate ForThisProgram(Func<string> funcGetSoftwareName,Action<RunningProgramCheck,bool> actionMustClose) {
			return new ProgramGate(AskAsync,x => JudgeThisProgram(x,funcGetSoftwareName()),actionMustClose,TimeProvider.System,ApiLog.Write);
		}

		///<summary>The last answer, for whoever asks more of it (StartWithoutDatabase); null before the first.</summary>
		public SystemProgramStatus? StatusLast {
			get => _statusLast;
			private set => _statusLast=value;
		}

		///<summary>What this build is beside the published one, as PrefL.CheckProgramVersion asks the database.</summary>
		public static ReleaseDecision Decide(SystemProgramStatus systemProgramStatus,ReleaseIdentity releaseIdentityRunning,Func<string,bool> funcIsThisComputer) {
			ReleaseManifest? releaseManifest=ForkReleases.GetPublishedManifest(new ManifestOfStatus(systemProgramStatus.ReleaseManifest),out string error);
			string updateServerName=systemProgramStatus.UpdateServerName??"";
			return ForkReleases.Decide(releaseManifest,error,releaseIdentityRunning,ForkReleases.GetUpdateServerRole(updateServerName,funcIsThisComputer),isDebugBuild:false,updateServerName);
		}

		///<summary>Whether this program may go on. Throws ApiException when the API cannot say it.</summary>
		public async System.Threading.Tasks.Task<RunningProgramCheck> CheckAsync(CancellationToken cancellationToken) {
			SystemProgramStatus systemProgramStatus=await _funcAsk(cancellationToken).ConfigureAwait(false);
			RunningProgramCheck runningProgramCheck=_funcJudge(systemProgramStatus);
			StatusLast=systemProgramStatus;
			lock(_lock) {
				_timestampPassed=runningProgramCheck.CanGoOn ? _timeProvider.GetTimestamp() : (long?)null;
			}
			return runningProgramCheck;
		}

		///<summary>Before the event stream is opened: returns when this program may go on, else throws ApiException, so that the stream stays closed: with CODE_MUST_CLOSE when it may not, after
		///actionMustClose was told; any other when the API did not say it, and the stream asks again with its next attempt. isUserAway: the first stream of a sign-in, or the user is back. A build that
		///was only published takes the place of this one then, and not in the middle of somebody's work, as before (UPDATE-CHECK). isFirst: nothing was followed yet, so the answer of the start will do.
		///</summary>
		public async System.Threading.Tasks.Task PassAsync(bool isUserAway,bool isFirst,CancellationToken cancellationToken) {
			lock(_lock) {
				if(isFirst && _timestampPassed!=null && _timeProvider.GetElapsedTime(_timestampPassed.Value)<AgeMax) {
					return;
				}
			}
			RunningProgramCheck runningProgramCheck=await CheckAsync(cancellationToken).ConfigureAwait(false);
			if(runningProgramCheck.CanGoOn || (runningProgramCheck.IsNewBuildPublished && !isUserAway)) {
				return;
			}
			bool isTold;
			lock(_lock) {
				isTold=_isTold;
				_isTold=true;
			}
			if(!isTold) {
				_actionLog("This program may not go on: "+runningProgramCheck.Message.Replace("\r\n"," "));
				_actionMustClose(runningProgramCheck,isUserAway);
			}
			throw new ApiException(ApiOperations.GetProgramStatus.OperationId,0,CODE_MUST_CLOSE,"",runningProgramCheck.Message);
		}

		///<summary>UPDATE-CHECK, while somebody works: asks anew, and answers what Alerts say of a build that this computer would update to; "" for none. Stops nobody. Throws ApiException when
		///the API cannot say it.</summary>
		public async System.Threading.Tasks.Task<string> AskUpdateNoticeAsync(ReleaseIdentity releaseIdentityRunning,Func<string,bool> funcIsThisComputer,bool isDebugBuild,
			CancellationToken cancellationToken)
		{
			SystemProgramStatus systemProgramStatus=await _funcAsk(cancellationToken).ConfigureAwait(false);
			StatusLast=systemProgramStatus;
			RunningProgramFacts runningProgramFacts=GetFacts(systemProgramStatus,funcIsThisComputer);
			ReleaseIdentity? releaseIdentityPublished=ForkReleases.ParseProgramVersion(runningProgramFacts.State.ForkProgramVersion);
			return UpdateCheck.GetNotice(releaseIdentityPublished,() => runningProgramFacts.FuncGetManifest(releaseIdentityPublished!),releaseIdentityRunning,
				runningProgramFacts.FuncGetUpdateServerRole(),isDebugBuild);
		}

		private static async System.Threading.Tasks.Task<SystemProgramStatus> AskAsync(CancellationToken cancellationToken) {
			ApiTransport apiTransport=ApiConnection.TransportOverride??ApiConnection.GetTransport();
			ApiResponse<SystemProgramStatus> apiResponse=await apiTransport.SendAsync<SystemProgramStatus>(
				new ApiCall(ApiOperations.GetProgramStatus) { IsBackground=true,CancellationToken=cancellationToken }).ConfigureAwait(false);
			return apiResponse.Value!;
		}

		private static RunningProgramCheck JudgeThisProgram(SystemProgramStatus systemProgramStatus,string softwareName) {
			return RunningProgramCheck.Judge(GetFacts(systemProgramStatus,x => ODEnvironment.IdIsThisComputer(x.ToLower())),ODBuild.IsDebug() ? null : ForkReleases.GetRunningIdentity(),
				softwareName);
		}

		///<summary>The answer as the rule wants it. What the server has not stored is null there and here, as a preference that is missing.</summary>
		public static RunningProgramFacts GetFacts(SystemProgramStatus systemProgramStatus,Func<string,bool> funcIsThisComputer) {
			return new RunningProgramFacts {
				State=GetState(systemProgramStatus),
				FuncGetManifest=x => {
					ReleaseManifest releaseManifest=ForkReleases.GetPublishedManifest(new ManifestOfStatus(systemProgramStatus.ReleaseManifest),out string error);
					return ForkReleases.GetManifestOrMarker(releaseManifest,error,x);
				},
				FuncGetUpdateServerRole=() => ForkReleases.GetUpdateServerRole(systemProgramStatus.UpdateServerName??"",funcIsThisComputer),
				UpdateComputerName=systemProgramStatus.UpdateComputerName??"",
				FuncIsUpdateFailed=() => systemProgramStatus.IsUpdateFailed,
			};
		}

		public static ForkDbState GetState(SystemProgramStatus systemProgramStatus) {
			string? forkProgramVersion=null;
			if(systemProgramStatus.ReleaseVersion!=null && systemProgramStatus.BuildId!=null) {
				forkProgramVersion=ForkReleases.FormatProgramVersion(new ReleaseIdentity { ReleaseVersion=systemProgramStatus.ReleaseVersion,BuildId=systemProgramStatus.BuildId });
			}
			return new ForkDbState {
				DataBaseVersion=systemProgramStatus.DataBaseVersion,
				ProgramVersion=systemProgramStatus.ProgramVersion,
				ForkSchemaLevel=systemProgramStatus.SchemaLevel,
				ForkProgramVersion=forkProgramVersion,
				OdSchemaCompat=systemProgramStatus.SchemaCompat,
				ForkAdoptedFrom=systemProgramStatus.AdoptedFrom,
				ForkMigrationsApplied=systemProgramStatus.MigrationsApplied.Count==0 ? null : string.Join(",",systemProgramStatus.MigrationsApplied),
			};
		}

		///<summary>The manifest as the program wrote it: in the release table it is base64.</summary>
		private sealed class ManifestOfStatus:IReleaseRowSource {
			private readonly string? _manifest;

			public ManifestOfStatus(string? manifest) {
				_manifest=string.IsNullOrWhiteSpace(manifest) ? null : manifest;
			}

			public string? GetManifestBase64(bool isRuntime) {
				if(isRuntime || _manifest==null) {
					return null;
				}
				return _manifest.TrimStart().StartsWith("{",StringComparison.Ordinal) ? Convert.ToBase64String(Encoding.UTF8.GetBytes(_manifest)) : _manifest;
			}

			public List<string> GetSegmentsBase64(bool isRuntime) {
				return new List<string>();
			}
		}
	}
}
