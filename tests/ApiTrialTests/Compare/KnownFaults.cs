// Faults of one build of the service that are known and corrected in a later one: KnownFaults/<commit>.tsv. They allow nothing: the action fails, and the report says of each
// difference whether a known fault explains it. A fault that no longer appears fails too, so the list never outlives its build.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ApiTrialTests {
	public sealed class KnownFault {
		///<summary>The area in which it is met, * for any.</summary>
		public string Area="";
		///<summary>The action's name, with the old row it ran on: * for any text.</summary>
		public string Action="*";
		///<summary>* for any.</summary>
		public string OperationId="";
		///<summary>The HTTP status, with * for any digits: 500, 4*. With ? at the end the fault is met only in the case that What names.</summary>
		public string Status="";
		public string What="";
		///<summary>The differences it makes, as the report writes them (Difference.ToString), with * for any text and # for any digits. One that begins with ~ holds only when both sides have
		///the same characters, in another order. Without any it explains nothing.</summary>
		public string[] Differences=Array.Empty<string>();
		///<summary>From the private list, outside the repository.</summary>
		public bool IsPrivate;
		///<summary>Between two of them in the list.</summary>
		public const string SEPARATOR=" ;; ";

		///<summary>Another call of the operation proves nothing about it.</summary>
		public bool IsSometimes => Status.EndsWith("?",StringComparison.Ordinal);

		public bool IsOf(string area) {
			return Area=="*" || Area==area;
		}

		public bool Explains(string area,string action,Difference difference) {
			return IsOf(area) && AllowedDifference.IsLike(action,Action) && Differences.Any(x => IsLike(x,difference));
		}

		private static bool IsLike(string pattern,Difference difference) {
			bool isOrder=pattern.StartsWith("~",StringComparison.Ordinal);
			return AllowedDifference.IsLike(difference.ToString(),isOrder ? pattern.Substring(1) : pattern)
				&& (!isOrder || GetCharacters(difference.ValueA).SequenceEqual(GetCharacters(difference.ValueB)));
		}

		///<summary>In no order, and without the numbers of rows ("eForm #12"): each side has its own.</summary>
		private static IEnumerable<char> GetCharacters(string value) {
			return Regex.Replace(value,@"#\d+","#").OrderBy(x => x);
		}

		///<summary>request: as RequestRecorder describes it, "operation status request ID".</summary>
		public bool IsMetBy(string request) {
			string[] arrayParts=request.Split(' ');
			return arrayParts.Length>=2 && IsCalledBy(request) && Regex.IsMatch(arrayParts[1],"^"+Regex.Escape(Status.TrimEnd('?')).Replace(@"\*",@"\d*")+"$");
		}

		public bool IsCalledBy(string request) {
			return OperationId=="*" || request.StartsWith(OperationId+" ",StringComparison.Ordinal);
		}

		public override string ToString() {
			return (IsPrivate ? "private list: " : "")+OperationId+" "+Status+": "+What;
		}
	}

	public sealed class KnownFaults {
		public string Commit { get; }
		public List<KnownFault> Entries { get; }=new List<KnownFault>();

		public KnownFaults(string commit) {
			Commit=commit;
		}

		///<summary>The path of a second list of the same form, outside the repository. What it explains is counted by itself in the result.</summary>
		public const string VARIABLE_PRIVATE="OPMS_API_TRIAL_PRIVATE_FAULTS";

		public bool HasPrivateList { get; private set; }

		///<summary>Area, action, operation, status, what, differences. A build without a file has no known faults. pathPrivate: "" for none; one that is not there is an error.</summary>
		public static KnownFaults Read(string commit,string pathPrivate="") {
			KnownFaults knownFaults=new KnownFaults(commit);
			string path=Path.Combine(RepoFile.Find("tests","ApiTrialTests","KnownFaults"),commit+".tsv");
			if(File.Exists(path)) {
				knownFaults.Entries.AddRange(ReadEntries(path,false));
			}
			if(pathPrivate!="") {
				knownFaults.HasPrivateList=true;
				knownFaults.Entries.AddRange(ReadEntries(pathPrivate,true));//after the others: what they explain is not counted as private
			}
			return knownFaults;
		}

		private static IEnumerable<KnownFault> ReadEntries(string path,bool isPrivate) {
			return Tsv.Read(path,6).Select(x => new KnownFault { Area=x[0],Action=x[1],OperationId=x[2],Status=x[3],What=x[4],IsPrivate=isPrivate,
				Differences=x[5].Split(new[] { KnownFault.SEPARATOR },StringSplitOptions.RemoveEmptyEntries) });
		}

		///<summary>The status of the one entry that is no answer's but a class of values: Difference.IsEmptyForm.</summary>
		public const string EMPTY_FORMS="empty";

		public bool HasEmptyForms => Entries.Any(x => x.Status==EMPTY_FORMS);

		///<summary>The fault that makes this one difference, "" when none does. A fault explains only the differences it names, and only when the action met it: another difference of the
		///same action stays unexplained.</summary>
		public string Explain(string area,string action,IReadOnlyCollection<string> collectionRequests,Difference difference) {
			return FindFor(area,action,collectionRequests,difference)?.ToString()??"";
		}

		///<summary>As Explain: the fault itself, null when none makes this difference.</summary>
		public KnownFault? FindFor(string area,string action,IReadOnlyCollection<string> collectionRequests,Difference difference) {
			return Entries.FirstOrDefault(x => x.Explains(area,action,difference) && collectionRequests.Any(x.IsMetBy));
		}

		///<summary>Two at once are compared with both orders: the nearer one leaves fewer differences that no fault explains, and with as many of them the one with fewer in all. The first one
		///when they are alike.</summary>
		public List<Difference> GetNearer(string area,string action,IReadOnlyCollection<string> collectionRequests,List<Difference> listDifferences,List<Difference> listDifferencesOther) {
			int CountUnexplained(List<Difference> list) {
				return list.Count(x => Explain(area,action,collectionRequests,x)=="");
			}
			return (CountUnexplained(listDifferencesOther),listDifferencesOther.Count).CompareTo((CountUnexplained(listDifferences),listDifferences.Count))<0 ? listDifferencesOther : listDifferences;
		}

		///<summary>For the report, beside an action that failed: faults of its operations whose differences nobody has written down yet. They explain nothing.</summary>
		public List<string> Find(string area,string action,IReadOnlyCollection<string> collectionRequests) {
			return Entries.Where(x => x.Differences.Length==0 && x.IsOf(area) && AllowedDifference.IsLike(action,x.Action) && collectionRequests.Any(x.IsMetBy))
				.Select(x => "to look at, it explains nothing by itself: a known fault of the service at "+Commit+": "+x).ToList();
		}

		///<summary>Those whose operation was called in the area and did not show the fault. One that is met only sometimes is not judged, one of any operation is judged only in the area it names, and
		///a class of values is no answer's: the report counts what it explained.</summary>
		public List<string> GetGone(string area,IReadOnlyCollection<string> collectionRequests) {
			return Entries.Where(x => x.IsOf(area) && x.Status!=EMPTY_FORMS && !x.IsSometimes && (x.OperationId!="*" || x.Area!="*") && collectionRequests.Any(x.IsCalledBy) && !collectionRequests.Any(x.IsMetBy))
				.Select(x => "a known fault that is gone, take it off "+(x.IsPrivate ? "its list" : "KnownFaults/"+Commit+".tsv")+": "+x).ToList();
		}
	}
}
