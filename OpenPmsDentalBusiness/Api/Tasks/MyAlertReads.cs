// READS-TASKS, piece B6 (docs/port-notes/READS-TASKS.md, section 5 and part 6): the user's alerts in one answer of the OpenPMS API (getMyAlertItems) that follows its events, and how many insurance payments
// wait to be finalized, asked for when the Reports menu is opened.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;

namespace OpenPmsDentalBusiness.Api.TasksArea {
	public static class MyAlertReads {
		///<summary>Not started. Nothing in it depends on the time, so it is asked for its events only.</summary>
		public static ApiScreenRefresh<AlertLines> Create(long clinicNum,long userNum,Action<AlertLines> actionDraw,Action<Action> actionInvoke,ApiEventStream apiEventStream,
			TimeProvider timeProvider)
		{
			return TaskScreens.Create("Alerts",ApiOperations.GetMyAlertItems.ChangedBy!,() => ToCall(clinicNum),(asOf,jsonObject,eTag) => ToScreen(asOf,jsonObject,eTag,userNum),
				new ApiScreenScope().WithRequest(ToCall(clinicNum).Query.Select(x => x.Key),userNumCaller:userNum),actionDraw,actionInvoke,x => { },apiEventStream,TimeSpan.FromDays(1),
				timeProvider);
		}

		///<summary>clinicNum 0: headquarters, or a practice without clinics.</summary>
		public static ApiCall ToCall(long clinicNum) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
			if(clinicNum>0 && PrefC.HasClinicsEnabled) {
				listQuery.Add(KeyValuePair.Create("ClinicNum",clinicNum.ToString(CultureInfo.InvariantCulture)));
			}
			return new ApiCall(ApiOperations.GetMyAlertItems) { Query=listQuery };
		}

		///<summary>Throws ApiException (invalid_answer) for an answer that cannot be used.</summary>
		public static AlertLines Read(JsonObject jsonObject,long userNum) {
			List<TaskAnswerObject> listObjects=new TaskAnswerObject(ApiOperations.GetMyAlertItems,jsonObject).GetObjects("Items");
			return AlertLines.Make(listObjects.Select(ReadItem).ToList(),listObjects.Where(x => x.Get<bool>("IsRead")).Select(x => x.Get<long>("AlertItemNum")),userNum);
		}

		///<summary>The alerts of a kind that the signed-in user has, as they are now. The API shows nobody the alerts of others. Throws ApiException.</summary>
		public static List<AlertItem> GetOfType(AlertType alertType) {
			JsonObject jsonObject=TaskCalls.GetSession().Send<JsonObject>(ToCall(0)).Value!;
			return new TaskAnswerObject(ApiOperations.GetMyAlertItems,jsonObject).GetObjects("Items").Select(ReadItem).Where(x => x.Type==alertType).ToList();
		}

		///<summary>What the user may see of Unfinalized Insurance Payments. Throws ApiException, 403 for a user who may not open that report.</summary>
		public static async System.Threading.Tasks.Task<int> CountUnfinalizedAsync(CancellationToken cancellationToken) {
			ApiCall apiCall=new ApiCall(ApiOperations.CountUnfinalizedInsPayments) { IsBackground=true,CancellationToken=cancellationToken };
			JsonObject jsonObject=(await TaskCalls.GetSession().SendAsync<JsonObject>(apiCall).ConfigureAwait(false)).Value!;
			return new TaskAnswerObject(ApiOperations.CountUnfinalizedInsPayments,jsonObject).Get<int>("Count");
		}

		private static ApiScreenAnswer<AlertLines> ToScreen(ApiAsOf asOf,JsonObject? jsonObject,string eTag,long userNum) {
			return new ApiScreenAnswer<AlertLines>(asOf,jsonObject==null ? null : Read(jsonObject,userNum),null,null,null,eTag);
		}

		private static AlertItem ReadItem(TaskAnswerObject taskAnswerObject) {
			ActionType actionType=ActionType.None;
			foreach(string action in taskAnswerObject.GetTexts("Actions")) {
				actionType|=GetEnum(action,ActionType.None);
			}
			return new AlertItem { AlertItemNum=taskAnswerObject.Get<long>("AlertItemNum"),ClinicNum=taskAnswerObject.GetKey("ClinicNum"),Description=taskAnswerObject.GetPart<string>("Description")??"",
				Type=GetEnum(taskAnswerObject.GetPart<string>("Type"),AlertType.Generic),Severity=GetEnum(taskAnswerObject.GetPart<string>("Severity"),SeverityType.Normal),Actions=actionType,
				FormToOpen=GetEnum(taskAnswerObject.GetPart<string>("FormToOpen"),FormType.None),FKey=taskAnswerObject.GetKey("FKey"),ItemValue=taskAnswerObject.GetPart<string>("ItemValue")??"",
				UserNum=taskAnswerObject.GetKey("UserNum"),SecDateTEntry=taskAnswerObject.GetDateTime("SecDateTEntry") };
		}

		///<summary>A kind that this program does not know yet: the alert is still shown.</summary>
		private static T GetEnum<T>(string? name,T valueUnknown) where T:struct,Enum {
			return name!=null && Enum.GetNames<T>().Contains(name,StringComparer.Ordinal) ? Enum.Parse<T>(name) : valueUnknown;
		}
	}
}
