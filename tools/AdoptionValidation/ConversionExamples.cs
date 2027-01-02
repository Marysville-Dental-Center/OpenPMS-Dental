// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;
using SyntheticData.Generation;
using SyntheticData.Infrastructure;
using Db=SyntheticData.Infrastructure.Db;

namespace AdoptionValidation {
	public class ConversionExamplesOptions {
		public ServerSettings Server=new ServerSettings();
		public ExampleSource Source=ExampleSource.V26_2;
		public ExampleVariant Variant=ExampleVariant.Usual;
		public string OutDir;
		public string Prefix="synth_examples_";
		public int Families=12;
		public bool Keep;
		///<summary>False: the cases are checked, and no file is written (the tests).</summary>
		public bool IsExported=true;
		///<summary>False: only the last file is read back into a new database (the tests: making 448 tables is what takes the time).</summary>
		public bool IsEachReadBack=true;
	}

	///<summary>Makes a made-up practice of an Open Dental version and writes it down three times: as it is, after the program's own steps that are written in C#, and
	///after every step. A conversion that is written in another way is right when it makes the same rows (docs/specs/move-an-existing-practice.md, 6.3). Beside the three files it
	///writes which step changed which rows, and what each row is there for. The program's own code converts (Adoption.Run); the same input gives the same files.</summary>
	public class ConversionExamples {
		///<summary>The last step that is written in C#. From 2026112801 on they are SQL files, which everybody runs as they are.</summary>
		public const long LEVEL_LAST_CSHARP=2026112451;
		///<summary>What stands for the moment of the conversion in the files.</summary>
		public static readonly DateTime DateTimeOfRun=new DateTime(2026,12,1,8,0,0,DateTimeKind.Utc);
		public const string COMPUTER_OF_RUN="SYNTHETIC-TOOL";
		private readonly ConversionExamplesOptions _options;
		private readonly Action<string> _log;
		///<summary>What a run put in place of its own times and its computer's name: table, column, rows.</summary>
		private readonly List<string> _listTimes=new List<string>();
		public List<ConversionCase> ListCases=new List<ConversionCase>();
		public List<StepChange> ListChanges=new List<StepChange>();
		public List<(string Step,string Name)> ListSteps=new List<(string,string)>();
		///<summary>Cases that did not come out as they should, and steps without one. Empty when all is right.</summary>
		public List<string> ListProblems=new List<string>();

		public ConversionExamples(ConversionExamplesOptions options,Action<string> log) {
			_options=options;
			_log=log??(x => { });
		}

		public static string DescribeSource(ExampleSource source) {
			return source==ExampleSource.V26_2 ? "26.2" : "25.3.48";
		}

		///<summary>What the three files' names begin with, "26.2-usual" for example.</summary>
		public static string GetFileStem(ExampleSource source,ExampleVariant variant) {
			return DescribeSource(source)+"-"+variant.ToString().ToLowerInvariant();
		}

		///<summary>The column and key of a patient portal, as the structure check allows them in a database that comes (SchemaVerifier).</summary>
		public static string ReadPortalEmailStatement() {
			return "ALTER TABLE `patient` ADD COLUMN `"+SchemaVerifier.PortalActiveEmailColumn+"` varchar(100) GENERATED ALWAYS AS (case when `Email` <> '' and `PatStatus` not in (1,3,4) then `Email` "
				+"else NULL end) VIRTUAL, ADD UNIQUE KEY `"+SchemaVerifier.PortalActiveEmailIndex+"` (`"+SchemaVerifier.PortalActiveEmailColumn+"`)";
		}

		///<summary>The columns that Open Dental 25.4 to 26.2 added to tables of 25.3.</summary>
		public static List<(string Table,string Column)> ListColumnsSince25_3() {
			List<(string,string)> listColumns=new List<(string,string)>();
			SchemaSnapshot snapshotWas=SchemaVerifier.GetReference25_3_48();
			foreach(SchemaTable table in SchemaVerifier.GetReference26_2_0().Tables) {
				SchemaTable tableWas=snapshotWas.Tables.FirstOrDefault(x => string.Equals(x.Name,table.Name,StringComparison.OrdinalIgnoreCase));
				if(tableWas==null) {
					continue;
				}
				listColumns.AddRange(table.Columns.Where(x => !tableWas.Columns.Any(y => string.Equals(y.Name,x.Name,StringComparison.OrdinalIgnoreCase))).Select(x => (table.Name,x.Name)));
			}
			return listColumns;
		}

