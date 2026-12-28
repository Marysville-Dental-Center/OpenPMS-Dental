// READS-TASKS, piece B1 (docs/port-notes/READS-TASKS.md, 6.3): the answers of the Tasks area's reads as a test wants them, with how new they are and their version. They go through text, as from the
// network. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.TasksArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public sealed class FakeTasksApi {
		///<summary>What each path answers, without its parameters ("/tasks/View").</summary>
		public Dictionary<string,JsonObject> DictAnswers { get; }=new Dictionary<string,JsonObject>(StringComparer.Ordinal);
		public long Num=100;
		///<summary>"METHOD path?query" of each question, and its body.</summary>
		public List<(string request,string body)> ListAsked { get; }=new List<(string request,string body)>();

		///<summary>For FakeApiServer.FuncRaw.</summary>
		public FakeRawAnswer? Answer(RecordedRequest recordedRequest) {
			string request=recordedRequest.PathAndQuery.Substring("/api/v1".Length);
			if(!DictAnswers.TryGetValue(request.Split('?')[0],out JsonObject? jsonObject)) {
				return null;
			}
			lock(ListAsked) {
				ListAsked.Add((recordedRequest.Method+" "+request,recordedRequest.Body));
			}
			return new FakeRawAnswer { Body=Encoding.UTF8.GetBytes(jsonObject.ToJsonString()),
				DictHeaders=new Dictionary<string,string> { ["Openpms-As-Of"]="s1."+Num.ToString(CultureInfo.InvariantCulture),["ETag"]="\"t"+Num.ToString(CultureInfo.InvariantCulture)+"\"" } };
		}

		///<summary>As it comes from the network: every value a JSON value and no C# one.</summary>
		public static JsonObject FromNetwork(JsonObject jsonObject) => JsonNode.Parse(jsonObject.ToJsonString())!.AsObject();

		public static JsonObject MakeView(IEnumerable<JsonObject>? tasks=null,IEnumerable<JsonObject>? lists=null,IEnumerable<JsonObject>? path=null,long[]? patNums=null,long[]? taskListNums=null) {
			JsonObject[] arrayTasks=(tasks??Array.Empty<JsonObject>()).ToArray();
			return new JsonObject {
				["Path"]=ToArray(path),["Lists"]=ToArray(lists),["Tasks"]=ToArray(arrayTasks),["TaskCount"]=arrayTasks.Length,["NewCount"]=0,["References"]=new JsonArray(),
				["Counts"]=new JsonObject { ["Open"]=0,["Patient"]=null },["TaskListNums"]=ToArray(taskListNums??Array.Empty<long>()),["UserNums"]=ToArray(new[] { TasksKit.UserNumMe }),
				["Covers"]=new JsonObject { ["PatNums"]=ToArray(patNums??Array.Empty<long>()) },["Next"]=null,["ServerDateTime"]="2026-09-01T10:00:00-07:00",
			};
		}

		public static JsonObject MakeTask(B.Task task,JsonObject? about=null,params B.TaskNote[] arrayTaskNotes) {
			return new JsonObject {
				["Task"]=TasksKit.ToJson(task),["TaskETag"]="\"task"+task.TaskNum.ToString(CultureInfo.InvariantCulture)+"\"",["IsUnread"]=false,["IsNew"]=false,["TaskListDescript"]=null,
				["TaskListPath"]=new JsonArray(),["HasAttachments"]=false,["Attachments"]=new JsonArray(),["About"]=about,["Notes"]=ToArray(arrayTaskNotes.Select(x => TasksKit.ToJson(x))),
				["NoteCount"]=arrayTaskNotes.Length,
			};
		}

		public static JsonObject MakeList(B.TaskList taskList,int newCount=0,params string[] arrayAbove) {
			return new JsonObject {
				["TaskList"]=TasksKit.ToJson(taskList),["TaskListETag"]="\"list"+taskList.TaskListNum.ToString(CultureInfo.InvariantCulture)+"\"",
				["Above"]=new JsonArray(arrayAbove.Select(x => (JsonNode?)x).ToArray()),["InboxUserNum"]=null,["NewCount"]=newCount,["IsSubscribed"]=true,["IsBlocked"]=false,["IsArchived"]=false,
			};
		}

		public static JsonObject MakeAboutPatient(long patNum,string lName,string fName,string preferred="",string middleI="") {
			return new JsonObject { ["IsGone"]=false,["PatNum"]=patNum,["LName"]=lName,["FName"]=fName,["Preferred"]=preferred,["MiddleI"]=middleI };
		}

		public static JsonObject MakeGone() => new JsonObject { ["IsGone"]=true,["PatNum"]=null };

		public static JsonObject MakeEdit(B.Task task,B.TaskList? taskList=null,long? patNum=null,params B.TaskNote[] arrayTaskNotes) {
			return new JsonObject {
				["Task"]=TasksKit.ToJson(task),["TaskETag"]="\"task1\"",["TaskList"]=taskList==null ? null : TasksKit.ToJson(taskList),["InboxUserNum"]=null,["PatNum"]=patNum,
				["Notes"]=ToArray(arrayTaskNotes.Select(x => TasksKit.ToJson(x))),["Attachments"]=new JsonArray(),["IsUnread"]=true,
				["May"]=new JsonObject { ["EditDescription"]=true,["Change"]=true,["Send"]=true,["Finish"]=true,["Delete"]=false,["AddNote"]=true,["EditNotes"]=false,["DeleteNotes"]=false,["SeeHistory"]=false },
			};
		}

		private static JsonArray ToArray(IEnumerable<JsonObject>? objects) => new JsonArray((objects??Array.Empty<JsonObject>()).Select(x => (JsonNode?)x).ToArray());

		public static JsonArray ToArray(IEnumerable<long> numbers) => new JsonArray(numbers.Select(x => (JsonNode?)x).ToArray());
	}
}
