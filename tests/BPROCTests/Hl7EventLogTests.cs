// Windows' event log and the HL7 interfaces: a line that the log refuses never stops a message, and no line has a patient's name. Synthetic data only: fictional patients, 555-01xx phones.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Text.RegularExpressions;
using CodeBase;
using DataConnectionBase;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.HL7;

namespace BPROCTests {
	[TestClass]
	public class Hl7EventLogTests {
		private Action<string,string,EventLogEntryType>? _actionWriteWas;
		private readonly List<string> _listRefused=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			_actionWriteWas=Hl7EventLog.ActionWriteOverride;
			Hl7EventLog.ActionRefusedOverride=_listRefused.Add;
		}

		[TestCleanup]
		public void TestCleanup() {
			Hl7EventLog.ActionWriteOverride=_actionWriteWas;
			Hl7EventLog.ActionRefusedOverride=null;
		}

		private static void Clear() {
			foreach(string table in new[] { "hl7def","hl7msg","oidexternal" }) {
				DataCore.NonQ("DELETE FROM "+table);
			}
		}

		///<summary>Where the log's source is missing, only an administrator can make it: the message stopped with an exception, and its patient was not saved.</summary>
		[TestMethod]
		public void AMessage_IsProcessedWhole_WhenTheLogRefusesEveryLine() {
			ProcDb.Begin();
			string lName="Log"+Guid.NewGuid().ToString("N").Substring(0,10);
			Clear();
			HL7Defs.EnableInternalForTests(HL7InternalType.eCWStandalone);
			HL7Defs.RefreshCache();
			Hl7EventLog.ActionWriteOverride=(source,text,eventLogEntryType) => throw new SecurityException("The source was not found.");
			try {
				string number=Random.Shared.Next(1000000,9999999).ToString();
				string message=string.Join("\r","MSH|^~\\&|||||20261222100000||ADT^A04|C1|P|2.3","EVN|A04|20261222100000||",
					"PID|1|"+number+"|||"+lName+"^Jane||19800210|F||White|2 New St^^Salem^OR^97301||5035550100|||Single",
					"GT1|1|"+number+"|"+lName+"^Jane||2 New St^^Salem^OR^97301|5035550100||19800210|F||1");
				MessageParser.Process(new MessageHL7(message),true);
				Assert.AreEqual("2 New St",DataCore.GetScalar("SELECT Address FROM patient WHERE LName='"+POut.String(lName)+"'"));
				Assert.AreEqual(((int)HL7MessageStatus.InProcessed).ToString(),DataCore.GetScalar("SELECT HL7Status FROM hl7msg ORDER BY HL7MsgNum DESC LIMIT 1"));
			}
			finally {
				Clear();
				HL7Defs.RefreshCache();
			}
			Assert.IsTrue(_listRefused.Any(x => x.Contains("Inserted patient with PatNum=")),string.Join(" | ",_listRefused));
			Assert.IsFalse(_listRefused.Any(x => x.Contains(lName) || x.Contains("Jane")),"a name in the log");
		}

		[TestMethod]
		public void WhateverTheLogSays_TheLineGoesToTheProgramsOwnLog() {
			foreach(Exception exception in new Exception[] { new SecurityException(),new InvalidOperationException(),new Win32Exception(),new ArgumentException() }) {
				_listRefused.Clear();
				Hl7EventLog.ActionWriteOverride=(source,text,eventLogEntryType) => throw exception;
				Hl7EventLog.Write("PatNum=5",EventLogEntryType.Warning);
				Assert.AreEqual(ProgramNames.EventLogSourceHL7+" (Warning; not in the event log: "+exception.GetType().Name+"): PatNum=5",_listRefused.Single());
			}
		}

		[TestMethod]
		public void ALine_HasItsSource_AndIsNeverTooLong() {
			List<(string source,int length)> listLines=new List<(string source,int length)>();
			Hl7EventLog.ActionWriteOverride=(source,text,eventLogEntryType) => listLines.Add((source,text.Length));
			Hl7EventLog.Write("a");
			Hl7EventLog.Write(new string('b',40000),EventLogEntryType.Error,"MedLabHL7");
			Assert.AreEqual((ProgramNames.EventLogSourceHL7,1),listLines[0]);
			Assert.AreEqual("MedLabHL7",listLines[1].source);
			Assert.IsTrue(listLines[1].length<31839);
			Assert.AreEqual(0,_listRefused.Count);
		}

