// One thing the two sides did differently.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Text.RegularExpressions;

namespace ApiTrialTests {
	public enum DifferenceKind {
		///<summary>A column's value.</summary>
		Value,
		///<summary>A row only one side added.</summary>
		Added,
		///<summary>A row only one side deleted.</summary>
		Deleted,
		///<summary>What another computer would hear (signalod).</summary>
		Signal,
		///<summary>The same lines of the Audit Trail in another order.</summary>
		Order,
		///<summary>The call's answer, a message or a question.</summary>
		Said,
		///<summary>A request sent again, or without the permission, that did not do what it should.</summary>
		Request,
		///<summary>A file under the image folder: missing on one side, or with other bytes.</summary>
		File,
		///<summary>Of a read (READS-G10): a row that only the program's own way has. One that only the API's answer has is Added.</summary>
		Missing,
		///<summary>Of a read: a column, a field or a table that one way has not, or whose value the API's answer leaves out.</summary>
		Column,
		///<summary>Of a read: the same column with values of another type.</summary>
		Type,
		///<summary>Of a read: the API refused a user who may see it, or answered one who may not.</summary>
		Refused,
		///<summary>Of a read: a row that was written while it was read.</summary>
		Wrote,
	}

	public sealed class Difference {
		public DifferenceKind Kind { get; }
		public string Table { get; }
		public string Column { get; }
		public string KeyA { get; }
		public string KeyB { get; }
		///<summary>The direct side's value; "" where it has none, "NULL" for NULL.</summary>
		public string ValueA { get; }
		public string ValueB { get; }
		///<summary>What it looks like, for the reader: a rounding, the key of another table.</summary>
		public string Hint { get; }
		///<summary>Of a file that one side left when its row went, and the other side deleted: its path in that side's image folder. "" for any other difference.</summary>
		public string FileLeft { get; set; }="";

		public Difference(DifferenceKind kind,string table,string column,string keyA,string keyB,string? valueA,string? valueB,string hint="") {
			Kind=kind;
			Table=table;
			Column=column;
			KeyA=keyA;
			KeyB=keyB;
			ValueA=valueA??"NULL";
			ValueB=valueB??"NULL";
			Hint=hint;
		}

		///<summary>The same empty value in another form: a row of an earlier version keeps its 0000-00-00 or NULL, and the program, which writes the whole row, makes it 0001-01-01 or "".</summary>
		public bool IsEmptyForm => Kind==DifferenceKind.Value && (ValueA=="" && ValueB=="NULL"
			|| ValueA.StartsWith("0001-01-01",StringComparison.Ordinal) && (ValueB=="NULL" || ValueB.StartsWith("0000-00-00",StringComparison.Ordinal)));

		///<summary>With the reads on, by the rule that a read writes nothing: a module that opens leaves its line in the audit trail by the service, for an action that opened none on the other side too, and
		///the empty row of patientnote and the name of the patient's folder, which the program's own way makes as it opens, come with the first save that needs them.</summary>
		public bool IsOfReads => Kind==DifferenceKind.Added && Table=="securitylog" && ValueA=="" && Regex.IsMatch(ValueB,"^PermType=[1-7],") && !ValueB.Contains("LogText=",StringComparison.Ordinal)
			|| Kind==DifferenceKind.Added && Table=="patientnote" && ValueB=="" && Regex.IsMatch(ValueA,"^PatNum=[0-9]+, OrthoMonthsTreatOverride=-1, SecDateTEntry=[^,]*, SecDateTEdit=[^,]*$")
			|| Kind==DifferenceKind.Value && Table=="patient" && Column=="ImageFolder" && ValueA!="" && ValueB==""
			|| Kind==DifferenceKind.Value && Table=="securitylog" && Column=="LogSource" && ValueA=="0" && ValueB=="100"//a line that the program told: LogSources.ToldByClient (READS-SETUP)
			|| Kind==DifferenceKind.Said && ValueA.Contains("missing/invalid data is fixed",StringComparison.Ordinal) && Regex.Replace(ValueA,"\\s","")==Regex.Replace(ValueB,"\\s","");//the same list, with a space behind each comma

		public Difference WithHint(string hint) {
			return new Difference(Kind,Table,Column,KeyA,KeyB,ValueA,ValueB,(Hint+" "+hint).Trim()) { FileLeft=FileLeft };
		}

		public override string ToString() {
			string where=Table+(Column=="" ? "" : "."+Column)+(KeyA=="" && KeyB=="" ? "" : " (row "+(KeyA=="" ? "none" : KeyA)+" direct, "+(KeyB=="" ? "none" : KeyB)+" routed)");
			return Kind+" "+where+": direct ["+ValueA+"], routed ["+ValueB+"]"+(Hint=="" ? "" : " "+Hint);
		}
	}
}
