// READS-G7 (docs/specs/api-reads.md, section 10): the proof that nothing asks the database any more. A test puts the guard on for the tables of the areas that are read through the
// OpenPMS API, or for every question, and a command that goes to the database anyway throws and is kept in a list.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace DataConnectionBase {
	///<summary>A command that the guard refused. Its message names the tables and the method that asked, never the SQL text, which has the values.</summary>
	public class DatabaseGuardException:InvalidOperationException {
		public DatabaseGuardException(string message):base(message) { }
	}

	///<summary>Off in the program, where it costs one look at a field for each command: nothing but a test calls On.</summary>
	public static class DatabaseGuard {
		private static Scope _scope;

		///<summary>Puts the guard on for the whole process, all threads, until the answer is disposed. enumerableTables: the tables that may not be asked; null: every command is refused, whatever it
		///asks. Only one at a time.</summary>
		public static Scope On(IEnumerable<string> enumerableTables=null) {
			Scope scope=new Scope(enumerableTables);
			if(Interlocked.CompareExchange(ref _scope,scope,null)!=null) {
				throw new InvalidOperationException("The guard is on already.");
			}
			ActivitySource.AddActivityListener(scope.Listener);
			return scope;
		}

		///<summary>DataConnection calls it before each command.</summary>
		internal static void Check(string command) {
			Scope scope=Volatile.Read(ref _scope);
			if(scope==null) {
				return;
			}
			string refusal=scope.Judge(command);
			if(refusal!=null) {
				throw new DatabaseGuardException(refusal);
			}
		}

		///<summary>The guard while it is on, and what it refused.</summary>
		public sealed class Scope:IDisposable {
			private readonly HashSet<string> _hashSetTables;
			private readonly List<string> _listRefusals=new List<string>();
			internal readonly ActivityListener Listener;

			internal Scope(IEnumerable<string> enumerableTables) {
				_hashSetTables=enumerableTables==null ? null : new HashSet<string>(enumerableTables,StringComparer.OrdinalIgnoreCase);
				//Some methods send their commands through the driver themselves (ForkSettings, RecordLocks, DocumentPairs). The driver tells of each command once it is over, with its text: too
				//late to stop it, in time to put it into the list.
				Listener=new ActivityListener {
					ShouldListenTo=x => x.Name=="MySqlConnector",
					Sample=(ref ActivityCreationOptions<ActivityContext> x) => ActivitySamplingResult.AllData,
					ActivityStopped=x => {
						//The second name is the newer one, which the driver uses when the environment asks for it.
						if((x.GetTagItem("db.statement")??x.GetTagItem("db.query.text")) is string command) {
							Judge(command);
						}
					},
				};
			}

			///<summary>Every refused command, in order: the tables and who asked. Many callers catch every exception, so a test looks here at its end.</summary>
			public string[] Refusals {
				get {
					lock(_listRefusals) {
						return _listRefusals.ToArray();
					}
				}
			}

			///<summary>Null when the command may be sent.</summary>
			internal string Judge(string command) {
				string what="a question";
				if(_hashSetTables!=null) {
					string[] arrayRefused=SqlTables.Find(command).Where(x => _hashSetTables.Contains(x)).ToArray();
					if(arrayRefused.Length==0) {
						return null;
					}
					what="a question about "+string.Join(", ",arrayRefused);
				}
				string refusal="The database was asked "+what+" by "+GetCaller()+".";
				lock(_listRefusals) {
					_listRefusals.Add(refusal);
				}
				return refusal;
			}

			///<summary>The first method above the connection's own classes.</summary>
			private static string GetCaller() {
				foreach(StackFrame stackFrame in new StackTrace(false).GetFrames()) {
					MethodBase methodBase=stackFrame.GetMethod();
					Type type=methodBase?.DeclaringType;
					string name=type?.FullName??"";
					if(type==null || type.Assembly==typeof(DatabaseGuard).Assembly || name.StartsWith("System.") || name.StartsWith("MySqlConnector.")
						|| name.StartsWith("OpenPmsDentalBusiness.Db") || name.StartsWith("OpenPmsDentalBusiness.DataCore") || name.StartsWith("OpenPmsDentalBusiness.Crud."))
					{
						continue;
					}
					//A lambda or an async method is in a class that the compiler made: "<Load>b__0" is of Load.
					string method=methodBase.Name;
					while(type.Name.StartsWith("<") && type.DeclaringType!=null) {
						method=type.Name.StartsWith("<>") ? method : type.Name;
						type=type.DeclaringType;
					}
					int end=method.IndexOf('>');
					return type.Name+"."+(method.StartsWith("<") && end>1 ? method.Substring(1,end-1) : method);
				}
				return "an unknown method";
			}

			public void Dispose() {
				Interlocked.CompareExchange(ref _scope,null,this);
				Listener.Dispose();
			}
		}
	}

	///<summary>The tables a command names, by a reader of its words. It knows no columns: a table is what stands where a table can stand.</summary>
	internal static class SqlTables {
		///<summary>Words after which a table comes, at any place.</summary>
		private static readonly HashSet<string> _hashSetBefore=NewSet("FROM JOIN STRAIGHT_JOIN INTO");
		///<summary>Words that begin a statement and are followed by a table, some of them with other words between.</summary>
		private static readonly HashSet<string> _hashSetStart=NewSet("UPDATE INSERT REPLACE TRUNCATE DESCRIBE DESC EXPLAIN ANALYZE HANDLER");
		///<summary>Statements about a table: it follows TABLE or TABLES, for an index ON.</summary>
		private static readonly HashSet<string> _hashSetOnTable=NewSet("CREATE DROP ALTER RENAME CHECK OPTIMIZE REPAIR ANALYZE LOCK SHOW CHECKSUM TRUNCATE FLUSH");
		///<summary>May stand between such a word and the table.</summary>
		private static readonly HashSet<string> _hashSetBetween=NewSet("IF NOT EXISTS LOW_PRIORITY HIGH_PRIORITY DELAYED QUICK IGNORE ONLY INTO TABLE TABLES LATERAL EXTENDED PARTITIONS LOCAL");
		///<summary>The list of tables is over: a comma after these divides something else.</summary>
		private static readonly HashSet<string> _hashSetEndOfList=NewSet("WHERE SET GROUP ORDER HAVING LIMIT VALUES VALUE SELECT UNION WINDOW PROCEDURE INTERSECT EXCEPT");
		///<summary>FROM inside the brackets of these functions divides values: EXTRACT(YEAR FROM x), TRIM(' ' FROM x), SUBSTRING(x FROM 2).</summary>
		private static readonly HashSet<string> _hashSetWithFrom=NewSet("EXTRACT TRIM SUBSTRING SUBSTR MID");
		private static readonly HashSet<string> _hashSetExplain=NewSet("EXPLAIN DESCRIBE DESC ANALYZE");
		private static readonly HashSet<string> _hashSetExplained=NewSet("SELECT INSERT UPDATE DELETE REPLACE WITH");
		private static readonly HashSet<string> _hashSetSchemasOfServer=NewSet("information_schema performance_schema mysql sys");

		private static HashSet<string> NewSet(string words) {
			return new HashSet<string>(words.Split(' '),StringComparer.OrdinalIgnoreCase);
		}

		///<summary>What is open at one depth of brackets.</summary>
		private struct Level {
			///<summary>The next name is a table.</summary>
			public bool IsTableNext;
			///<summary>A comma is followed by another table.</summary>
			public bool IsList;
			///<summary>Inside a function that has a FROM of its own.</summary>
			public bool IsFunctionWithFrom;
		}

		///<summary>Each table once, in the command's order, without its database's name and as the command writes it. A temporary table counts as any other: its name is no table's of the program.</summary>
		internal static List<string> Find(string command) {
			List<string> listTables=new List<string>();
			List<string> listTokens=GetTokens(command);
			Stack<Level> stack=new Stack<Level>();
			Level level=new Level();
			string verb="";
			bool isIndex=false;//CREATE INDEX, DROP INDEX
			bool hasSelect=false;
			for(int i=0;i<listTokens.Count;i++) {
				string token=listTokens[i];
				string before=i==0 ? ";" : listTokens[i-1];
				string next=i+1<listTokens.Count ? listTokens[i+1] : ";";
				if(token==";") {
					stack.Clear();
					level=new Level();
					verb="";
					isIndex=false;
					hasSelect=false;
					continue;
				}
				if(token=="(") {
					stack.Push(level);
					level=new Level { IsTableNext=level.IsTableNext,IsList=level.IsTableNext,IsFunctionWithFrom=_hashSetWithFrom.Contains(before) };
					continue;
				}
				if(token==")") {
					level=stack.Count>0 ? stack.Pop() : new Level();
					level.IsTableNext=false;//FROM (SELECT ...) x, or the columns of a table
					continue;
				}
				if(token==",") {
					level.IsTableNext=level.IsList;
					continue;
				}
				bool isName=token[0]=='`';
				if(!isName && !IsWord(token[0])) {
					level.IsTableNext=false;
					continue;
				}
				if(!isName && level.IsTableNext && _hashSetExplain.Contains(verb) && _hashSetExplained.Contains(token)) {
					verb="";//EXPLAIN UPDATE a: the statement comes after it
					level=new Level();
				}
				if(!isName && verb=="" && !(level.IsTableNext && before=="(")) {
					verb=token;
					if(_hashSetStart.Contains(token) && next!="(") {
						level.IsTableNext=true;
						level.IsList=true;
						continue;
					}
				}
				if(!isName && before!=".") {
					if(_hashSetBefore.Contains(token)) {
						level.IsTableNext=!level.IsFunctionWithFrom;
						level.IsList=level.IsTableNext;
						continue;
					}
					if((Is(token,"TABLE") || Is(token,"TABLES")) && _hashSetOnTable.Contains(verb)) {
						level.IsTableNext=true;
						level.IsList=!Is(verb,"ALTER") && !Is(verb,"CREATE");//ALTER TABLE a ADD b, ADD c: one table
						continue;
					}
					//DELETE FROM a USING a, b; not JOIN b USING (x)
					if(Is(token,"USING") && next!="(") {
						level.IsTableNext=true;
						level.IsList=true;
						continue;
					}
					//CREATE INDEX x ON a, DROP INDEX x ON a; CREATE TABLE a LIKE b; RENAME TABLE a TO b
					isIndex|=Is(token,"INDEX") && listTables.Count==0 && (Is(verb,"CREATE") || Is(verb,"DROP"));
					if(stack.Count==0 && ((Is(token,"ON") && isIndex) || (Is(token,"LIKE") && Is(verb,"CREATE") && !hasSelect) || (Is(token,"TO") && (Is(verb,"RENAME") || Is(before,"RENAME"))))) {
						level.IsTableNext=true;
						continue;
					}
					if(_hashSetEndOfList.Contains(token)) {
						level.IsTableNext=false;
						level.IsList=false;
						hasSelect|=Is(token,"SELECT");
						continue;
					}
					if(level.IsTableNext && _hashSetBetween.Contains(token) && next!=".") {
						continue;
					}
				}
				if(!level.IsTableNext) {
					continue;
				}
				level.IsTableNext=false;
				string name=token.Trim('`');
				string schema="";
				while(i+2<listTokens.Count && listTokens[i+1]=="." && (listTokens[i+2][0]=='`' || IsWord(listTokens[i+2][0]))) {
					schema=name;
					name=listTokens[i+2].Trim('`');
					i+=2;
				}
				if(!_hashSetSchemasOfServer.Contains(schema) && !listTables.Contains(name)) {
					listTables.Add(name);
				}
			}
			return listTables;
		}

		///<summary>The command's words, names in back quotes with them, and its signs; a text in quotes is one ' whatever it says. Comments are left out, but not those that the server executes.</summary>
		private static List<string> GetTokens(string command) {
			List<string> listTokens=new List<string>();
			command=command??"";
			int i=0;
			while(i<command.Length) {
				char c=command[i];
				if(c<=' ') {
					i++;
				}
				else if(c=='#' || (c=='-' && i+1<command.Length && command[i+1]=='-' && (i+2==command.Length || command[i+2]<=' '))) {
					int end=command.IndexOf('\n',i);
					i=end<0 ? command.Length : end+1;
				}
				else if(c=='/' && i+1<command.Length && command[i+1]=='*') {
					int start=i+2;
					if(start<command.Length && command[start]=='M') {
						start++;
					}
					if(start<command.Length && command[start]=='!') {//executed, with or without a version: its words count
						i=start+1;
						while(i<command.Length && char.IsDigit(command[i])) {
							i++;
						}
						continue;
					}
					int end=command.IndexOf("*/",i+2,StringComparison.Ordinal);
					i=end<0 ? command.Length : end+2;
				}
				else if(c=='*' && i+1<command.Length && command[i+1]=='/') {//the end of such a comment
					i+=2;
				}
				else if(c=='\'' || c=='"' || c=='`') {
					int start=i;
					i++;
					while(i<command.Length) {
						if(command[i]=='\\' && c!='`') {
							i+=2;
						}
						else if(command[i]!=c) {
							i++;
						}
						else if(i+1<command.Length && command[i+1]==c) {
							i+=2;
						}
						else {
							break;
						}
					}
					i=Math.Min(i+1,command.Length);
					listTokens.Add(c=='`' ? command.Substring(start,i-start) : "'");
				}
				else if(IsWord(c)) {
					int start=i;
					while(i<command.Length && IsWord(command[i])) {
						i++;
					}
					listTokens.Add(command.Substring(start,i-start));
				}
				else {
					listTokens.Add(c.ToString());
					i++;
				}
			}
			return listTokens;
		}

		private static bool Is(string token,string word) {
			return token.Equals(word,StringComparison.OrdinalIgnoreCase);
		}

		private static bool IsWord(char c) {
			return char.IsLetterOrDigit(c) || c=='_' || c=='$' || c=='@';
		}
	}
}
