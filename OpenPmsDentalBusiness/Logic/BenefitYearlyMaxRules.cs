// The mark "Separate from the yearly maximum" of a limit, in the windows that edit benefits (docs/specs/yearly-maximum-mark.md, section 3): what the estimate does with a limit that nobody decided, what a new
// limit starts with, what a save keeps, and the words for it. The estimate itself is in Benefits.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDentalBusiness {
	///<summary>What the estimate does with what is paid under a limit that nobody decided, for one yearly maximum.</summary>
	public enum EnumYearlyMaximumToday {
		///<summary>The plan has no such yearly maximum.</summary>
		NoMaximum,
		///<summary>It uses the maximum up.</summary>
		Counts,
		///<summary>It doesn't.</summary>
		Separate,
		///<summary>It does for some of the limit's codes only.</summary>
		SomeCodes,
	}

	public class BenefitYearlyMaxRules {
		///<summary>What the estimate does with this limit as long as nobody decides it, for the person's yearly maximum and for the family's. listBenefits: all of the plan and the patient, with or without this one. benefitInList: this limit
		///in the list, as it was before it was edited; null when it is not there.</summary>
		public static (EnumYearlyMaximumToday person,EnumYearlyMaximumToday family) GetToday(Benefit benefit,Benefit? benefitInList,List<Benefit> listBenefits,long planNum,long patPlanNum) {
			Meth.NoCheckMiddleTierRole();
			Benefit benefitUndecided=benefit.Copy();
			benefitUndecided.YearlyMaximum=EnumYearlyMaximum.Undecided;
			List<Benefit> listBenefitsAll=listBenefits.FindAll(x => x!=benefitInList && x!=benefit);
			listBenefitsAll.Add(benefitUndecided);
			List<string> listProcCodes=Benefits.GetCodesOfLimit(benefitUndecided,listBenefitsAll,planNum,patPlanNum);
			EnumYearlyMaximumToday get(bool isFamily) {
				if(!Benefits.HasYearlyMaximum(listBenefitsAll,planNum,patPlanNum,isFamily) || listProcCodes.Count==0) {
					return EnumYearlyMaximumToday.NoMaximum;
				}
				List<bool> listCounts=listProcCodes.Select(x => Benefits.IsOfAnnualMax(listBenefitsAll,planNum,patPlanNum,x,isFamily)).Distinct().ToList();
				return listCounts.Count>1 ? EnumYearlyMaximumToday.SomeCodes : listCounts[0] ? EnumYearlyMaximumToday.Counts : EnumYearlyMaximumToday.Separate;
			}
			return (get(isFamily:false),get(isFamily:true));
		}

		///<summary>What a limit starts with that staff add: Counts. Not on codes outside the category General, such as orthodontics, which most plans keep apart: that stays undecided. A patient's own limit starts as the plan's for the same codes.
		///Undecided while the OpenPMS API cannot keep a decision.</summary>
		public static EnumYearlyMaximum GetForNew(Benefit benefit,List<Benefit> listBenefits,long planNum,long patPlanNum) {
			Meth.NoCheckMiddleTierRole();
			if(!Benefits.IsLimitOfItsOwn(benefit) || !InsuranceCalls.IsYearlyMaximumKept()) {
				return EnumYearlyMaximum.Undecided;
			}
			if(benefit.PatPlanNum!=0) {
				Benefit? benefitOfPlan=listBenefits.Find(x => x!=benefit && x.PatPlanNum==0 && x.PlanNum==planNum && Benefits.IsLimitOfItsOwn(x) && Benefits.IsSameLimit(x,benefit));
				if(benefitOfPlan!=null) {
					return benefitOfPlan.YearlyMaximum;
				}
			}
			List<string> listProcCodes=Benefits.GetCodesOfLimit(benefit,new List<Benefit> { benefit },planNum,patPlanNum);
			return listProcCodes.Count>0 && !listProcCodes.Exists(Benefits.IsCodeInGeneralSpan) ? EnumYearlyMaximum.Undecided : EnumYearlyMaximum.Counts;
		}

		///<summary>What a save keeps: the choice, when the user made one in the window; else what the limit had, decided or not; else, for a benefit that was no limit of its own before, what a new limit starts with. A benefit that is no limit
		///of its own has none.</summary>
		public static EnumYearlyMaximum GetToSave(Benefit benefit,Benefit benefitBefore,EnumYearlyMaximum? yearlyMaximumChosen,List<Benefit> listBenefits,long planNum,long patPlanNum) {
			Meth.NoCheckMiddleTierRole();
			if(!Benefits.IsLimitOfItsOwn(benefit)) {
				return EnumYearlyMaximum.Undecided;
			}
			if(yearlyMaximumChosen!=null) {
				return yearlyMaximumChosen.Value;
			}
			return Benefits.IsLimitOfItsOwn(benefitBefore) ? benefitBefore.YearlyMaximum : GetForNew(benefit,listBenefits,planNum,patPlanNum);
		}

		///<summary>The line under the box in Edit Benefit, or "" when there is nothing to say.</summary>
		public static string GetText(EnumYearlyMaximum yearlyMaximum,(EnumYearlyMaximumToday person,EnumYearlyMaximumToday family) today) {
			Meth.NoCheckMiddleTierRole();
			List<string> listSentences=new List<string>();
			if(yearlyMaximum==EnumYearlyMaximum.Undecided) {
				listSentences.Add(Lans.g("BenefitEditRules","Not decided.")+" "+GetTodayText(today));
			}
			if(!InsuranceCalls.IsYearlyMaximumKept()) {
				listSentences.Add(Lans.g("BenefitEditRules","The OpenPMS API of this practice does not keep this yet."));
			}
			return string.Join(" ",listSentences);
		}

		private static string GetTodayText((EnumYearlyMaximumToday person,EnumYearlyMaximumToday family) today) {
			(EnumYearlyMaximumToday person,EnumYearlyMaximumToday family)=today;
			if(person==EnumYearlyMaximumToday.NoMaximum && family==EnumYearlyMaximumToday.NoMaximum) {
				return Lans.g("BenefitEditRules","The plan has no yearly maximum.");
			}
			string getVerb(EnumYearlyMaximumToday yearlyMaximumToday) {
				return yearlyMaximumToday==EnumYearlyMaximumToday.Counts ? Lans.g("BenefitEditRules","counts toward")
					: yearlyMaximumToday==EnumYearlyMaximumToday.Separate ? Lans.g("BenefitEditRules","is separate from") : Lans.g("BenefitEditRules","counts, for some codes only, toward");
			}
			string today_=Lans.g("BenefitEditRules","Today it")+" ";
			if(person==family || family==EnumYearlyMaximumToday.NoMaximum) {
				return today_+getVerb(person)+" "+Lans.g("BenefitEditRules","the yearly maximum.");
			}
			if(person==EnumYearlyMaximumToday.NoMaximum) {
				return today_+getVerb(family)+" "+Lans.g("BenefitEditRules","the family's yearly maximum.");
			}
			return today_+getVerb(person)+" "+Lans.g("BenefitEditRules","the person's yearly maximum and")+" "+getVerb(family)+" "+Lans.g("BenefitEditRules","the family's.");
		}

		///<summary>Whether the box is ticked (Separate), not ticked (Counts), or neither (null), when nobody decided and the person's and the family's maximum differ.</summary>
		public static bool? IsTicked(EnumYearlyMaximum yearlyMaximum,(EnumYearlyMaximumToday person,EnumYearlyMaximumToday family) today) {
			Meth.NoCheckMiddleTierRole();
			if(yearlyMaximum!=EnumYearlyMaximum.Undecided) {
				return yearlyMaximum==EnumYearlyMaximum.Separate;
			}
			List<EnumYearlyMaximumToday> listToday=new[] { today.person,today.family }.Where(x => x!=EnumYearlyMaximumToday.NoMaximum).Distinct().ToList();
			if(listToday.Count==0) {
				return false;
			}
			return listToday.Count>1 || listToday[0]==EnumYearlyMaximumToday.SomeCodes ? (bool?)null : listToday[0]==EnumYearlyMaximumToday.Separate;
		}

		///<summary>The cell of the column Yearly Max: Separate or Counts; in brackets what the estimate does with a limit that nobody decided; "" for a benefit that is no limit of its own, and without a yearly maximum.</summary>
		public static string GetColumnText(EnumYearlyMaximum yearlyMaximum,(EnumYearlyMaximumToday person,EnumYearlyMaximumToday family) today) {
			Meth.NoCheckMiddleTierRole();
			if(yearlyMaximum!=EnumYearlyMaximum.Undecided) {
				return GetName(yearlyMaximum);
			}
			if(today.person==EnumYearlyMaximumToday.NoMaximum && today.family==EnumYearlyMaximumToday.NoMaximum) {
				return "";
			}
			bool? isTicked=IsTicked(yearlyMaximum,today);
			return "("+(isTicked==null ? Lans.g("BenefitEditRules","Mixed") : GetName(isTicked.Value ? EnumYearlyMaximum.Separate : EnumYearlyMaximum.Counts))+")";
		}

		///<summary>Separate, Counts, or "" for one that nobody decided.</summary>
		public static string GetName(EnumYearlyMaximum yearlyMaximum) {
			Meth.NoCheckMiddleTierRole();
			return yearlyMaximum==EnumYearlyMaximum.Undecided ? "" : Lans.g("BenefitEditRules",yearlyMaximum.ToString());
		}

		///<summary>A decision in words, for a sentence or a list: "separate from the yearly maximum", "counts toward the yearly maximum", or "" when nobody decided.</summary>
		public static string GetDecidedText(Benefit benefit) {
			Meth.NoCheckMiddleTierRole();
			switch(benefit.YearlyMaximum) {
				case EnumYearlyMaximum.Separate:
					return Lans.g("BenefitEditRules","separate from the yearly maximum");
				case EnumYearlyMaximum.Counts:
					return Lans.g("BenefitEditRules","counts toward the yearly maximum");
				default:
					return "";
			}
		}
	}
}
