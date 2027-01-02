// The cases of the comparison set of HL7 messages (Hl7SetDbTests.cs). PatNums and the like are those of docs/specs/hl7/records.sql. Synthetic data only: fictional people, 555-01xx phones, example.com addresses.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using OpenPmsDentalBusiness.HL7;

namespace BPROCTests {
	public partial class Hl7SetDbTests {
		private const string ECW_OLDER="EcwOlder";
		private const string ECW_FULL="eCWFull";
		private const string ECW_TIGHT="eCWTight";
		private const string ECW_STANDALONE="eCWStandalone";
		private const string CENTRICITY="Centricity";
		private const string V26="HL7v2_6";
		///<summary>The control number of the message that an answer answers.</summary>
		private const string CONTROL_RECEIVED="MSG0001";
		private const string PDF="JVBERi0xLjQKJSVFT0YK";
		private static readonly long[] _arrayProcNumsAll={ 90701,90702,90703,90704,90705,90706,90707 };

		private sealed class OutCase {
			public string Name="";
			public string Definition="";
			public Dictionary<string,string> Settings=new Dictionary<string,string>();
			public int[] Bugs=new int[0];
			public string Call="";
			public string Event="";
			public long PatNum;
			public long AptNum;
			public long[] ProcNums=new long[0];
			public string PdfDescription="";
			public string Pdf="";
			public bool IsAccepted;
		}

		private sealed class InCase {
			public string Name="";
			public string Definition="";
			public string Reader="Process";
			public int[] Bugs=new int[0];
			public string[] Segments=new string[0];
		}

