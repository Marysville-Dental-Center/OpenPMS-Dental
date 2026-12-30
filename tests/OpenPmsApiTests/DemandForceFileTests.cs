// READS-LINKS (docs/port-notes/READS-LINKS.md): the file of the program link DemandForce is the same from the database and through the OpenPMS API. A trial against the service can't show it, because no program link
// is on there; so the answers are made here, page by page, from the same rows by the words of the operation's description (listPatientsForDemandForce). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ProgramLinks;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DemandForceFileTests {
		private const string PATH="/api/v1/patients/ForDemandForce";
		private const int PATIENTS_OF_PAGE=2;
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private AreaKit? _areaKit;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();
			}
			ScratchDb.Create(_dbName);
			foreach(string command in new[] {
				"DELETE FROM patient","DELETE FROM appointment","DELETE FROM procedurelog","DELETE FROM procedurecode",
				"INSERT INTO definition (DefNum,Category,ItemOrder,ItemName) VALUES (990901,2,90,'Unconfirmed'),(990902,2,91,'Sample confirmed')",
				"INSERT INTO procedurecode (CodeNum,ProcCode,Descript) VALUES (911,'Z0001','Sample one'),(912,'Z0002','Sample two')",
				//901 has everything; 902 no birth date, first name or gender; 903 is inactive and has only what the file leaves out; 904 is deleted; 905 has nothing
				"INSERT INTO patient (PatNum,ChartNumber,LName,FName,Gender,Birthdate,Address,City,State,Zip,Email,PatStatus) VALUES "
					+"(901,'C1','Sample & \"Sons\" <Élan>','Zoe',1,'1980-02-10','1 Main St','Sampleville','CA','90001','zoe@example.com',0),(902,'','Sampleton','',2,'0001-01-01','','','','','',0),"
					+"(903,'','Sampleton','Bob',0,'2020-02-29','','','','','',2),(904,'','Deleted','Ann',1,'1980-01-01','','','','','',4),(905,'','Sampleton','Cy',0,'1975-05-05','','','','','',0)",
				"INSERT INTO appointment (AptNum,PatNum,AptStatus,AptDateTime,Confirmed,Pattern,ProcDescript) VALUES "
					//in the order of their numbers the times stand the other way round, and two have the same
					+"(901,901,1,CURDATE() + INTERVAL 5 DAY + INTERVAL 9 HOUR,990901,'/XXXX/',''),(902,901,2,CURDATE() + INTERVAL 8 HOUR,990902,'/XX/',''),(903,901,1,CURDATE() + INTERVAL 23 HOUR,0,'X',''),"
					+"(905,901,1,CURDATE() + INTERVAL 5 DAY + INTERVAL 9 HOUR,999999,'XX',''),"
					//the last day of the file, and the first after it
					+"(906,902,1,CURDATE() + INTERVAL 210 DAY + INTERVAL 1439 MINUTE,990901,'/X/',''),(907,902,1,CURDATE() + INTERVAL 211 DAY,990901,'/X/',''),"
					//yesterday, broken today, unscheduled, planned
					+"(908,903,2,CURDATE() - INTERVAL 1 DAY + INTERVAL 10 HOUR,990901,'/X/',''),(909,903,5,CURDATE() + INTERVAL 11 HOUR,990901,'/X/',''),(910,903,3,'0001-01-01',990901,'/X/',''),"
					+"(911,903,6,'0001-01-01',990901,'/X/',''),(912,904,1,CURDATE() + INTERVAL 3 DAY,990901,'/X/','')",
				"INSERT INTO procedurelog (ProcNum,PatNum,AptNum,CodeNum,ProcStatus,ProcDate) VALUES (903,901,901,911,1,CURDATE()),(901,901,901,912,1,CURDATE()),(902,901,901,999999,1,CURDATE()),(904,901,902,911,2,CURDATE())",
			}) {
				DataCore.NonQ(command);
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
			}
			Prefs.ClearCache();
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ScratchDb.Connect(_dbName);
			ListsStandIn.KeepCaches();
			ListsStandIn.ClearCaches();
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Utc,true);//a time of an answer is the time shown
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			PracticeClock.FuncGetPracticeTimeOverride=null;
			ListsStandIn.SwitchOff();
			_areaKit?.Dispose();
		}

		///<summary>By the description: every patient who isn't deleted, by PatNum; the latest time of an appointment up to the end of today, whatever its status, null without one; the appointments Scheduled or Complete
		///from today to 210 days after it, by time, then by number; the codes of their procedures by ProcNum.</summary>
		private static List<JsonNode> MakeItems() {
			JsonNode? ToTime(DateTime dateTime) => dateTime.Year<1880 ? null : (JsonNode?)dateTime.ToString("yyyy-MM-ddTHH:mm:ssZ",CultureInfo.InvariantCulture);
			List<Appointment> listAppointments=OpenPmsDentalBusiness.Crud.AppointmentCrud.SelectMany("SELECT * FROM appointment");
			List<Procedure> listProcedures=OpenPmsDentalBusiness.Crud.ProcedureCrud.SelectMany("SELECT * FROM procedurelog");
			return OpenPmsDentalBusiness.Crud.PatientCrud.SelectMany("SELECT * FROM patient").Where(x => x.PatStatus!=PatientStatus.Deleted).OrderBy(x => x.PatNum).Select(patient => {
				List<Appointment> listOfPatient=listAppointments.FindAll(x => x.PatNum==patient.PatNum);
				IEnumerable<Appointment> appointmentsShown=listOfPatient.Where(x => (x.AptStatus==ApptStatus.Scheduled || x.AptStatus==ApptStatus.Complete) && x.AptDateTime>=DateTime.Today && x.AptDateTime<DateTime.Today.AddDays(211))
					.OrderBy(x => x.AptDateTime).ThenBy(x => x.AptNum);
				return (JsonNode)new JsonObject { ["PatNum"]=patient.PatNum,["ChartNumber"]=patient.ChartNumber,["LName"]=patient.LName,["FName"]=patient.FName,["Gender"]=patient.Gender.ToString(),
					["Birthdate"]=patient.Birthdate.Year<1880 ? null : patient.Birthdate.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),["Address"]=patient.Address,["City"]=patient.City,["State"]=patient.State,
					["Zip"]=patient.Zip,["Email"]=patient.Email,["LastVisit"]=ToTime(listOfPatient.Where(x => x.AptDateTime<DateTime.Today.AddDays(1)).Select(x => x.AptDateTime).DefaultIfEmpty(DateTime.MinValue).Max()),
					["Appointments"]=new JsonArray(appointmentsShown.Select(x => (JsonNode?)new JsonObject { ["AptNum"]=x.AptNum,["AptStatus"]=x.AptStatus.ToString(),["Confirmed"]=x.Confirmed==0 ? (long?)null : x.Confirmed,
						["AptDateTime"]=ToTime(x.AptDateTime),["Pattern"]=x.Pattern,
						["CodeNums"]=new JsonArray(listProcedures.Where(y => y.AptNum==x.AptNum).OrderBy(y => y.ProcNum).Select(y => (JsonNode?)y.CodeNum).ToArray()) }).ToArray()) };
			}).ToList();
		}

		private static FakeRawAnswer AnswerPage(List<JsonNode> listItems,string query) {
			int start=query=="" ? 0 : int.Parse(query.Substring("?Cursor=p".Length),CultureInfo.InvariantCulture);
			JsonObject jsonObject=new JsonObject { ["Items"]=new JsonArray(listItems.Skip(start).Take(PATIENTS_OF_PAGE).Select(x => (JsonNode?)x.DeepClone()).ToArray()),
				["NextCursor"]=start+PATIENTS_OF_PAGE<listItems.Count ? "p"+(start+PATIENTS_OF_PAGE) : null };
			return new FakeRawAnswer { Status=200,ContentType="application/json",Body=Encoding.UTF8.GetBytes(jsonObject.ToJsonString()),DictHeaders={ ["Openpms-As-Of"]="s1.1" } };
		}

		///<summary>Late in the evening: the appointments of today are in the file, also those that are over.</summary>
		[TestMethod]
		public void TheFile_FromTheDatabase_AndThroughTheApi_IsTheSame() {
			DateTime dateTimeNow=DateTime.Today.AddHours(23.5);
			string Make() => DemandForceExport.MakeFile("synthetic","26.2",dateTimeNow,x => { });
			string textDatabase=Make();
			_areaKit=new AreaKit(ApiArea.Patients);
			ApiRouting.FuncIsReadRoutedOverride=x => x!=ApiArea.ReferenceData;//names and codes come from the lists in memory on both ways
			List<JsonNode> listItems=MakeItems();
			List<string> listQueries=new List<string>();
			_areaKit.Server.FuncRaw=x => {
				if(!x.PathAndQuery.StartsWith(PATH,StringComparison.Ordinal)) {
					return null;
				}
				listQueries.Add(x.PathAndQuery.Substring(PATH.Length));
				return AnswerPage(listItems,listQueries.Last());
			};
			string textApi=Make();
			Assert.AreEqual("|?Cursor=p2",string.Join("|",listQueries));
			Assert.AreEqual(textDatabase,textApi);
			//What is in it, so that both are not wrong alike
			List<XElement> listCustomers=XDocument.Parse(textApi).Descendants("Customer").ToList();
			Assert.AreEqual("901: 902 903 901 905|902: 906|903: |905: ",string.Join("|",listCustomers.Select(x => x.Attribute("id")!.Value+": "+string.Join(" ",x.Elements("Appointment").Select(y => y.Attribute("id")!.Value)))));
			Assert.AreEqual("Sample & \"Sons\" <Élan>",listCustomers[0].Element("Demographics")!.Attribute("lastName")!.Value);
			Assert.AreEqual("1 1 0 1",string.Join(" ",listCustomers[0].Elements("Appointment").Select(x => x.Attribute("confirmed")!.Value)));
			Assert.AreEqual("Z0002, Z0001",listCustomers[0].Elements("Appointment").ElementAt(2).Attribute("code")!.Value,"By the numbers of the procedures, without the one whose code is gone.");
			//The practice's zone is UTC here, and this computer's is another one mostly: the practice's counts.
			string ToText(DateTime dateTime) => (dateTime.Year<1880 ? dateTime.ToUniversalTime() : DateTime.SpecifyKind(dateTime,DateTimeKind.Utc)).ToString("yyyy-MM-ddTHH:mm:ss.fffK",CultureInfo.InvariantCulture);
			Assert.AreEqual(string.Join("|",new[] { DateTime.Today.AddHours(23),DateTime.MinValue,DateTime.Today.AddHours(11),DateTime.MinValue }.Select(ToText)),string.Join("|",listCustomers.Select(x => x.Attribute("lastVisit")!.Value)),
				"The last visit: the latest of today, also a broken one, and none.");
			Assert.IsNull(listCustomers[1].Element("Demographics")!.Attribute("birthday"));
		}
	}
}
