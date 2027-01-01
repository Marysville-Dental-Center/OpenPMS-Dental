// READS-TP (docs/port-notes/READS-TP.md, 1.6 and 1.7): what the insurance boxes and the discount plan's box show of a patient: what the coverage has and what is left of it, all of it as of one day. The boxes
// only draw it. Read through the OpenPMS API the figures come with the module's answer (Summary) instead.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>One coverage on one day. Null where the plan has none.</summary>
	public sealed class CoverageLeft {
		public long PatPlanNum { get; set; }
		public double? FamilyAnnualMax { get; set; }
		public double? FamilyDeductible { get; set; }
		public double? AnnualMax { get; set; }
		public double? Deductible { get; set; }
		///<summary>With Deductible.</summary>
		public double? DeductibleRemaining { get; set; }
		///<summary>With AnnualMax. Never below 0.</summary>
		public double? Remaining { get; set; }
		public double Pending { get; set; }
		public double Used { get; set; }
	}

	///<summary>A limit by a number of services of a category, for one coverage of a patient, and how much of it is used. Of the Insurance Remaining window.</summary>
	public sealed class ServiceLimitLeft {
		///<summary>Null when the carrier is gone.</summary>
		public string? CarrierName { get; set; }
		///<summary>First name, then last name. Null when the subscriber is gone.</summary>
		public string? SubscriberName { get; set; }
		public string CategoryDescription { get; set; }="";
		public int Quantity { get; set; }
		///<summary>In units of the codes (CanadaTimeUnits), which can be a part of one.</summary>
		public double Used { get; set; }
		public double Remaining => Math.Max(0,Quantity-Used);
	}

	public static class BenefitsLeft {
		///<summary>Of the first and the second coverage, in this order. histList null: only the family's amounts, which need no history.</summary>
		public static List<CoverageLeft> GetCoverages(Patient? patient,List<PatPlan> listPatPlans,List<InsSub> listInsSubs,List<InsPlan> listInsPlans,List<Benefit> listBenefits,
			List<ClaimProcHist>? histList,DateTime dateAsOf)
		{
			List<CoverageLeft> listCoverages=new List<CoverageLeft>();
			if(patient==null) {
				return listCoverages;
			}
			foreach(PatPlan patPlan in listPatPlans) {
				if(listCoverages.Count==2) {
					break;
				}
				InsSub insSub=InsSubs.GetSub(patPlan.InsSubNum,listInsSubs);
				InsPlan? insPlan=InsPlans.GetPlan(insSub.PlanNum,listInsPlans);
				if(insPlan==null) {
					continue;//its subscription or plan is gone
				}
				double GetDeductible(BenefitCoverageLevel benefitCoverageLevel) => Benefits.GetDeductGeneralDisplay(listBenefits,insPlan.PlanNum,patPlan.PatPlanNum,benefitCoverageLevel);
				double deductibleFamily=GetDeductible(BenefitCoverageLevel.Family);
				CoverageLeft coverageLeft=new CoverageLeft { PatPlanNum=patPlan.PatPlanNum,FamilyAnnualMax=ToNull(Benefits.GetAnnualMaxDisplay(listBenefits,insPlan.PlanNum,patPlan.PatPlanNum,true)),FamilyDeductible=ToNull(deductibleFamily) };
				listCoverages.Add(coverageLeft);
				if(histList==null) {
					continue;
				}
				coverageLeft.Pending=InsPlans.GetPendingDisplay(histList,dateAsOf,insPlan,patPlan.PatPlanNum,-1,patient.PatNum,patPlan.InsSubNum,listBenefits);
				coverageLeft.Used=InsPlans.GetInsUsedDisplay(histList,dateAsOf,insPlan.PlanNum,patPlan.PatPlanNum,-1,listInsPlans,listBenefits,patient.PatNum,patPlan.InsSubNum);
				coverageLeft.AnnualMax=ToNull(InsPlans.GetAnnualMaxDisplay(histList,dateAsOf,insPlan,patPlan.PatPlanNum,-1,patient.PatNum,patPlan.InsSubNum,listBenefits));
				coverageLeft.Remaining=coverageLeft.AnnualMax==null ? (double?)null : Math.Max(0,coverageLeft.AnnualMax.Value-coverageLeft.Used-coverageLeft.Pending);
				double deductible=GetDeductible(BenefitCoverageLevel.Individual);
				coverageLeft.Deductible=ToNull(deductible);
				if(coverageLeft.Deductible!=null) {
					coverageLeft.DeductibleRemaining=InsPlans.GetDedRemainDisplay(histList,dateAsOf,insPlan.PlanNum,patPlan.PatPlanNum,-1,listInsPlans,patient.PatNum,deductible,deductibleFamily);
				}
			}
			return listCoverages;
		}

		///<summary>The program's -1 is none.</summary>
		private static double? ToNull(double amount) {
			return amount==-1 ? (double?)null : amount;
		}

		///<summary>The discounts given in the subscription's year around the day. Null without a discount plan and on a day outside the subscription, whose last day counts.</summary>
		public static double? GetDiscountPlanUsed(DiscountPlanSub? discountPlanSub,DiscountPlan? discountPlan,DateTime dateAsOf) {
			if(discountPlanSub==null || discountPlan==null) {
				return null;
			}
			DateTime dateEffective=DiscountPlanSubs.GetAnnualMaxDateEffective(discountPlanSub.DateEffective,dateAsOf);
			DateTime dateTerm=DiscountPlanSubs.GetAnnualMaxDateTerm(discountPlanSub.DateTerm);
			if(dateAsOf.Date<dateEffective.Date || dateAsOf.Date>dateTerm.Date) {
				return null;
			}
			return Adjustments.GetTotForPatByType(discountPlanSub.PatNum,discountPlan.DefNum,DiscountPlanSubs.GetDateEffectiveForAnnualDateRangeSegment(dateAsOf.Date,dateEffective,dateTerm),
				DiscountPlanSubs.GetDateTermForAnnualDateRangeSegment(dateAsOf.Date,dateEffective,dateTerm));
		}
	}
}