		///<summary>Runs everything and writes the files. Returns false when a case did not come out as it should.</summary>
		public bool Run() {
			(string dump,string client) tools=DatabaseCopier.FindClientTools()??throw new RefusedException("mariadb-dump and mariadb are needed (set MARIADB_BIN to their folder).");
			Directory.CreateDirectory(_options.OutDir);
			string name=_options.Prefix+(_options.Source==ExampleSource.V26_2 ? "262" : "253")+(_options.Variant==ExampleVariant.Usual ? "u" : "r");
			string before=name+"_before";
			string half=name+"_half";
			string[] arrayDatabases={ before,half };
			foreach(string database in arrayDatabases) {
				LocalOnly.EnsureWritableDatabaseName(database);
			}
			string stem=Path.Combine(_options.OutDir,GetFileStem(_options.Source,_options.Variant));
			using(Db db=Db.Open(_options.Server)) {
				try {
					Drop(db,arrayDatabases);
					Generate(db,before);
					DateTime dateTimeServer=Convert.ToDateTime(db.Scalar("SELECT NOW()"));
					if(_options.IsExported) {
						Export(db,before,stem+"-1-before.sql",tools,_options.IsEachReadBack);
						DatabaseCopier.CopyOnServer(db,before,half,_log);
						Adopt(db,half,new RecordingMigrationRunner(LEVEL_LAST_CSHARP,null));
						SetTimes(db,half,"2",dateTimeServer);
						Export(db,half,stem+"-2-after-"+LEVEL_LAST_CSHARP+".sql",tools,_options.IsEachReadBack);
					}
					StepRecorder recorder=new StepRecorder(db,before);
					Adopt(db,before,new RecordingMigrationRunner(0,recorder),() => recorder.Record(StepRecorder.STEP_AFTER,"Adoption.Run, after its steps",new string[0]));
					recorder.CheckAll();
					ListChanges=recorder.ListChanges;
					ListSteps=recorder.ListSteps;
					CheckCases();
					ListProblems.AddRange(recorder.ListUnseen);
					if(_options.IsExported) {
						SetTimes(db,before,"3",dateTimeServer);
						Export(db,before,stem+"-3-after.sql",tools,isReadBack:true);
						WriteLists(stem);
					}
				}
				finally {
					if(!_options.Keep) {
						Drop(db,arrayDatabases);
					}
				}
			}
			foreach(string problem in ListProblems) {
				_log("PROBLEM: "+problem);
			}
			_log(GetFileStem(_options.Source,_options.Variant)+": "+ListCases.Count+" cases, "+ListProblems.Count+" problem(s).");
			return ListProblems.Count==0;
		}

		private static void Drop(Db db,IEnumerable<string> databases) {
			foreach(string database in databases) {
				LocalOnly.EnsureWritableDatabaseName(database);
				db.Execute("DROP DATABASE IF EXISTS `"+database+"`");
			}
		}

		private void Generate(Db db,string database) {
			string pathSchema=Path.Combine(_options.OutDir,"schema-"+Guid.NewGuid().ToString("N")+".tmp");
			try {
				File.WriteAllText(pathSchema,SchemaVerifier.ReadReferenceDdl(_options.Source==ExampleSource.V26_2 ? SchemaVerifier.ReferenceResourceName26_2_0
					: SchemaVerifier.ReferenceResourceName25_3_48),new UTF8Encoding(false));
				SchemaBuilder.Create(db,database,true,pathSchema,null);
			}
			finally {
				File.Delete(pathSchema);
			}
			GenerationSettings settings=new GenerationSettings { Families=_options.Families,FillRemaining=2 };
			Generator.Run(db,database,settings,x => _log("  "+x));
			//OfficeFixture leaves a payment's note NULL, as 25.3 allows; where the column takes none, a strict server would refuse.
			db.Execute("SET SESSION sql_mode='NO_AUTO_VALUE_ON_ZERO',timestamp=UNIX_TIMESTAMP('"+ConversionCases.TIME_OF_ROWS+"')");
			OfficeFixture.Apply(db,database,settings.Seed);
			Rehearsal.CorrectSharedEmails(db,database);
			ConversionCases cases=new ConversionCases(db,database,_options.Source,_options.Variant);
			cases.Write();
			ListCases=cases.ListCases;
			db.Execute("SET SESSION timestamp=DEFAULT");
		}

