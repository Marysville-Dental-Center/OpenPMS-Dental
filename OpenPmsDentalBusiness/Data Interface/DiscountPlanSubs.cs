using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;
using CodeBase;
using OpenPmsDentalBusiness.Api.InsuranceSetup;


namespace OpenPmsDentalBusiness {
	///<summary></summary>
	public class DiscountPlanSubs{
		#region Methods - Get
		///<summary>Gets one DiscountPlanSub from the db.</summary>
		public static DiscountPlanSub GetOne(long discountSubNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<DiscountPlanSub>(MethodBase.GetCurrentMethod(),discountSubNum);
			}
			return Crud.DiscountPlanSubCrud.SelectOne(discountSubNum);
		}

		///<summary>Null when the patient has none. An old patient can have two: it is always the first one made, wherever the table keeps it.</summary>
		public static DiscountPlanSub GetSubForPat(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<DiscountPlanSub>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT * FROM discountplansub WHERE PatNum = "+POut.Long(patNum)+" ORDER BY DiscountSubNum";
			return Crud.DiscountPlanSubCrud.SelectOne(command);
		}

		public static List<DiscountPlanSub> GetSubsForPats(List<long> listPatNums) {
			if(listPatNums.Count<1) {
				return new List<DiscountPlanSub>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<DiscountPlanSub>>(MethodBase.GetCurrentMethod(),listPatNums);
			}
			string command="SELECT * FROM discountplansub WHERE PatNum IN ("+string.Join(",",listPatNums)+")";
			return Crud.DiscountPlanSubCrud.SelectMany(command);
		}

		///<summary>For the plan year of a day: without a start date the plan's years are the calendar years, so it starts on January 1 of the day's year. From January 1 on, work that was planned in the year before had
		///no plan otherwise, and its discount was stored as 0. A start date is given back as it is.</summary>
		public static DateTime GetAnnualMaxDateEffective(DateTime dateEffective,DateTime dateRefPoint) {
			Meth.NoCheckMiddleTierRole();
			if(dateEffective.Year>=1880 || dateRefPoint.Year<1880) {
				return GetAnnualMaxDateEffective(dateEffective);
			}
			return dateEffective.AddYears(dateRefPoint.Year-dateEffective.Year);
		}

		///<summary>One start for several procedures, each in its own year, by the earliest: the totals of the years are counted from it.</summary>
		public static DateTime GetAnnualMaxDateEffective(DateTime dateEffective,List<Procedure> listProcedures) {
			Meth.NoCheckMiddleTierRole();
			return GetAnnualMaxDateEffective(dateEffective,listProcedures.Select(x => x.ProcDate).Where(x => x.Year>=1880).DefaultIfEmpty().Min());
		}

		/// <summary>Returns the start date for the passed in effective date, with a modified year to the current year.</summary>
		public static DateTime GetAnnualMaxDateEffective(DateTime dateEffective) {
			Meth.NoCheckMiddleTierRole();
			DateTime dateStart=dateEffective;
			if(dateStart.Year < 1880) {//example 0001
				dateStart=dateStart.AddYears(DateTime.Now.Year-dateStart.Year);//=0001.AddYears(2024-0001)
			}
			return dateStart;
		}

		///<summary></summary>
		public static DateTime GetAnnualMaxDateTerm(DateTime dateTerm) {
			Meth.NoCheckMiddleTierRole();
			DateTime dateEnd=dateTerm;
			if(dateEnd.Year < 1880) {
				dateEnd=DateTime.MaxValue;
			}
			return dateEnd;
		}

		///<summary>Returns a DateTime. If the reference point is within the provided date range, it will set dateEffective.Year to the closest year of the reference point.</summary>
		public static DateTime GetDateEffectiveForAnnualDateRangeSegment(DateTime dateRefPoint,DateTime dateEffective,DateTime dateTerm) {
			Meth.NoCheckMiddleTierRole();
			dateRefPoint=dateRefPoint.Date;//the year's last day is in it to its end
			if(dateRefPoint<dateEffective || dateRefPoint>dateTerm) {//Outside of date range
				return dateEffective;
			}
			return GetAnnualSegmentStart(dateRefPoint,dateEffective);
		}

		///<summary>The start of the plan year that holds dateRefPoint: the latest anniversary of dateEffective on or before it. Fork fix (owner,
		///2026-12-04): the year-by-year loop this replaces went one year too far for a reference point earlier in its year than the anniversary
		///(effective 1 Mar 2020, 1 Feb 2023 was put in the year from 1 Mar 2023 instead of 1 Mar 2022). It still steps a year at a time, as
		///before, so a 29 February start becomes 28 February from the next year on (Open Dental's leap-year tests).</summary>
		private static DateTime GetAnnualSegmentStart(DateTime dateRefPoint,DateTime dateEffective) {
			DateTime dateStart=dateEffective;
			while(dateStart.AddYears(1)<=dateRefPoint) {
				dateStart=dateStart.AddYears(1);
			}
			return dateStart;
		}

