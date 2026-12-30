// READS-CLINICAL, section 13 (docs/port-notes/READS-CLINICAL.md): the whole summary of care, of the patients that tests/EhrTests/HieExportGoldenTests.cs has its recorded documents of: the same document from the database and
// through the OpenPMS API, while none of the patient's or the codes' tables may be asked, and no question asked twice. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using Crud=OpenPmsDentalBusiness.Crud;
using EhrLabResult=OpenPmsDentalBusiness.EhrLabResult;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SummaryOfCareTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private AreaKit? _areaKit;
		///<summary>Everything but the lists that the program keeps in memory, which are read from the database here.</summary>
		private static readonly string[] _arrayTablesRead={ "allergy","allergydef","cdcrec","cpt","cvx","disease","ehrcareplan","ehrlab","ehrlabresult","ehrmeasureevent","encounter","hcpcs","icd10","loinc","medicationpat",
			"oidinternal","patient","patientrace","procedurelog","rxnorm","snomed","ucum","vaccinepat","vitalsign" };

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
			string seed=File.ReadAllText(Path.Combine(ApiAreaTests.FindRepoRoot(),"tests","EhrTests","Golden","Generated-SummaryOfCare.seed.sql"),new UTF8Encoding(false)).Replace("\r\n","\n");
			string[] arrayStatements=string.Join("\n",seed.Split('\n').Where(x => !x.StartsWith("--",StringComparison.Ordinal))).Split(";\n").Where(x => x.Trim()!="").ToArray();
			string[] arrayTables=arrayStatements.Select(x => Regex.Match(x,@"^\s*INSERT INTO `(\w+)`").Groups[1].Value).Where(x => x!="").Distinct().ToArray();
			Assert.IsTrue(arrayTables.Length>20,"the seed is read");
			foreach(string table in arrayTables) {//its rows alone: this database's lists have some of the same numbers and codes
				DataCore.NonQ("DELETE FROM `"+table+"`"+(table=="provider" ? " WHERE ProvNum>2" : ""));
			}
			foreach(string statement in arrayStatements) {
				DataCore.NonQ(statement);
			}
			//What the seed has nothing of: planned care, twice with one code, once with a code that the list lacks and once without one; and two more vaccines of one code.
			DataCore.NonQ("INSERT INTO ehrcareplan (EhrCarePlanNum,PatNum,SnomedEducation,Instructions,DatePlanned) VALUES (1,1,'TEST0201','Sample goal','2026-04-05'),(2,1,'TEST0201','Another goal','2026-03-04'),(3,1,'TEST0888','','2026-05-06'),"
				+"(4,7,'','Without a code','0001-01-01')");
			DataCore.NonQ("INSERT INTO vaccinepat (VaccinePatNum,PatNum,VaccineDefNum,DateTimeStart,DateTimeEnd,CompletionStatus,LotNumber,Note,FilledCity,FilledST) SELECT 900+n,1,(SELECT MIN(VaccineDefNum) FROM vaccinedef WHERE CVXCode!=''),"
				+"'2025-03-04 09:00:00','2025-03-04 09:00:00',0,'','','','' FROM (SELECT 1 AS n UNION SELECT 2) numbers");
			OIDInternals.GetAll();//makes the missing ones
			DataCore.NonQ("UPDATE oidinternal SET IDRoot='2.16.840.1.99.7' WHERE IDType='"+IdentifierType.Patient+"'");
			//The database gives the rows of a list without an order as they were written, the service by number; the seed wrote some otherwise.
			foreach((string table,string key) in new[] { ("allergy","AllergyNum"),("disease","DiseaseNum"),("ehrlabresult","EhrLabResultNum"),("ehrmeasureevent","EhrMeasureEventNum"),("encounter","EncounterNum"),
				("medicationpat","MedicationPatNum"),("patientrace","PatientRaceNum"),("procedurelog","ProcNum"),("vaccinepat","VaccinePatNum"),("vitalsign","VitalsignNum") })
			{
				DataCore.NonQ("ALTER TABLE `"+table+"` ORDER BY "+key);
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ScratchDb.Connect(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_areaKit?.Dispose();
		}

		///<summary>The service's side: the rows of the same database.</summary>
		private AreaKit MakeKit() {
			AreaKit areaKit=new AreaKit(ApiArea.Clinical);
			_areaKit=areaKit;
			void Store<T>(List<T> listRows,Action<JsonObject>? actionAdd=null) where T:TableBase {
				Assert.IsTrue(listRows.Count>0,typeof(T).Name+": a table without rows would be asked of the database by the stand-in");
				listRows.ForEach(x => {
					JsonObject jsonObject=ClinicalKit.ToJson(x);
					actionAdd?.Invoke(jsonObject);
					areaKit.Rows.AddStored(ApiRowTables.Get<T>(),jsonObject);
				});
			}
			Store(Crud.PatientCrud.SelectMany("SELECT * FROM patient WHERE PatNum!=2"));//2 has a name that no document can hold
			Store(Crud.AllergyCrud.SelectMany("SELECT * FROM allergy"));
			Store(Crud.AllergyDefCrud.SelectMany("SELECT * FROM allergydef"));
			Store(Crud.DiseaseCrud.SelectMany("SELECT * FROM disease"));
			Store(Crud.EhrCarePlanCrud.SelectMany("SELECT * FROM ehrcareplan"));
			Store(Crud.EhrLabCrud.SelectMany("SELECT * FROM ehrlab"));
			Store(Crud.EhrMeasureEventCrud.SelectMany("SELECT * FROM ehrmeasureevent"));
			Store(Crud.EncounterCrud.SelectMany("SELECT * FROM encounter"));
			Store(Crud.HcpcsCrud.SelectMany("SELECT * FROM hcpcs"));
			Store(Crud.Icd10Crud.SelectMany("SELECT * FROM icd10"));
			Store(Crud.LoincCrud.SelectMany("SELECT * FROM loinc"));
			Store(Crud.MedicationPatCrud.SelectMany("SELECT * FROM medicationpat"));
			Store(Crud.OIDInternalCrud.SelectMany("SELECT * FROM oidinternal"));
			Store(Crud.ProcedureCrud.SelectMany("SELECT * FROM procedurelog"),x => x["IsLingualClassV"]=false);
			Store(Crud.SnomedCrud.SelectMany("SELECT * FROM snomed"));
			Store(Crud.UcumCrud.SelectMany("SELECT * FROM ucum"));
			Store(Crud.VaccinePatCrud.SelectMany("SELECT * FROM vaccinepat"));
			Store(Crud.VitalsignCrud.SelectMany("SELECT * FROM vitalsign"));
			JsonObject MakePage(IEnumerable<JsonObject> enumerableRows) => new JsonObject { ["Items"]=new JsonArray(enumerableRows.Select(x => x.DeepClone()).ToArray()),["Next"]=null,["ServerDateTime"]="2026-03-04T10:00:00-08:00" };
			//The results of a patient are those of the patient's orders.
			Dictionary<long,long> dictPatNums=Crud.EhrLabCrud.SelectMany("SELECT * FROM ehrlab").ToDictionary(x => x.EhrLabNum,x => x.PatNum);
			ILookup<string,JsonObject> lookupResults=Crud.EhrLabResultCrud.SelectMany("SELECT * FROM ehrlabresult").ToLookup(x => dictPatNums[x.EhrLabNum].ToString(CultureInfo.InvariantCulture),x => {
				JsonObject jsonObject=ClinicalKit.ToJson(x);//has numbers as a save rounds them; the service answers what is stored
				(jsonObject["ObservationValueNumeric"],jsonObject["ObservationValueNumber1"],jsonObject["ObservationValueNumber2"])=(x.ObservationValueNumeric,x.ObservationValueNumber1,x.ObservationValueNumber2);
				return jsonObject;
			});
			areaKit.Api.Serve(ApiRowTables.Get<EhrLabResult>().List!,call => MakePage(lookupResults[call.Query["PatNum"]]));
			ILookup<string,JsonObject> lookupRaces=Crud.PatientCrud.SelectMany("SELECT * FROM patient").SelectMany(x => PatientRaces.GetForPatient(x.PatNum)).ToLookup(x => x.PatNum.ToString(CultureInfo.InvariantCulture),
				x => new JsonObject { ["PatientRaceNum"]=x.PatientRaceNum,["PatNum"]=x.PatNum,["CdcrecCode"]=x.CdcrecCode,["Description"]=x.Description??"",["HeirarchicalCode"]=x.HeirarchicalCode??"",["IsEthnicity"]=x.IsEthnicity });
			areaKit.Api.Serve(ApiOperations.ListPatientRaces,call => MakePage(lookupRaces[call.Query["PatNum"]]));
			List<Cvx> listCvxs=Crud.CvxCrud.SelectMany("SELECT * FROM cvx ORDER BY CvxNum");
			areaKit.Api.Serve(ApiOperations.ListCvxs,call => MakePage(listCvxs.Where(x => string.Equals(call.Query.GetValueOrDefault("CvxCode",x.CvxCode),x.CvxCode,StringComparison.OrdinalIgnoreCase))
				.Select(x => new JsonObject { ["CvxNum"]=x.CvxNum,["CvxCode"]=x.CvxCode,["Description"]=x.Description,["IsActive"]=x.IsActive })));
			return areaKit;
		}

		///<summary>The document with its warnings, without what is new each time: its numbers and the moment it was made.</summary>
		private static string Generate(long patNum) {
			DateTime dateTimeBefore=DateTime.Now.AddMinutes(-1);
			string xml=EhrCCD.GenerateSummaryOfCare(Patients.GetPat(patNum),out string warnings,canValidate:false);
			DateTime dateTimeAfter=DateTime.Now.AddMinutes(1);
			xml=Regex.Replace(xml,@"\b[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}\b","number");
			xml=Regex.Replace(xml,@"\b(\d{14})[+-]\d{4}\b",x => DateTime.TryParseExact(x.Groups[1].Value,"yyyyMMddHHmmss",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime dateTime)
				&& dateTime>=dateTimeBefore && dateTime<=dateTimeAfter ? "now" : x.Value);
			return xml+"\n"+warnings;
		}

		///<summary>A laboratory's number is stored as it is, not rounded as an amount of money, from the database as through the API, and it is written out.</summary>
		[TestMethod]
		public void ASmallResult_IsNotRounded_AndIsWrittenOut() {
			EhrLabResult ehrLabResult=new EhrLabResult { EhrLabNum=987654,ObservationValueNumeric=0.004,ObservationValueNumber1=0.00125,ObservationValueNumber2=128 };
			long ehrLabResultNum=Crud.EhrLabResultCrud.Insert(ehrLabResult);
			try {
				EhrLabResult ehrLabResultStored=Crud.EhrLabResultCrud.SelectOne(ehrLabResultNum);
				Assert.AreEqual((0.004,0.00125,128.0),(ehrLabResultStored.ObservationValueNumeric,ehrLabResultStored.ObservationValueNumber1,ehrLabResultStored.ObservationValueNumber2));
				ehrLabResultStored.ObservationValueNumeric=0.0005;
				Crud.EhrLabResultCrud.Update(ehrLabResultStored);
				Assert.AreEqual(0.0005,Crud.EhrLabResultCrud.SelectOne(ehrLabResultNum).ObservationValueNumeric);
				Assert.AreEqual(0.00125,ClinicalKit.ToJson(ehrLabResultStored)["ObservationValueNumber1"]!.GetValue<double>(),"what a save through the API sends");
			}
			finally {
				DataCore.NonQ("DELETE FROM ehrlabresult WHERE EhrLabResultNum="+ehrLabResultNum);
			}
			Assert.AreEqual("0.00001|0.004|-0.00025|128|0|150000000000000000000|1E+40|1E-40",
				string.Join("|",new[] { 0.00001,0.004,-0.00025,128,0,1.5E+20,1E+40,1E-40 }.Select(x => EhrCCD.GetPlainNumber(x))));
		}

		///<summary>The check before a chart is exported: a birth date that this user is not told is no error and is not said to be missing; one that is missing is.</summary>
		[TestMethod]
		public void ABirthDateThatIsNotTold_IsNotMissing_AndIsNoError() {
			Patient patient=Patients.GetPat(1);
			patient.Birthdate=DateTime.MinValue;
			StringAssert.Contains(EhrCCD.ValidatePatient(patient),"Missing patient birth date.");
			JsonObject jsonObject=ClinicalKit.ToJson(Patients.GetPat(1));
			Assert.IsTrue(jsonObject.Remove("Birthdate"));
			patient=(Patient)ApiRowValues.FromRead(ApiRowTables.Get<Patient>(),jsonObject,"getPatient");
			Assert.IsFalse(patient.IsBirthdateTold);
			Assert.IsFalse(EhrCCD.ValidatePatient(patient).Contains("birth date",StringComparison.Ordinal));
		}

		///<summary>PatNum 1 has something of everything; the others are the charts of the rules (Rule-*.xml), with codes and rows that are gone; 6 is empty.</summary>
		[TestMethod]
		public void TheWholeDocument_IsTheSame_BothWays_AndAsksNothingTwice() {
			long[] arrayPatNums={ 1,3,4,5,6,7 };
			string[] arrayExpected=arrayPatNums.Select(x => Generate(x)).ToArray();
			foreach(string part in new[] { "Goal: TEST0201 - TEST encounter reason; Instructions: Sample goal","Instructions: Another goal","Goal: TEST0888; ","2.16.840.1.99.7" }) {
				StringAssert.Contains(arrayExpected[0],part);
			}
			AreaKit areaKit=MakeKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x!=ApiArea.ReferenceData;
			for(int i=0;i<arrayPatNums.Length;i++) {
				string message="PatNum "+arrayPatNums[i];
				areaKit.TakeRequests();
				using(DatabaseGuard.Scope scope=DatabaseGuard.On(_arrayTablesRead)) {
					string[] arrayLines=Generate(arrayPatNums[i]).Split('\n');
					string[] arrayLinesExpected=arrayExpected[i].Split('\n');
					for(int j=0;j<Math.Min(arrayLines.Length,arrayLinesExpected.Length);j++) {//the first line that differs says more than two whole documents
						Assert.AreEqual(arrayLinesExpected[j],arrayLines[j],message+", line "+(j+1));
					}
					Assert.AreEqual(arrayLinesExpected.Length,arrayLines.Length,message);
					Assert.AreEqual("",string.Join("\n",scope.Refusals),message);
				}
				List<string> listRequests=areaKit.TakeRequests();
				Assert.IsTrue(listRequests.Count>0,message);
				Assert.AreEqual("",string.Join("\n",listRequests.GroupBy(x => x).Where(x => x.Count()>1).Select(x => x.Count()+" times "+x.Key)),message);
			}
		}
	}
}
