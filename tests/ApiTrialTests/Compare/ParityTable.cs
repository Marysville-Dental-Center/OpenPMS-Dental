// The parity tables of the port notes: which differences have a verdict (docs/specs/api-migration.md, section 8).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ApiTrialTests {
	public static class ParityTable {
		///<summary>The verdict of each numbered row, by "PROC 8" (number 8 of MA-ROUTE-PROC.md).</summary>
		public static Dictionary<string,string> Read(string folderPortNotes) {
			Dictionary<string,string> dictVerdicts=new Dictionary<string,string>(StringComparer.Ordinal);
			foreach(string path in Directory.GetFiles(folderPortNotes,"MA-ROUTE-*.md")) {
				string note=Path.GetFileNameWithoutExtension(path).Substring("MA-ROUTE-".Length);
				bool isParityTable=false;
				foreach(string line in File.ReadLines(path)) {
					string[] arrayCells=line.StartsWith("|",StringComparison.Ordinal) ? line.Trim().Trim('|').Split('|').Select(x => x.Trim()).ToArray() : Array.Empty<string>();
					if(arrayCells.Length<3) {
						isParityTable=false;
					}
					else if(arrayCells[0]=="#") {
						isParityTable=arrayCells.Last()=="Verdict";
					}
					else if(isParityTable && int.TryParse(arrayCells[0],out int _)) {
						dictVerdicts.Add(note+" "+arrayCells[0],arrayCells.Last());
					}
				}
			}
			return dictVerdicts;
		}

		///<summary>As IsReason, and also what only follows from another row of the same note ("FOLLOWS FROM 4: ..."), when that row's own verdict is a reason.</summary>
		public static bool IsReason(string parityRow,IReadOnlyDictionary<string,string> dictVerdicts) {
			if(!dictVerdicts.TryGetValue(parityRow,out string? verdict)) {
				return false;
			}
			Match match=Regex.Match(verdict,"^follows from ([0-9]+)\\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
			return match.Success ? dictVerdicts.TryGetValue(parityRow.Split(' ')[0]+" "+match.Groups[1].Value,out string? verdictOther) && IsReason(verdictOther) : IsReason(verdict);
		}

		///<summary>Only a bug the move fixes or a decision of the owner allows a difference; a row still to be closed allows nothing.</summary>
		public static bool IsReason(string verdict) {
			return new[] { "bug","owner","the owner","decision" }.Any(x => verdict.StartsWith(x,StringComparison.OrdinalIgnoreCase)) && verdict.IndexOf("close",StringComparison.OrdinalIgnoreCase)<0;
		}
	}
}