		private void Adopt(Db db,string database,RecordingMigrationRunner runner,Action actionAfter=null) {
			BusinessLayer.Connect(_options.Server,database);
			if(!string.Equals(BusinessLayer.CurrentDatabase(),database,StringComparison.OrdinalIgnoreCase)) {
				throw new ApplicationException("The business layer is connected to another database than "+database+".");
			}
			Adoption.Run(_log,runner,DateTimeOfRun);
			actionAfter?.Invoke();
			ForkDbState state=ForkVersions.ReadState();
			if(!state.IsAdoptionRecordFinished) {
				throw new ApplicationException("The adoption of "+database+" did not finish.");
			}
		}

		///<summary>The steps write the time of the run and the name of this computer. Both become fixed values, so that the same input gives the same files and no file names a computer.</summary>
		private void SetTimes(Db db,string database,string file,DateTime dateTimeFrom) {
			db.Use(database);
			string fixedTime=SqlLiteral.DateTimeValue(DateTimeOfRun);
			string from=SqlLiteral.DateTimeValue(dateTimeFrom.AddSeconds(-2));
			string to="DATE_ADD(NOW(),INTERVAL 2 SECOND)";
			//The steps write with the server's own time zone, this connection reads with UTC: a DATETIME can be off by the whole difference.
			string fromLocal="CONVERT_TZ("+from+",'+00:00',@@GLOBAL.time_zone)";
			string toLocal="CONVERT_TZ("+to+",'+00:00',@@GLOBAL.time_zone)";
			foreach(TableInfo table in SchemaInfo.Load(db,database).DictTables.Values) {
				List<ColumnInfo> listColumns=table.ListColumns.Where(x => !x.IsGenerated && (x.DataType=="datetime" || x.DataType=="timestamp")).ToList();
				foreach(ColumnInfo column in listColumns) {
					string quoted="`"+column.Name+"`";
					//A timestamp that fills itself in would take the time of this statement: each other one is set to what it is.
					string others=string.Concat(listColumns.Where(x => x!=column && x.DataType=="timestamp").Select(x => ",`"+x.Name+"`=`"+x.Name+"`"));
					string where="("+quoted+" BETWEEN "+from+" AND "+to+(column.DataType=="datetime" ? " OR "+quoted+" BETWEEN "+fromLocal+" AND "+toLocal : "")+")";
					int count=db.Execute("UPDATE `"+table.Name+"` SET "+quoted+"="+fixedTime+others+" WHERE "+where);
					if(count>0) {
						_listTimes.Add(file+"\t"+table.Name+"\t"+column.Name+"\t"+count);
					}
				}
			}
			NoteTime(file,"securitylog","CompName",db.Execute("UPDATE securitylog SET CompName='"+COMPUTER_OF_RUN+"' WHERE (PermType=221 AND LogText LIKE 'Database adopted from Open Dental %') OR (PermType="
				+(int)EnumPermType.SupplementalBackup+" AND LogText="+SqlLiteral.Quote(Adoption.LOG_SUPPLEMENTAL_BACKUP)+")"));
			if(db.ScalarLong("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='forksetting'")>0) {
				NoteTime(file,"forksetting","SettingValue",db.Execute("UPDATE forksetting SET SettingValue="+fixedTime+" WHERE SettingKey='RepeatChargeQuarterlyThreeMonths'"));
			}
		}

		private void NoteTime(string file,string table,string column,int count) {
			if(count>0) {
				_listTimes.Add(file+"\t"+table+"\t"+column+"\t"+count);
			}
		}

