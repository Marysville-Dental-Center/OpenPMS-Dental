// Integration tests for the CareCredit settings rows against a scratch MariaDB database on this computer: rows inserted at runtime, Open Dental's
// partner code treated as not set, the merchant numbers and the one-payment claim. OS-VENDOR (docs/specs/od-service-jobs-api.md, section 5): the
// secret, the batch day, the job computer, the batch's merchant numbers and the results' payments moved to the OpenPMS API with their tests.
// Skipped (inconclusive) when no server answers at 127.0.0.1:3306 as root with a blank password, or when VENDORDIRECT_TEST_DB=skip.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Bridges;
using OpenPmsDentalBusiness.VendorDirect;

namespace VendorDirectTests.CareCreditTests {
	[TestClass]
	public class CareCreditDbTests {
		private static readonly string DB_NAME=ScratchDb.Name("vendordirect_carecredit_tests");
		private static string _skipReason;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			if(Environment.GetEnvironmentVariable("VENDORDIRECT_TEST_DB")=="skip") {
				_skipReason="VENDORDIRECT_TEST_DB=skip";
				return;
			}
			try {
				using(MySqlConnection connection=new MySqlConnection(DevDbTls.Apply("Server=127.0.0.1;Port=3306;User ID=root;Password=;Connection Timeout=3"))) {
					connection.Open();
					Exec(connection,"DROP DATABASE IF EXISTS "+DB_NAME);
					Exec(connection,"CREATE DATABASE "+DB_NAME+" CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci");
				}
			}
			catch(Exception ex) {
				_skipReason="No scratch MariaDB database: "+ex.GetBaseException().Message;
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason!=null) {
				return;
			}
			try {
				using(MySqlConnection connection=new MySqlConnection(DevDbTls.Apply("Server=127.0.0.1;Port=3306;User ID=root;Password=;Connection Timeout=3"))) {
					connection.Open();
					Exec(connection,"DROP DATABASE IF EXISTS "+DB_NAME);
				}
			}
			catch(Exception) {
				//Leaving the scratch database behind is harmless; the next run drops it.
			}
		}

