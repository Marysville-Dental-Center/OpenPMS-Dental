// Which part of the program sends each save, and with which members: a body that is made at several places can lack at one of them what the API requires, and no comparison of the calls with
// the specification sees that. who-sends-(process).tsv, beside the result, has each way once, with the action that took it first.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace ApiTrialTests {
	public static class WhoSends {
		///<summary>The part of the program that sends: its own code, and the windows' at the end.</summary>
		private const int FRAMES=9;
		private static readonly HashSet<string> _hashSetWritten=new HashSet<string>(StringComparer.Ordinal);
		private static readonly object _lock=new object();

		///<summary>From the one that calls the API back to the click, "A.Do < B.Press". What only carries requests is left out.</summary>
		public static string GetWay(StackTrace stackTrace) {
			return string.Join(" < ",stackTrace.GetFrames().Select(x => x.GetMethod()).Where(IsOfProgram).Select(x => GetName(x!)).Take(FRAMES));
		}

		private static bool IsOfProgram(MethodBase? methodBase) {
			string name=methodBase?.DeclaringType?.FullName??"";
			return (name.StartsWith("OpenPmsDental",StringComparison.Ordinal) || name.StartsWith("ApiTrialTests.Actions.",StringComparison.Ordinal))
				&& !new[] { "ApiTransport","ApiSession","ApiConnection","ApiKeptSaves" }.Any(x => name.StartsWith("OpenPmsDentalBusiness.Api."+x,StringComparison.Ordinal));
		}

		///<summary>"ReferralSaves.Create"; of a lambda or an asynchronous method the method that it stands in.</summary>
		public static string GetName(MethodBase methodBase) {
			Type type=methodBase.DeclaringType!;
			string name=methodBase.Name;
			while(type.Name.StartsWith("<",StringComparison.Ordinal) && type.DeclaringType!=null) {
				name=type.Name.StartsWith("<>",StringComparison.Ordinal) ? name : type.Name;
				type=type.DeclaringType;
			}
			int end=name.StartsWith("<",StringComparison.Ordinal) ? name.IndexOf('>',1) : -1;
			return type.Name+"."+(end>1 ? name.Substring(1,end-1) : name);
		}

		///<summary>The names of the members, those of a file's JSON part too; never a value.</summary>
		public static string GetMembers(byte[]? arrayBody) {
			if(arrayBody==null || arrayBody.Length==0) {
				return "";
			}
			if(arrayBody[0]!=(byte)'{') {
				return "(file)";
			}
			try {
				using JsonDocument jsonDocument=JsonDocument.Parse(arrayBody);
				return string.Join(",",jsonDocument.RootElement.EnumerateObject().Select(x => x.Name).OrderBy(x => x,StringComparer.Ordinal));
			}
			catch(JsonException) {
				return "(no JSON)";
			}
		}

		public static void Note(string operationId,int status,byte[]? arrayBody,string way,string actionName) {
			string what=string.Join("\t",operationId,status.ToString(CultureInfo.InvariantCulture),GetMembers(arrayBody),way);
			lock(_lock) {
				if(!_hashSetWritten.Add(what)) {
					return;
				}
				string path=Path.Combine(TrialResult.GetFolder(),"who-sends-"+Environment.ProcessId.ToString(CultureInfo.InvariantCulture)+".tsv");
				File.AppendAllText(path,what+"\t"+actionName.Replace('\t',' ')+"\r\n");
			}
		}
	}
}
