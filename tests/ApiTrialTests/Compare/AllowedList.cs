// The differences a parity table explains (docs/specs/api-trial.md, 4.5): Allowed/<area>.tsv, one row each.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ApiTrialTests {
	public sealed class AllowedDifference {
		///<summary>The action's name, or * for every action of the area.</summary>
		public string Action="";
		public DifferenceKind Kind;
		public string Table="";
		///<summary>"" for a whole row, a signal, an order or a line said.</summary>
		public string Column="";
		///<summary>With * for any text and # for any digits. So a "#" of the text itself, as in "patient #12", is not met by "#": write "patient *".</summary>
		public string ValueA="";
		public string ValueB="";
		///<summary>The row of the parity table, "PROC 8" for number 8 of docs/port-notes/MA-ROUTE-PROC.md.</summary>
		public string ParityRow="";
		public bool HasHappened;

		public bool IsFor(string action) {
			return Action=="*" || Action==action;
		}

		public bool Allows(string action,Difference difference) {
			return IsFor(action) && Kind==difference.Kind && Table==difference.Table && IsLike(difference.Column,Column) && IsLike(difference.ValueA,ValueA) && IsLike(difference.ValueB,ValueB)
				&& !IsFailureHidden(difference.ValueA,ValueA) && !IsFailureHidden(difference.ValueB,ValueB);
		}

		///<summary>What two people said stands in one line, and a * may stand for any part of it. Not for a failure: only an entry that names one allows it.</summary>
		private static bool IsFailureHidden(string value,string pattern) {
			return value.Contains(SideHost.FAILED,StringComparison.Ordinal) && !pattern.Contains(SideHost.FAILED,StringComparison.Ordinal);
		}

		///<summary>pattern: * for any text, # for any digits.</summary>
		public static bool IsLike(string value,string pattern) {
			return Regex.IsMatch(value,"^"+Regex.Escape(pattern).Replace(@"\*",".*").Replace(@"\#",@"\d+")+"$",RegexOptions.Singleline|RegexOptions.CultureInvariant);
		}

		public override string ToString() {
			return string.Join(" | ",Action,Kind,Table,Column,ValueA,ValueB,ParityRow);
		}
	}

	public sealed class AllowedList {
		public List<AllowedDifference> Entries { get; }=new List<AllowedDifference>();

		///<summary>Action, kind, table, column, direct value, routed value, parity row.</summary>
		public static AllowedList Read(string path) {
			AllowedList allowedList=new AllowedList();
			allowedList.Entries.AddRange(Tsv.Read(path,7).Select(x => new AllowedDifference { Action=x[0],Kind=(DifferenceKind)Enum.Parse(typeof(DifferenceKind),x[1]),Table=x[2],Column=x[3],
				ValueA=x[4],ValueB=x[5],ParityRow=x[6] }));
			return allowedList;
		}

		///<summary>All files of a folder (Allowed/Reads), one after the other; none for "". More folders: with | between them. A folder inside is not read with it.</summary>
		public static AllowedList ReadFolder(string folder) {
			AllowedList allowedList=new AllowedList();
			if(folder!="") {
				allowedList.Entries.AddRange(folder.Split('|').SelectMany(x => System.IO.Directory.GetFiles(x,"*.tsv").OrderBy(y => y,StringComparer.Ordinal)).SelectMany(x => Read(x).Entries));
			}
			return allowedList;
		}

		///<summary>KnownFaults/Reads/(build of the service).tsv, in the same form: its last column says when it is corrected. They allow nothing. None for "" and for a build without a file.</summary>
		public static AllowedList ReadIfThere(string path) {
			return path!="" && System.IO.File.Exists(path) ? Read(path) : new AllowedList();
		}

		///<summary>The differences no entry allows.</summary>
		public List<Difference> GetNotAllowed(string action,IEnumerable<Difference> differences) {
			List<Difference> listNotAllowed=new List<Difference>();
			foreach(Difference difference in differences) {
				AllowedDifference? allowedDifference=Entries.FirstOrDefault(x => x.Allows(action,difference));
				if(allowedDifference==null) {
					if(RoutedConnection.IsReadsOn && difference.IsOfReads) {
						continue;
					}
					listNotAllowed.Add(difference);
				}
				else {
					allowedDifference.HasHappened=true;
				}
			}
			if(RoutedConnection.IsReadsOn) {//the time of the write that gave the patient's folder its name
				HashSet<string> hashSetKeys=differences.Where(x => x.IsOfReads && x.Column=="ImageFolder").Select(x => x.KeyA).ToHashSet();
				listNotAllowed.RemoveAll(x => x.Kind==DifferenceKind.Value && x.Table=="patient" && x.Column=="DateTStamp" && hashSetKeys.Contains(x.KeyA));
			}
			return listNotAllowed;
		}

		///<summary>A fault that the harness itself notes, as that the program breaks on the direct side: only an entry of this very action with these very words explains it, never one with * for the action or
		///the text.</summary>
		public bool IsFaultExplained(string action,string fault) {
			AllowedDifference? allowedDifference=Entries.FirstOrDefault(x => x.Action==action && x.Kind==DifferenceKind.Said && x.Table=="said" && x.ValueA==fault && x.ValueB=="");
			if(allowedDifference==null) {
				return false;
			}
			allowedDifference.HasHappened=true;
			return true;
		}

		///<summary>The entries whose actions ran without the difference: the API or the parity table is out of date. isPart: only some actions ran, so an entry of every action need not happen.
		///A row's own time beside a change of the row that did happen is not missed: whether the change moved the time depends on what the row had before, so on the day's practice.</summary>
		public List<AllowedDifference> GetNotSeen(ICollection<string> collectionActionsRun,bool isPart=false) {
			return Entries.Where(x => !x.HasHappened && !(isPart && x.Action=="*") && collectionActionsRun.Any(x.IsFor)
				&& !(x.Column=="DateTStamp" && Entries.Exists(y => y.HasHappened && y.Action==x.Action && y.Table==x.Table && y.ParityRow==x.ParityRow))).ToList();
		}
	}
}
