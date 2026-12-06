// Click to call (CRM-3c, docs/specs/click-to-call.md, section 10): the dial prefix's one home is the OpenPMS API's softphone record of this
// workstation (owner, 2026-11-30): getCommSoftphone reads its DialPrefix, updateCommSoftphone changes only that field with the ETag read.
// The program keeps no copy. What the API answers is untrusted: a prefix that is not 0 to 8 characters of digits, * and # is not used.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDentalBusiness.Api.Comm {
	//OpenPmsDentalBusiness.Task is the task list's table: Task here is the .NET one.
	using Task=System.Threading.Tasks.Task;

	public sealed class ApiSoftphoneDialPrefixStore:ISoftphoneDialPrefixStore {
		public const string ProblemNoApi="This computer does not use the OpenPMS API, which keeps the dial prefix: numbers are dialled as stored.";
		public const string ProblemNoRecord="The OpenPMS API has no softphone record for this workstation: numbers are dialled as stored.";
		public const string ProblemUnreachable="The OpenPMS API could not be reached: numbers are dialled as stored until it answers.";
		public const string ProblemNotValid="The OpenPMS API's dial prefix for this workstation is not digits, * and #: numbers are dialled as stored.";
		private readonly Func<bool> _funcHasAddress;
		private readonly Func<ApiSession> _funcSession;
		private readonly Func<long> _funcComputerNum;
		private readonly Action<string> _actionLog;

		///<param name="funcHasAddress">True when this computer uses the API (ApiConnection.GetAddress()!=null).</param>
		///<param name="funcSession">The signed-in user's session (ApiConnection.GetSession); called off the UI thread.</param>
		///<param name="funcComputerNum">This workstation (Computers.GetCur().ComputerNum); called on the caller's thread.</param>
		public ApiSoftphoneDialPrefixStore(Func<bool> funcHasAddress,Func<ApiSession> funcSession,Func<long> funcComputerNum,Action<string>? actionLog=null) {
			_funcHasAddress=funcHasAddress;
			_funcSession=funcSession;
			_funcComputerNum=funcComputerNum;
			_actionLog=actionLog??(x => { });
		}

		public static string Resource(long computerNum) {
			return "/comm/softphones/"+computerNum.ToString(System.Globalization.CultureInfo.InvariantCulture);
		}

		public System.Threading.Tasks.Task<SoftphoneDialPrefix> ReadAsync(CancellationToken cancellationToken) {
			if(!_funcHasAddress()) {
				return System.Threading.Tasks.Task.FromResult(new SoftphoneDialPrefix(SoftphoneDialPrefixState.NoApi,problem:ProblemNoApi));
			}
			long computerNum=_funcComputerNum();
			if(computerNum<=0) {
				return System.Threading.Tasks.Task.FromResult(new SoftphoneDialPrefix(SoftphoneDialPrefixState.NoRecord,problem:ProblemNoRecord));
			}
			return Task.Run(() => Read(computerNum),cancellationToken);
		}

		private SoftphoneDialPrefix Read(long computerNum) {
			try {
				ApiResponse<CommSoftphone> apiResponse=_funcSession().Send<CommSoftphone>(new ApiCall(ApiOperations.GetCommSoftphone) { PathValues=Path(computerNum) });
				return FromRecord(apiResponse.Value,apiResponse.ETag);
			}
			catch(ApiException ex) when(ex.Status==404) {
				return new SoftphoneDialPrefix(SoftphoneDialPrefixState.NoRecord,problem:ProblemNoRecord);
			}
			catch(ApiException ex) {
				_actionLog("Softphone: the dial prefix could not be read from the OpenPMS API: "+ex.ToLogLine());
				return new SoftphoneDialPrefix(SoftphoneDialPrefixState.Unreachable,problem:ProblemUnreachable);
			}
		}

		public System.Threading.Tasks.Task<SoftphoneDialPrefix> SaveAsync(string prefix,string eTag,CancellationToken cancellationToken) {
			prefix=(prefix??"").Trim();
			if(!CallNumber.IsValidPrefix(prefix)) {
				throw new ArgumentException("The dial prefix may have at most 8 characters, only digits, * and #.",nameof(prefix));
			}
			if(!_funcHasAddress()) {
				throw new ApiConfigurationException(ProblemNoApi);
			}
			//No ETag: the read answered 404 (no record), and the API creates the record with the prefix (sent without If-Match).
			bool isCreating=string.IsNullOrEmpty(eTag);
			long computerNum=_funcComputerNum();
			return Task.Run(() => {
				//Only DialPrefix is sent: the record's other fields are the API's and CRM-3b's.
				ApiCall apiCall=new ApiCall(ApiOperations.UpdateCommSoftphone) {
					PathValues=Path(computerNum),
					Body=new CommSoftphoneUpdate { DialPrefix=prefix=="" ? null : prefix },
					NullFields=prefix=="" ? new List<string> { "DialPrefix" } : null,
					IfMatch=isCreating ? null : eTag,
					IsCreatingWithoutIfMatch=isCreating,
				};
				ApiResponse<CommSoftphone> apiResponse=_funcSession().Send<CommSoftphone>(apiCall);
				return FromRecord(apiResponse.Value,apiResponse.ETag);
			},cancellationToken);
		}

		private SoftphoneDialPrefix FromRecord(CommSoftphone? commSoftphone,string eTag) {
			string prefix=(commSoftphone?.DialPrefix??"").Trim();
			if(!CallNumber.IsValidPrefix(prefix)) {
				_actionLog("Softphone: the OpenPMS API's dial prefix for this workstation is not digits, * and # (at most 8); it is not used.");
				return new SoftphoneDialPrefix(SoftphoneDialPrefixState.Read,"",eTag,ProblemNotValid);
			}
			return new SoftphoneDialPrefix(SoftphoneDialPrefixState.Read,prefix,eTag);
		}

		private static Dictionary<string,long> Path(long computerNum) {
			return new Dictionary<string,long> { { "ComputerNum",computerNum } };
		}
	}
}
