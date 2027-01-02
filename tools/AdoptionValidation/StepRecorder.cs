// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;
using SyntheticData.Infrastructure;
using Db=SyntheticData.Infrastructure.Db;

namespace AdoptionValidation {
	///<summary>What one step did to the rows of one table.</summary>
	public class StepChange {
		public string Step="";
		public string Name="";
		///<summary>"new table", "new column", "added", "changed" or "deleted".</summary>
		public string Kind="";
		public string Table="";
		///<summary>The new column, or the columns whose values changed. Blank for whole rows.</summary>
		public string Columns="";
		///<summary>The key of each row, in the table's order. Blank for a new table or column.</summary>
		public List<string> ListKeys=new List<string>();
	}

	///<summary>Finds out what each step of a conversion changes, row by row. It keeps the rows of every table in memory as they were before a step. After a step it compares the tables that steps write rows into and those
	///that the step's own log names, and at the end every table: a change there that no step was seen to make is in ListUnseen. Made-up databases only (LocalOnly), which are small.</summary>
	public class StepRecorder {
		public const string STEP_BEFORE="before the steps";
		public const string STEP_AFTER="after the steps";
		///<summary>The rows in which the program notes, after each step, how far it is. They are left out of ListChanges, or every step would have them.</summary>
		public static readonly string[] ArrayPrefsOfRunner={ ForkMigrationRunner.PrefNameApplied,ForkMigrationRunner.PrefNameSchemaLevel,ForkMigrationRunner.PrefNameInProgress };
		///<summary>Tables into which the steps and the adoption write rows.</summary>
		private static readonly string[] _arrayTablesWatched={ "preference","documentmisc","securitylog","displayreport","grouppermission","codegroup","program","programproperty","toolbutitem","claimpayment",
			"insverify","insverifyhist","insbluebook","evaluation","supply","supplyledger","clinicpref","clearinghouse","forksetting","forkgrouppermission","forkreleasepart" };

		private class TableRows {
			public List<string> ListColumns;
			public Dictionary<string,string[]> DictRows;
		}

		private readonly Db _db;
		private readonly string _database;
		private readonly Dictionary<string,TableRows> _dictTables=new Dictionary<string,TableRows>(StringComparer.Ordinal);
		public readonly List<StepChange> ListChanges=new List<StepChange>();
		///<summary>Every step that ran, in order, with its name.</summary>
		public readonly List<(string Step,string Name)> ListSteps=new List<(string,string)>();
		///<summary>Tables that are not as the steps left them by what was seen of them. Empty when all is right.</summary>
		public readonly List<string> ListUnseen=new List<string>();

		public StepRecorder(Db db,string database) {
			LocalOnly.EnsureWritableDatabaseName(database);
			_db=db;
			_database=database;
			foreach(TableInfo table in SchemaInfo.Load(_db,_database).DictTables.Values) {
				_dictTables[table.Name]=Read(table);
			}
		}

		///<summary>Call it after a step: notes what changed since the last call. log: what the step said that it did.</summary>
		public void Record(string step,string name,IEnumerable<string> log) {
			ListSteps.Add((step,name));
			string textLog=string.Join("\n",log);
			foreach(string table in _db.Rows("SHOW TABLES FROM `"+_database+"`").Select(x => Convert.ToString(x[0])).OrderBy(x => x,StringComparer.Ordinal)) {
				if(!_dictTables.ContainsKey(table) || _arrayTablesWatched.Contains(table) || Regex.IsMatch(textLog,@"(?<![A-Za-z0-9_])"+Regex.Escape(table)+@"(?![A-Za-z0-9_])",RegexOptions.IgnoreCase)) {
					Compare(step,name,SchemaInfo.Load(_db,_database,table).GetTable(table));
				}
			}
		}