		#region Outgoing
		private static IEnumerable<OutCase> GetOutCases() {
			yield return new OutCase { Name="eCWTight charges",Definition=ECW_TIGHT,Call="DFT",Event="P03",PatNum=90501,AptNum=90601,ProcNums=_arrayProcNumsAll,PdfDescription="progressnotes",Pdf=PDF };
			foreach(string definition in new[] { ECW_FULL,ECW_OLDER }) {
				yield return new OutCase { Name=definition+" charges",Definition=definition,Call="DFT",Event="P03",PatNum=90501,AptNum=90601,ProcNums=_arrayProcNumsAll,PdfDescription="progressnotes",Pdf=PDF };
				yield return new OutCase { Name=definition+" notes alone",Definition=definition,Call="DFT",Event="P03",PatNum=90501,AptNum=90601,PdfDescription="progressnotes",Pdf=PDF };
				yield return new OutCase { Name=definition+" treatment plan of a child",Definition=definition,Call="DFT",Event="P03",PatNum=90503,AptNum=90601,PdfDescription="treatment",Pdf=PDF };
				yield return new OutCase { Name=definition+" quadrants as tooth numbers",Definition=definition,Settings=new Dictionary<string,string> { ["IsQuadAsToothNum"]="1" },
					Call="DFT",Event="P03",PatNum=90501,AptNum=90601,ProcNums=new long[] { 90703,90705,90702 },PdfDescription="progressnotes",Pdf=PDF };
			}
			yield return new OutCase { Name="eCWFull long codes",Definition=ECW_FULL,Settings=new Dictionary<string,string> { ["HasLongDCodes"]="1" },
				Call="DFT",Event="P03",PatNum=90501,AptNum=90601,ProcNums=new long[] { 90707 },PdfDescription="progressnotes",Pdf=PDF };
			yield return new OutCase { Name="eCWFull a patient with almost nothing",Definition=ECW_FULL,Bugs=new[] { 49 },Call="DFT",Event="P03",PatNum=90504,AptNum=90602,PdfDescription="progressnotes",Pdf=PDF };
			yield return new OutCase { Name="eCWFull received",Definition=ECW_FULL,Call="ACK",Event="A04",IsAccepted=true };
			yield return new OutCase { Name="eCWTight refused",Definition=ECW_TIGHT,Call="ACK",Event="S12" };
			yield return new OutCase { Name="Centricity charges",Definition=CENTRICITY,Settings=new Dictionary<string,string> { ["Description"]="Example system" },Bugs=new[] { 11 },Call="DFT",Event="P03",PatNum=90501,AptNum=90601,ProcNums=_arrayProcNumsAll,PdfDescription="treatment",Pdf="PDF Segment" };
			yield return new OutCase { Name="Centricity one charge",Definition=CENTRICITY,Bugs=new[] { 11 },Settings=new Dictionary<string,string> { ["Description"]="Example system" },
				Call="DFT",Event="P03",PatNum=90502,AptNum=90603,ProcNums=new long[] { 90709 },PdfDescription="treatment",Pdf="PDF Segment" };
			yield return new OutCase { Name="v2.6 new patient",Definition=V26,Bugs=new[] { 18,48 },Call="ADT",Event="A04",PatNum=90501 };
			yield return new OutCase { Name="v2.6 changed child with two plans",Definition=V26,Bugs=new[] { 18 },Call="ADT",Event="A08",PatNum=90503 };
			yield return new OutCase { Name="v2.6 new patient with almost nothing",Definition=V26,Bugs=new[] { 49 },Call="ADT",Event="A04",PatNum=90504 };
			yield return new OutCase { Name="v2.6 separators in names",Definition=V26,Bugs=new[] { 5 },Call="ADT",Event="A08",PatNum=90509 };
			foreach(string eventType in new[] { "S12","S13","S14","S15","S17" }) {
				yield return new OutCase { Name="v2.6 appointment "+eventType,Definition=V26,Bugs=new[] { 18,48 },Call="SIU",Event=eventType,PatNum=90501,AptNum=90601 };
			}
			yield return new OutCase { Name="v2.6 appointment with almost nothing",Definition=V26,Bugs=new[] { 49 },Call="SIU",Event="S12",PatNum=90504,AptNum=90602 };
			yield return new OutCase { Name="v2.6 appointment complete",Definition=V26,Call="SIU",Event="S14",PatNum=90502,AptNum=90603 };
			yield return new OutCase { Name="v2.6 charges",Definition=V26,Bugs=new[] { 11,18,48 },Call="DFT",Event="P03",PatNum=90501,AptNum=90601,ProcNums=_arrayProcNumsAll,PdfDescription="treatment",Pdf="PDF Segment" };
			yield return new OutCase { Name="v2.6 charge without an appointment",Definition=V26,Bugs=new[] { 11,18,48 },Call="DFT",Event="P03",PatNum=90501,ProcNums=new long[] { 90708 },PdfDescription="treatment",Pdf="PDF Segment" };
			yield return new OutCase { Name="v2.6 received",Definition=V26,Call="ACK",Event="A04",IsAccepted=true };
			yield return new OutCase { Name="v2.6 refused",Definition=V26,Call="ACK",Event="S03" };
			yield return new OutCase { Name="v2.6 request done",Definition=V26,Bugs=new[] { 18,48 },Call="SRR",Event="S03",PatNum=90501,AptNum=90601,IsAccepted=true };
			yield return new OutCase { Name="v2.6 request refused",Definition=V26,Bugs=new[] { 49 },Call="SRR",Event="S04",PatNum=90504,AptNum=90602 };
		}
		#endregion Outgoing

		#region Incoming
		private static string Msh(string type) {
			return @"MSH|^~\&|OTHER||OPENPMS||20260301080000||"+type+"|MSG0001|P|2.3";
		}

		private static string Msh26(string type) {
			return @"MSH|^~\&|OTHER||OPENPMS||20260301080000||"+type+"|MSG0001|P|2.6";
		}

		private static string EcwPid(string patNum,string chart,string name,string birthdate="19800210",string address="2 New St^Unit 3^Salem^OR^97302",string phone="5035550111") {
			return "PID|1|"+patNum+"||"+chart+"|"+name+"||"+birthdate+"|Female||White|"+address+"||"+phone+"|5035550112||Married|||900552222|||Standard";
		}

