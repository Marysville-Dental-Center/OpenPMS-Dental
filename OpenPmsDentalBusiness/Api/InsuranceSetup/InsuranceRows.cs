// PLAIN-READS (docs/port-notes/PLAIN-READS.md): subscriptions, plans and coverage as the plain readers of InsSubs, InsPlans and PatPlans read them from the database, here through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using DbBenefit=OpenPmsDentalBusiness.Benefit;
using DbInsPlan=OpenPmsDentalBusiness.InsPlan;
using DbInsSub=OpenPmsDentalBusiness.InsSub;
using DbPatPlan=OpenPmsDentalBusiness.PatPlan;
using DbSubstitutionLink=OpenPmsDentalBusiness.SubstitutionLink;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	///<summary>Each method throws ApiException when the API refuses or does not answer.</summary>
	public static class InsuranceRows {
		///<summary>Whether the plain readers of insurance ask the API. Not inside InsuranceCalls.KeepDirect: a save that writes the tables itself works on the database's rows.</summary>
		public static bool IsOn() {
			return !InsuranceCalls.IsKeptDirect && ApiRouting.IsReadRouted(ApiArea.InsuranceSetup);
		}

		///<summary>In the order of their numbers, each once.</summary>
		public static List<DbInsSub> GetInsSubs(IEnumerable<long> enumerableInsSubNums) {
			return ApiRows.GetMany<DbInsSub>(enumerableInsSubNums.Where(x => x>0).Distinct().ToList());
		}

		public static List<DbInsSub> GetOfSubscriber(long subscriber) {
			return subscriber<=0 ? new List<DbInsSub>() : ApiRows.List(new InsSubFilter { Subscriber=subscriber }).OrderBy(x => x.InsSubNum).ToList();
		}

		///<summary>What somebody of these patients has, or is covered by, the oldest first. The list can be asked by one subscriber only, so that is a question for each member of a family, and one for all their coverage.</summary>
		public static List<DbInsSub> GetOfFamily(IEnumerable<long> enumerablePatNums) {
			List<long> listPatNums=enumerablePatNums.Where(x => x>0).Distinct().ToList();
			List<DbInsSub> listInsSubs=listPatNums.SelectMany(GetOfSubscriber).ToList();
			HashSet<long> hashSetInsSubNums=listInsSubs.Select(x => x.InsSubNum).ToHashSet();
			listInsSubs.AddRange(GetInsSubs(GetPatPlansOf(listPatNums).Select(x => x.InsSubNum).Where(x => !hashSetInsSubNums.Contains(x))));
			return listInsSubs.OrderBy(x => x.DateEffective).ThenBy(x => x.InsSubNum).ToList();
		}

		///<summary>In the order of their numbers, each once.</summary>
		public static List<DbInsPlan> GetInsPlans(IEnumerable<long> enumerablePlanNums) {
			return ApiRows.GetMany<DbInsPlan>(enumerablePlanNums.Where(x => x>0).Distinct().ToList());
		}

		///<summary>The patients' coverage, in the order of its numbers.</summary>
		public static List<DbPatPlan> GetPatPlansOf(IEnumerable<long> enumerablePatNums) {
			return ApiRows.List(new PatPlanFilter { PatNums=enumerablePatNums.Where(x => x>0).Distinct().ToList() }).OrderBy(x => x.PatPlanNum).ToList();
		}

		///<summary>Those of these plans and of the patients' own coverage, in the program's order, each with what staff decided about it and the yearly maximum.</summary>
		public static List<DbBenefit> GetBenefits(IEnumerable<long> enumerablePlanNums,IEnumerable<long> enumerablePatPlanNums) {
			List<DbBenefit> listBenefits=ApiRows.List(new BenefitFilter { PlanNums=enumerablePlanNums.Where(x => x>0).Distinct().ToList() })
				.Concat(ApiRows.List(new BenefitFilter { PatPlanNums=enumerablePatPlanNums.Where(x => x>0).Distinct().ToList() }))
				.GroupBy(x => x.BenefitNum).Select(x => x.First()).OrderBy(x => x.BenefitNum).ToList();
			listBenefits.Sort();
			return listBenefits;
		}

		public static List<DbSubstitutionLink> GetSubstitutionLinks(IEnumerable<long> enumerablePlanNums) {
			return ApiRows.List(new SubstitutionLinkFilter { PlanNums=enumerablePlanNums.Where(x => x>0).Distinct().ToList() }).OrderBy(x => x.SubstitutionLinkNum).ToList();
		}

		///<summary>The member IDs and group numbers of the coverage of these patients.</summary>
		public static List<string> GetNumbersOfPlans(long patNum,bool isFamily) {
			List<long> listPatNums=isFamily ? PatientRows.GetFamilies(new[] { patNum }).SelectMany(x => x.ListPats).Select(x => x.PatNum).ToList() : new List<long> { patNum };
			List<DbInsSub> listInsSubs=GetInsSubs(GetPatPlansOf(listPatNums).Select(x => x.InsSubNum));
			Dictionary<long,DbInsPlan> dictInsPlans=GetInsPlans(listInsSubs.Select(x => x.PlanNum)).ToDictionary(x => x.PlanNum);
			return listInsSubs.Where(x => dictInsPlans.ContainsKey(x.PlanNum)).SelectMany(x => new[] { x.SubscriberID,dictInsPlans[x.PlanNum].GroupNum }).Where(x => !string.IsNullOrEmpty(x)).Distinct().ToList();
		}
	}
}
