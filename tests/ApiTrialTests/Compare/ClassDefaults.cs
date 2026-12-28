// What a new row starts with in the program (docs/specs/api-class-defaults.tsv): a create of the OpenPMS API that leaves such a column empty is told as that (docs/specs/api-trial.md, 4.10).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace ApiTrialTests {
	public sealed class ClassDefaults {
		private readonly Dictionary<string,Dictionary<string,string>> _dictByTable;

		///<summary>Table, column, set by, value: those that the table class sets.</summary>
		public ClassDefaults(IEnumerable<string[]> rows) {
			_dictByTable=rows.Where(x => x[2]=="class").GroupBy(x => x[0],StringComparer.Ordinal)
				.ToDictionary(x => x.Key,x => x.ToDictionary(y => y[1],y => y[3],StringComparer.Ordinal),StringComparer.Ordinal);
		}

		public static ClassDefaults Read() {
			return new ClassDefaults(Tsv.Read(RepoFile.Find("docs","specs","api-class-defaults.tsv"),4));
		}

		///<summary>Those of the tables whose class sets something, for which nothing is known until a row was made through the API.</summary>
		public IEnumerable<string> GetTables(IEnumerable<string> tables) {
			return tables.Where(_dictByTable.ContainsKey);
		}

		///<summary>The differences, and beside those of a row that the routed side made what the class starts with.</summary>
		public List<Difference> AddHints(IEnumerable<Difference> differences,SideResult sideResultRouted) {
			return differences.Select(x => {
				string hint=GetHint(x,sideResultRouted);
				return hint=="" ? x : x.WithHint(hint);
			}).ToList();
		}

		private string GetHint(Difference difference,SideResult sideResultRouted) {
			if(!_dictByTable.TryGetValue(difference.Table,out Dictionary<string,string>? dictDefaults) || difference.KeyB=="" || !sideResultRouted.After.TryGetValue(difference.Table,out TableRows? tableRows)
				|| !tableRows.Rows.TryGetValue(difference.KeyB,out Row? row) || sideResultRouted.Before[difference.Table].Rows.ContainsKey(difference.KeyB))
			{
				return "";
			}
			IEnumerable<string> columns=difference.Kind==DifferenceKind.Value ? new[] { difference.Column } : difference.Kind==DifferenceKind.Added ? dictDefaults.Keys : Enumerable.Empty<string>();
			List<string> listEmpty=columns.Where(x => dictDefaults.ContainsKey(x) && IsEmpty(row.Values[tableRows.Shape.GetPosition(x)])).Select(x => x+" is empty, the class starts with "+dictDefaults[x]).ToList();
			return listEmpty.Count==0 ? "" : "(a new row: "+string.Join("; ",listEmpty)+")";
		}

		private static bool IsEmpty(string? value) {
			return value==null || value=="" || value=="0" || value=="00:00:00" || value.StartsWith("0001-01-01",StringComparison.Ordinal) || value.StartsWith("0000-00-00",StringComparison.Ordinal);
		}
	}
}
