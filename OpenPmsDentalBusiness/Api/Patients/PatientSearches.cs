// READS-S1 (docs/specs/api-reads.md, section 15.4; docs/port-notes/READS-S1.md): the search of Select Patient through searchPatients. The answer has facts; the names and words are made here, column by
// column as Patients.GetPtDataTable makes them from the database, so that the window draws the same table either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	///<summary>The texts of a search as they were typed: those of PtTableSearchParams are made for SQL.</summary>
	public sealed class PatientSearchTexts {
		public string LName="";
		public string FName="";
		///<summary>As the program writes phone numbers.</summary>
		public string Phone="";
		public string Address="";
		public string City="";
		public string State="";
		public string Ssn="";
		public string PatNum="";
		public string ChartNumber="";
		public string SubscriberId="";
		public string Email="";
		public string Country="";
		public string ClinicNums="";
		public string InvoiceNumber="";
	}

	public static class PatientSearches {
		///<summary>A page of the window.</summary>
		public const int ROWS_PAGE=40;
		///<summary>The most that one answer has.</summary>
		public const int ROWS_MANY=1000;
		private const int CLINICS_MAX=1000;
		private const string HAS_MORE="HasMore";
		private static readonly string[] _arrayColumns=new[] {
			"PatNum","LName","FName","MiddleI","Preferred","Birthdate","SSN","HmPhone","WkPhone","Address","Address2","PatStatus","BillingType","ChartNumber","City","State","Zip","PriProv","SiteNum","Email",
			"Country","ClinicNum","SecProv","WirelessPhone","TxtMsgOk","DateFirstVisit","MedUrgNote","CreditType","Ward","AdmitDate","isExactMatch","Specialty","OtherPhone","RegKey","StatementNum",
			"age","clinic","site","lastVisit","nextVisit","DischargeDate",
		};

		///<summary>The columns of Patients.GetPtDataTable that searchPatients does not answer and nobody who gets the table reads.</summary>
		public static IReadOnlyList<string> ColumnsNotAnswered { get; }=new[] { "TxtMsgOk","DateFirstVisit","MedUrgNote","CreditType" };

		#region The question
		///<summary>What the API is asked, without Offset and Limit. Null when nobody can match (a number that is none, a text longer than any), and nothing needs to be asked.</summary>
		public static PatientSearch? MakeRequest(PtTableSearchParams ptTableSearchParams) {
			PatientSearchTexts texts=ptTableSearchParams.Texts;
			if(!TryGetNum(texts.PatNum,out long? patNum) || !TryGetNum(texts.InvoiceNumber,out long? invoiceNumber)) {
				return null;
			}
			//The most that the specification takes; no column holds more.
			if(new[] { texts.LName,texts.FName,texts.Address,texts.City,texts.State,texts.Ssn,texts.ChartNumber,texts.Email }.Any(x => x.Length>100)
				|| new[] { texts.Country,texts.SubscriberId,ptTableSearchParams.ClaimNumberTyped }.Any(x => x.Length>255) || texts.Phone.Length>30)
			{
				return null;
			}
			bool isOmhNy=PrefC.GetBool(PrefName.OmhNy);
			List<string> listParts=new List<string>();
			if((ptTableSearchParams.HasNextLastVisit && ptTableSearchParams.DoLimit) || isOmhNy) {
				listParts.Add("Visits");
			}
			if(ptTableSearchParams.HasSpecialty) {
				listParts.Add("Specialty");
			}
			if(isOmhNy) {
				listParts.Add("Admission");//with the discharge date
			}
			else if(DisplayFields.IsInUse(DisplayFieldCategory.PatientSelect,"DischargeDate")) {
				listParts.Add("Discharge");
			}
			DateTime birthdate=ptTableSearchParams.Birthdate;
			PatientSearch patientSearch=new PatientSearch {
				LName=ToNull(texts.LName),
				LNameAnywhere=ToNull(texts.LName)!=null && !ptTableSearchParams.DoLimit ? true : (bool?)null,
				FName=ToNull(texts.FName),
				Phone=ToNull(texts.Phone),
				Address=ToNull(texts.Address),
				City=ToNull(texts.City),
				State=ToNull(texts.State),
				Country=ToNull(texts.Country),
				Birthdate=birthdate.Year<1880 || birthdate.Year>2100 ? (DateOnly?)null : DateOnly.FromDateTime(birthdate),
				SSN=ToNull(texts.Ssn),
				PatNum=patNum,
				ChartNumber=ToNull(texts.ChartNumber),
				Email=ToNull(texts.Email),
				SubscriberID=ToNull(texts.SubscriberId),
				InvoiceNumber=invoiceNumber,
				ClaimNumber=ToNull(ptTableSearchParams.ClaimNumberTyped),
				BillingType=ptTableSearchParams.BillingType==0 ? (long?)null : ptTableSearchParams.BillingType,
				SiteNum=ptTableSearchParams.SiteNum==0 ? (long?)null : ptTableSearchParams.SiteNum,
				PatNums=ptTableSearchParams.ListExplicitPatNums.Count==0 ? null : ptTableSearchParams.ListExplicitPatNums,
				IncludeInactive=!ptTableSearchParams.HideInactive,
				IncludeArchived=ptTableSearchParams.ShowArchived,
				IncludeMerged=ptTableSearchParams.ShowMerged,
				GuarantorsOnly=ptTableSearchParams.GuarOnly,
				InitialPatNum=ptTableSearchParams.InitialPatNum==0 || !ptTableSearchParams.DoLimit ? (long?)null : ptTableSearchParams.InitialPatNum,
				Sort=ToSort(ptTableSearchParams.SortColumn),
				SortDescending=ptTableSearchParams.SortColumn==PatientSelectSortColumn.None ? (bool?)null : ptTableSearchParams.SortDescending,
				Parts=listParts.Count==0 ? null : listParts,
			};
			if(texts.ClinicNums=="") {
				patientSearch.AllClinics=true;//who asks here has decided it: without it the API may leave out patients, and two of one name would look like one
			}
			else {
				List<long> listClinicNums=texts.ClinicNums.Split(',').Select(x => PIn.Long(x)).Where(x => x>0).Distinct().ToList();
				if(listClinicNums.Count>0 && listClinicNums.Count<=CLINICS_MAX) {//else the API takes the clinics of the user, which are those of the window
					patientSearch.ClinicNums=listClinicNums;
				}
			}
			return patientSearch;
		}

		private static string? ToNull(string text) {
			return text=="" ? null : text;
		}

		///<summary>As DbHelper.LongBetween: a text that is no number above 0 is nobody's number.</summary>
		private static bool TryGetNum(string text,out long? num) {
			num=null;
			if(text=="") {
				return true;
			}
			if(!long.TryParse(text,out long value) || value<=0) {
				return false;
			}
			num=value;
			return true;
		}

		private static string? ToSort(PatientSelectSortColumn patientSelectSortColumn) {
			return patientSelectSortColumn switch {
				PatientSelectSortColumn.None => null,
				PatientSelectSortColumn.LastName => "LName",
				PatientSelectSortColumn.FirstName => "FName",
				PatientSelectSortColumn.Status => "PatStatus",
				_ => patientSelectSortColumn.ToString(),
			};
		}
		#endregion The question

		#region Asking
		///<summary>For a screen, off the window's thread. Throws ApiException.</summary>
		public static async Task<PatientSearchResult> ReadAsync(PatientSearch patientSearch,CancellationToken cancellationToken) {
			ApiSession apiSession=ApiRows.FuncGetSessionOverride!=null ? ApiRows.FuncGetSessionOverride() : await ApiConnection.GetSessionAsync(cancellationToken).ConfigureAwait(false);
			ApiCall apiCall=new ApiCall(ApiOperations.SearchPatients) { Body=patientSearch,CancellationToken=cancellationToken };
			return (await apiSession.SendAsync<PatientSearchResult>(apiCall).ConfigureAwait(false)).Value!;
		}

		///<summary>Behind Patients.GetPtDataTable, on the caller's thread: all that match, or the page. Throws ApiException.</summary>
		public static DataTable ReadTable(PtTableSearchParams ptTableSearchParams) {
			PatientSearch? patientSearch=MakeRequest(ptTableSearchParams);
			if(patientSearch==null) {
				return MakeTable(new PatientSearchRow[0],false);
			}
			PatientSearchRows patientSearchRows=new PatientSearchRows();
			int rowsMax=ptTableSearchParams.DoLimit ? ROWS_PAGE : ptTableSearchParams.RowsMax;
			patientSearch.Offset=ptTableSearchParams.DoLimit ? (ptTableSearchParams.PageNum-1)*ROWS_PAGE : 0;
			do {
				patientSearch.Limit=rowsMax==0 ? ROWS_MANY : rowsMax;
				patientSearchRows.Add(SetupListCalls.Send<PatientSearchResult>(new ApiCall(ApiOperations.SearchPatients) { Body=patientSearch }).Value!,patientSearch);
			}
			while(patientSearchRows.HasMore && rowsMax==0);
			return MakeTable(patientSearchRows.Rows,patientSearchRows.HasMore);
		}

		///<summary>Names are searched for by their start, and an apostrophe can be stored as either kind. Null for a name without a start to search for.</summary>
		private static string? ToStart(string name) {
			string start=name.Split('\'','\u2018','\u2019')[0].TrimEnd();
			return start=="" ? null : start.Replace("\\","\\\\").Replace("%","\\%").Replace("_","\\_");//else they stand for any text
		}

		///<summary>Behind Patients.GetListByName: every patient but the deleted ones with this last and first name, with status and, where the user may see it, birth date; the other columns stay empty.
		///The names go in the body, not in the address. Throws ApiException.</summary>
		public static List<Patient> FindByName(string lName,string fName) {
			return ReadPatients(new PatientSearch { LName=ToStart(lName),FName=ToStart(fName),LNameAnywhere=false,AllClinics=true,
				IncludeInactive=true,IncludeArchived=true/*the deceased come with them*/,IncludeMerged=true,Limit=ROWS_MANY,Offset=0 })
				.FindAll(x => DatabaseText.IsSame(x.LName,lName) && DatabaseText.IsSame(x.FName,fName));//the search takes the preferred name, too
		}

		///<summary>READS-CLINICAL: behind Patients.GetListPatNumsByNameAndBirthday, with its rule: the whole last name, the whole first name (or a part of it), capitals, accents and the kind of apostrophe do not count; no
		///archived or deleted patient. The names go in the body, not in the address. Throws ApiException.</summary>
		public static List<long> FindByNameAndBirthday(string lName,string fName,DateTime birthdate,bool isPreferredMatch,bool isExactMatch,long clinicNum) {
			static string Straighten(string? name) => (name??"").Replace('\u2018','\'').Replace('\u2019','\'');
			if(birthdate.Year<1880) {//nobody is found by a birthday that is not known
				return new List<long>();
			}
			lName=Straighten(lName);
			fName=Straighten(fName);
			PatientSearch patientSearch=new PatientSearch { LName=ToStart(lName),FName=isExactMatch ? ToStart(fName) : null,Birthdate=DateOnly.FromDateTime(birthdate),LNameAnywhere=false,AllClinics=true,
				IncludeInactive=true,IncludeArchived=true,IncludeMerged=true,Limit=ROWS_MANY,Offset=0 };
			List<long> listPatNums=new List<long>();
			while(true) {
				PatientSearchResult patientSearchResult=SetupListCalls.Send<PatientSearchResult>(new ApiCall(ApiOperations.SearchPatients) { Body=patientSearch }).Value!;
				bool IsFirstName(string? name) => isExactMatch ? DatabaseText.IsSame(Straighten(name),fName) : DatabaseText.Contains(Straighten(name),fName);
				listPatNums.AddRange(patientSearchResult.Items.Where(x => x.PatStatus!=nameof(PatientStatus.Archived)/*the deceased come with them*/ && DatabaseText.IsSame(Straighten(x.LName),lName) && (IsFirstName(x.FName) || isPreferredMatch && IsFirstName(x.Preferred))
					&& (clinicNum<0 || (x.ClinicNum??0)==clinicNum)).Select(x => x.PatNum));
				if(!patientSearchResult.HasMore || patientSearchResult.Items.Count==0) {
					return listPatNums.Distinct().OrderBy(x => x).ToList();
				}
				patientSearch.Offset+=patientSearchResult.Items.Count;
			}
		}

		///<summary>READS-FORMS: behind PatientEmailRule.GetOtherWithEmail: every patient but the deleted ones whose address this may be, with name, status, address and, where the user may see it,
		///birth date. The caller compares the addresses. The address goes in the body, not in the URL, and no permission is needed. Throws ApiException.</summary>
		public static List<Patient> FindByEmail(string email) {
			email=email.TrimEnd();//blanks at the end do not count in the rule, and they do in the search
			PatientSearch patientSearch=new PatientSearch { Email=email.Replace("\\","\\\\").Replace("%","\\%").Replace("_","\\_"),AllClinics=true,
				IncludeInactive=true,IncludeArchived=true/*the deceased come with them*/,IncludeMerged=true,Limit=ROWS_MANY,Offset=0 };
			return email=="" ? new List<Patient>() : ReadPatients(patientSearch);
		}

		///<summary>All that match, with what FindByEmail and FindByName say.</summary>
		private static List<Patient> ReadPatients(PatientSearch patientSearch) {
			List<Patient> listPatients=new List<Patient>();
			while(true) {
				PatientSearchResult patientSearchResult=SetupListCalls.Send<PatientSearchResult>(new ApiCall(ApiOperations.SearchPatients) { Body=patientSearch }).Value!;
				foreach(PatientSearchRow row in patientSearchResult.Items) {
					if(!Enum.TryParse(row.PatStatus,out PatientStatus patStatus)) {
						throw ApiRowValues.MakeInvalidAnswer(ApiOperations.SearchPatients.OperationId,nameof(PatientSearchRow.PatStatus));
					}
					listPatients.Add(new Patient { PatNum=row.PatNum,LName=row.LName,FName=row.FName,PatStatus=patStatus,Email=row.Email??"",Birthdate=row.Birthdate?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue });
				}
				if(!patientSearchResult.HasMore || patientSearchResult.Items.Count==0) {
					return listPatients;
				}
				patientSearch.Offset+=patientSearchResult.Items.Count;
			}
		}

		///<summary>READS-MAIN: for another program that names a patient by the Social Security number. Of several the one with the lowest number; null for none. Throws ApiException.</summary>
		public static Patient? FindBySsn(string ssn) {
			PatientSearch patientSearch=new PatientSearch { SSN=ssn,AllClinics=true,IncludeArchived=true,IncludeInactive=true,Limit=ROWS_PAGE };
			List<PatientSearchRow> listRows=SetupListCalls.Send<PatientSearchResult>(new ApiCall(ApiOperations.SearchPatients) { Body=patientSearch }).Value!.Items;
			return listRows.Count==0 ? null : ApiRows.Get<Patient>(listRows.Min(x => x.PatNum));
		}
		#endregion Asking

		#region The table
		///<summary>With the columns of Patients.GetPtDataTable, and MayOpen, which the window asked the database for when somebody was chosen.</summary>
		public static DataTable MakeTable(IEnumerable<PatientSearchRow> enumerableRows,bool hasMore) {
			bool isOmhNy=PrefC.GetBool(PrefName.OmhNy);
			DataTable table=new DataTable("table");
			foreach(string column in _arrayColumns.Append("MayOpen")) {
				table.Columns.Add(column,typeof(string));
			}
			if(isOmhNy) {
				table.Columns.Add("RecallPastDue",typeof(string));
			}
			foreach(PatientSearchRow row in enumerableRows) {
				DataRow dataRow=table.NewRow();
				dataRow["PatNum"]=ToText(row.PatNum);
				dataRow["LName"]=row.LName;
				dataRow["FName"]=row.FName;
				dataRow["MiddleI"]=row.MiddleI;
				dataRow["Preferred"]=row.Preferred;
				dataRow["age"]=row.Age?.ToString(CultureInfo.CurrentCulture);
				dataRow["Birthdate"]=ToText(row.Birthdate);
				dataRow["SSN"]=row.SSN;
				dataRow["HmPhone"]=row.HmPhone;
				dataRow["WkPhone"]=row.WkPhone;
				dataRow["WirelessPhone"]=row.WirelessPhone;
				dataRow["Address"]=row.Address;
				dataRow["Address2"]=row.Address2;
				dataRow["PatStatus"]=row.PatStatus;
				dataRow["BillingType"]=Defs.GetName(DefCat.BillingTypes,row.BillingType??0);
				dataRow["ChartNumber"]=row.ChartNumber;
				dataRow["City"]=row.City;
				dataRow["State"]=row.State;
				dataRow["Zip"]=row.Zip;
				dataRow["PriProv"]=Providers.GetAbbr(row.PriProv??0);
				dataRow["SecProv"]=Providers.GetAbbr(row.SecProv??0);
				dataRow["site"]=Sites.GetDescription(row.SiteNum??0);
				dataRow["Email"]=row.Email;
				dataRow["Country"]=row.Country;
				dataRow["ClinicNum"]=ToText(row.ClinicNum??0);
				dataRow["clinic"]=Clinics.GetAbbr(row.ClinicNum??0);
				dataRow["StatementNum"]=row.StatementNum==null ? "" : ToText(row.StatementNum.Value);
				dataRow["nextVisit"]=ToText(row.NextVisit);
				dataRow["lastVisit"]=ToText(row.LastVisit);
				dataRow["isExactMatch"]=row.IsExactMatch==true ? "1" : "0";
				dataRow["Specialty"]=row.Specialty==null ? "" : Defs.GetName(DefCat.ClinicSpecialty,row.Specialty.Value);
				dataRow["Ward"]=row.Ward;
				dataRow["AdmitDate"]=ToText(row.AdmitDate);
				dataRow["DischargeDate"]=ToText(row.DischargeDate);
				dataRow["MayOpen"]=row.MayOpen==true ? "1" : "0";
				if(isOmhNy) {
					dataRow["RecallPastDue"]=GetRecallPastDue(row);
				}
				table.Rows.Add(dataRow);
			}
			SetHasMore(table,hasMore);
			return table;
		}

		///<summary>What colours the row for New York's mental health offices, as Patients.GetPtDataTable says it.</summary>
		private static string GetRecallPastDue(PatientSearchRow row) {
			if(row.AdmissionExamDone==true) {
				return row.RecallTypeNumDue==null ? "BLACK" : RecallTypes.GetDescription(row.RecallTypeNumDue.Value);
			}
			return (row.DischargeDate??DateOnly.MinValue)>(row.AdmitDate??DateOnly.MinValue) ? "BLACK" : "ORANGE";
		}

		private static string ToText(long num) {
			return num.ToString(CultureInfo.InvariantCulture);
		}

		private static string ToText(DateOnly? dateOnly) {
			return dateOnly==null || dateOnly.Value.Year<=1880 ? "" : dateOnly.Value.ToDateTime(TimeOnly.MinValue).ToShortDateString();
		}

		///<summary>Whether more patients match after those of the table. Without the word (an older Middle Tier): when the page is full.</summary>
		public static bool HasMore(DataTable table) {
			return table.ExtendedProperties[HAS_MORE] is bool hasMore ? hasMore : table.Rows.Count>=ROWS_PAGE;
		}

		public static void SetHasMore(DataTable table,bool hasMore) {
			table.ExtendedProperties[HAS_MORE]=hasMore;
		}
		#endregion The table

		#region What is masked
		///<summary>The number as the window shows it. One that came masked gets the dashes that the whole number has.</summary>
		public static string FormatSsn(string ssn,bool isMasked) {
			return ssn.Length>4 && ssn.StartsWith("x",StringComparison.Ordinal) && Patients.IsSSNMasked(ssn) ? Patients.SSNFormatHelper(ssn.Replace("-","",StringComparison.Ordinal).Replace('x','0'),true) : Patients.SSNFormatHelper(ssn,isMasked);
		}

		///<summary>The birth date as the window shows it. Without one, an age says that there is one and that it is masked.</summary>
		public static string FormatBirthdate(string birthdate,string age,bool isMasked) {
			return birthdate=="" && age!="" ? Patients.DOBFormatHelper(new DateTime(2000,12,31),true) : Patients.DOBFormatHelper(PIn.Date(birthdate),isMasked);
		}
		#endregion What is masked
	}

	///<summary>The pages of one search put together, each patient once: a patient whose name was changed meanwhile can stand in two of them.</summary>
	internal sealed class PatientSearchRows {
		private readonly HashSet<long> _hashSetPatNums=new HashSet<long>();
		private readonly List<PatientSearchRow> _listRows=new List<PatientSearchRow>();
		public IReadOnlyList<PatientSearchRow> Rows => _listRows;
		public bool HasMore { get; private set; }

		///<summary>patientSearch then asks for the next page.</summary>
		public void Add(PatientSearchResult patientSearchResult,PatientSearch patientSearch) {
			_listRows.AddRange(patientSearchResult.Items.Where(x => _hashSetPatNums.Add(x.PatNum)));
			patientSearch.Offset=(patientSearch.Offset??0)+patientSearchResult.Items.Count;
			HasMore=patientSearchResult.HasMore && patientSearchResult.Items.Count>0;
		}
	}
}
