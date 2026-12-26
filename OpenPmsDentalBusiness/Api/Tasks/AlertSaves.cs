// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, 3.7, 3.8 and 3.9): alerts with their read marks, categories and a user's subscriptions, staff messages (the message
// lights), and Database Maintenance's checks of tasks, messages and signals, through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.TasksArea {
	public static class AlertSaves {
		private const string WHAT="alert category";
		private const int _countMax=1000;

		#region Alerts
		public static void Insert(AlertItem alertItem) {
			ApiAlertItem apiAlertItem=TaskCalls.Save<ApiAlertItem>(alertItem,ApiOperations.CreateAlertItem,new AlertItemCreate {
				ClinicNum=SetupListCalls.ToKey(alertItem.ClinicNum),//-1 is every clinic
				Description=alertItem.Description??"",Type=alertItem.Type.ToString(),Severity=alertItem.Severity.ToString(),Actions=SetupListCalls.ToFlagNames(alertItem.Actions),
				FormToOpen=alertItem.FormToOpen.ToString(),FKey=SetupListCalls.ToKey(alertItem.FKey),ItemValue=alertItem.ItemValue??"",UserNum=SetupListCalls.ToKey(alertItem.UserNum) },
				isCreating:true).Value!;
			alertItem.AlertItemNum=apiAlertItem.AlertItemNum??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.CreateAlertItem.OperationId,"AlertItemNum");
		}

		///<summary>Raises an alert beside other work, which it never stops: one the API cannot take now is sent again, with the same key, until the program closes. One it refuses
		///is logged.</summary>
		public static void Raise(AlertItem alertItem) {
			try {
				Insert(alertItem);
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-TASKS: an alert was not raised: "+ex.ToLogLine());
				if(ex is ApiUnavailableException) {
					System.Threading.Tasks.Task.Run(() => SendLaterAsync(() => Insert(alertItem),"an alert"));
				}
			}
		}

		///<summary>Sends again what got no answer, with the same key, until it is done, refused, or a day has gone by. what: for the log.</summary>
		internal static async System.Threading.Tasks.Task SendLaterAsync(Action actionSend,string what) {
			foreach(TimeSpan timeSpan in ArrayTimesRaiseAgain) {
				await System.Threading.Tasks.Task.Delay(timeSpan).ConfigureAwait(false);
				try {
					actionSend();
					ApiLog.Write("MA-ROUTE-TASKS: sent now: "+what);
					return;
				}
				catch(ApiUnavailableException ex) {
					ApiLog.Write("MA-ROUTE-TASKS: not sent yet: "+what+": "+ex.ToLogLine());
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					ApiLog.Write("MA-ROUTE-TASKS: not sent, and not tried again: "+what+": "+((ex as ApiException)?.ToLogLine()??ex.GetType().Name));
					return;
				}
			}
		}

		///<summary>How long after the last try each next one comes: a day in all, as long as the API knows the key. Set by the tests.</summary>
		public static IReadOnlyList<TimeSpan> ArrayTimesRaiseAgain { get; set; }=new[] { 1,5,15,30,60,120,240,480 }.Select(x => TimeSpan.FromMinutes(x)).ToArray();

		///<summary>Deletes alerts that other work made needless, which it never stops: one that cannot be deleted stays in the Alerts menu, and staff delete it there.</summary>
		public static void DeleteBeside(List<long> listAlertItemNums) {
			try {
				Delete(listAlertItemNums);
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-TASKS: alerts were not deleted: "+ex.ToLogLine());
			}
		}

		///<summary>For everyone, with their read marks. Refused, with nothing deleted, when one of them does not allow it.</summary>
		public static void Delete(List<long> listAlertItemNums) {
			SendNums(ApiOperations.DeleteAlertItems,listAlertItemNums);
		}

		///<summary>For the signed-in user.</summary>
		public static void MarkRead(List<long> listAlertItemNums) {
			SendNums(ApiOperations.MarkAlertItemsRead,listAlertItemNums);
		}

		private static void SendNums(ApiOperation apiOperation,List<long> listAlertItemNums) {
			foreach(long[] arrayAlertItemNums in listAlertItemNums.Distinct().Chunk(_countMax)) {
				TaskCalls.Save<ApiEmpty>(new object(),apiOperation,new AlertItemNumList { AlertItemNums=arrayAlertItemNums.ToList() });
			}
		}
		#endregion Alerts

		#region Categories and subscriptions
		///<summary>The category's description and types as they are to be. listAlertTypesOld: what it had when the window opened.</summary>
		public static void SaveCategory(AlertCategory alertCategory,string descriptionOld,List<AlertType> listAlertTypes,List<AlertType> listAlertTypesOld) {
			Dictionary<string,long> dictPath=TaskCalls.Path("AlertCategoryNum",alertCategory.AlertCategoryNum);
			TaskCalls.Save<ApiAlertCategory>(alertCategory,ApiOperations.SaveAlertCategory,new SaveAlertCategoryRequest { Description=alertCategory.Description??"",
				AlertTypes=ToNames(listAlertTypes),ShownAlertTypes=ToNames(listAlertTypesOld) },dictPath,() => ReadETag(dictPath,descriptionOld),what:WHAT);
		}

		private static List<string> ToNames(List<AlertType> listAlertTypes) {
			return listAlertTypes.Distinct().Select(x => x.ToString()).ToList();
		}

		///<summary>descriptionOld: as the window loaded it, null when it does not matter.</summary>
		private static string ReadETag(Dictionary<string,long> dictPath,string? descriptionOld) {
			ApiOperation apiOperation=ApiOperations.GetAlertCategory;
			ApiResponse<ApiAlertCategory> apiResponse=TaskCalls.Read<ApiAlertCategory>(apiOperation,dictPath);
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"its ETag");
			}
			if(descriptionOld!=null && (apiResponse.Value!.Description??"")!=descriptionOld) {
				throw TaskCalls.MakeChangedElsewhere(ApiOperations.SaveAlertCategory,WHAT);
			}
			return apiResponse.ETag;
		}

		///<summary>saved: what the window keeps while no answer came, so that the same copy asked for again is not made twice.</summary>
		public static void CopyCategory(object saved,long alertCategoryNum) {
			TaskCalls.Save<ApiAlertCategory>(saved,ApiOperations.CopyAlertCategory,null,TaskCalls.Path("AlertCategoryNum",alertCategoryNum));
		}

		///<summary>With its links and every user's subscription to it.</summary>
		public static void DeleteCategory(long alertCategoryNum) {
			Dictionary<string,long> dictPath=TaskCalls.Path("AlertCategoryNum",alertCategoryNum);
			TaskCalls.Save<ApiEmpty>(new object(),ApiOperations.DeleteAlertCategory,null,dictPath,() => ReadETag(dictPath,null),what:WHAT);
		}

		///<summary>The clinics for ReplaceSubs, which puts them in the place of all the user has: those that were picked, and the hidden ones of the subscriptions as they are to be, which the window
		///does not show and which stay.</summary>
		public static List<long> AddHiddenClinics(List<long> listClinicNumsPicked,List<AlertSub> listAlertSubsNew,Predicate<long> funcIsShown) {
			return listClinicNumsPicked.Union(listAlertSubsNew.Select(x => x.ClinicNum).Where(x => x>0 && !funcIsShown(x))).ToList();
		}

		///<summary>Every category at every clinic (-1 for all of them; none without clinics) for the user, who was shown these rows.</summary>
		public static void ReplaceSubs(long userNum,List<long> listAlertCategoryNums,List<long> listClinicNums,List<long> listAlertSubNumsShown) {
			TaskCalls.Save<AlertSubList>(new object(),ApiOperations.ReplaceAlertSubs,new ReplaceAlertSubsRequest { UserNum=userNum,
				AlertCategoryNums=listAlertCategoryNums.Distinct().ToList(),ClinicNums=PrefC.HasClinicsEnabled ? listClinicNums.Distinct().ToList() : null,
				AlertSubNums=listAlertSubNumsShown });
		}

		///<summary>For a new user, what another one has. The user is made already, so a refusal is said in the log and not thrown: the subscriptions are set in Edit User.</summary>
		public static void CopySubs(long userNum,List<AlertSub> listAlertSubs) {
			if(listAlertSubs.Count==0) {
				return;
			}
			try {
				ReplaceSubs(userNum,listAlertSubs.Select(x => x.AlertCategoryNum).ToList(),listAlertSubs.Select(x => x.ClinicNum).ToList(),new List<long>());
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-TASKS: the alert subscriptions of user "+userNum+" were not copied: "+ex.ToLogLine());
			}
		}
		#endregion Categories and subscriptions

		#region Staff messages
		///<summary>The message gets its number and the server's time.</summary>
		public static void InsertMessage(SigMessage sigMessage) {
			ApiSigMessage apiSigMessage=TaskCalls.Save<ApiSigMessage>(sigMessage,ApiOperations.CreateSigMessage,new SigMessageCreate { ButtonText=sigMessage.ButtonText??"",
				ButtonIndex=sigMessage.ButtonIndex,SynchIcon=sigMessage.SynchIcon,FromUser=sigMessage.FromUser??"",ToUser=sigMessage.ToUser??"",SigText=sigMessage.SigText??"",
				SigElementDefNumUser=SetupListCalls.ToKey(sigMessage.SigElementDefNumUser),SigElementDefNumExtra=SetupListCalls.ToKey(sigMessage.SigElementDefNumExtra),
				SigElementDefNumMsg=SetupListCalls.ToKey(sigMessage.SigElementDefNumMsg) },isCreating:true).Value!;
			sigMessage.SigMessageNum=apiSigMessage.SigMessageNum??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.CreateSigMessage.OperationId,"SigMessageNum");
			sigMessage.MessageDateTime=apiSigMessage.MessageDateTime==null ? DateTime.Now : PracticeClock.FromApi(apiSigMessage.MessageDateTime);
		}

		///<summary>Each message gets the time it was acknowledged.</summary>
		public static void Ack(List<SigMessage> listSigMessages) {
			SigMessageList sigMessageList=TaskCalls.Save<SigMessageList>(new object(),ApiOperations.AckSigMessages,
				new AckSigMessagesRequest { SigMessageNums=listSigMessages.Select(x => x.SigMessageNum).ToList() }).Value!;
			foreach(SigMessage sigMessage in listSigMessages) {
				DateTimeOffset? dateTimeAck=sigMessageList.Items.FirstOrDefault(x => x.SigMessageNum==sigMessage.SigMessageNum)?.AckDateTime;
				sigMessage.AckDateTime=dateTimeAck==null ? DateTime.Now : PracticeClock.FromApi(dateTimeAck);
			}
		}

		///<summary>Every message that lights this row, counted from 1, and was sent up to dateTime.</summary>
		public static void AckRow(int lightRow,DateTime dateTime) {
			TaskCalls.Save<SigMessageList>(new object(),ApiOperations.AckSigMessageButton,new AckSigMessageButtonRequest { ButtonIndex=lightRow-1,
				DateTime=PracticeClock.ToApi(dateTime)??DateTimeOffset.MinValue });
		}
		#endregion Staff messages

		#region Database Maintenance
		private static readonly TimeSpan _timeoutCheck=TimeSpan.FromMinutes(5);

		///<summary>Whether a check goes to the API: its Fix. Check and Breakdown only read, and stay the program's.</summary>
		public static bool IsCheckRouted(DbmMode dbmMode) {
			return dbmMode==DbmMode.Fix && TaskCalls.IsOn();
		}

		///<summary>The program's log text as the API answers it, or, when the API cannot run the check, a line naming it and the API's words.</summary>
		public static string RunCheck(string checkName,bool verbose) {
			try {
				return TaskCalls.Save<TasksMaintenanceCheckResult>(new object(),ApiOperations.RunTasksMaintenanceCheck,new RunTasksMaintenanceCheckRequest { Check=checkName,
					Mode=nameof(DbmMode.Fix),Verbose=verbose ? true : (bool?)null },timeout:_timeoutCheck).Value!.Log;
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-TASKS: runTasksMaintenanceCheck "+checkName+" refused: "+ex.ToLogLine());
				return checkName+": "+Lans.g("FormDatabaseMaintenance","not fixed:")+" "+ex.Message+"\r\n";
			}
		}
		#endregion Database Maintenance
	}
}
