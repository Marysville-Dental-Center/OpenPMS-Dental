// READS-INS, piece 5 (docs/port-notes/READS-INS.md): the insurance that a person subscribes to, for Add Insurance: from the OpenPMS API or from the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using DbInsPlan=OpenPmsDentalBusiness.InsPlan;
using DbInsSub=OpenPmsDentalBusiness.InsSub;
using DbPatPlan=OpenPmsDentalBusiness.PatPlan;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	///<summary>A subscription with what the list of them shows. Immutable.</summary>
	public sealed class SubscriberPlan {
		public long InsSubNum { get; }
		///<summary>"" when the plan or its carrier is gone.</summary>
		public string CarrierName { get; }
		public string GroupNum { get; }
		///<summary>The plan is gone, and the repair could not be made: the subscription is shown, and cannot be chosen.</summary>
		public bool IsPlanGone { get; }
		///<summary>Who is covered by it now.</summary>
		public IReadOnlyCollection<long> PatNumsCovered { get; }

		internal SubscriberPlan(DbInsSub insSub,DbInsPlan? insPlan,IReadOnlyCollection<long> patNumsCovered) {
			InsSubNum=insSub.InsSubNum;
			CarrierName=insPlan==null ? "" : Carriers.GetName(insPlan.CarrierNum);
			GroupNum=insPlan?.GroupNum??"";
			IsPlanGone=insPlan==null;
			PatNumsCovered=patNumsCovered;
		}
	}

	public static class SubscriberPlans {
		///<summary>By InsSubNum. A subscription whose plan is gone is repaired first, as whenever they are read. Throws ApiException when they are read through the API and it gives no answer.</summary>
		public static List<SubscriberPlan> Read(long subscriber) {
			Meth.NoCheckMiddleTierRole();
			(List<DbInsSub> listInsSubs,Dictionary<long,DbInsPlan> dictInsPlans)=ReadSubs(subscriber);
			List<long> listInsSubNumsGone=listInsSubs.Where(x => !dictInsPlans.ContainsKey(x.PlanNum)).Select(x => x.InsSubNum).ToList();
			if(listInsSubNumsGone.Count>0) {
				Repair(listInsSubNumsGone);
				(listInsSubs,dictInsPlans)=ReadSubs(subscriber);
			}
			List<long> listInsSubNums=listInsSubs.Select(x => x.InsSubNum).ToList();
			ILookup<long,long> lookupPatNums=ReadPatPlans(listInsSubNums).ToLookup(x => x.InsSubNum,x => x.PatNum);
			return listInsSubs.Select(x => new SubscriberPlan(x,dictInsPlans.GetValueOrDefault(x.PlanNum),lookupPatNums[x.InsSubNum].ToHashSet())).ToList();
		}

		///<summary>The subscriptions alone, by InsSubNum. Throws ApiException as Read.</summary>
		public static List<DbInsSub> GetSubs(long subscriber) {
			Meth.NoCheckMiddleTierRole();
			bool isRouted=ApiRouting.IsReadRouted(ApiArea.InsuranceSetup);
			return (isRouted ? ApiRows.List(new InsSubFilter { Subscriber=subscriber }) : InsSubs.GetListForSubscriber(subscriber)).OrderBy(x => x.InsSubNum).ToList();
		}

		///<summary>Of subscriptions whose plan is gone: each is deleted, or gets a plan of UNKNOWN CARRIER. When that cannot be done it stays as it is, and is tried again with the next read.</summary>
		internal static void Repair(List<long> listInsSubNums) {
			foreach(long insSubNum in listInsSubNums) {
				if(InsuranceCalls.IsOn()) {//MA-ROUTE-INS
					CoverageCalls.Repair(insSubNum);
				}
				else {
					InsSubs.ValidatePlanNum(insSubNum);
				}
			}
		}

		private static (List<DbInsSub>,Dictionary<long,DbInsPlan>) ReadSubs(long subscriber) {
			List<DbInsSub> listInsSubs=GetSubs(subscriber);
			List<long> listPlanNums=listInsSubs.Select(x => x.PlanNum).Where(x => x>0).Distinct().ToList();
			return (listInsSubs,InsuranceLists.GetPlans(listPlanNums).ToDictionary(x => x.PlanNum));
		}

		private static List<DbPatPlan> ReadPatPlans(List<long> listInsSubNums) {
			if(listInsSubNums.Count==0) {
				return new List<DbPatPlan>();
			}
			return ApiRouting.IsReadRouted(ApiArea.InsuranceSetup) ? ApiRows.List(new PatPlanFilter { InsSubNums=listInsSubNums }) : PatPlans.GetListByInsSubNums(listInsSubNums);
		}
	}
}
