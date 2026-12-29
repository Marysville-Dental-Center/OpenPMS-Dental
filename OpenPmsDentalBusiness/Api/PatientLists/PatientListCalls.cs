// API-READS, RD-2 (docs/port-notes/READS-RECALLS.md, part 7): the lists that a button of staff asks for (A/R Manager, Patient Status Setter, receivers of postcards, patients to export), in all their pages. Each
// waits for the answer and throws ApiException; a list is given whole or not at all.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbPatient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsDentalBusiness.Api.PatientLists {
	public static class PatientListCalls {
		///<summary>With the pages' own limit of 1,000 rows more than any practice has: an answer that says forever that there is more is not used.</summary>
		private const int PAGES_MAX=1000;

		///<summary>As Patients.GetAgingList with SetDateBalBegan: the accounts of the clinic when clinics are in use (0 those without), else all.</summary>
		public static List<PatAging> GetReceivableAccounts(long clinicNum) {
			return ReadPages(ApiOperations.ListReceivableAccounts,ReceivableReads.OfAccounts(PrefC.HasClinicsEnabled ? new[] { clinicNum } : Array.Empty<long>()),ReceivableReads.ReadAccounts)
				.SelectMany(x => x).DistinctBy(x => x.PatNum).ToList();
		}

		///<summary>As Patients.GetPatsToChangeStatus, without the merged patients.</summary>
		public static List<DbPatient> GetPatientsForStatus(PatientStatus patientStatus,DateTime dateSince,bool isWithoutTreatmentPlanned,bool isWithoutCompleted,bool isWithoutAppointments,
			IReadOnlyList<long> listClinicNums)
		{
			return ReadPages(ApiOperations.ListPatientsForStatus,ReceivableReads.OfPatientsForStatus(patientStatus,dateSince,isWithoutTreatmentPlanned,isWithoutCompleted,isWithoutAppointments,listClinicNums),
				ReceivableReads.ReadPatientsForStatus).SelectMany(x => x).DistinctBy(x => x.PatNum).ToList();
		}

		///<summary>As Patients.GetPatientsWithFirstLastAppointments.</summary>
		public static DataTable GetReceivers(MailingListFilter mailingListFilter) {
			return Merge(ReadPages(ApiOperations.ListPatientsForMailing,MailingListReads.OfReceivers(mailingListFilter),MailingListReads.ReadReceivers));
		}

		///<summary>As Patients.GetExportList. Keys: 0 for all.</summary>
		public static DataTable GetExport(long patNum,string firstName,string lastName,long provNum,long clinicNum,long siteNum) {
			List<DataTable> listTables=new List<DataTable>();
			bool hasMore=true;
			while(hasMore) {
				ApiCall apiCall=new ApiCall(ApiOperations.ListPatientsForExport) { Body=MailingListReads.OfExport(patNum,firstName,lastName,provNum,clinicNum,siteNum,listTables.Sum(x => x.Rows.Count)) };
				listTables.Add(MailingListReads.ReadExport(SetupListsApi.GetSession().Send<JsonObject>(apiCall).Value!,out hasMore));
				ThrowIfEndless(apiCall.Operation,hasMore,listTables.Last().Rows.Count,listTables.Count);
			}
			return Merge(listTables);
		}

		private static List<T> ReadPages<T>(ApiOperation apiOperation,List<(string name,string? value)> listParameters,Func<JsonObject,T> funcRead) {
			List<T> listPages=new List<T>();
			int offset=0;
			bool hasMore=true;
			while(hasMore) {
				List<KeyValuePair<string,string>> listQuery=listParameters.Select(x => KeyValuePair.Create(x.name,x.value!)).ToList();
				if(offset>0) {
					listQuery.Add(KeyValuePair.Create("Offset",offset.ToString(CultureInfo.InvariantCulture)));
				}
				JsonObject jsonObject=SetupListsApi.GetSession().Send<JsonObject>(new ApiCall(apiOperation) { Query=listQuery }).Value!;
				listPages.Add(funcRead(jsonObject));
				int countRows=jsonObject["Items"]!.AsArray().Count;//read above
				offset+=countRows;
				hasMore=jsonObject["Next"]!=null;
				ThrowIfEndless(apiOperation,hasMore,countRows,listPages.Count);
			}
			return listPages;
		}

		private static void ThrowIfEndless(ApiOperation apiOperation,bool hasMore,int countRows,int countPages) {
			if(hasMore && (countRows==0 || countPages>=PAGES_MAX)) {
				throw Rows.ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Next");
			}
		}

		///<summary>A row that moved between two pages meanwhile is there once.</summary>
		private static DataTable Merge(List<DataTable> listTables) {
			DataTable table=listTables[0].Clone();
			HashSet<string> hashSetPatNums=new HashSet<string>();
			foreach(DataRow row in listTables.SelectMany(x => x.Rows.Cast<DataRow>()).Where(x => hashSetPatNums.Add(x["PatNum"].ToString()!))) {
				table.ImportRow(row);
			}
			return table;
		}
	}
}