		///<summary>Returns a DateTime. If the reference point is within the provided date range, it will set dateTerm.Year to the closest year of the reference point.</summary>
		public static DateTime GetDateTermForAnnualDateRangeSegment(DateTime dateRefPoint,DateTime dateEffective,DateTime dateTerm) {
			Meth.NoCheckMiddleTierRole();
			dateRefPoint=dateRefPoint.Date;//the year's last day is in it to its end
			if(dateRefPoint<dateEffective || dateRefPoint>dateTerm) {//Outside of date range
				return dateTerm;
			}
			dateEffective=GetAnnualSegmentStart(dateRefPoint,dateEffective);
			if(dateTerm>dateEffective.AddYears(1)) {
				dateTerm=dateEffective.AddYears(1).AddDays(-1);
			}
			return dateTerm;
		}

		#endregion Methods - Get
		#region Methods - Update
		///<summary></summary>
		public static void Update(DiscountPlanSub discountPlanSub) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),discountPlanSub);
				return;
			}
			InsuranceCalls.CheckDirect("DiscountPlanSubs.Update");
			Crud.DiscountPlanSubCrud.Update(discountPlanSub);
		}

		///<summary>Updates all TP procedures.DiscountPlanAmt in the associated DiscountPlanSub date range. Order priority is based on TreatPlanPriority.</summary>
		public static void UpdateAssociatedDiscountPlanAmts(List<DiscountPlanSub> listDiscountPlanSubs,bool isDiscountPlanSubBeingDeleted=false) {
			Meth.NoCheckMiddleTierRole();
			InsuranceCalls.CheckDirect("DiscountPlanSubs.UpdateAssociatedDiscountPlanAmts");
			if(listDiscountPlanSubs.IsNullOrEmpty()) {
				return;
			}
			List<long> listPatNums=listDiscountPlanSubs.Select(x=>x.PatNum).Distinct().ToList();
			//Get all TP'd procs for all patient DiscountPlanSubs
			List<Procedure> listProcedures=Procedures.GetAllForPatsAndStatuses(listPatNums,ProcStat.TP);
			//Get all adjustments for all patient DiscountPlanSubs
			List<Adjustment> listAdjustments=Adjustments.GetAdjustForPats(listPatNums);
			//Get all DiscountPlans for all patient DiscountPlanSubs
			List<DiscountPlan> listDiscountPlans=DiscountPlans.GetForPats(listPatNums);
			for(int i=0;i<listDiscountPlanSubs.Count;i++) {
				DiscountPlanSub discountPlanSub=listDiscountPlanSubs[i];
				DiscountPlan discountPlan=listDiscountPlans.FirstOrDefault(x=>x.DiscountPlanNum==discountPlanSub.DiscountPlanNum);
				if(discountPlan==null) {
					continue;
				}
				//List of TP procedures for the discountPlanSub, that fall within the discount plan sub date range.
				List<Procedure> listProceduresForPat=listProcedures.FindAll(x=>x.PatNum==discountPlanSub.PatNum);
				//List of Existing discountPlan adjustments, should only be populated if patient had a prior DPlan of the same type.
				List<Adjustment> listAdjustmentsForPat=listAdjustments.FindAll(x=>x.PatNum==discountPlanSub.PatNum && x.AdjType==discountPlan.DefNum);
				if(listProceduresForPat.IsNullOrEmpty()) {
					continue;
				}
				if(isDiscountPlanSubBeingDeleted) { //If the discount plan sub is being dropped, set all associated procs DiscountPlanAmt to 0;
					listProceduresForPat.ForEach(x=>x.DiscountPlanAmt=0);
				}
				else { //Otherwise compute the DiscountPlanAmt for all procedures within the date range.
					listProceduresForPat=Procedures.SortListByTreatPlanPriority(listProceduresForPat);
					//Iterates over all of the listProceduresForPat and sets the procedure.DiscountPlanAmt in memory
					List<DiscountPlanProc> listDiscountPlanProcs=DiscountPlans.GetDiscountPlanProc(listProceduresForPat,discountPlanSub:discountPlanSub,discountPlan:discountPlan,listAdjustments:listAdjustmentsForPat);
					for(int j=0;j<listProceduresForPat.Count;j++) {
						long procNum=listProceduresForPat[j].ProcNum;
						listProceduresForPat[j].DiscountPlanAmt=listDiscountPlanProcs.FirstOrDefault(x=>x.ProcNum==procNum).DiscountPlanAmt;
					}
				}
				Procedures.UpdateDiscountPlanAmts(listProceduresForPat);
			}
		}

		#endregion
		#region Methods - Modify
		///<summary></summary>
		public static long Insert(DiscountPlanSub discountPlanSub) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				discountPlanSub.DiscountSubNum=Meth.GetLong(MethodBase.GetCurrentMethod(),discountPlanSub);
				return discountPlanSub.DiscountSubNum;
			}
			InsuranceCalls.CheckDirect("DiscountPlanSubs.Insert");
			return Crud.DiscountPlanSubCrud.Insert(discountPlanSub);
		}

		///<summary></summary>
		public static void Delete(long discountSubNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),discountSubNum);
				return;
			}
			InsuranceCalls.CheckDirect("DiscountPlanSubs.Delete");
			Crud.DiscountPlanSubCrud.Delete(discountSubNum);
		}

		///<summary>Drops the patient's discount plan because the patient has insurance: takes the discount amounts off the treatment planned procedures, as
		///dropping it by hand does, keeps a note of the subscriber as a commlog (RULES-B, B10), then deletes it and logs that.</summary>
		public static void DropForInsurance(DiscountPlanSub discountPlanSub) {
			Meth.NoCheckMiddleTierRole();
			if(InsuranceCalls.IsRouted()) {//MA-ROUTE-INS
				DiscountPlanCalls.DropForInsurance(discountPlanSub.DiscountSubNum);
				return;
			}
			UpdateAssociatedDiscountPlanAmts(new List<DiscountPlanSub> { discountPlanSub },isDiscountPlanSubBeingDeleted:true);
			//As it is now: the caller's copy may be older than the note, or another computer may have dropped the plan and kept the note already.
			List<DiscountPlanSub> listDiscountPlanSubs=GetSubsForPats(new List<long> { discountPlanSub.PatNum });
			for(int i=0;i<listDiscountPlanSubs.Count;i++) {
				if(string.IsNullOrWhiteSpace(listDiscountPlanSubs[i].SubNote)) {
					continue;
				}
				Commlog commlog=new Commlog();
				commlog.PatNum=listDiscountPlanSubs[i].PatNum;
				commlog.CommDateTime=DateTime.Now;
				commlog.CommType=Commlogs.GetTypeAuto(CommItemTypeAuto.MISC);
				commlog.Note=Lans.g("Commlogs","Subscriber note from dropped discount plan, saved copy")+": "+listDiscountPlanSubs[i].SubNote;
				commlog.UserNum=Security.CurUser.UserNum;
				Commlogs.Insert(commlog,CommlogOrigin.DiscountPlan);
			}
			DeleteForPatient(discountPlanSub.PatNum);
			string logText=Lans.g("ContrFamily","The discount plan")+" "+DiscountPlans.GetPlan(discountPlanSub.DiscountPlanNum)?.Description+" "
				+Lans.g("ContrFamily","was automatically dropped due to patient having an insurance plan.");
			SecurityLogs.MakeLogEntry(EnumPermType.DiscountPlanAddDrop,discountPlanSub.PatNum,logText);
		}

		public static void DeleteForPatient(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),patNum);
				return;
			}
			InsuranceCalls.CheckDirect("DiscountPlanSubs.DeleteForPatient");
			string command="DELETE FROM discountplansub WHERE PatNum = "+POut.Long(patNum);
			Db.NonQ(command);
		}
		#endregion Methods - Modify
		#region Methods - Misc
		///<summary>Returns 0 if the patient has no discount plan, or if the given date is not within the effective and term dates.</summary>
		public static long GetDiscountPlanNumForPat(long patNum,DateTime date=default(DateTime)) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetLong(MethodBase.GetCurrentMethod(),patNum,date);
			}
			string command="SELECT DiscountPlanNum FROM discountplansub WHERE PatNum = "+POut.Long(patNum)+" ";
			if(date.Year>1880) {
				command+="AND ("+POut.Date(date)+">=DateEffective) "
					+"AND ("+DbHelper.IsDateEmpty("DateTerm")+" OR "+POut.Date(date)+"<=DateTerm)";
			}
			return Db.GetLong(command);
		}

		///<summary>Returns true if the patient passed in is subscribed to a discount plan (includes plans that are out of date). Otherwise false.</summary>
		public static bool HasDiscountPlan(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT COUNT(*) FROM discountplansub WHERE PatNum="+POut.Long(patNum);
			return Db.GetInt(command)>0;
		}

		#endregion Methods - Misc
	}
}