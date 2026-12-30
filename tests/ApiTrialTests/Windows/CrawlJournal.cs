// What the complete run did, line by line, written as it goes (docs/specs/complete-run.md): the process may end at any press, and the next one goes on after what stands here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace ApiTrialTests.Windows {
	///<summary>One press on the way from the main window: in which window, and what.</summary>
	public sealed class CrawlStep {
		public string Window { get; set; }="";
		public string Key { get; set; }="";
	}

	public enum CrawlLineKind {
		///<summary>A process began: what was read before belongs to another one.</summary>
		Process,
		///<summary>A window's own controls begin to be pressed. Way says how it was reached.</summary>
		WindowBegins,
		WindowEnds,
		///<summary>The next line is the end of this press, or the process did not live to see it.</summary>
		PressBegins,
		PressEnds,
		///<summary>Why has the reason of notpressed.tsv.</summary>
		NotPressed,
		///<summary>The window's thread no longer answers, or the process ended: Key is what was pressed.</summary>
		Lost,
		///<summary>The window would not close, or asked something first: Messages. Why says whether it had to be forced.</summary>
		Closes,
		///<summary>After a Save the window was opened again. Key: the text that had been changed before it. Why: CrawlJournal.KEPT, or what it shows instead.</summary>
		SaveChecked,
	}

	public sealed class CrawlLine {
		public CrawlLineKind Kind { get; set; }
		public string Window { get; set; }="";
		public string Key { get; set; }="";
		public string Text { get; set; }="";
		public bool IsSave { get; set; }
		public string Why { get; set; }="";
		public List<CrawlStep> Way { get; set; }=new List<CrawlStep>();
		///<summary>The window that the press opened, "" for none.</summary>
		public string Opened { get; set; }="";
		///<summary>Until the window was shown and its thread answered, and until nothing was asked any more; of a press that opened none, both until it was done.</summary>
		public int MsShown { get; set; }
		///<summary>Of an opening that took longer than a second and was therefore done twice: both times until it was shown, and both until it was filled. MsShown and MsQuiet have the faster of each.</summary>
		public List<int> MsTwice { get; set; }=new List<int>();
		///<summary>The computer's clock when the line was written.</summary>
		public string At { get; set; }="";
		public int MsQuiet { get; set; }
		public bool IsClosed { get; set; }
		public List<string> Requests { get; set; }=new List<string>();
		///<summary>The same requests in time: when each began and ended, in milliseconds since the press, and "waits" when the window stood still for it. Without what the program asks by itself.</summary>
		public List<string> Times { get; set; }=new List<string>();
		///<summary>Message boxes, and windows that only say something.</summary>
		public List<string> Messages { get; set; }=new List<string>();
		///<summary>Of the run without a database: who in the program asked one since the line before. Each was refused, also where the program said nothing about it.</summary>
		public List<string> Database { get; set; }=new List<string>();
		public List<string> Exceptions { get; set; }=new List<string>();
		///<summary>Of a Save that sent something: every box of the window as it was then, to hold against what is stored (Windows-stored.tsv).</summary>
		public string Shown { get; set; }="";
	}

	public sealed class CrawlJournal {
		public const string FILE="windows-journal.jsonl";
		///<summary>How the error of a window begins that still says it is loading when it is judged.</summary>
		public const string NOT_LOADED="Not loaded: ";
		public const string KEPT="kept";
		///<summary>Whoever puts a file of this name beside the journal ends the run after the press that is going on. The next run goes on after it.</summary>
		public const string FILE_STOP="windows-stop";
		private readonly string _path;
		private readonly object _lock=new object();
		public List<CrawlLine> Lines { get; }

		public CrawlJournal(string folder) {
			_path=Path.Combine(folder,FILE);
			Lines=File.Exists(_path) ? File.ReadAllLines(_path).Where(x => x.EndsWith("}",StringComparison.Ordinal)).Select(x => JsonSerializer.Deserialize<CrawlLine>(x)!).ToList()
				: new List<CrawlLine>();
		}

		public bool IsStopped => File.Exists(Path.Combine(Path.GetDirectoryName(_path)!,FILE_STOP));

		public void Add(CrawlLine crawlLine) {
			lock(_lock) {
				crawlLine.At=DateTime.Now.ToString("HH:mm:ss",CultureInfo.InvariantCulture);
				Lines.Add(crawlLine);
				File.AppendAllText(_path,JsonSerializer.Serialize(crawlLine)+"\n",new UTF8Encoding(false));
			}
		}

		public static string GetName(string window,string key) {
			return window+"\t"+key;
		}

		///<summary>What was pressed, or is not to be, in this process or in one before.</summary>
		public HashSet<string> GetDone() {
			return Lines.Where(x => x.Kind==CrawlLineKind.PressEnds || x.Kind==CrawlLineKind.PressBegins || x.Kind==CrawlLineKind.NotPressed).Select(x => GetName(x.Window,x.Key))
				.ToHashSet(StringComparer.Ordinal);
		}

		///<summary>What a process did not survive: a press that has no end, or the closing of the window that the last one opened. Null for none.</summary>
		public CrawlLine? GetLost() {
			CrawlLine? crawlLine=Lines.LastOrDefault(x => x.Kind!=CrawlLineKind.NotPressed && x.Kind!=CrawlLineKind.Closes);
			if(crawlLine?.Kind==CrawlLineKind.WindowEnds) {
				return new CrawlLine { Window=crawlLine.Window,Key="(when it closes)" };
			}
			if(crawlLine?.Kind==CrawlLineKind.PressEnds && crawlLine.Opened!="") {
				return new CrawlLine { Window=crawlLine.Opened,Key="(when it closes)" };
			}
			return crawlLine?.Kind==CrawlLineKind.PressBegins ? crawlLine : null;
		}

		///<summary>Windows that a process before began and did not finish, the innermost first.</summary>
		public List<CrawlLine> GetUnfinished() {
			HashSet<string> hashSetEnded=Lines.Where(x => x.Kind==CrawlLineKind.WindowEnds).Select(x => x.Window).ToHashSet(StringComparer.Ordinal);
			return Lines.Where(x => x.Kind==CrawlLineKind.WindowBegins && !hashSetEnded.Contains(x.Window)).GroupBy(x => x.Window).Select(x => x.First()).OrderByDescending(x => x.Way.Count).ToList();
		}
	}
}
