// Select Patient sorted by a column header (docs/specs/patient-select-sort.md; package PATSELECT-SORT; owner, 2026-12-22): which display fields
// sort, the order of each column both ways on the FB-2 scratch database, pages that follow each other in the chosen order, the phone number
// table's search sorted too, and the bug fixes found on the way (that search's pages skipped a patient). Synthetic patients only (a made-up last
// name prefix per test, 555-01xx numbers).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class PatientSelectSortTests {
		private bool _isPhoneTableOn;

		#region Rules (no database)
		[TestMethod]
		public void GetColumn_TheOwnersColumnsSort_OthersDoNot() {
			Assert.AreEqual(PatientSelectSortColumn.PatNum,PatientSelectSorts.GetColumn("PatNum"));
			Assert.AreEqual(PatientSelectSortColumn.LastName,PatientSelectSorts.GetColumn("LastName"));
			Assert.AreEqual(PatientSelectSortColumn.FirstName,PatientSelectSorts.GetColumn("First Name"));
			Assert.AreEqual(PatientSelectSortColumn.Age,PatientSelectSorts.GetColumn("Age"));
			Assert.AreEqual(PatientSelectSortColumn.Status,PatientSelectSorts.GetColumn("Status"));
			Assert.AreEqual(PatientSelectSortColumn.HmPhone,PatientSelectSorts.GetColumn("Hm Phone"));
			Assert.AreEqual(PatientSelectSortColumn.WkPhone,PatientSelectSorts.GetColumn("Wk Phone"));
			Assert.AreEqual(PatientSelectSortColumn.WirelessPhone,PatientSelectSorts.GetColumn("Wireless Ph"));
			foreach(string internalName in new[] { "Pref Name","MI","SSN","Address","Birthdate","City","Email","ChartNum","OtherPhone","",null }) {
				Assert.AreEqual(PatientSelectSortColumn.None,PatientSelectSorts.GetColumn(internalName),"Not one of the owner's columns: "+internalName);
			}
		}

		[TestMethod]
		public void GetOrderBy_None_IsEmpty_AndStatusIsByItsName() {
			Assert.AreEqual("",PatientSelectSorts.GetOrderBy(PatientSelectSortColumn.None,false));
			Assert.AreEqual("",PatientSelectSorts.GetOrderBy(PatientSelectSortColumn.None,true));
			CollectionAssert.AreEqual(new[] { (int)PatientStatus.Archived,(int)PatientStatus.Deceased,(int)PatientStatus.Deleted,(int)PatientStatus.Inactive,
				(int)PatientStatus.NonPatient,(int)PatientStatus.Patient,(int)PatientStatus.Prospective },PatientSelectSorts.GetStatusesByName());
			foreach(PatientSelectSortColumn column in Enum.GetValues(typeof(PatientSelectSortColumn))) {
				if(column==PatientSelectSortColumn.None) {
					continue;
				}
				StringAssert.EndsWith(PatientSelectSorts.GetOrderBy(column,false),"patient.PatNum","Ties end at PatNum, so pages follow each other: "+column);
				Assert.AreNotEqual(PatientSelectSorts.GetOrderBy(column,false),PatientSelectSorts.GetOrderBy(column,true),"The two ways differ: "+column);
			}
		}

		[TestMethod]
		public void SearchParams_AnotherOrder_IsAnotherSearch() {
			PtTableSearchParams paramsA=NewParams("Sample",doLimit:true);
			PtTableSearchParams paramsB=paramsA.Copy();
			Assert.AreEqual(paramsA,paramsB);
			paramsB.SortColumn=PatientSelectSortColumn.Age;
			Assert.AreNotEqual(paramsA,paramsB,"A column chosen searches again.");
			PtTableSearchParams paramsC=paramsB.Copy();
			paramsC.SortDescending=true;
			Assert.AreNotEqual(paramsB,paramsC,"The order reversed searches again.");
		}
		#endregion Rules (no database)

		#region Database
		[TestInitialize]
		public void TestInitialize() {
			_isPhoneTableOn=false;
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_isPhoneTableOn) {
				Prefs.UpdateBool(PrefName.PatientPhoneUsePhonenumberTable,false);
			}
		}

		private static string NewPrefix() {
			return "Zsort"+Guid.NewGuid().ToString("N").Substring(0,6);
		}

		private static PtTableSearchParams NewParams(string lName,bool doLimit,PatientSelectSortColumn column=PatientSelectSortColumn.None,bool isDescending=false,
			int pageNum=1,string phone="")
		{
			PtTableSearchParams ptTableSearchParams=new PtTableSearchParams(doLimit,lName,"",phone,"",false,"","","","","",0,false,true,DateTime.MinValue,0,
				"","","","","","","",showMerged:true,pageNum:pageNum);
			ptTableSearchParams.SortColumn=column;
			ptTableSearchParams.SortDescending=isDescending;
			return ptTableSearchParams;
		}

		private static List<long> Search(PtTableSearchParams ptTableSearchParams) {
			return Patients.GetPtDataTable(ptTableSearchParams).Select().Select(x => PIn.Long(x["PatNum"].ToString())).ToList();
		}

		private static long NewPatient(string lName,string fName,DateTime dateBirth,PatientStatus patientStatus,string hmPhone,string wkPhone,string wirelessPhone) {
			Patient patient=PatientT.CreatePatient(lName:lName,fName:fName,birthDate:dateBirth,patStatus:patientStatus);
			Fb2Db.Execute("UPDATE patient SET HmPhone='"+hmPhone+"',WkPhone='"+wkPhone+"',WirelessPhone='"+wirelessPhone+"' WHERE PatNum="+patient.PatNum);
			return patient.PatNum;
		}

		[TestMethod]
		public void EachColumn_BothWays_SortsTheWholeList() {
			Fb2Db.Begin();
			string prefix=NewPrefix();
			//Made in this order, so their PatNums ascend p1 to p5.
			long p1=NewPatient(prefix+"Delta","Ann",new DateTime(1990,5,1),PatientStatus.Patient,"(555)555-0130","","(555)555-0170");
			long p2=NewPatient(prefix+"Alpha","Eve",new DateTime(2024,1,15),PatientStatus.NonPatient,"","(555)555-0141","(555)555-0110");
			long p3=NewPatient(prefix+"Charlie","Bob",DateTime.MinValue,PatientStatus.Inactive,"(555)555-0110","(555)555-0120","");
			long p4=NewPatient(prefix+"Bravo","Dan",new DateTime(1960,7,20),PatientStatus.Archived,"(555)555-0120","","(555)555-0190");
			long p5=NewPatient(prefix+"Echo","Cat",new DateTime(2024,6,1),PatientStatus.Prospective,"(555)555-0105","(555)555-0101","");
			void Check(PatientSelectSortColumn column,long[] arrayAscending,long[] arrayDescending) {
				CollectionAssert.AreEqual(arrayAscending,Search(NewParams(prefix,true,column)),column+" ascending");
				CollectionAssert.AreEqual(arrayDescending,Search(NewParams(prefix,true,column,isDescending:true)),column+" descending");
				CollectionAssert.AreEqual(arrayAscending,Search(NewParams(prefix,false,column)),column+" ascending, after Get All");
			}
			CollectionAssert.AreEqual(new[] { p2,p4,p3,p1,p5 },Search(NewParams(prefix,true)),"No column chosen: the usual order, by name.");
			Check(PatientSelectSortColumn.PatNum,new[] { p1,p2,p3,p4,p5 },new[] { p5,p4,p3,p2,p1 });
			Check(PatientSelectSortColumn.LastName,new[] { p2,p4,p3,p1,p5 },new[] { p5,p1,p3,p4,p2 });
			Check(PatientSelectSortColumn.FirstName,new[] { p1,p3,p5,p4,p2 },new[] { p2,p4,p5,p3,p1 });
			//Youngest first: the two infants by their birth dates; no birth date last both ways.
			Check(PatientSelectSortColumn.Age,new[] { p5,p2,p1,p4,p3 },new[] { p4,p1,p2,p5,p3 });
			//As the window shows the status: Archived, Inactive, NonPatient, Patient, Prospective.
			Check(PatientSelectSortColumn.Status,new[] { p4,p3,p2,p1,p5 },new[] { p5,p1,p2,p3,p4 });
			//No number last both ways, the two without by name (Bravo before Delta; Charlie before Echo).
			Check(PatientSelectSortColumn.HmPhone,new[] { p5,p3,p4,p1,p2 },new[] { p1,p4,p3,p5,p2 });
			Check(PatientSelectSortColumn.WkPhone,new[] { p5,p3,p2,p4,p1 },new[] { p2,p3,p5,p4,p1 });
			Check(PatientSelectSortColumn.WirelessPhone,new[] { p2,p1,p4,p3,p5 },new[] { p4,p1,p2,p3,p5 });
		}

		///<summary>45 patients of the prefix, first names F01 to F45 in PatNum order; with phone number rows 555555 0101 to 0145 when asked.</summary>
		private static List<long> MakeFortyFive(string prefix,bool hasPhoneRows) {
			List<long> listPatNums=new List<long>();
			for(int i=1;i<=45;i++) {
				string number=(100+i).ToString("0000",System.Globalization.CultureInfo.InvariantCulture);
				long patNum=NewPatient(prefix+"P"+(46-i).ToString("00",System.Globalization.CultureInfo.InvariantCulture),"F"+i.ToString("00",System.Globalization.CultureInfo.InvariantCulture),
					DateTime.MinValue,PatientStatus.Patient,"(555)555-"+number,"","");
				if(hasPhoneRows) {
					Fb2Db.Execute("INSERT INTO phonenumber (PatNum,PhoneNumberVal,PhoneNumberDigits,PhoneType) VALUES ("+patNum+",'(555)555-"+number+"','555555"+number+"',0)");
				}
				listPatNums.Add(patNum);
			}
			return listPatNums;
		}

		[TestMethod]
		public void Pages_FollowTheChosenOrder_AcrossTheWholeList() {
			Fb2Db.Begin();
			string prefix=NewPrefix();
			List<long> listPatNums=MakeFortyFive(prefix,false);
			List<long> listPage1=Search(NewParams(prefix,true,PatientSelectSortColumn.FirstName,isDescending:true,pageNum:1));
			List<long> listPage2=Search(NewParams(prefix,true,PatientSelectSortColumn.FirstName,isDescending:true,pageNum:2));
			List<long> listExpected=Enumerable.Reverse(listPatNums).ToList();//F45 first
			CollectionAssert.AreEqual(listExpected.Take(40).ToList(),listPage1,"Page 1: the 40 highest first names of everyone matching, not of a page.");
			CollectionAssert.AreEqual(listExpected.Skip(40).ToList(),listPage2,"Page 2 goes on where page 1 stopped.");
			//The last names run the other way (P01 is F45): last name ascending is the same order.
			CollectionAssert.AreEqual(listExpected.Take(40).ToList(),Search(NewParams(prefix,true,PatientSelectSortColumn.LastName,pageNum:1)));
		}

		[TestMethod]
		public void PhoneNumberTableSearch_IsSortedToo_AndItsPagesSkipNoOne() {
			Fb2Db.Begin();
			string prefix=NewPrefix();
			List<long> listPatNums=MakeFortyFive(prefix,true);
			Prefs.UpdateBool(PrefName.PatientPhoneUsePhonenumberTable,true);
			_isPhoneTableOn=true;
			List<long> listPage1=Search(NewParams(prefix,true,PatientSelectSortColumn.PatNum,isDescending:true,pageNum:1,phone:"555555"));
			List<long> listPage2=Search(NewParams(prefix,true,PatientSelectSortColumn.PatNum,isDescending:true,pageNum:2,phone:"555555"));
			List<long> listExpected=Enumerable.Reverse(listPatNums).ToList();
			CollectionAssert.AreEqual(listExpected.Take(40).ToList(),listPage1,"The query orders the phone search's page.");
			CollectionAssert.AreEqual(listExpected.Skip(40).ToList(),listPage2);
			//Bug fix: with no column chosen, page 2 started at row 42 (41 a page while 40 show) and had no fixed order.
			List<long> listUsual1=Search(NewParams(prefix,true,pageNum:1,phone:"555555"));
			List<long> listUsual2=Search(NewParams(prefix,true,pageNum:2,phone:"555555"));
			List<long> listByName=Enumerable.Reverse(listPatNums).ToList();//last names P01 (F45) to P45 (F01)
			CollectionAssert.AreEqual(listByName.Take(40).ToList(),listUsual1,"The usual order, by name.");
			CollectionAssert.AreEqual(listByName.Skip(40).ToList(),listUsual2,"Page 2 has the other five: none skipped.");
		}
		#endregion Database
	}
}
