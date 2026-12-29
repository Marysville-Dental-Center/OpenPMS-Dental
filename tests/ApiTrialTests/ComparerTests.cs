// The comparison by itself, on rows made up here (docs/specs/api-trial.md, section 4). No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ApiTrialTests {
	[TestClass]
	[DoNotParallelize]
	public class ComparerTests {
		private static readonly DateTime _dateTime=new DateTime(2026,3,2,10,0,0);
		private static readonly Dictionary<string,TableShape> _dictShapes=new[] {
			new TableShape("patient",new[] { "PatNum","LName","City","BalTotal","DateTStamp","Guarantor" },new[] { "PatNum" },true),
			new TableShape("patientnote",new[] { "PatNum","Medical" },new[] { "PatNum" },false),
			new TableShape("procedurelog",new[] { "ProcNum","PatNum","ProcFee","SecDateTEntry","Token" },new[] { "ProcNum" },true),
			new TableShape("procnote",new[] { "ProcNoteNum","ProcNum","PatNum","Note" },new[] { "ProcNoteNum" },true),
			new TableShape("securitylog",new[] { "SecurityLogNum","PermType","LogText","PatNum","LogDateTime","FKey" },new[] { "SecurityLogNum" },true),
			new TableShape("signalod",new[] { "SignalNum","IType","SigDateTime","FKeyType","FKey" },new[] { "SignalNum" },true),
			new TableShape("etransmessagetext",new[] { "EtransMessageTextNum","MessageText" },new[] { "EtransMessageTextNum" },true),
			new TableShape("hl7msg",new[] { "HL7MsgNum","MsgText","AptNum","PatNum" },new[] { "HL7MsgNum" },true),
			new TableShape("claimformitem",new[] { "ClaimFormItemNum","ClaimFormNum","FieldName","XPos","DateTStamp" },new[] { "ClaimFormItemNum" },true),
			new TableShape("hiequeue",new[] { "HieQueueNum","PatNum" },new[] { "HieQueueNum" },true),
			new TableShape("language",new[] { "LanguageNum","ClassType","English" },new[] { "LanguageNum" },true),
			new TableShape("document",new[] { "DocNum","FileName" },new[] { "DocNum" },true),
		}.ToDictionary(x => x.Name);
		private Side _sideA=new Side();
		private Side _sideB=new Side();
		private readonly KeyPairs _keyPairs=new KeyPairs();

		///<summary>A made-up database: tables of rows, each a list of values in the order of the shape's columns.</summary>
		private sealed class Side {
			public readonly Dictionary<string,List<string?[]>> Before=_dictShapes.Keys.ToDictionary(x => x,x => new List<string?[]>());
			public readonly Dictionary<string,List<string?[]>> After=_dictShapes.Keys.ToDictionary(x => x,x => new List<string?[]>());
			public readonly List<string> Said=new List<string>();
			///<summary>Tables that the database's own check says are as before: a trial does not read them again.</summary>
			public readonly HashSet<string> Unchanged=new HashSet<string>();

			public Side Had(string table,params string?[] values) {
				Before[table].Add(values);
				After[table].Add(values);
				return this;
			}

			public Side Adds(string table,params string?[] values) {
				After[table].Add(values);
				return this;
			}

			public Side Changes(string table,string key,string column,string? value) {
				int index=After[table].FindIndex(x => x[0]==key);
				string?[] arrayValues=(string?[])After[table][index].Clone();
				arrayValues[_dictShapes[table].GetPosition(column)]=value;
				After[table][index]=arrayValues;
				return this;
			}

			public Side Deletes(string table,string key) {
				After[table].RemoveAll(x => x[0]==key);
				return this;
			}

			public SideResult ToResult() {
				SideResult sideResult=new SideResult { Start=_dateTime,End=_dateTime.AddSeconds(1),Said=Said };
				sideResult.FuncGetRows=x => !_dictShapes.ContainsKey(x) || !After.ContainsKey(x) ? null : new TableRows(_dictShapes[x],After[x].Select(y => new Row(_dictShapes[x],y)));
				foreach(TableShape tableShape in _dictShapes.Values.Where(x => !Unchanged.Contains(x.Name))) {
					sideResult.Add(new TableRows(tableShape,Before[tableShape.Name].Select(x => new Row(tableShape,x))),
						new TableRows(tableShape,After[tableShape.Name].Select(x => new Row(tableShape,x))));
				}
				return sideResult;
			}
		}

		private static ColumnRules MakeRules() {
			ColumnRules columnRules=new ColumnRules();
			foreach(string name in new[] { "patientnote","procedurelog","procnote","securitylog","hiequeue" }) {
				columnRules.Add(name,"PatNum",new ColumnRule(ColumnKind.Reference,new[] { "patient" }));
			}
			columnRules.Add("patient","Guarantor",new ColumnRule(ColumnKind.Reference,new[] { "patient" }));
			columnRules.Add("procnote","ProcNum",new ColumnRule(ColumnKind.Reference,new[] { "procedurelog" }));
			columnRules.Add("patient","DateTStamp",new ColumnRule(ColumnKind.Time));
			columnRules.Add("claimformitem","DateTStamp",new ColumnRule(ColumnKind.Time));
			columnRules.Add("procedurelog","SecDateTEntry",new ColumnRule(ColumnKind.Time));
			columnRules.Add("procedurelog","Token",new ColumnRule(ColumnKind.Random));
			columnRules.Add("document","FileName",new ColumnRule(ColumnKind.FileName));
			columnRules.Add("securitylog","LogDateTime",new ColumnRule(ColumnKind.Time));
			columnRules.Add("securitylog","LogText",new ColumnRule(ColumnKind.Text,new[] { "procedurelog" }));
			columnRules.Add("securitylog","FKey",new ColumnRule(ColumnKind.Reference,new[] { "procedurelog" },"PermType","27"));
			columnRules.Add("signalod","FKey",new ColumnRule(ColumnKind.Reference,new[] { "patient" },"FKeyType","PatNum"));
			columnRules.Add("hl7msg","PatNum",new ColumnRule(ColumnKind.Reference,new[] { "patient" }));
			columnRules.Add("etransmessagetext","MessageText",new ColumnRule(ColumnKind.X12,new[] { "patient" }));
			columnRules.Add("hl7msg","MsgText",new ColumnRule(ColumnKind.Hl7,new[] { "patient" }));
			return columnRules;
		}

		private List<Difference> Compare() {
			return new Comparer(MakeRules(),_keyPairs).Compare(_sideA.ToResult(),_sideB.ToResult());
		}

		private void AssertSame() {
			List<Difference> listDifferences=Compare();
			Assert.AreEqual(0,listDifferences.Count,string.Join("\r\n",listDifferences));
		}

		private Difference AssertOne(DifferenceKind kind,string table,string column) {
			List<Difference> listDifferences=Compare();
			Assert.AreEqual(1,listDifferences.Count,string.Join("\r\n",listDifferences));
			Assert.AreEqual(kind+" "+table+"."+column,listDifferences[0].Kind+" "+listDifferences[0].Table+"."+listDifferences[0].Column);
			return listDifferences[0];
		}

		///<summary>Two new rows that say the same: the one stored under a given number, which both sides have, is the same row, wherever the other one's next free number sorts.</summary>
		[TestMethod]
		public void NewRowsThatSayTheSame_AreThoseOfTheSameKeyFirst() {
			foreach(Side side in new[] { _sideA,_sideB }) {
				side.Adds("patient","7999999","Sample","Salem","0",null,null);
			}
			_sideA.Adds("patient","7002000","Sample","Salem","0",null,null);
			_sideB.Adds("patient","49600000","Sample","Salem","0",null,null);
			AssertSame();
			Assert.AreEqual("7999999",_keyPairs.ToB("patient","7999999"));
			Assert.AreEqual("49600000",_keyPairs.ToB("patient","7002000"));
		}

		///<summary>The comparison of a whole run: partners stay partners, though one's number is what the other side gave to the row after it.</summary>
		[TestMethod]
		public void NewRowsThatSayTheSame_KeepThePartnersOfTheComparisonBefore() {
			_keyPairs.Pair("patient","7002000","49600000");
			_keyPairs.Pair("patient","7002001","7002000");
			KeyPairs keyPairs=new KeyPairs(_keyPairs);
			_sideA.Adds("patient","7002000","Sample","Salem","0",null,null).Adds("patient","7002001","Sample","Salem","0",null,null);
			_sideB.Adds("patient","49600000","Sample","Salem","0",null,null).Adds("patient","7002000","Sample","Salem","0",null,null);
			List<Difference> listDifferences=new Comparer(MakeRules(),keyPairs).Compare(_sideA.ToResult(),_sideB.ToResult());
			Assert.AreEqual(0,listDifferences.Count,string.Join("\r\n",listDifferences));
			Assert.AreEqual("49600000",keyPairs.ToB("patient","7002000"));
			Assert.AreEqual("7002000",keyPairs.ToB("patient","7002001"));
		}

		///<summary>The same for rows that are not equal on the two sides: the partner of before comes before the one that is as much like it.</summary>
		[TestMethod]
		public void NewRowsThatDiffer_KeepThePartnersOfTheComparisonBefore() {
			_keyPairs.Pair("patient","7002000","49600001");
			_keyPairs.Pair("patient","7002001","49600000");
			KeyPairs keyPairs=new KeyPairs(_keyPairs);
			_sideA.Adds("patient","7002000","Sample","Salem","140",null,null).Adds("patient","7002001","Sample","Salem","140",null,null);
			_sideB.Adds("patient","49600000","Sample","Salem","0",null,null).Adds("patient","49600001","Sample","Salem","0",null,null);
			List<Difference> listDifferences=new Comparer(MakeRules(),keyPairs).Compare(_sideA.ToResult(),_sideB.ToResult());
			Assert.AreEqual(2,listDifferences.Count,string.Join("\r\n",listDifferences));
			Assert.AreEqual("49600001",keyPairs.ToB("patient","7002000"));
			Assert.AreEqual("49600000",keyPairs.ToB("patient","7002001"));
		}

		///<summary>Two lines of the Audit Trail: the first names a file, whose name is each side's own, and only one side fills its key; a number in the second (a tooth) is also the
		///number of a new row on one side. Each line is the partner of the one that says the same.</summary>
		[TestMethod]
		public void LinesThatSayTheSameInTheirOwnNumbers_ArePartners() {
			void Row(Side side,string keyProc,string fileName,string keyLog1,string keyLog2,string fKey) {
				side.Had("document","21",fileName);
				side.Adds("procedurelog",keyProc,"0","80",null,null);
				side.Adds("securitylog",keyLog1,"89","Document Edited: "+fileName+" teeth changed from '8' to '9'","0",null,fKey);
				side.Adds("securitylog",keyLog2,"89","Mount Edited: Two views, slot 1 teeth changed from '8' to '9'","0",null,"0");
			}
			Row(_sideA,"9","ExampleRobin8080108.png","7002857","7002858","0");
			Row(_sideB,"4009","ExampleRobin21400106.png","48700350","48700351","21");
			AssertOne(DifferenceKind.Value,"securitylog","FKey");
			Assert.AreEqual("48700350",_keyPairs.ToB("securitylog","7002857"));
			Assert.AreEqual("48700351",_keyPairs.ToB("securitylog","7002858"));
		}

		///<summary>A reminder's next day with the time of now; and a time that an action before wrote, each side in its own second, copied later.</summary>
		[TestMethod]
		public void TheTimeOfTheWrite_OnAnotherDay_OrOfAnActionBefore_IsTheSame() {
			string At(int days,int seconds) {
				return _dateTime.AddDays(days).AddSeconds(seconds).ToString("yyyy-MM-dd HH:mm:ss");
			}
			void Row(int daysA,int daysB) {
				_sideA=new Side().Adds("procedurelog","30","0","80",At(daysA,0),"");
				_sideB=new Side().Adds("procedurelog","30","0","80",At(daysB,1),"");
			}
			Row(2,2);
			AssertSame();
			Row(2,3);
			Assert.AreEqual(1,Compare().Count,"another day");
			_sideA=new Side().Adds("procedurelog","31","0","80",At(0,-3600),"");
			_sideB=new Side().Adds("procedurelog","31","0","80",At(0,-3599),"");
			Assert.AreEqual(1,Compare().Count,"an hour ago, and nobody has seen the two together");
			_keyPairs.AddTime(At(0,-3600),At(0,-3599));
			AssertSame();
		}

		///<summary>A window saves the time as it shows it, and the minute turned between the two sides.</summary>
		[TestMethod]
		public void TheTimeOfTheWrite_WithoutItsSeconds_IsTheSame_IfBothAreSo() {
			void Row(string timeA,string timeB) {
				_sideA=new Side().Adds("procedurelog","30","0","80","2026-03-02 "+timeA,"");
				_sideB=new Side().Adds("procedurelog","30","0","80","2026-03-02 "+timeB,"");
			}
			Row("09:59:00","10:00:00");
			AssertSame();
			Row("09:59:00","10:00:01");
			Assert.AreEqual(1,Compare().Count,"one side keeps the seconds");
			Row("09:58:00","10:00:00");
			Assert.AreEqual(1,Compare().Count,"two minutes ago");
		}

		///<summary>The routed side wrote a row again when its save was sent again: what comes after compares it with its partner still.</summary>
		[TestMethod]
		public void ARowThatTheRoutedSideWroteAgain_KeepsItsPartner() {
			_sideA.Adds("procedurelog","30","0","80","2026-03-02 10:00:00","").Adds("procedurelog","31","0","90","2026-03-02 10:00:00","");
			_sideB.Adds("procedurelog","77","0","80","2026-03-02 10:00:00","").Adds("procedurelog","78","0","90","2026-03-02 10:00:00","");
			AssertSame();
			Side side=new Side().Had("procedurelog","77","0","80","2026-03-02 10:00:00","").Had("procedurelog","78","0","90","2026-03-02 10:00:00","").Had("procedurelog","5","0","60",null,"")
				.Deletes("procedurelog","77").Deletes("procedurelog","78").Deletes("procedurelog","5")
				.Adds("procedurelog","79","0","80","2026-03-02 10:00:09","").Adds("procedurelog","80","0","95","2026-03-02 10:00:09","").Adds("procedurelog","81","0","60",null,"");
			CollectionAssert.AreEqual(new[] { "procedurelog\t80" },Comparer.FollowWrittenAgain(side.ToResult(),MakeRules(),_keyPairs),"What came on top: at the change back it is no second difference.");
			Assert.AreEqual("79",_keyPairs.ToB("procedurelog","30"));
			Assert.AreEqual("78",_keyPairs.ToB("procedurelog","31"),"another fee: another row");
			Assert.AreEqual("81",_keyPairs.ToB("procedurelog","5"),"a row of the start");
		}

		#region A list deleted and written again
		private const string TIME_BEFORE="2026-03-01 09:00:00";

		private static Side WithFields() {
			return new Side().Had("claimformitem","1","7","LName","10",TIME_BEFORE).Had("claimformitem","2","7","FName","20",TIME_BEFORE).Had("claimformitem","3","7","FName","20",TIME_BEFORE);
		}

		///<summary>All three are deleted and written again as they were.</summary>
		private static Side WithFieldsWrittenAgain(string key1,string key2,string key3) {
			Side side=WithFields();
			new[] { "1","2","3" }.ToList().ForEach(x => side.Deletes("claimformitem",x));
			return side.Adds("claimformitem",key1,"7","LName","10",TIME_BEFORE).Adds("claimformitem",key2,"7","FName","20",TIME_BEFORE).Adds("claimformitem",key3,"7","FName","20",TIME_BEFORE);
		}

		[TestMethod]
		public void AListWrittenAgain_AsItWas_IsTheOneLeftAlone() {
			_sideA=WithFieldsWrittenAgain("11","12","13");
			_sideB=WithFields();
			AssertSame();
			Assert.AreEqual("3",_keyPairs.ToB("claimformitem","13"),"of two that say the same, each has its place");
			_sideA=WithFields();
			_sideB=WithFieldsWrittenAgain("21","22","23");
			AssertSame();
		}

		///<summary>The direct side writes the list again as it was, while the routed side changes a row of it in its place.</summary>
		[TestMethod]
		public void AListWrittenAgainByTheDirectSide_DoesNotHideAChangeOfTheRoutedOne() {
			foreach((string key,string keyNew) in new[] { ("1","11"),("2","12"),("3","13") }) {
				_sideA=WithFieldsWrittenAgain("11","12","13");
				_sideB=WithFields().Changes("claimformitem",key,"XPos","99");
				Difference difference=AssertOne(DifferenceKind.Value,"claimformitem","XPos");
				Assert.AreEqual(keyNew+" "+key,difference.KeyA+" "+difference.KeyB);
			}
			_sideB=WithFields().Changes("claimformitem","1","DateTStamp","2026-03-02 10:00:00");
			_sideA=WithFieldsWrittenAgain("11","12","13");
			AssertOne(DifferenceKind.Value,"claimformitem","DateTStamp");
		}

		[TestMethod]
		public void AListWrittenAgainByTheRoutedSide_DoesNotHideAChangeOfTheDirectOne() {
			_sideA=WithFields().Changes("claimformitem","1","XPos","99");
			_sideB=WithFieldsWrittenAgain("21","22","23");
			Difference difference=AssertOne(DifferenceKind.Value,"claimformitem","XPos");
			Assert.AreEqual("1 21",difference.KeyA+" "+difference.KeyB);
		}

		///<summary>A row that is another one when it is written again, and one that does not come again, are not passed over.</summary>
		[TestMethod]
		public void AListWrittenAgain_WithAChange_OrWithoutARow_IsFound() {
			_sideA=WithFieldsWrittenAgain("11","12","13").Changes("claimformitem","11","XPos","99");
			_sideB=WithFields();
			Assert.AreNotEqual(0,Compare().Count,"changed by the direct side");
			_sideA=WithFieldsWrittenAgain("11","12","13").Deletes("claimformitem","13");
			AssertOne(DifferenceKind.Deleted,"claimformitem","");
			_sideA=WithFieldsWrittenAgain("11","12","13");
			_sideB=WithFields().Deletes("claimformitem","2");
			Assert.AreNotEqual(0,Compare().Count,"deleted by the routed side");
		}

		///<summary>Which texts a window shows is not what an action saves. What an action does to the texts themselves is compared.</summary>
		[TestMethod]
		public void ATextShownForTheFirstTime_IsANote_AndNoDifference() {
			_sideA.Adds("language","1","FormDatabaseMaintenance","Done");
			Comparer comparer=new Comparer(MakeRules(),_keyPairs);
			Assert.AreEqual(0,comparer.Compare(_sideA.ToResult(),_sideB.ToResult()).Count);
			StringAssert.Contains(string.Join("\n",comparer.Notes),"language");
			Assert.IsFalse(_sideA.ToResult().HasChanged(),"nothing but a text");
			_sideA=new Side().Had("language","5","Form","Text").Deletes("language","5");
			_sideB=new Side().Had("language","5","Form","Text");
			AssertOne(DifferenceKind.Deleted,"language","");
			_sideA=new Side().Had("language","5","Form","Text").Changes("language","5","English","Another text");
			AssertOne(DifferenceKind.Value,"language","English");
		}
		#endregion A list deleted and written again

		#region New rows and their keys
		[TestMethod]
		public void NewRows_WithOtherKeys_AndWhatPointsToThem_AreTheSame() {
			_sideA.Had("patient","5","Example","Salem","0","0000-00-00 00:00:00","5").Adds("procedurelog","30","5","80",null,"").Adds("procnote","9","30","5","A note.");
			_sideB.Had("patient","5","Example","Salem","0","0000-00-00 00:00:00","5").Adds("procedurelog","77","5","80",null,"").Adds("procnote","4","77","5","A note.");
			AssertSame();
			Assert.AreEqual("77",_keyPairs.ToB("procedurelog","30"));
			Assert.AreEqual("4",_keyPairs.ToB("procnote","9"));
		}

		///<summary>Two procedures made in the other order: each note goes with its own.</summary>
		[TestMethod]
		public void KeysInAnotherOrder_AreNoDifference() {
			_sideA.Adds("procedurelog","30","5","80",null,"").Adds("procedurelog","31","5","95",null,"").Adds("procnote","1","30","5","First.").Adds("procnote","2","31","5","Second.");
			_sideB.Adds("procedurelog","30","5","95",null,"").Adds("procedurelog","31","5","80",null,"").Adds("procnote","1","30","5","Second.").Adds("procnote","2","31","5","First.");
			AssertSame();
		}

		[TestMethod]
		public void ANoteOnTheWrongProcedure_IsFound() {
			_sideA.Adds("procedurelog","30","5","80",null,"").Adds("procedurelog","31","5","95",null,"").Adds("procnote","1","31","5","A note.");
			_sideB.Adds("procedurelog","60","5","80",null,"").Adds("procedurelog","61","5","95",null,"").Adds("procnote","1","60","5","A note.");
			Difference difference=AssertOne(DifferenceKind.Value,"procnote","ProcNum");
			Assert.AreEqual("31 60",difference.ValueA+" "+difference.ValueB);
		}

		///<summary>The same number is not the same row when the two sides gave it to different rows.</summary>
		[TestMethod]
		public void TheSameNumberOfAnotherRow_IsFound() {
			_sideA.Adds("procedurelog","30","5","80",null,"").Adds("procedurelog","31","5","95",null,"").Adds("procnote","1","30","5","A note.");
			_sideB.Adds("procedurelog","31","5","80",null,"").Adds("procedurelog","30","5","95",null,"").Adds("procnote","1","30","5","A note.");
			AssertOne(DifferenceKind.Value,"procnote","ProcNum");
		}

		///<summary>The pairs of one action are known in the next: for changes, deletes, references and what is said.</summary>
		[TestMethod]
		public void Pairs_AreKept_FromOneActionToTheNext() {
			_sideA.Adds("procedurelog","30","5","80",null,"");
			_sideB.Adds("procedurelog","77","5","80",null,"");
			AssertSame();
			_sideA=new Side().Had("procedurelog","30","5","80",null,"").Changes("procedurelog","30","ProcFee","90").Adds("procnote","1","30","5","");
			_sideB=new Side().Had("procedurelog","77","5","80",null,"").Changes("procedurelog","77","ProcFee","90").Adds("procnote","1","77","5","");
			_sideA.Said.Add("New: {procedurelog:30}");
			_sideB.Said.Add("New: {procedurelog:77}");
			AssertSame();
			_sideA=new Side().Had("procedurelog","30","5","90",null,"").Deletes("procedurelog","30");
			_sideB=new Side().Had("procedurelog","77","5","90",null,"").Deletes("procedurelog","77");
			AssertSame();
		}

		///<summary>At the end everything is compared as new: a history row's appointment may be gone from both by then.</summary>
		[TestMethod]
		public void ARowThatPointsToOneDeletedOnBoth_IsKnownFromBefore() {
			KeyPairs keyPairsBefore=new KeyPairs();
			keyPairsBefore.Pair("procedurelog","30","77");
			_sideA.Adds("procnote","1","30","5","A note.");
			_sideB.Adds("procnote","1","78","5","A note.");
			Assert.AreEqual(1,new Comparer(MakeRules(),new KeyPairs(keyPairsBefore)).Compare(_sideA.ToResult(),_sideB.ToResult()).Count,"The partner of 30 is 77.");
			_sideB=new Side().Adds("procnote","1","77","5","A note.");
			List<Difference> listDifferences=new Comparer(MakeRules(),new KeyPairs(keyPairsBefore)).Compare(_sideA.ToResult(),_sideB.ToResult());
			Assert.AreEqual(0,listDifferences.Count,string.Join("\r\n",listDifferences));
		}

		///<summary>An allowed difference: each side made a row that the other one has not, and a row of both points to it. At the end the comparison broke off here.</summary>
		[TestMethod]
		public void ARowThatPointsToOneLeftAlone_IsComparedAtTheEnd() {
			KeyPairs keyPairsBefore=new KeyPairs();
			keyPairsBefore.AddUnpaired(true,"procedurelog","30");
			keyPairsBefore.AddUnpaired(false,"procedurelog","77");
			int Compare() => new Comparer(MakeRules(),new KeyPairs(keyPairsBefore)).Compare(_sideA.ToResult(),_sideB.ToResult()).Count;
			_sideA.Adds("procnote","1","30","5","A note.");
			_sideB.Adds("procnote","2","77","5","A note.");
			Assert.AreEqual(0,Compare(),"The difference of the two procedures was judged at their action.");
			_sideB=new Side().Adds("procnote","2","77","5","Another note.");
			Assert.AreEqual(1,Compare(),"The note is not judged yet.");
			_sideB=new Side().Adds("procnote","2","12","5","A note.");
			Assert.AreEqual(1,Compare(),"A procedure of the start.");
		}

		[TestMethod]
		public void APersonWhoIsTheirOwnGuarantor_AndARowKeyedByThePatient() {
			_sideA.Adds("patient","10","Example","","0",null,"10").Adds("patientnote","10","Asthma");
			_sideB.Adds("patient","20","Example","","0",null,"20").Adds("patientnote","20","Asthma");
			AssertSame();
			_sideA=new Side().Had("patientnote","10","Asthma").Changes("patientnote","10","Medical","None");
			_sideB=new Side().Had("patientnote","20","Asthma").Changes("patientnote","20","Medical","none");
			AssertOne(DifferenceKind.Value,"patientnote","Medical");
		}

		///<summary>It was called two rows, one of each side, as soon as more than half of its columns differed.</summary>
		[TestMethod]
		public void ANewRowKeyedByThePatient_IsTheSameRow_HoweverMuchItDiffers() {
			KeyPairs keyPairsBefore=new KeyPairs();
			keyPairsBefore.Pair("patient","10","20");
			_sideA.Adds("patientnote","10","Asthma");
			_sideB.Adds("patientnote","20","None");
			Difference difference=new Comparer(MakeRules(),new KeyPairs(keyPairsBefore)).Compare(_sideA.ToResult(),_sideB.ToResult()).Single();
			Assert.AreEqual(DifferenceKind.Value,difference.Kind);
			Assert.AreEqual("Medical",difference.Column);
			_sideB=new Side().Adds("patientnote","21","None");
			Assert.AreEqual(2,new Comparer(MakeRules(),new KeyPairs(keyPairsBefore)).Compare(_sideA.ToResult(),_sideB.ToResult()).Count,"The partner of 10 is 20.");
		}

		[TestMethod]
		public void AWrongValueOfANewRow_IsThatValue_NotTwoRows() {
			_sideA.Adds("procedurelog","30","5","80","2026-03-02 10:00:00","");
			_sideB.Adds("procedurelog","30","5","8","2026-03-02 10:00:00","");
			Difference difference=AssertOne(DifferenceKind.Value,"procedurelog","ProcFee");
			Assert.AreEqual("80 8",difference.ValueA+" "+difference.ValueB);
		}

		[TestMethod]
		public void ARowOnlyOneSideAdds_OrDeletes_IsFound() {
			_sideA.Had("procnote","1","3","5","Old.").Had("procnote","2","3","5","Older.").Deletes("procnote","1");
			_sideB.Had("procnote","1","3","5","Old.").Had("procnote","2","3","5","Older.").Adds("patient","9","Example","","0",null,"9");
			List<Difference> listDifferences=Compare();
			CollectionAssert.AreEqual(new[] { "Added patient direct []","Deleted procnote direct [ProcNum=3, PatNum=5, Note=Old.]" },
				listDifferences.Select(x => x.Kind+" "+x.Table+" direct ["+x.ValueA+"]").ToArray(),string.Join("\r\n",listDifferences));
			StringAssert.Contains(listDifferences[0].ValueB,"LName=Example");
		}

		///<summary>What points to a row the other side did not make is a difference of its own.</summary>
		[TestMethod]
		public void APointerToARowWithoutAPartner_IsFound() {
			_sideA.Had("procnote","1","3","5","").Adds("procedurelog","30","5","80",null,"").Changes("procnote","1","ProcNum","30");
			_sideB.Had("procnote","1","3","5","").Changes("procnote","1","ProcNum","30");
			CollectionAssert.AreEquivalent(new[] { "Added","Value" },Compare().Select(x => x.Kind.ToString()).ToArray());
		}
		#endregion New rows and their keys

		#region Rows that were there
		[TestMethod]
		public void OnlyWhatEitherSideChanged_IsCompared() {
			_sideA.Had("patient","5","Example","Salem","0",null,"5").Changes("patient","5","City","Springfield");
			_sideB.Had("patient","5","Example","Salem","0.5",null,"5").Changes("patient","5","City","Springfield");
			AssertSame();//the balance is an earlier difference, allowed then
		}

		[TestMethod]
		public void AFieldOnlyOneSideChanges_IsFound() {
			_sideA.Had("patient","5","Example","Salem","0",null,"5").Changes("patient","5","City","Springfield");
			_sideB.Had("patient","5","Example","Salem","0",null,"5").Changes("patient","5","City","Springfield").Changes("patient","5","LName","EXAMPLE");
			AssertOne(DifferenceKind.Value,"patient","LName");
		}

		[TestMethod]
		public void NullZeroDateAndEmptyText_AreThreeValues() {
			(string?,string?)[] arrayPairs=new (string?,string?)[] { (null,""),("0000-00-00 00:00:00",null),("0000-00-00 00:00:00","0001-01-01 00:00:00"),("a\r\nb","a\nb"),("a ","a") };
			foreach((string? valueA,string? valueB) in arrayPairs) {
				_sideA=new Side().Had("patient","5","Example","Salem","0",null,"5").Changes("patient","5","City",valueA);
				_sideB=new Side().Had("patient","5","Example","Salem","0",null,"5").Changes("patient","5","City",valueB);
				AssertOne(DifferenceKind.Value,"patient","City");
			}
		}

		[TestMethod]
		public void ARounding_IsADifference_AndNamedSo() {
			_sideA.Had("patient","5","Example","Salem","0",null,"5").Changes("patient","5","BalTotal","0.30000000000000004");
			_sideB.Had("patient","5","Example","Salem","0",null,"5").Changes("patient","5","BalTotal","0.3");
			Assert.AreEqual("(a rounding)",AssertOne(DifferenceKind.Value,"patient","BalTotal").Hint);
		}

		///<summary>One side changes a row the other has deleted.</summary>
		[TestMethod]
		public void DeletedOnOneSide_ChangedOnTheOther_IsFoundOnce() {
			_sideA.Had("patient","5","Example","Salem","0",null,"5").Deletes("patient","5");
			_sideB.Had("patient","5","Example","Salem","0",null,"5").Changes("patient","5","City","Springfield");
			AssertOne(DifferenceKind.Deleted,"patient","");
		}
		#endregion Rows that were there

		#region Times and random values
		[TestMethod]
		public void TheTimeOfTheWrite_MayDiffer_WithinTheAction() {
			Side MakeSide() {
				return new Side().Had("patient","5","Example","Salem","0","2026-01-01 08:00:00","5");
			}
			_sideA=MakeSide().Changes("patient","5","DateTStamp","2026-03-02 10:00:00");
			_sideB=MakeSide().Changes("patient","5","DateTStamp","2026-03-02 10:00:05.123");
			AssertSame();
			_sideB=MakeSide().Changes("patient","5","DateTStamp","2026-03-02 18:00:00");
			AssertOne(DifferenceKind.Value,"patient","DateTStamp");//another time zone
			_sideB=MakeSide();
			AssertOne(DifferenceKind.Value,"patient","DateTStamp");//only one side wrote the row
			_sideB=MakeSide().Changes("patient","5","DateTStamp",null);
			AssertOne(DifferenceKind.Value,"patient","DateTStamp");
		}

		///<summary>The row was made a moment before the action. The routed side forgets to stamp it again: its stamp is recent, and only that it did not change tells.</summary>
		[TestMethod]
		public void ATimeOnlyOneSideWrote_IsFound_HoweverRecentTheOtherIs() {
			Side MakeSide() {
				return new Side().Had("patient","5","Example","Salem","0","2026-03-02 09:59:58","5");
			}
			_sideA=MakeSide().Changes("patient","5","DateTStamp","2026-03-02 10:00:00").Changes("patient","5","City","Springfield");
			_sideB=MakeSide().Changes("patient","5","City","Springfield");
			AssertSame();//the gap without the rule: both look like the time of the write
			List<Difference> listDifferences=new Comparer(MakeRules(),_keyPairs).Compare(_sideA.ToResult(),_sideB.ToResult(),isActCompared:true);
			Assert.AreEqual(1,listDifferences.Count,string.Join("\r\n",listDifferences));
			Assert.AreEqual("DateTStamp "+Comparer.HINT_ONE_SIDE_WROTE,listDifferences[0].Column+" "+listDifferences[0].Hint);
			listDifferences=new Comparer(MakeRules(),_keyPairs).Compare(_sideB.ToResult(),_sideA.ToResult(),isActCompared:true);
			Assert.AreEqual(1,listDifferences.Count,"The other way round.");
			_sideB=MakeSide().Changes("patient","5","DateTStamp","2026-03-02 10:00:01").Changes("patient","5","City","Springfield");
			Assert.AreEqual(0,new Comparer(MakeRules(),_keyPairs).Compare(_sideA.ToResult(),_sideB.ToResult(),isActCompared:true).Count,"Both wrote it.");
		}

		[TestMethod]
		public void ATimeNobodyNamed_IsFound_WithTheHint() {
			_sideA.Had("patient","5","Example","Salem","0",null,"5").Changes("patient","5","City","2026-03-02 10:00:00");
			_sideB.Had("patient","5","Example","Salem","0",null,"5").Changes("patient","5","City","2026-03-02 10:00:01");
			StringAssert.Contains(AssertOne(DifferenceKind.Value,"patient","City").Hint,"miss a Time");
		}

		[TestMethod]
		public void RandomValues_AreSetOnBoth_AndTheSameWhereverTheyAreUsed() {
			_sideA.Adds("procedurelog","30","5","80",null,"aaa").Adds("procedurelog","31","5","90",null,"aaa");
			_sideB.Adds("procedurelog","30","5","80",null,"bbb").Adds("procedurelog","31","5","90",null,"bbb");
			AssertSame();
			_sideA=new Side().Adds("procedurelog","40","5","80",null,"ccc").Adds("procedurelog","41","5","90",null,"ccc");
			_sideB=new Side().Adds("procedurelog","40","5","80",null,"ddd").Adds("procedurelog","41","5","90",null,"eee");
			AssertOne(DifferenceKind.Value,"procedurelog","Token");
			_sideA=new Side().Adds("procedurelog","50","5","80",null,"fff").Adds("procedurelog","51","5","90",null,"ggg");
			_sideB=new Side().Adds("procedurelog","50","5","80",null,"hhh").Adds("procedurelog","51","5","90",null,"hhh");
			AssertOne(DifferenceKind.Value,"procedurelog","Token");//two values became one
			_sideA=new Side().Adds("procedurelog","60","5","80",null,"iii");
			_sideB=new Side().Adds("procedurelog","60","5","80",null,"");
			AssertOne(DifferenceKind.Value,"procedurelog","Token");
		}
		#endregion Times and random values

		///<summary>What stays of a row that was made and removed within the action names it by a key that each side gave: the same one wherever it is used. A key that only one
		///side has no row for is a difference.</summary>
		[TestMethod]
		public void AKeyOfARowMadeAndRemoved_IsEachSidesOwn_ButTheSameEverywhere() {
			_sideA.Adds("procnote","20","900","5","a").Adds("procnote","21","900","5","b");
			_sideB.Adds("procnote","20","700","5","a").Adds("procnote","21","700","5","b");
			AssertSame();
			_sideA=new Side().Adds("procnote","30","901","5","a").Adds("procnote","31","901","5","b");
			_sideB=new Side().Adds("procnote","30","701","5","a").Adds("procnote","31","702","5","b");
			AssertOne(DifferenceKind.Value,"procnote","ProcNum");
			_sideA=new Side().Adds("procnote","40","902","5","a");
			_sideB=new Side().Had("procedurelog","703","5","80",null,"aaa").Adds("procnote","40","703","5","a");
			_sideA.Had("procedurelog","703","5","80",null,"aaa");
			AssertOne(DifferenceKind.Value,"procnote","ProcNum");
			_sideA.Unchanged.Add("procedurelog");//the row that is there is found also where the table was not read again
			_sideB.Unchanged.Add("procedurelog");
			AssertOne(DifferenceKind.Value,"procnote","ProcNum");
			_sideA=new Side().Adds("procnote","50","903","5","a");
			_sideB=new Side().Adds("procnote","50","704","5","a");
			_sideA.Unchanged.Add("procedurelog");
			_sideB.Unchanged.Add("procedurelog");
			AssertSame();
		}

		///<summary>Only a key that some row's reference names as made and removed: any other two numbers of a text differ as before.</summary>
		[TestMethod]
		public void ATextThatNamesARowMadeAndRemoved_IsTheSame_WhenAReferenceNamesItToo() {
			_sideA.Adds("securitylog","20","5","Note of 900, fee 50","0","","0").Adds("securitylog","21","27","a","0","","900");
			_sideB.Adds("securitylog","20","5","Note of 700, fee 50","0","","0").Adds("securitylog","21","27","a","0","","700");
			AssertSame();
			_sideB=new Side().Adds("securitylog","20","5","Note of 700, fee 80","0","","0").Adds("securitylog","21","27","a","0","","700");
			AssertOne(DifferenceKind.Value,"securitylog","LogText");
			_sideB=new Side().Adds("securitylog","20","5","Note of 701, fee 50","0","","0").Adds("securitylog","21","27","a","0","","700");
			AssertOne(DifferenceKind.Value,"securitylog","LogText");
			_sideA=new Side().Adds("securitylog","20","5","Note of 900, fee 50","0","","0");
			_sideB=new Side().Adds("securitylog","20","5","Note of 700, fee 50","0","","0");
			AssertOne(DifferenceKind.Value,"securitylog","LogText");
		}

		///<summary>At the end of a run all rows are compared once more: the partner of a row that only one side deleted, and may, is nobody's partner then.</summary>
		[TestMethod]
		public void ARowThatOnlyOneSideDeleted_LeavesItsPartnerAlone() {
			KeyPairs keyPairsBefore=new KeyPairs();
			keyPairsBefore.Pair("claimformitem","10","20");
			KeyPairs keyPairs=new KeyPairs(keyPairsBefore);
			keyPairs.Pair("claimformitem","11","21");
			keyPairs.AddUnpaired(true,"claimformitem","12");
			keyPairs.AddUnpaired(false,"claimformitem","22");
			(bool,string)? Find(DifferenceKind kind,string keyA,string keyB) {
				return keyPairs.FindAlone(new Difference(kind,"claimformitem","",keyA,keyB,"",""));
			}
			Assert.AreEqual((false,"7102001"),Find(DifferenceKind.Deleted,"7102001",""),"A row of the start has one key on both sides.");
			Assert.AreEqual((true,"7102001"),Find(DifferenceKind.Deleted,"","7102001"));
			Assert.AreEqual((false,"21"),Find(DifferenceKind.Deleted,"11",""));
			Assert.AreEqual((true,"11"),Find(DifferenceKind.Deleted,"","21"));
			Assert.AreEqual((true,"10"),Find(DifferenceKind.Deleted,"","20"),"paired before the last reset");
			Assert.IsNull(Find(DifferenceKind.Deleted,"12",""),"It had no partner.");
			Assert.IsNull(Find(DifferenceKind.Deleted,"","22"));
			Assert.AreEqual((true,"12"),Find(DifferenceKind.Added,"12",""));
			Assert.AreEqual((false,"22"),Find(DifferenceKind.Added,"","22"));
			Assert.IsNull(Find(DifferenceKind.Value,"11","21"));
		}

		///<summary>A link that only the direct side kept, deleted by the clean-up before an action, was a difference of the action before it.</summary>
		[TestMethod]
		public void TheEndOfARowLeftAlone_IsNoDifference() {
			HashSet<string> hashSetAloneA=new HashSet<string> { "claimformitem\t11" };
			HashSet<string> hashSetAloneB=new HashSet<string> { "claimformitem\t21" };
			bool Is(DifferenceKind kind,string keyA,string keyB) {
				return KeyPairs.IsEndOfOneLeftAlone(new Difference(kind,"claimformitem","",keyA,keyB,"",""),hashSetAloneA,hashSetAloneB);
			}
			Assert.IsTrue(Is(DifferenceKind.Deleted,"11",""));
			Assert.IsTrue(Is(DifferenceKind.Deleted,"","21"));
			Assert.IsFalse(Is(DifferenceKind.Deleted,"21",""),"The other side's.");
			Assert.IsFalse(Is(DifferenceKind.Deleted,"","11"));
			Assert.IsFalse(Is(DifferenceKind.Value,"11","21"),"It is changed, not gone.");
		}

		///<summary>"Task #900 deleted" of a new task that was given up: the program writes no key beside it.</summary>
		[TestMethod]
		public void ATextAloneThatNamesARowMadeAndRemoved_IsTheSame_WhereColumnsTsvSaysSo() {
			ColumnRules columnRules=new ColumnRules();
			columnRules.Add("securitylog","LogText",new ColumnRule(ColumnKind.TextRemoved,new[] { "procedurelog" },"PermType","30"));
			columnRules.Add("securitylog","LogText",new ColumnRule(ColumnKind.Text));
			int CountDifferences(string permission,string textA,string textB) {
				_sideA=new Side().Had("procedurelog","100","5","80",null,"aaa").Adds("securitylog","20",permission,textA,"0","","0");
				_sideB=new Side().Had("procedurelog","100","5","80",null,"aaa").Adds("securitylog","20",permission,textB,"0","","0");
				return new Comparer(columnRules,_keyPairs).Compare(_sideA.ToResult(),_sideB.ToResult()).Count;
			}
			Assert.AreEqual(0,CountDifferences("30","#900 deleted","#700 deleted"));
			Assert.AreEqual(1,CountDifferences("30","#900 deleted","#701 deleted"),"900 is 700.");
			Assert.AreEqual(1,CountDifferences("30","#901 deleted","#0 deleted"),"No row has that number.");
			Assert.AreEqual(1,CountDifferences("30","#901 deleted","#100 deleted"),"That row is there.");
			Assert.AreEqual(1,CountDifferences("30","#901 deleted","#99 deleted"),"An old number, not a new row's.");
			Assert.AreEqual(1,CountDifferences("30","#901 deleted","#702 changed"),"Other words.");
			Assert.AreEqual(1,CountDifferences("5","#902 deleted","#703 deleted"),"Another permission.");
		}

		[TestMethod]
		public void AMinuteBeforeTheWrite_IsTheSameWhileOnBoth() {
			ColumnRules columnRules=MakeRules();
			columnRules.Add("patient","City",new ColumnRule(ColumnKind.TimeBefore));
			int CountDifferences(string timeA,string timeB) {
				_sideA=new Side().Had("patient","5","Example","","0",null,"5").Changes("patient","5","City",timeA);
				_sideB=new Side().Had("patient","5","Example","","0",null,"5").Changes("patient","5","City",timeB);
				return new Comparer(columnRules,_keyPairs).Compare(_sideA.ToResult(),_sideB.ToResult()).Count;
			}
			Assert.AreEqual(0,CountDifferences("2026-03-02 09:59:00","2026-03-02 09:59:02"));
			Assert.AreEqual(1,CountDifferences("2026-03-02 09:59:00","2026-03-02 09:58:00"),"Another while.");
			Assert.AreEqual(1,CountDifferences("2026-03-02 09:59:00","2026-03-02 10:00:00"),"Now is not a minute ago.");
			Assert.AreEqual(1,CountDifferences("2026-03-02 02:00:00","2026-03-02 02:00:01"),"More than an hour is no time of the write.");
		}

		[TestMethod]
		public void AKeyOfOneOfTwoTables_IsComparedWhereItIsNew() {
			ColumnRules columnRules=MakeRules();
			columnRules.Add("signalod","FKey",new ColumnRule(ColumnKind.Reference,new[] { "patient","procedurelog" },"FKeyType","Either"));
			_sideA.Adds("procedurelog","900","5","80",null,"").Adds("signalod","1","0",null,"Either","900");
			_sideB.Adds("procedurelog","700","5","80",null,"").Adds("signalod","1","0",null,"Either","700");
			Assert.AreEqual(0,new Comparer(columnRules,_keyPairs).Compare(_sideA.ToResult(),_sideB.ToResult()).Count);
			_sideA=new Side().Adds("signalod","2","0",null,"Either","900");
			_sideB=new Side().Adds("signalod","2","0",null,"Either","900");//the same number, and another row
			Assert.AreNotEqual(0,new Comparer(columnRules,_keyPairs).Compare(_sideA.ToResult(),_sideB.ToResult()).Count);
			_sideA=new Side().Adds("signalod","3","0",null,"Either","5");
			_sideB=new Side().Adds("signalod","3","0",null,"Either","5");
			Assert.AreEqual(0,new Comparer(columnRules,_keyPairs).Compare(_sideA.ToResult(),_sideB.ToResult()).Count);
		}

		///<summary>No pair knows its key: it is gone only when none of the rule's tables has it, on either side. A text that names the row is the same then, by whichever table.</summary>
		[TestMethod]
		public void AKeyOfOneOfTwoTables_MadeAndRemoved_IsInNeither() {
			ColumnRules columnRules=MakeRules();
			columnRules.Add("securitylog","FKey",new ColumnRule(ColumnKind.Reference,new[] { "patient","procedurelog" },"PermType","31"));
			int CountDifferences(string keyA,string keyB) {
				_sideA=new Side().Had("patient","900","Example","","0",null,"900").Had("procedurelog","800","900","80",null,"aaa")
					.Adds("securitylog","20","31","a","0","","0").Adds("securitylog","21","31","b","0","",keyA).Adds("securitylog","22","5","Taken out of "+keyA,"0","","0");
				_sideB=new Side().Had("patient","900","Example","","0",null,"900").Had("procedurelog","800","900","80",null,"aaa")
					.Adds("securitylog","20","31","a","0","","0").Adds("securitylog","21","31","b","0","",keyB).Adds("securitylog","22","5","Taken out of "+keyB,"0","","0");
				return new Comparer(columnRules,new KeyPairs()).Compare(_sideA.ToResult(),_sideB.ToResult()).Count;
			}
			Assert.AreEqual(0,CountDifferences("901","700"));
			Assert.AreEqual(0,CountDifferences("800","800"));
			Assert.AreNotEqual(0,CountDifferences("900","700"),"The direct side names the old patient.");
			Assert.AreNotEqual(0,CountDifferences("800","700"),"The direct side names the old procedure, in the second table.");
			Assert.AreNotEqual(0,CountDifferences("901","800"),"The routed side names the old procedure.");
		}

		#region The Audit Trail, signals, HL7, what is said
		[TestMethod]
		public void AuditTrail_WordsWithKeys_AndTheKeyByThePermission() {
			_sideA.Adds("procedurelog","30","5","80",null,"").Adds("securitylog","1","27","Procedure 30 added, fee 80.","5","2026-03-02 10:00:00","30");
			_sideB.Adds("procedurelog","77","5","80",null,"").Adds("securitylog","1","27","Procedure 77 added, fee 80.","5","2026-03-02 10:00:01","77");
			AssertSame();
			_sideA=new Side().Adds("securitylog","2","27","Procedure 30 added, fee 80.","5","2026-03-02 10:00:00","30");
			_sideB=new Side().Adds("securitylog","2","27","Procedure 77 added, fee 81.","5","2026-03-02 10:00:01","77");
			AssertOne(DifferenceKind.Value,"securitylog","LogText");
			_sideA=new Side().Adds("securitylog","3","8","A line.","5","2026-03-02 10:00:00","30");
			_sideB=new Side().Adds("securitylog","3","8","A line.","5","2026-03-02 10:00:00","77");
			AssertOne(DifferenceKind.Value,"securitylog","FKey");//of another permission the key is compared as it is
		}

		[TestMethod]
		public void AuditTrail_InAnotherOrder_OrWithAnotherLine_IsFound() {
			_sideA.Adds("securitylog","1","8","First.","5",null,"0").Adds("securitylog","2","9","Second.","5",null,"0");
			_sideB.Adds("securitylog","1","9","Second.","5",null,"0").Adds("securitylog","2","8","First.","5",null,"0");
			AssertOne(DifferenceKind.Order,"securitylog","");
			_sideA=new Side().Adds("securitylog","3","8","A line.","5",null,"0");
			_sideB=new Side().Adds("securitylog","3","9","A line.","5",null,"0");
			CollectionAssert.AreEqual(new[] { "Added","Added" },Compare().Select(x => x.Kind.ToString()).ToArray());
		}

		///<summary>A list saved by deleting its rows and writing them again leaves them as they were, with other numbers of their own.</summary>
		[TestMethod]
		public void RowsWrittenAgainAsTheyWere_AreNoDifference_UnlessAnotherRowCanHoldTheirKeys() {
			_sideA.Had("procnote","1","5","5","A note.").Deletes("procnote","1").Adds("procnote","9","5","5","A note.");
			_sideB.Had("procnote","1","5","5","A note.");
			AssertSame();
			Assert.AreEqual("1",_keyPairs.ToB("procnote","9"),"the next change of the note is compared with the row that stayed");
			(_sideA,_sideB)=(_sideB,_sideA);
			AssertSame();
			_sideA=new Side().Had("procnote","1","5","5","A note.").Deletes("procnote","1").Adds("procnote","10","5","5","Another note.");
			_sideB=new Side().Had("procnote","1","5","5","A note.");
			CollectionAssert.AreEqual(new[] { "Added","Deleted" },Compare().Select(x => x.Kind.ToString()).ToArray());
			_sideA=new Side().Had("procedurelog","1","5","100",null,"").Deletes("procedurelog","1").Adds("procedurelog","11","5","100",null,"");
			_sideB=new Side().Had("procedurelog","1","5","100",null,"");
			CollectionAssert.AreEqual(new[] { "Added","Deleted" },Compare().Select(x => x.Kind.ToString()).ToArray(),"a note names the procedure");
		}

		[TestMethod]
		public void Signals_AreASet() {
			_sideA.Adds("patient","10","Example","","0",null,"10").Adds("signalod","1","4","2026-03-02 10:00:00","PatNum","10").Adds("signalod","2","4","2026-03-02 10:00:00","PatNum","10")
				.Adds("signalod","3","7","2026-03-02 10:00:00","Undefined","0");
			_sideB.Adds("patient","20","Example","","0",null,"20").Adds("signalod","1","7","2026-03-02 10:00:00","Undefined","0").Adds("signalod","2","4","2026-03-02 10:00:00","PatNum","20");
			AssertSame();
			_sideA=new Side();
			_sideB=new Side().Adds("signalod","9","12","2026-03-02 10:00:00","Undefined","0");
			Assert.AreEqual("IType=12, FKeyType=Undefined",AssertOne(DifferenceKind.Signal,"signalod","").ValueB);
		}

		///<summary>One side may queue a patient twice, but not another patient, nor somebody whom the other side leaves out.</summary>
		[TestMethod]
		public void PatientsQueuedForTheExport_AreASet() {
			_sideA.Had("patient","10","Example","","0",null,"10").Had("patient","11","Sample","","0",null,"11").Adds("hiequeue","1","10").Adds("hiequeue","2","10").Adds("hiequeue","3","11");
			_sideB.Had("patient","10","Example","","0",null,"10").Had("patient","11","Sample","","0",null,"11").Adds("hiequeue","21","11").Adds("hiequeue","22","10");
			AssertSame();
			_sideA=new Side().Had("patient","10","Example","","0",null,"10").Had("hiequeue","1","10").Adds("hiequeue","4","10");
			_sideB=new Side().Had("patient","10","Example","","0",null,"10").Had("hiequeue","1","10");
			AssertOne(DifferenceKind.Added,"hiequeue","");
			_sideA=new Side().Had("patient","10","Example","","0",null,"10").Had("patient","11","Sample","","0",null,"11").Adds("hiequeue","5","10");
			_sideB=new Side().Had("patient","10","Example","","0",null,"10").Had("patient","11","Sample","","0",null,"11").Adds("hiequeue","25","10").Adds("hiequeue","26","11");
			AssertOne(DifferenceKind.Added,"hiequeue","");
		}

		///<summary>Whatever the time of the run, the export is half a day away.</summary>
		[TestMethod]
		public void TheExportOfSummaries_IsNeverDueInARun() {
			Assert.AreEqual(new TimeSpan(20,5,0),ExportSetting.GetTimeOfDay(new DateTime(2026,3,2,8,5,59)));
			Assert.AreEqual(new TimeSpan(1,30,0),ExportSetting.GetTimeOfDay(new DateTime(2026,3,2,13,30,0)));
		}

		[TestMethod]
		public void Hl7_WithoutTheMessagesOwnTimeAndNumber() {
			_sideA.Adds("patient","10","Example","","0",null,"10").Adds("hl7msg","1","MSH|^~\\&|A|B|C|D|20260302100000||ADT^A04|111|P|2.3\r\nPID|1|10||Example","3","10");
			_sideB.Adds("patient","20","Example","","0",null,"20").Adds("hl7msg","1","MSH|^~\\&|A|B|C|D|20260302100001||ADT^A04|222|P|2.3\r\nPID|1|20||Example","3","20");
			AssertSame();
			_sideA=new Side().Adds("hl7msg","2","MSH|^~\\&|A|B|C|D|20260302100000||ADT^A04|111|P|2.3","3","10");
			_sideB=new Side().Adds("hl7msg","2","MSH|^~\\&|A|B|C|D|20260302100000||ADT^A08|111|P|2.3","3","20");
			AssertOne(DifferenceKind.Value,"hl7msg","MsgText");
		}

		[TestMethod]
		public void X12_WithoutTheTimeItWasMade() {
			_sideA.Adds("patient","10","Example","","0",null,"10").Adds("etransmessagetext","1","ISA*00*          *00*          *ZZ*A              *ZZ*B              *260302*1000*^*00501*000000001*0*P*:~\r\nGS*HC*A*B*20260302*1000*1*X*005010X224A2~BHT*0019*00*1*20260302*1000*CH~CLM*10/7*100~");
			_sideB.Adds("patient","20","Example","","0",null,"20").Adds("etransmessagetext","1","ISA*00*          *00*          *ZZ*A              *ZZ*B              *260302*1001*^*00501*000000001*0*P*:~\r\nGS*HC*A*B*20260302*1001*1*X*005010X224A2~BHT*0019*00*1*20260302*1001*CH~CLM*20/7*100~");
			AssertSame();
			_sideA=new Side().Adds("etransmessagetext","2","ISA*00*          *00*          *ZZ*A              *ZZ*B              *260302*1000*^*00501*000000001*0*P*:~\r\nGS*HC*A*B*20260302*1000*1*X*005010X224A2~BHT*0019*00*1*20260302*1000*CH~CLM*11/7*100~");
			_sideB=new Side().Adds("etransmessagetext","2","ISA*00*          *00*          *ZZ*A              *ZZ*B              *260302*1000*^*00501*000000001*0*P*:~\r\nGS*HC*A*B*20260302*1000*1*X*005010X224A2~BHT*0019*00*1*20260302*1000*CH~CLM*11/8*100~");
			Assert.AreEqual(2,Compare().Count,"The text is all there is of the row: another one is another row.");
		}

		[TestMethod]
		public void WhatIsSaid_IsComparedLineByLine() {
			_sideA.Said.AddRange(new[] { "Saved: True","Not everything was saved." });
			_sideB.Said.Add("Saved: True");
			Difference difference=AssertOne(DifferenceKind.Said,"said","2");
			Assert.AreEqual("Not everything was saved.",difference.ValueA);
		}
		#endregion The Audit Trail, signals, HL7, what is said
	}
}
