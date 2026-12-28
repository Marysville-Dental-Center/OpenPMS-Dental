// A run of refusals, on the routed side alone (docs/specs/api-trial.md, 4.11): just before a save of an action goes out, somebody who may not do it sends the same request, past
// every check of the program. What that changed in the database and in the image folder is read before the action goes on.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ApiTrialTests {
	///<summary>One request sent by somebody else than the action's user.</summary>
	public sealed class RefusalTry {
		public string OperationId { get; set; }="";
		///<summary>The names of the body's fields, and the values that say what kind of request it is: two bodies of one operation may ask for different rights.</summary>
		public string Shape { get; set; }="";
		public int Status { get; set; }
		public string RequestId { get; set; }="";
		///<summary>Of a refusal: its code, and the rights it names.</summary>
		public string Code { get; set; }="";
		public List<string> Permissions { get; set; }=new List<string>();
		///<summary>With which rights it was sent, as RefusalRights.Set takes them, when they were set for it.</summary>
		public string Rights { get; set; }="";
		///<summary>Of a request by hand: these rights are enough, so it must be done.</summary>
		public bool MustBeDone { get; set; }
		///<summary>What changed in the database and in the image folder, a line for each row and file.</summary>
		public List<string> Changes { get; set; }=new List<string>();
		///<summary>The clinics of the changed rows and of their patients.</summary>
		public List<string> Clinics { get; set; }=new List<string>();

		public string Kind => OperationId+" "+Shape;
		public bool IsDone => Status>=200 && Status<300;

		public static RefusalTry Make(string operationId,byte[]? arrayBody,int status,string requestId,string answer) {
			RefusalTry refusalTry=new RefusalTry { OperationId=operationId,Shape=GetShape(arrayBody),Status=status,RequestId=requestId };
			if(!refusalTry.IsDone && TryParse(answer) is JsonObject jsonObject) {
				refusalTry.Code=jsonObject["code"]?.ToString()??"";
				refusalTry.Permissions=(jsonObject["Permissions"] as JsonArray)?.Select(x => x?.ToString()??"").ToList()??new List<string>();
			}
			return refusalTry;
		}

		///<summary>Fields whose value, not only their being there, may decide which right is asked for.</summary>
		private static readonly string[] _arrayFieldsOfKind=new[] { "Action","Check","Context","FKeyType","Kind","Mode","PrefName","SettingKey" };

		///<summary>"" without a body, "(file)" for one that is no JSON.</summary>
		public static string GetShape(byte[]? arrayBody) {
			if(arrayBody==null || arrayBody.Length==0) {
				return "";
			}
			JsonNode? jsonNodeBody=TryParse(arrayBody);
			if(jsonNodeBody==null) {
				return "(file)";
			}
			SortedSet<string> sortedSet=new SortedSet<string>(StringComparer.Ordinal);
			void Add(JsonNode? jsonNode,string path) {
				if(jsonNode is JsonArray jsonArray) {
					foreach(JsonNode? jsonNodeItem in jsonArray) {
						Add(jsonNodeItem,path);
					}
					return;
				}
				if(!(jsonNode is JsonObject jsonObject)) {
					return;
				}
				foreach(KeyValuePair<string,JsonNode?> pair in jsonObject) {
					string name=path+pair.Key;
					sortedSet.Add(_arrayFieldsOfKind.Contains(pair.Key) && pair.Value is JsonValue ? name+"="+pair.Value : name);
					Add(pair.Value,name+".");
				}
			}
			Add(jsonNodeBody,"");
			return "{"+string.Join(",",sortedSet)+"}";
		}

		private static JsonNode? TryParse(byte[] arrayBody) {
			try {
				return JsonNode.Parse(arrayBody);
			}
			catch(JsonException) {
				return null;
			}
		}

		private static JsonNode? TryParse(string answer) {
			return TryParse(System.Text.Encoding.UTF8.GetBytes(answer));
		}
	}

	///<summary>What the side's process gives back of one pass.</summary>
	public sealed class RefusalAnswer {
		public ActAnswer Act { get; set; }=new ActAnswer();
		public List<RefusalTry> Tries { get; set; }=new List<RefusalTry>();
	}

	///<summary>The tries of one pass of an action, in the side's process. The first that changes something ends them: the action goes on with rows that are no longer as it read them. That kind of request is
	///then left out, and the action runs once more for the next ones.</summary>
	public sealed class RefusalTries {
		private readonly Func<SideResult> _funcReadChanges;
		private readonly Func<TableRows?> _funcGetPatients;
		private readonly Func<string> _funcGetAccessToken;
		private readonly Action<string>? _actionSetRights;
		private readonly HashSet<string> _hashSetKindsLeftOut;
		public Uri UriBase { get; }
		public List<RefusalTry> Tries { get; }=new List<RefusalTry>();
		private bool _isOver;
		public bool AreRightsSet => _actionSetRights!=null;
		///<summary>A request ends them that changed something.</summary>
		public bool IsOver => _isOver;

		///<summary>funcReadChanges: what changed since it was last asked. funcGetPatients: the patients as last read, null when the database has none. actionSetRights: gives who sends it their
		///rights (RefusalRights.Set); null when they stay as they are.</summary>
		public RefusalTries(Func<SideResult> funcReadChanges,Func<TableRows?> funcGetPatients,Func<string> funcGetAccessToken,Uri uriBase,IEnumerable<string> kindsLeftOut,Action<string>? actionSetRights=null) {
			_actionSetRights=actionSetRights;
			_funcReadChanges=funcReadChanges;
			_funcGetPatients=funcGetPatients;
			_funcGetAccessToken=funcGetAccessToken;
			UriBase=uriBase;
			_hashSetKindsLeftOut=new HashSet<string>(kindsLeftOut,StringComparer.Ordinal);
		}

		public bool IsToBeTried(string operationId,byte[]? arrayBody) {
			return !_isOver && !_hashSetKindsLeftOut.Contains(operationId+" "+RefusalTry.GetShape(arrayBody));
		}

		///<summary>The value of the header Authorization. What changed until now is the action's.</summary>
		public string Begin(string rights) {
			_actionSetRights?.Invoke(rights);
			string accessToken=_funcGetAccessToken();
			_funcReadChanges();
			return "Bearer "+accessToken;
		}

		public void Add(RefusalTry refusalTry) {
			Describe(refusalTry,_funcReadChanges(),_funcGetPatients());
			Tries.Add(refusalTry);
			_isOver=refusalTry.Changes.Count>0;
			_actionSetRights?.Invoke("");//what the action does goes on without them
		}

		public static void Describe(RefusalTry refusalTry,SideResult sideResult,TableRows? tableRowsPatients) {
			SortedSet<string> sortedSetClinics=new SortedSet<string>(StringComparer.Ordinal);
			void AddClinics(TableShape tableShape,Row row) {
				string Get(string column) => tableShape.Columns.Contains(column,StringComparer.OrdinalIgnoreCase) ? row.Values[tableShape.GetPosition(column)]??"" : "";
				if(Get("ClinicNum")!="") {
					sortedSetClinics.Add("row "+Get("ClinicNum"));
				}
				if(tableRowsPatients!=null && Get("PatNum")!="" && tableRowsPatients.Rows.TryGetValue(Get("PatNum"),out Row? rowPatient)) {
					sortedSetClinics.Add("patient "+rowPatient.Values[tableRowsPatients.Shape.GetPosition("ClinicNum")]);
				}
			}
			foreach(string table in sideResult.After.Keys.OrderBy(x => x,StringComparer.Ordinal)) {
				TableShape tableShape=sideResult.After[table].Shape;
				string Tell(Row row) => string.Join(", ",Enumerable.Range(0,row.Values.Length).Where(x => !IsEmpty(row.Values[x])).Select(x => tableShape.Columns[x]+"="+Shorten(row.Values[x])));
				foreach(Row row in sideResult.GetAdded(table)) {
					refusalTry.Changes.Add("added "+table+" "+row.Key+": "+Tell(row));
					AddClinics(tableShape,row);
				}
				foreach(Row row in sideResult.GetDeleted(table)) {
					refusalTry.Changes.Add("deleted "+table+" "+row.Key+": "+Tell(row));
					AddClinics(tableShape,row);
				}
				foreach(KeyValuePair<string,List<int>> pair in sideResult.GetChanged(table)) {
					(Row rowBefore,Row rowAfter)=(sideResult.Before[table].Rows[pair.Key],sideResult.After[table].Rows[pair.Key]);
					refusalTry.Changes.Add("changed "+table+" "+pair.Key+": "+string.Join(", ",pair.Value.Select(x => tableShape.Columns[x]+" "+Shorten(rowBefore.Values[x])+" -> "+Shorten(rowAfter.Values[x]))));
					AddClinics(tableShape,rowBefore);
				}
			}
			if(sideResult.FilesBefore!=null && sideResult.FilesAfter!=null) {
				refusalTry.Changes.AddRange(sideResult.FilesAfter.Keys.Union(sideResult.FilesBefore.Keys).OrderBy(x => x,StringComparer.Ordinal)
					.Where(x => sideResult.FilesBefore.GetValueOrDefault(x)!=sideResult.FilesAfter.GetValueOrDefault(x))
					.Select(x => (!sideResult.FilesBefore.ContainsKey(x) ? "added" : sideResult.FilesAfter.ContainsKey(x) ? "changed" : "deleted")+" file "+x));
			}
			refusalTry.Clinics=sortedSetClinics.ToList();
		}

		private static bool IsEmpty(string? value) {
			return string.IsNullOrEmpty(value) || value=="0" || value.StartsWith("0001-01-01",StringComparison.Ordinal) || value.StartsWith("0000-00-00",StringComparison.Ordinal);
		}

		private static string Shorten(string? value) {
			value=(value??"NULL").Replace("\r"," ").Replace("\n"," ");
			return value.Length>80 ? value.Substring(0,80)+"..." : value;
		}
	}
}
