// READS-SETUP (docs/port-notes/READS-SETUP.md, sections 4 to 6 and 8): how many patients each provider and clinic has, and who uses a record of the practice's lists, through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	///<summary>countPatientsBy: numbers alone, of every clinic. Each window leaves out other statuses, so it says which.</summary>
	public static class PatientCounts {
		public const string PriProv="PriProv";
		public const string SecProv="SecProv";
		public const string Clinic="Clinic";

		///<summary>By provider, or clinic, how many patients who have none of the statuses. Several ways of counting are one call; a number without patients is not among them.</summary>
		public static Dictionary<string,Dictionary<long,int>> Get(IReadOnlyList<string> listBy,params PatientStatus[] arrayStatusesLeftOut) {
			HashSet<string> hashSetLeftOut=arrayStatusesLeftOut.Select(x => x.ToString()).ToHashSet(StringComparer.Ordinal);
			CountPatientsByResponse countPatientsByResponse=SetupListCalls.Send<CountPatientsByResponse>(new ApiCall(ApiOperations.CountPatientsBy) {
				Query=new[] { KeyValuePair.Create("By",string.Join(",",listBy)) } }).Value!;
			return listBy.ToDictionary(x => x,x => countPatientsByResponse.Items.Where(y => y.By==x && !hashSetLeftOut.Contains(y.PatStatus))
				.GroupBy(y => y.Num).ToDictionary(y => y.Key,y => y.Sum(z => z.Count)));
		}
	}

	///<summary>listRecordUses: for each way in which a record is used a number, and the patients by last name, first name and number.</summary>
	public static class RecordUseReads {
		private const int NamesMax=1000;

		///<summary>Every patient of one way of use from the place offset on, each once with how often (Times). A record that is not stored yet has none.</summary>
		public static List<RecordUsesUsesItemItemsItem> GetPatients(string kind,long num,string use,int offset=0) {
			List<RecordUsesUsesItemItemsItem> listPatients=new List<RecordUsesUsesItemItemsItem>();
			if(num==0) {
				return listPatients;
			}
			RecordUsesUsesItem recordUsesUsesItem;
			do {
				recordUsesUsesItem=Get(kind,num,"",use,offset+listPatients.Count,NamesMax);
				listPatients.AddRange(recordUsesUsesItem.Items);
			} while(recordUsesUsesItem.HasMore && recordUsesUsesItem.Items.Count>0);
			return listPatients;
		}

		///<summary>Every way of use with its number and all of its patients, for a window that shows more than one: one call, and more only for a way with more patients than one answer has. A record that is
		///not stored yet has none.</summary>
		public static Dictionary<string,RecordUsesUsesItem> GetAll(string kind,long num) {
			if(num==0) {
				return new Dictionary<string,RecordUsesUsesItem>();
			}
			List<RecordUsesUsesItem> listUses=Send(kind,num,"","",0,NamesMax).Uses;
			foreach(RecordUsesUsesItem recordUsesUsesItem in listUses.Where(x => x.HasMore)) {
				recordUsesUsesItem.Items.AddRange(GetPatients(kind,num,recordUsesUsesItem.Use,recordUsesUsesItem.Items.Count));
			}
			return listUses.ToDictionary(x => x.Use,StringComparer.Ordinal);
		}

		///<summary>The patients of one way of use out of GetAll's answer. A record that is not stored yet has none; an answer without the way cannot be used.</summary>
		public static List<RecordUsesUsesItemItemsItem> GetPatients(Dictionary<string,RecordUsesUsesItem> dictUses,string use) {
			return dictUses.Count==0 ? new List<RecordUsesUsesItemItemsItem>() : Find(dictUses.Values,use).Items;
		}

		public static int GetCount(Dictionary<string,RecordUsesUsesItem> dictUses,string use) {
			return dictUses.Count==0 ? 0 : Find(dictUses.Values,use).Count;
		}

		///<summary>"Last, First", as often as the patient has the record.</summary>
		public static List<string> ToNamesEachTime(IEnumerable<RecordUsesUsesItemItemsItem> enumerablePatients) {
			return enumerablePatients.SelectMany(x => Enumerable.Repeat(x.LName+", "+x.FName,x.Times)).ToList();
		}

		///<summary>"Last, First Preferred", each patient once.</summary>
		public static List<string> ToNamesWithPreferred(IEnumerable<RecordUsesUsesItemItemsItem> enumerablePatients) {
			return enumerablePatients.Select(x => x.LName+", "+x.FName+" "+x.Preferred).ToList();
		}

		///<summary>Whether nothing is asked before a delete, or before a save that takes the record out: it goes through the API too, which refuses it with 409 in_use and looks in the same transaction. While
		///the database is written directly, the program looks itself.</summary>
		public static bool IsAskedByDelete(ApiArea apiArea) {
			return ApiRouting.IsReadRouted(apiArea) && ApiRouting.IsRouted(apiArea);
		}

		///<summary>The number alone. fieldName: for a field of the ortho chart, which has no number.</summary>
		public static int Count(string kind,long num,string use,string fieldName="") {
			return num==0 && fieldName=="" ? 0 : Get(kind,num,fieldName,use,0,0).Count;
		}

		///<summary>An operatory's appointments from now on, in every clinic, without the unscheduled list. countElsewhere: how many of them are in clinics that the user may not use, without names.</summary>
		public static int CountFutureAppointments(long operatoryNum,out int countElsewhere) {
			const string USE="FutureAppointments";
			countElsewhere=0;
			if(operatoryNum==0) {
				return 0;
			}
			RecordUsesUsesItem recordUsesUsesItem=Get("Operatory",operatoryNum,"",USE,0,0);
			countElsewhere=recordUsesUsesItem.CountElsewhere??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.ListRecordUses.OperationId,nameof(recordUsesUsesItem.CountElsewhere));
			return recordUsesUsesItem.Count;
		}

		private static RecordUsesUsesItem Get(string kind,long num,string fieldName,string use,int offset,int limit) {
			return Find(Send(kind,num,fieldName,use,offset,limit).Uses,use);
		}

		private static RecordUsesUsesItem Find(IEnumerable<RecordUsesUsesItem> enumerableUses,string use) {
			return enumerableUses.FirstOrDefault(x => x.Use==use)??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.ListRecordUses.OperationId,use);
		}

		///<summary>OrthoCharts.GetDistinctFieldNames: the names that the entries of all ortho charts have, by name; of names that differ only in capitals one.</summary>
		public static List<string> GetOrthoFieldNames() {
			RecordUses recordUses=SetupListCalls.Send<RecordUses>(new ApiCall(ApiOperations.ListRecordUses) { Query=new[] { KeyValuePair.Create("Kind","OrthoChartField") } }).Value!;
			return (recordUses.FieldNames??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.ListRecordUses.OperationId,nameof(recordUses.FieldNames))).ConvertAll(x => x.FieldName);
		}

		///<summary>use "": every way of use.</summary>
		private static RecordUses Send(string kind,long num,string fieldName,string use,int offset,int limit) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> { KeyValuePair.Create("Kind",kind) };
			listQuery.Add(fieldName=="" ? KeyValuePair.Create("Num",num.ToString(CultureInfo.InvariantCulture)) : KeyValuePair.Create("FieldName",fieldName));
			if(use!="") {
				listQuery.Add(KeyValuePair.Create("Use",use));
			}
			if(offset>0) {
				listQuery.Add(KeyValuePair.Create("Offset",offset.ToString(CultureInfo.InvariantCulture)));
			}
			listQuery.Add(KeyValuePair.Create("Limit",limit.ToString(CultureInfo.InvariantCulture)));
			return SetupListCalls.Send<RecordUses>(new ApiCall(ApiOperations.ListRecordUses) { Query=listQuery }).Value!;
		}
	}
}
