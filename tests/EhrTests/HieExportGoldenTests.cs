// The reference summary of care for the OpenPMS API's port of the HIE export (OS-DATA, docs/port-notes/OS-DATA.md): a scratch database made from
// db/init/new-database.sql and tests\EhrTests\Golden\Generated-SummaryOfCare.seed.sql only (plain SQL the API's service runs on its own scratch
// database), the patient's summary of care as the HIE export makes it (EhrCCD.GenerateSummaryOfCare without validation), made stable and
// compared byte for byte with tests\EhrTests\Golden\Generated-SummaryOfCare.xml. The seed's comments say what each row covers; the tests below
// also pin the row orders the seed describes, and the patient whose name XML cannot hold. The scratch database's name starts with ehr3_ (as
// CdaGeneratedCcdTests', whose stale clean-up drops leftovers) and is dropped at the end; without the server the tests are inconclusive.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;

namespace EhrTests {
	[TestClass]
	public partial class HieExportGoldenTests {
		public const string SEED=@"tests\EhrTests\Golden\Generated-SummaryOfCare.seed.sql";
		public const string GOLDEN="Generated-SummaryOfCare.xml";
		private const long PAT_NUM=1;
		private const long PAT_NUM_CONTROL=2;
		private static readonly string _dbName=CdaGeneratedCcdTests.PREFIX+DateTime.UtcNow.ToString("yyMMddHHmmss",CultureInfo.InvariantCulture)+"_"
			+Environment.ProcessId+"_"+new Random().Next(1000,10000)+"_hie";
		private static readonly object _lockBuild=new object();
		private static bool _isBuildTried;
		private static bool _isBuilt;
		private static string? _skipReason;
		private static string? _buildError;
		private CultureInfo? _cultureBefore;

		[TestInitialize]
		public void Begin() {
			lock(_lockBuild) {
				if(!_isBuildTried) {
					_isBuildTried=true;
					Build();
				}
			}
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			Assert.IsNull(_buildError,_buildError);
			_cultureBefore=Thread.CurrentThread.CurrentCulture;
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
			ScratchDb.UseDirectConnection();
			ScratchDb.Connect(_dbName);
			RefreshCaches();
		}

