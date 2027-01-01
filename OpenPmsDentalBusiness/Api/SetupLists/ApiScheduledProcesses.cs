// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, sections 3.2 and 5.6): the times of day staff set for the API's own jobs (scheduledprocess), through the
// OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using DbScheduledProcess=OpenPmsDentalBusiness.ScheduledProcess;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	///<summary>ScheduledProcesses' writers, once routed. Throws ApiException.</summary>
	public static class ApiScheduledProcesses {
		///<summary>The program's own words for a row that is there already, which the API refuses with its code duplicate.</summary>
		public const string TEXT_DUPLICATE="There is an identical Action already scheduled for that time and frequency.";

		///<summary>READS-SETUP: the table, with when each last ran. An action or frequency that this program does not know is shown as the first one, as the database's read does.</summary>
		public static List<DbScheduledProcess> GetAll() {
			List<DbScheduledProcess> listScheduledProcesses=new List<DbScheduledProcess>();
			ScheduledProcessList scheduledProcessList;
			do {
				scheduledProcessList=Send<ScheduledProcessList>(new ApiCall(ApiOperations.ListScheduledProcesses) {
					Query=new[] { KeyValuePair.Create("Offset",listScheduledProcesses.Count.ToString(CultureInfo.InvariantCulture)) } }).Value!;
				listScheduledProcesses.AddRange(scheduledProcessList.Items.Select(x => new DbScheduledProcess {
					ScheduledProcessNum=x.ScheduledProcessNum??0,
					ScheduledAction=Enum.TryParse(x.ScheduledAction,out ScheduledActionEnum scheduledActionEnum) ? scheduledActionEnum : default,
					FrequencyToRun=Enum.TryParse(x.FrequencyToRun,out FrequencyToRunEnum frequencyToRunEnum) ? frequencyToRunEnum : default,
					TimeToRun=PracticeClock.FromApi(x.TimeToRun),
					LastRanDateTime=PracticeClock.FromApi(x.LastRanDateTime),
				}));
			} while(scheduledProcessList.Next!=null && scheduledProcessList.Items.Count>0);
			return listScheduledProcesses;
		}

		public static long Insert(DbScheduledProcess scheduledProcess) {
			ScheduledProcessCreate scheduledProcessCreate=new ScheduledProcessCreate {
				ScheduledAction=scheduledProcess.ScheduledAction.ToString(),
				FrequencyToRun=scheduledProcess.FrequencyToRun.ToString(),
				TimeToRun=PracticeClock.ToApi(scheduledProcess.TimeToRun),
			};
			ApiScheduledProcess apiScheduledProcess=Send<ApiScheduledProcess>(new ApiCall(ApiOperations.CreateScheduledProcess) { Body=scheduledProcessCreate },scheduledProcess).Value!;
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
					TimeToRun=PracticeClock.ToApi(scheduledProcess.TimeToRun),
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
				TimeToRun=PracticeClock.FromApi(apiScheduledProcess.TimeToRun) };
		}

		private static ApiResponse<T> Send<T>(ApiCall apiCall,DbScheduledProcess? scheduledProcessNew=null) where T:class {
			try {
				return scheduledProcessNew==null ? SetupListsApi.GetSession().Send<T>(apiCall) : Rows.KeptCreates.Send<T>(SetupListsApi.GetSession(),scheduledProcessNew,apiCall);
			}
			catch(ApiException ex) when(ex.Code=="duplicate" || ex.FieldErrors.Any(x => x.Code=="duplicate")) {
				throw new ApiException(ex.OperationId,ex.Status,ex.Code,ex.RequestId,TEXT_DUPLICATE,null,ex);
			}
		}
	}
}
