// docs/specs/api-hl7.md, section 5.1: a program without access to the database writes no HL7 message and leaves one line in the log, and every place that sends a
// message after a save asks before it builds one. No database and no person.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class Hl7WriteGateTests {
		private static readonly string[] _arrayConnectionFields={ "_serverName","_serverNameT","_connectionString","_connectionStringT" };
		private readonly List<string> _listLog=new List<string>();
		private object?[] _arrayBefore=Array.Empty<object?>();

		private static FieldInfo Field(string name) => typeof(DataConnection).GetField(name,BindingFlags.NonPublic|BindingFlags.Static)!;

		[TestInitialize]
		public void TestInitialize() {
			_arrayBefore=_arrayConnectionFields.Select(x => Field(x).GetValue(null)).ToArray();
			foreach(string name in _arrayConnectionFields) {
				Field(name).SetValue(null,"");
			}
			HL7Msgs.ActionLogOverride=_listLog.Add;
		}

		[TestCleanup]
		public void TestCleanup() {
			HL7Msgs.ActionLogOverride=null;
			for(int i=0;i<_arrayConnectionFields.Length;i++) {
				Field(_arrayConnectionFields[i]).SetValue(null,_arrayBefore[i]);
			}
		}

		[TestMethod]
		public void WithoutTheDatabase_NothingIsWritten_AndTheLogSaysSoOnceWithNumbersOnly() {
			Assert.AreEqual(0,HL7Msgs.Insert(new HL7Msg { PatNum=5,AptNum=7,MsgText="PID|||Fictional^Patient",HL7Status=HL7MessageStatus.OutPending }));
			Assert.AreEqual("HL7: no message was written for PatNum 5, AptNum 7: this program has no access to the database.",_listLog.Single());
			_listLog.Clear();
			Assert.AreEqual(0,HL7ProcAttaches.Insert(new HL7ProcAttach { HL7MsgNum=0,ProcNum=9 }));
			Assert.AreEqual("HL7: ProcNum 9 was not attached to a message: this program has no access to the database.",_listLog.Single());
		}

		[TestMethod]
		public void WithTheDatabase_TheMessageCanBeWritten() {
			Field("_connectionString").SetValue(null,"Server=127.0.0.1");//nothing connects here
			Assert.IsTrue(HL7Msgs.CanBeWritten(5,7));
			Assert.AreEqual(0,_listLog.Count);
		}

		///<summary>The API writes the message about a patient or an appointment with the save: the program must not write a second one, nor say in the log that none was written.</summary>
		[TestMethod]
		public void WhereTheApiExchangesThem_TheProgramBuildsNone() {
			try {
				HL7Defs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.HL7DefCrud.ListToTable(new List<HL7Def> { new HL7Def { HL7DefNum=1,IsEnabled=true,InternalType=HL7InternalType.HL7v2_6 } },"HL7Def"));
				Field("_connectionString").SetValue(null,"Server=127.0.0.1");//nothing connects here
				Assert.IsTrue(HL7Msgs.IsToBeSent(5,7));
				Field("_connectionString").SetValue(null,"");
				OpenPmsDentalBusiness.Api.Hl7.Hl7Calls.FuncIsExchangedOverride=x => x==OpenPmsDentalBusiness.Api.Hl7Exchange.Definition;
				Assert.IsFalse(HL7Msgs.IsToBeSent(5,7));
				Assert.AreEqual(0,_listLog.Count);
			}
			finally {
				OpenPmsDentalBusiness.Api.Hl7.Hl7Calls.FuncIsExchangedOverride=null;
				HL7Defs.ClearCache();
			}
		}

		///<summary>Building a message reads the patient, the insurance and the practice's lists: a place that builds one without the question ends a finished save in an error.</summary>
		[TestMethod]
		public void EveryPlaceThatBuildsAMessage_AsksFirst() {
			string root=AppContext.BaseDirectory;
			while(!File.Exists(Path.Combine(root,"OpenDental.Local.slnf"))) {
				root=Path.GetDirectoryName(root)??throw new AssertFailedException("The repository was not found.");
			}
			List<string> listWithout=new List<string>();
			int countPlaces=0;
			foreach(string folder in new[] { "OpenPmsDental","OpenPmsDentalBusiness","WpfControlsOD" }) {
				foreach(string file in Directory.EnumerateFiles(Path.Combine(root,folder),"*.cs",SearchOption.AllDirectories)) {
					string path=Path.GetRelativePath(root,file).Replace('\\','/');
					if(path.StartsWith("OpenPmsDentalBusiness/HL7/",StringComparison.Ordinal)||path.Contains("/obj/",StringComparison.Ordinal)) {//the reader of incoming messages runs beside the database
						continue;
					}
					string[] arrayLines=File.ReadAllLines(file);
					for(int i=0;i<arrayLines.Length;i++) {
						if(!Regex.IsMatch(arrayLines[i],@"^[^/]*MessageConstructor\.Generate(DFT|ADT|SIU)\(")) {
							continue;
						}
						countPlaces++;
						if(!arrayLines.Skip(Math.Max(0,i-30)).Take(Math.Min(i,30)).Any(x => Regex.IsMatch(x,@"HL7Msgs\.(IsToBeSent|CanBeWritten)\("))) {
							listWithout.Add(path+":"+(i+1));
						}
					}
				}
			}
			Assert.IsTrue(countPlaces>=17,"Only "+countPlaces+" places were found.");
			Assert.AreEqual(0,listWithout.Count,string.Join(", ",listWithout));
		}
	}
}