		///<summary>A file that a plain client runs: no version comment of the dump program's that an older client doesn't know, no date. With isReadBack it is read into a new database, which has to be equal.</summary>
		private void Export(Db db,string database,string path,(string dump,string client) tools,bool isReadBack) {
			DatabaseCopier.Backup(_options.Server,database,path,tools.dump," --skip-dump-date --skip-comments --order-by-primary --complete-insert");
			string text=File.ReadAllText(path,new UTF8Encoding(false,true)).Replace("\r\n","\n");
			if(text.StartsWith("/*M!999999",StringComparison.Ordinal)) {
				text=text.Substring(text.IndexOf('\n')+1);
			}
			foreach(string word in new[] { Environment.MachineName,Environment.UserName }) {
				if(word.Length>2 && text.IndexOf(word,StringComparison.OrdinalIgnoreCase)>=0) {
					ListProblems.Add(Path.GetFileName(path)+" holds the name of this computer or of its user.");
				}
			}
			File.WriteAllText(path,text+GetExactFloats(db,database),new UTF8Encoding(false));
			_log(Path.GetFileName(path)+": "+new FileInfo(path).Length.ToString("N0",CultureInfo.InvariantCulture)+" bytes.");
			if(!isReadBack) {
				return;
			}
			string back=database+"_read";
			Drop(db,new[] { back });
			try {
				DatabaseCopier.Restore(_options.Server,path,back,tools.client);
				foreach(string difference in CompareDatabases(db,database,back)) {
					ListProblems.Add(Path.GetFileName(path)+", read into a new database: "+difference);
				}
			}
			finally {
				Drop(db,new[] { back });
			}
		}

		///<summary>The dump program writes a FLOAT with six digits. Where that isn't the value, a statement at the file's end puts the exact one back.</summary>
		private static string GetExactFloats(Db db,string database) {
			StringBuilder stringBuilder=new StringBuilder();
			SchemaInfo schema=SchemaInfo.Load(db,database);
			foreach(FloatCheck.ColumnCount columnCount in FloatCheck.Run(db,database).ListColumns) {
				TableInfo table=schema.GetTable(columnCount.Table);
				string column="`"+columnCount.Column+"`";
				string key="`"+table.PrimaryKey.Name+"`";
				string stamps=string.Concat(table.ListColumns.Where(x => x.DataType=="timestamp").Select(x => ",`"+x.Name+"`=`"+x.Name+"`"));
				foreach(object[] row in db.Rows("SELECT CAST("+key+" AS CHAR),CAST("+column+"+0e0 AS CHAR) FROM `"+database+"`.`"+table.Name+"` WHERE "+column+"<>CAST(CAST("+column+" AS CHAR) AS "
					+columnCount.DataType.ToUpperInvariant()+") ORDER BY "+key))
				{
					stringBuilder.Append("UPDATE `"+table.Name+"` SET "+column+"="+row[1]+stamps+" WHERE "+key+"="+SqlLiteral.Quote(Convert.ToString(row[0]))+";\n");
				}
			}
			return stringBuilder.ToString();
		}

		///<summary>Tables, columns, checksums and next numbers of two databases on this server; one line for each difference.</summary>
		public static List<string> CompareDatabases(Db db,string databaseA,string databaseB) {
			List<string> listDifferences=new List<string>(SchemaInfo.Diff(SchemaInfo.Load(db,databaseA),SchemaInfo.Load(db,databaseB)));
			List<string> listTables=SchemaInfo.Load(db,databaseA).DictTables.Values.Select(x => x.Name).ToList();
			if(listDifferences.Count>0) {
				return listDifferences;
			}
			Dictionary<string,string> dictA=StepRecorder.ReadChecksums(db,databaseA,listTables);
			Dictionary<string,string> dictB=StepRecorder.ReadChecksums(db,databaseB,listTables);
			listDifferences.AddRange(listTables.Where(x => dictA[x]!=dictB[x]).Select(x => x+": other rows"));
			listDifferences.AddRange(db.Rows("SELECT a.TABLE_NAME FROM information_schema.TABLES a JOIN information_schema.TABLES b ON b.TABLE_NAME=a.TABLE_NAME WHERE a.TABLE_SCHEMA="+SqlLiteral.Quote(databaseA)
				+" AND b.TABLE_SCHEMA="+SqlLiteral.Quote(databaseB)+" AND NOT (a.AUTO_INCREMENT<=>b.AUTO_INCREMENT)").Select(x => x[0]+": another next number"));
			return listDifferences;
		}

