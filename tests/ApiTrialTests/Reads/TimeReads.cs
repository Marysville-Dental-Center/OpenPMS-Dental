// READS-G10: screens that the program does not read through the API yet, only for their times (docs/specs/api-reads.md, section 1.1): the program's own reading beside the one call that is to replace it.
// Nothing is compared: there is no code yet that makes the one from the other. When a screen is built, its line goes, and one with its fields takes its place.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;

namespace ApiTrialTests.Reads {
	public static class TimeReads {
		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Time only: Account, a patient") { IsOnlyTimed=true,Operations=new[] { ApiOperations.GetAccountModule },Rights=new[] { EnumPermType.AccountModule },
				Cases=x => x.GetNums("SELECT PatNum FROM procedurelog WHERE ProcStatus=2 AND PatNum IN (SELECT PatNum FROM patient WHERE PatStatus=0) GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 3")
					.Select(patNum => new ReadCase("PatNum "+patNum,
						//As the module calls it: the aging runs after it shows, and the line of opening is not written
						() => AccountModules.GetAll(patNum,DateTime.MinValue,DateTime.MaxValue,false,true,true,true,false,PrefC.GetBool(PrefName.OrthoEnabled),isAgingDeferred:true)!=null,
						() => Ask(ApiOperations.GetAccountModule,new Dictionary<string,long> { ["PatNum"]=patNum }))) };
			yield return new ReadTrial("Time only: Tasks, a tab or a list") { IsOnlyTimed=true,Operations=new[] { ApiOperations.GetTaskView },Cases=GetTaskViews };
		}

		private static IEnumerable<ReadCase> GetTaskViews(ReadData readData) {
			long userNum=readData.User.UserNum;
			foreach(long taskListNum in readData.GetNums("SELECT task.TaskListNum FROM task INNER JOIN tasklist ON tasklist.TaskListNum=task.TaskListNum WHERE tasklist.DateType=0 GROUP BY task.TaskListNum "
				+"ORDER BY COUNT(*) DESC,task.TaskListNum LIMIT 2"))
			{
				yield return new ReadCase("TaskListNum "+taskListNum,() => {
					TaskLists.RefreshChildren(taskListNum,userNum,0,TaskType.Normal,Clinics.ClinicNum,0);
					return Tasks.RefreshChildren(taskListNum,false,DateTime.MinValue,userNum,0,TaskType.Normal)!=null;
				},() => Ask(ApiOperations.GetTaskView,null,("Tab","Main"),("TaskListNum",taskListNum.ToString(CultureInfo.InvariantCulture))));
			}
			yield return new ReadCase("the tab Main",() => {
				TaskLists.RefreshMainTrunk(userNum,TaskType.Normal,Clinics.ClinicNum,0);
				return Tasks.RefreshMainTrunk(false,DateTime.MinValue,userNum,TaskType.Normal)!=null;
			},() => Ask(ApiOperations.GetTaskView,null,("Tab","Main")));
			yield return new ReadCase("the tab New",() => Tasks.RefreshUserNew(userNum)!=null,() => Ask(ApiOperations.GetTaskView,null,("Tab","New")));
		}

		///<summary>True when it answered: the time is that of the call and of reading the JSON, without tables.</summary>
		private static object Ask(ApiOperation apiOperation,Dictionary<string,long>? dictPath,params (string name,string value)[] arrayQuery) {
			ApiCall apiCall=new ApiCall(apiOperation) { PathValues=dictPath };
			if(arrayQuery.Length>0) {
				apiCall.Query=arrayQuery.Select(x => KeyValuePair.Create(x.name,x.value)).ToArray();
			}
			return AppointmentCalls.Send<JsonObject>(apiCall).Value!=null;
		}
	}
}
