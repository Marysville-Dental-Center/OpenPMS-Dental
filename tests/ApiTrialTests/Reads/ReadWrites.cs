// READS-G10: what was written while something was only read. By design that is one line of the Audit Trail for each patient or report that is opened, once within 30 minutes (docs/specs/api-reads.md,
// section 4); a read names the permission types of its lines (ReadTrial.Writes). Everything else is a fault. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace ApiTrialTests.Reads {
	///<summary>A line of the Audit Trail: who opened what. Its time and number are not compared.</summary>
	public sealed class LineWritten:IEquatable<LineWritten> {
		public string PermType { get; }
		public string UserNum { get; }
		public string PatNum { get; }
		public string LogText { get; }

		public LineWritten(string permType,string userNum,string patNum,string logText) {
			PermType=permType;
			UserNum=userNum;
			PatNum=patNum;
			LogText=logText;
		}

		public bool Equals(LineWritten? other) {
			return other!=null && ToString()==other.ToString();
		}

		public override bool Equals(object? obj) {
			return Equals(obj as LineWritten);
		}

		public override int GetHashCode() {
			return StringComparer.Ordinal.GetHashCode(ToString());
		}

		public override string ToString() {
			return "PermType="+PermType+", UserNum="+UserNum+", PatNum="+PatNum+", "+LogText;
		}
	}

	///<summary>What one call wrote.</summary>
	public sealed class ReadWritten {
		public List<LineWritten> Lines { get; }=new List<LineWritten>();
		///<summary>Of every other table: "table: 1 added".</summary>
		public List<string> Others { get; }=new List<string>();

		///<summary>securityloghash has a row for each line, and says nothing by itself.</summary>
		public static ReadWritten From(SideResult sideResult) {
			ReadWritten readWritten=new ReadWritten();
			foreach(string table in sideResult.After.Keys) {
				List<Row> listAdded=sideResult.GetAdded(table);
				int countDeleted=sideResult.GetDeleted(table).Count;
				List<string> listChanged=sideResult.GetChanged(table).Values.SelectMany(x => x).Distinct().Select(x => sideResult.After[table].Shape.Columns[x]).ToList();
				if(table=="securitylog") {
					TableShape tableShape=sideResult.After[table].Shape;
					readWritten.Lines.AddRange(listAdded.Select(x => new LineWritten(x.Values[tableShape.GetPosition("PermType")]??"",x.Values[tableShape.GetPosition("UserNum")]??"",
						x.Values[tableShape.GetPosition("PatNum")]??"",x.Values[tableShape.GetPosition("LogText")]??"")));
				}
				else if(listAdded.Count>0 && table!="securityloghash") {
					readWritten.Others.Add(table+": "+listAdded.Count+" added");
				}
				if(countDeleted>0) {
					readWritten.Others.Add(table+": "+countDeleted+" deleted");
				}
				if(listChanged.Count>0) {
					readWritten.Others.Add(table+": "+string.Join(", ",listChanged)+" changed");
				}
			}
			return readWritten;
		}
	}

	///<summary>Holds the lines of one user's calls through the API against the program's own, over all cases of a read: the same patient may be opened by several.</summary>
	public sealed class ReadWrites {
		private readonly TimeSpan _timeSpanOnce;
		private const string TABLE="securitylog";
		private readonly HashSet<string> _hashSetPermTypes;
		private readonly bool _isLineEachTime;
		private readonly bool _isReread;
		private readonly bool _isLineEachHour;
		private readonly bool _isRawReport;
		private readonly List<(LineWritten line,DateTime dateTime)> _listLinesRouted=new List<(LineWritten line,DateTime dateTime)>();

		///<param name="permTypes">As the database has them, by number.</param>
		///<param name="isLineEachTime">ReadTrial.IsLineEachTime.</param>
		///<param name="isReread">ReadTrial.IsReread.</param>
		///<param name="isLineEachHour">ReadTrial.IsLineEachHour.</param>
		///<param name="isRawReport">ReadTrial.IsRawReport.</param>
		public ReadWrites(IEnumerable<string> permTypes,bool isLineEachTime=false,bool isReread=false,bool isLineEachHour=false,bool isRawReport=false) {
			_isRawReport=isRawReport;
			_isLineEachHour=isLineEachHour;
			_timeSpanOnce=isLineEachHour ? TimeSpan.FromHours(1) : TimeSpan.FromMinutes(30);
			_isLineEachTime=isLineEachTime;
			_isReread=isReread;
			_hashSetPermTypes=new HashSet<string>(permTypes,StringComparer.Ordinal);
		}

		///<summary>A read whose line comes once within 30 minutes, or that can be reread without a line, is asked once more through the API, right after the first time; any other once each way. A report is not: its
		///next case runs it again within the hour.</summary>
		public bool IsAskedAgain => _hashSetPermTypes.Count>0 && (!_isLineEachTime || _isReread) && !_isLineEachHour;

		///<summary>Each reading through the API is an opening (ReadCase.IsOpenedTwice), so each has the program's line.</summary>
		public List<Difference> JudgeOpenings(ReadWritten direct,IReadOnlyList<(ReadWritten written,DateTime dateTime)> listRouted) {
			ReadWritten readWrittenLines=new ReadWritten();
			readWrittenLines.Lines.AddRange(direct.Lines);
			return listRouted.SelectMany((x,index) => Judge(index==0 ? direct : readWrittenLines,new[] { x })).ToList();
		}

		///<summary>listRouted: what each call through the API wrote, in order, with its time. direct: what the program's own way wrote, which has a line each time. isRefused: the API refused the user, who then
		///has no line.</summary>
		public List<Difference> Judge(ReadWritten direct,IReadOnlyList<(ReadWritten written,DateTime dateTime)> listRouted,bool isRefused=false) {
			List<Difference> listDifferences=new List<Difference>();
			listDifferences.AddRange(direct.Others.Select(x => new Difference(DifferenceKind.Wrote,x.Split(':')[0],"","","",x,"")));
			listDifferences.AddRange(direct.Lines.Where(x => !_hashSetPermTypes.Contains(x.PermType)).Select(x => new Difference(DifferenceKind.Wrote,TABLE,"","","",x.ToString(),"","(not a line this read may write)")));
			List<LineWritten> listLinesToFind=direct.Lines.Where(x => _hashSetPermTypes.Contains(x.PermType)).ToList();
			if(_isRawReport) {
				listDifferences.AddRange(JudgeRawReport(listRouted,isRefused));
				return listDifferences;
			}
			if(_isLineEachTime) {
				_listLinesRouted.Clear();//those of the case before say nothing about this one
			}
			foreach((ReadWritten written,DateTime dateTime) in listRouted) {
				listDifferences.AddRange(written.Others.Select(x => new Difference(DifferenceKind.Wrote,x.Split(':')[0],"","","","",x)));
				foreach(LineWritten lineWritten in written.Lines) {
					if(!_hashSetPermTypes.Contains(lineWritten.PermType)) {
						listDifferences.Add(new Difference(DifferenceKind.Wrote,TABLE,"","","","",lineWritten.ToString(),"(not a line this read may write)"));
						continue;
					}
					if(WasWritten(lineWritten,dateTime)) {
						listDifferences.Add(new Difference(DifferenceKind.Wrote,TABLE,"","","","",lineWritten.ToString(),_isReread ? "(a reread writes no second one)" : _isLineEachTime ? "(a second one for the same showing)" : "(a second one within "+_timeSpanOnce.TotalMinutes+" minutes)"));
					}
					else if(!listLinesToFind.Contains(lineWritten)) {
						listDifferences.Add(new Difference(DifferenceKind.Wrote,TABLE,"","","","",lineWritten.ToString(),"(the program's own way writes no such line)"));
					}
					_listLinesRouted.Add((lineWritten,dateTime));
				}
			}
			DateTime dateTimeLast=listRouted.Count==0 ? DateTime.MinValue : listRouted[listRouted.Count-1].dateTime;
			listDifferences.AddRange(listLinesToFind.Distinct().Where(x => !_listLinesRouted.Exists(y => y.line.Equals(x) && dateTimeLast-y.dateTime<_timeSpanOnce))
				.Select(x => new Difference(DifferenceKind.Wrote,TABLE,"","","",x.ToString(),"","(the API writes no such line)")));
			return listDifferences;
		}

		///<summary>One line at most for a run, in the words of every report, and one within the hour. The program's own lines, of its query and of its window, are none of the service's. The two of public
		///health have the words that the program writes when they are opened from the menu (FormReportsMore), which the trial does not do. A refused run has no line.</summary>
		private IEnumerable<Difference> JudgeRawReport(IReadOnlyList<(ReadWritten written,DateTime dateTime)> listRouted,bool isRefused) {
			foreach((ReadWritten written,DateTime dateTime) in listRouted) {
				foreach(string other in written.Others) {
					yield return new Difference(DifferenceKind.Wrote,other.Split(':')[0],"","","","",other);
				}
				for(int i=0;i<written.Lines.Count;i++) {
					if(isRefused || i>0 || !_hashSetPermTypes.Contains(written.Lines[i].PermType) || !IsLineOfReport(written.Lines[i].LogText)) {
						yield return new Difference(DifferenceKind.Wrote,TABLE,"","","","",written.Lines[i].ToString(),"(not the one line of a report)");
					}
					_listLinesRouted.Add((written.Lines[i],dateTime));
				}
				if(!isRefused && !_listLinesRouted.Exists(x => dateTime-x.dateTime<_timeSpanOnce)) {
					yield return new Difference(DifferenceKind.Wrote,TABLE,"","","","... report run.","","(the API writes no such line)");
				}
			}
		}

		private static bool IsLineOfReport(string logText) {
			return logText.EndsWith(" report run.",StringComparison.Ordinal) || logText=="PH Raw Screening" || logText=="PH Raw population";
		}

		private bool WasWritten(LineWritten lineWritten,DateTime dateTime) {
			return _listLinesRouted.Exists(x => x.line.Equals(lineWritten) && dateTime-x.dateTime<_timeSpanOnce);
		}
	}
}
