// What the program still asks the database while a test has areas read and saved through the OpenPMS API (docs/specs/api-reads.md, section 10): every command of the driver, with the window and the
// method that asked. README.md says how to use it. For tests only; it is no part of the program.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace NoDatabaseWatch {
	public static class Watch {
		///<summary>The folder that gets the lists; without it nothing is watched.</summary>
		public const string VARIABLE_FOLDER="OPMS_NO_DATABASE";
		///<summary>1: a question of the program is also refused, with an error that names who asked, as if there were no database.</summary>
		public const string VARIABLE_STOP="OPMS_NO_DATABASE_STOP";
		///<summary>By the assembly: the tests of the watch have it compiled in, and may themselves run under the watch.</summary>
		private static readonly string PROPERTY="NoDatabaseWatch "+typeof(Watch).Assembly.GetName().Name;
		///<summary>.NET's own name for the calls of HttpClient.</summary>
		private const string SOURCE_HTTP="System.Net.Http";
		private static readonly object _lock=new object();
		private static readonly Dictionary<string,Row> _dictRows=new Dictionary<string,Row>(StringComparer.Ordinal);
		private static ActivityListener? _activityListener;
		private static string _folder="";
		private static bool _isStopping;
		[ThreadStatic]
		private static bool _isJudging;

		private sealed class Row {
			public DatabaseQuestion Question=null!;
			public string Tables="";
			public int Count;
		}

		///<summary>Until the answer is disposed; in a process that .NET loads it into, to the end.</summary>
		public static IDisposable Start(string folder,bool isStopping) {
			_folder=folder;
			_isStopping=isStopping;
			_activityListener=new ActivityListener {
				ShouldListenTo=x => x.Name=="MySqlConnector" || x.Name==SOURCE_HTTP,
				Sample=(ref ActivityCreationOptions<ActivityContext> x) => ActivitySamplingResult.AllData,
				ActivityStarted=OnStarted,
				ActivityStopped=OnStopped,
			};
			ActivitySource.AddActivityListener(_activityListener);
			return _activityListener;
		}

		///<summary>On the thread that asks, so the stack is still there.</summary>
		private static void OnStarted(Activity activity) {
			bool isHttp=activity.Source.Name==SOURCE_HTTP;
			if((!isHttp && activity.OperationName!="Execute") || _isJudging) {
				return;
			}
			DatabaseQuestion? question;
			_isJudging=true;//what this looks at may itself ask something
			try {
				question=isHttp ? DatabaseQuestion.OfApiCall(new StackTrace(false)) : DatabaseQuestion.FromStack(new StackTrace(false));
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				question=new DatabaseQuestion { Kind=QuestionKind.Unclear,AskedBy=ex.GetType().Name+": "+ex.Message };
			}
			finally {
				_isJudging=false;
			}
			if(question==null) {
				return;
			}
			if(question.Kind==QuestionKind.Api) {
				Add(question,"");
				return;
			}
			if(_isStopping && question.IsOfProgram) {
				Add(question,"");
				throw new InvalidOperationException("No database: "+question.AskedBy+" asked it"+(question.Window=="" ? "" : " for "+question.Window)+".");
			}
			activity.SetCustomProperty(PROPERTY,question);
		}

		private static void OnStopped(Activity activity) {
			if(activity.GetCustomProperty(PROPERTY) is DatabaseQuestion question) {
				//The second name is the newer one, which the driver uses when the environment asks for it. The text has values, so only its tables are written.
				Add(question,StatementText.Shorten((activity.GetTagItem("db.statement")??activity.GetTagItem("db.query.text")) as string));
			}
		}

		private static void Add(DatabaseQuestion question,string tables) {
			string key=question.Kind+"\t"+question.Window+"\t"+question.AskedBy+"\t"+question.AreasOff+"\t"+tables;
			lock(_lock) {
				if(_dictRows.TryGetValue(key,out Row? row)) {
					row.Count++;//in the file with the next new row: how often is only a hint
					return;
				}
				_dictRows[key]=new Row { Question=question,Tables=tables,Count=1 };
				Write();
			}
		}

		///<summary>At each new row, as a test's process may be ended without a word.</summary>
		private static void Write() {
			StringBuilder stringBuilder=new StringBuilder("Kind\tWindow\tAsked by\tTables\tArea that is off in the test\tTest\tCount\tWay\n");
			foreach(Row row in _dictRows.Values.OrderBy(x => x.Question.Kind).ThenBy(x => x.Question.Window,StringComparer.Ordinal).ThenBy(x => x.Question.AskedBy,StringComparer.Ordinal)) {
				stringBuilder.Append(string.Join("\t",row.Question.Kind,row.Question.Window,row.Question.AskedBy,row.Tables,row.Question.AreasOff,row.Question.Test,row.Count,row.Question.Way)+"\n");
			}
			try {
				Directory.CreateDirectory(_folder);
				File.WriteAllText(Path.Combine(_folder,KnownProgram.NameOfProcess()+"-"+Environment.ProcessId+".tsv"),stringBuilder.ToString(),new UTF8Encoding(false));
			}
			catch(IOException ex) {//somebody reads the file: the next row writes it again
				Trace.WriteLine("NoDatabaseWatch: "+ex.Message);
			}
		}
	}

	///<summary>A command as the list may have it: what it does and the tables, never a value.</summary>
	public static class StatementText {
		public static string Shorten(string? statement) {
			if(string.IsNullOrWhiteSpace(statement)) {
				return "";
			}
			string verb=new string(statement.TrimStart().TakeWhile(char.IsLetter).ToArray()).ToUpperInvariant();
			List<string>? listTables=KnownProgram.FindTables(statement);
			return verb+(listTables==null || listTables.Count==0 ? "" : " "+string.Join(", ",listTables));
		}
	}
}
