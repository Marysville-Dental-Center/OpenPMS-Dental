// READS-INS, piece 5 (docs/port-notes/READS-INS.md): what the review of a pending insurance shows, from the OpenPMS API or from the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using DbInsPending=OpenPmsDentalBusiness.InsPending;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbPatPlan=OpenPmsDentalBusiness.PatPlan;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	///<summary>What the window opens with. Each read throws ApiException when it goes through the API and it gives no answer.</summary>
	public sealed class InsPendingReviewData {
		public DbInsPending InsPending { get; }
		///<summary>Of the patient, deleted charts too.</summary>
		public Family Family { get; }
		///<summary>Null when the subscriber is one of the family. Only the number and the names are for use.</summary>
		public DbPatient? SubscriberOutside { get; }
		///<summary>How many coverages the patient has now.</summary>
		public int PatPlanCount { get; }

		private InsPendingReviewData(DbInsPending insPending,Family family,DbPatient? patientSubscriberOutside,int patPlanCount) {
			InsPending=insPending;
			Family=family;
			SubscriberOutside=patientSubscriberOutside;
			PatPlanCount=patPlanCount;
		}

		///<summary>Null when it was converted or deleted.</summary>
		public static InsPendingReviewData? Read(long insPendingNum) {
			Meth.NoCheckMiddleTierRole();
			DbInsPending? insPending=ApiRouting.IsReadRouted(ApiArea.InsuranceSetup) ? ApiRows.Get<DbInsPending>(insPendingNum) : InsPendings.GetOne(insPendingNum);
			if(insPending==null) {
				return null;
			}
			Family family=InsPlanEditData.ReadFamily(insPending.PatNum);
			DbPatient? patientOutside=null;
			if(!family.ListPats.Any(x => x.PatNum==insPending.PatNumSubscriber)) {
				patientOutside=NamesOfPatients.Get(new[] { insPending.PatNumSubscriber }).FirstOrDefault()??new DbPatient { PatNum=insPending.PatNumSubscriber };
			}
			return new InsPendingReviewData(insPending,family,patientOutside,GetPatPlans(insPending.PatNum).Count);
		}

		///<summary>The pending insurance of these patients, as InsPendings.GetForPats.</summary>
		public static List<DbInsPending> ReadForPats(List<long> listPatNums) {
			Meth.NoCheckMiddleTierRole();
			if(!ApiRouting.IsReadRouted(ApiArea.InsuranceSetup)) {
				return InsPendings.GetForPats(listPatNums);
			}
			return ApiRows.List(new InsPendingFilter { PatNums=listPatNums }).OrderBy(x => x.PatNum).ThenBy(x => x.Ordinal).ThenBy(x => x.InsPendingNum).ToList();
		}

		///<summary>The patient's own coverage of those that a conversion made. Null when it is gone already.</summary>
		public static DbPatPlan? ReadCoverageMade(long patNum,InsPendingConvertResult insPendingConvertResult) {
			Meth.NoCheckMiddleTierRole();
			return GetPatPlans(patNum).Find(x => insPendingConvertResult.ListPatPlanNums.Contains(x.PatPlanNum));
		}

		private static List<DbPatPlan> GetPatPlans(long patNum) {
			return ApiRouting.IsReadRouted(ApiArea.InsuranceSetup) ? ApiRows.List(new PatPlanFilter { PatNum=patNum }) : PatPlans.Refresh(patNum);
		}
	}
}
