// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, sections 3.2 and 5.6): the times of day staff set for the API's own jobs (scheduledprocess), through the
// OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using DbScheduledProcess=OpenPmsDentalBusiness.ScheduledProcess;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	///<summary>ScheduledProcesses' writers, once routed. Throws ApiException.</summary>
	public static class ApiScheduledProcesses {
		///<summary>The program's own words for a row that is there already, which the API refuses with its code duplicate.</summary>
		public const string TEXT_DUPLICATE="There is an identical Action already scheduled for that time and frequency.";

		public static long Insert(DbScheduledProcess scheduledProcess) {
			ScheduledProcessCreate scheduledProcessCreate=new ScheduledProcessCreate {
				ScheduledAction=scheduledProcess.ScheduledAction.ToString(),
				FrequencyToRun=scheduledProcess.FrequencyToRun.ToString(),
				TimeToRun=Email.ApiEmail.ToDateTimeOffset(scheduledProcess.TimeToRun),
			};
			ApiScheduledProcess apiScheduledProcess=Send<ApiScheduledProcess>(new ApiCall(ApiOperations.CreateScheduledProcess) { Body=scheduledProcessCreate }).Value!;
			scheduledProcess.ScheduledProcessNum=apiScheduledProcess.ScheduledProcessNum??0;
			return scheduledProcess.ScheduledProcessNum;
		}

		///<summary>Sends what differs from the row the window loaded; refused when the row is no longer that one.</summary>
		public static void Update(DbScheduledProcess scheduledProcess,DbScheduledProcess scheduledProcessOld) {
			if(IsSame(scheduledProcess,scheduledProcessOld)) {
				return;
			}
			ApiResponse<ApiScheduledProcess> apiResponse=Read(scheduledProcess.ScheduledProcessNum);
			DbScheduledProcess scheduledProcessStored=ToDb(apiResponse.Value!);
			if(IsSame(scheduledProcess,scheduledProcessStored)) {
				return;//Saved already: this save was sent before and its answer was lost.
			}
			if(!IsSame(scheduledProcessOld,scheduledProcessStored)) {
				throw ApiRowAdapter<TableBase>.MakeChangedElsewhere(ApiOperations.UpdateScheduledProcess,"item");
			}
			Send<ApiScheduledProcess>(new ApiCall(ApiOperations.UpdateScheduledProcess) {
				PathValues=PathOf(scheduledProcess.ScheduledProcessNum),
				IfMatch=apiResponse.ETag,
				Body=new ScheduledProcessUpdate {
					ScheduledAction=scheduledProcess.ScheduledAction.ToString(),
					FrequencyToRun=scheduledProcess.FrequencyToRun.ToString(),
					TimeToRun=Email.ApiEmail.ToDateTimeOffset(scheduledProcess.TimeToRun),
				},
			});
		}

		public static void Delete(long scheduledProcessNum) {
			ApiResponse<ApiScheduledProcess> apiResponse=Read(scheduledProcessNum);
			Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteScheduledProcess) { PathValues=PathOf(scheduledProcessNum),IfMatch=apiResponse.ETag });
		}

		private static ApiResponse<ApiScheduledProcess> Read(long scheduledProcessNum) {
			return Send<ApiScheduledProcess>(new ApiCall(ApiOperations.GetScheduledProcess) { PathValues=PathOf(scheduledProcessNum) });
		}

		private static Dictionary<string,long> PathOf(long scheduledProcessNum) {
			return new Dictionary<string,long> { [nameof(DbScheduledProcess.ScheduledProcessNum)]=scheduledProcessNum };
		}

		///<summary>The three things staff set; of the time the time of day alone, since its date means nothing.</summary>
		private static bool IsSame(DbScheduledProcess scheduledProcess1,DbScheduledProcess scheduledProcess2) {
			return scheduledProcess1.ScheduledAction==scheduledProcess2.ScheduledAction && scheduledProcess1.FrequencyToRun==scheduledProcess2.FrequencyToRun
				&& (long)scheduledProcess1.TimeToRun.TimeOfDay.TotalSeconds==(long)scheduledProcess2.TimeToRun.TimeOfDay.TotalSeconds;
		}

		private static DbScheduledProcess ToDb(ApiScheduledProcess apiScheduledProcess) {
			if(!Enum.TryParse(apiScheduledProcess.ScheduledAction,out ScheduledActionEnum scheduledActionEnum)
				|| !Enum.TryParse(apiScheduledProcess.FrequencyToRun,out FrequencyToRunEnum frequencyToRunEnum))
			{
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetScheduledProcess.OperationId,"its action or frequency");
			}
			return new DbScheduledProcess { ScheduledAction=scheduledActionEnum,FrequencyToRun=frequencyToRunEnum,
				TimeToRun=apiScheduledProcess.TimeToRun?.DateTime??DateTime.MinValue };
		}

		private static ApiResponse<T> Send<T>(ApiCall apiCall) where T:class {
			try {
				return SetupListsApi.GetSession().Send<T>(apiCall);
			}
			catch(ApiException ex) when(ex.Code=="duplicate" || ex.FieldErrors.Any(x => x.Code=="duplicate")) {
				throw new ApiException(ex.OperationId,ex.Status,ex.Code,ex.RequestId,TEXT_DUPLICATE,null,ex);
			}
		}
	}
}