		///<summary>Each case against what the steps did, and each step that changed rows against the cases.</summary>
		private void CheckCases() {
			ListProblems.Clear();
			foreach(ConversionCase conversionCase in ListCases) {
				List<StepChange> listChanges=ListChanges.Where(x => x.Step==conversionCase.Step && x.Table==conversionCase.Table).ToList();
				string key=conversionCase.Key.ToString(CultureInfo.InvariantCulture);
				string found=string.Join(" and ",listChanges.Where(x => x.ListKeys.Contains(key)).Select(x => x.Kind));
				int countAdded=listChanges.Where(x => x.Kind=="added").Sum(x => x.ListKeys.Count);
				bool isRight;
				switch(conversionCase.Kind) {
					case CaseKind.Changed: isRight=found=="changed"; break;
					case CaseKind.Deleted: isRight=found=="deleted"; break;
					case CaseKind.Kept: isRight=found==""; break;
					default: isRight=countAdded==conversionCase.Key; found=countAdded+" added"; break;
				}
				if(!isRight) {
					ListProblems.Add("step "+conversionCase.Step+", "+conversionCase.Table+" "+key+" ("+conversionCase.Text+"): expected "+conversionCase.Kind+", found "+(found=="" ? "no change" : found));
				}
			}
			foreach(StepChange change in ListChanges.Where(x => x.Kind!="new table" && x.Kind!="new column" && IsCSharp(x.Step))) {
				if(!ListCases.Any(x => x.Step==change.Step && x.Table==change.Table && x.Kind!=CaseKind.Kept)) {
					ListProblems.Add("step "+change.Step+" has "+change.Kind+" rows of "+change.Table+", and no case says so");
				}
			}
		}

		private static bool IsCSharp(string step) {
			return step==StepRecorder.STEP_BEFORE || long.TryParse(step,NumberStyles.None,CultureInfo.InvariantCulture,out long level) && level<=LEVEL_LAST_CSHARP;
		}

		private void WriteLists(string stem) {
			StringBuilder steps=new StringBuilder("step\tname\twhat\ttable\tcolumns\trows\tkeys\n");
			foreach((string Step,string Name) step in ListSteps) {
				List<StepChange> listChanges=ListChanges.Where(x => x.Step==step.Step).ToList();
				if(listChanges.Count==0) {
					steps.Append(step.Step+"\t"+step.Name+"\tnothing\t\t\t0\t\n");
				}
				foreach(StepChange change in listChanges) {
					steps.Append(change.Step+"\t"+change.Name+"\t"+change.Kind+"\t"+change.Table+"\t"+change.Columns+"\t"+change.ListKeys.Count+"\t"+string.Join(",",change.ListKeys)+"\n");
				}
			}
			File.WriteAllText(stem+"-steps.tsv",steps.ToString(),new UTF8Encoding(false));
			StringBuilder cases=new StringBuilder("step\ttable\tkey (or how many rows are added)\texpected\twhat it is\n");
			foreach(ConversionCase conversionCase in ListCases) {
				cases.Append(conversionCase.Step+"\t"+conversionCase.Table+"\t"+conversionCase.Key.ToString(CultureInfo.InvariantCulture)+"\t"+conversionCase.Kind.ToString().ToLowerInvariant()+"\t"+conversionCase.Text+"\n");
			}
			File.WriteAllText(stem+"-cases.tsv",cases.ToString(),new UTF8Encoding(false));
			File.WriteAllText(stem+"-times.tsv","file\ttable\tcolumn\trows that hold the fixed time or computer in place of the run's\n"+string.Concat(_listTimes.Select(x => x+"\n")),new UTF8Encoding(false));
		}
	}
}
