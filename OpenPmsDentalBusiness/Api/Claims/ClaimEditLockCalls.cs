// READS-RD6 (docs/port-notes/READS-RD6.md, part 2): Edit Claim, one person at a time, through the OpenPMS API: RecordLocks for a claim, by takeClaimEditLock, keepClaimEditLock, giveBackClaimEditLock,
// releaseClaimEditLock and getClaimEditLock. The API's holds and the program's own are the same, so both ways see each other.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Text.Json.Nodes;
using CodeBase;

namespace OpenPmsDentalBusiness.Api.ClaimsArea {
	///<summary>Who has a claim, and how often to say or ask it again.</summary>
	public sealed class ClaimEditLockState:ClaimAnswer {
		///<summary>Null: nobody.</summary>
		public RecordLock? Holder { get; }
		public int KeepSeconds { get; }
		///<summary>The signed-in user has it, at this computer.</summary>
		public bool IsMine { get; }

		public ClaimEditLockState(ApiOperation apiOperation,JsonObject jsonObject):base(apiOperation) {
			KeepSeconds=Math.Max(1,ReadFacts<int>(Need(jsonObject,nameof(KeepSeconds)),nameof(KeepSeconds)));
			IsMine=apiOperation.Method!="GET" && ReadFacts<bool>(Need(jsonObject,nameof(IsMine)),nameof(IsMine));
			JsonObject? jsonObjectHolder=NeedOrNull(jsonObject,nameof(Holder));
			if(jsonObjectHolder==null) {
				return;
			}
			Holder=ReadHolder(jsonObjectHolder,ReadFacts<long>(Need(jsonObject,"ClaimNum"),"ClaimNum"));
		}

		private RecordLock ReadHolder(JsonObject jsonObject,long claimNum) {
			return new RecordLock {
				RecordType=RecordLocks.TYPE_CLAIM,RecordNum=claimNum,
				ForkRecordLockNum=ReadFacts<long>(Need(jsonObject,"LockNum"),"LockNum"),
				UserNum=ReadFacts<long>(Need(jsonObject,"UserNum"),"UserNum"),
				ComputerName=ReadFacts<string>(Need(jsonObject,"ComputerName"),"ComputerName"),
				DateTimeTaken=PracticeClock.FromApi(ReadFacts<DateTimeOffset>(Need(jsonObject,"DateTimeTaken"),"DateTimeTaken")),
			};
		}
	}

	///<summary>The calls. Each waits for its answer and throws ApiException.</summary>
	public static class ClaimEditLockCalls {
		private static ApiCall MakeCall(ApiOperation apiOperation,long claimNum,bool isBackground=false) {
			return new ApiCall(apiOperation) { PathValues=SetupLists.SetupListCalls.Path("ClaimNum",claimNum),IsBackground=isBackground,
				Body=apiOperation.TypeRequest==null ? null : new JsonObject { ["ComputerName"]=ODEnvironment.MachineName } };
		}

		private static ClaimEditLockState Send(ApiCall apiCall) {
			return new ClaimEditLockState(apiCall.Operation,SetupLists.SetupListCalls.Send<JsonObject>(apiCall).Value!);
		}

		public static ClaimEditLockState Take(long claimNum) {
			return Send(MakeCall(ApiOperations.TakeClaimEditLock,claimNum));
		}

		///<summary>By itself, so it does not count as somebody's work at this computer.</summary>
		public static ClaimEditLockState Keep(long claimNum) {
			return Send(MakeCall(ApiOperations.KeepClaimEditLock,claimNum,isBackground:true));
		}

		///<summary>For a window that closes: not for long, and once. A hold that could not be given back is free after a few minutes by itself.</summary>
		public static void GiveBack(long claimNum) {
			ApiCall apiCall=MakeCall(ApiOperations.GiveBackClaimEditLock,claimNum);
			apiCall.Timeout=TimeSpan.FromSeconds(5);
			apiCall.IsRetryAllowed=false;
			SetupLists.SetupListCalls.Send<JsonObject>(apiCall);
		}

		///<summary>By an administrator, whoever has it. The API writes the security log. False: nobody had it.</summary>
		public static bool Release(long claimNum) {
			return SetupLists.SetupListCalls.Send<JsonObject>(MakeCall(ApiOperations.ReleaseClaimEditLock,claimNum)).Value!["Released"]!=null;
		}
	}

	///<summary>For a window that waits: who has the claim now.</summary>
	public sealed class ClaimEditLockQuestion:IApiScreenAsked,IEquatable<ClaimEditLockQuestion> {
		public long ClaimNum { get; }

		public ClaimEditLockQuestion(long claimNum) {
			ClaimNum=claimNum;
		}

		public ApiCall MakeCall() {
			return new ApiCall(ApiOperations.GetClaimEditLock) { PathValues=SetupLists.SetupListCalls.Path("ClaimNum",ClaimNum) };
		}

		public ApiNamedScreen? ToNamed() {
			return null;//no save brings it
		}

		public ApiScreenScope ToScope() {
			return new ApiScreenScope().WithRequest(key:ClaimNum);
		}

		public bool Equals(ClaimEditLockQuestion? other) {
			return other!=null && ClaimNum==other.ClaimNum;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as ClaimEditLockQuestion);
		}

		public override int GetHashCode() {
			return ClaimNum.GetHashCode();
		}
	}
}
