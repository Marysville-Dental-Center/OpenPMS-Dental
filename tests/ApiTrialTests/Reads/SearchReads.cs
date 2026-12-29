// READS-G10: the search of Select Patient (docs/port-notes/READS-S1.md): the list as the window shows it, for each box that somebody can type in, each order and each page.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace ApiTrialTests.Reads {
	public static class SearchReads {
		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Select Patient, the list of a search") { Covers=new[] { "Patients.GetPtDataTable" },Operations=new[] { ApiOperations.SearchPatients },
				Cases=x => GetSearches(x).Select(y => new ReadCase(y.name,() => Show(Patients.GetPtDataTable(y.make()))) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="PatNum" } } }) };
		}

		///<summary>A name says whose data are searched for, never the text itself.</summary>
		private static IEnumerable<(string name,Func<PtTableSearchParams> make)> GetSearches(ReadData readData) {
			List<(string name,Func<PtTableSearchParams> make)> listSearches=new List<(string name,Func<PtTableSearchParams> make)>();
			listSearches.Add(("nothing typed, page 1",() => Make()));
			listSearches.Add(("nothing typed, page 2",() => Make(pageNum:2)));
			listSearches.Add(("Get All",() => Make(isPage:false)));
			listSearches.Add(("Get All, everybody",() => Make(isPage:false,isEverybody:true)));
			listSearches.Add(("guarantors only",() => Make(isGuarantorsOnly:true)));
			listSearches.Add(("nobody has this name",() => Make(lName:"zzzzzz")));
			string clinicNums=string.Join(",",readData.GetClinicNums().Where(x => x>0));
			if(clinicNums!="") {
				listSearches.Add(("the user's clinics",() => Make(clinicNums:clinicNums,isEverybody:true)));
			}
			foreach(PatientSelectSortColumn patientSelectSortColumn in Enum.GetValues<PatientSelectSortColumn>().Where(x => x!=PatientSelectSortColumn.None)) {
				foreach(bool isDescending in new[] { false,true }) {
					listSearches.Add(("by "+patientSelectSortColumn+(isDescending ? ", downwards" : ""),() => {
						PtTableSearchParams ptTableSearchParams=Make(isEverybody:true);
						ptTableSearchParams.SortColumn=patientSelectSortColumn;
						ptTableSearchParams.SortDescending=isDescending;
						return ptTableSearchParams;
					}));
				}
			}
			//Of somebody who has the column filled
			void AddOf(string column,Func<Patient,PtTableSearchParams> make) {
				foreach(long patNum in readData.GetNums("SELECT PatNum FROM patient WHERE PatStatus=0 AND "+column+" ORDER BY PatNum LIMIT 2")) {
					Patient patient=Patients.GetPat(patNum);
					listSearches.Add((column.Split(new[] { '!','>' })[0]+" of patient "+patNum,() => make(patient)));
				}
			}
			AddOf("LName!=''",x => Make(lName:x.LName.Substring(0,Math.Min(3,x.LName.Length))));
			AddOf("FName!=''",x => Make(lName:x.LName.Substring(0,1),fName:x.FName));
			AddOf("HmPhone!=''",x => Make(phone:x.HmPhone));
			AddOf("WirelessPhone!=''",x => Make(phone:x.WirelessPhone));
			AddOf("Address!=''",x => Make(address:x.Address));
			AddOf("City!=''",x => Make(city:x.City));
			AddOf("State!=''",x => Make(state:x.State));
			AddOf("SSN!=''",x => Make(ssn:x.SSN));
			AddOf("Birthdate>'1880-12-31'",x => Make(birthdate:x.Birthdate));
			AddOf("ChartNumber!=''",x => Make(chartNumber:x.ChartNumber));
			AddOf("Email!=''",x => Make(email:x.Email));
			AddOf("BillingType>0",x => Make(billingType:x.BillingType));
			AddOf("SiteNum>0",x => Make(siteNum:x.SiteNum));
			AddOf("PatNum>0",x => Make(patNum:x.PatNum.ToString()));
			AddOf("Guarantor>0",x => Make(initialPatNum:x.PatNum));
			return listSearches;
		}

		///<summary>As the window makes it: with the visits, and the specialty.</summary>
		private static PtTableSearchParams Make(string lName="",string fName="",string phone="",string address="",string city="",string state="",string ssn="",string patNum="",string chartNumber="",
			string email="",DateTime birthdate=default(DateTime),long billingType=0,long siteNum=0,long initialPatNum=0,string clinicNums="",bool isGuarantorsOnly=false,bool isEverybody=false,bool isPage=true,int pageNum=1)
		{
			return new PtTableSearchParams(isPage,lName,fName,phone,address,!isEverybody,city,state,ssn,patNum,chartNumber,billingType,isGuarantorsOnly,isEverybody,birthdate,siteNum,"",email,"","",clinicNums,"","",
				initialPatNum:initialPatNum,showMerged:isEverybody,hasSpecialty:true,hasNextLastVisit:true,pageNum:pageNum);
		}

		///<summary>Every column as text, as the window reads it, with its masks. Without the four that nobody reads (PatientSearches.ColumnsNotAnswered) and without MayOpen, which only the API's table has.</summary>
		private static DataTable Show(DataTable table) {
			DataTable tableShown=new DataTable();
			List<string> listColumns=table.Columns.Cast<DataColumn>().Select(x => x.ColumnName).Where(x => x!="MayOpen" && !PatientSearches.ColumnsNotAnswered.Contains(x)).ToList();
			listColumns.ForEach(x => tableShown.Columns.Add(x,typeof(string)));
			foreach(DataRow dataRow in table.Rows) {
				DataRow dataRowShown=tableShown.NewRow();
				listColumns.ForEach(x => dataRowShown[x]=dataRow[x].ToString());
				dataRowShown["SSN"]=PatientSearches.FormatSsn(dataRow["SSN"].ToString()??"",Patients.IsSsnHidden());
				dataRowShown["Birthdate"]=PatientSearches.FormatBirthdate(dataRow["Birthdate"].ToString()??"",dataRow["age"].ToString()??"",Patients.IsBirthdateHidden());
				tableShown.Rows.Add(dataRowShown);
			}
			return tableShown;
		}
	}
}
