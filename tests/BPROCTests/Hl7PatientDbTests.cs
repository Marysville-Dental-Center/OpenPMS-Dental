// Whose message it is (docs/specs/api-hl7.md, section 8, bugs 42 to 44; docs/port-notes/BUGS-MEDLAB.md): the ordinary HL7 reader, the older eClinicalWorks reader and the summary of care that comes by
// e-mail, for merged and deleted charts, impossible birth dates and two patients of one name and birth date. On this run's scratch database. Synthetic data only: fictional patients, 555-01xx phones.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Xml;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.HL7;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class Hl7PatientDbTests {
		private const string ROOT="1.2.3.4.5";
		private const string OTHER="9.8.7.6";
		private static readonly DateTime _birthdate=new DateTime(1980,2,10);
		private readonly string _name="Msg"+Guid.NewGuid().ToString("N").Substring(0,10);
		private readonly int _number=Random.Shared.Next(1000000,9999999);
		private string _rootOld="";

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			Clear();
			_rootOld=OIDInternals.GetForType(IdentifierType.Patient).IDRoot;
			SetRoot(ROOT);
		}

		[TestCleanup]
		public void TestCleanup() {
			if(ProcDb.SkipReason!=null) {
				return;
			}
			SetRoot(_rootOld);
			Clear();
			HL7Defs.RefreshCache();
		}

		private static void SetRoot(string root) {
			OIDInternal oIDInternal=OIDInternals.GetForType(IdentifierType.Patient);
			oIDInternal.IDRoot=root;
			OIDInternals.Update(oIDInternal);
		}

		private static void Clear() {
			foreach(string table in new[] { "hl7def","hl7msg","oidexternal" }) {
				DataCore.NonQ("DELETE FROM "+table);
			}
		}

		private static void Enable(HL7InternalType hL7InternalType) {
			HL7Defs.EnableInternalForTests(hL7InternalType);
			HL7Defs.RefreshCache();
		}

		#region The messages
		private static string Seg(string name,params (int index,string value)[] arrayFields) {
			string[] arrayValues=Enumerable.Repeat("",arrayFields.Max(x => x.index)+1).ToArray();
			arrayValues[0]=name;
			foreach((int index,string value) in arrayFields) {
				arrayValues[index]=value;
			}
			return string.Join("|",arrayValues);
		}

		private static string Msh(string type="ADT^A04") {
			return Seg("MSH",(1,"^~\\&"),(8,type),(9,"C1"),(11,"2.3"));
		}

		///<summary>The definition of eClinicalWorks standalone, and the older reader: the other program's number, in ChartNumber.</summary>
		private string Standalone(string number,string birthdate="19800210",string address="2 New St",string guarNumber="",string guarName="",string ssn="") {
			return string.Join("\r",Msh(),"EVN|A04|",Seg("PID",(1,"1"),(2,number),(5,_name+"^Jane"),(7,birthdate),(8,"F"),(10,"White"),(11,address+"^^Salem^OR^97301"),(13,"5035550100"),(16,"Single"),(19,ssn),(22,"")),
				Seg("GT1",(1,"1"),(2,guarNumber=="" ? number : guarNumber),(3,guarName=="" ? _name+"^Jane" : guarName),(5,address+"^^Salem^OR^97301"),(8,birthdate),(11,guarNumber=="" ? "1" : "2"),(12,ssn)));
		}

		///<summary>HL7 v2.6: our number, the numbers of other programs, and the chart number.</summary>
		private string Version26(string patNum="",string other="",string birthdate="19800210",string chartNumber="") {
			string ids=other=="" ? "" : other+"^^^&"+OTHER+"&HL7^PI";
			return string.Join("\r",Msh(),"EVN|A04|",Seg("PID",(1,"1"),(2,patNum),(3,ids),(4,chartNumber),(5,_name+"^Jane"),(7,birthdate),(8,"F"),(10,"2106-3^White^CDCREC"),(11,"2 New St^^Salem^OR^97301"),(16,"S"),(19,"")),
				"PV1|1|");
		}

		private static void Read(string message) {
			MessageParser.Process(new MessageHL7(message),false);
		}

		private static string Scalar(string command) {
			return DataCore.GetScalar(command);
		}

		///<summary>What the messages could change in these charts, and how many patients there are.</summary>
		private static string GetCharts(params Patient[] arrayPatients) {
			return Scalar("SELECT COUNT(*) FROM patient")+" "+Scalar("SELECT GROUP_CONCAT(CONCAT_WS('/',PatNum,LName,FName,Birthdate,ChartNumber,Address,PatStatus,Guarantor) ORDER BY PatNum) FROM patient WHERE PatNum IN("
				+string.Join(",",arrayPatients.Select(x => x.PatNum))+")");
		}

		///<summary>Refused before any write: the charts as they were, no other patient, and one failed row with the reason, also when the same text comes again.</summary>
		private static void AssertRefused(Action action,string reason,params Patient[] arrayPatients) {
			string charts=GetCharts(arrayPatients);
			string oids=Scalar("SELECT COUNT(*) FROM oidexternal");
			for(int i=0;i<3;i++) {
				try {
					action();
				}
				catch(Exception) {
					//as the service has it in its log
				}
				Assert.AreEqual(charts,GetCharts(arrayPatients));
				Assert.AreEqual(oids,Scalar("SELECT COUNT(*) FROM oidexternal"));
				DataRow dataRow=DataCore.GetTable("SELECT HL7Status,Note FROM hl7msg").Rows.Cast<DataRow>().Single();
				Assert.AreEqual((int)HL7MessageStatus.InFailed,Convert.ToInt32(dataRow["HL7Status"]));
				StringAssert.Contains(dataRow["Note"].ToString(),reason);
				StringAssert.Contains(dataRow["Note"].ToString(),"Nothing was changed.");
			}
			DataCore.NonQ("DELETE FROM hl7msg");
		}
		#endregion The messages

		#region The patients
		private Patient NewPatient(string? lName=null,string chartNumber="") {
			Patient patient=PatientT.CreatePatient(lName:lName??_name,fName:"Jane",birthDate:_birthdate,address:"1 Old St");
			DataCore.NonQ("UPDATE patient SET ChartNumber='"+chartNumber+"',PatStatus=0,Guarantor=PatNum WHERE PatNum="+patient.PatNum);
			return Patients.GetPat(patient.PatNum);
		}

		private static void SetStatus(Patient patient,PatientStatus patientStatus) {
			DataCore.NonQ("UPDATE patient SET PatStatus="+(int)patientStatus+" WHERE PatNum="+patient.PatNum);
		}

		private static void Merge(Patient patientFrom,Patient patientInto) {
			PatientLinks.Insert(new PatientLink { PatNumFrom=patientFrom.PatNum,PatNumTo=patientInto.PatNum,LinkType=PatientLinkType.Merge });
			SetStatus(patientFrom,PatientStatus.Archived);
		}

		private static void AddOther(Patient patient,string number) {
			OIDExternals.Insert(new OIDExternal { IDType=IdentifierType.Patient,IDInternal=patient.PatNum,IDExternal=number,rootExternal=OTHER });
		}

		private static string GetAddress(Patient patient) {
			return Patients.GetPat(patient.PatNum).Address;
		}
		#endregion The patients

		#region Bug 42: merged and deleted charts
		[TestMethod]
		public void OurNumberOfAMergedChart_IsThePatientItWasMergedInto() {
			Enable(HL7InternalType.HL7v2_6);
			Patient patientOld=NewPatient();
			Patient patient=NewPatient("Into",chartNumber:"KEEP"+_number);
			Merge(patientOld,patient);
			Read(Version26(patientOld.PatNum.ToString(),chartNumber:"A"+_number));
			Assert.AreEqual("2 New St",GetAddress(patient));
			Assert.AreEqual("1 Old St",GetAddress(patientOld));
			Assert.AreEqual("KEEP"+_number,Patients.GetPat(patient.PatNum).ChartNumber,"Its own number in the other program.");
			Assert.AreEqual((int)HL7MessageStatus.InProcessed+" "+patient.PatNum,Scalar("SELECT CONCAT(HL7Status,' ',PatNum) FROM hl7msg"));
		}

		[TestMethod]
		public void AnotherProgramsNumberOfAMergedChart_IsThePatientItWasMergedInto() {
			Enable(HL7InternalType.HL7v2_6);
			Patient patientOld=NewPatient("Old");
			Patient patient=NewPatient("Into");
			AddOther(patientOld,"X"+_number);
			Merge(patientOld,patient);
			Read(Version26(other:"X"+_number));
			Assert.AreEqual("2 New St",GetAddress(patient));
			Assert.AreEqual("1 Old St",GetAddress(patientOld));
		}

		[TestMethod]
		public void TheChartNumberOfAMergedChart_IsThePatientItWasMergedInto_WhoKeepsTheirs() {
			Enable(HL7InternalType.eCWStandalone);
			Patient patientOld=NewPatient(chartNumber:_number.ToString());
			Patient patient=NewPatient("Into",chartNumber:"9"+_number);
			Merge(patientOld,patient);
			Read(Standalone(_number.ToString()));
			Assert.AreEqual("2 New St",GetAddress(patient));
			Assert.AreEqual("9"+_number,Patients.GetPat(patient.PatNum).ChartNumber,"Else the next message with their own number would not find them.");
			Assert.AreEqual("1 Old St",GetAddress(patientOld));
			//As a guarantor.
			Patient patientChild=NewPatient("Child",chartNumber:"8"+_number);
			Read(Standalone("8"+_number,address:"3 Third St",guarNumber:_number.ToString(),guarName:"Into^Jane"));
			Assert.AreEqual(patient.PatNum,Patients.GetPat(patientChild.PatNum).Guarantor);
			Assert.AreEqual("9"+_number,Patients.GetPat(patient.PatNum).ChartNumber);
			Assert.AreEqual("1 Old St",GetAddress(patientOld));
		}

		[TestMethod]
		public void ADeletedChart_IsNeitherFilledNorBroughtBack() {
			Patient patientDeleted=NewPatient("Deleted",chartNumber:_number.ToString());
			AddOther(patientDeleted,"Y"+_number);
			SetStatus(patientDeleted,PatientStatus.Deleted);
			Enable(HL7InternalType.HL7v2_6);
			AssertRefused(() => Read(Version26(patientDeleted.PatNum.ToString())),"PatNum "+patientDeleted.PatNum,patientDeleted);
			AssertRefused(() => Read(Version26(other:"Y"+_number)),"was deleted",patientDeleted);
			DataCore.NonQ("DELETE FROM hl7def");
			Enable(HL7InternalType.eCWStandalone);
			AssertRefused(() => Read(Standalone(_number.ToString())),"was deleted",patientDeleted);
			Patient patient=NewPatient("Child",chartNumber:"7"+_number);
			AssertRefused(() => Read(Standalone("7"+_number,guarNumber:_number.ToString(),guarName:"Deleted^Jane")),"guarantor",patientDeleted,patient);
			//Another chart that has the number now is found.
			Patient patientNow=NewPatient("Now",chartNumber:_number.ToString());
			Read(Standalone(_number.ToString()));
			Assert.AreEqual("2 New St",GetAddress(patientNow));
		}

		///<summary>Damaged links: it is not known whose the message is.</summary>
		[TestMethod]
		public void ChartsMergedInACircle_TheMessageIsRefused() {
			Patient patientA=NewPatient("CircleA",chartNumber:_number.ToString());
			Patient patientB=NewPatient("CircleB");
			Merge(patientA,patientB);
			Merge(patientB,patientA);
			DataCore.NonQ("UPDATE patientlink SET DateTimeLink='2026-03-01 08:00:00' WHERE PatNumFrom IN("+patientA.PatNum+","+patientB.PatNum+")");
			AddOther(patientB,"C"+_number);
			Enable(HL7InternalType.HL7v2_6);
			AssertRefused(() => Read(Version26(patientA.PatNum.ToString())),"merged into each other",patientA,patientB);
			AssertRefused(() => Read(Version26(other:"C"+_number)),"merged into each other",patientA,patientB);
			DataCore.NonQ("DELETE FROM hl7def");
			Enable(HL7InternalType.eCWStandalone);
			AssertRefused(() => Read(Standalone(_number.ToString())),"merged into each other",patientA,patientB);
			Patient patient=NewPatient("Child",chartNumber:"7"+_number);
			AssertRefused(() => Read(Standalone("7"+_number,guarNumber:_number.ToString(),guarName:"CircleA^Jane")),"guarantor",patient,patientA,patientB);
			AssertRefused(() => EcwADT.ProcessMessage(new MessageHL7(Tight(patientA.PatNum.ToString())),false,false),"merged into each other",patientA,patientB);
		}
		#endregion Bug 42: merged and deleted charts

		#region Bug 43: impossible dates
		[TestMethod]
		public void AnImpossibleBirthDate_NeverReplacesTheStoredOne() {
			Enable(HL7InternalType.eCWStandalone);
			Patient patient=NewPatient(chartNumber:_number.ToString());
			Patient patientGuar=NewPatient("Guar",chartNumber:"6"+_number);
			foreach(string birthdate in new[] { "19801310","19800200","","notadate" }) {
				Read(Standalone(_number.ToString(),birthdate:birthdate,address:birthdate+" St",guarNumber:"6"+_number,guarName:"Guar^Jane"));
				Assert.AreEqual(birthdate+" St",GetAddress(patient),"The rest is taken.");
				Assert.AreEqual(_birthdate,Patients.GetPat(patient.PatNum).Birthdate,birthdate);
				Assert.AreEqual(_birthdate,Patients.GetPat(patientGuar.PatNum).Birthdate,birthdate);
			}
			Read(Standalone(_number.ToString(),birthdate:"19810311"));
			Assert.AreEqual(new DateTime(1981,3,11),Patients.GetPat(patient.PatNum).Birthdate);
			Read(Standalone(_number.ToString(),birthdate:"\"\""));
			Assert.IsTrue(Patients.GetPat(patient.PatNum).Birthdate.Year<1880,"HL7's word for: delete it.");
			//A new patient has none.
			Read(Standalone("5"+_number,birthdate:"19801310").Replace(_name,_name+"New"));
			Assert.AreEqual("1",Scalar("SELECT COUNT(*) FROM patient WHERE LName='"+_name+"New' AND Birthdate<'1880-01-01'"));
			Assert.AreEqual(DateTime.MinValue,FieldParser.DateTimeParse("202613011200"),"As every other date.");
		}
		#endregion Bug 43: impossible dates

		#region Bug 44: two patients
		///<summary>Bug 45 of docs/specs/api-patients.md: the other program sends the number as a mask. The stored one stays, and a whole one is taken as before.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void AMaskedNumber_NeverReplacesTheStoredOne(bool isOlderReader) {
			Enable(HL7InternalType.eCWStandalone);
			Patient patient=NewPatient(chartNumber:_number.ToString());
			Patient patientGuar=NewPatient("Guar",chartNumber:"6"+_number);
			DataCore.NonQ("UPDATE patient SET SSN='123456789' WHERE PatNum IN("+patient.PatNum+","+patientGuar.PatNum+")");
			foreach(string ssn in new[] { "xxx-xx-4321","XXXXX4321","***-**-4321","987654321" }) {
				string message=Standalone(_number.ToString(),address:ssn+" St",guarNumber:"6"+_number,guarName:"Guar^Jane",ssn:ssn);
				if(isOlderReader) {
					EcwADT.ProcessMessage(new MessageHL7(message),true,false);
				}
				else {
					Read(message);
				}
				Assert.AreEqual(ssn+" St",GetAddress(patient),"The rest is taken.");
				string expected=ssn=="987654321" ? ssn : "123456789";
				Assert.AreEqual(expected+" "+expected,Patients.GetPat(patient.PatNum).SSN+" "+Patients.GetPat(patientGuar.PatNum).SSN,ssn);
			}
		}

		[TestMethod]
		public void TwoPatientsWithTheNameAndBirthDate_TheMessageIsRefused() {
			Enable(HL7InternalType.eCWStandalone);
			Patient patientA=NewPatient();
			Patient patientB=NewPatient();
			AssertRefused(() => Read(Standalone(_number.ToString())),"PatNum "+patientA.PatNum+", "+patientB.PatNum,patientA,patientB);
			//The chart number, once a person entered it, decides.
			DataCore.NonQ("UPDATE patient SET ChartNumber='"+_number+"' WHERE PatNum="+patientB.PatNum);
			Read(Standalone(_number.ToString()));
			Assert.AreEqual("1 Old St, 2 New St",GetAddress(patientA)+", "+GetAddress(patientB));
		}

		[TestMethod]
		public void TwoPatientsWithTheNameAndBirthDate_AnotherProgramsNumberDecides() {
			Enable(HL7InternalType.HL7v2_6);
			Patient patientA=NewPatient();
			Patient patientB=NewPatient();
			AddOther(patientB,"Z"+_number);
			Read(Version26(other:"Z"+_number));
			Assert.AreEqual("1 Old St, 2 New St",GetAddress(patientA)+", "+GetAddress(patientB));
		}

		[TestMethod]
		public void TwoGuarantorsWithTheNameAndBirthDate_TheMessageIsRefusedWhole() {
			Enable(HL7InternalType.eCWStandalone);
			Patient patient=NewPatient("Child",chartNumber:_number.ToString());
			Patient patientA=NewPatient();
			Patient patientB=NewPatient();
			AssertRefused(() => Read(Standalone(_number.ToString(),guarNumber:"4"+_number,guarName:_name+"^Jane")),"guarantor",patient,patientA,patientB);
			//A new patient is not made either.
			AssertRefused(() => Read(Standalone("3"+_number,guarNumber:"4"+_number,guarName:_name+"^Jane").Replace("PID|1|3"+_number+"|||"+_name,"PID|1|3"+_number+"|||"+_name+"Baby")),"guarantor",patientA,patientB);
		}

		[TestMethod]
		public void ACloneAndItsOriginal_AreOnePatient() {
			Enable(HL7InternalType.eCWStandalone);
			Patient patient=NewPatient();
			Patient patientClone=Patients.CreateClone(patient);
			Read(Standalone(_number.ToString()));
			Assert.AreEqual("2 New St",GetAddress(patient));
			Assert.AreEqual(_number.ToString(),Patients.GetPat(patient.PatNum).ChartNumber);
			Assert.AreNotEqual("2 New St",GetAddress(patientClone));
		}
		#endregion Bug 44: two patients

		#region The older eClinicalWorks reader, and a summary of care
		private string Tight(string patNum,string birthdate="19800210") {
			return Standalone(patNum,birthdate).Replace("PID|1|"+patNum+"|||","PID|1|"+patNum+"||ACC"+_number+"|");
		}

		[TestMethod]
		public void OlderReader_MergedAndDeletedCharts_AndImpossibleBirthDates() {
			Patient patientOld=NewPatient();
			Patient patient=NewPatient("Into",chartNumber:"KEEP"+_number);
			Merge(patientOld,patient);
			EcwADT.ProcessMessage(new MessageHL7(Tight(patientOld.PatNum.ToString(),"19801310")),false,false);
			Assert.AreEqual("1 Old St, 2 New St",GetAddress(patientOld)+", "+GetAddress(patient));
			Assert.AreEqual(_birthdate+" KEEP"+_number,Patients.GetPat(patient.PatNum).Birthdate+" "+Patients.GetPat(patient.PatNum).ChartNumber);
			Assert.AreEqual(patient.PatNum.ToString(),Scalar("SELECT GROUP_CONCAT(DISTINCT PatNum) FROM patientrace WHERE PatNum IN("+patientOld.PatNum+","+patient.PatNum+")"));
			Patient patientDeleted=NewPatient("Deleted");
			SetStatus(patientDeleted,PatientStatus.Deleted);
			AssertRefused(() => EcwADT.ProcessMessage(new MessageHL7(Tight(patientDeleted.PatNum.ToString())),false,false),"was deleted",patientDeleted);
			string appointment=Msh("SIU^S12")+"\r"+Seg("SCH",(1,"1"),(2,_number.ToString()),(11,"^^1800^20260301090000^20260301093000"))+"\r"+Tight(patientDeleted.PatNum.ToString()).Split('\r')[2];
			AssertRefused(() => EcwSIU.ProcessMessage(new MessageHL7(appointment),false),"was deleted",patientDeleted);
			Assert.AreEqual("0",Scalar("SELECT COUNT(*) FROM appointment WHERE AptNum="+_number));
			appointment=appointment.Replace("|"+patientDeleted.PatNum+"|","|"+patientOld.PatNum+"|");
			EcwSIU.ProcessMessage(new MessageHL7(appointment),false);
			Assert.AreEqual(patient.PatNum.ToString(),Scalar("SELECT PatNum FROM appointment WHERE AptNum="+_number));
		}

		[TestMethod]
		public void OlderReader_TwoPatientsOrGuarantors_TheMessageIsRefused() {
			Patient patientA=NewPatient();
			Patient patientB=NewPatient();
			AssertRefused(() => EcwADT.ProcessMessage(new MessageHL7(Standalone(_number.ToString())),true,false),"PatNum "+patientA.PatNum+", "+patientB.PatNum,patientA,patientB);
			Patient patient=NewPatient("Child",chartNumber:"2"+_number);
			AssertRefused(() => EcwADT.ProcessMessage(new MessageHL7(Standalone("2"+_number,guarNumber:"4"+_number,guarName:_name+"^Jane")),true,false),"guarantor",patient,patientA,patientB);
			DataCore.NonQ("INSERT INTO patientlink (PatNumFrom,PatNumTo,LinkType) VALUES("+patientA.PatNum+","+patientB.PatNum+","+(int)PatientLinkType.Clone+")");
			EcwADT.ProcessMessage(new MessageHL7(Standalone(_number.ToString())),true,false);
			Assert.AreEqual("2 New St, 1 Old St",GetAddress(patientA)+", "+GetAddress(patientB),"A clone and its original.");
		}

		[TestMethod]
		public void ASummaryOfCare_OfTwoPatients_IsNobodysUntilAPersonAttachesIt() {
			XmlDocument xmlDocument=new XmlDocument();
			xmlDocument.LoadXml("<ClinicalDocument><patient><name><given>Jane</given><family>"+_name+"</family></name><birthTime value=\"19800210\"/></patient></ClinicalDocument>");
			Patient patient=NewPatient();
			Assert.AreEqual(patient.PatNum,EhrCCD.GetCCDpat(xmlDocument));
			Patient patientClone=Patients.CreateClone(patient);
			Assert.AreEqual(patient.PatNum,EhrCCD.GetCCDpat(xmlDocument));
			NewPatient();
			Assert.AreEqual(0,EhrCCD.GetCCDpat(xmlDocument));
		}
		#endregion The older eClinicalWorks reader, and a summary of care
	}
}
