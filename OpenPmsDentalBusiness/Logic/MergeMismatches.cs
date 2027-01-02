// What doesn't match between two records that are about to be merged, with both values, for the question of the merge window: the one that goes takes its values with it. Insurance plans have InsPlanMergeMismatches.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public static class MergeMismatches {
		///<summary>A line for each field in which the discount plan that goes (from) has another value than the one that stays (into). Not their names, which the window shows.</summary>
		public static List<string> GetForDiscountPlans(DiscountPlan discountPlanInto,DiscountPlan discountPlanFrom) {
			List<string> listLines=new List<string>();
			void Add(string label,Func<DiscountPlan,string> funcGetShown) => AddLine(listLines,label,funcGetShown(discountPlanInto),funcGetShown(discountPlanFrom));
			string ToLimit(int limit) => limit<0 ? "" : limit.ToString();
			Add("Fee Schedule",x => FeeScheds.GetDescription(x.FeeSchedNum));
			Add("Adjustment Type",x => Defs.GetName(DefCat.AdjTypes,x.DefNum));
			Add("Annual Max",x => x.AnnualMax<0 ? "" : x.AnnualMax.ToStringNetFx("c"));
			Add("Exam Frequency Limit",x => ToLimit(x.ExamFreqLimit));
			Add("X-Ray Frequency Limit",x => ToLimit(x.XrayFreqLimit));
			Add("Prophylaxis Frequency Limit",x => ToLimit(x.ProphyFreqLimit));
			Add("Fluoride Frequency Limit",x => ToLimit(x.FluorideFreqLimit));
			Add("Periodontal Frequency Limit",x => ToLimit(x.PerioFreqLimit));
			Add("Limited Exam Frequency Limit",x => ToLimit(x.LimitedExamFreqLimit));
			Add("Periapical X-Ray Frequency Limit",x => ToLimit(x.PAFreqLimit));
			Add("Plan Note",x => x.PlanNote??"");
			return listLines;
		}

		///<summary>The same for two billing types: the letters that say what statements and lists do with their patients, the colour aside.</summary>
		public static List<string> GetForBillingTypes(Def defInto,Def defFrom) {
			List<string> listLines=new List<string>();
			AddLine(listLines,"E=Email bill, C=Collection, CE=Collection Excluded",defInto.ItemValue,defFrom.ItemValue);
			AddLine(listLines,"Hidden",defInto.IsHidden ? "X" : "",defFrom.IsHidden ? "X" : "");
			return listLines;
		}

		///<summary>The same for two allergies: what prescriptions and summaries of care go by.</summary>
		public static List<string> GetForAllergies(AllergyDef allergyDefInto,AllergyDef allergyDefFrom) {
			List<string> listLines=new List<string>();
			void Add(string label,Func<AllergyDef,string> funcGetShown) => AddLine(listLines,label,funcGetShown(allergyDefInto),funcGetShown(allergyDefFrom));
			Add("Medication",x => x.MedicationNum==0 ? "" : Medications.GetDescription(x.MedicationNum));
			Add("UNII Code",x => x.UniiCode??"");
			Add("Allergy Type",x => x.SnomedType==SnomedAllergy.None ? "" : x.SnomedType.ToString());
			Add("Hidden",x => x.IsHidden ? "X" : "");
			return listLines;
		}

		///<summary>The start of the window's question; "" when everything matches.</summary>
		public static string GetText(List<string> listLines) {
			return listLines.Count==0 ? "" : Lans.g("MergeMismatches","These do not match (the one that stays / the one that goes):")+"\r\n"+string.Join("\r\n",listLines)+"\r\n\r\n";
		}

		private static void AddLine(List<string> listLines,string label,string? into,string? from) {
			string valueInto=(into??"").Trim();
			string valueFrom=(from??"").Trim();
			if(valueInto==valueFrom) {
				return;
			}
			string None(string value) => value=="" ? Lans.g("MergeMismatches","none") : value;
			listLines.Add(Lans.g("MergeMismatches",label)+": "+None(valueInto)+" / "+None(valueFrom));
		}
	}
}
