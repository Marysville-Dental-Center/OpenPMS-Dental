// Requests that somebody wrote for a run of refusals (docs/specs/api-trial.md, 4.11): for operations that no window sends and nobody can make from their types, and for rights that must be enough.
// They are in a file outside the repository, which OPMS_API_TRIAL_BY_HAND names: what they are after is told in no public place.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ApiTrialTests {
	public sealed class RefusalStep {
		public string OperationId { get; set; }="";
		public string Path { get; set; }="";
		public JsonObject? Body { get; set; }
	}

	public sealed class RefusalByHand {
		public string Area { get; set; }="";
		public string Name { get; set; }="";
		///<summary>As RefusalRights.Set takes them. Null: every right but those that the specification names for the operation.</summary>
		public string? Rights { get; set; }
		///<summary>True when the rights are enough.</summary>
		public bool MustBeDone { get; set; }
		///<summary>The last one is tried. Those before it are sent by the administrator and must be done.</summary>
		public List<RefusalStep> Steps { get; set; }=new List<RefusalStep>();

		public static List<RefusalByHand> Read(string path) {
			return JsonSerializer.Deserialize<List<RefusalByHand>>(File.ReadAllText(path))??new List<RefusalByHand>();
		}

		///<summary>In a path or a body: &lt;key:PatNum&gt; the newest row's key, &lt;pref:Name&gt; a setting's value and &lt;flip:Name&gt; the other one of 0 and 1, &lt;answer:Name&gt; the field of an earlier answer. A
		///key that is a whole value of the body stands there as a number.</summary>
		public static string Fill(string text,Func<string,long> funcGetKey,Func<string,string> funcGetPref,IReadOnlyList<string> answers) {
			//JsonObject writes < and > as \u003C and \u003E
			text=text.Replace("\\u003C","<",StringComparison.OrdinalIgnoreCase).Replace("\\u003E",">",StringComparison.OrdinalIgnoreCase);
			string Get(string kind,string name) {
				switch(kind) {
					case "key":
						return funcGetKey(name).ToString(CultureInfo.InvariantCulture);
					case "pref":
						return funcGetPref(name);
					case "flip":
						return funcGetPref(name)=="0" ? "1" : "0";
					default:
						return answers.Reverse().Select(x => Find(JsonNode.Parse(x),name)).FirstOrDefault(x => x!=null)?.ToString()??throw new InvalidOperationException("No answer before it has "+name+".");
				}
			}
			text=Regex.Replace(text,"\"<(key|answer):([A-Za-z0-9]+)>\"",x => x.Groups[2].Value.EndsWith("Num",StringComparison.Ordinal) ? Get(x.Groups[1].Value,x.Groups[2].Value)
				: JsonSerializer.Serialize(Get(x.Groups[1].Value,x.Groups[2].Value)),RegexOptions.CultureInvariant);
			return Regex.Replace(text,"<(key|pref|flip|answer):([A-Za-z0-9]+)>",x => Get(x.Groups[1].Value,x.Groups[2].Value),RegexOptions.CultureInvariant);
		}

		private static JsonNode? Find(JsonNode? jsonNode,string name) {
			if(!(jsonNode is JsonObject jsonObject)) {
				return null;
			}
			return jsonObject[name]??jsonObject.Select(x => Find(x.Value,name)).FirstOrDefault(x => x!=null);
		}
	}
}
