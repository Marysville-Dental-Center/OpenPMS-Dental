// PLAIN-READS (docs/port-notes/PLAIN-READS.md): claim procedures as the plain readers of ClaimProcs read them from the database, here through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsDentalBusiness.Api.ClaimsArea {
	///<summary>Each method throws ApiException when the API refuses or does not answer.</summary>
	public static class ClaimProcRows {
		///<summary>Whether the plain readers of claim procedures ask the API.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadRouted(ApiArea.Claims);
		}

		///<summary>Of these patients, in the order of their numbers.</summary>
		public static List<DbClaimProc> GetOfPatients(IEnumerable<long> enumerablePatNums) {
			return List(new ClaimProcFilter { PatNums=ToKeys(enumerablePatNums) });
		}

		///<summary>Of these procedures. listClaimProcStatuses: null or empty for every status.</summary>
		public static List<DbClaimProc> GetOfProcedures(IEnumerable<long> enumerableProcNums,List<ClaimProcStatus>? listClaimProcStatuses=null) {
			return List(new ClaimProcFilter { ProcNums=ToKeys(enumerableProcNums),Statuses=listClaimProcStatuses==null || listClaimProcStatuses.Count==0 ? null : listClaimProcStatuses.Distinct().ToList() });
		}

		///<summary>Of one insurance payment, of every patient that it pays.</summary>
		public static List<DbClaimProc> GetOfPayment(long claimPaymentNum) {
			return claimPaymentNum<=0 ? new List<DbClaimProc>() : List(new ClaimProcFilter { ClaimPaymentNum=claimPaymentNum });
		}

		public static List<DbClaimProc> GetOfClaims(IEnumerable<long> enumerableClaimNums) {
			return List(new ClaimProcFilter { ClaimNums=ToKeys(enumerableClaimNums) });
		}

		///<summary>What ClaimProcs.GetHistList counts of one subscription from this day on, with the code and the teeth of each procedure; the columns are those of its query. patNum: 0 for the whole family.
		///excludeClaimNum: -1 for none.</summary>
		public static DataTable GetHistory(long insSubNum,long patNum,DateTime dateStart,long excludeClaimNum) {
			DataTable table=new DataTable();
			foreach((string name,Type type) in new[] { ("ProcDate",typeof(DateTime)),("CodeNum",typeof(long)),("InsPayEst",typeof(double)),("InsPayAmt",typeof(double)),("DedApplied",typeof(double)),("PatNum",typeof(long)),
				("Status",typeof(long)),("ClaimNum",typeof(long)),("InsSubNum",typeof(long)),("ProcNum",typeof(long)),("NoBillIns",typeof(int)),("Surf",typeof(string)),("ToothRange",typeof(string)),("ToothNum",typeof(string)) })
			{
				table.Columns.Add(name,type);
			}
			if(insSubNum<=0) {
				return table;
			}
			List<DbClaimProc> listClaimProcs=List(new ClaimProcFilter { InsSubNum=insSubNum,PatNum=patNum<=0 ? (long?)null : patNum,Statuses=new List<ClaimProcStatus> { ClaimProcStatus.NotReceived,ClaimProcStatus.Adjustment,
				ClaimProcStatus.Received,ClaimProcStatus.InsHist,ClaimProcStatus.Supplemental } }).FindAll(x => x.ProcDate.Date>=dateStart.Date && (excludeClaimNum==-1 || x.ClaimNum!=excludeClaimNum));
			Dictionary<long,DbProcedure> dictProcedures=Procedures.GetManyProc(ToKeys(listClaimProcs.Select(x => x.ProcNum)),includeNote:false).ToDictionary(x => x.ProcNum);
			foreach(DbClaimProc claimProc in listClaimProcs) {
				DbProcedure? procedure=dictProcedures.GetValueOrDefault(claimProc.ProcNum);//a total payment has none
				table.Rows.Add(claimProc.ProcDate,procedure?.CodeNum??0,claimProc.InsPayEst,claimProc.InsPayAmt,claimProc.DedApplied,claimProc.PatNum,(long)claimProc.Status,claimProc.ClaimNum,claimProc.InsSubNum,
					claimProc.ProcNum,claimProc.NoBillIns ? 1 : 0,procedure?.Surf??"",procedure?.ToothRange??"",procedure?.ToothNum??"");
			}
			return table;
		}

		private static List<long> ToKeys(IEnumerable<long> enumerableNums) {
			return enumerableNums.Where(x => x>0).Distinct().ToList();
		}

		private static List<DbClaimProc> List(ClaimProcFilter claimProcFilter) {
			return ApiRows.List(claimProcFilter).OrderBy(x => x.ClaimProcNum).ToList();
		}
	}
}