		[TestCleanup]
		public void End() {
			if(_cultureBefore!=null) {
				Thread.CurrentThread.CurrentCulture=_cultureBefore;
				_cultureBefore=null;
			}
			ScratchDb.UseDirectConnection();
			if(_isBuilt && ScratchDb.SkipReason==null && Exists(ScratchDb.DbName)) {
				ScratchDb.Connect(ScratchDb.DbName);
				RefreshCaches();
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(!_isBuilt || Environment.GetEnvironmentVariable("EHR_KEEP_DB")=="1") {
				return;
			}
			try {
				using MySqlConnection connection=ScratchDb.OpenServer();
				ScratchDb.Exec(connection,"DROP DATABASE IF EXISTS `"+_dbName+"`");
			}
			catch(MySqlException ex) {
				Console.WriteLine("The scratch database "+_dbName+" was not dropped ("+ex.ErrorCode+"); CdaGeneratedCcdTests' clean-up drops it later.");
			}
		}

		///<summary>The HIE export's summary of care of the seed's patient, made stable (CdaGeneratedCcdTests.GenerateStableXml: GUIDs numbered, the
		///export's time 20261102093000, offsets -0500, the export's day 20261102, codes outside HL7, CDCREC, CVX and HCPCS made TEST000n), against
		///the recorded file. EHR_RECORD_GOLDEN=1 records it again.</summary>
		[TestMethod]
		public void HieExport_SummaryOfCare_XmlAsRecorded() {
			Patient patient=Patients.GetPat(PAT_NUM);
			string xml=CdaGeneratedCcdTests.GenerateStableXml(() => EhrCCD.GenerateSummaryOfCare(patient,out string _,canValidate:false));
			StringAssert.StartsWith(xml,"<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n<?xml-stylesheet type=\"text/xsl\" href=\"ccd.xsl\"?>\r\n"
				+"<ClinicalDocument xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:noNamespaceSchemaLocation=\"Registry_Payment.xsd\" "
				+"xsi:schemaLocation=\"urn:hl7-org:v3 http://xreg2.nist.gov:8080/hitspValidation/schema/cdar2c32/infrastructure/cda/C32_CDA.xsd\" "
				+"xmlns=\"urn:hl7-org:v3\">\r\n",
				"The root writes its xsi attributes first and the default namespace, which the writer adds, last.");
			CdaGeneratedCcdTests.AssertXmlMatches(GOLDEN,xml);
		}

		///<summary>A control character in the patient's name: the XML writer refuses it, so the export writes no document for this patient.</summary>
		[TestMethod]
		public void HieExport_AControlCharacter_WritesNoDocument() {
			Patient patient=Patients.GetPat(PAT_NUM_CONTROL);
			StringAssert.Contains(patient.LName,"\u0001");
			ArgumentException ex=Assert.Throws<ArgumentException>(() => EhrCCD.GenerateSummaryOfCare(patient,out string _,canValidate:false));
			StringAssert.Contains(ex.Message,"0x01");
		}

		///<summary>A vaccine that the list no longer has, one that was not given and one that was refused: all are in the document, without a code, and it says which were not given.</summary>
		[TestMethod]
		public void HieExport_VaccinesWithoutADefinition_AreInTheDocument_WithWhatBecameOfThem() {
			Patient patient=Patients.GetPat(PAT_NUM);
			Assert.AreEqual(0,VaccinePats.Refresh(PAT_NUM).Count,"the seed's patient has no vaccine, for which the document has one empty entry");
			static int Count(string text,string part) {
				return text.Split(new[] { part },StringSplitOptions.None).Length-1;
			}
			string xmlBefore=EhrCCD.GenerateSummaryOfCare(patient,out string _,canValidate:false);
			List<long> listVaccinePatNums=new List<long>();
			try {
				foreach(VaccineCompletionStatus vaccineCompletionStatus in new[] { VaccineCompletionStatus.Complete,VaccineCompletionStatus.NotAdministered,VaccineCompletionStatus.Refused }) {
					listVaccinePatNums.Add(VaccinePats.Insert(new VaccinePat { PatNum=PAT_NUM,VaccineDefNum=vaccineCompletionStatus==VaccineCompletionStatus.NotAdministered ? 0 : 987654321,
						DateTimeStart=new DateTime(2025,3,4,9,0,0),CompletionStatus=vaccineCompletionStatus,
						RefusalReason=vaccineCompletionStatus==VaccineCompletionStatus.Refused ? VaccineRefusalReason.ReligiousExemption : VaccineRefusalReason.None,LotNumber="",Note="Synthetic",FilledCity="",FilledST="" }));
				}
				string xml=EhrCCD.GenerateSummaryOfCare(patient,out string _,canValidate:false);
				Assert.AreEqual(1,Count(xmlBefore,"Immunization Activity Template"));
				Assert.AreEqual(3,Count(xml,"Immunization Activity Template"));
				Assert.AreEqual(2,Count(xml,"negationInd=\"true\"")-Count(xmlBefore,"negationInd=\"true\""),"not given");
				Assert.AreEqual(1,Count(xml,"code=\"RELIG\""),"why it was refused");
				foreach(string status in new[] { "Completed","Not administered","Refused" }) {
					Assert.AreEqual(1,Count(xml,"<td>"+status+"</td>")-Count(xmlBefore,"<td>"+status+"</td>"),status);
				}
			}
			finally {
				foreach(long vaccinePatNum in listVaccinePatNums) {
					VaccinePats.Delete(vaccinePatNum);
				}
			}
		}

		///<summary>The row orders the seed's comments describe, as the generator reads them, both without ORDER BY: patientrace (joined to cdcrec)
		///in key order although written 3, 2, 1; ehrlabresult in the order written (9, 2, 14, 1, ...), not by key. The smoking statuses ORDER BY
		///DateTEvent, the eighteen ties in the order written (which is also key order).</summary>
		[TestMethod]
		public void Seed_RowOrders_AsTheSeedSays() {
			Console.WriteLine("patientrace as read: "+string.Join(",",PatientRaces.GetForPatient(PAT_NUM).Select(x => x.PatientRaceNum)));
			Console.WriteLine("ehrlabresult as read: "+string.Join(",",EhrLabResults.GetAllForPatient(PAT_NUM).Select(x => x.EhrLabResultNum)));
			Console.WriteLine("Smoking statuses as read: "+string.Join(",",EhrMeasureEvents.Refresh(PAT_NUM).Select(x => x.EhrMeasureEventNum)));
			CollectionAssert.AreEqual(new long[] { 1,2,3 },PatientRaces.GetForPatient(PAT_NUM).Select(x => x.PatientRaceNum).ToList(),"patientrace");
			CollectionAssert.AreEqual(new long[] { 9,2,14,1,3,4,5,6,7,8,10,11,12,13,15 },
				EhrLabResults.GetAllForPatient(PAT_NUM).Select(x => x.EhrLabResultNum).ToList(),"ehrlabresult");
			List<EhrMeasureEvent> listEvents=EhrMeasureEvents.Refresh(PAT_NUM).FindAll(x => x.EventType==EhrMeasureEventType.TobaccoUseAssessed);
			Assert.AreEqual(21,listEvents.Count);
			Assert.AreEqual(18,listEvents.Count(x => x.DateTEvent==new DateTime(2025,3,4,9,0,0)));
			CollectionAssert.AreEqual(new long[] { 11,21,2,3,4,5,6,7,8,9,10,12,13,14,15,16,17,18,19,20,1 },
				listEvents.Select(x => x.EhrMeasureEventNum).ToList(),"ehrmeasureevent");
		}

		private static void Build() {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			CultureInfo cultureBefore=Thread.CurrentThread.CurrentCulture;
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
			try {
				_isBuilt=true;
				using(MySqlConnection connection=ScratchDb.OpenServer()) {
					ScratchDb.Exec(connection,"CREATE DATABASE `"+_dbName+"` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci");
				}
				using(MySqlConnection connection=ScratchDb.OpenServer(_dbName)) {
					RunScript(connection,TestPaths.Combine(ScratchDb.RepoPathInitSql));
					RunScript(connection,TestPaths.Combine(SEED));
				}
				ScratchDb.UseDirectConnection();
				ScratchDb.Connect(_dbName);
				RefreshCaches();
			}
			catch(Exception ex) when(ex is MySqlException || ex is IOException || ex is InvalidOperationException) {
				_buildError="Could not build the HIE export's scratch database: "+ex.GetBaseException().Message;
			}
			finally {
				Thread.CurrentThread.CurrentCulture=cultureBefore;
			}
		}

		///<summary>Runs a SQL file as a plain client would: comment lines dropped, each statement ending with a semicolon at the end of a line.</summary>
		private static void RunScript(MySqlConnection connection,string path) {
			string text=File.ReadAllText(path,new UTF8Encoding(false)).Replace("\r\n","\n");
			text=string.Join("\n",text.Split('\n').Where(x => !x.StartsWith("--",StringComparison.Ordinal)));
			foreach(string statement in text.Split(new[] { ";\n" },StringSplitOptions.None)) {
				if(statement.Trim()=="") {
					continue;
				}
				ScratchDb.Exec(connection,statement);
			}
		}

		private static void RefreshCaches() {
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();
			}
			Cache.Refresh(InvalidType.Prefs,InvalidType.Providers,InvalidType.Security);
			Medications.RefreshCache();//The lists of the seed, not of another class's database.
			DiseaseDefs.RefreshCache();
			ICD9s.RefreshCache();
			ProcedureCodes.RefreshCache();
			VaccineDefs.RefreshCache();
			Userods.RefreshCache();
			Security.CurUser=Userods.GetUser(1);
			Security.PasswordTyped="";
		}

		private static bool Exists(string name) {
			using MySqlConnection connection=ScratchDb.OpenServer();
			using MySqlCommand mySqlCommand=new MySqlCommand("SELECT COUNT(*) FROM information_schema.SCHEMATA WHERE SCHEMA_NAME=@name",connection);
			mySqlCommand.Parameters.AddWithValue("@name",name);
			return Convert.ToInt64(mySqlCommand.ExecuteScalar(),CultureInfo.InvariantCulture)>0;
		}
	}
}
