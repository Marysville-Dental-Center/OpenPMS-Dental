// The comparison set of HL7 messages (docs/specs/api-hl7.md, section 9): what the program's own writers and readers make of the same records and the same messages, for the OpenPMS API, which takes their work over.
// docs/specs/hl7/records.sql is the made-up practice, cases.json what the writers make of it (the older eClinicalWorks format in cases-ecw-older.json), incoming.json each message with the rows it became. The cases are in Hl7SetDbTests.Cases.cs; the files are written again with
// OPMS_WRITE_HL7_SET=1, and otherwise the tests check that the program still does the same. On a scratch database of its own, made by db/init/new-database.sql. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CodeBase;
using DataConnectionBase;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;
using OpenPmsDentalBusiness.HL7;

namespace BPROCTests {
	[TestClass]
	public partial class Hl7SetDbTests {
		private const string ENV_WRITE="OPMS_WRITE_HL7_SET";
		private const string NOW="{now}";
		private const string TODAY="{today}";
		private const string USER="Example User";
		///<summary>What stands in the files for the time of writing and the message's own number, which are others each time.</summary>
		private const string NOW_WRITTEN="20270101120000";
		private const string CONTROL_ID_WRITTEN="0123456789abcdef0123456789abcdef";
		private const string ABOUT_IN="Incoming HL7 messages with what Open PMS - Dental makes of them, each read on the records of records.sql. InternalType: the built-in definition that is enabled (built-in-definitions.tsv), or EcwOlder for the formats without one. Bugs: the numbers in docs/specs/api-hl7.md, section 8, of what the program does wrong here and the API does right. Reader: Process (by a definition), or the older "
			+"eClinicalWorks readers Adt, AdtStandalone and Siu. Message: its segments, joined by CR. Error: the reader ended with an error. Log: what went to the Windows event log. Rows: by table, Added (without the columns that are empty, 0 or a date of the year 1, but for HL7Status), "
			+"Changed (the key, and each changed column as before and after) and Deleted (keys). All values are text as the database gives them. "+NOW+" and "+TODAY+": the time and the day of reading. New keys count from 95001. "
			+"Differences that the areas' own designs have settled (section 7, number 14) are not marked. In an answer's MsgText the time and its own number are those of cases.json. Left out: hl7msg.MsgText where it is the message itself, securitylog.CompName, the SecurityHash columns, and the tables signalod and securityloghash. Made by Hl7SetDbTests; write it anew with "+ENV_WRITE+"=1.";
		///<summary>Tables with rows of records.sql, or where a message makes some. One that changes and is missing here fails the test.</summary>
		private static readonly string[] _arrayTables={ "patient","patientnote","patientrace","patientlink","appointment","histappointment","procedurelog","procnote","claimproc","toothinitial","encounter","allergy","medicationpat","disease",
			"provider","oidexternal","hl7msg","hl7procattach","securitylog" };
		private static readonly string[] _arrayTablesLeftOut={ "signalod","securityloghash" };
		private static readonly string[] _arrayColumnsLeftOut={ "CompName","SecurityHash","_portal_active_email" };
		private static readonly string[] _arrayEmpty={ "","0","0001-01-01","0001-01-01 00:00:00","0000-00-00","0000-00-00 00:00:00","00:00:00" };
		private static readonly JsonSerializerOptions _jsonSerializerOptions=new JsonSerializerOptions { Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
		private static readonly string _dbName=TestDb.ScratchName("hl7set");
		private static readonly Dictionary<string,string[]> _dictColumns=new Dictionary<string,string[]>();
		private static List<string> _listTablesAll=new List<string>();
		private static string _start="";
		private static bool _isBuilt;
		private static Userod? _userodBefore;
		private readonly List<string> _listLog=new List<string>();

		#region The database
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			if(ProcDb.SkipReason!=null) {
				return;
			}
			_userodBefore=Security.CurUser;
			TestDb.Recreate(_dbName);
			_isBuilt=true;//from here on there is something to drop
			string text=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("db","init","new-database.sql")),new UTF8Encoding(false)).Replace("\r\n","\n");
			using(MySqlConnection connection=Open()) {
				foreach(string statement in text.Split(";\n").Where(x => x.Trim()!="")) {//every statement of the generated file ends so, and no value holds a line break
					TestDb.Exec(connection,statement);
				}
				_listTablesAll=TestDb.Column(connection,"SELECT TABLE_NAME FROM information_schema.TABLES WHERE TABLE_SCHEMA='"+_dbName+"' AND TABLE_TYPE='BASE TABLE' ORDER BY TABLE_NAME")
					.Except(_arrayTablesLeftOut).ToList();
				foreach(string table in _arrayTables) {
					_dictColumns[table]=TestDb.Column(connection,"SELECT COLUMN_NAME FROM information_schema.COLUMNS WHERE TABLE_SCHEMA='"+_dbName+"' AND TABLE_NAME='"+table+"' ORDER BY ORDINAL_POSITION")
						.Where(x => !_arrayColumnsLeftOut.Contains(x)).ToArray();
					Assert.AreNotEqual(0,_dictColumns[table].Length,table);
				}
			}
			_start=File.ReadAllText(Path.Combine(GetFolder(),"records.sql"),new UTF8Encoding(false));
			TestDb.Connect(_dbName);
			Cache.Refresh(InvalidType.Prefs);
			ForkMigrationRunner.Run();
			using(MySqlConnection connection=Open()) {
				TestDb.Exec(connection,_start);
			}
			Cache.Refresh(InvalidType.AllLocal);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(!_isBuilt) {
				return;
			}
			TestDb.Drop(_dbName);
			TestDb.Connect(ProcDb.DbName);
			Cache.Refresh(InvalidType.AllLocal);
			Security.CurUser=_userodBefore;
		}

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			TestDb.Connect(_dbName);
			_actionWriteBefore=Hl7EventLog.ActionWriteOverride;
			Hl7EventLog.ActionWriteOverride=(source,text,eventLogEntryType) => _listLog.Add(text);
			Security.CurUser=new Userod { UserName="ODServiceSecUser" };//as the HL7 service
		}

		private Action<string,string,System.Diagnostics.EventLogEntryType>? _actionWriteBefore;

		[TestCleanup]
		public void TestCleanup() {
			Hl7EventLog.ActionWriteOverride=_actionWriteBefore;
			Security.CurUser=_userodBefore;
		}

		private static MySqlConnection Open() {
			MySqlConnection connection=TestDb.OpenServer();
			TestDb.Exec(connection,"USE `"+_dbName+"`");
			return connection;
		}

		///<summary>The records of records.sql, with the definition enabled (or eClinicalWorks without one), and what a case changes of the lists that the program keeps in memory read again.</summary>
		///<param name="isRecords">False after a case that only read: the records are as they were.</param>
		private static void Begin(string definition,Dictionary<string,string> dictSettings,bool isRecords=true) {
			using(MySqlConnection connection=Open()) {
				TestDb.Exec(connection,isRecords ? _start : "DELETE FROM hl7def; UPDATE program SET Enabled=0 WHERE ProgName='eClinicalWorks'; UPDATE programproperty SET PropertyValue='0' WHERE PropertyDesc='IsQuadAsToothNum';");
				if(definition==ECW_OLDER) {
					TestDb.Exec(connection,"UPDATE program SET Enabled=1 WHERE ProgName='eClinicalWorks'");
					foreach((string name,string value) in dictSettings) {
						TestDb.Exec(connection,"UPDATE programproperty SET PropertyValue='"+value+"' WHERE PropertyDesc='"+name+"'");
					}
				}
			}
			Cache.Refresh(InvalidType.Providers,InvalidType.Programs,InvalidType.HL7Defs);//all else that is kept in memory no case changes
			if(definition==ECW_OLDER) {
				return;
			}
			HL7Defs.EnableInternalForTests(Enum.Parse<HL7InternalType>(definition));
			using(MySqlConnection connection=Open()) {
				foreach((string name,string value) in dictSettings) {
					TestDb.Exec(connection,"UPDATE hl7def SET "+name+"='"+value+"'");
				}
			}
			HL7Defs.RefreshCache();
		}
		#endregion The database

		[TestMethod]
		public void Outgoing_AsTheProgramWritesIt() {
			Security.CurUser=new Userod { UserName=USER };
			JsonArray jsonArray=new JsonArray();
			JsonArray jsonArrayOlder=new JsonArray();
			foreach(OutCase outCase in GetOutCases()) {
				Begin(outCase.Definition,outCase.Settings,isRecords:jsonArray.Count+jsonArrayOlder.Count==0);
				DateTime dateTimeStart=DateTime.Now;
				string message=Write(outCase);
				JsonObject jsonObject=new JsonObject { ["Case"]=outCase.Name,["InternalType"]=outCase.Definition };
				foreach((string name,string value) in outCase.Settings) {
					jsonObject[name]=name=="Description" ? (JsonNode)value : value=="1";
				}
				jsonObject["Message"]=outCase.Call;
				jsonObject["Event"]=outCase.Event;
				Add(jsonObject,"PatNum",outCase.PatNum);
				Add(jsonObject,"AptNum",outCase.AptNum);
				if(outCase.Call=="DFT") {
					jsonObject["ProcNums"]=new JsonArray(outCase.ProcNums.Select(x => (JsonNode)x).ToArray());
					jsonObject["PdfDescription"]=outCase.PdfDescription;
					jsonObject["PdfBase64"]=outCase.Pdf;
				}
				if(outCase.Call=="SIU") {
					jsonObject["UserName"]=USER;
				}
				if(outCase.Call.In("ACK","SRR")) {
					jsonObject["AckControlId"]=CONTROL_RECEIVED;
					jsonObject["IsAccepted"]=outCase.IsAccepted;
					jsonObject["AckEvent"]=outCase.Event;
				}
				if(outCase.Bugs.Length>0) {
					jsonObject["Bugs"]=new JsonArray(outCase.Bugs.Select(x => (JsonNode)x).ToArray());
				}
				message=HideOut(message,dateTimeStart);
				jsonObject["Program"]=message;
				if(outCase.Bugs.Length>0) {
					(string here,string why)=MakeRight(message,outCase.Bugs);
					Assert.AreNotEqual(message,here,outCase.Name);
					jsonObject["Here"]=here;
					jsonObject["Why"]=why;
				}
				(outCase.Definition==ECW_OLDER ? jsonArrayOlder : jsonArray).Add(jsonObject);
			}
			JsonSerializerOptions jsonSerializerOptions=new JsonSerializerOptions(_jsonSerializerOptions) { WriteIndented=true,IndentSize=1,NewLine="\n" };
			//Both are made before either is compared, so that one run writes both.
			bool isWritten=Compare("cases-ecw-older.json",jsonArrayOlder.ToJsonString(jsonSerializerOptions),jsonArrayOlder);
			isWritten|=Compare("cases.json",jsonArray.ToJsonString(jsonSerializerOptions),jsonArray);
			SayWritten(isWritten);
		}

		[TestMethod]
		public void Incoming_AsTheProgramReadsIt() {
			JsonArray jsonArray=new JsonArray();
			foreach(InCase inCase in GetInCases()) {
				Begin(inCase.Definition,new Dictionary<string,string>());
				Dictionary<string,Dictionary<string,string[]>> dictBefore=_arrayTables.ToDictionary(x => x,ReadRows);
				Dictionary<string,string> dictChecksBefore=ReadChecks();
				_listLog.Clear();
				DateTime dateTimeStart=DateTime.Now;
				string error="";
				try {
					Read(inCase);
				}
				catch(Exception ex) {
					error=ex is HL7RefusedException || ex.GetType()==typeof(Exception) || ex is ApplicationException ? CutStack(ex.Message) : ex.GetType().Name;
				}
				foreach((string table,string check) in ReadChecks()) {
					Assert.IsTrue(check==dictChecksBefore[table] || _arrayTables.Contains(table),inCase.Name+": "+table+" changed, and the set does not say how.");
				}
				JsonObject jsonObject=new JsonObject { ["Case"]=inCase.Name,["InternalType"]=inCase.Definition,["Reader"]=inCase.Reader };
				if(inCase.Bugs.Length>0) {
					jsonObject["Bugs"]=new JsonArray(inCase.Bugs.Select(x => (JsonNode)x).ToArray());
				}
				jsonObject["Message"]=new JsonArray(inCase.Segments.Select(x => (JsonNode)x).ToArray());
				Add(jsonObject,"Error",error);
				if(_listLog.Count>0) {
					jsonObject["Log"]=new JsonArray(_listLog.Select(x => (JsonNode)CutStack(x)).ToArray());
				}
				JsonObject jsonObjectRows=new JsonObject();
				foreach(string table in _arrayTables) {
					JsonObject? jsonObjectTable=GetDifference(table,dictBefore[table],ReadRows(table),string.Join("\r\n",inCase.Segments),dateTimeStart);
					if(jsonObjectTable!=null) {
						jsonObjectRows[table]=jsonObjectTable;
					}
				}
				jsonObject["Rows"]=jsonObjectRows;
				jsonArray.Add(jsonObject);
			}
			StringBuilder stringBuilder=new StringBuilder();
			WriteJson(stringBuilder,new JsonObject { ["About"]=ABOUT_IN,["Cases"]=jsonArray },0);
			SayWritten(Compare("incoming.json",stringBuilder.ToString(),jsonArray));
		}

		///<summary>An eClinicalWorks message before it left the next definition's messages in eClinicalWorks' formats until the program was closed.</summary>
		[TestMethod]
		public void AnotherDefinitionAfterEClinicalWorks_HasItsOwnFormats() {
			Begin("eCWFull",new Dictionary<string,string>());
			MessageConstructor.GenerateDFT(new List<Procedure>(),EventTypeHL7.P03,Patients.GetPat(90501),Patients.GetPat(90501),90601,"progressnotes","");
			Begin("HL7v2_6",new Dictionary<string,string>());
			MessageHL7 messageHL7=MessageConstructor.GenerateADT(Patients.GetPat(90501),Patients.GetPat(90501),EventTypeHL7.A04);
			Assert.AreEqual("M",messageHL7.GetSegment(SegmentNameHL7.PID,true).GetFieldFullText(16));//eClinicalWorks has the word
		}

		#region What is written and read
		///<summary>The message as the API sends it, by the rules of docs/specs/api-hl7.md, section 8, for the bugs that the program has in it.</summary>
		private static (string here,string why) MakeRight(string message,int[] arrayBugs) {
			List<string> listSegments=message.Split("\r\n").ToList();
			List<string> listWhys=new List<string>();
			void Right(int bug,string why,Func<string,string> funcRight) {
				if(!arrayBugs.Contains(bug)) {
					return;
				}
				string before=string.Join("\r\n",listSegments);
				listSegments=listSegments.ConvertAll(x => funcRight(x));
				Assert.AreNotEqual(before,string.Join("\r\n",listSegments),"Bug "+bug+" is not in this message.");
				listWhys.Add("bug "+bug+": "+why);
			}
			Right(5,"separators in a text are escaped",x => x.Replace("O|Mark^s & Sons^A~B",@"O\F\Mark\S\s \T\ Sons^A\R\B").Replace(@"9 Back\slash St",@"9 Back\E\slash St"));
			Right(11,"a code has the year of the procedure's date",x => x.StartsWith("FT1|",StringComparison.Ordinal) ? x.Replace("^CD2^^^^2014^","^CD2^^^^"+x.Split('|')[4].Substring(0,4)+"^") : x);
			Right(18,"a race names its code system",x => x.StartsWith("PID|",StringComparison.Ordinal) ? Regex.Replace(x,@"(?<=[|~])(\d{4}-\d\^[^|~^]*)(?=[|~])","$1^CDCREC^^^^1") : x);
			Right(48,"the school's S is the sixth component",x => x.StartsWith("PV1|",StringComparison.Ordinal) ? x.Replace("^^^^^^S|","^^^^^S|") : x);
			Right(49,"a birth date that is not known is empty",x => x.Replace("|00010101|","||"));
			Assert.AreEqual(arrayBugs.Length,listWhys.Count,"A bug without its rule here.");
			return (string.Join("\r\n",listSegments),string.Join("; ",listWhys));
		}

		private static string Write(OutCase outCase) {
			EventTypeHL7 eventTypeHL7=outCase.Event=="" ? default : Enum.Parse<EventTypeHL7>(outCase.Event);
			Patient? patient=outCase.PatNum==0 ? null : Patients.GetPat(outCase.PatNum);
			Patient? patientGuar=patient==null ? null : Patients.GetPat(patient.Guarantor);
			Appointment? appointment=outCase.AptNum==0 ? null : Appointments.GetOneApt(outCase.AptNum);
			List<Procedure> listProcedures=outCase.ProcNums.Select(x => Procedures.GetOneProc(x,false)).ToList();
			if(outCase.Definition==ECW_OLDER) {
				EcwDFT ecwDFT=new EcwDFT();
				ecwDFT.InitializeEcw(outCase.AptNum,appointment?.ProvNum??patient!.PriProv,patient,outCase.Pdf,outCase.PdfDescription,outCase.ProcNums.Length==0,listProcedures);
				return ecwDFT.GenerateMessage();
			}
			MessageHL7? messageHL7=outCase.Call switch {
				"ADT" => MessageConstructor.GenerateADT(patient,patientGuar,eventTypeHL7),
				"SIU" => MessageConstructor.GenerateSIU(patient,patientGuar,eventTypeHL7,appointment),
				"DFT" => MessageConstructor.GenerateDFT(listProcedures,eventTypeHL7,patient,patientGuar,outCase.AptNum,outCase.PdfDescription,outCase.Pdf),
				"ACK" => MessageConstructor.GenerateACK(CONTROL_RECEIVED,outCase.IsAccepted,outCase.Event),
				"SRR" => MessageConstructor.GenerateSRR(patient,appointment,eventTypeHL7,CONTROL_RECEIVED,outCase.IsAccepted,outCase.Event),
				_ => throw new ArgumentOutOfRangeException(nameof(outCase),outCase.Call,"No such message."),
			};
			return messageHL7?.ToString()??throw new AssertFailedException(outCase.Name+": the definition has no such message.");
		}

		private static void Read(InCase inCase) {
			MessageHL7 messageHL7=new MessageHL7(string.Join("\r",inCase.Segments));
			switch(inCase.Reader) {
				case "Process":
					MessageParser.Process(messageHL7,false);
					return;
				case "Adt":
					EcwADT.ProcessMessage(messageHL7,false,false);
					return;
				case "AdtStandalone":
					EcwADT.ProcessMessage(messageHL7,true,false);
					return;
				case "Siu":
					EcwSIU.ProcessMessage(messageHL7,false);
					return;
				default:
					throw new ArgumentOutOfRangeException(nameof(inCase),inCase.Reader,"No such reader.");
			}
		}

		///<summary>A text of the program can have an exception with its stack, which names files of the computer that built it.</summary>
		private static string CutStack(string text) {
			return Regex.Replace(text,@"(\r?\n)\s+at .*$","",RegexOptions.Singleline);
		}
		#endregion What is written and read

		#region Rows
		///<summary>The checksum of every table, in one question.</summary>
		private static Dictionary<string,string> ReadChecks() {
			Dictionary<string,string> dictChecks=new Dictionary<string,string>();
			using(MySqlConnection connection=Open())
			using(MySqlCommand command=new MySqlCommand("CHECKSUM TABLE "+string.Join(",",_listTablesAll.Select(x => "`"+x+"`")),connection))
			using(MySqlDataReader reader=command.ExecuteReader()) {
				while(reader.Read()) {
					string table=reader.GetString(0);
					dictChecks.Add(table.Substring(table.IndexOf('.')+1),reader.IsDBNull(1) ? "" : reader.GetValue(1).ToString()!);
				}
			}
			return dictChecks;
		}

		///<summary>By key, which is every table's first column.</summary>
		private static Dictionary<string,string[]> ReadRows(string table) {
			Dictionary<string,string[]> dictRows=new Dictionary<string,string[]>();
			using(MySqlConnection connection=Open())
			using(MySqlCommand command=new MySqlCommand("SELECT "+string.Join(",",_dictColumns[table].Select(x => "CAST(`"+x+"` AS CHAR)"))+" FROM `"+table+"` ORDER BY `"+_dictColumns[table][0]+"`",connection))
			using(MySqlDataReader reader=command.ExecuteReader()) {
				while(reader.Read()) {
					string[] arrayValues=Enumerable.Range(0,reader.FieldCount).Select(x => reader.IsDBNull(x) ? "" : reader.GetString(x)).ToArray();
					dictRows.Add(arrayValues[0],arrayValues);
				}
			}
			return dictRows;
		}

		private static JsonObject? GetDifference(string table,Dictionary<string,string[]> dictBefore,Dictionary<string,string[]> dictAfter,string message,DateTime dateTimeStart) {
			string[] arrayColumns=_dictColumns[table];
			JsonArray jsonArrayAdded=new JsonArray();
			JsonArray jsonArrayChanged=new JsonArray();
			foreach((string key,string[] arrayAfter) in dictAfter) {
				JsonObject jsonObject=new JsonObject { [arrayColumns[0]]=key };
				if(!dictBefore.TryGetValue(key,out string[]? arrayBefore)) {
					for(int i=1;i<arrayColumns.Length;i++) {
						if(!_arrayEmpty.Contains(arrayAfter[i]) || arrayColumns[i]=="HL7Status") {//0 is a message that waits to be sent
							if(arrayColumns[i]!="MsgText") {
								jsonObject[arrayColumns[i]]=HideIn(arrayAfter[i],dateTimeStart);
							}
							else if(arrayAfter[i]!=message) {//an answer
								jsonObject[arrayColumns[i]]=HideOut(arrayAfter[i],dateTimeStart);
							}
						}
					}
					jsonArrayAdded.Add(jsonObject);
					continue;
				}
				for(int i=1;i<arrayColumns.Length;i++) {
					if(arrayAfter[i]!=arrayBefore[i] && arrayColumns[i]!="DateTStamp" && arrayColumns[i]!="SecDateTEdit") {//the time of the change says nothing more
						jsonObject[arrayColumns[i]]=new JsonArray(arrayBefore[i],HideIn(arrayAfter[i],dateTimeStart));
					}
				}
				if(jsonObject.Count>1) {
					jsonArrayChanged.Add(jsonObject);
				}
			}
			JsonArray jsonArrayDeleted=new JsonArray(dictBefore.Keys.Where(x => !dictAfter.ContainsKey(x)).Select(x => (JsonNode)x).ToArray());
			JsonObject jsonObjectTable=new JsonObject();
			foreach((string name,JsonArray jsonArray) in new[] { ("Added",jsonArrayAdded),("Changed",jsonArrayChanged),("Deleted",jsonArrayDeleted) }) {
				if(jsonArray.Count>0) {
					jsonObjectTable[name]=jsonArray;
				}
			}
			return jsonObjectTable.Count==0 ? null : jsonObjectTable;
		}

		private static string HideIn(string value,DateTime dateTimeStart) {
			if(DateTime.TryParseExact(value,"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime dateTime) && IsNow(dateTime,dateTimeStart)) {
				return NOW;
			}
			if(value==dateTimeStart.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture) || value==dateTimeStart.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+" 00:00:00") {
				return TODAY;
			}
			return CutStack(value);
		}

		private static string HideOut(string segment,DateTime dateTimeStart) {
			string text=Regex.Replace(segment,@"(?<![0-9a-f])[0-9a-f]{32}(?![0-9a-f])",CONTROL_ID_WRITTEN);
			return Regex.Replace(text,@"(?<!\d)\d{14}(?!\d)",
				x => DateTime.TryParseExact(x.Value,"yyyyMMddHHmmss",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime dateTime) && IsNow(dateTime,dateTimeStart) ? NOW_WRITTEN : x.Value);
		}

		private static bool IsNow(DateTime dateTime,DateTime dateTimeStart) {
			return dateTime>=dateTimeStart.AddSeconds(-5) && dateTime<=DateTime.Now.AddSeconds(5);
		}
		#endregion Rows

		#region The files
		private static string GetFolder() {
			return Path.GetDirectoryName(TestDb.FindRepoFile(Path.Combine("docs","specs","hl7","records.sql")))!;
		}

		private static void Add(JsonObject jsonObject,string name,string value) {
			if(value!="") {
				jsonObject[name]=value;
			}
		}

		private static void Add(JsonObject jsonObject,string name,long value) {
			if(value!=0) {
				jsonObject[name]=value;
			}
		}

		///<summary>True when the file was written instead.</summary>
		private static bool Compare(string file,string text,JsonArray jsonArray) {
			CollectionAssert.AllItemsAreUnique(jsonArray.Select(x => (string)x!["Case"]!).ToArray());
			Assert.IsFalse(text.Contains(Environment.MachineName,StringComparison.OrdinalIgnoreCase),"The name of this computer is in the set.");
			string[] arrayLines=text.Split('\n');
			string path=Path.Combine(GetFolder(),file);
			if(Environment.GetEnvironmentVariable(ENV_WRITE)=="1") {
				File.WriteAllText(path,string.Join("\r\n",arrayLines)+"\r\n",new UTF8Encoding(false));
				return true;
			}
			string[] arrayStored=File.ReadAllLines(path);
			int line=Enumerable.Range(0,Math.Max(arrayLines.Length,arrayStored.Length)).FirstOrDefault(x => arrayLines.ElementAtOrDefault(x)!=arrayStored.ElementAtOrDefault(x),-1);
			if(line<0) {
				return false;
			}
			string name=arrayStored.Take(line+1).LastOrDefault(x => x.Contains("\"Case\": ",StringComparison.Ordinal))?.Trim()??"";
			Assert.Fail(file+", line "+(line+1)+", "+name+"\r\nthe file:    "+arrayStored.ElementAtOrDefault(line)?.Trim()+"\r\nthe program: "+arrayLines.ElementAtOrDefault(line)?.Trim()
				+"\r\nThe API's side holds its messages against this file: write it anew with "+ENV_WRITE+"=1 only for a change that is meant, and tell them.");
			return false;
		}

		private static void SayWritten(bool isWritten) {
			if(isWritten) {
				Assert.Inconclusive("Written anew. Run it again without "+ENV_WRITE+" to compare.");
			}
		}

		///<summary>An object or a list without another one in it is one line, but the segments of a message, which are a line each.</summary>
		private static void WriteJson(StringBuilder stringBuilder,JsonNode? jsonNode,int depth,bool isLineEach=false) {
			string lineStart="\n"+new string('\t',depth+1);
			if(jsonNode is JsonObject jsonObject && (depth<=2 || jsonObject.Any(x => x.Value is JsonArray jsonArrayIn && jsonArrayIn.Count>0 && jsonArrayIn[0] is JsonObject))) {
				stringBuilder.Append('{');
				string separator="";
				foreach((string name,JsonNode? value) in jsonObject) {
					stringBuilder.Append(separator).Append(lineStart).Append('"').Append(name).Append("\": ");
					WriteJson(stringBuilder,value,depth+1,name=="Segments" || name=="Message" || name=="Log");
					separator=",";
				}
				stringBuilder.Append('\n').Append('\t',depth).Append('}');
				return;
			}
			if(jsonNode is JsonObject jsonObjectRows && jsonObjectRows.Any(x => x.Value is JsonObject)) {
				stringBuilder.Append('{');
				string separator="";
				foreach((string name,JsonNode? value) in jsonObjectRows) {
					stringBuilder.Append(separator).Append(lineStart).Append('"').Append(name).Append("\": ");
					WriteJson(stringBuilder,value,depth+1);
					separator=",";
				}
				stringBuilder.Append('\n').Append('\t',depth).Append('}');
				return;
			}
			if(jsonNode is JsonArray jsonArray && jsonArray.Count>0 && (isLineEach || jsonArray[0] is JsonObject)) {
				stringBuilder.Append('[');
				string separator="";
				foreach(JsonNode? jsonNodeIn in jsonArray) {
					stringBuilder.Append(separator).Append(lineStart);
					WriteJson(stringBuilder,jsonNodeIn,depth+1);
					separator=",";
				}
				stringBuilder.Append('\n').Append('\t',depth).Append(']');
				return;
			}
			stringBuilder.Append(jsonNode==null ? "null" : jsonNode.ToJsonString(_jsonSerializerOptions));
		}
		#endregion The files
	}
}
