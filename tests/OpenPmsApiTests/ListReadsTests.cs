// READS-SETUP (docs/port-notes/READS-SETUP.md), step 1: the methods that ask for rows of a list that is in memory anyway. Each question is asked three times: with the statement that it was until now, of the
// database, and of the lists that came through the OpenPMS API, while no statement may go to the database. The answers are the same, also where capitals, accents, blanks at the end and equal places decide.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ListReadsTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static CultureInfo _cultureInfoBefore=CultureInfo.CurrentCulture;

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			ScratchDb.Create(_dbName);
			foreach(string command in new[] {
				"DELETE FROM procedurecode WHERE CodeNum IN (901,902)","DELETE FROM icd9 WHERE ICD9Num BETWEEN 901 AND 903",
				"INSERT INTO alertcategorylink (AlertCategoryNum,AlertType) VALUES (901,5),(902,1),(901,2)",
				"INSERT INTO automationcondition (AutomationNum,CompareString) VALUES (901,'b'),(902,'c'),(901,'a')",
				"INSERT INTO codegroup (GroupName,ItemOrder) VALUES ('Sample last',90),('Sample first',80)",
				"INSERT INTO definition (Category,ItemOrder,ItemName) VALUES (18,3,'Sample b'),(18,1,'Sample a'),(18,2,'Sample c')",
				"INSERT INTO diseasedef (DiseaseDefNum,DiseaseName,ItemOrder) VALUES (901,'Sample one',9),(902,'Sample two',8),(903,'Sample three',7)",
				"INSERT INTO drugmanufacturer (DrugManufacturerNum,ManufacturerName,ManufacturerCode) VALUES (901,'Sample','SM')",
				"INSERT INTO vaccinedef (VaccineDefNum,CVXCode,VaccineName) VALUES (901,'999','Sample')",
				"INSERT INTO insfilingcodesubtype (InsFilingCodeSubtypeNum,InsFilingCodeNum,Descript) VALUES (901,1,'Sample')",
				"INSERT INTO pharmacy (PharmacyNum,StoreName) VALUES (901,'Sample Pharmacy')",
				"INSERT INTO employee (EmployeeNum,LName,FName,IsHidden) VALUES (901,'sampleton','Zoe',0),(902,'Sampleton','ann',0),(903,'Émile','Ann',0),(904,'Ernst','Ann',0),(905,'Hidden','Ann',1),(906,'Sampleton ','Bob',0),"
					+"(907,'Sample_ton','Bob',0)",
				"INSERT INTO emailaddress (EmailAddressNum,EmailUsername,UserNum) VALUES (901,'z@example.com',901),(902,'a@example.com',901),(903,'b@example.com',902)",
				"INSERT INTO insfilingcode (Descript,ItemOrder) VALUES ('Sample same place',2),('Sample first',-1)",
				"INSERT INTO languageforeign (ClassType,English,Culture,Translation) VALUES ('FormSample','Close','es-PR','Cerrar'),('FormSample','Close','es-MX','Cierre'),('formsample','Open','es-PR','Abrir'),"
					+"('FormOther','Open','es-PR','Abrir')",
				"INSERT INTO language (ClassType,English) VALUES ('FormSample','Open'),('FormSample','close'),('formsample','Capitals count here'),('FormAother','Éclair'),('FormSample','Élan'),('FormSample','Elbow')",
				"INSERT INTO languagepat (PrefName,Language,Translation,EFormFieldDefNum) VALUES ('','es','Uno',901),('','fr','Un',901),('','es','Dos',902)",
				"INSERT INTO payperiod (PayPeriodNum,DateStart,DateStop) VALUES (901,'2031-01-01','2031-01-14'),(902,'2030-01-01','2030-01-14')",
				"INSERT INTO proccodenote (CodeNum,ProvNum,Note) VALUES (901,2,'b'),(901,1,'a'),(902,1,'c')",
				"INSERT INTO medication (MedicationNum,MedName,GenericNum,RxCui,IsHidden) VALUES (901,'Samplol',901,777,0),(902,'zamplin',901,778,0),(903,'Ämplin',901,777,0),(904,'Bamplin',901,0,1),(905,'samplol ',905,779,0)",
				"INSERT INTO provider (ProvNum,Abbr,ItemOrder,ProvStatus,Specialty,ClaimFormNum) VALUES (901,'SAM',50,0,888001,901),(902,'SAM',40,0,0,0),(903,'sam',30,0,0,901),(904,'GONE',20,1,0,0),(905,'GONE',10,0,0,0)",
				"INSERT INTO userod (UserNum,UserName,ProvNum) VALUES (901,'sample2',901),(902,'sample1',901),(903,'sample3',990)",
				"INSERT INTO userclinic (UserNum,ClinicNum) VALUES (902,801),(901,801),(903,801),(903,802)",
				"INSERT INTO clinic (ClinicNum,Description,Abbr,ItemOrder,IsHidden) VALUES (801,'Sample North','N',2,0),(802,'Sample South','S',1,1)",
				"INSERT INTO referral (LName,Specialty) VALUES ('Sampleton',888002)",
				"INSERT INTO apptfielddef (FieldName,ItemOrder) VALUES ('Sample',0),('sample ',1)",
				"INSERT INTO icd9 (ICD9Num,ICD9Code,Description) VALUES (901,'999.02','Sample élan'),(902,'999.01','sample ELAN'),(903,'998','Other')",
				"INSERT INTO sheetfielddef (SheetFieldDefNum,SheetDefNum,FieldName,ReportableName) VALUES (901,901,'zeta',''),(902,901,'misc',''),(903,901,'misc','Report'),(904,901,'Alpha','x'),(905,901,'alpha','X'),"
					+"(906,901,'',''),(907,902,'alpha','')",
				"INSERT INTO procedurecode (CodeNum,ProcCode,ProcCat,Descript) VALUES (901,'zz1',2,'Sample'),(902,'ZZ0',1,'Sample')",
				"INSERT INTO hl7def (HL7DefNum,Description,IsInternal,InternalType,IsEnabled) VALUES (901,'z',0,'',0),(902,'a',0,'MedLabv2_3',1),(903,'m',1,'MedLabv2_3',0)",
				"INSERT INTO hl7defmessage (HL7DefMessageNum,HL7DefNum,ItemOrder) VALUES (911,901,2),(912,901,1),(913,902,1),(914,903,1)",
				"INSERT INTO hl7defsegment (HL7DefSegmentNum,HL7DefMessageNum,ItemOrder) VALUES (921,911,1),(922,911,0),(923,912,0),(924,913,0)",
				"INSERT INTO hl7deffield (HL7DefFieldNum,HL7DefSegmentNum,OrdinalPos) VALUES (931,921,3),(932,921,1),(933,922,1),(934,924,1)",
			}) {
				DataCore.NonQ(command);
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
			_cultureInfoBefore=CultureInfo.CurrentCulture;
			CultureInfo.CurrentCulture=new CultureInfo("es-PR");//translations are for a language that is not English
			ScratchDb.Connect(_dbName);
			ListsStandIn.KeepCaches();
			ListsStandIn.ClearCaches();
		}

		[TestCleanup]
		public void TestCleanup() {
			ListsStandIn.SwitchOff();
			CultureInfo.CurrentCulture=_cultureInfoBefore;
		}
		#endregion The practice

		#region The questions
		private static string Join<T>(IEnumerable<T> enumerable) {
			return string.Join(",",enumerable);
		}

		private static string Ask(string command) {
			return Join(DataCore.GetTable(command).Rows.Cast<DataRow>().Select(x => string.Join(":",x.ItemArray)));
		}

		private static readonly (string name,string command,Func<string> func)[] _arrayQuestions=new (string,string,Func<string>)[] {
			("alert types of a category","SELECT AlertType+0 FROM alertcategorylink WHERE AlertCategoryNum=901",() => Join(AlertCategoryLinks.GetForCategory(901).Select(x => (int)x.AlertType))),
			("conditions of an automation","SELECT CompareString FROM automationcondition WHERE AutomationNum=901",() => Join(AutomationConditions.GetListByAutomationNum(901).Select(x => x.CompareString))),
			("code groups","SELECT CodeGroupNum FROM codegroup",() => Join(CodeGroups.GetManyFromDb().Select(x => x.CodeGroupNum))),
			("a category of definitions","SELECT DefNum FROM definition WHERE Category='18' ORDER BY DefNum",() => Join(Defs.GetCatList(18).Select(x => x.DefNum).OrderBy(x => x))),
			("its order: several have the same place","SELECT ItemOrder FROM definition WHERE Category='18' ORDER BY ItemOrder",() => Join(Defs.GetCatList(18).Select(x => x.ItemOrder))),
			("problems","SELECT DiseaseDefNum FROM diseasedef WHERE DiseaseDefNum='903' OR DiseaseDefNum='901'",() => Join(DiseaseDefs.GetMultDiseaseDefs(new List<long> { 903,901,777 }).Select(x => x.DiseaseDefNum))),
			("a drug manufacturer","SELECT ManufacturerCode FROM drugmanufacturer WHERE DrugManufacturerNum=901",() => DrugManufacturers.GetOne(901).ManufacturerCode),
			("no drug manufacturer","SELECT ManufacturerCode FROM drugmanufacturer WHERE DrugManufacturerNum=999",() => DrugManufacturers.GetOne(999)?.ManufacturerCode??""),
			("a vaccine","SELECT CVXCode FROM vaccinedef WHERE VaccineDefNum=901",() => VaccineDefs.GetOne(901).CVXCode),
			("a filing code subtype","SELECT Descript FROM insfilingcodesubtype WHERE InsFilingCodeSubtypeNum=901",() => InsFilingCodeSubtypes.GetOne(901).Descript),
			("filing codes","SELECT InsFilingCodeNum FROM insfilingcode ORDER BY ItemOrder,InsFilingCodeNum",() => Join(InsFilingCodes.GetAll().Select(x => x.InsFilingCodeNum))),
			("a pharmacy","SELECT StoreName FROM pharmacy WHERE PharmacyNum=901",() => Pharmacies.GetOne(901).StoreName),
			("an employee","SELECT LName FROM employee WHERE EmployeeNum=903",() => Employees.GetEmpFromDB(903).LName),
			("employees for the time card","SELECT EmployeeNum FROM employee WHERE IsHidden=0 ORDER BY LName,Fname,EmployeeNum",() => Join(Employees.GetForTimeCard().Select(x => x.EmployeeNum))),
			("a user's e-mail address","SELECT EmailUsername FROM emailaddress WHERE emailaddress.UserNum = 901 LIMIT 1",() => EmailAddresses.GetForUserDb(901).EmailUsername),
			("an e-mail address","SELECT EmailUsername FROM emailaddress WHERE EmailAddressNum=903",() => EmailAddresses.GetOneFromDb(903).EmailUsername),
			("translations into this language","SELECT LanguageForeignNum FROM languageforeign WHERE Culture='es-PR'",() => Join(LanguageForeigns.GetListForCurrentCulture().Select(x => x.LanguageForeignNum))),
			("translations of a window","SELECT LanguageForeignNum FROM languageforeign WHERE ClassType='FormSample'",() => Join(LanguageForeigns.GetListForType("FormSample").Select(x => x.LanguageForeignNum))),
			("windows with texts","SELECT Distinct ClassType FROM language ORDER BY ClassType",() => Join(Lans.GetListCat())),
			("texts of a window","SELECT LanguageNum FROM language WHERE ClassType = BINARY 'FormSample' ORDER BY English",() => Join(Lans.GetListForCat("FormSample").Select(x => x.LanguageNum))),
			("translations of a field","SELECT Translation FROM languagepat WHERE EFormFieldDefNum=901",() => Join(LanguagePats.GetForEFormFieldDef(901).Select(x => x.Translation))),
			("the last pay period","SELECT PayPeriodNum FROM payperiod WHERE DateStop=(SELECT MAX(DateStop) FROM payperiod)",() => PayPeriods.GetMostRecent().PayPeriodNum.ToString()),
			("notes of a procedure code","SELECT Note FROM proccodenote WHERE CodeNum=901",() => Join(ProcCodeNotes.GetList(901).Select(x => x.Note))),
			("medications","SELECT MedicationNum FROM medication ORDER BY MedName,MedicationNum",() => Join(Medications.GetListFromDb().Select(x => x.MedicationNum))),
			("visible brands","SELECT MedName FROM medication WHERE GenericNum=901 AND MedicationNum!=901 AND IsHidden=0 ORDER BY MedName",() => Join(Medications.GetVisibleBrands(901))),
			("brands","SELECT MedName FROM medication WHERE GenericNum=901 AND MedicationNum !=901",() => Join(Medications.GetBrands(901))),
			("a medication","SELECT MedName FROM medication WHERE MedicationNum=903",() => Medications.GetMedicationFromDb(903).MedName),
			("a medication by name","SELECT MedicationNum FROM medication WHERE MedName='SAMPLOL' ORDER BY MedicationNum LIMIT 1",() => Medications.GetMedicationFromDbByName("SAMPLOL").MedicationNum.ToString()),
			("a medication by an accent","SELECT MedicationNum FROM medication WHERE MedName='amplin' ORDER BY MedicationNum LIMIT 1",() => Medications.GetMedicationFromDbByName("amplin").MedicationNum.ToString()),
			("a medication by RxCui","SELECT MedicationNum FROM medication WHERE RxCui=777 ORDER BY MedicationNum LIMIT 1",() => Medications.GetMedicationFromDbByRxCui(777).MedicationNum.ToString()),
			("some medications","SELECT MedicationNum FROM medication WHERE MedicationNum='905' OR MedicationNum='902'",() => Join(Medications.GetMultMedications(new List<long> { 905,902 }).Select(x => x.MedicationNum))),
			("providers","SELECT ProvNum FROM provider",() => Join(Providers.GetAll().Select(x => x.ProvNum))),
			("the next provider's number","SELECT MAX(provNum)+1 FROM provider",() => Providers.GetNextAvailableProvNum().ToString()),
			("a provider","SELECT Abbr FROM provider WHERE ProvNum=903",() => Providers.GetProvFromDb(903).Abbr),
			("some providers","SELECT ProvNum FROM provider WHERE ProvNum IN (904,902)",() => Join(Providers.GetMultProviders(new List<long> { 904,902,904 }).Select(x => x.ProvNum))),
			("users of a provider","SELECT userod.UserNum FROM userod,provider WHERE userod.ProvNum=provider.ProvNum AND provider.provNum=901",() => Join(Providers.GetAttachedUsers(901).Select(x => x.UserNum))),
			("users of a provider who is gone","SELECT userod.UserNum FROM userod,provider WHERE userod.ProvNum=provider.ProvNum AND provider.provNum=990",() => Join(Providers.GetAttachedUsers(990).Select(x => x.UserNum))),
			("providers with a claim form","SELECT Abbr FROM provider WHERE ClaimFormNum=901 ORDER BY ProvNum",() => Join(ClaimFormDefaults.GetProviderAbbrsUsing(901))),
			("clinics","SELECT ClinicNum FROM clinic",() => Join(Clinics.GetAllNow().Select(x => x.ClinicNum))),
			("ICD-9 by a text","SELECT ICD9Num FROM icd9 WHERE ICD9Code LIKE '%elan%' OR Description LIKE '%elan%' ORDER BY ICD9Num",() => Join(ICD9s.GetByCodeOrDescription("elan").Select(x => x.ICD9Num).OrderBy(x => x))),
			("ICD-9 by a part of the code","SELECT ICD9Num FROM icd9 WHERE ICD9Code LIKE '%99.0%' OR Description LIKE '%99.0%' ORDER BY ICD9Num",() => Join(ICD9s.GetByCodeOrDescription("99.0").Select(x => x.ICD9Num).OrderBy(x => x))),
			("procedure codes","SELECT CodeNum FROM procedurecode ORDER BY ProcCode,CodeNum",() => Join(ProcedureCodes.GetAllCodes().Select(x => x.CodeNum))),
			("a procedure code","SELECT ProcCode FROM procedurecode WHERE CodeNum=901",() => ProcedureCodes.GetProcCodeFromDb(901).ProcCode),
			("custom HL7 definitions","SELECT HL7DefNum FROM hl7def WHERE IsInternal=0",() => Join(HL7Defs.GetShallowFromDb().Select(x => x.HL7DefNum))),
			("internal HL7 definitions","SELECT HL7DefNum FROM hl7def WHERE IsInternal=1",() => Join(HL7Defs.GetListInternalFromDb().Select(x => x.HL7DefNum))),
		};

		///<summary>What was a condition or a count.</summary>
		private static string AskAllYesNo() {
			return Join(new[] { ApptFieldDefs.HasDuplicateFieldNames(),Providers.IsAttachedToUser(901),!Providers.IsAttachedToUser(902),Providers.IsSpecialtyInUse(888001),!Providers.IsSpecialtyInUse(888002),
				Referrals.IsSpecialtyInUse(888002),!Referrals.IsSpecialtyInUse(888001),ICD9s.CodeExists("999.01"),!ICD9s.CodeExists("99.01"),HL7Defs.IsExistingHL7Enabled(901,isMedLabHL7:true),
				!HL7Defs.IsExistingHL7Enabled(902,isMedLabHL7:true),!HL7Defs.IsExistingHL7Enabled(901,isMedLabHL7:false),HL7Defs.GetInternalFromDb(HL7InternalType.MedLabv2_3).HL7DefNum==903,
				Providers.GetDuplicateAbbrs()=="SAM",//capitals count here, and a deleted provider does not
				Join(Userods.GetUsersOnlyThisClinic(801).Select(x => x.UserNum))=="901,902" });
		}

		private static string AskHL7() {
			return string.Join(" ",HL7Defs.GetDeepCustomList().Select(x => x.HL7DefNum+"["+Join(x.hl7DefMessages.Select(y => y.HL7DefMessageNum+"("+Join(y.ListHL7DefSegments.Select(z =>
				z.HL7DefSegmentNum+":"+string.Join("+",z.hl7DefFields.Select(a => a.HL7DefFieldNum))))+")"))+"]"));
		}
		#endregion The questions

		///<summary>The lists of the stand-in are the rows of the database, as the service would give them.</summary>
		private static ListsStandIn MakeStandIn() {
			ListsStandIn listsStandIn=ListsStandIn.MakeWithAll();
			void Set<T>(string name,List<T> listRows) where T:TableBase {
				listsStandIn.Set(name,listRows.ToArray());
			}
			Set("AlertCategoryLinks",OpenPmsDentalBusiness.Crud.AlertCategoryLinkCrud.SelectMany("SELECT * FROM alertcategorylink"));
			Set("ApptFieldDefs",OpenPmsDentalBusiness.Crud.ApptFieldDefCrud.SelectMany("SELECT * FROM apptfielddef ORDER BY ItemOrder"));
			Set("AutomationConditions",OpenPmsDentalBusiness.Crud.AutomationConditionCrud.SelectMany("SELECT * FROM automationcondition"));
			Set("Clinics",OpenPmsDentalBusiness.Crud.ClinicCrud.SelectMany("SELECT * FROM clinic ORDER BY ItemOrder"));
			Set("CodeGroups",OpenPmsDentalBusiness.Crud.CodeGroupCrud.SelectMany("SELECT * FROM codegroup ORDER BY ItemOrder"));
			Set("Defs",OpenPmsDentalBusiness.Crud.DefCrud.SelectMany("SELECT * FROM definition ORDER BY Category,ItemOrder"));
			Set("DiseaseDefs",OpenPmsDentalBusiness.Crud.DiseaseDefCrud.SelectMany("SELECT * FROM diseasedef ORDER BY ItemOrder"));
			Set("DrugManufacturers",OpenPmsDentalBusiness.Crud.DrugManufacturerCrud.SelectMany("SELECT * FROM drugmanufacturer ORDER BY ManufacturerCode"));
			Set("EmailAddresses",OpenPmsDentalBusiness.Crud.EmailAddressCrud.SelectMany("SELECT * FROM emailaddress ORDER BY EmailUsername"));
			Set("Employees",OpenPmsDentalBusiness.Crud.EmployeeCrud.SelectMany("SELECT * FROM employee ORDER BY IsHidden,FName,LName"));
			Set("HL7DefFields",OpenPmsDentalBusiness.Crud.HL7DefFieldCrud.SelectMany("SELECT * FROM hl7deffield ORDER BY OrdinalPos"));
			Set("HL7DefMessages",OpenPmsDentalBusiness.Crud.HL7DefMessageCrud.SelectMany("SELECT * FROM hl7defmessage ORDER BY ItemOrder"));
			Set("HL7DefSegments",OpenPmsDentalBusiness.Crud.HL7DefSegmentCrud.SelectMany("SELECT * FROM hl7defsegment ORDER BY ItemOrder"));
			Set("HL7Defs",OpenPmsDentalBusiness.Crud.HL7DefCrud.SelectMany("SELECT * FROM hl7def ORDER BY Description"));
			Set("ICD9s",OpenPmsDentalBusiness.Crud.ICD9Crud.SelectMany("SELECT * FROM icd9 ORDER BY ICD9Code"));
			Set("InsFilingCodeSubtypes",OpenPmsDentalBusiness.Crud.InsFilingCodeSubtypeCrud.SelectMany("SELECT * FROM insfilingcodesubtype ORDER BY Descript"));
			Set("InsFilingCodes",OpenPmsDentalBusiness.Crud.InsFilingCodeCrud.SelectMany("SELECT * FROM insfilingcode ORDER BY ItemOrder"));
			Set("LanguageForeigns",OpenPmsDentalBusiness.Crud.LanguageForeignCrud.SelectMany("SELECT * FROM languageforeign ORDER BY Culture"));
			Set("LanguagePats",OpenPmsDentalBusiness.Crud.LanguagePatCrud.SelectMany("SELECT * FROM languagepat"));
			Set("Lans",OpenPmsDentalBusiness.Crud.LanguageCrud.SelectMany("SELECT * FROM language"));
			Set("Medications",OpenPmsDentalBusiness.Crud.MedicationCrud.SelectMany("SELECT * FROM medication ORDER BY MedName"));
			Set("PayPeriods",OpenPmsDentalBusiness.Crud.PayPeriodCrud.SelectMany("SELECT * FROM payperiod ORDER BY DateStart"));
			Set("Pharmacies",OpenPmsDentalBusiness.Crud.PharmacyCrud.SelectMany("SELECT * FROM pharmacy ORDER BY StoreName"));
			Set("ProcCodeNotes",OpenPmsDentalBusiness.Crud.ProcCodeNoteCrud.SelectMany("SELECT * FROM proccodenote"));
			Set("ProcedureCodes",OpenPmsDentalBusiness.Crud.ProcedureCodeCrud.SelectMany("SELECT * FROM procedurecode ORDER BY ProcCat,ProcCode"));
			Set("Providers",OpenPmsDentalBusiness.Crud.ProviderCrud.SelectMany("SELECT * FROM provider ORDER BY ItemOrder"));
			Set("Referrals",OpenPmsDentalBusiness.Crud.ReferralCrud.SelectMany("SELECT * FROM referral ORDER BY LName"));
			Set("SheetFieldDefs",OpenPmsDentalBusiness.Crud.SheetFieldDefCrud.SelectMany("SELECT * FROM sheetfielddef ORDER BY SheetDefNum"));
			Set("UserClinics",OpenPmsDentalBusiness.Crud.UserClinicCrud.SelectMany("SELECT * FROM userclinic"));
			Set("Userods",OpenPmsDentalBusiness.Crud.UserodCrud.SelectMany("SELECT * FROM userod ORDER BY UserName"));
			Set("VaccineDefs",OpenPmsDentalBusiness.Crud.VaccineDefCrud.SelectMany("SELECT * FROM vaccinedef ORDER BY CVXCode"));
			return listsStandIn;
		}

		[TestMethod]
		public void EveryQuestion_TheSameRows_FromTheDatabaseAndFromTheLists() {
			List<string> listWrong=new List<string>();
			Dictionary<string,string> dictExpected=_arrayQuestions.ToDictionary(x => x.name,x => Ask(x.command));
			void Compare(string way) {
				foreach((string name,string command,Func<string> func) in _arrayQuestions) {
					string answer;
					try {
						answer=func();
					}
					catch(Exception ex) {
						answer=ex.GetType().Name+": "+ex.Message;
					}
					if(answer!=dictExpected[name]) {
						listWrong.Add(way+", "+name+":\r\n  "+dictExpected[name]+"\r\n  "+answer);
					}
				}
				string yesNo=AskAllYesNo();
				if(yesNo.Contains("False")) {
					listWrong.Add(way+", yes or no: "+yesNo);
				}
				if(AskHL7()!="901[912(923:),911(922:933,921:932+931)] 902[913(924:934)]") {
					listWrong.Add(way+", HL7: "+AskHL7());
				}
				//One row of each pair of names, the first: which one a statement with GROUP BY gives is not said.
				string fieldNums=Join(SheetFieldDefs.GetForExamSheet(901).Select(x => x.SheetFieldDefNum));
				if(fieldNums!="904,903,901") {
					listWrong.Add(way+", exam fields: "+fieldNums);
				}
			}
			Compare("database");
			ListsStandIn listsStandIn=MakeStandIn();
			listsStandIn.SwitchOn();
			using(DatabaseGuard.On()) {
				Compare("lists");
			}
			Assert.AreEqual("",string.Join("\r\n",listWrong));
		}

		[TestMethod]
		public void WhileTheListsAreTheDatabases_AChangeOfAnotherComputerIsSeen_AndTheCacheStays() {
			Assert.IsNotNull(Pharmacies.GetDeepCopy().Find(x => x.PharmacyNum==901));
			DataCore.NonQ("UPDATE pharmacy SET StoreName='Changed Pharmacy' WHERE PharmacyNum=901");
			try {
				Assert.AreEqual("Changed Pharmacy",Pharmacies.GetOne(901).StoreName);
				Assert.AreEqual("Sample Pharmacy",Pharmacies.GetDeepCopy().Find(x => x.PharmacyNum==901).StoreName);
			}
			finally {
				DataCore.NonQ("UPDATE pharmacy SET StoreName='Sample Pharmacy' WHERE PharmacyNum=901");
			}
		}

		[TestMethod]
		public void FromTheLists_TheRowsAreCopies() {
			MakeStandIn().SwitchOn();
			Pharmacies.GetOne(901).StoreName="Changed in a window";
			Assert.AreEqual("Sample Pharmacy",Pharmacies.GetOne(901).StoreName);
		}

		[TestMethod]
		public void Texts_AreComparedAsTheColumnsDo() {
			string[] arrayTexts={ "","a","A ","á","ä","Ab","b","ß","s","SS","Straße","strase","z","_","[","1","ñ","N","Ø","o","é ","E","œ","æ","ł","l" };
			foreach(string text1 in arrayTexts) {
				foreach(string text2 in arrayTexts) {
					string value1="CONVERT('"+POut.String(text1)+"' USING utf8mb3) COLLATE utf8mb3_general_ci",value2="CONVERT('"+POut.String(text2)+"' USING utf8mb3) COLLATE utf8mb3_general_ci";
					Assert.AreEqual(Ask("SELECT STRCMP("+value1+","+value2+")"),Math.Sign(DatabaseText.Comparer.Compare(text1,text2)).ToString(CultureInfo.InvariantCulture),text1+"|"+text2);
					Assert.AreEqual(Ask("SELECT "+value1+" LIKE CONCAT('%',REPLACE("+value2+",'_','\\\\_'),'%')")=="1",DatabaseText.Contains(text1,text2),text2+" in "+text1);
				}
			}
		}
	}
}
