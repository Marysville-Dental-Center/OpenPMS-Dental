// READS-S1 (docs/port-notes/READS-S1.md): the table of Select Patient made from the OpenPMS API's answer against the one read from the database, column by column, for the same patients; and the faults of
// the database's search that go with the move: Next for an empty page, the patient who was open before, an exact phone number decided once for all pages, the discharge date behind a color. On the scratch
// database; synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class PatientSearchCompareTests {
		private static readonly PrefName[] _arrayPrefNames=new[] { PrefName.PatientPhoneUsePhonenumberTable,PrefName.EnterpriseExactMatchPhone,PrefName.EnterpriseExactMatchPhoneNumDigits,PrefName.OmhNy };
		private Dictionary<PrefName,string> _dictPrefsBefore=new Dictionary<PrefName,string>();
		private string _prefix="";

		[TestInitialize]
		public void TestInitialize() {
			Fb2Db.Begin();
			_dictPrefsBefore=_arrayPrefNames.ToDictionary(x => x,x => PrefC.GetString(x));
			_prefix="Zfind"+Guid.NewGuid().ToString("N").Substring(0,6);
		}

		[TestCleanup]
		public void TestCleanup() {
			foreach(KeyValuePair<PrefName,string> pref in _dictPrefsBefore) {
				Prefs.UpdateString(pref.Key,pref.Value);
			}
		}

		private PtTableSearchParams MakeParams(string phone="",long initialPatNum=0,int pageNum=1,bool doLimit=true,string invoiceNumber="",bool hasSpecialty=false) {
			return new PtTableSearchParams(doLimit,_prefix,"",phone,"",false,"","","","","",0,false,true,DateTime.MinValue,0,"","","","","","",invoiceNumber,initialPatNum:initialPatNum,showMerged:true,
				hasSpecialty:hasSpecialty,hasNextLastVisit:true,pageNum:pageNum);
		}

		private long MakePatient(int num,string phoneDigits="") {
			Patient patient=PatientT.CreatePatient(lName:_prefix+num.ToString("00",CultureInfo.InvariantCulture),fName:"Sam",patStatus:PatientStatus.Patient);
			if(phoneDigits!="") {
				Fb2Db.Execute("INSERT INTO phonenumber (PatNum,PhoneNumberVal,PhoneNumberDigits,PhoneType) VALUES ("+patient.PatNum+",'"+phoneDigits+"','"+phoneDigits+"',0)");
			}
			return patient.PatNum;
		}

		private static List<long> GetPatNums(DataTable table) {
			return table.Select().Select(x => PIn.Long(x["PatNum"].ToString())).ToList();
		}

		#region Both ways
		private static DateOnly? ToDate(DateTime date) {
			return date.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(date);
		}

		private static long? ToNum(long num) {
			return num==0 ? (long?)null : num;
		}

		[TestMethod]
		public void EveryColumn_IsTheSame_BothWays() {
			string suffix=_prefix.Substring(5);
			long provNumA=ProviderT.CreateProvider("A"+suffix.Substring(0,4));
			long provNumB=ProviderT.CreateProvider("B"+suffix.Substring(0,4));
			Site site=new Site { Description="School "+suffix };
			OpenPmsDentalBusiness.Crud.SiteCrud.Insert(site);
			Def defSpecialty=new Def { Category=DefCat.ClinicSpecialty,ItemName="Ortho "+suffix };
			defSpecialty.DefNum=OpenPmsDentalBusiness.Crud.DefCrud.Insert(defSpecialty);
			Clinic clinic=ClinicT.CreateClinic("Clinic "+suffix);
			Cache.Refresh(InvalidType.Providers,InvalidType.Sites,InvalidType.Defs);
			Clinics.RefreshCache();
			Patient patientFull=PatientT.CreatePatient(lName:_prefix+"1",fName:"Ann",birthDate:new DateTime(1980,3,4),patStatus:PatientStatus.NonPatient);
			Patient patientBefore=patientFull.Copy();
			patientFull.MiddleI="Q";
			patientFull.Preferred="Annie";
			patientFull.SSN="123456789";
			patientFull.HmPhone="(555)555-0101";
			patientFull.WkPhone="(555)555-0102";
			patientFull.WirelessPhone="(555)555-0103";
			patientFull.Address="1 Example St";
			patientFull.Address2="Apt 2";
			patientFull.City="Exampleton";
			patientFull.State="OR";
			patientFull.Zip="00000";
			patientFull.BillingType=Defs.GetDefsForCategory(DefCat.BillingTypes,true)[0].DefNum;
			patientFull.ChartNumber="C"+suffix;
			patientFull.PriProv=provNumA;
			patientFull.SecProv=provNumB;
			patientFull.SiteNum=site.SiteNum;
			patientFull.ClinicNum=clinic.ClinicNum;
			patientFull.Email="ann@example.com";
			patientFull.Country="Canada";
			patientFull.Ward="W1";
			patientFull.AdmitDate=new DateTime(2026,2,3);
			OpenPmsDentalBusiness.Crud.PatientCrud.Update(patientFull,patientBefore);
			Patient patientEmpty=PatientT.CreatePatient(lName:_prefix+"2",fName:"Ben",patStatus:PatientStatus.Patient);
			Fb2Db.Execute("INSERT INTO deflink (DefNum,FKey,LinkType) VALUES ("+defSpecialty.DefNum+","+patientFull.PatNum+","+(int)DefLinkType.Patient+")");
			DateTime dateNext=DateTime.Today.AddDays(9);
			DateTime dateLast=DateTime.Today.AddDays(-30);
			OpenPmsDentalBusiness.Crud.AppointmentCrud.Insert(new Appointment { PatNum=patientFull.PatNum,AptStatus=ApptStatus.Scheduled,AptDateTime=dateNext.AddHours(9),Pattern="//XX//" });
			OpenPmsDentalBusiness.Crud.AppointmentCrud.Insert(new Appointment { PatNum=patientFull.PatNum,AptStatus=ApptStatus.Complete,AptDateTime=dateLast.AddHours(9),Pattern="//XX//" });
			DataTable tableDirect=Patients.GetPtDataTableFromDatabase(MakeParams(hasSpecialty:true));
			//The facts that the answer has beside the columns are written out here, so that both ways are held against them.
			List<PatientSearchRow> listRows=new List<PatientSearchRow>();
			foreach(Patient patient in new[] { patientFull,patientEmpty }.Select(x => Patients.GetPat(x.PatNum))) {
				bool isFull=patient.PatNum==patientFull.PatNum;
				listRows.Add(new PatientSearchRow {
					PatNum=patient.PatNum,LName=patient.LName,FName=patient.FName,MiddleI=patient.MiddleI,Preferred=patient.Preferred,Birthdate=ToDate(patient.Birthdate),
					Age=patient.Birthdate.Year>1880 ? Patients.DateToAge(patient.Birthdate) : (int?)null,SSN=patient.SSN,HmPhone=patient.HmPhone,WkPhone=patient.WkPhone,WirelessPhone=patient.WirelessPhone,
					Address=patient.Address,Address2=patient.Address2,City=patient.City,State=patient.State,Zip=patient.Zip,Country=patient.Country,PatStatus=patient.PatStatus.ToString(),
					BillingType=ToNum(patient.BillingType),ChartNumber=patient.ChartNumber,PriProv=ToNum(patient.PriProv),SecProv=ToNum(patient.SecProv),SiteNum=ToNum(patient.SiteNum),
					ClinicNum=ToNum(patient.ClinicNum),Email=patient.Email,Ward=patient.Ward,AdmitDate=ToDate(patient.AdmitDate),IsExactMatch=false,MayOpen=true,
					NextVisit=isFull ? DateOnly.FromDateTime(dateNext) : (DateOnly?)null,LastVisit=isFull ? DateOnly.FromDateTime(dateLast) : (DateOnly?)null,Specialty=isFull ? defSpecialty.DefNum : (long?)null,
				});
			}
			DataTable tableApi=PatientSearches.MakeTable(listRows,hasMore:false);
			CollectionAssert.AreEquivalent(tableDirect.Columns.Cast<DataColumn>().Select(x => x.ColumnName).Append("MayOpen").ToList(),tableApi.Columns.Cast<DataColumn>().Select(x => x.ColumnName).ToList());
			Assert.AreEqual(2,tableDirect.Rows.Count);
			for(int i=0;i<2;i++) {
				foreach(string column in tableDirect.Columns.Cast<DataColumn>().Select(x => x.ColumnName).Except(PatientSearches.ColumnsNotAnswered)) {
					Assert.AreEqual(tableDirect.Rows[i][column].ToString(),tableApi.Rows[i][column].ToString(),"row "+i+", "+column);
				}
			}
			foreach(string column in new[] { "BillingType","PriProv","SecProv","site","clinic","Specialty","nextVisit","lastVisit","AdmitDate","age" }) {
				Assert.AreNotEqual("",tableDirect.Rows[0][column].ToString(),column+" is to be compared with a value in it.");
			}
			Assert.IsFalse(PatientSearches.HasMore(tableDirect));
		}
		#endregion Both ways

		#region Faults of the database's search
		[TestMethod]
		public void APageOfExactly40_IsTheLast() {
			for(int i=1;i<=40;i++) {
				MakePatient(i);
			}
			DataTable table=Patients.GetPtDataTable(MakeParams());
			Assert.AreEqual(40,table.Rows.Count);
			Assert.IsFalse(PatientSearches.HasMore(table),"Next was lit, and its page was empty.");
			MakePatient(41);
			table=Patients.GetPtDataTable(MakeParams());
			Assert.AreEqual(40,table.Rows.Count);
			Assert.IsTrue(PatientSearches.HasMore(table));
			Assert.AreEqual(41,Patients.GetPtDataTable(MakeParams(doLimit:false)).Rows.Count);
			PtTableSearchParams ptTableSearchParams=MakeParams(doLimit:false);
			ptTableSearchParams.RowsMax=2;
			Assert.AreEqual(2,Patients.GetPtDataTable(ptTableSearchParams).Rows.Count);
		}

		///<summary>With the phone number table: the patient who was open before stands first, and the pages have everybody once. There were 41 rows, the last of them again on the next page.</summary>
		[TestMethod]
		public void ThePatientWhoWasOpen_IsFirst_AndThePagesHaveEverybodyOnce() {
			Prefs.UpdateBool(PrefName.PatientPhoneUsePhonenumberTable,true);
			List<long> listPatNums=Enumerable.Range(1,45).Select(x => MakePatient(x,"555555"+(100+x).ToString("0000",CultureInfo.InvariantCulture))).ToList();
			long patNumLast=listPatNums[44];
			List<long> listPage1=GetPatNums(Patients.GetPtDataTable(MakeParams(phone:"555555",initialPatNum:patNumLast)));
			List<long> listPage2=GetPatNums(Patients.GetPtDataTable(MakeParams(phone:"555555",initialPatNum:patNumLast,pageNum:2)));
			CollectionAssert.AreEqual(listPatNums.Take(39).Prepend(patNumLast).ToList(),listPage1);
			CollectionAssert.AreEqual(listPatNums.Skip(39).Take(5).ToList(),listPage2);
		}

		///<summary>40 patients have the number itself. The page after them is empty, not one of those whose number only begins with it.</summary>
		[TestMethod]
		public void AnExactPhoneNumber_IsDecidedOnce_ForAllPages() {
			Prefs.UpdateBool(PrefName.PatientPhoneUsePhonenumberTable,true);
			Prefs.UpdateBool(PrefName.EnterpriseExactMatchPhone,true);
			Prefs.UpdateString(PrefName.EnterpriseExactMatchPhoneNumDigits,"10");
			for(int i=1;i<=40;i++) {
				MakePatient(i,"5555550101");
			}
			long patNumLonger=MakePatient(41,"55555501019");
			Assert.AreEqual(40,Patients.GetPtDataTable(MakeParams(phone:"5555550101")).Rows.Count);
			Assert.AreEqual(0,Patients.GetPtDataTable(MakeParams(phone:"5555550101",pageNum:2)).Rows.Count);
			Fb2Db.Execute("DELETE FROM phonenumber WHERE PhoneNumberDigits='5555550101'");
			CollectionAssert.AreEqual(new List<long> { patNumLonger },GetPatNums(Patients.GetPtDataTable(MakeParams(phone:"5555550101"))),"Nobody has it: the numbers that begin with it.");
		}

		///<summary>New York's mental health offices: who is discharged is black, whether or not the list has the column with the date.</summary>
		[TestMethod]
		public void WhoIsDischarged_IsBlack_WithoutTheColumnToo() {
			Prefs.UpdateBool(PrefName.OmhNy,true);
			Assert.IsFalse(DisplayFields.IsInUse(DisplayFieldCategory.PatientSelect,"DischargeDate"),"The test is about a list without it.");
			long patNum=MakePatient(1);
			Fb2Db.Execute("UPDATE patient SET AdmitDate='2026-02-03' WHERE PatNum="+patNum);
			Assert.AreEqual("ORANGE",Patients.GetPtDataTable(MakeParams()).Rows[0]["RecallPastDue"]);
			EhrPatients.Refresh(patNum);//makes the row
			Fb2Db.Execute("UPDATE ehrpatient SET DischargeDate='2026-03-04' WHERE PatNum="+patNum);
			Assert.AreEqual("BLACK",Patients.GetPtDataTable(MakeParams()).Rows[0]["RecallPastDue"]);
		}
		#endregion Faults of the database's search
	}
}
