// API-READS, RD-2 (docs/port-notes/READS-RECALLS.md, sections 10 and 11): the receivers of postcards (listPatientsForMailing) and the patients to export (listPatientsForExport) through the OpenPMS API: what is
// asked, and the answers made into the tables that the windows draw today.
// By the switch of the area (ApiRouting.AreasReadInThisBuild).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Email;

namespace OpenPmsDentalBusiness.Api.PatientLists {
	///<summary>The filters of the window that chooses the receivers of postcards. Lists: empty for all.</summary>
	public sealed class MailingListFilter {
		public IReadOnlyList<PatientStatus> PatStatuses { get; set; }=Array.Empty<PatientStatus>();
		public IReadOnlyList<long> BillingTypes { get; set; }=Array.Empty<long>();
		///<summary>Null: any.</summary>
		public ContactMethod? PreferContactMethod { get; set; }
		public int AgeFrom { get; set; }
		public int AgeTo { get; set; }=AGE_MAX;
		///<summary>"Hide patients seen since": only those whose last visit was before this day, or who had none. MinValue: no limit.</summary>
		public DateTime DateNotSeenSince { get; set; }
		///<summary>"Hide patients not seen since": only those whose last visit was on this day or later. MinValue: no limit.</summary>
		public DateTime DateSeenSince { get; set; }
		public bool IsWithoutNextAppointment { get; set; }
		public IReadOnlyList<long> ClinicNums { get; set; }=Array.Empty<long>();
		///<summary>The oldest age that the API takes.</summary>
		public const int AGE_MAX=999;
	}

	public static class MailingListReads {
		public static List<(string name,string? value)> OfReceivers(MailingListFilter mailingListFilter) {
			return ListAnswers.Without(
				("PatStatuses",string.Join(",",mailingListFilter.PatStatuses.Distinct())),
				("BillingTypes",ListAnswers.ToText(mailingListFilter.BillingTypes)),
				("PreferContactMethod",mailingListFilter.PreferContactMethod?.ToString()),
				("AgeFrom",mailingListFilter.AgeFrom<=0 ? null : mailingListFilter.AgeFrom.ToString(CultureInfo.InvariantCulture)),
				("AgeTo",mailingListFilter.AgeTo>=MailingListFilter.AGE_MAX ? null : mailingListFilter.AgeTo.ToString(CultureInfo.InvariantCulture)),
				("SeenSince",mailingListFilter.DateSeenSince.Year<1880 ? null : ListAnswers.ToText(mailingListFilter.DateSeenSince)),
				("NotSeenSince",mailingListFilter.DateNotSeenSince.Year<1880 ? null : ListAnswers.ToText(mailingListFilter.DateNotSeenSince)),
				("WithoutNextAppointment",mailingListFilter.IsWithoutNextAppointment ? "true" : null),
				("ClinicNums",ListAnswers.ToText(mailingListFilter.ClinicNums)));
		}

		///<summary>With the columns of Patients.GetPatientsWithFirstLastAppointments and the guarantor (0 when that record is gone), in the API's order. A date that is not there is DBNull, also a birth date that the user may not see.</summary>
		public static DataTable ReadReceivers(JsonObject jsonObject) {
			DataTable table=new DataTable();
			foreach(string name in new[] { "PatNum","FName","LName","Email","PatStatus","PreferContactMethod","ClinicNum","Preferred","Address","Address2","City","State","Zip","Country","NextAptNum",
				"Guarantor","GuarantorLName","GuarantorFName","GuarantorPreferred" })
			{
				table.Columns.Add(name);
			}
			foreach(string name in new[] { "Birthdate","DateTimeLastApt","DateTimeNextApt" }) {
				table.Columns.Add(name,typeof(DateTime));
			}
			foreach(PatientsForMailingItemsItem item in ListAnswers.Read<PatientsForMailing>(ApiOperations.ListPatientsForMailing,jsonObject).Items) {
				DataRow row=table.NewRow();
				row["PatNum"]=ToText(item.PatNum);
				row["FName"]=item.FName;
				row["LName"]=item.LName;
				row["Email"]=item.Email;
				row["PatStatus"]=ToText((int)ApiEmail.ParseEnum(item.PatStatus,PatientStatus.Patient));
				row["PreferContactMethod"]=ToText((int)ApiEmail.ParseEnum(item.PreferContactMethod,ContactMethod.None));
				row["ClinicNum"]=ToText(item.ClinicNum??0);
				row["Preferred"]=item.Preferred;
				row["Address"]=item.Address;
				row["Address2"]=item.Address2;
				row["City"]=item.City;
				row["State"]=item.State;
				row["Zip"]=item.Zip;
				row["Country"]=item.Country;
				row["NextAptNum"]=item.NextAptNum==null ? "" : ToText(item.NextAptNum.Value);
				row["Guarantor"]=ToText(item.Guarantor??0);
				row["GuarantorLName"]=item.GuarantorLName;
				row["GuarantorFName"]=item.GuarantorFName;
				row["GuarantorPreferred"]=item.GuarantorPreferred;
				SetDate(row,"Birthdate",item.Birthdate);
				SetDate(row,"DateTimeLastApt",item.DateLastVisit);
				SetDate(row,"DateTimeNextApt",item.DateNextAppointment);
				table.Rows.Add(row);
			}
			return table;
		}

		private static void SetDate(DataRow row,string name,DateOnly? date) {
			if(date!=null) {
				row[name]=ListAnswers.ToDate(date);
			}
		}

		///<summary>As Patients.GetExportList is asked. In the body, as names never stand in an address. Keys: 0 for all.</summary>
		public static PatientsForExportQuery OfExport(long patNum,string firstName,string lastName,long provNum,long clinicNum,long siteNum,int offset=0) {
			return new PatientsForExportQuery { PatNum=ToKey(patNum),FName=firstName=="" ? null : firstName,LName=lastName=="" ? null : lastName,PriProv=ToKey(provNum),ClinicNum=ToKey(clinicNum),SiteNum=ToKey(siteNum),
				Offset=offset==0 ? (int?)null : offset };
		}

		///<summary>With the columns of Patients.GetExportList, in the API's order; the names of provider, clinic and site are those of the lists in memory. hasMore: ask on from the number of rows read so far.</summary>
		public static DataTable ReadExport(JsonObject jsonObject,out bool hasMore) {
			PatientsForExport patientsForExport=ListAnswers.Read<PatientsForExport>(ApiOperations.ListPatientsForExport,jsonObject);
			DataTable table=new DataTable();
			table.Columns.Add("PatNum",typeof(long));
			foreach(string name in new[] { "FName","LName","Provider","Clinic","Site" }) {
				table.Columns.Add(name);
			}
			foreach(PatientsForExportItemsItem item in patientsForExport.Items) {
				table.Rows.Add(item.PatNum,item.FName,item.LName,Providers.GetAbbr(item.PriProv),Clinics.GetDesc(item.ClinicNum??0),Sites.GetDescription(item.SiteNum??0));
			}
			hasMore=patientsForExport.HasMore;
			return table;
		}

		private static long? ToKey(long key) => key>0 ? key : (long?)null;

		private static string ToText(long value) => value.ToString(CultureInfo.InvariantCulture);
	}
}
