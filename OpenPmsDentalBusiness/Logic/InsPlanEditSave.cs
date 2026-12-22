// BUGS-INSURANCE (docs/port-notes/BUGS-INSURANCE.md): what the Edit Insurance Plan window's Save does to the plan, its benefits, its substitution
// codes and its billing overrides. The plan can be a new one, one picked from the list or the patient's own, and other subscribers may share it:
// this class decides whether the plan shown is changed for everyone on it or this subscription gets a plan of its own, and writes that. The window
// asks the questions before it and saves the subscription, the estimates and the logs after it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>Which plan row the save of the Edit Insurance Plan window writes.</summary>
	public enum InsPlanWrite {
		///<summary>No plan row is written. Changes of the benefits and substitution codes, if any, go to the plan shown.</summary>
		None,
		///<summary>The plan shown is updated, for everyone on it.</summary>
		Update,
		///<summary>A new plan is inserted for this subscription, with the values shown; the plan shown stays as it was, for the others.</summary>
		InsertCopy,
		///<summary>The empty plan made when the window opened (new insurance) takes the values shown; the plan picked from the list stays as it was.</summary>
		FillNewPlan,
	}

	///<summary>One save of the plan part of the Edit Insurance Plan window. Fill the fields, then call Save.</summary>
	public class InsPlanEditSave {
		///<summary>The plan the window opened on. With IsNewPlan, the empty plan made just before the window opened.</summary>
		public InsPlan PlanOpened=new InsPlan();
		///<summary>The plan shown, as edited. Its PlanNum is another one than PlanOpened's when it was picked from the list. After Save it is the plan
		///the subscription is on, PlanNum included.</summary>
		public InsPlan PlanShown=new InsPlan();
		///<summary>The plan shown as it was before the edits.</summary>
		public InsPlan PlanShownOriginal=new InsPlan();
		///<summary>The subscription edited, or null when the plan was opened from the list of plans. Save sets its PlanNum, in memory only.</summary>
		public InsSub? Sub;
		public long PatNum;
		///<summary>The benefits of the plan shown and the patient's own ones, as they were read.</summary>
		public List<Benefit> ListBenefitsOriginal=new List<Benefit>();
		///<summary>The same list as edited.</summary>
		public List<Benefit> ListBenefits=new List<Benefit>();
		///<summary>The substitution codes of the plan shown as they were read and as edited; null when they were not edited.</summary>
		public List<SubstitutionLink>? ListSubstitutionLinksOriginal;
		public List<SubstitutionLink>? ListSubstitutionLinks;
		public bool IsNewPlan;
		///<summary>"Change Plan for all subscribers"; false for "Create new Plan if needed".</summary>
		public bool IsForAll;
		///<summary>The user has InsPlanEdit. Without it only another plan can be picked; nothing of a plan is changed.</summary>
		public bool CanEditPlan;
		///<summary>Insurance history was entered in the window, on the plan it opened on.</summary>
		public bool HasInsHist;
		///<summary>True while the empty new plan is being deleted: an ApplicationException then says why it could not be.</summary>
		public bool IsDeletingNewPlan { get; private set; }

		private bool IsPicked => PlanShown.PlanNum!=PlanOpened.PlanNum;

		public bool IsPlanChanged => !InsPlans.AreEqualValue(PlanShown,PlanShownOriginal);

		///<summary>Which plan row is written. countOtherSubs: the subscriptions on the plan shown besides the one edited.</summary>
		public static InsPlanWrite GetWrite(bool isFromList,bool isNewPlan,bool isPicked,bool isPlanChanged,bool areListsChanged,bool isForAll,
			int countOtherSubs)
		{
			Meth.NoCheckMiddleTierRole();
			InsPlanWrite insPlanWriteShown=isPlanChanged ? InsPlanWrite.Update : InsPlanWrite.None;
			if(isFromList || isForAll) {
				return insPlanWriteShown;
			}
			bool isChanged=isPlanChanged || areListsChanged;
			if(isNewPlan) {
				return isPicked && isChanged ? InsPlanWrite.FillNewPlan : insPlanWriteShown;
			}
			return isChanged && countOtherSubs>0 ? InsPlanWrite.InsertCopy : insPlanWriteShown;
		}

		///<summary>True when a benefit of the plan was added, changed or removed. The patient's own benefits do not count: no other subscriber has
		///them.</summary>
		public static bool ArePlanBenefitsChanged(List<Benefit> listBenefitsOriginal,List<Benefit> listBenefits) {
			Meth.NoCheckMiddleTierRole();
			List<Benefit> listBenefitsOld=listBenefitsOriginal.FindAll(IsPlanBenefit);
			List<Benefit> listBenefitsNew=listBenefits.FindAll(IsPlanBenefit);
			return listBenefitsNew.Count!=listBenefitsOld.Count
				|| listBenefitsNew.Any(x => x.BenefitNum==0 || !listBenefitsOld.Any(y => y.BenefitNum==x.BenefitNum && !Benefits.IsChanged(x,y)));
		}

		///<summary>True when the substitution codes were edited and differ from what was read.</summary>
		public static bool AreLinksChanged(List<SubstitutionLink>? listLinksOriginal,List<SubstitutionLink>? listLinks) {
			Meth.NoCheckMiddleTierRole();
			if(listLinks==null) {
				return false;
			}
			listLinksOriginal=listLinksOriginal??new List<SubstitutionLink>();
			return listLinks.Count!=listLinksOriginal.Count
				|| listLinks.Any(x => !listLinksOriginal.Any(y => y.SubstitutionLinkNum==x.SubstitutionLinkNum && y.CodeNum==x.CodeNum
					&& y.SubstitutionCode==x.SubstitutionCode && y.SubstOnlyIf==x.SubstOnlyIf));
		}

		///<summary>A benefit of the plan, for everyone on it; else the patient's own (PatPlanNum).</summary>
		private static bool IsPlanBenefit(Benefit benefit) {
			return benefit!=null && benefit.PatPlanNum==0;
		}

		///<summary>Writes the plan, its benefits, substitution codes and billing overrides, and sets Sub.PlanNum to the plan now used. Throws an
		///ApplicationException, with nothing written, when the empty new plan has to go and cannot be deleted (IsDeletingNewPlan).</summary>
		public InsPlanWrite Save() {
			long planNumShown=PlanShown.PlanNum;
			bool isPicked=IsPicked;
			InsPlanWrite insPlanWrite=InsPlanWrite.None;
			if(CanEditPlan) {
				bool areListsChanged=ArePlanBenefitsChanged(ListBenefitsOriginal,ListBenefits)
					|| AreLinksChanged(ListSubstitutionLinksOriginal,ListSubstitutionLinks);
				int countOtherSubs=0;
				if(Sub!=null) {//Counted now: another subscription can have been added since the window opened.
					countOtherSubs=InsSubs.GetSubscriberCountForPlan(planNumShown,Sub.InsSubNum);
				}
				insPlanWrite=GetWrite(isFromList:Sub==null,IsNewPlan,isPicked,IsPlanChanged,areListsChanged,IsForAll,countOtherSubs);
			}
			if(IsNewPlan && isPicked && insPlanWrite!=InsPlanWrite.FillNewPlan) {
				DeleteNewPlan();
			}
			else if(isPicked && insPlanWrite.In(InsPlanWrite.None,InsPlanWrite.Update) && HasInsHist) {
				ClaimProcs.UpdatePlanNumForInsHist(PatNum,PlanOpened.PlanNum,planNumShown);
			}
			switch(insPlanWrite) {
				case InsPlanWrite.Update:
					InsPlans.Update(PlanShown);
					break;
				case InsPlanWrite.InsertCopy:
					InsPlans.Insert(PlanShown);//gives it a new primary key
					break;
				case InsPlanWrite.FillNewPlan:
					PlanShown.PlanNum=PlanOpened.PlanNum;
					InsPlans.Update(PlanShown);
					break;
			}
			SaveBenefits(insPlanWrite);
			if(insPlanWrite.In(InsPlanWrite.InsertCopy,InsPlanWrite.FillNewPlan)) {
				SubstitutionLinks.InsertForNewPlan(PlanShown.PlanNum,ListSubstitutionLinks??SubstitutionLinks.GetAllForPlans(planNumShown));
				InsPlanPreferences.CopyToNewPlan(PlanShown.PlanNum,planNumShown);
			}
			else if(CanEditPlan && AreLinksChanged(ListSubstitutionLinksOriginal,ListSubstitutionLinks)) {
				SubstitutionLinks.Sync(ListSubstitutionLinks,ListSubstitutionLinksOriginal??new List<SubstitutionLink>());
			}
			if(Sub!=null) {
				Sub.PlanNum=PlanShown.PlanNum;
			}
			return insPlanWrite;
		}

		///<summary>Deletes the empty plan made when the window opened: the subscription goes to the plan picked. The subscription stays, it is used
		///after this.</summary>
		private void DeleteNewPlan() {
			IsDeletingNewPlan=true;
			if(HasInsHist) {//first: InsPlans.Delete refuses a plan with history rows
				ClaimProcs.UpdatePlanNumForInsHist(PatNum,PlanOpened.PlanNum,PlanShown.PlanNum);
			}
			InsPlans.Delete(PlanOpened,canDeleteInsSub:false,doInsertInsEditLogs:false);
			InsEditLogs.DeletePreInsertedLogsForPlanNum(PlanOpened.PlanNum);
			IsDeletingNewPlan=false;
		}

		///<summary>Saves the benefits edited. A plan of its own gets copies of the plan's benefits and the plan shown keeps its rows; the patient's own
		///benefits are the same rows whatever plan the subscription is on.</summary>
		private void SaveBenefits(InsPlanWrite insPlanWrite) {
			List<Benefit> listBenefitsOld=ListBenefitsOriginal;
			if(insPlanWrite.In(InsPlanWrite.InsertCopy,InsPlanWrite.FillNewPlan)) {
				listBenefitsOld=ListBenefitsOriginal.FindAll(x => !IsPlanBenefit(x));
				if(insPlanWrite==InsPlanWrite.FillNewPlan) {//the default benefits it was made with go
					listBenefitsOld.AddRange(Benefits.GetForPlanOrPatPlan(PlanShown.PlanNum,0));
				}
				List<Benefit> listBenefitsPlan=ListBenefits.FindAll(IsPlanBenefit);
				for(int i=0;i<listBenefitsPlan.Count;i++) {
					listBenefitsPlan[i].PlanNum=PlanShown.PlanNum;
					listBenefitsPlan[i].BenefitNum=0;//inserted by UpdateList
				}
			}
			if(listBenefitsOld.Count>0 || ListBenefits.Count>0) {
				Benefits.UpdateList(listBenefitsOld,ListBenefits);
			}
		}
	}
}
