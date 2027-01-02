// Import of an eligibility answer (271) into an insurance plan: which of the plan's benefits is about the same thing as the payer's, and has another value (docs/specs/eligibility-import-compare.md). The payer's value takes
// the place of the old one; two lines for one thing make estimates wrong.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>What a person has to know about a row.</summary>
	[Flags]
	public enum BenefitCompareNotes {
		None=0,
		///<summary>The plan has several lines for a thing that has one value: one stays, with the payer's value.</summary>
		RemovesOthers=1,
		///<summary>The plan has several frequencies for it, which can all be true: a person chooses the line, or adds the payer's beside them.</summary>
		ChooseLine=2,
		///<summary>The answer itself has several values for it, for in and out of network for example.</summary>
		SeveralInAnswer=4,
		///<summary>The plan has a frequency or an age limit for a code group with the procedure in it.</summary>
		InCodeGroup=8,
		///<summary>A maximum of 0, which many payers send for one that they don't state.</summary>
		NoAmount=16,
		///<summary>The answer is about a dependent, and not for the whole family.</summary>
		OnlyThisPatient=32,
		///<summary>The plan's own line changes, and this patient has another one, which counts before it.</summary>
		PatientsOwnCounts=64,
	}

	///<summary>One benefit of the answer, with the payer's own words about it: the network, the plan's description.</summary>
	public sealed class BenefitOfPayer {
		public Benefit Benefit { get; }
		public string Words { get; }

		public BenefitOfPayer(Benefit benefit,string words="") {
			Benefit=benefit;
			Words=words;
		}
	}

	///<summary>One benefit of the answer beside what the plan has.</summary>
	public sealed class BenefitCompareRow {
		public Benefit Payer { get; }
		///<summary>Filled when the answer has several values for the thing.</summary>
		public string Words { get; internal set; }="";
		public BenefitCompareNotes Notes { get; internal set; }
		///<summary>The lines about the same thing that the payer's value may take the place of.</summary>
		public List<Benefit> ListInPlan { get; internal set; }=new List<Benefit>();
		///<summary>Lines that bear on it and never change: the plan's for a dependent, the code group's, this patient's own.</summary>
		public List<Benefit> ListBeside { get; internal set; }=new List<Benefit>();
		///<summary>With RemovesOthers: the lines that go when it is taken.</summary>
		public List<Benefit> ListRemoved { get; internal set; }=new List<Benefit>();
		public bool IsTaken { get; internal set; }
		///<summary>The line that gets the payer's value; null: the payer's is added.</summary>
		public Benefit? Replaced { get; internal set; }
		///<summary>Other values of the answer for the same thing.</summary>
		internal List<BenefitCompareRow> ListOthersOfAnswer { get; set; }=new List<BenefitCompareRow>();

		internal BenefitCompareRow(Benefit payer) {
			Payer=payer;
		}

		public bool Has(BenefitCompareNotes benefitCompareNote) {
			return (Notes&benefitCompareNote)!=0;
		}
	}

	public sealed class BenefitImportCompare {
		///<summary>Whether changed lines are ticked when the window opens: the payer's answer is why staff press Import. One that removes a line never is.</summary>
		public const bool IS_CHANGED_TAKEN=true;
		private readonly long _covCatNumGeneral;
		private readonly Func<Benefit,long,bool> _funcIsInCodeGroup;

		///<summary>covCatNumGeneral: the category General, which says the same as none. funcIsInCodeGroup: whether the benefit's procedure is in the code group.</summary>
		public BenefitImportCompare(long covCatNumGeneral,Func<Benefit,long,bool> funcIsInCodeGroup) {
			_covCatNumGeneral=covCatNumGeneral;
			_funcIsInCodeGroup=funcIsInCodeGroup;
		}

		public static BenefitImportCompare Make() {
			return new BenefitImportCompare(CovCats.GetForEbenCat(EbenefitCategory.General).CovCatNum,(x,codeGroupNum) => CodeGroups.IsProcInCodeGroup(ProcedureCodes.GetStringProcCode(x.CodeNum),codeGroupNum));
		}

		#region Compare
		///<summary>The rows to show, in the answer's order, and how many of the answer the plan has already.</summary>
		public List<BenefitCompareRow> Compare(List<Benefit> listPlan,List<BenefitOfPayer> listBenefitOfPayers,out int countSame) {
			countSame=0;
			List<BenefitOfPayer> listDistinct=GetDistinct(listBenefitOfPayers);
			List<BenefitCompareRow> listRows=new List<BenefitCompareRow>();
			foreach(BenefitOfPayer benefitOfPayer in listDistinct) {
				Benefit payer=benefitOfPayer.Benefit;
				//A line without a period may be the year's or the lifetime's: whose it is already is not taken twice.
				List<Benefit> listOfOthers=listRows.Where(x => !IsOneThing(x.Payer,payer)).SelectMany(x => x.ListInPlan).ToList();
				List<Benefit> listInPlan=Find(listPlan.FindAll(x => IsSameOwner(x,payer) && !listOfOthers.Exists(y => ReferenceEquals(x,y))),payer);
				BenefitCompareRow benefitCompareRow=new BenefitCompareRow(payer) { ListInPlan=listInPlan };
				if(HasAlready(listInPlan,payer)) {
					countSame++;
					continue;
				}
				if(listInPlan.Count==0 && !TryLookBeside(listPlan,benefitCompareRow)) {
					countSame++;
					continue;
				}
				if(listDistinct.Any(x => x!=benefitOfPayer && IsOneThing(x.Benefit,payer))) {
					benefitCompareRow.Notes|=BenefitCompareNotes.SeveralInAnswer;
					benefitCompareRow.Words=benefitOfPayer.Words;
				}
				if(listInPlan.Count==1) {
					benefitCompareRow.Replaced=listInPlan[0];
				}
				else if(listInPlan.Count>1 && GetPart(payer)==Part.Frequency) {
					benefitCompareRow.Notes|=BenefitCompareNotes.ChooseLine;
				}
				else if(listInPlan.Count>1) {
					benefitCompareRow.Notes|=BenefitCompareNotes.RemovesOthers;
					benefitCompareRow.Replaced=listInPlan.Find(x => IsSameValue(x,payer))??listInPlan[0];
					benefitCompareRow.ListRemoved=listInPlan.FindAll(x => x!=(object)benefitCompareRow.Replaced);
				}
				if(payer.PatPlanNum!=0) {
					benefitCompareRow.Notes|=BenefitCompareNotes.OnlyThisPatient;
				}
				else {//the patient's own line goes before the plan's, a frequency too (Procedures.HasMetFrequencyLimitation)
					benefitCompareRow.ListBeside.AddRange(Find(listPlan.FindAll(x => x.PatPlanNum!=0),payer).FindAll(x => !IsSameValue(x,payer)));
					if(benefitCompareRow.ListBeside.Exists(x => x.PatPlanNum!=0)) {
						benefitCompareRow.Notes|=BenefitCompareNotes.PatientsOwnCounts;
					}
				}
				if(GetPart(payer)==Part.Amount && payer.BenefitType==InsBenefitType.Limitations && payer.MonetaryAmt==0) {
					benefitCompareRow.Notes|=BenefitCompareNotes.NoAmount;
				}
				const BenefitCompareNotes NOTES_TO_DECIDE=BenefitCompareNotes.RemovesOthers|BenefitCompareNotes.ChooseLine|BenefitCompareNotes.SeveralInAnswer|BenefitCompareNotes.InCodeGroup|BenefitCompareNotes.NoAmount;
				benefitCompareRow.IsTaken=!benefitCompareRow.Has(NOTES_TO_DECIDE) && (benefitCompareRow.Replaced==null || IS_CHANGED_TAKEN);
				listRows.Add(benefitCompareRow);
			}
			foreach(BenefitCompareRow benefitCompareRow in listRows) {
				benefitCompareRow.ListOthersOfAnswer=listRows.FindAll(x => x!=benefitCompareRow && IsOneThing(x.Payer,benefitCompareRow.Payer));
			}
			return listRows;
		}

		///<summary>What the answer says twice is there once, with the time period when one of them has it.</summary>
		private List<BenefitOfPayer> GetDistinct(List<BenefitOfPayer> listBenefitOfPayers) {
			List<BenefitOfPayer> listDistinct=new List<BenefitOfPayer>();
			foreach(BenefitOfPayer benefitOfPayer in listBenefitOfPayers) {
				int idx=listDistinct.FindIndex(x => IsOneThing(x.Benefit,benefitOfPayer.Benefit) && (IsSameValue(x.Benefit,benefitOfPayer.Benefit) || IsSameValue(benefitOfPayer.Benefit,x.Benefit)));
				if(idx==-1) {
					listDistinct.Add(benefitOfPayer);
				}
				else if(listDistinct[idx].Benefit.TimePeriod==BenefitTimePeriod.None) {
					listDistinct[idx]=benefitOfPayer;
				}
			}
			return listDistinct;
		}

		///<summary>For a benefit that its owner has no line for. False: nothing is to do, since the plan or the code group says the same.</summary>
		private bool TryLookBeside(List<Benefit> listPlan,BenefitCompareRow benefitCompareRow) {
			Benefit payer=benefitCompareRow.Payer;
			if(payer.PatPlanNum!=0) {
				List<Benefit> listForEverybody=Find(listPlan.FindAll(x => x.PatPlanNum==0),payer);
				if(HasAlready(listForEverybody,payer)) {
					return false;
				}
				benefitCompareRow.ListBeside.AddRange(listForEverybody);
			}
			if(payer.CodeNum!=0 && GetPart(payer)!=Part.Amount) {
				List<Benefit> listOfGroups=listPlan.FindAll(x => x.CodeGroupNum!=0 && (x.PatPlanNum==0 || IsSameOwner(x,payer)) && x.BenefitType==payer.BenefitType && GetPart(x)==GetPart(payer)
					&& IsSameLevel(x,payer) && _funcIsInCodeGroup(payer,x.CodeGroupNum));
				if(listOfGroups.Exists(x => IsSameValue(x,payer))) {
					return false;
				}
				if(listOfGroups.Count>0) {
					benefitCompareRow.ListBeside.AddRange(listOfGroups);
					benefitCompareRow.Notes|=BenefitCompareNotes.InCodeGroup;
				}
			}
			return true;
		}

		///<summary>Of several frequencies one is enough, since they can all be true. Anything else has one value only.</summary>
		private static bool HasAlready(List<Benefit> listInPlan,Benefit payer) {
			return GetPart(payer)==Part.Frequency ? listInPlan.Exists(x => IsSameValue(x,payer)) : listInPlan.Count>0 && listInPlan.TrueForAll(x => IsSameValue(x,payer));
		}
		#endregion Compare

		#region One thing
		private enum Part { Amount,Frequency,Age }

		///<summary>A limit may be an amount, a frequency or an age: three things, which stand beside each other.</summary>
		private static Part GetPart(Benefit benefit) {
			if(benefit.BenefitType!=InsBenefitType.Limitations) {
				return Part.Amount;
			}
			return benefit.QuantityQualifier==BenefitQuantity.AgeLimit ? Part.Age : benefit.Quantity!=0 || benefit.QuantityQualifier!=BenefitQuantity.None ? Part.Frequency : Part.Amount;
		}

		private static bool IsSameOwner(Benefit benefit1,Benefit benefit2) {
			return benefit1.PatPlanNum==benefit2.PatPlanNum;//0: the plan's own. The plan's number may still be missing in a new one.
		}

		///<summary>Without a level it is for each person too (Benefits.GetAnnualMaxDisplay).</summary>
		private static bool IsSameLevel(Benefit benefit1,Benefit benefit2) {
			return (benefit1.CoverageLevel==BenefitCoverageLevel.Family)==(benefit2.CoverageLevel==BenefitCoverageLevel.Family);
		}

		private long GetCategory(Benefit benefit) {
			//A benefit of a procedure code has its category too when it comes from an answer, and not always when it was entered.
			return benefit.CodeNum!=0 || benefit.CodeGroupNum!=0 || benefit.CovCatNum==_covCatNumGeneral ? 0 : benefit.CovCatNum;
		}

		///<summary>About the same thing, whoever it is for and whatever its time period. An area that one of them doesn't name is no other one: an answer never names it.</summary>
		private bool IsSameSubject(Benefit benefit1,Benefit benefit2) {
			return benefit1.BenefitType==benefit2.BenefitType && benefit1.CodeNum==benefit2.CodeNum && benefit1.CodeGroupNum==benefit2.CodeGroupNum && GetCategory(benefit1)==GetCategory(benefit2)
				&& IsSameLevel(benefit1,benefit2) && GetPart(benefit1)==GetPart(benefit2) && (benefit1.ToothRange??"")==(benefit2.ToothRange??"")
				&& (benefit1.TreatArea==benefit2.TreatArea || benefit1.TreatArea==TreatmentArea.None || benefit2.TreatArea==TreatmentArea.None);
		}

		///<summary>Two benefits of the answer.</summary>
		private bool IsOneThing(Benefit benefit1,Benefit benefit2) {
			return IsSameOwner(benefit1,benefit2) && IsSameSubject(benefit1,benefit2)
				&& (!IsOfAPeriod(benefit1) || benefit1.TimePeriod==BenefitTimePeriod.None || benefit2.TimePeriod==BenefitTimePeriod.None || IsSamePeriod(benefit1,benefit2));
		}

		///<summary>The lines of the list about the payer's thing. What holds for life is another thing than what holds for a year; a period that one of them doesn't say is taken for the nearest.</summary>
		private List<Benefit> Find(List<Benefit> listPlan,Benefit payer) {
			List<Benefit> listFound=listPlan.FindAll(x => IsSameSubject(x,payer));
			if(!IsOfAPeriod(payer)) {
				return listFound;
			}
			foreach(Func<Benefit,bool> funcIsNearest in new Func<Benefit,bool>[] {
				x => payer.TimePeriod==BenefitTimePeriod.None ? IsYear(x) : IsSamePeriod(x,payer),
				x => x.TimePeriod==BenefitTimePeriod.None,
				x => payer.TimePeriod==BenefitTimePeriod.None })
			{
				List<Benefit> listNearest=listFound.FindAll(x => funcIsNearest(x));
				if(listNearest.Count>0) {
					return listNearest;
				}
			}
			return new List<Benefit>();
		}
		#endregion One thing

		#region Its value
		///<summary>Maximums, deductibles and copayments are of a year or of a life. A percentage, an age and a waiting period are of none, whatever stands there.</summary>
		private static bool IsOfAPeriod(Benefit benefit) {
			return GetPart(benefit)==Part.Amount && (benefit.BenefitType==InsBenefitType.Limitations || benefit.BenefitType==InsBenefitType.Deductible || benefit.BenefitType==InsBenefitType.CoPayment);
		}

		private static bool IsYear(Benefit benefit) {
			return benefit.TimePeriod==BenefitTimePeriod.CalendarYear || benefit.TimePeriod==BenefitTimePeriod.ServiceYear;
		}

		///<summary>Which year it is says the plan (InsPlan.MonthRenew), and not each of its lines.</summary>
		private static bool IsSamePeriod(Benefit benefit1,Benefit benefit2) {
			return benefit1.TimePeriod==benefit2.TimePeriod || (IsYear(benefit1) && IsYear(benefit2));
		}

		///<summary>Whether the payer's period takes the place of the plan's.</summary>
		private static bool IsPeriodTaken(Benefit plan,Benefit payer) {
			return !IsSamePeriod(plan,payer) && (GetPart(payer)==Part.Frequency || (IsOfAPeriod(payer) && payer.TimePeriod!=BenefitTimePeriod.None));
		}

		private static bool IsSameValue(Benefit plan,Benefit payer) {
			return plan.Percent==payer.Percent && plan.MonetaryAmt==payer.MonetaryAmt && plan.QuantityQualifier==payer.QuantityQualifier && plan.Quantity==payer.Quantity && !IsPeriodTaken(plan,payer);
		}
		#endregion Its value

		#region Take
		///<summary>The lines to choose from, for a row with ChooseLine; the last, null, adds the payer's beside them.</summary>
		public static List<Benefit?> GetChoices(BenefitCompareRow benefitCompareRow) {
			return benefitCompareRow.ListInPlan.Cast<Benefit?>().Append(null).ToList();
		}

		///<summary>Sets the tick. chosen: of GetChoices, for a row with ChooseLine. Another value of the answer for the same thing loses its tick, unless both are frequencies that don't take the same line.</summary>
		public static void SetTaken(BenefitCompareRow benefitCompareRow,bool isTaken,Benefit? chosen=null) {
			benefitCompareRow.IsTaken=isTaken;
			if(benefitCompareRow.Has(BenefitCompareNotes.ChooseLine)) {
				benefitCompareRow.Replaced=isTaken ? chosen : null;
			}
			if(!isTaken) {
				return;
			}
			foreach(BenefitCompareRow benefitCompareRowOther in benefitCompareRow.ListOthersOfAnswer) {
				if(GetPart(benefitCompareRow.Payer)!=Part.Frequency || (benefitCompareRow.Replaced!=null && benefitCompareRowOther.Replaced==(object)benefitCompareRow.Replaced)) {
					benefitCompareRowOther.IsTaken=false;
				}
			}
		}

		///<summary>Puts what was taken into the plan's list: a line that gets another value keeps its key and everything that the payer says nothing of.</summary>
		public static void Apply(List<Benefit> listPlan,List<BenefitCompareRow> listRows) {
			foreach(BenefitCompareRow benefitCompareRow in listRows.Where(x => x.IsTaken)) {
				Benefit payer=benefitCompareRow.Payer;
				Benefit? replaced=benefitCompareRow.Replaced;
				if(replaced==null) {
					listPlan.Add(payer);
					continue;
				}
				listPlan.RemoveAll(x => benefitCompareRow.ListRemoved.Exists(y => ReferenceEquals(x,y)));//two that say the same are equal (Benefit.Equals)
				if(IsPeriodTaken(replaced,payer)) {
					replaced.TimePeriod=payer.TimePeriod;
				}
				if(replaced.CodeNum!=0) {
					replaced.CovCatNum=0;//an earlier import stored both, and Edit Benefit takes only one
				}
				if(GetPart(payer)==Part.Frequency && replaced.CoverageLevel==BenefitCoverageLevel.Individual) {
					replaced.CoverageLevel=BenefitCoverageLevel.None;//as a person enters it: one with Individual gives way to any other (Procedures.HasMetFrequencyLimitation)
				}
				replaced.Percent=payer.Percent;
				replaced.MonetaryAmt=payer.MonetaryAmt;
				replaced.QuantityQualifier=payer.QuantityQualifier;
				replaced.Quantity=payer.Quantity;
			}
		}
		#endregion Take

		#region Texts
		///<summary>Its value in words. A percentage is of no period (IsOfAPeriod); an exclusion has no value but what it is.</summary>
		public static string GetTextOfValue(Benefit benefit) {
			string value=benefit.BenefitType==InsBenefitType.CoInsurance && benefit.Percent!=-1 ? benefit.Percent+"%" : BenefitEditRules.GetValueText(benefit);
			return value=="" ? BenefitEditRules.GetTypeName(benefit.BenefitType) : value;
		}

		///<summary>What the benefit is about: the procedure, code group or category, what is said of it, and the level.</summary>
		public static string GetTextOfThing(Benefit benefit) {
			string scope=Benefits.GetScopeName(benefit);
			List<string> listTexts=new List<string> { scope=="" ? Lans.g("BenefitImportCompare","General") : scope };
			switch(GetPart(benefit)) {
				case Part.Frequency:
					listTexts.Add(Lans.g("BenefitImportCompare","Frequency"));
					break;
				case Part.Age:
					listTexts.Add(Lans.g("BenefitImportCompare","Age Limit"));
					break;
				default:
					listTexts.Add(benefit.BenefitType==InsBenefitType.Limitations ? Lans.g("BenefitImportCompare","Maximum") : BenefitEditRules.GetTypeName(benefit.BenefitType));
					break;
			}
			if(benefit.CoverageLevel!=BenefitCoverageLevel.None) {
				listTexts.Add(Lans.g("enumBenefitCoverageLevel",benefit.CoverageLevel.ToString()));
			}
			return string.Join(", ",listTexts);
		}

		///<summary>What the plan has: the lines that the payer's value may take the place of, else those beside them.</summary>
		public static string GetTextInPlan(BenefitCompareRow benefitCompareRow) {
			if(benefitCompareRow.ListInPlan.Count==0) {
				return string.Join("\r\n",benefitCompareRow.ListBeside.Select(x => (x.CodeGroupNum==0 ? "" : Benefits.GetScopeName(x)+": ")+GetTextOfValue(x)+(x.PatPlanNum==benefitCompareRow.Payer.PatPlanNum ? ""
					: " "+(x.PatPlanNum==0 ? Lans.g("BenefitImportCompare","(for everybody)") : Lans.g("BenefitImportCompare","(this patient)")))));
			}
			return string.Join("\r\n",benefitCompareRow.ListInPlan.Select(x => GetTextOfValue(x)+(benefitCompareRow.IsTaken && benefitCompareRow.Has(BenefitCompareNotes.ChooseLine)
				&& ReferenceEquals(x,benefitCompareRow.Replaced) ? " "+Lans.g("BenefitImportCompare","(this one)") : "")));
		}

		///<summary>A whole line of the plan, as Edit Benefit shows it.</summary>
		public static string GetTextOfLine(Benefit benefit) {
			return BenefitEditRules.GetPreviewText(benefit,CovCats.GetDesc(benefit.CovCatNum),benefit.CodeNum==0 ? "" : ProcedureCodes.GetStringProcCode(benefit.CodeNum),
				benefit.CodeGroupNum==0 ? "" : CodeGroups.GetGroupName(benefit.CodeGroupNum),string.IsNullOrWhiteSpace(benefit.ToothRange) ? "" : Tooth.DisplayToothList(benefit.ToothRange),isPat:benefit.PatPlanNum!=0);
		}

		///<summary>What a person has to know about the row, a line for each; "" for a plain one.</summary>
		public static string GetTextOfNotes(BenefitCompareRow benefitCompareRow) {
			string Translate(string text) => Lans.g("BenefitImportCompare",text);
			string beside=string.Join(", ",benefitCompareRow.ListBeside.Where(x => x.PatPlanNum!=0).Select(GetTextOfValue));
			List<string> listTexts=new List<string>();
			if(benefitCompareRow.Has(BenefitCompareNotes.SeveralInAnswer)) {
				listTexts.Add(Translate("The payer has more than one value for it.")+(benefitCompareRow.Words=="" ? "" : " "+Translate("This one:")+" "+benefitCompareRow.Words));
			}
			if(benefitCompareRow.Has(BenefitCompareNotes.RemovesOthers)) {
				listTexts.Add(Translate("The plan has more than one line for it. If you take it, one line stays, with the payer's value. Removed:")+" "+string.Join("; ",benefitCompareRow.ListRemoved.Select(GetTextOfLine)));
			}
			if(benefitCompareRow.Has(BenefitCompareNotes.ChooseLine)) {
				listTexts.Add(Translate("The plan has more than one line for it. If you take it, you choose which one gets the payer's value."));
			}
			if(benefitCompareRow.Has(BenefitCompareNotes.InCodeGroup)) {
				listTexts.Add(Translate("The plan has a limit for the code group of this procedure. If you take this one, it stands beside it."));
			}
			if(benefitCompareRow.Has(BenefitCompareNotes.NoAmount)) {
				listTexts.Add(Translate("Many payers send 0 when they don't state a maximum. If you take it, insurance pays nothing."));
			}
			if(benefitCompareRow.Has(BenefitCompareNotes.OnlyThisPatient)) {
				listTexts.Add(Translate("Only for this patient.")+(benefitCompareRow.ListInPlan.Count==0 && benefitCompareRow.ListBeside.Exists(x => x.PatPlanNum==0)
					? " "+Translate("The plan's own line stays as it is for everybody else.") : ""));
			}
			if(benefitCompareRow.Has(BenefitCompareNotes.PatientsOwnCounts)) {
				listTexts.Add(Translate("This patient has a line of their own, which still counts:")+" "+beside);
			}
			return string.Join("\r\n",listTexts);
		}
		#endregion Texts
	}
}