		///<summary>After the last step: every table once more.</summary>
		public void CheckAll() {
			int countBefore=ListChanges.Count;
			SchemaInfo schema=SchemaInfo.Load(_db,_database);
			foreach(TableInfo table in schema.DictTables.Values) {
				Compare("","",table);
			}
			ListUnseen.AddRange(ListChanges.Skip(countBefore).Select(x => x.Table+": "+x.Kind+" "+x.Columns+", and no step was seen to do it"));
			ListUnseen.AddRange(_dictTables.Keys.Where(x => schema.GetTable(x)==null).Select(x => x+": the table is gone"));
			ListChanges.RemoveRange(countBefore,ListChanges.Count-countBefore);
		}

		private void Add(string step,string name,string kind,string table,string columns,List<string> listKeys) {
			ListChanges.Add(new StepChange { Step=step,Name=name,Kind=kind,Table=table,Columns=columns,ListKeys=listKeys });
		}

		private void Compare(string step,string name,TableInfo table) {
			TableRows tableNow=Read(table);
			bool isNew=!_dictTables.TryGetValue(table.Name,out TableRows tableWas);
			_dictTables[table.Name]=tableNow;
			if(isNew) {
				Add(step,name,"new table",table.Name,"",new List<string>());
				tableWas=new TableRows { ListColumns=tableNow.ListColumns,DictRows=new Dictionary<string,string[]>() };
			}
			foreach(string column in tableNow.ListColumns.Where(x => !tableWas.ListColumns.Contains(x))) {
				Add(step,name,"new column",table.Name,column,new List<string>());
			}
			//Each column that both have, with its place before and now.
			List<(string Column,int Was,int Now)> listColumns=tableNow.ListColumns.Select((x,i) => (x,tableWas.ListColumns.IndexOf(x),i)).Where(x => x.Item2>=0).ToList();
			HashSet<string> setKeysOfRunner=table.Name!="preference" ? new HashSet<string>() : new HashSet<string>(_db.Rows("SELECT PrefNum FROM `"+_database+"`.preference WHERE PrefName IN ("
				+string.Join(",",ArrayPrefsOfRunner.Select(x => SqlLiteral.Quote(x)))+")").Select(x => Convert.ToString(x[0],CultureInfo.InvariantCulture)));
			List<string> listAdded=tableNow.DictRows.Keys.Where(x => !tableWas.DictRows.ContainsKey(x) && !setKeysOfRunner.Contains(x)).ToList();
			if(listAdded.Count>0) {
				Add(step,name,"added",table.Name,"",listAdded);
			}
			List<string> listDeleted=tableWas.DictRows.Keys.Where(x => !tableNow.DictRows.ContainsKey(x)).ToList();
			if(listDeleted.Count>0) {
				Add(step,name,"deleted",table.Name,"",listDeleted);
			}
			//Rows whose same columns changed are one line.
			foreach(IGrouping<string,string> group in tableNow.DictRows.Keys.Where(x => tableWas.DictRows.ContainsKey(x) && !setKeysOfRunner.Contains(x)).GroupBy(x => string.Join(",",listColumns
				.Where(y => tableNow.DictRows[x][y.Now]!=tableWas.DictRows[x][y.Was]).Select(y => y.Column))).Where(x => x.Key!="").OrderBy(x => x.Key,StringComparer.Ordinal))
			{
				Add(step,name,"changed",table.Name,group.Key,group.ToList());
			}
		}

		///<summary>The rows of a table as exact text, by their key. A generated column has its name, and no value.</summary>
		private TableRows Read(TableInfo table) {
			string key=table.PrimaryKey?.Name;
			if(key==null) {
				throw new ApplicationException("Table "+table.Name+" has no key of one column: its rows can't be compared one by one.");
			}
			TableRows tableRows=new TableRows { ListColumns=table.ListColumns.Select(x => x.Name).ToList(),DictRows=new Dictionary<string,string[]>(StringComparer.Ordinal) };
			foreach(object[] row in _db.Rows("SELECT CAST(`"+key+"` AS CHAR),"+string.Join(",",table.ListColumns.Select(x => AsText(x)))+" FROM `"+_database+"`.`"+table.Name+"` ORDER BY `"+key+"`")) {
				tableRows.DictRows.Add(Convert.ToString(row[0],CultureInfo.InvariantCulture),row.Skip(1).Select(x => x==null ? "NULL" : "="+Convert.ToString(x,CultureInfo.InvariantCulture)).ToArray());
			}
			return tableRows;
		}