		private static string EcwGt1(string number,string name,string birthdate="19800210") {
			return "GT1|1|"+number+"|"+name+"||2 New St^Unit 3^Salem^OR^97302|5035550111|5035550112|"+birthdate+"|Female|||900552222";
		}

		private static IEnumerable<InCase> GetInCases() {
			yield return new InCase { Name="eCWTight new patient, new guarantor",Definition=ECW_TIGHT,
				Segments=new[] { Msh("ADT^A04"),"EVN|A04|20260301080000||",EcwPid("91001","A91","Newman^Nora^N"),"PV1|1|","IN1|1|",EcwGt1("91002","Newman^Greta^G","19550607") } };
			yield return new InCase { Name="eCWTight appointment changed",Definition=ECW_TIGHT,
				Segments=new[] { Msh("SIU^S14"),"SCH|1|90601|||||Bring the X-rays||||^^3600^20260402090000^20260402100000",EcwPid("90501","A501","Example^Jane^Q^^Ms"),"PV1|||||||E102^Baker^Thomas^||||||||||||90601" } };
			foreach((string definition,string reader) in new[] { (ECW_FULL,"Process"),(ECW_OLDER,"Adt") }) {
				yield return new InCase { Name=definition+" new patient, new guarantor",Definition=definition,Reader=reader,
					Segments=new[] { Msh("ADT^A04"),"EVN|A04|20260301080000||",EcwPid("91001","A91","Newman^Nora^N"),"PV1|1|","IN1|1|",EcwGt1("91002","Newman^Greta^G","19550607") } };
				yield return new InCase { Name=definition+" a patient who is there",Definition=definition,Reader=reader,
					Segments=new[] { Msh("ADT^A08"),"EVN|A08|20260301080000||",EcwPid("90501","A501","Example^Janet^R^^Ms"),"PV1|1|","IN1|1|",EcwGt1("90501","Example^Janet^R^^Ms") } };
				yield return new InCase { Name=definition+" fields left empty",Definition=definition,Reader=reader,Bugs=new[] { 4 },
					Segments=new[] { Msh("ADT^A08"),"EVN|A08|20260301080000||","PID|1|90501||A501|Example^Jane^||||||||||||||||","PV1|1|","IN1|1|","GT1|1|90501|Example^Jane^||||||||" } };
				yield return new InCase { Name=definition+" no last name",Definition=definition,Reader=reader,Bugs=new[] { 2 },
					Segments=new[] { Msh("ADT^A04"),"EVN|A04|20260301080000||",EcwPid("91003","A93","^Nora^"),"PV1|1|","IN1|1|",EcwGt1("91003","^Nora^") } };
				yield return new InCase { Name=definition+" the number of a merged chart",Definition=definition,Reader=reader,
					Segments=new[] { Msh("ADT^A08"),"EVN|A08|20260301080000||",EcwPid("90506","A506","Example^Jane^Q^^Ms"),"PV1|1|","IN1|1|",EcwGt1("90506","Example^Jane^Q^^Ms") } };
				yield return new InCase { Name=definition+" the number of a deleted chart",Definition=definition,Reader=reader,
					Segments=new[] { Msh("ADT^A08"),"EVN|A08|20260301080000||",EcwPid("90505","A505","Gone^Dale^","19700115"),"PV1|1|","IN1|1|",EcwGt1("90505","Gone^Dale^","19700115") } };
			}
			foreach((string definition,string reader) in new[] { (ECW_FULL,"Process"),(ECW_OLDER,"Siu") }) {
				yield return new InCase { Name=definition+" appointment of a new patient, with a new provider",Definition=definition,Reader=reader,
					Segments=new[] { Msh("SIU^S12"),"SCH|1|91101|||||Checkup||||^^2400^20260401100000^20260401104000",EcwPid("91004","A94","Newman^Otto^"),"PV1|1|","AIG|1||E900^Dole, Mary K||||" } };
				yield return new InCase { Name=definition+" appointment changed",Definition=definition,Reader=reader,
					Segments=new[] { Msh("SIU^S14"),"SCH|1|90601|||||Bring the X-rays||||^^3600^20260402090000^20260402100000",EcwPid("90501","A501","Example^Jane^Q^^Ms"),"PV1|||||||E102^Baker^Thomas^||||||||||||90601" } };
				yield return new InCase { Name=definition+" appointment cancelled, without a time",Definition=definition,Reader=reader,
					Segments=new[] { Msh("SIU^S15"),"SCH|1|90601|||||Cancelled by phone||||",EcwPid("90501","A501","Example^Jane^Q^^Ms"),"PV1|1|" } };
				yield return new InCase { Name=definition+" a new appointment without a time",Definition=definition,Reader=reader,
					Segments=new[] { Msh("SIU^S12"),"SCH|1|91102|||||Checkup||||",EcwPid("90501","A501","Example^Jane^Q^^Ms"),"PV1|1|" } };
				yield return new InCase { Name=definition+" the appointment of somebody else",Definition=definition,Reader=reader,
					Segments=new[] { Msh("SIU^S14"),"SCH|1|90602|||||Checkup||||^^1200^20260402090000^20260402092000",EcwPid("90501","A501","Example^Jane^Q^^Ms"),"PV1|1|" } };
			}
			yield return new InCase { Name="eCWFull another segment before the appointment's",Definition=ECW_FULL,Bugs=new[] { 9 },
				Segments=new[] { Msh("SIU^S14"),"EVN|S14|20260301080000||","SCH|1|90601|||||Later||||^^1200^20260402090000^20260402092000",EcwPid("90501","A501","Example^Jane^Q^^Ms"),"PV1|1|" } };
			foreach((string definition,string reader) in new[] { (ECW_STANDALONE,"Process"),(ECW_OLDER,"AdtStandalone") }) {
				int[] arrayBugs=definition==ECW_OLDER ? new[] { 12 } : new int[0];
				yield return new InCase { Name=definition+" standalone: by chart number",Definition=definition,Reader=reader,
					Segments=new[] { Msh("ADT^A08"),"EVN|A08|20260301080000||",EcwPid("502","","Example^Bob^R","19780704"),"PV1|1|","IN1|1|",EcwGt1("502","Example^Bob^R","19780704") } };
				yield return new InCase { Name=definition+" standalone: by name and birth date",Definition=definition,Reader=reader,Bugs=arrayBugs,
					Segments=new[] { Msh("ADT^A08"),"EVN|A08|20260301080000||",EcwPid("9077","","Example^Jane^Q^^Ms"),"PV1|1|","IN1|1|",EcwGt1("9077","Example^Jane^Q^^Ms") } };
				yield return new InCase { Name=definition+" standalone: new patient, new guarantor",Definition=definition,Reader=reader,
					Segments=new[] { Msh("ADT^A04"),"EVN|A04|20260301080000||",EcwPid("9091","","Newman^Nora^N"),"PV1|1|","IN1|1|",EcwGt1("9092","Newman^Greta^G","19550607") } };
				yield return new InCase { Name=definition+" standalone: two patients of one name",Definition=definition,Reader=reader,
					Segments=new[] { Msh("ADT^A08"),"EVN|A08|20260301080000||",EcwPid("9099","","Twin^Lee^","19900505"),"PV1|1|","IN1|1|",EcwGt1("9099","Twin^Lee^","19900505") } };
				yield return new InCase { Name=definition+" standalone: a number with a letter",Definition=definition,Reader=reader,
					Segments=new[] { Msh("ADT^A08"),"EVN|A08|20260301080000||",EcwPid("A501","","Example^Jane^Q^^Ms"),"PV1|1|","IN1|1|",EcwGt1("A501","Example^Jane^Q^^Ms") } };
			}
			foreach(InCase inCase in GetInCasesV26()) {
				inCase.Definition=V26;
				inCase.Name="v2.6 "+inCase.Name;
				yield return inCase;
			}
		}

