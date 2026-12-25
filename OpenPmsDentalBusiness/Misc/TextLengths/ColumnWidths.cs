// TEXT-LENGTHS (docs/specs/text-lengths.md): what each text column of the database holds. The table is column-widths.txt beside this file, written from
// db/init/new-database.sql by tools/column_widths.py; ColumnWidthsTests checks it against that file.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace OpenPmsDentalBusiness {
	///<summary>What a text column holds: a number of characters (varchar, char) or of bytes in UTF-8 (text and its kin). Immutable.</summary>
	public sealed class ColumnWidth {
		public string Table { get; }
		public string Column { get; }
		public long Max { get; }
		public bool IsBytes { get; }

		public ColumnWidth(string table,string column,long max,bool isBytes) {
			Table=table;
			Column=column;
			Max=max;
			IsBytes=isBytes;
		}

		///<summary>The text's length as the column counts it: a character beyond U+FFFF, two in C#, is one.</summary>
		public long GetLength(string? text) {
			if(string.IsNullOrEmpty(text)) {
				return 0;
			}
			if(IsBytes) {
				return Encoding.UTF8.GetByteCount(text);
			}
			long length=text.Length;
			for(int i=1;i<text.Length;i++) {
				if(char.IsSurrogatePair(text[i-1],text[i])) {
					length--;
					i++;
				}
			}
			return length;
		}

		public bool Fits(string? text) {
			//Most texts are far shorter than their column: no counting then. A char is at most three bytes (a pair is four for two).
			return text==null || text.Length<=(IsBytes ? Max/3 : Max) || GetLength(text)<=Max;
		}

		public override string ToString() {
			return Table+"."+Column;
		}
	}

	///<summary>Stateless but for the table, which is read once.</summary>
	public static class ColumnWidths {
		private const string RESOURCE="OpenPmsDentalBusiness.column-widths.txt";
		private static readonly Lazy<Dictionary<string,ColumnWidth>> _lazyWidths=new Lazy<Dictionary<string,ColumnWidth>>(Read);

		public static IReadOnlyCollection<ColumnWidth> All => _lazyWidths.Value.Values;

		///<summary>Null for a column that is not a text column, or not in the database this build knows.</summary>
		public static ColumnWidth? Find(string table,string column) {
			return _lazyWidths.Value.TryGetValue(table+"."+column,out ColumnWidth? columnWidth) ? columnWidth : null;
		}

		///<summary>Throws ArgumentException for a column that is not a text column.</summary>
		public static ColumnWidth Get(string table,string column) {
			return Find(table,column)??throw new ArgumentException(table+"."+column+" is not a text column of the database.",nameof(column));
		}

		///<summary>By the class of the row and its field: ColumnWidths.Get&lt;RxPat&gt;(nameof(RxPat.Sig)).</summary>
		public static ColumnWidth Get<T>(string column) where T:TableBase {
			return Get(CrudTableAttribute.GetTableName(typeof(T)),column);
		}

		private static Dictionary<string,ColumnWidth> Read() {
			using Stream stream=typeof(ColumnWidths).Assembly.GetManifestResourceStream(RESOURCE)
				??throw new InvalidOperationException(RESOURCE+" is not in the program.");
			using StreamReader streamReader=new StreamReader(stream,Encoding.UTF8);
			return Parse(streamReader.ReadToEnd());
		}

		///<summary>A table's name on a line of its own, then a line per width: a tab, the number with c or b, and the columns.</summary>
		internal static Dictionary<string,ColumnWidth> Parse(string text) {
			Dictionary<string,ColumnWidth> dictWidths=new Dictionary<string,ColumnWidth>(StringComparer.OrdinalIgnoreCase);
			string table="";
			foreach(string line in text.Split('\n')) {
				string lineTrimmed=line.TrimEnd('\r');
				if(!lineTrimmed.StartsWith('\t')) {
					table=lineTrimmed;
					continue;
				}
				string[] arrayWords=lineTrimmed.Substring(1).Split(' ');
				long max=long.Parse(arrayWords[0].Substring(0,arrayWords[0].Length-1),NumberStyles.None,CultureInfo.InvariantCulture);
				for(int i=1;i<arrayWords.Length;i++) {
					dictWidths.Add(table+"."+arrayWords[i],new ColumnWidth(table,arrayWords[i],max,isBytes:arrayWords[0].EndsWith('b')));
				}
			}
			return dictWidths;
		}
	}
}