		///<summary>An error of the database can quote the value it stumbled over.</summary>
		[TestMethod]
		public void AnErrorsText_IsToldOnlyWhereItIsOurOwn() {
			StringAssert.StartsWith(Hl7EventLog.GetText(new ApplicationException("PID segment is missing.")),"PID segment is missing.");
			StringAssert.StartsWith(Hl7EventLog.GetText(new FormatException("The input 'Sample' was not valid.")),"FormatException");
			Assert.IsFalse(Hl7EventLog.GetText(new FormatException("The input 'Sample' was not valid.")).Contains("Sample"));
		}

		///<summary>A sender can put any text into any field.</summary>
		[TestMethod]
		public void AFieldOfTheMessage_IsRepeatedOnlyIfItCanBeACode() {
			foreach(string code in new[] { "","D0120","D8080.1","MO","4,5,6","1.2.840.113883.6.96","2014-01" }) {
				Assert.AreEqual(code,Hl7EventLog.GetCode(code));
			}
			Assert.AreEqual("(18 characters that are no code)",Hl7EventLog.GetCode("Jane Sample, 2 New"));
			Assert.AreEqual("(65 characters that are no code)",Hl7EventLog.GetCode(new string('a',65)));
			Assert.AreEqual("(3 characters that are no code)",Hl7EventLog.GetCode("D1\n"));
			Assert.AreEqual("",Hl7EventLog.GetCode(null));
			Assert.IsFalse(MessageParser.TryParseToothRange("Jane Sample",out string toothRange).Contains("Sample"));
		}

		[TestMethod]
		public void ARefusedMessage_KeepsItsReason() {
			StringAssert.StartsWith(Hl7EventLog.GetText(new HL7RefusedException("Could not process HL7 message.  PatNum 5 was deleted.")),"Could not process HL7 message.  PatNum 5 was deleted.");
		}

		#region Read in the source
		private static List<(string name,string text)> ReadSources() {
			string root=Path.GetDirectoryName(TestDb.FindRepoFile("CLAUDE.md"))!;
			return new[] { Path.Combine(root,"OpenPmsDentalBusiness","HL7"),Path.Combine(root,"OpenPmsDentalBusiness","HL7old"),Path.Combine(root,"OpenPmsDentalHL7") }
				.SelectMany(x => Directory.GetFiles(x,"*.cs")).Select(x => (Path.GetFileName(x),File.ReadAllText(x))).ToList();
		}

		[TestMethod]
		public void OnlyTheOneWriter_WritesIntoTheEventLog() {
			List<(string name,string text)> listSources=ReadSources();
			Assert.IsTrue(listSources.Count>20);
			Assert.AreEqual("Hl7EventLog.cs",string.Join(", ",listSources.Where(x => Regex.IsMatch(x.text,@"(?m)^(?!\s*//).*(?<!Hl7)EventLog\.WriteEntry\(")).Select(x => x.name)));
		}

		///<summary>The local texts that hold a field of the message (str..., extern..., seg.GetField...) go through GetCode.</summary>
		[TestMethod]
		public void NoLine_RepeatsAFieldOfTheMessageAsItCame() {
			Regex regexRaw=new Regex(@"(?<!GetCode\()\b(seg\.GetField\w*\(|str(AllergenType|ProcCode|Surf|ToothNum|OidExt|OidExtRoot|ProcNote)\b|externAptId\b|externRoot\b)");
			List<string> listProblems=ReadSources().SelectMany(x => Regex.Matches(x.text,@"Hl7EventLog\.Write\([^;]*;").Where(y => regexRaw.IsMatch(y.Value)).Select(y => x.name+": "+y.Value)).ToList();
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems));
		}

		///<summary>Each call to its semicolon: nothing in it reads a name, a birth date, an address or a phone number.</summary>
		[TestMethod]
		public void NoLine_NamesAPerson() {
			Regex regexPersonal=new Regex(@"GetName|\b(LName|FName|MiddleI|Preferred|Birthdate|Address|HmPhone|WkPhone|WirelessPhone|Email|SSN|MsgText)\b");
			List<string> listProblems=new List<string>();
			int count=0;
			foreach((string name,string text) in ReadSources()) {
				foreach(Match match in Regex.Matches(text,@"Hl7EventLog\.Write\([^;]*;")) {
					count++;
					if(regexPersonal.IsMatch(match.Value)) {
						listProblems.Add(name+": "+match.Value);
					}
				}
			}
			Assert.IsTrue(count>100,"Found only "+count+" lines.");
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems));
		}
		#endregion Read in the source
	}
}