		///<summary>A column as text that loses nothing: a FLOAT as the DOUBLE it is stored as (its own text has six digits), bytes as hex.</summary>
		private static string AsText(ColumnInfo column) {
			string quoted="`"+column.Name+"`";
			if(column.IsGenerated) {
				return "''";
			}
			if(column.DataType=="float" || column.DataType=="double") {
				return "CAST("+quoted+"+0e0 AS CHAR)";
			}
			return column.IsText || column.IsBinary ? "HEX("+quoted+")" : "CAST("+quoted+" AS CHAR)";
		}

		internal static Dictionary<string,string> ReadChecksums(Db db,string database,IEnumerable<string> tables) {
			return db.Rows("CHECKSUM TABLE "+string.Join(",",tables.Select(x => "`"+database+"`.`"+x+"`")))
				.ToDictionary(x => Convert.ToString(x[0]).Substring(database.Length+1),x => Convert.ToString(x[1],CultureInfo.InvariantCulture),StringComparer.Ordinal);
		}
	}

	///<summary>The program's own migration runner, one step after the other, so that a recorder can look at the database between them. Adoption.Run takes it in
	///place of the registered one. With levelLast it stops after that step: the database is then as it is before the first step that is a SQL file.</summary>
	public class RecordingMigrationRunner:IForkMigrationRunner {
		private readonly long _levelLast;
		private readonly StepRecorder _recorder;

		///<summary>levelLast 0: every step. recorder null: nothing is noted.</summary>
		public RecordingMigrationRunner(long levelLast,StepRecorder recorder) {
			_levelLast=levelLast;
			_recorder=recorder;
		}

		private List<ForkMigrationStep> GetSteps() {
			return ForkMigrationRunner.GetSteps().Where(x => _levelLast==0 || x.Level<=_levelLast).ToList();
		}

		public string LatestLevel {
			get { return GetSteps().Max(x => x.Level).ToString(CultureInfo.InvariantCulture); }
		}

		public List<string> GetLevels() {
			return GetSteps().Select(x => x.Level.ToString(CultureInfo.InvariantCulture)).ToList();
		}

		public int CompareLevels(string levelA,string levelB) {
			return BaselineForkMigrationRunner.CompareLevelsDefault(levelA,levelB);
		}

		public void RunPending(Action<string> actionLog) {
			_recorder?.Record(StepRecorder.STEP_BEFORE,"Adoption.Run, before its steps",new string[0]);
			foreach(ForkMigrationStep step in GetSteps()) {
				ForkMigrationResult result=ForkMigrationRunner.Run(new ForkMigrationOptions { ListSteps=new List<ForkMigrationStep> { step } });
				foreach(string change in result.ListChanges) {
					actionLog?.Invoke("  "+change);
				}
				_recorder?.Record(step.Level.ToString(CultureInfo.InvariantCulture),step.Name,result.ListChanges);
			}
			if(_levelLast==0) {
				new ForkMigrationRunnerAdapter().RunPending(actionLog);//nothing is left to run: it compares the structure and notes its version
				return;
			}
			//What the adapter does after the last step. It can't be asked here: it would run the later steps.
			SchemaVerifyResult schemaVerifyResult=SchemaVerifier.VerifyDatabase();
			if(!schemaVerifyResult.IsMatch) {
				throw new ApplicationException("After step "+_levelLast+" the structure is not Open Dental "+SchemaVerifier.ReferenceVersion+"'s: "
					+string.Join("; ",schemaVerifyResult.ListMismatches.Take(10)));
			}
			ForkVersions.SetMarker(ForkVersions.PREF_OD_SCHEMA_COMPAT,SchemaVerifier.ReferenceVersion);
		}
	}
}
