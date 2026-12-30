// Whether what insurance pays under a limit on one kind of service uses up the yearly maximum, as a person decided it (docs/specs/yearly-maximum-mark.md;
// package YEARLY-MAX; owner, 2026-12-29: "Add it"). The fork table benefityearlymax has a row for each decided benefit. In the program the
// decision is Benefit.YearlyMaximum: Benefits fills it here wherever it reads benefits, and saves it here with the benefit. This class is the one place that reads
// and writes the table.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDentalBusiness {
	///<summary>What a person decided for one benefit (a row of benefityearlymax). No row: nobody decided.</summary>
	public class BenefitYearlyMax {
		public long BenefitYearlyMaxNum;
		///<summary>FK to benefit.BenefitNum.</summary>
		public long BenefitNum;
		///<summary>The benefit's SecDateTEntry, which never changes. The row is only for the benefit that has both, its number and this time: a server can give the number of a deleted benefit to a new one.</summary>
		public DateTime BenefitDateTEntry;
		///<summary>True: Separate. False: Counts.</summary>
		public bool IsSeparate;
	}

	public class BenefitYearlyMaxes {
		///<summary>Whether a row is that of the benefit, for a command that has both tables. No entry time is stored in two ways, zeros and 0001-01-01, which are one and the same when they are read.</summary>
		public const string SQL_IS_OF_BENEFIT="benefityearlymax.BenefitNum=benefit.BenefitNum AND (benefityearlymax.BenefitDateTEntry=benefit.SecDateTEntry "
			+"OR (YEAR(benefityearlymax.BenefitDateTEntry)<=1 AND YEAR(benefit.SecDateTEntry)<=1)) ";

		///<summary>The rows of these benefits, also one that was left behind by an earlier benefit with the same number.</summary>
		public static List<BenefitYearlyMax> GetForBenefits(List<long> listBenefitNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<BenefitYearlyMax>>(MethodBase.GetCurrentMethod(),listBenefitNums);
			}
			List<long> listBenefitNumsSaved=listBenefitNums.Where(x => x!=0).Distinct().ToList();
			if(listBenefitNumsSaved.Count==0) {
				return new List<BenefitYearlyMax>();
			}
			DataTable table=Db.GetTable("SELECT * FROM benefityearlymax WHERE BenefitNum IN ("+string.Join(",",listBenefitNumsSaved.Select(x => POut.Long(x)))+")");
			return table.Rows.Cast<DataRow>().Select(x => new BenefitYearlyMax {
				BenefitYearlyMaxNum=PIn.Long(x["BenefitYearlyMaxNum"].ToString()),
				BenefitNum=PIn.Long(x["BenefitNum"].ToString()),
				BenefitDateTEntry=PIn.DateT(x["BenefitDateTEntry"].ToString()),
				IsSeparate=PIn.Bool(x["IsSeparate"].ToString()),
			}).ToList();
		}

		///<summary>Sets YearlyMaximum of benefits that were just read, and returns the same list. Asks the database only when one of them can have a decision.</summary>
		public static List<Benefit> Fill(List<Benefit> listBenefits) {
			Meth.NoCheckMiddleTierRole();
			List<Benefit> listBenefitsLimits=listBenefits.FindAll(Benefits.IsLimitOfItsOwn);
			if(listBenefitsLimits.Count==0) {
				return listBenefits;
			}
			Dictionary<long,BenefitYearlyMax> dictionaryByBenefit=GetForBenefits(listBenefitsLimits.Select(x => x.BenefitNum).ToList()).ToDictionary(x => x.BenefitNum);
			foreach(Benefit benefit in listBenefitsLimits) {
				if(dictionaryByBenefit.TryGetValue(benefit.BenefitNum,out BenefitYearlyMax? benefitYearlyMax) && benefitYearlyMax.BenefitDateTEntry==benefit.SecDateTEntry) {
					benefit.YearlyMaximum=benefitYearlyMax.IsSeparate ? EnumYearlyMaximum.Separate : EnumYearlyMaximum.Counts;
				}
			}
			return listBenefits;
		}

		///<summary>Keeps the decision of a benefit that was just inserted or updated. A benefit that is no limit of its own has none.</summary>
		public static void Save(Benefit benefit) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),benefit);
				return;
			}
			InsuranceCalls.CheckDirect("BenefitYearlyMaxes.Save");
			if(benefit.YearlyMaximum==EnumYearlyMaximum.Undecided || !Benefits.IsLimitOfItsOwn(benefit)) {
				DeleteForBenefits("BenefitNum="+POut.Long(benefit.BenefitNum));
				return;
			}
			//The database wrote the entry time, and only it knows the time of a new benefit.
			Db.NonQ("INSERT INTO benefityearlymax (BenefitNum,BenefitDateTEntry,IsSeparate) "
				+"SELECT BenefitNum,SecDateTEntry,"+POut.Bool(benefit.YearlyMaximum==EnumYearlyMaximum.Separate)+" FROM benefit WHERE BenefitNum="+POut.Long(benefit.BenefitNum)+" "
				+"ON DUPLICATE KEY UPDATE BenefitDateTEntry=VALUES(BenefitDateTEntry),IsSeparate=VALUES(IsSeparate)");
		}

		///<summary>Removes the decisions of benefits that are about to be deleted. where: a condition on the table benefit, as the delete has it.</summary>
		public static void DeleteForBenefits(string where) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),where);
				return;
			}
			InsuranceCalls.CheckDirect("BenefitYearlyMaxes.DeleteForBenefits");
			Db.NonQ("DELETE FROM benefityearlymax WHERE BenefitNum IN (SELECT benefit.BenefitNum FROM benefit WHERE "+where+")");
		}

		///<summary>For benefits that are deleted and written again from another source, which can't know the decision (Trojan). A new limit takes that of the deleted one for the same codes, level, kind of period (a year or life) and
		///person, whatever the amounts, when exactly one fits; else it is undecided.</summary>
		public static void CarryOver(List<Benefit> listBenefitsDeleted,List<Benefit> listBenefitsNew) {
			Meth.NoCheckMiddleTierRole();
			foreach(Benefit benefit in listBenefitsNew.FindAll(x => x.YearlyMaximum==EnumYearlyMaximum.Undecided && Benefits.IsLimitOfItsOwn(x))) {
				List<Benefit> listBenefitsFitting=listBenefitsDeleted.FindAll(x => Benefits.IsLimitOfItsOwn(x) && x.PatPlanNum==benefit.PatPlanNum && Benefits.IsSameLimit(x,benefit));
				if(listBenefitsFitting.Count==1) {
					benefit.YearlyMaximum=listBenefitsFitting[0].YearlyMaximum;
				}
			}
		}
	}
}