		///<summary>Each test starts from empty tables (other test classes may have pointed the connection elsewhere in between).</summary>
		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			using(MySqlConnection connection=new MySqlConnection(DevDbTls.Apply("Server=127.0.0.1;Port=3306;User ID=root;Password=;Database="+DB_NAME+";Connection Timeout=3"))) {
				connection.Open();
				Exec(connection,"DROP TABLE IF EXISTS program,programproperty,preference,carecreditwebresponse,providerclinic");
				//Open Dental 24.3's providerclinic table.
				Exec(connection,"CREATE TABLE providerclinic (ProviderClinicNum bigint NOT NULL auto_increment PRIMARY KEY,ProvNum bigint NOT NULL,"
					+"ClinicNum bigint NOT NULL,DEANum varchar(15) NOT NULL,StateLicense varchar(50) NOT NULL,StateRxID varchar(255) NOT NULL,"
					+"StateWhereLicensed varchar(15) NOT NULL,CareCreditMerchantId varchar(20) NOT NULL,INDEX(ProvNum),INDEX(ClinicNum)) DEFAULT CHARSET=utf8mb3");
				//Open Dental 24.3's carecreditwebresponse table (ConvertDatabases6 and 7).
				Exec(connection,"CREATE TABLE carecreditwebresponse (CareCreditWebResponseNum bigint NOT NULL auto_increment PRIMARY KEY,"
					+"PatNum bigint NOT NULL,PayNum bigint NOT NULL,RefNumber varchar(255) NOT NULL,Amount double NOT NULL,WebToken varchar(255) NOT NULL,"
					+"ProcessingStatus varchar(255) NOT NULL,DateTimeEntry datetime NOT NULL DEFAULT '0001-01-01 00:00:00',"
					+"DateTimePending datetime NOT NULL DEFAULT '0001-01-01 00:00:00',DateTimeCompleted datetime NOT NULL DEFAULT '0001-01-01 00:00:00',"
					+"DateTimeExpired datetime NOT NULL DEFAULT '0001-01-01 00:00:00',DateTimeLastError datetime NOT NULL DEFAULT '0001-01-01 00:00:00',"
					+"LastResponseStr text NOT NULL,ClinicNum bigint NOT NULL,ServiceType varchar(255) NOT NULL,TransType varchar(255) NOT NULL,"
					+"MerchantNumber varchar(20) NOT NULL,HasLogged tinyint NOT NULL,INDEX(PatNum),INDEX(PayNum),INDEX(ClinicNum)) DEFAULT CHARSET=utf8mb3");
				//The same definitions as Open Dental 24.3's program, programproperty and preference tables.
				Exec(connection,"CREATE TABLE program (ProgramNum bigint(20) NOT NULL AUTO_INCREMENT,ProgName varchar(100) DEFAULT '',"
					+"ProgDesc varchar(100) DEFAULT '',Enabled tinyint(1) unsigned NOT NULL DEFAULT 0,Path text NOT NULL DEFAULT '',"
					+"CommandLine text NOT NULL DEFAULT '',Note text DEFAULT NULL,PluginDllName varchar(255) NOT NULL,ButtonImage text NOT NULL,"
					+"FileTemplate text NOT NULL,FilePath varchar(255) NOT NULL,IsDisabledByHq tinyint(4) NOT NULL,CustErr varchar(255) NOT NULL,"
					+"PRIMARY KEY (ProgramNum)) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3");
				Exec(connection,"CREATE TABLE programproperty (ProgramPropertyNum bigint(20) NOT NULL AUTO_INCREMENT,ProgramNum bigint(20) NOT NULL,"
					+"PropertyDesc varchar(255) DEFAULT '',PropertyValue text DEFAULT NULL,ComputerName varchar(255) NOT NULL,ClinicNum bigint(20) NOT NULL,"
					+"IsMasked tinyint(4) NOT NULL,IsHighSecurity tinyint(4) NOT NULL,PRIMARY KEY (ProgramPropertyNum),KEY ClinicNum (ClinicNum)) "
					+"ENGINE=MyISAM DEFAULT CHARSET=utf8mb3");
				Exec(connection,"CREATE TABLE preference (PrefName varchar(255) NOT NULL DEFAULT '',ValueString text NOT NULL,"
					+"PrefNum bigint(20) NOT NULL AUTO_INCREMENT,Comments text DEFAULT NULL,PRIMARY KEY (PrefNum),KEY PrefName (PrefName)) "
					+"ENGINE=MyISAM DEFAULT CHARSET=utf8mb3");
				Exec(connection,"INSERT INTO preference (PrefName,ValueString) VALUES ('RandomPrimaryKeys','0'),('EasyNoClinics','0'),"
					+"('CareCreditBatchProcessDateTime','0001-01-01 00:00:00'),('CareCreditBatchPullbackDateTime','2000-01-01 06:45:00')");
				//The rows a migrated Open Dental database has: the program, disabled, with Open Dental's partner code and an old token.
				Exec(connection,"INSERT INTO program (ProgName,ProgDesc,Enabled,Path,CommandLine,Note,PluginDllName,ButtonImage,FileTemplate,FilePath,"
					+"IsDisabledByHq,CustErr) VALUES ('CareCredit','CareCredit',0,'','','','','','','',0,'')");
				Exec(connection,"INSERT INTO programproperty (ProgramNum,PropertyDesc,PropertyValue,ComputerName,ClinicNum,IsMasked,IsHighSecurity) VALUES "
					+"(1,'CareCreditPartnerCode','1065','',0,0,0),(1,'CareCreditOAuthToken','opaque-token-from-hq','',0,0,0),"
					+"(1,'CareCreditMerchantNumber','5348120000000001','',0,0,0),(1,'QSBatchEnabled','2','',0,0,0)");
			}
			new DataConnection().SetDb("127.0.0.1",DB_NAME,"root","","root","",DatabaseType.MySql,true,DevDbTls.GetSslCa("127.0.0.1"));
			Prefs.RefreshCache();
			Programs.RefreshCache();
			ProgramProperties.RefreshCache();
			//No clinic or provider tables here: those caches are filled from lists (FillClinicsAndProviders), empty unless a test needs them.
			FillCaches(new List<Clinic>(),new List<Provider>());
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_skipReason!=null) {
				return;
			}
			FillCaches(new List<Clinic>(),new List<Provider>());//Leave no clinics behind for other test classes in this process.
		}

		private static void FillCaches(List<Clinic> listClinics,List<Provider> listProviders) {
			Clinics.FillCacheFromTable(OpenPmsDentalBusiness.Crud.ClinicCrud.ListToTable(listClinics));
			Providers.FillCacheFromTable(OpenPmsDentalBusiness.Crud.ProviderCrud.ListToTable(listProviders));
		}

		private static void Exec(MySqlConnection connection,string command) {
			using(MySqlCommand mySqlCommand=new MySqlCommand(command,connection)) {
				mySqlCommand.ExecuteNonQuery();
			}
		}

		[TestMethod]
		public void EnsureRows_InsertsOnceAndKeepsExistingValues() {
			long programNum=CareCreditSettings.GetProgramNum();
			Assert.AreNotEqual(0,programNum);
			Assert.IsTrue(CareCreditSettings.EnsureRows(programNum));
			ProgramProperties.RefreshCache();
			Assert.IsFalse(CareCreditSettings.EnsureRows(programNum),"Nothing left to insert.");
			Assert.AreEqual(0,ProgramProperties.GetWhere(x => x.PropertyDesc=="CareCreditClientSecret" || x.PropertyDesc=="CareCreditClientId").Count,
				"The credentials are the OpenPMS API's: no rows for them.");
			Assert.AreEqual("Sandbox",ProgramProperties.GetValOrDefault(programNum,CareCreditSettings.Environment,0));
			Assert.AreEqual("1065",ProgramProperties.GetValOrDefault(programNum,ProgramProperties.PropertyDescs.CareCredit.CareCreditPartnerCode,0),
				"Existing values are never overwritten.");
		}

		[TestMethod]
		public void Load_TreatsOpenDentalsPartnerCodeAsNotSet() {
			long programNum=CareCreditSettings.GetProgramNum();
			CareCreditSettings.EnsureRows(programNum);
			ProgramProperties.RefreshCache();
			CareCreditConfig config=CareCreditSettings.Load();
			Assert.AreEqual("1065",config.PartnerCode);
			Assert.IsTrue(config.GetProblems().Contains("Enter the partner code Synchrony issued the practice."));
			Assert.IsFalse(config.IsComplete);
			Assert.IsFalse(CareCredit.IsEnabled(),"Disabled: no CareCredit button.");
		}

		[TestMethod]
		public void Schedule_DefaultsAndStoredTimes() {
			Assert.AreEqual(CareCreditSettings.DefaultProcessTime,CareCreditSettings.GetProcessTime(),"Never set: 07:20.");
			Assert.AreEqual(new TimeSpan(6,45,0),CareCreditSettings.GetPullbackTime());
		}

		[TestMethod]
		public void MerchantNumberByClinic_ClinicWithoutItsOwnRowUsesThePractices() {
			Assert.AreEqual(CareCreditTestData.MERCHANT,CareCredit.GetMerchantNumberByClinic(5));
		}

		[TestMethod]
		public void ClaimCompletedForPayment_OnlyOneCallerWinsAPendingRowWithNoPayment() {
			CareCreditWebResponse row=new CareCreditWebResponse();
			row.PatNum=55;
			row.RefNumber="REF-9";
			row.WebToken="S-9";
			row.LastResponseStr="";
			row.MerchantNumber=CareCreditTestData.MERCHANT;
			row.ServiceType=CareCreditServiceType.Prefill;
			row.TransType=CareCreditTransType.Purchase;
			row.ProcessingStatus=CareCreditWebStatus.Pending;
			CareCreditWebResponses.Insert(row);
			DateTime dateTimeCompleted=new DateTime(2026,10,19,7,51,0);
			Assert.AreEqual(1,CareCreditWebResponses.ClaimCompletedForPayment(row.CareCreditWebResponseNum,dateTimeCompleted));
			Assert.AreEqual(0,CareCreditWebResponses.ClaimCompletedForPayment(row.CareCreditWebResponseNum,dateTimeCompleted.AddSeconds(5)),
				"A second process finds the row already completed.");
			CareCreditWebResponse rowDb=CareCreditWebResponses.GetOne(row.CareCreditWebResponseNum);
			Assert.AreEqual(CareCreditWebStatus.Completed,rowDb.ProcessingStatus);
			Assert.AreEqual(dateTimeCompleted,rowDb.DateTimeCompleted);
			//A pending row that already has a payment (the modal purchase window's) is never claimed.
			CareCreditWebResponse rowWithPayment=row.Copy();
			rowWithPayment.PayNum=44;
			rowWithPayment.ProcessingStatus=CareCreditWebStatus.Pending;
			CareCreditWebResponses.Insert(rowWithPayment);
			Assert.AreEqual(0,CareCreditWebResponses.ClaimCompletedForPayment(rowWithPayment.CareCreditWebResponseNum,dateTimeCompleted));
		}

		#region Merchant numbers
		private const string MERCHANT_CLINIC5="5348120000000005";
		private const string MERCHANT_PROV3="5348120000000033";
		private const string MERCHANT_PROV3_CLINIC5="5348120000000035";

		///<summary>Clinics 5 (North) and 6 (South), providers 3 (DrA) and 4 (DrB), in the caches.</summary>
		private static void FillClinicsAndProviders() {
			List<Clinic> listClinics=new List<Clinic>();
			foreach(Tuple<long,string> tuple in new[] { Tuple.Create(5L,"North"),Tuple.Create(6L,"South") }) {
				Clinic clinic=new Clinic();
				clinic.ClinicNum=tuple.Item1;
				clinic.Abbr=tuple.Item2;
				clinic.Description=tuple.Item2;
				listClinics.Add(clinic);
			}
			List<Provider> listProviders=new List<Provider>();
			foreach(Tuple<long,string> tuple in new[] { Tuple.Create(3L,"DrA"),Tuple.Create(4L,"DrB") }) {
				Provider provider=new Provider();
				provider.ProvNum=tuple.Item1;
				provider.Abbr=tuple.Item2;
				listProviders.Add(provider);
			}
			FillCaches(listClinics,listProviders);
		}

		private static void SetClinicMerchantNumber(long clinicNum,string merchantNum) {
			long programNum=CareCreditSettings.GetProgramNum();
			string desc=ProgramProperties.PropertyDescs.CareCredit.CareCreditMerchantNumber;
			VendorCredentials.WriteSetting(programNum,desc,clinicNum,merchantNum);
			ProgramProperties.RefreshCache();
		}

		private static void InsertProviderClinic(long provNum,long clinicNum,string merchantNum,string deaNum="") {
			ProviderClinic providerClinic=new ProviderClinic();
			providerClinic.ProvNum=provNum;
			providerClinic.ClinicNum=clinicNum;
			providerClinic.DEANum=deaNum;
			providerClinic.StateLicense="";
			providerClinic.StateRxID="";
			providerClinic.StateWhereLicensed="";
			providerClinic.CareCreditMerchantId=merchantNum;
			OpenPmsDentalBusiness.Crud.ProviderClinicCrud.Insert(providerClinic);
		}

		private static string GetODExceptionMessage(Action action) {
			try {
				action();
			}
			catch(CodeBase.ODException ex) {
				return ex.Message;
			}
			Assert.Fail("Expected an ODException.");
			return "";
		}

		[TestMethod]
		public void GetMerchantNumber_ClinicRowElsePracticeRow() {
			FillClinicsAndProviders();
			Assert.IsTrue(PrefC.HasClinicsEnabled);
			SetClinicMerchantNumber(5,MERCHANT_CLINIC5);
			Assert.AreEqual(MERCHANT_CLINIC5,CareCredit.GetMerchantNumber(5,3,isProvOverride:false),"The clinic's own row.");
			Assert.AreEqual(CareCreditTestData.MERCHANT,CareCredit.GetMerchantNumber(6,3,isProvOverride:false),"No row for the clinic: the practice's.");
			Assert.AreEqual(CareCreditTestData.MERCHANT,CareCredit.GetMerchantNumber(0,3,isProvOverride:false),"Clinic 0 is the practice.");
			SetClinicMerchantNumber(6,"");
			Assert.AreEqual(CareCreditTestData.MERCHANT,CareCredit.GetMerchantNumber(6,3,isProvOverride:false),"A blank clinic row: the practice's.");
		}

		[TestMethod]
		public void GetMerchantNumber_ClinicsOffUsesThePracticeRow() {
			FillClinicsAndProviders();
			SetClinicMerchantNumber(5,MERCHANT_CLINIC5);//Left from when clinics were on.
			using(MySqlConnection connection=new MySqlConnection(DevDbTls.Apply("Server=127.0.0.1;Port=3306;User ID=root;Password=;Database="+DB_NAME+";Connection Timeout=3"))) {
				connection.Open();
				Exec(connection,"UPDATE preference SET ValueString='1' WHERE PrefName='EasyNoClinics'");
			}
			Prefs.RefreshCache();
			Assert.IsFalse(PrefC.HasClinicsEnabled);
			Assert.AreEqual(CareCreditTestData.MERCHANT,CareCredit.GetMerchantNumber(5,3,isProvOverride:false));
			Assert.AreEqual(CareCreditTestData.MERCHANT,CareCredit.GetMerchantNumber(0,3,isProvOverride:false));
			SetClinicMerchantNumber(0,"");
			StringAssert.Contains(GetODExceptionMessage(() => CareCredit.GetMerchantNumber(5,3,isProvOverride:false)),
				"The practice does not have a CareCredit merchant number");
		}

		[TestMethod]
		public void GetMerchantNumber_ProviderClinicRowElseProviderDefault() {
			FillClinicsAndProviders();
			InsertProviderClinic(3,0,MERCHANT_PROV3);
			InsertProviderClinic(3,5,MERCHANT_PROV3_CLINIC5);
			Assert.AreEqual(MERCHANT_PROV3_CLINIC5,CareCredit.GetMerchantNumber(5,3,isProvOverride:true),"The provider's row for the clinic.");
			Assert.AreEqual(MERCHANT_PROV3,CareCredit.GetMerchantNumber(6,3,isProvOverride:true),"No row for the clinic: the provider's default.");
			Assert.AreEqual(MERCHANT_PROV3,CareCredit.GetMerchantNumber(0,3,isProvOverride:true));
			//A row for clinic 6 kept for the DEA number, with no merchant number, doesn't hide the provider's default.
			InsertProviderClinic(3,6,"",deaNum:"AB1234563");
			Assert.AreEqual(MERCHANT_PROV3,CareCredit.GetMerchantNumber(6,3,isProvOverride:true));
			Assert.AreEqual(MERCHANT_PROV3,CareCredit.GetMerchantNumberByProv(3,6));
			//A provider with no merchant number anywhere.
			string message=GetODExceptionMessage(() => CareCredit.GetMerchantNumber(5,4,isProvOverride:true));
			StringAssert.Contains(message,"'DrB'");
			StringAssert.Contains(message,"does not have a CareCredit merchant number");
		}

		[TestMethod]
		public void GetMerchantNumber_EmptyClosedOrInvalidThrows() {
			FillClinicsAndProviders();
			SetClinicMerchantNumber(0,"");
			string message=GetODExceptionMessage(() => CareCredit.GetMerchantNumber(6,3,isProvOverride:false));
			StringAssert.Contains(message,"'South' does not have a CareCredit merchant number");
			SetClinicMerchantNumber(5,"x"+MERCHANT_CLINIC5);
			message=GetODExceptionMessage(() => CareCredit.GetMerchantNumber(5,3,isProvOverride:false));
			StringAssert.Contains(message,"'North' has a closed CareCredit merchant number");
			SetClinicMerchantNumber(5,"53481200");
			message=GetODExceptionMessage(() => CareCredit.GetMerchantNumber(5,3,isProvOverride:false));
			StringAssert.Contains(message,"not a valid 16-digit number");
			InsertProviderClinic(4,0,"x"+MERCHANT_PROV3);
			message=GetODExceptionMessage(() => CareCredit.GetMerchantNumber(5,4,isProvOverride:true));
			StringAssert.Contains(message,"'DrB' has a closed CareCredit merchant number");
			InsertProviderClinic(4,5,"12345678901234567");
			message=GetODExceptionMessage(() => CareCredit.GetMerchantNumber(5,4,isProvOverride:true));
			StringAssert.Contains(message,"not a valid 16-digit number");
		}

		[TestMethod]
		public void GetMerchantNumsAll_IsDistinctAcrossClinicsAndProviders() {
			SetClinicMerchantNumber(5,MERCHANT_CLINIC5);
			SetClinicMerchantNumber(6,MERCHANT_CLINIC5);//The same account at two clinics.
			SetClinicMerchantNumber(7,"");
			InsertProviderClinic(3,0,MERCHANT_PROV3);
			InsertProviderClinic(3,5,MERCHANT_CLINIC5+" ");//The clinic's account again, typed with a trailing space.
			InsertProviderClinic(4,0,"x"+MERCHANT_PROV3);//Closed: kept, so its open form can be recognized as closed.
			InsertProviderClinic(4,5,"",deaNum:"AB1234563");
			List<string> listMerchantNums=CareCredit.GetMerchantNumsAll();
			CollectionAssert.AreEquivalent(new List<string> { CareCreditTestData.MERCHANT,MERCHANT_CLINIC5,MERCHANT_PROV3,"x"+MERCHANT_PROV3 },listMerchantNums);
			Assert.IsTrue(CareCredit.IsMerchantNumClosed(MERCHANT_PROV3,listMerchantNums));
			Assert.IsFalse(CareCredit.IsMerchantNumClosed(MERCHANT_CLINIC5,listMerchantNums));
		}
		#endregion Merchant numbers
	}
}
