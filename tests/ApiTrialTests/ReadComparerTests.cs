// READS-G10: that the comparison of two reads finds what it must (docs/port-notes/READS-G10.md), without a database and without a service.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using ApiTrialTests.Reads;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests {
	[TestClass]
	[DoNotParallelize]
	public class ReadComparerTests {
		///<summary>Two areas chose the same number for a made-up row: both rows are named, wherever the key stands among the columns. What only looks like the same number is not: another table, a number within a text, a
		///column that is no key, a table whose key has two columns, and a number that the database works out.</summary>
		[TestMethod]
		public void AMadeUpNumberGivenTwice_IsNamedWithBothRows() {
			Dictionary<string,string> dictPrimaryKeys=new Dictionary<string,string> { ["procedurelog"]="ProcNum",["patient"]="PatNum",["preference"]="PrefName",["patfield"]="PatFieldNum" };
			(string Name,string Sql)[] arrayParts=new[] {
				("One.SQL","SET @day=CURDATE();\r\nINSERT INTO procedurelog (ProcNum,PatNum,CodeNum,Note) VALUES (8000031,8000001,(SELECT MIN(CodeNum) FROM procedurecode WHERE LaymanTerm<>''),'a),(8000032; it''s'),\r\n"
					+"  (8000033,8000001,2,'');\r\nINSERT INTO patient (PatNum,LName) VALUES (8000031,'Example');INSERT INTO patfield (PatNum,FieldName) VALUES (8000001,'A'),(8000001,'B');"),
				("Two.SQL","INSERT INTO procedurelog (PatNum,ProcNum) VALUES (8000033,8000032),(8000002,8000031);INSERT INTO patient (PatNum,LName) VALUES (@next,'Example'),(@next,'Example');"
					+"INSERT INTO twokeys (ANum,BNum) VALUES (1,1),(1,2);INSERT INTO preference (PrefName,ValueString) VALUES ('Sample',''),('Sample','1');") };
			List<string> listTwice=MadeUpRows.FindTwice(arrayParts,dictPrimaryKeys);
			Assert.AreEqual(2,listTwice.Count,string.Join("\r\n",listTwice));
			Assert.AreEqual("procedurelog.ProcNum 8000031 is given twice: in One.SQL, (8000031,8000001,(SELECT MIN(CodeNum) FROM procedurecode WHE... and in Two.SQL, (8000002,8000031)",listTwice[0]);
			Assert.AreEqual("preference.PrefName 'Sample' is given twice: in Two.SQL, ('Sample','') and in Two.SQL, ('Sample','1')",listTwice[1]);
		}

		///<summary>What decides whether a read of the program's own is looked at for writing: in doubt it is.</summary>
		[TestMethod]
		public void AStatementThatMayWrite_IsLookedAt() {
			foreach(string statement in new[] { "SELECT * FROM patient WHERE DateTStamp>'2026-01-01'"," \r\nselect UpdateHistoryNum FROM updatehistory","SHOW TABLES","CHECKSUM TABLE `patient`" }) {
				Assert.IsTrue(StatementWatch.IsReading(statement),statement);
			}
			foreach(string? statement in new[] { null,"","INSERT INTO securitylog (PermType) VALUES (1)","update patient SET LName=''","SELECT 1;DELETE FROM task","SELECT 1 INTO @a","TRUNCATE famaging","(SELECT 1)",
				"/* a note */ SELECT 1","CALL a()","SELECT REPLACE(LName,'a','b') FROM patient" })
			{
				Assert.IsFalse(StatementWatch.IsReading(statement),statement);
			}
			StatementWatch statementWatch=new StatementWatch();
			statementWatch.Start();
			Assert.IsTrue(statementWatch.TakeMayHaveWritten(),"not through yet");
			statementWatch.Stop("UPDATE patient SET LName=''");
			Assert.IsTrue(statementWatch.TakeMayHaveWritten());
			Assert.IsFalse(statementWatch.TakeMayHaveWritten(),"asked for already");
			statementWatch.Start();
			statementWatch.Stop("SELECT 1");
			Assert.IsFalse(statementWatch.TakeMayHaveWritten());
		}

		private static DataTable MakeTable(params object?[][] rows) {
			DataTable table=new DataTable();
			table.Columns.Add("AptNum",typeof(long));
			table.Columns.Add("PatientName",typeof(string));
			table.Columns.Add("Fee",typeof(double));
			table.Columns.Add("AptDateTime",typeof(DateTime));
			foreach(object?[] row in rows) {
				table.Rows.Add(row.Select(x => x??DBNull.Value).ToArray());
			}
			return table;
		}

		private static object?[] MakeRow(long aptNum,string? name="Sampleton, Ada",double fee=90.5,int hour=9) {
			return new object?[] { aptNum,name,fee,new DateTime(2033,5,2,hour,0,0) };
		}

		private static ReadComparison Compare(object? direct,object? routed,ReadRules? readRules=null) {
			return ReadComparer.Compare(ReadResult.Make(direct),ReadResult.Make(routed),readRules??new ReadRules { Keys={ [ReadResult.NAME]="AptNum" } });
		}

		private static Difference AssertOne(ReadComparison readComparison,DifferenceKind differenceKind,string column="") {
			Assert.AreEqual(1,readComparison.Differences.Count,string.Join("\r\n",readComparison.Differences));
			Assert.AreEqual(differenceKind,readComparison.Differences[0].Kind,readComparison.Differences[0].ToString());
			Assert.AreEqual(column,readComparison.Differences[0].Column);
			return readComparison.Differences[0];
		}

		private static void AssertNone(ReadComparison readComparison) {
			Assert.AreEqual("",string.Join("\r\n",readComparison.Differences));
		}

		[TestMethod]
		public void Same_NothingFound() {
			AssertNone(Compare(MakeTable(MakeRow(1),MakeRow(2,name:null)),MakeTable(MakeRow(1),MakeRow(2,name:null))));
		}

		[TestMethod]
		public void AnotherType() {
			DataTable tableRouted=MakeTable();
			tableRouted.Columns.Remove("Fee");
			tableRouted.Columns.Add("Fee",typeof(string)).SetOrdinal(2);
			tableRouted.Rows.Add(1L,"Sampleton, Ada","90.5",new DateTime(2033,5,2,9,0,0));
			AssertOne(Compare(MakeTable(MakeRow(1)),tableRouted),DifferenceKind.Type,"Fee");
		}

		[TestMethod]
		public void AnotherOrder() {
			DataTable tableDirect=MakeTable(MakeRow(1),MakeRow(2),MakeRow(3));
			DataTable tableRouted=MakeTable(MakeRow(1),MakeRow(3),MakeRow(2));
			Difference difference=AssertOne(Compare(tableDirect,tableRouted),DifferenceKind.Order);
			Assert.AreEqual("2",difference.KeyA);
			Assert.AreEqual("3",difference.KeyB);
			AssertNone(Compare(tableDirect,tableRouted,new ReadRules { Keys={ [ReadResult.NAME]="AptNum" },TablesWithoutOrder=new[] { ReadResult.NAME } }));
			//Without a key too
			AssertOne(Compare(tableDirect,tableRouted,new ReadRules()),DifferenceKind.Order);
		}

		///<summary>Rows that are the same in the columns that the question sorts by come in any order; any others do not.</summary>
		[TestMethod]
		public void AnotherOrder_AmongRowsThatAreSortedAlike() {
			ReadRules readRules=new ReadRules { Keys={ [ReadResult.NAME]="AptNum" },OrderColumns={ [ReadResult.NAME]="AptDateTime,Other" } };
			DataTable tableDirect=MakeTable(MakeRow(1,hour:9),MakeRow(2,hour:9),MakeRow(3,hour:10));
			ReadComparison readComparison=Compare(tableDirect,MakeTable(MakeRow(2,hour:9),MakeRow(1,hour:9),MakeRow(3,hour:10)),readRules);
			AssertNone(readComparison);
			Assert.AreEqual(ReadResult.NAME,string.Join(",",readComparison.SortedAlike));//told, as a line may jump on a screen
			Assert.AreEqual(0,Compare(tableDirect,tableDirect,readRules).SortedAlike.Count);
			AssertOne(Compare(tableDirect,MakeTable(MakeRow(1,hour:9),MakeRow(3,hour:10),MakeRow(2,hour:9)),readRules),DifferenceKind.Order);
			readRules.OrderColumns[ReadResult.NAME]="Other";
			AssertOne(Compare(tableDirect,MakeTable(MakeRow(2,hour:9),MakeRow(1,hour:9),MakeRow(3,hour:10)),readRules),DifferenceKind.Order);
		}

		///<summary>A stored number without a name is answered as the member of number 0, and no other way.</summary>
		[TestMethod]
		public void EnumNumberWithoutAName() {
			ProcedureCode Make(ToothPaintingType toothPaintingType) => new ProcedureCode { CodeNum=1,PaintType=toothPaintingType };
			AssertNone(Compare(Make((ToothPaintingType)99),Make(ToothPaintingType.None),new ReadRules()));
			AssertOne(Compare(Make((ToothPaintingType)99),Make(ToothPaintingType.Extraction),new ReadRules()),DifferenceKind.Value,"PaintType");
			AssertOne(Compare(Make(ToothPaintingType.Extraction),Make(ToothPaintingType.None),new ReadRules()),DifferenceKind.Value,"PaintType");
			//An old procedure without a status (tools/ApiTrial/old-rows.sql has one, 7001913)
			AssertNone(Compare(new ProcMultiVisit { ProcMultiVisitNum=1,ProcStatus=0 },new ProcMultiVisit { ProcMultiVisitNum=1,ProcStatus=0 },new ReadRules()));
			AssertOne(Compare(new ProcMultiVisit { ProcMultiVisitNum=1,ProcStatus=0 },new ProcMultiVisit { ProcMultiVisitNum=1,ProcStatus=ProcStat.TP },new ReadRules()),DifferenceKind.Value,"ProcStatus");
		}

		[TestMethod]
		public void WhichRequestWasRefused() {
			Assert.IsTrue(ReadsHost.IsRefusal("getAppointmentPeriod 403 req-1"));
			Assert.IsTrue(ReadsHost.IsRefusal("GET /api/v1/patfields 403 , {}"));
			Assert.IsFalse(ReadsHost.IsRefusal("GET /api/v1/patfields/403 200 "));
			Assert.IsFalse(ReadsHost.IsRefusal("getAppointmentPeriod 200 req-403"));
		}

		[TestMethod]
		public void MissingRow_AddedRow_DoubledRow() {
			DataTable tableDirect=MakeTable(MakeRow(1),MakeRow(2),MakeRow(3));
			Assert.AreEqual("2",AssertOne(Compare(tableDirect,MakeTable(MakeRow(1),MakeRow(3))),DifferenceKind.Missing).KeyA);
			Assert.AreEqual("4",AssertOne(Compare(tableDirect,MakeTable(MakeRow(1),MakeRow(2),MakeRow(3),MakeRow(4))),DifferenceKind.Added).KeyB);
			Assert.AreEqual("3",AssertOne(Compare(tableDirect,MakeTable(MakeRow(1),MakeRow(2),MakeRow(3),MakeRow(3))),DifferenceKind.Added).KeyB);
			//Without a key: what is left over when the same rows are paired
			AssertOne(Compare(tableDirect,MakeTable(MakeRow(1),MakeRow(3)),new ReadRules()),DifferenceKind.Missing);
		}

		[TestMethod]
		public void OffByACent() {
			Difference difference=AssertOne(Compare(MakeTable(MakeRow(1,fee:90.5)),MakeTable(MakeRow(1,fee:90.51))),DifferenceKind.Value,"Fee");
			StringAssert.Contains(difference.ToString(),"+0.01");
			//A text that is a number: its form does not count, a cent does
			DataTable MakeTexts(string value) {
				DataTable table=new DataTable();
				table.Columns.Add("productionVal");
				table.Rows.Add(value);
				return table;
			}
			ReadRules readRules=new ReadRules { NumberColumns=new[] { "productionVal" } };
			AssertNone(Compare(MakeTexts("90.5"),MakeTexts("90.50"),readRules));
			AssertOne(Compare(MakeTexts("90.5"),MakeTexts("90.50"),new ReadRules()),DifferenceKind.Value,"productionVal");
			AssertOne(Compare(MakeTexts("90.50"),MakeTexts("90.51"),readRules),DifferenceKind.Value,"productionVal");
			AssertOne(Compare(MakeTexts("0"),MakeTexts(""),readRules),DifferenceKind.Value,"productionVal");
		}

		[TestMethod]
		public void EmptyAgainstNull() {
			Difference difference=AssertOne(Compare(MakeTable(MakeRow(1,name:"")),MakeTable(MakeRow(1,name:null))),DifferenceKind.Value,"PatientName");
			Assert.AreEqual("",difference.ValueA);
			Assert.AreEqual("NULL",difference.ValueB);
			AssertOne(Compare(new List<string>(),null),DifferenceKind.Value);//a list without a row is not the same as none
			AssertOne(Compare("",null),DifferenceKind.Value);//told of the whole result
		}

		private sealed class Charge {
			public string Code { get; set; }="";
			public double Fee { get; set; }
		}

		private sealed class Balance {
			public decimal? Amount { get; set; }
			public List<string> Notes { get; set; }=new List<string>();
			public List<Charge> Charges { get; set; }=new List<Charge>();
		}

		[TestMethod]
		public void UnknownAmount_IsNotZero() {
			Difference difference=AssertOne(Compare(new Balance(),new Balance { Amount=0 },new ReadRules()),DifferenceKind.Value,"Amount");
			Assert.AreEqual("NULL",difference.ValueA);
			Assert.AreEqual("0",difference.ValueB);
		}

		[TestMethod]
		public void ListWithinARow() {
			AssertNone(Compare(new Balance { Notes={ "a","b" } },new Balance { Notes={ "a","b" } },new ReadRules()));
			AssertOne(Compare(new Balance { Notes={ "a","b" } },new Balance { Notes={ "a" } },new ReadRules()),DifferenceKind.Value,"Notes");//a list of plain values is one cell
			Balance MakeCharges(params double[] arrayFees) => new Balance { Charges=arrayFees.Select(x => new Charge { Code="D0120",Fee=x }).ToList() };
			Assert.AreEqual("result.Charges",AssertOne(Compare(MakeCharges(50,60),MakeCharges(50),new ReadRules()),DifferenceKind.Missing).Table);
			AssertOne(Compare(MakeCharges(50,60),MakeCharges(50,60.01),new ReadRules()),DifferenceKind.Value,"Fee");
		}

		[TestMethod]
		public void ColumnMissing_AndColumnTooMany() {
			DataTable tableRouted=MakeTable(MakeRow(1));
			tableRouted.Columns.Remove("PatientName");
			AssertOne(Compare(MakeTable(MakeRow(1)),tableRouted),DifferenceKind.Column,"PatientName");
			AssertOne(Compare(tableRouted,MakeTable(MakeRow(1))),DifferenceKind.Column,"PatientName");
		}

		///<summary>As the program marks what an answer comes without.</summary>
		private static void SetNotKnown(TableBase row,params string[] arrayColumns) {
			typeof(TableBase).GetMethod("SetColumnsNotKnown",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(row,new object[] { arrayColumns });
		}

		private static List<Provider> MakeProviders(params string[] arrayColumnsNotKnown) {
			Provider provider=new Provider { ProvNum=1,Abbr="DOC",SSN="000000000",LName="Dentist" };
			if(arrayColumnsNotKnown.Length>0) {
				provider.SSN="";//what was set since would be known
				SetNotKnown(provider,arrayColumnsNotKnown);
			}
			return new List<Provider> { provider };
		}

		///<summary>The API answers money in cents. An old row with half a cent is told, and is no difference; any other cent is one.</summary>
		[TestMethod]
		public void AnAmountWithMoreThanTwoDecimals_RoundedToTheCent() {
			List<Provider> MakeGoal(double amount) => new List<Provider> { new Provider { ProvNum=1,HourlyProdGoalAmt=amount } };
			ReadComparison CompareAmounts(double direct,double routed) => Compare(MakeGoal(direct),MakeGoal(routed),new ReadRules());
			foreach((double direct,double routed) in new[] { (80.005,80.01),(33.333333333333336,33.33),(-0.004,0),(12.345,12.35),(1.005,1) }) {
				ReadComparison readComparison=CompareAmounts(direct,routed);
				AssertNone(readComparison);
				Assert.AreEqual("result.HourlyProdGoalAmt",string.Join(",",readComparison.Rounded));
			}
			AssertOne(CompareAmounts(80.005,80.02),DifferenceKind.Value,"HourlyProdGoalAmt");
			AssertOne(CompareAmounts(80.01,80),DifferenceKind.Value,"HourlyProdGoalAmt");
			AssertOne(CompareAmounts(80,80.005),DifferenceKind.Value,"HourlyProdGoalAmt");
		}

		///<summary>A field that a list comes without is told apart: named by the specification it is only counted, and any other is a difference. Reading it would not give an empty value but an error.</summary>
		[TestMethod]
		public void ListFieldLeftOut() {
			ReadRules readRules=new ReadRules { ColumnsLeftOut=new[] { "SSN" } };
			ReadComparison readComparison=Compare(MakeProviders(),MakeProviders("SSN"),readRules);
			AssertNone(readComparison);
			Assert.AreEqual("result.SSN",string.Join(",",readComparison.LeftOut));
			AssertOne(Compare(MakeProviders(),MakeProviders("SSN"),new ReadRules()),DifferenceKind.Column,"SSN");
			AssertOne(Compare(MakeProviders(),MakeProviders("SSN","MedicaidID"),readRules),DifferenceKind.Column,"MedicaidID");
			AssertNone(Compare(MakeProviders(),MakeProviders(),readRules));
		}

		///<summary>A read whose own side hides a field from the user, too: the same rows have to be without it. One more is a difference, and one that is given all the same.</summary>
		[TestMethod]
		public void AFieldThatBothSidesHide() {
			static List<Provider> Make(bool isFirstKnown,bool isSecondKnown) {
				List<Provider> listProviders=new List<Provider> { MakeProviders(isFirstKnown ? new string[0] : new[] { "SSN" })[0],MakeProviders(isSecondKnown ? new string[0] : new[] { "SSN" })[0] };
				listProviders[1].ProvNum=2;
				return listProviders;
			}
			AssertNone(Compare(Make(false,false),Make(false,false),new ReadRules()));
			AssertNone(Compare(Make(false,true),Make(false,true),new ReadRules()));
			AssertOne(Compare(Make(false,true),Make(false,false),new ReadRules()),DifferenceKind.Value,"SSN");
			AssertOne(Compare(Make(false,false),Make(false,true),new ReadRules()),DifferenceKind.Value,"SSN");
		}

		///<summary>A setting of a program link that holds a credential has no value, and its row says so.</summary>
		[TestMethod]
		public void ColumnLeftOutByTheRow() {
			static List<ProgramProperty> MakeProperty(bool isMasked,bool isKnown,bool isHighSecurity=false) {
				ProgramProperty programProperty=new ProgramProperty { ProgramPropertyNum=7,PropertyDesc="Key",PropertyValue=isKnown ? "sample" : "",IsMasked=isMasked,IsHighSecurity=isHighSecurity };
				if(!isKnown) {
					SetNotKnown(programProperty,"PropertyValue");
				}
				return new List<ProgramProperty> { programProperty };
			}
			ReadRules readRules=new ReadRules { ColumnsLeftOutBy={ ["PropertyValue"]="IsMasked,IsHighSecurity" } };
			ReadComparison readComparison=Compare(MakeProperty(true,true),MakeProperty(true,false),readRules);
			AssertNone(readComparison);
			Assert.AreEqual("result.PropertyValue (IsMasked,IsHighSecurity)",string.Join(",",readComparison.LeftOut));
			AssertNone(Compare(MakeProperty(false,true,true),MakeProperty(false,false,true),readRules));//the older rows of a credential are not marked as masked
			AssertNone(Compare(MakeProperty(false,true),MakeProperty(false,true),readRules));
			AssertOne(Compare(MakeProperty(false,true),MakeProperty(false,false),readRules),DifferenceKind.Column,"PropertyValue");
			Difference difference=AssertOne(Compare(MakeProperty(true,true),MakeProperty(true,true),readRules),DifferenceKind.Refused,"PropertyValue");
			Assert.IsFalse(difference.ToString().Contains("sample"),"The value is not told.");
		}

		///<summary>A preference that a list withholds: without a value it is counted, with one it is a fault.</summary>
		[TestMethod]
		public void RowLeftOut_IsNotKnown_AndOneGivenIsFound() {
			static List<Pref> MakePrefs(bool isKnown) {
				Pref pref=new Pref { PrefName="ArchiveKey",ValueString=isKnown ? "x" : "",Comments="" };
				if(!isKnown) {
					SetNotKnown(pref,"PrefNum","ValueString","Comments");
				}
				return new List<Pref> { new Pref { PrefNum=1,PrefName="PracticeTitle",ValueString="Example Dental",Comments="" },pref };
			}
			ReadRules readRules=new ReadRules { RowsLeftOut=new[] { "ArchiveKey" },ColumnOfRowsLeftOut="PrefName" };
			ReadComparison readComparison=Compare(MakePrefs(true),MakePrefs(false),readRules);
			AssertNone(readComparison);
			Assert.AreEqual("result (ArchiveKey)",string.Join(",",readComparison.LeftOut));
			Assert.AreEqual("ArchiveKey",AssertOne(Compare(MakePrefs(true),MakePrefs(true),readRules),DifferenceKind.Refused).KeyB);
		}

		[TestMethod]
		public void KeyThatTheReadDoesNotHave_StopsTheRun() {
			Assert.ThrowsExactly<ArgumentException>(() => Compare(MakeTable(MakeRow(1)),MakeTable(MakeRow(1)),new ReadRules { Keys={ [ReadResult.NAME]="PatNum" } }));
		}

		#region What was written
		private static ReadWritten MakeWritten(params LineWritten[] lines) {
			ReadWritten readWritten=new ReadWritten();
			readWritten.Lines.AddRange(lines);
			return readWritten;
		}

		private static readonly LineWritten _lineWritten=new LineWritten("66","6000001","7000001","Opened");
		private static readonly DateTime _dateTime=new DateTime(2033,5,2,9,0,0);

		[TestMethod]
		public void Written_NothingOrTheSameLine_IsRight() {
			Assert.AreEqual(0,new ReadWrites(Array.Empty<string>()).Judge(new ReadWritten(),new[] { (new ReadWritten(),_dateTime) }).Count);
			ReadWrites readWrites=new ReadWrites(new[] { "66" });
			Assert.AreEqual("",string.Join("\r\n",readWrites.Judge(MakeWritten(_lineWritten),new[] { (MakeWritten(_lineWritten),_dateTime),(new ReadWritten(),_dateTime.AddSeconds(1)) })));
			//The same patient again, by another case of the read: the program writes a line each time, the API one within 30 minutes
			Assert.AreEqual("",string.Join("\r\n",readWrites.Judge(MakeWritten(_lineWritten),new[] { (new ReadWritten(),_dateTime.AddMinutes(5)) })));
			Assert.AreEqual("",string.Join("\r\n",readWrites.Judge(MakeWritten(_lineWritten),new[] { (MakeWritten(_lineWritten),_dateTime.AddMinutes(31)) })));
		}

		[TestMethod]
		public void Written_ASecondLineWithin30Minutes_NoLine_AnotherLine_AreFaults() {
			(ReadWritten written,DateTime dateTime)[] MakeTwo(double minutes) => new[] { (MakeWritten(_lineWritten),_dateTime),(MakeWritten(_lineWritten),_dateTime.AddMinutes(minutes)) };
			string Judge(ReadWritten direct,(ReadWritten written,DateTime dateTime)[] arrayRouted) => string.Join("\r\n",new ReadWrites(new[] { "66" }).Judge(direct,arrayRouted));
			StringAssert.Contains(Judge(MakeWritten(_lineWritten),MakeTwo(1)),"a second one within 30 minutes");
			Assert.AreEqual("",Judge(MakeWritten(_lineWritten),MakeTwo(30)));
			StringAssert.Contains(Judge(MakeWritten(_lineWritten),new[] { (new ReadWritten(),_dateTime) }),"the API writes no such line");
			StringAssert.Contains(Judge(new ReadWritten(),new[] { (MakeWritten(_lineWritten),_dateTime) }),"the program's own way writes no such line");
			StringAssert.Contains(Judge(MakeWritten(_lineWritten),new[] { (MakeWritten(new LineWritten("66","6000001","7000002","Opened")),_dateTime) }),"PatNum=7000002");
			StringAssert.Contains(Judge(new ReadWritten(),new[] { (MakeWritten(new LineWritten("1","6000001","7000001","Opened")),_dateTime) }),"not a line this read may write");
			ReadWritten readWritten=new ReadWritten();
			readWritten.Others.Add("patient: Address changed");
			List<Difference> listDifferences=new ReadWrites(Array.Empty<string>()).Judge(new ReadWritten(),new[] { (readWritten,_dateTime) });
			Assert.AreEqual(DifferenceKind.Wrote,listDifferences.Single().Kind);
			Assert.AreEqual("patient",listDifferences[0].Table);
		}

		///<summary>The program writes one each time the window is opened, the service one within an hour, whatever was chosen and however often the list was filled.</summary>
		[TestMethod]
		public void AReport_HasOneLineWithinAnHour() {
			ReadWrites readWrites=new ReadWrites(new[] { "66" },isLineEachHour:true);
			Assert.IsFalse(readWrites.IsAskedAgain);
			string Judge(double minutes,int countLines) => string.Join("\r\n",readWrites.Judge(MakeWritten(_lineWritten),
				new[] { (MakeWritten(Enumerable.Repeat(_lineWritten,countLines).ToArray()),_dateTime.AddMinutes(minutes)) }));
			StringAssert.Contains(Judge(0,0),"(the API writes no such line)");
			Assert.AreEqual("",Judge(1,1));
			Assert.AreEqual("",Judge(59,0));
			StringAssert.Contains(Judge(60,1),"(a second one within 60 minutes)");
			StringAssert.Contains(Judge(121,0),"(the API writes no such line)");
			Assert.AreEqual("",Judge(122,1));
			StringAssert.Contains(Judge(200,2),"(a second one within 60 minutes)");
		}

		///<summary>The program's lines have the query's words; the service's are those of any report, with each run or once within an hour.</summary>
		[TestMethod]
		public void ARawReport_HasTheLineOfAReport() {
			LineWritten lineProgram=new LineWritten("19","1","0","SELECT 1");
			LineWritten lineService=new LineWritten("19","1","0","Patients - Raw report run.");
			ReadWrites readWrites=new ReadWrites(new[] { "19","22" },isLineEachHour:true,isRawReport:true);
			string Judge(double minutes,params LineWritten[] arrayLines) => string.Join("\r\n",readWrites.Judge(MakeWritten(lineProgram),new[] { (MakeWritten(arrayLines),_dateTime.AddMinutes(minutes)) }));
			StringAssert.Contains(Judge(0),"(the API writes no such line)");
			Assert.AreEqual("",Judge(1,lineService));
			Assert.AreEqual("",Judge(2,lineService));
			Assert.AreEqual("",Judge(30));
			StringAssert.Contains(Judge(31,lineService,lineService),"(not the one line of a report)");
			StringAssert.Contains(Judge(32,lineProgram),"(not the one line of a report)");
			StringAssert.Contains(Judge(200),"(the API writes no such line)");
			Assert.AreEqual("",Judge(300,new LineWritten("22","1","0","PH Raw Screening")));
			Assert.AreEqual("",Judge(400,new LineWritten("22","1","0","PH Raw population")));
			StringAssert.Contains(Judge(500,new LineWritten("22","1","0","PH Raw")),"(not the one line of a report)");
		}

		///<summary>A user whom the API refuses has no line, and it is none that is missing.</summary>
		[TestMethod]
		public void ARawReportThatIsRefused_HasNoLine() {
			ReadWrites readWrites=new ReadWrites(new[] { "19","22" },isLineEachHour:true,isRawReport:true);
			Assert.AreEqual(0,readWrites.Judge(new ReadWritten(),new[] { (new ReadWritten(),_dateTime) },isRefused:true).Count);
			StringAssert.Contains(readWrites.Judge(new ReadWritten(),new[] { (MakeWritten(new LineWritten("19","1","0","Patients - Raw report run.")),_dateTime) },isRefused:true).Single().ToString(),"(not the one line of a report)");
		}

		[TestMethod]
		public void Written_AReread_HasNoLine_AndASecondOpeningHasItsOwn() {
			ReadWrites readWrites=new ReadWrites(new[] { "66" },isLineEachTime:true,isReread:true);
			Assert.IsTrue(readWrites.IsAskedAgain);
			(ReadWritten written,DateTime dateTime)[] arrayTwo=new[] { (MakeWritten(_lineWritten),_dateTime),(MakeWritten(_lineWritten),_dateTime.AddSeconds(1)) };
			(ReadWritten written,DateTime dateTime)[] arrayOne=new[] { (MakeWritten(_lineWritten),_dateTime),(new ReadWritten(),_dateTime.AddSeconds(1)) };
			Assert.AreEqual(0,readWrites.Judge(MakeWritten(_lineWritten),arrayOne).Count);
			Assert.AreEqual(0,readWrites.Judge(MakeWritten(_lineWritten),arrayOne).Count,"another case of the same patient is an opening again");
			StringAssert.Contains(readWrites.Judge(MakeWritten(_lineWritten),arrayTwo).Single().ToString(),"a reread writes no second one");
			Assert.AreEqual(0,readWrites.JudgeOpenings(MakeWritten(_lineWritten),arrayTwo).Count);
			StringAssert.Contains(readWrites.JudgeOpenings(MakeWritten(_lineWritten),arrayOne).Single().ToString(),"the API writes no such line");
		}
		#endregion What was written

		#region Times
		[TestMethod]
		public void Times_MedianAndRoundTrips() {
			Assert.AreEqual(3,ReadsHost.GetMedian(new List<double> { 100,1,3 }));
			Assert.AreEqual(2.5,ReadsHost.GetMedian(new List<double> { 100,1,3,2 }));
			ReadTime readTime=new ReadTime { Case="now",Pairs=10,DirectMs=2,DirectCommands=5,RoutedMs=4,RoutedCalls=1,ServerMs=3,DirectMsSlowest=6,RoutedMsSlowest=7 };
			Assert.AreEqual((52.0,14.0),readTime.WithRoundTrip(10));
			string line=ReadRun.GetTimeLine("Example",readTime);
			StringAssert.Contains(line,"slower than the direct read with 0, 0.3 ms");
			StringAssert.Contains(line,"\t1.0\t6.0 / 7.0\t2.0 / 4.0\t");
			Assert.IsFalse(line.Contains("ms, 3",StringComparison.Ordinal),line);
		}

		[TestMethod]
		public void ServerTime_IsReadInEitherOrder_AndMissingPartsAreNone() {
			const string HEADER="caller;dur=4.2, wait;dur=0.1, db;desc=\"12\";dur=7.5, total;dur=13.25";
			Assert.AreEqual(4.2,ServerTime.GetMs(HEADER,"caller"));
			Assert.AreEqual(7.5,ServerTime.GetMs(HEADER,"db"));
			Assert.AreEqual(12,ServerTime.GetCountStatements(HEADER));
			Assert.AreEqual(3,ServerTime.GetCountStatements("total;dur=2,db;dur=1.5;desc=3"));
			Assert.AreEqual(0,ServerTime.GetMs(HEADER,"screen"));
			Assert.AreEqual(0,ServerTime.GetMs("","total"));
			Assert.AreEqual(27,CallParts.GetSlow(Enumerable.Range(1,30).Select(x => (double)x).ToList()));
		}
		#endregion Times

		#region The table of the reads
		///<summary>What -Action of Run-ApiTrial.ps1 says for the reads.</summary>
		[TestMethod]
		public void IsAskedFor_ByWords_AndWithoutThoseAfterAnExclamationMark() {
			string Ask(string words) => string.Join("|",new[] { "Report, Payments","Setup, Certs","Select Patient" }.Where(x => ReadLists.IsAskedFor(x,words)));
			Assert.AreEqual("Report, Payments|Setup, Certs|Select Patient",Ask(""));
			Assert.AreEqual("Report, Payments|Setup, Certs",Ask("report, ;;certs"));
			Assert.AreEqual("Setup, Certs|Select Patient",Ask("!report, "));
			Assert.AreEqual("Select Patient",Ask("!report, ;;!Setup, "));
			Assert.AreEqual("Setup, Certs",Ask("S;;!patient;;!Report"));
		}

		///<summary>The report until today and the one of the whole month.</summary>
		[TestMethod]
		public void CheckNames_TwoWithTheSameName_AreASlipButOnTheLastAndTheFirstDayOfAMonth() {
			ReadCase[] arrayReadCases=new[] { "a","b","a" }.Select(x => new ReadCase(x,() => x)).ToArray();
			CollectionAssert.AreEqual(new[] { arrayReadCases[0],arrayReadCases[1] },ReadsHost.CheckNames("Report",arrayReadCases,new DateTime(2026,12,31,1,0,0)));
			CollectionAssert.AreEqual(new[] { arrayReadCases[0],arrayReadCases[1] },ReadsHost.CheckNames("Report",arrayReadCases,new DateTime(2028,2,29)));
			CollectionAssert.AreEqual(new[] { arrayReadCases[0],arrayReadCases[1] },ReadsHost.CheckNames("Report",arrayReadCases,new DateTime(2027,1,1,0,5,0)));
			InvalidOperationException exception=Assert.ThrowsExactly<InvalidOperationException>(() => ReadsHost.CheckNames("Report",arrayReadCases,new DateTime(2026,12,30)));
			StringAssert.Contains(exception.Message,"two cases with the name a");
		}

		///<summary>What OPMS_TRIAL_READS says.</summary>
		[TestMethod]
		public void Choose_ByPartsOfTheNames_AndAPartThatNoReadHasIsAnError() {
			Assert.AreEqual(ReadLists.All.Count,ReadLists.Choose(ReadLists.All,null).Count);
			Assert.AreEqual(ReadLists.All.Count,ReadLists.Choose(ReadLists.All," | ").Count);
			List<ReadTrial> listChosen=ReadLists.Choose(ReadLists.All,"report, payments|SELECT PATIENT");
			CollectionAssert.IsSubsetOf(new[] { "Report, Payments","Select Patient, the list of a search" },listChosen.Select(x => x.Name).ToList());
			Assert.AreEqual("",string.Join(", ",listChosen.Select(x => x.Name).Where(x => !x.Contains("Report, Payments") && !x.Contains("Select Patient"))));
			Assert.AreEqual(0,ReadLists.Choose(ReportReads.Get(),"Select Patient").Count);
			StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => ReadLists.Choose(ReadLists.All,"Report, |Xylophone")).Message,"Xylophone");
		}

		[TestMethod]
		public void SwitchesOfWindows_AreThere_AndNameAReadThatIsThere() {
			Type[] arrayTypes=new[] { typeof(Appointments),typeof(OpenPmsDental.FormOpenDental),typeof(OpenPmsDental.FrmPatientSelect) }.SelectMany(x => x.Assembly.GetTypes()).ToArray();
			List<string> listProblems=new List<string>();
			foreach(string place in WindowSwitches.ComparedBy.Keys.Concat(WindowSwitches.NotCompared.Keys)) {
				string[] arrayParts=place.Split('.');
				if(!arrayTypes.Where(x => x.Name==arrayParts[0]).SelectMany(x => x.GetMembers(BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly))
					.Any(x => x.Name==arrayParts[1])) {
					listProblems.Add(place+", which the program has not");
				}
			}
			listProblems.AddRange(WindowSwitches.ComparedBy.Where(x => ReadLists.All.All(y => y.Name!=x.Value)).Select(x => x.Key+" names the read "+x.Value+", which is not there"));
			listProblems.AddRange(WindowSwitches.ComparedBy.Where(x => ReadLists.All.Any(y => y.Name==x.Value && y.IsOnlyTimed)).Select(x => x.Key+" names the read "+x.Value+", which compares nothing"));
			listProblems.AddRange(WindowSwitches.ComparedBy.Keys.Intersect(WindowSwitches.NotCompared.Keys).Select(x => x+" is there twice"));
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems));
		}

		[TestMethod]
		public void Table_NamesOnce_MethodsThere_RightsAsTheSpecificationHasThem() {
			List<string> listProblems=new List<string>();
			listProblems.AddRange(ReadLists.All.GroupBy(x => x.Name).Where(x => x.Count()>1).Select(x => x.Key+" is there twice"));
			foreach(ReadTrial readTrial in ReadLists.All) {
				foreach(string covered in readTrial.Covers) {
					string[] arrayParts=covered.Split('.');
					bool isThere=typeof(Appointments).Assembly.GetTypes().Where(x => x.Name==arrayParts[0])
						.SelectMany(x => x.GetMethods(BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly)).Any(x => x.Name==arrayParts[1]);
					if(!isThere) {
						listProblems.Add(readTrial.Name+" covers "+covered+", which the program has not");
					}
				}
				if(readTrial.Operations.Length==0) {
					listProblems.Add(readTrial.Name+" names no operation");
				}
				string rights=string.Join(",",readTrial.Rights.Select(x => x.ToString()).OrderBy(x => x,StringComparer.Ordinal));
				//An operation asks for one of its rights. A read that needs several operations is for whoever has a right that each of them takes.
				List<string>? listRightsOfAll=null;
				List<string>? listRightsInWords=null;
				bool isOpenAsked=false;
				List<string> listAsked=new List<string>();
				foreach(ApiOperation apiOperation in readTrial.Operations) {
					if(apiOperation==ApiOperations.ShowPatientField && readTrial.Rights.All(x => x==EnumPermType.PatientSSNView || x==EnumPermType.PatientDOBView)) {
						continue;//one or the other by the field, so the specification says it in words
					}
					if(apiOperation==ApiOperations.GetReportRun || apiOperation==ApiOperations.ListReportRunRows) {
						continue;//the run of whoever started it, so nothing more is asked for
					}
					if((apiOperation==ApiOperations.GetRecordAuditTrail || apiOperation==ApiOperations.RunReport) && readTrial.Rights.Length>0 && readTrial.Rights.All(x => apiOperation.Permission.Split(',').Contains(x.ToString()))) {
						continue;//some of them by the kind of the record or by the report's definition, in words too
					}
					if((apiOperation==ApiOperations.GetDocumentView || apiOperation==ApiOperations.GetMountView || apiOperation==ApiOperations.GetImagesToChoose || apiOperation==ApiOperations.GetSheetWhole
						|| apiOperation==ApiOperations.GetEtransEdit)
						&& readTrial.Rights.Length>0 && readTrial.Rights.All(x => apiOperation.Permission.Split(',').Contains(x.ToString()))) {
						listRightsInWords=(listRightsInWords??apiOperation.Permission.Split(',').ToList()).Intersect(apiOperation.Permission.Split(',')).ToList();
						continue;//some of them by what the image is opened or chosen for, or by the kind of the sheet or the transaction, in words too
					}
					if(apiOperation==ApiOperations.ListRecordUses && (rights==nameof(EnumPermType.FeeSchedEdit) || rights==nameof(EnumPermType.Setup))) {
						continue;//by the kind of the record, in words too
					}
					string[] arrayRights=(apiOperation.Permission??"").Split(new[] { ',','|',' ' },StringSplitOptions.RemoveEmptyEntries);
					listAsked.Add(apiOperation.OperationId+" \""+apiOperation.Permission+"\"");
					if(arrayRights.Length==0) {
						isOpenAsked=true;//for whoever is signed in, so the others' rights decide
						continue;
					}
					listRightsOfAll=(listRightsOfAll??arrayRights.ToList()).Intersect(arrayRights).ToList();
				}
				if(listRightsOfAll!=null && listRightsInWords!=null) {
					listRightsOfAll=listRightsOfAll.Intersect(listRightsInWords).ToList();//never one that the operation in words doesn't name at all
				}
				if(listRightsOfAll==null && isOpenAsked) {
					listRightsOfAll=new List<string>();
				}
				if(listRightsOfAll!=null && string.Join(",",listRightsOfAll.OrderBy(x => x,StringComparer.Ordinal))!=rights) {
					listProblems.Add(readTrial.Name+" has the rights \""+rights+"\", the specification "+string.Join(", ",listAsked));
				}
			}
			Assert.AreEqual("",string.Join("\r\n",listProblems));
		}
		#endregion The table of the reads

		///<summary>A read in no project would be compared by none.</summary>
		[TestMethod]
		public void EveryRead_IsInOneGroup() {
			ReadGroup[] arrayReadGroups=Enum.GetValues<ReadGroup>();
			Assert.IsTrue(arrayReadGroups.All(x => ReadLists.Get(x).Count>10));
			CollectionAssert.AreEquivalent(ReadLists.All.Select(x => x.Name).ToList(),arrayReadGroups.SelectMany(ReadLists.Get).Select(x => x.Name).ToList());
			CollectionAssert.AreEquivalent(ReportReads.Get().Select(x => x.Name).ToList(),ReadLists.Get(ReadGroup.Reports).Concat(ReadLists.Get(ReadGroup.ReportLists)).Select(x => x.Name).ToList());
		}

		///<summary>Each row of Allowed/Reads names the port note and the section that decide it, and the note names the column.</summary>
		[TestMethod]
		public void AllowedReads_EachHasItsSection() {
			List<string> listProblems=new List<string>();
			foreach(AllowedDifference allowedDifference in AllowedList.ReadFolder(ReadsTests.FolderAllowed+"|"+ReadsTests.FolderAllowedService).Entries) {
				Match match=Regex.Match(allowedDifference.ParityRow,"^(READS-[A-Z0-9-]+) ([A-Z])$");
				if(!match.Success) {
					listProblems.Add(allowedDifference+": its reason is no \"READS-S2 C\"");
					continue;
				}
				string[] arraySections=Regex.Split(File.ReadAllText(RepoFile.Find("docs","port-notes",match.Groups[1].Value+".md")),@"^## ",RegexOptions.Multiline);
				string? section=arraySections.FirstOrDefault(x => x.StartsWith(match.Groups[2].Value+". ",StringComparison.Ordinal));
				if(section==null || !section.Contains(allowedDifference.Column,StringComparison.Ordinal)) {
					listProblems.Add(allowedDifference+": "+allowedDifference.ParityRow+" does not name "+allowedDifference.Column);
				}
				if(allowedDifference.Action!="*" && !ReadLists.All.Any(x => x.Name==allowedDifference.Action)) {
					listProblems.Add(allowedDifference+": no read has this name");
				}
			}
			Assert.AreEqual("",string.Join("\r\n",listProblems));
		}
	}
}