		///<summary>An identifier with its check digit: of this practice's patient (root 1.2.3.4.2), or of another program's.</summary>
		private static string Id(string number,string root) {
			return number+"^"+MessageParser.M11CheckDigit(number)+"^M11^&"+root+"&HL7^PI";
		}

		private static string Pid(string patNum,string ids,string name="Example^Jane^Q^^Ms",string birthdate="19800210",string phones="^PRN^PH^^^503^5550121",string chartNumber="A501") {
			return "PID|1|"+patNum+"|"+ids+"|"+chartNumber+"|"+name+"||"+birthdate+"|F||2106-3^White^CDCREC~2186-5^Not Hispanic^CDCREC|3 Newer St^Apt 9^Albany^OR^97321^^^^^^^^^^^^^^^Gate code\\.br\\on the left||"+phones
				+"|^WPN^PH^^^503^5550122||M|||900553333";
		}

		private static IEnumerable<InCase> GetInCasesV26() {
			const string PV1="PV1|1|11|South Clinic^Room Two^^&Example Dental^^C||||1.2.3.4.3.90103^Cole^Ann^^DDS^DrCole||||Example Elementary^^^^^S|||||||3";
			const string PV1_EMPTY="PV1|1|||||||||||||||||2";//the urgency alone: left out it is set to unknown (bug 4)
			string ours=Id("90501","1.2.3.4.2");
			string pid=Pid("90501",ours);
			#region Patients
			yield return new InCase { Name="patient with everything",Segments=new[] { Msh26("ADT^A08^ADT_A01"),"EVN||20260301080000",
				Pid("90501",ours+"~"+Id("4455","9.8.5.2"),phones:"^PRN^PH^^^503^5550121~^PRN^CP^^^503^5550123~^PRN^Internet^jane.new@example.com"),PV1,
				"GT1|1|"+Id("90502","1.2.3.4.2")+"|Example^Robert^T^^Mr||3 Newer St^Apt 9^Albany^OR^97321|^PRN^PH^^^503^5550121~^PRN^Internet^robert.new@example.com|^WPN^PH^^^503^5550124|19780704|M|||900554444" } };
			yield return new InCase { Name="new patient",Segments=new[] { Msh26("ADT^A04^ADT_A01"),"EVN||20260301080000",Pid("",Id("8899","9.8.5.2"),"Newman^Nora^N^^Ms","19910305",chartNumber:""),PV1 } };
			yield return new InCase { Name="found by another program's number",Bugs=new[] { 4 },Segments=new[] { Msh26("ADT^A08^ADT_A01"),"EVN||20260301080000",Pid("","7684^^^&9.8.7.2&HL7^PI","Example^Jeanne^Q^^Ms","19800211",chartNumber:""),PV1_EMPTY } };
			yield return new InCase { Name="a wrong check digit counts for nothing",Segments=new[] { Msh26("ADT^A04^ADT_A01"),"EVN||20260301080000",
				Pid("","90501^"+((MessageParser.M11CheckDigit("90501")+1)%10)+"^M11^&1.2.3.4.2&HL7^PI","Newman^Nils^","19920406",chartNumber:""),PV1_EMPTY } };
			yield return new InCase { Name="e-mail address of another patient",Segments=new[] { Msh26("ADT^A08^ADT_A01"),"EVN||20260301080000",Pid("90501",ours,phones:"^PRN^Internet^robert@example.com"),PV1_EMPTY } };
			yield return new InCase { Name="two patients of one name",Segments=new[] { Msh26("ADT^A08^ADT_A01"),"EVN||20260301080000",Pid("","","Twin^Lee^","19900505",chartNumber:""),PV1_EMPTY } };
			yield return new InCase { Name="a birth date that does not exist",Segments=new[] { Msh26("ADT^A08^ADT_A01"),"EVN||20260301080000",Pid("90501",ours,birthdate:"19801340"),PV1_EMPTY } };
			yield return new InCase { Name="fields left empty",Bugs=new[] { 4 },Segments=new[] { Msh26("ADT^A08^ADT_A01"),"EVN||20260301080000","PID|1|90501|||Example^Jane^Q||||||||||||||",PV1_EMPTY } };
			yield return new InCase { Name="escaped characters in a name",Bugs=new[] { 5 },Segments=new[] { Msh26("ADT^A08^ADT_A01"),"EVN||20260301080000",Pid("90501",ours,@"Example \T\ Sons^Jane^Q^^Ms"),PV1_EMPTY } };
			yield return new InCase { Name="no patient segment",Segments=new[] { Msh26("ADT^A08^ADT_A01"),"EVN||20260301080000",PV1_EMPTY } };
			yield return new InCase { Name="no message of this kind",Segments=new[] { Msh26("ORM^O01"),pid } };
			#endregion Patients
			#region Health
			yield return new InCase { Name="medications and allergies",Bugs=new[] { 3 },Segments=new[] { Msh26("ADT^A08^ADT_A01"),"EVN||20260301080000",pid,PV1_EMPTY,
				"OBX|1|CE|1001^Examplicillin^RXNORM","OBX|2|CE|9999^Unknown^RXNORM","OBX|3|CE|1002^Sampleprofen^NDC",
				"AL1|1|DA|1001^Examplicillin^RXNORM","AL1|2|FA|1001^Examplicillin^RXNORM","AL1|3|DA|1002^Sampleprofen^RXNORM" } };
			yield return new InCase { Name="problem new, and one that is there already",Segments=new[] { Msh26("PPR^PC1^PPR_PC1"),pid,PV1_EMPTY,"PRB|AD|20260301080000|222000^^SNM|P-2^^9.8.7.9|||20240115||20250630" } };
			yield return new InCase { Name="problem known by its number",Segments=new[] { Msh26("PPR^PC1^PPR_PC1"),pid,PV1_EMPTY,"PRB|UP|20260301080000|111000^^SNM|P-1^^9.8.7.9|||20190202||20200303" } };
			yield return new InCase { Name="problems that are not taken",Bugs=new[] { 3 },Segments=new[] { Msh26("PPR^PC1^PPR_PC1"),pid,PV1_EMPTY,"PRB|DE|20260301080000|111000^^SNM|P-3^^9.8.7.9|||20240115",
				"PRB|AD|20260301080000|333000^^SNM|P-4^^9.8.7.9|||20240115","PRB|AD|20260301080000|111000^^I10|P-5^^9.8.7.9|||20240115","PRB|AD|20260301080000|111000^^SNM||||20240115","PRB|AD|20260301080000|111000^^SNM|7684^^9.8.7.2|||20240115" } };
			#endregion Health
			#region Procedures
			yield return new InCase { Name="procedures of each treatment area",Segments=new[] { Msh26("ADT^A08^ADT_A01"),"EVN||20260301080000",pid,PV1_EMPTY,
				"PR1|1||D0120^^CD2^^^^2014|An exam\\.br\\with two lines|20260110|C|||||||||||||Q-1^^9.8.7.8",
				"PR1|2||D2392^^CD2^^^^2014||20260110|TP||||||||||3&OM|||Q-2^^9.8.7.8",
				"PR1|3||D2740^^CD2^^^^2014||20260110|EO||||||||||14",
				"PR1|4||D4341^^CD2^^^^2014||20260110|TP||||||||||&UL",
				"PR1|5||D5110^^CD2^^^^2014||20260110|EC||||||||||&U",
				"PR1|6||D5213^^CD2^^^^2014||20260110|||||||||||2,3,4",
				"PR1|7||T2740LAB^^CD2^^^^2014||20260110|TP||||||||||&2",
				"PR1|8||D7140^^CD2^^^^2014||20260111|C||||||||||T" } };
			yield return new InCase { Name="a procedure of a patient without insurance",Segments=new[] { Msh26("ADT^A08^ADT_A01"),"EVN||20260301080000",
				Pid("90504",Id("90504","1.2.3.4.2"),"Sparse^Pat^","20000101",chartNumber:""),PV1_EMPTY,"PR1|1||D7140^^CD2^^^^2014||20260111|C||||||||||30" } };
			yield return new InCase { Name="procedures that are not taken",Bugs=new[] { 3 },Segments=new[] { Msh26("ADT^A08^ADT_A01"),"EVN||20260301080000",pid,PV1_EMPTY,
				"PR1|1||D9999X^^CD2^^^^2014||20260110|TP","PR1|2||D0120^^C4^^^^2014||20260110|TP","PR1|3||D2392^^CD2^^^^2014||20260110|TP||||||||||99&O","PR1|4||D2392^^CD2^^^^2014||20260110|TP||||||||||3",
				"PR1|5||D4341^^CD2^^^^2014||20260110|TP||||||||||&XX","PR1|6||D5110^^CD2^^^^2014||20260110|TP||||||||||&L2","PR1|7||T2740LAB^^CD2^^^^2014||20260110|TP||||||||||&9",
				"PR1|8||D5213^^CD2^^^^2014||20260110|TP||||||||||A,B","PR1|9||D0120^^CD2^^^^2014||20990101|C","PR1|10||D0120^^CD2^^^^2014||20260110|TP|||||||||||||7684^^9.8.7.2" } };
			yield return new InCase { Name="a code of a later year",Bugs=new[] { 11 },Segments=new[] { Msh26("ADT^A08^ADT_A01"),"EVN||20260301080000",pid,PV1_EMPTY,"PR1|1||D0120^^CD2^^^^2026||20260110|TP" } };
			#endregion Procedures
			#region Requests about an appointment
			yield return new InCase { Name="request: note, providers, clinic, confirmed",Bugs=new[] { 18,48 },Segments=new[] { Msh26("SRM^S03^SRM_S01"),"ARQ|X-1^^9.8.7.6|90601^^1.2.3.4.6^HL7","NTE|1||Please call\\.br\\before","NTE|2||Second note",pid,PV1,
				"AIG|1||1.2.3.4.3.90103^Cole, Ann^^DrCole|D||||||||||^Example Confirmed","AIL|1||South Clinic^Room Two^^Example Dental^^C|||||||||^ExConf","AIP|1||1.2.3.4.3.90102^Baker^Tom^^RDH^HygBaker|H||||||||^ExConf" } };
			yield return new InCase { Name="request: cancel",Bugs=new[] { 18,48 },Segments=new[] { Msh26("SRM^S04^SRM_S01"),"ARQ|X-2^^9.8.7.6|90601^^1.2.3.4.6^HL7",pid } };
			yield return new InCase { Name="request: an appointment that is not there",Bugs=new[] { 13 },Segments=new[] { Msh26("SRM^S03^SRM_S01"),"ARQ|X-3^^9.8.7.6|91999^^1.2.3.4.6^HL7",pid } };
			yield return new InCase { Name="request: the appointment of somebody else",Bugs=new[] { 18,48,50 },Segments=new[] { Msh26("SRM^S03^SRM_S01"),"ARQ|X-4^^9.8.7.6|90602^^1.2.3.4.6^HL7",pid } };
			yield return new InCase { Name="request: a patient who is not there",Bugs=new[] { 13 },Segments=new[] { Msh26("SRM^S03^SRM_S01"),"ARQ|X-5^^9.8.7.6|90601^^1.2.3.4.6^HL7",Pid("","","Nobody^Here^","19600101",chartNumber:"") } };
			#endregion Requests about an appointment
		}
		#endregion Incoming
	}
}
