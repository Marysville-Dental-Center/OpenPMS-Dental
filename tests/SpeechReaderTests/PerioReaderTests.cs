// The perio reader's grammar and state (SCRIBE-5; docs/port-notes/SCRIBE-5.md, "The grammar as built") on a model of a mouth: tables of what is said and what
// is then on the chart, and of what must not be read. Synthetic exams only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	[TestClass]
	public class PerioReaderTests {
		#region What is read
		///<summary>Phrases, with "|" between them, from tooth 3 facial, and the chart after them (Mouth.Describe).</summary>
		[TestMethod]
		//Readings
		[DataRow("three two three","3F 3-2-3")]
		[DataRow("Three, two, three.","3F 3-2-3")]
		[DataRow("323","3F 3-2-3")]
		[DataRow("3-2-3","3F 3-2-3")]
		[DataRow("3:23","3F 3-2-3")]
		[DataRow("32 3","3F 3-2-3")]
		[DataRow("445","3F 4-4-5")]
		[DataRow("3 to 3","3F 3-2-3")]
		[DataRow("for 3 for","3F 4-3-4")]
		[DataRow("102","3F 1-0-2")]
		[DataRow("ten two three","3F 10-2-3")]
		[DataRow("5 12 6","3F 5-12-6")]
		[DataRow("three two three four three four","3F 3-2-3; 4F 4-3-4")]
		[DataRow("323,434","3F 3-2-3; 4F 4-3-4")]
		[DataRow("323 434 545","3F 3-2-3; 4F 4-3-4; 5F 5-4-5")]
		[DataRow("323|434","3F 3-2-3; 4F 4-3-4")]
		//Fewer than three
		[DataRow("three","3F 3-x-x")]
		[DataRow("three two","3F 3-2-x")]
		[DataRow("43","3F 4-3-x")]
		[DataRow("3 2|3|434","3F 3-2-3; 4F 4-3-4")]
		[DataRow("3|2|3|434 545","3F 3-2-3; 4F 4-3-4; 5F 5-4-5")]
		[DataRow("ten two|fourteen","3F 10-2-14")]
		[DataRow("3 2|12","3F 3-2-12")]
		[DataRow("3 bleeding 2 3 bleeding","3F 3b-2-3b")]
		[DataRow("3 2|bleeding|4","3F 3-2b-4")]
		[DataRow("tooth 14 facial 3 2|4","14F 3-2-4")]
		[DataRow("lingual 3|2 3","3L 3-2-3")]
		[DataRow("3 2|back|434","3F 4-3-4")]
		[DataRow("3 2|undo|434","3F 4-3-4")]
		//Teeth and sides
		[DataRow("tooth fourteen three two three","14F 3-2-3")]
		[DataRow("Tooth 14, 3 2 3.","14F 3-2-3")]
		[DataRow("tooth number 14|323","14F 3-2-3")]
		[DataRow("#14 323","14F 3-2-3")]
		[DataRow("fourteen facial 323","14F 3-2-3")]
		[DataRow("14 buckle 323","14F 3-2-3")]
		[DataRow("fourteen lingual|323","14L 3-2-3")]
		[DataRow("two fourteen facial 323","14F 3-2-3")]
		[DataRow("to 14 palatal 323","14L 3-2-3")]
		[DataRow("go to 5 323","5F 3-2-3")]
		[DataRow("go to tooth five lingual 323","5L 3-2-3")]
		[DataRow("select five|323","5F 3-2-3")]
		[DataRow("tooth 2 323","2F 3-2-3")]
		[DataRow("tooth 20 3 2 3","20F 3-2-3")]
		[DataRow("tooth twenty-three two three four","23F 2-3-4")]
		[DataRow("lingual|323","3L 3-2-3")]
		[DataRow("lingual 323","3L 3-2-3")]
		[DataRow("323 lingual 434","3F 3-2-3; 3L 4-3-4")]
		[DataRow("tooth 14 facial 323 lingual 434 tooth 15 facial 222","14F 3-2-3; 15F 2-2-2; 14L 4-3-4")]
		[DataRow("323 to fourteen facial 434","3F 3-2-3; 14F 4-3-4")]
		[DataRow("tooth 14 facial distal 4","14F x-x-4")]
		[DataRow("go to tooth 3 mesial 4","3F x-x-4")]
		//Flags: without a place, the last reading
		[DataRow("323 bleeding","3F 3-2-3b")]
		[DataRow("323|bleeding|434","3F 3-2-3b; 4F 4-3-4")]
		[DataRow("323|bleeding mesial","3F 3-2-3b")]
		[DataRow("323|bleeding distal|suppuration distal","3F 3bs-2-3")]
		[DataRow("323|mark plaque facial","3F 3-2p-3")]
		[DataRow("323|calculus lingual","3F 3-2-3; 3L x-xc-x")]
		[DataRow("546, bleeding and suppuration.","3F 5-4-6bs")]
		[DataRow("323|bleeding|bleeding","3F 3-2-3")]
		[DataRow("tooth 14 lingual plaque mesial","14L x-x-xp")]
		[DataRow("323 bleeding mesial 434","3F 3-2-3b; 4F 4-3-4")]
		//Rows with their numbers: that row, then back to probing
		[DataRow("323|recession two two one|434","3F 3-2-3; 4F 4-3-4; GingMargin 3F 2-2-1")]
		[DataRow("323 recession 221","3F 3-2-3; GingMargin 3F 2-2-1")]
		[DataRow("323|gingival margin plus two plus two plus one","3F 3-2-3; GingMargin 3F 102-102-101")]
		[DataRow("323|recession lingual 221|434","3F 3-2-3; 4F 4-3-4; GingMargin 3L 2-2-1")]
		[DataRow("323|recession 3 facial","3F 3-2-3; GingMargin 3F x-3-x")]
		[DataRow("323|mobility one|434","3F 3-2-3; 4F 4-3-4; Mobility 3F 1")]
		[DataRow("323|furcation two buccal|434","3F 3-2-3; 4F 4-3-4; Furcation 3F x-2-x")]
		[DataRow("323|furcation 1 mesial|furcation 2 distal","3F 3-2-3; Furcation 3F 2-x-1")]
		[DataRow("323|furcation two mesial lingual","3F 3-2-3; Furcation 3L 2-x-x")]
		[DataRow("323|furcation buckle two","3F 3-2-3; Furcation 3F x-2-x")]
		[DataRow("323|furcation 1 2 1","3F 3-2-3; Furcation 3F 1-2-1")]
		[DataRow("323|MGJ 767","3F 3-2-3; MGJ 3F 7-6-7")]
		[DataRow("tooth 14 facial recession 221|323","14F 3-2-3; GingMargin 14F 2-2-1")]
		//Rows alone: there until probing is said
		[DataRow("323|gingival margin|221|222|probing","3F 3-2-3; GingMargin 3F 2-2-1; GingMargin 4F 2-2-2")]
		[DataRow("323|gingival margin|221|probing|434","3F 3-2-3; 4F 4-3-4; GingMargin 3F 2-2-1")]
		[DataRow("323|gingival margin|221|plus two plus one plus one","3F 3-2-3; GingMargin 3F 2-2-1; GingMargin 4F 102-101-101")]
		[DataRow("mobility|one|two","Mobility 3F 1; Mobility 4F 2")]
		[DataRow("recession|221|tooth 14 facial probing 323","14F 3-2-3; GingMargin 3F 2-2-1")]
		//Skipping
		[DataRow("skip|323","4F 3-2-3")]
		[DataRow("skip 323","4F 3-2-3")]
		[DataRow("missing|missing|323","5F 3-2-3")]
		[DataRow("tooth 14 missing|323","15F 3-2-3")]
		[DataRow("skip tooth five|323|434|545","3F 3-2-3; 4F 4-3-4; 6F 5-4-5")]
		[DataRow("skip this tooth|323","4F 3-2-3")]
		//Commands
		[DataRow("next tooth|323","4F 3-2-3")]
		[DataRow("next tooth 323","4F 3-2-3")]
		[DataRow("323|back|434","3F 4-3-4")]
		[DataRow("323|backspace|5","3F 3-2-5")]
		[DataRow("323|undo|434","3F 4-3-4")]
		[DataRow("323|434|undo|undo|545","3F 5-4-5")]
		[DataRow("323|tooth 14 lingual 545|undo|434","3F 3-2-3; 4F 4-3-4")]
		[DataRow("323|repeat|434","3F 3-2-3; 4F 4-3-4")]
		[DataRow("323 stop","3F 3-2-3")]
		[DataRow("triplets|4|5","3F 4-4-4; 4F 5-5-5")]
		[DataRow("triplets|4|bleeding","3F 4b-4b-4b")]
		[DataRow("triplets|4|backspace|3","3F 3-3-3")]
		[DataRow("left|right|323","3F 3-2-3")]
		[DataRow("right|two three","3F x-2-3")]
		[DataRow("323|left|delete","3F 3-2-x")]
		[DataRow("go to tooth 9 facial 323|resume path|434","1F 4-3-4; 9F 3-2-3")]
		public void Read(string phrases,string expected) {
			Exam exam=new Exam();
			exam.Do("tooth 3 facial");
			exam.Do(phrases.Split('|'));
			Assert.AreEqual(expected,exam.Mouth.Describe());
		}

		///<summary>The same things in each numbering: the tooth named as the practice numbers it.</summary>
		[TestMethod]
		[DataRow(ToothNumberingNomenclature.Universal,"tooth fourteen {0} 323;fourteen {0} 323;14 {0}, 3 2 3;go to 14 {0} 323;two fourteen {0} 323;to 14 {0} 323")]
		[DataRow(ToothNumberingNomenclature.FDI,"tooth two six {0} 323;tooth twenty-six {0} 323;26 {0}, 3 2 3;go to 26 {0} 323;two twenty six {0} 323;tooth 2 6 {0} 323")]
		[DataRow(ToothNumberingNomenclature.Haderup,"tooth plus six {0} 323;tooth +6 {0} 323;go to plus six {0} 323;number plus 6 {0} 3 2 3")]
		[DataRow(ToothNumberingNomenclature.Palmer,"tooth upper left six {0} 323;upper left six {0} 323;UL6 {0} 3 2 3;go to left upper 6 {0} 323;to upper left six {0} 323")]
		public void EveryNumbering(ToothNumberingNomenclature numbering,string phrases) {
			foreach(string phrase in phrases.Split(';')) {
				foreach(string side in new[] { "facial","buccal","buckle","labial","lingual","palatal" }) {
					Exam exam=new Exam(numbering:numbering);
					exam.Do(string.Format(CultureInfo.InvariantCulture,phrase,side));
					Assert.AreEqual(side=="lingual" || side=="palatal" ? "14L 3-2-3" : "14F 3-2-3",exam.Mouth.Describe(),phrase);
				}
			}
		}

		///<summary>Without a side the readings follow at once, so the tooth's number must end where it does.</summary>
		[TestMethod]
		[DataRow(ToothNumberingNomenclature.FDI,"tooth two six three two three")]
		[DataRow(ToothNumberingNomenclature.FDI,"Tooth 26, 323")]
		[DataRow(ToothNumberingNomenclature.Haderup,"tooth plus six three two three")]
		[DataRow(ToothNumberingNomenclature.Palmer,"upper left six three two three")]
		[DataRow(ToothNumberingNomenclature.Palmer,"UL6 323")]
		public void AToothAndItsReadings(ToothNumberingNomenclature numbering,string phrase) {
			Exam exam=new Exam(numbering:numbering);
			exam.Do(phrase);
			Assert.AreEqual("14F 3-2-3",exam.Mouth.Describe());
		}

		///<summary>The two digits of an FDI tooth after "to": "to 2 3" is "tooth 23" or the readings 2 2 3.</summary>
		[TestMethod]
		public void AnFdiToothOrReadings() {
			Exam exam=new Exam(numbering:ToothNumberingNomenclature.FDI);
			Assert.AreEqual(PerioNotReadReason.Ambiguous,exam.Say("to 2 3").Reason);
			exam.Do("tooth 1 7 facial","2 2 3");
			Assert.AreEqual("2F 2-2-3",exam.Mouth.Describe());
			exam.Do("go to 2 3 facial 323");
			Assert.AreEqual("2F 2-2-3; 11F 3-2-3",exam.Mouth.Describe());
		}
		#endregion What is read

		#region What is not read
		///<summary>After teeth 1 and 2 facial, with 5 missing: nothing may be entered, the position is not trusted after it, and the reason is this. The phrases
		///before the last are read.</summary>
		[TestMethod]
		//Not three
		[DataRow("3 2 3 4 3",PerioNotReadReason.CountOfReadings)]
		[DataRow("3 2 3 4",PerioNotReadReason.CountOfReadings)]
		[DataRow("32345",PerioNotReadReason.CountOfReadings)]
		[DataRow("1023",PerioNotReadReason.CountOfReadings)]
		[DataRow("fourteen three two three",PerioNotReadReason.CountOfReadings)]
		[DataRow("14 323",PerioNotReadReason.CountOfReadings)]
		[DataRow("323 323 323 323 323 323",PerioNotReadReason.CountOfReadings)]
		//A side begun with fewer than three
		[DataRow("3 2|4 3 4",PerioNotReadReason.PastEndOfSide)]
		[DataRow("3 2|3 4",PerioNotReadReason.PastEndOfSide)]
		[DataRow("3|323",PerioNotReadReason.PastEndOfSide)]
		[DataRow("3 2|3 4 3 4",PerioNotReadReason.PastEndOfSide)]
		[DataRow("gingival margin|2|221",PerioNotReadReason.PastEndOfSide)]
		//Fewer than three that may be something else
		[DataRow("12 3",PerioNotReadReason.Ambiguous)]
		[DataRow("11",PerioNotReadReason.Ambiguous)]
		[DataRow("fourteen",PerioNotReadReason.Ambiguous)]
		[DataRow("32",PerioNotReadReason.Ambiguous)]
		[DataRow("tooth 4 3 2",PerioNotReadReason.Ambiguous)]
		[DataRow("tooth 14 3",PerioNotReadReason.Ambiguous)]
		[DataRow("skip 3",PerioNotReadReason.Ambiguous)]
		[DataRow("skip 4 3",PerioNotReadReason.Ambiguous)]
		[DataRow("3 2 lingual",PerioNotReadReason.CountOfReadings)]
		//The two ways "twenty one two three" sounds
		[DataRow("tooth twenty one two three",PerioNotReadReason.Ambiguous)]
		[DataRow("tooth twenty three two three four three four",PerioNotReadReason.CountOfReadings)]
		//Values
		[DataRow("three twenty three",PerioNotReadReason.ValueOutOfRange)]
		[DataRow("mobility four",PerioNotReadReason.ValueOutOfRange)]
		[DataRow("furcation 5 buccal",PerioNotReadReason.ValueOutOfRange)]
		//More than one way
		[DataRow("101112",PerioNotReadReason.Ambiguous)]
		[DataRow("tooth 14 facial 323 bleeding lingual 434",PerioNotReadReason.Ambiguous)]
		[DataRow("skip tooth 14 323",PerioNotReadReason.Ambiguous)]
		[DataRow("tooth 14 facial recession 221 lingual",PerioNotReadReason.Ambiguous)]
		//"Tooth" miswritten, or readings
		[DataRow("to 23",PerioNotReadReason.Ambiguous)]
		[DataRow("two 23",PerioNotReadReason.Ambiguous)]
		[DataRow("2 23",PerioNotReadReason.Ambiguous)]
		[DataRow("to 23 facial",PerioNotReadReason.Ambiguous)]
		[DataRow("323 to 23 434",PerioNotReadReason.Ambiguous)]
		[DataRow("gingival margin plus two two one",PerioNotReadReason.Ambiguous)]
		//Which tooth
		[DataRow("lingual",PerioNotReadReason.WhichTooth)]
		[DataRow("next tooth",PerioNotReadReason.WhichTooth)]
		[DataRow("recession 221|recession 222",PerioNotReadReason.WhichTooth)]
		[DataRow("skip|recession 221",PerioNotReadReason.WhichTooth)]
		[DataRow("gingival margin|221|gingival margin 222",PerioNotReadReason.WhichTooth)]
		//Where
		[DataRow("furcation two",PerioNotReadReason.WhichSite)]
		[DataRow("tooth 14 facial bleeding",PerioNotReadReason.WhichSite)]
		[DataRow("attached gingiva 333",PerioNotReadReason.NoSuchRow)]
		[DataRow("attached gingiva",PerioNotReadReason.NoSuchRow)]
		[DataRow("MGJ lingual 767",PerioNotReadReason.NoSuchRow)]
		[DataRow("gingival margin|221|tooth 14 facial 222",PerioNotReadReason.WhichRow)]
		[DataRow("tooth 5",PerioNotReadReason.ToothSkipped)]
		[DataRow("tooth 5 facial 323",PerioNotReadReason.ToothSkipped)]
		[DataRow("skip tooth 1",PerioNotReadReason.ToothHasReadings)]
		[DataRow("tooth 14 facial 323 facial 434",PerioNotReadReason.SaidTwice)]
		[DataRow("bleeding mesial bleeding mesial",PerioNotReadReason.SaidTwice)]
		[DataRow("tooth 32 lingual|323 434 545 323 434",PerioNotReadReason.EndOfPath)]
		//Words that are not the grammar's
		[DataRow("thank you",PerioNotReadReason.NotUnderstood)]
		[DataRow("open a little wider please",PerioNotReadReason.NotUnderstood)]
		[DataRow("3 2 3 millimeters",PerioNotReadReason.NotUnderstood)]
		[DataRow("um three two three",PerioNotReadReason.NotUnderstood)]
		[DataRow("oh three two",PerioNotReadReason.NotUnderstood)]
		[DataRow("3 2 and 3",PerioNotReadReason.NotUnderstood)]
		[DataRow("plus one",PerioNotReadReason.NotUnderstood)]
		[DataRow("tooth 14323",PerioNotReadReason.NotUnderstood)]
		[DataRow("tooth 1323",PerioNotReadReason.NotUnderstood)]
		[DataRow("tooth 33 323",PerioNotReadReason.NotUnderstood)]
		[DataRow("tooth 5 through 8, 3 2 3 each",PerioNotReadReason.NotUnderstood)]
		[DataRow("tooth 20 and 21, 3 2 3",PerioNotReadReason.NotUnderstood)]
		[DataRow("upper right six 323",PerioNotReadReason.NotUnderstood)]
		[DataRow("323 undo",PerioNotReadReason.NotUnderstood)]
		[DataRow("undo 323",PerioNotReadReason.NotUnderstood)]
		[DataRow("back 323",PerioNotReadReason.NotUnderstood)]
		[DataRow("323%",PerioNotReadReason.NotUnderstood)]
		[DataRow("mesial",PerioNotReadReason.NotUnderstood)]
		//"2 14" may be 2, 1 and 4; "7 facial" a reading and a side
		[DataRow("2 14",PerioNotReadReason.Ambiguous)]
		[DataRow("2 14 facial",PerioNotReadReason.Ambiguous)]
		[DataRow("to 14",PerioNotReadReason.Ambiguous)]
		[DataRow("to 3",PerioNotReadReason.Ambiguous)]
		[DataRow("to 3 3",PerioNotReadReason.Ambiguous)]
		[DataRow("two twelve",PerioNotReadReason.Ambiguous)]
		[DataRow("two twelve three",PerioNotReadReason.Ambiguous)]
		[DataRow("two twelve three two three",PerioNotReadReason.Ambiguous)]
		[DataRow("7 facial",PerioNotReadReason.CountOfReadings)]
		[DataRow("bleeding 3 facial",PerioNotReadReason.Ambiguous)]
		[DataRow("3 2 3 14 facial",PerioNotReadReason.CountOfReadings)]
		//Numbers after a row's own
		[DataRow("recession 221 323",PerioNotReadReason.CountOfReadings)]
		[DataRow("mobility 1 3 2 3",PerioNotReadReason.CountOfReadings)]
		public void NotRead(string phrases,PerioNotReadReason reason) {
			Exam exam=new Exam(new Mouth(missing:new[] { 5 }));
			exam.Do("tooth 1 facial 222 333");
			string[] arrayPhrases=phrases.Split('|');
			exam.Do(arrayPhrases.Take(arrayPhrases.Length-1).ToArray());
			string before=exam.Mouth.Describe();
			PerioSite? siteBefore=exam.Mouth.Current;
			PerioReading perioReading=exam.Say(arrayPhrases[arrayPhrases.Length-1]);
			Assert.AreEqual(reason,perioReading.Reason);
			Assert.IsFalse(perioReading.IsRead);
			Assert.AreEqual(before,exam.Mouth.Describe());
			Assert.AreEqual(siteBefore,exam.Mouth.Current);
			Assert.AreEqual(1,perioReading.Actions.Count);
			Assert.AreEqual(PerioActionKind.NotRead,perioReading.Actions[0].Kind);
			Assert.AreEqual(arrayPhrases[arrayPhrases.Length-1],perioReading.Actions[0].Words);
			Assert.AreEqual(PerioTrust.None,exam.Reader.Trust);
			Assert.AreEqual(PerioNotReadReason.ToothNotKnown,exam.Say("323").Reason,"Nothing more until a tooth is named");
			Assert.AreEqual(before,exam.Mouth.Describe());
		}

		[TestMethod]
		public void WhatWasHeardIsSaid() {
			Exam exam=new Exam();
			CollectionAssert.AreEqual(new[] { 3,2,3,4 },exam.Say("3 2 3 4").NumbersHeard.ToArray());
			exam.Click(3,PerioSurf.DB);
			CollectionAssert.AreEqual(new[] { 3,23 },exam.Say("three twenty three").NumbersHeard.ToArray());
		}

		[TestMethod]
		[Timeout(60000)]
		public void WordsWithoutEndAreRefused() {
			foreach(string text in new[] { string.Concat(Enumerable.Repeat("bleeding facial ",60))+"x",string.Concat(Enumerable.Repeat("bleeding facial ",60)),
				string.Concat(Enumerable.Repeat("3 to ",190)),new string('3',900),new string('a',5000),string.Concat(Enumerable.Repeat("tooth 14 facial ",60))+"x" })
			{
				Exam exam=new Exam();
				Assert.IsFalse(exam.Say(text).IsRead);
				Assert.AreEqual("",exam.Mouth.Describe());
			}
		}
		#endregion What is not read

		#region State
		[TestMethod]
		public void AReaderStartsNotKnowingThePosition() {
			Mouth mouth=new Mouth();
			PerioReader perioReader=new PerioReader(ToothNumberingNomenclature.Universal);
			Assert.AreEqual(PerioNotReadReason.ToothNotKnown,perioReader.Read("323",mouth).Reason);
			perioReader.PositionSet(0);
			Assert.IsTrue(perioReader.Read("323",mouth).IsRead);
		}

		[TestMethod]
		[DataRow(null,PerioNotReadReason.Lost)]
		[DataRow("",PerioNotReadReason.Lost)]
		[DataRow("[BLANK_AUDIO]",PerioNotReadReason.Lost)]
		[DataRow("something else",PerioNotReadReason.NotUnderstood)]
		[DataRow("3 2 3 4",PerioNotReadReason.CountOfReadings)]
		public void AfterALossOnlyANamedToothAndItsSide(string? lost,PerioNotReadReason reason) {
			foreach(string phrase in new[] { "323","lingual","lingual 323","next tooth","back","left","backspace","delete","resume path","skip","bleeding","bleeding mesial",
				"recession 221","mobility one","gingival margin","probing","probing 323","323 434" })
			{
				Exam exam=new Exam();
				exam.Do("tooth 3 facial 323");
				string before=exam.Mouth.Describe();
				Assert.AreEqual(reason,exam.Say(lost).Reason);
				Assert.IsFalse(exam.Say(phrase).IsRead,phrase);
				Assert.AreEqual(before,exam.Mouth.Describe(),phrase);
				Assert.AreEqual(PerioTrust.None,exam.Reader.Trust);
			}
			//Nor what may be readings
			Exam examUnclear=new Exam();
			examUnclear.Do("tooth 3 facial 323");
			examUnclear.Say(lost);
			Assert.AreEqual(PerioNotReadReason.Ambiguous,examUnclear.Say("to 23 facial 323").Reason);
			//The tooth, then its side: the lost phrase may have been "lingual"
			Exam examNamed=new Exam();
			examNamed.Do("tooth 3 facial 323");
			examNamed.Say(lost);
			Assert.AreEqual(PerioNotReadReason.SideNotKnown,examNamed.Say("tooth 14 434").Reason);
			examNamed.Do("tooth 14");
			Assert.AreEqual(PerioTrust.SideUnknown,examNamed.Reader.Trust);
			examNamed.Do("lingual","434");
			Assert.AreEqual("3F 3-2-3; 14L 4-3-4",examNamed.Mouth.Describe());
			examNamed.Say(lost);
			examNamed.Do("tooth 15 facial 545","tooth 16 323");
			Assert.AreEqual("3F 3-2-3; 15F 5-4-5; 16F 3-2-3; 14L 4-3-4",examNamed.Mouth.Describe());
			//Or the operator's click
			examNamed.Say(lost);
			examNamed.Click(20,PerioSurf.MB);
			examNamed.Do("222");
			StringAssert.Contains(examNamed.Mouth.Describe(),"20F 2-2-2");
		}

		[TestMethod]
		public void AToothNamedRightAfterATurnOfThePathNeedsItsSide() {
			Exam exam=new Exam();
			exam.Do("tooth 16 facial 323");
			Assert.IsFalse(exam.Mouth.Current!.Value.IsFacial,"Maxillary first turns to the lingual at 16.");
			exam.Do("tooth 16");
			Assert.AreEqual(PerioTrust.SideUnknown,exam.Reader.Trust,"The side just read, or the one the chart is on?");
			Assert.AreEqual(PerioNotReadReason.SideNotKnown,exam.Say("434").Reason);
		}

		///<summary>A lost phrase may have been "skip tooth five", or the "undo" of a skip: the chart does not go on by itself to where the operator may not believe
		///it does.</summary>
		[TestMethod]
		public void AfterALossAToothNotReadIsNamed() {
			Exam exam=new Exam();
			exam.Do("tooth 6 facial 323","tooth 14 facial","skip");
			exam.Say(null);
			exam.Do("tooth 4 facial 323");
			Assert.AreEqual(PerioTrust.ToothDoubted,exam.Reader.Trust);
			exam.Do("bleeding","recession 221");//of the tooth just read
			Assert.AreEqual(PerioTrust.ToothDoubted,exam.Reader.Trust);
			Assert.AreEqual(5,exam.Mouth.Current!.Value.Tooth);
			Assert.AreEqual(PerioNotReadReason.ToothNotKnown,exam.Say("434").Reason);
			exam.Do("tooth 5 facial 434");
			Assert.AreEqual(PerioTrust.Known,exam.Reader.Trust,"6 was read, so it is not believed skipped.");
			exam.Do("545");
			Assert.AreEqual("4F 3-2-3b; 5F 4-3-4; 6F 5-4-5; GingMargin 4F 2-2-1",exam.Mouth.Describe());
			Assert.IsFalse(exam.Say("tooth 8 facial 323 434").IsRead,"Nor within a phrase");
			exam.Do("tooth 6 lingual","next tooth","next tooth");
			Assert.AreEqual(4,exam.Mouth.Current!.Value.Tooth);
			Assert.AreEqual(PerioTrust.Known,exam.Reader.Trust,"5 and 4 were read.");
			exam.Do("tooth 11 facial","next tooth");
			foreach(string phrase in new[] { "bleeding mesial","recession 221","mobility 1","lingual","skip","323" }) {
				Assert.AreEqual(PerioNotReadReason.ToothNotKnown,exam.Say(phrase).Reason,phrase);
				exam.Do("tooth 11 facial","next tooth");
			}
			exam.Do("tooth 13 facial","tooth 15 facial","tooth 13 facial 222");
			Assert.AreEqual(PerioTrust.ToothDoubted,exam.Reader.Trust,"Past 14, whose skipping may have been undone");
			exam.Reader.SkippedTeethConfirmed();
			exam.Do("333","444");
			StringAssert.Contains(exam.Mouth.Describe(),"13F 2-2-2; 15F 3-3-3; 16F 4-4-4");
		}

		///<summary>What was heard and is only numbers was no "skip".</summary>
		[TestMethod]
		public void AfterAWrongCountTheChartGoesOn() {
			Exam exam=new Exam();
			exam.Say("3 2 3 4");
			exam.Do("tooth 4 facial 323","434");
			Assert.AreEqual("4F 3-2-3; 5F 4-3-4",exam.Mouth.Describe());
		}

		[TestMethod]
		public void NamingAToothIsEnoughWhenThePracticeWantsIt() {
			Exam exam=new Exam(options:new PerioReaderOptions { IsSkipDoubtedAfterLoss=false });
			exam.Say(null);
			exam.Do("tooth 4 facial 323","434");
			Assert.AreEqual("4F 3-2-3; 5F 4-3-4",exam.Mouth.Describe());
			//What it costs: the operator said "skip tooth five", which was lost, and the 434 was for tooth 6.
		}

		[TestMethod]
		public void AMoveThatWasNotAnnouncedIsNotTrusted() {
			Exam exam=new Exam();
			exam.Do("tooth 3 facial 323");
			exam.Mouth.Current=new PerioSite(20,PerioSurf.MB);
			Assert.AreEqual(PerioNotReadReason.PositionChanged,exam.Say("434").Reason);
			exam.Do("tooth 20 facial 434");
		}

		[TestMethod]
		public void WhatWasSpokenBeforeAClickIsNotEnteredAfterIt() {
			Exam exam=new Exam();
			exam.Do("tooth 3 facial");
			exam.Mouth.Current=new PerioSite(20,PerioSurf.MB);
			exam.Reader.PositionSet(atSample:16000);
			SpokenPhrase spokenPhraseBefore=new SpokenPhrase(9000,12000,new short[8000]);
			SpokenPhrase spokenPhraseAfter=new SpokenPhrase(17000,18000,new short[8000]);
			foreach(PhraseHeard phraseHeard in new[] { new PhraseHeard(spokenPhraseBefore,"323",false),new PhraseHeard(spokenPhraseBefore,null,false),
				new PhraseHeard(spokenPhraseBefore,"tooth 14 facial 323",false),new PhraseHeard(spokenPhraseBefore,"undo",false) })
			{
				PerioReading perioReading=exam.Reader.Read(phraseHeard,exam.Mouth);
				Assert.AreEqual(PerioNotReadReason.SpokenBeforeMove,perioReading.Reason);
				Assert.AreEqual(PerioTrust.Known,perioReading.Trust,"The place the operator set stands.");
				exam.Mouth.Apply(perioReading);
			}
			Assert.AreEqual(PerioCommand.Stop,exam.Reader.Read(new PhraseHeard(spokenPhraseBefore,"Stop.",false),exam.Mouth).Actions[0].Command);
			exam.Mouth.Apply(exam.Reader.Read(new PhraseHeard(spokenPhraseAfter,"434",false),exam.Mouth));
			Assert.AreEqual("20F 4-3-4",exam.Mouth.Describe());
			Assert.AreEqual(PerioTrust.ToothDoubted,exam.Reader.Trust,"The one lost before the click may have been \"skip\".");
			Assert.AreEqual(PerioNotReadReason.Lost,exam.Reader.Read(new PhraseHeard(spokenPhraseAfter,null,false),exam.Mouth).Reason);
			//A new recording counts from 0; the loss is still one
			exam.Reader.RecordingStarted();
			Assert.AreEqual(PerioNotReadReason.ToothNotKnown,exam.Reader.Read(new PhraseHeard(spokenPhraseBefore,"323",false),exam.Mouth).Reason);
		}

		///<summary>What is said at the start of an exam about teeth the chart skips already.</summary>
		[TestMethod]
		public void MissingTeethThatAreSkippedAlready() {
			Exam exam=new Exam(new Mouth(missing:new[] { 1,16 }));
			exam.Do("skip tooth 16","323");
			Assert.AreEqual(PerioNotReadReason.ToothSkipped,exam.Say("tooth one missing").Reason);
			exam.Do("tooth 4 facial 434","545");
			Assert.AreEqual("2F 3-2-3; 4F 4-3-4; 5F 5-4-5",exam.Mouth.Describe(),"The chart goes on by itself: nothing is in doubt.");
		}

		[TestMethod]
		public void UndoTakesBackTheLastPhraseAndNoOther() {
			Exam exam=new Exam();
			exam.Do("tooth 3 facial 323","tooth 4 facial","undo");
			Assert.AreEqual("3F 3-2-3",exam.Mouth.Describe(),"The naming, though the chart was there already");
			exam.Do("triplets");
			Assert.IsFalse(exam.Say("undo").IsRead);
			Assert.AreEqual("3F 3-2-3",exam.Mouth.Describe());
		}

		///<summary>Phrases put together by the queue: words side by side may not belong together.</summary>
		[TestMethod]
		[DataRow("bleeding lingual")]
		[DataRow("skip tooth 6")]
		[DataRow("gingival margin 2 2 1")]
		[DataRow("434 lingual")]
		public void JoinedPhrasesThatMeanTwoThings(string text) {
			Exam exam=new Exam();
			exam.Do("tooth 3 facial 323");
			Assert.IsTrue(exam.Say(text).IsRead,"Said in one breath");
			exam=new Exam();
			exam.Do("tooth 3 facial 323");
			string before=exam.Mouth.Describe();
			Assert.IsFalse(exam.Say(text,isJoined:true).IsRead,"Joined");
			Assert.AreEqual(before,exam.Mouth.Describe());
		}

		[TestMethod]
		public void JoinedPhrasesThatMeanOneThing() {
			Exam exam=new Exam();
			exam.Do("tooth 3 facial");
			Assert.IsTrue(exam.Say("323 434 bleeding mesial tooth 14 facial 545",isJoined:true).IsRead);
			Assert.AreEqual("3F 3-2-3; 4F 4-3-4b; 14F 5-4-5",exam.Mouth.Describe());
		}

		[TestMethod]
		public void SkippedTeethAndImplants() {
			//19 is missing with an implant, which this practice probes; 4 and 18 are only missing.
			Exam exam=new Exam(new Mouth(missing:new[] { 4,18,19 },implants:new[] { 19 }));
			exam.Do("tooth 3 facial 323 434","tooth 20 facial","323 434","323");
			Assert.AreEqual("3F 3-2-3; 5F 4-3-4; 20F 3-2-3; 19F 4-3-4; 17F 3-2-3",exam.Mouth.Describe());
		}

		[TestMethod]
		public void FacialsFirst() {
			Exam exam=new Exam(new Mouth(isFacialsFirst:true));
			exam.Do("tooth 16 facial 323 434","tooth 32 facial 545 323");
			Assert.AreEqual("16F 3-2-3; 17F 4-3-4; 32F 5-4-5; 32L 3-2-3",exam.Mouth.Describe());
			//Tooth 30 from its first site in the order of this path
			exam.Do("tooth 30 facial");
			Assert.AreEqual(new PerioSite(30,PerioSurf.MB),exam.Mouth.Current);
		}

		[TestMethod]
		public void TheEndOfThePath() {
			Exam exam=new Exam();
			exam.Do("tooth 32 lingual");
			PerioReading perioReading=exam.Say("323");
			Assert.IsTrue(perioReading.IsAtEnd);
			Assert.AreEqual(new PerioSite(32,PerioSurf.DL),perioReading.Position,"The chart stays on the last site.");
			Assert.AreEqual(PerioNotReadReason.EndOfPath,exam.Say("4").Reason,"Not over the last reading.");
			exam.Do("tooth 32 lingual 434","backspace");
			Assert.AreEqual("32L 4-3-x",exam.Mouth.Describe());
			exam.Do("5","back","222");
			Assert.AreEqual("32L 2-2-2",exam.Mouth.Describe());
		}

		[TestMethod]
		public void HighReadings() {
			PerioReading perioReading=new Exam().Say("nine ten nineteen");
			CollectionAssert.AreEqual(new[] { false,true,true },perioReading.Actions.Select(x => x.IsHigh).ToArray());
			Exam exam=new Exam();
			exam.Do("gingival margin");
			Assert.IsFalse(exam.Say("plus 3 plus 3 plus 3").Actions[0].IsHigh,"103 is 3 above the CEJ.");
		}

		[TestMethod]
		public void EveryActionHasItsWords() {
			PerioReading perioReading=new Exam().Say(" Tooth fourteen, buckle: 3-2-3, bleeding mesial; mobility one. ");
			CollectionAssert.AreEqual(new[] { "Tooth fourteen, buckle","3-2-3","3-2-3","3-2-3","bleeding mesial","mobility one" },
				perioReading.Actions.Select(x => x.Words).ToArray());
			Assert.IsFalse(perioReading.Actions[1].ToString().Contains("3-2-3"),"Words are not written out by accident.");
		}

		[TestMethod]
		public void Repeat() {
			Exam exam=new Exam();
			exam.Do("tooth 3 facial 323 434");
			CollectionAssert.AreEqual(new[] { 3,2,3,4,3,4 },exam.Say("repeat").Repeated.Select(x => x.Value).ToArray());
			exam.Say(null);
			CollectionAssert.AreEqual(new[] { 3,2,3,4,3,4 },exam.Say("repeat").Repeated.Select(x => x.Value).ToArray(),"Also after a loss: it enters nothing.");
			Assert.AreEqual(PerioTrust.None,exam.Reader.Trust);
			Assert.AreEqual(0,new Exam().Say("repeat").Repeated.Count);
		}

		[TestMethod]
		public void StopListeningAndStart() {
			Exam exam=new Exam();
			exam.Do("tooth 3 facial 323 stop listening");
			Assert.IsTrue(exam.Reader.IsPaused);
			foreach(string? text in new[] { "434","",null,"tooth 14 facial 434","stop" }) {
				Assert.AreEqual(PerioNotReadReason.Paused,exam.Say(text).Reason);
			}
			exam.Do("start listening","434");
			Assert.AreEqual("3F 3-2-3; 4F 4-3-4",exam.Mouth.Describe());
		}

		[TestMethod]
		public void ANewExamHasNoPositionUntilItIsSet() {
			Exam exam=new Exam();
			exam.Do("tooth 3 facial 323");
			Assert.AreEqual(PerioCommand.CreateExam,exam.Say("new perio exam").Actions[0].Command);
			Assert.IsFalse(exam.Say("434").IsRead);
			exam.Reader.PositionSet(0);
			exam.Do("434");
			exam.Reader.Reset();
			exam.Reader.PositionSet(0);
			Assert.AreEqual(PerioNotReadReason.NothingToUndo,exam.Say("undo").Reason);
		}
		#endregion State

		#region Undo
		[TestMethod]
		public void UndoTakesBackAWholePhrase() {
			Exam exam=new Exam();
			exam.Do("tooth 14 facial 323","tooth 14 facial 434 545 bleeding mesial furcation 2 buccal tooth 20 facial skip");
			Assert.AreEqual("14F 4-3-4; 15F 5b-4-5; Furcation 15F x-2-x",exam.Mouth.Describe());
			Assert.IsTrue(exam.Mouth.IsSkipped(20));
			PerioReading perioReading=exam.Say("undo");
			Assert.AreEqual(PerioCommand.Undo,perioReading.Actions[0].Command);
			Assert.AreEqual("14F 3-2-3",exam.Mouth.Describe(),"What it replaced is back.");
			Assert.IsFalse(exam.Mouth.IsSkipped(20));
			Assert.AreEqual(new PerioSite(15,PerioSurf.MB),exam.Mouth.Current,"Where it was said");
			exam.Do("bleeding");
			Assert.AreEqual("14F 3-2-3b",exam.Mouth.Describe(),"What was read before it is what is spoken of again.");
		}

		///<summary>What was lost or not read may be what is meant. Saying the tooth again with the right readings corrects it.</summary>
		[TestMethod]
		[DataRow(null)]
		[DataRow("and do")]
		public void UndoAfterALossIsNotDone(string? lost) {
			Exam exam=new Exam();
			exam.Do("tooth 14 facial 323","tooth 14 facial 434");
			Assert.IsFalse(exam.Say(lost).IsRead);
			Assert.IsFalse(exam.Say("undo").IsRead);
			Assert.AreEqual("14F 4-3-4",exam.Mouth.Describe());
			exam.Do("tooth 14 facial 545","undo");
			Assert.AreEqual("14F 4-3-4",exam.Mouth.Describe());
			Assert.IsFalse(exam.Say("323").IsRead,"Where the phrase was said, the position was not known.");
		}

		[TestMethod]
		public void UndoLeavesWhatWasChangedByHand() {
			Exam exam=new Exam();
			exam.Do("tooth 14 facial 323");
			exam.Mouth.Values[new PerioSite(14,PerioSurf.B)]=7;
			exam.Reader.PositionSet(0);
			Assert.AreEqual(PerioNotReadReason.ChangedSince,exam.Say("undo").Reason);
			Assert.AreEqual("14F 3-7-3",exam.Mouth.Describe());
		}
		#endregion Undo

		#region Fewer than three
		[TestMethod]
		public void ANumberMissedIsToldWithWhatToLookAt() {
			Exam exam=new Exam();
			exam.Do("tooth 3 facial 323","4 4");//said 4 3 4
			PerioReading perioReading=exam.Say("545");
			Assert.AreEqual(PerioNotReadReason.PastEndOfSide,perioReading.Reason);
			Assert.AreEqual(1,perioReading.SitesLeft);
			CollectionAssert.AreEqual(new[] { 5,4,5 },perioReading.NumbersHeard.ToArray());
			CollectionAssert.AreEqual(new[] { new PerioSite(4,PerioSurf.DB),new PerioSite(4,PerioSurf.B) },perioReading.SitesToCheck.ToArray());
			Assert.AreEqual("3F 3-2-3; 4F 4-4-x",exam.Mouth.Describe());
			Assert.IsFalse(exam.Say("5").IsRead,"The trust has ended.");
			Assert.AreEqual(0,exam.Do("tooth 4 facial 434","545").Say("323").SitesToCheck.Count,"Told once");
		}

		///<summary>What cannot be told from a side read in two parts, and how it comes out.</summary>
		[TestMethod]
		public void TheNextSideBegunWithTheMissingNumber() {
			Exam exam=new Exam();
			exam.Do("tooth 3 facial","3 3");//said 3 2 3
			exam.Do("4","3 4");//of tooth 4
			Assert.AreEqual("3F 3-3-4; 4F 3-4-x",exam.Mouth.Describe());
			CollectionAssert.Contains(exam.Say("545").SitesToCheck.ToArray(),new PerioSite(3,PerioSurf.MB));
		}

		[TestMethod]
		public void ASideLeftWithAPlaceEmpty() {
			PerioSite[] arraySites={ new PerioSite(3,PerioSurf.DB),new PerioSite(3,PerioSurf.B) };
			CollectionAssert.AreEqual(arraySites,new Exam().Do("tooth 3 facial","3 2").Say("tooth 5 facial 323").SitesToCheck.ToArray());
			CollectionAssert.AreEqual(arraySites,new Exam().Do("tooth 3 facial","3 2").Say("stop").SitesToCheck.ToArray());
			CollectionAssert.AreEqual(arraySites,new Exam().Do("tooth 3 facial","3 2").Reader.PositionSet(0).ToArray());
			Exam exam=new Exam().Do("tooth 3 facial","3 2");
			exam.Say(null);
			CollectionAssert.AreEqual(arraySites,exam.Say("tooth 5 facial 323").SitesToCheck.ToArray(),"Also after a loss");
			exam=new Exam().Do("tooth 3 facial","3 2","3");
			exam.Say(null);
			Assert.AreEqual(3,exam.Say("tooth 5 facial 323").SitesToCheck.Count,"A loss hides how a side read in parts came out.");
			Assert.AreEqual(0,new Exam().Do("tooth 3 facial","3 2").Say("tooth 3 facial 323").SitesToCheck.Count,"Said again");
			Assert.AreEqual(0,new Exam().Do("tooth 3 facial distal 4").Say("tooth 5 facial").SitesToCheck.Count,"One site was what was wanted.");
			Assert.AreEqual(0,new Exam().Do("tooth 3 facial","3 2","3").Say("stop").SitesToCheck.Count,"Full");
		}

		///<summary>"Tooth twenty" and "one" are written as tooth 21 when they are sent together.</summary>
		[TestMethod]
		public void AToothAndAReadingJoined() {
			Assert.IsFalse(new Exam().Say("tooth twenty one",isJoined:true).IsRead);
			Assert.IsFalse(new Exam().Say("tooth 14 323",isJoined:true).IsRead);
			Assert.IsTrue(new Exam().Say("tooth twenty one facial 3 2 3",isJoined:true).IsRead);
			Assert.IsTrue(new Exam().Say("tooth twenty one").IsRead);
		}

		[TestMethod]
		public void OnlyWholeSidesWhenThePracticeWantsIt() {
			Exam exam=new Exam(options:new PerioReaderOptions { IsWholeSideRequired=true });
			exam.Do("tooth 3 facial 323");
			Assert.AreEqual(PerioNotReadReason.CountOfReadings,exam.Say("4 3").Reason);
			exam.Do("tooth 4 facial distal","434","tooth 5 facial mesial","5");
			Assert.AreEqual("3F 3-2-3; 4F 4-3-4; 5F x-x-5",exam.Mouth.Describe());
		}
		#endregion Fewer than three

		#region Asking the operator
		[TestMethod]
		[DataRow("skipped teeth are right")]
		[DataRow("Skipped teeth are correct.")]
		[DataRow("The skipped teeth are right.")]
		[DataRow("confirm skipped teeth")]
		[DataRow("skip teeth are right")]
		public void SkippedTeethAreConfirmedAloud(string phrase) {
			Exam exam=new Exam(new Mouth(missing:new[] { 1,16 }));
			exam.Do("tooth 3 facial 323");
			Assert.IsFalse(exam.Reader.IsSkipConfirmationWanted);
			Assert.IsTrue(exam.Say(null).IsSkipConfirmationWanted);
			CollectionAssert.AreEqual(new[] { 1,16 },PerioReader.GetSkippedTeeth(exam.Mouth));
			Assert.IsTrue(exam.Say("tooth 4 facial 434").IsSkipConfirmationWanted,"Until it is answered");
			PerioReading perioReading=exam.Say(phrase);
			Assert.AreEqual(PerioCommand.ConfirmSkippedTeeth,perioReading.Actions[0].Command);
			Assert.IsFalse(perioReading.IsSkipConfirmationWanted);
			Assert.AreEqual(PerioTrust.Known,perioReading.Trust);
			exam.Do("545","323");
			//Answered before a tooth is named, it does not stand for that
			Assert.IsTrue(exam.Say(null).IsSkipConfirmationWanted,"Another loss may be another skip.");
			Assert.AreEqual(PerioTrust.None,exam.Say(phrase).Trust);
			Assert.IsFalse(exam.Say("434").IsRead);
			exam.Do("tooth 7 facial 434","545");
			Assert.AreEqual("3F 3-2-3; 4F 4-3-4; 5F 5-4-5; 6F 3-2-3; 7F 4-3-4; 8F 5-4-5",exam.Mouth.Describe());
		}

		[TestMethod]
		public void SkippedTeethAreNotConfirmedByOtherWords() {
			foreach(string phrase in new[] { "skipped teeth are not right","skipped teeth","skip","yes","right" }) {
				Exam exam=new Exam();
				exam.Say(null);
				Assert.IsTrue(exam.Say(phrase).IsSkipConfirmationWanted,phrase);
			}
			Assert.IsFalse(new Exam().Say("3 2 3 4").IsSkipConfirmationWanted,"That was no skip.");
		}

		///<summary>"Tooth fourteen" written "214": entered, and shown to the operator. Ordinary readings that begin with 2 are not.</summary>
		[TestMethod]
		[DataRow("214",14)]
		[DataRow("2 1 4",14)]
		[DataRow("two one nine",19)]
		[DataRow("210",10)]
		[DataRow("228",28)]
		[DataRow("214 323",14)]
		[DataRow("2 3",3)]
		[DataRow("two seven",7)]
		[DataRow("212",0)]
		[DataRow("213",0)]
		[DataRow("223",0)]
		[DataRow("222",0)]
		[DataRow("232",0)]
		[DataRow("224",0)]
		[DataRow("314",0)]
		[DataRow("323 214",0)]
		[DataRow("3 2",0)]
		[DataRow("2 9 3",0)]
		public void ReadingsThatMayBeATooth(string phrase,int tooth) {
			PerioReading perioReading=new Exam().Do("tooth 4 facial 323").Say(phrase);
			Assert.IsTrue(perioReading.IsRead);
			Assert.AreEqual(tooth,perioReading.MaybeTooth??0);
			Assert.IsNull(new Exam().Do("tooth 14 facial").Say("214").MaybeTooth,"There already");
			Assert.IsNull(new Exam(new Mouth(missing:new[] { 14 })).Say("214").MaybeTooth,"No such tooth");
			Assert.IsNull(new Exam().Do("tooth 4 facial 2").Say("2 4").MaybeTooth,"In the middle of a side");
		}

		[TestMethod]
		public void ReadingsThatMayBeAToothInFdi() {
			Assert.AreEqual(14,new Exam(numbering:ToothNumberingNomenclature.FDI).Do("tooth 1 6 facial").Say("226").MaybeTooth);
			Assert.IsNull(new Exam(numbering:ToothNumberingNomenclature.FDI).Say("2 3").MaybeTooth);
			Assert.IsNull(new Exam(numbering:ToothNumberingNomenclature.Palmer).Say("214").MaybeTooth);
		}
		#endregion Asking the operator

		#region Options
		[TestMethod]
		public void AFlagOnTheLastThreeWhenThePracticeWantsIt() {
			Exam exam=new Exam(options:new PerioReaderOptions { IsFlagOnLastThree=true });
			exam.Do("tooth 3 facial 323 434 bleeding","plaque mesial");
			Assert.AreEqual("3F 3-2-3; 4F 4b-3b-4bp",exam.Mouth.Describe());
		}
		#endregion Options
	}
}
