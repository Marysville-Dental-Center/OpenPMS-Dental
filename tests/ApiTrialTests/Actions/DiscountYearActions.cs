// The turn of a discount plan's year (part of the insurance setup area): what the plan has given counts toward its yearly maximum of that year alone. The year begins on the day the member's plan did, or
// on January 1 for a member without a start date. The work is planned for this year and for the next one; a visit after New Year gets an examination in Edit Appointment.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class DiscountYearActions {
		private const string FILLING="D2392";
		private const string CROWN="D2740";
		private const string EXAM="D0120";

		public static readonly TrialAction[] Actions=GetCases().SelectMany(x => new[] {
			new TrialAction("The discount plan's year turns, "+x.Name+": the plan is saved",y => Arrange(y,x),y => {
				TreatmentPlansActions.InModule(y,"treatplan",controlTreat => Press(controlTreat,"ToolBarMainCreate_Click"));
				SayWork(y);
			}) { Permission=EnumPermType.TPModule },
			new TrialAction("The discount plan's year turns, "+x.Name+": the member's window is saved",y => Arrange(y,x),y => {
				y.Windows[nameof(FormDiscountPlanSubEdit)]=form => {
					Type(form,"textSubNote","The year turns.");
					Press(form,"butSave_Click");
				};
				InsuranceSetupRows.InFamily(y,controlFamily => Press(controlFamily,"ToolButDiscount_Click"));
				SayWork(y);
			}) { Permission=EnumPermType.FamilyModule },
			new TrialAction("The discount plan's year turns, "+x.Name+": an examination is added to the visit",y => Arrange(y,x),y => {
				y.Windows[nameof(FormApptEdit)]=form => {
					Control control=Get<Control>(form,"listQuickAdd");
					int index=Get<List<Def>>(form,"_listDefsApptProcsQuickAdd").FindIndex(z => z.DefNum==y.Keys["quick"]);
					Point point=Enumerable.Range(1,2000).Select(z => new Point(5,z)).First(z => Equals(control.GetType().GetMethod("IndexFromPoint",new[] { typeof(Point) })!.Invoke(control,new object[] { z }),index));
					Set(form,"_isClickLocked",false);//for a moment after it opened, against a double click
					Press(form,"listQuickAdd_MouseDown",control,new MouseEventArgs(MouseButtons.Left,1,point.X,point.Y,0));
					Press(form,"butSave_Click");
				};
				using FormApptEdit formApptEdit=new FormApptEdit(y.Keys["appointment"]);
				y.Say("Closed with",formApptEdit.ShowDialog());
				SayWork(y);
			}) { Permission=EnumPermType.AppointmentEdit },
		}).ToArray();

		private sealed class Case {
			public string Name="";
			///<summary>MinValue: the member has no start date.</summary>
			public DateTime DateEffective;
			public DateTime DateTerm;
			///<summary>The plan gave 310 of its 320 on this day.</summary>
			public DateTime DateUsed;
			public DateTime DateVisit;
		}

		private static IEnumerable<Case> GetCases() {
			int year=DateTime.Today.Year;
			DateTime dateUsed=DateTime.Today.DayOfYear>25 ? DateTime.Today.AddDays(-20) : new DateTime(year,1,1);
			DateTime dateVisit=new DateTime(year+1,1,5);
			yield return new Case { Name="no start date, a visit after New Year",DateUsed=dateUsed,DateVisit=dateVisit };
			yield return new Case { Name="no start date, all in this year",DateUsed=dateUsed,DateVisit=DateTime.Today };
			yield return new Case { Name="no start date, it ends with this year, a visit after New Year",DateTerm=new DateTime(year,12,31),DateUsed=dateUsed,DateVisit=dateVisit };
			yield return new Case { Name="begun in July of last year, used and visited in one year of the plan",DateEffective=new DateTime(year-1,7,15),DateUsed=dateUsed,DateVisit=dateVisit };
			yield return new Case { Name="begun in July of last year, used before the anniversary",DateEffective=new DateTime(year-1,7,15),DateUsed=new DateTime(year,7,1),DateVisit=dateVisit };
			yield return new Case { Name="begun on January 10, a visit before the anniversary",DateEffective=new DateTime(year,1,10),DateUsed=dateUsed,DateVisit=dateVisit };
			yield return new Case { Name="begun on January 10, a visit after the anniversary",DateEffective=new DateTime(year,1,10),DateUsed=dateUsed,DateVisit=dateVisit.AddDays(7) };
		}

		///<summary>A crown is planned for the visit, a filling for today: the plan would give 300 and 49.50, and 15 for an examination.</summary>
		private static void Arrange(TrialContext trialContext,Case caseYear) {
			TreatmentPlansActions.ArrangeActive(trialContext);
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			long feeSchedNum=FeeSchedT.CreateFeeSched(FeeScheduleType.Normal,"Discount plan of the trial",isGlobal:true);
			FeeT.CreateFee(feeSchedNum,ProcedureCodes.GetCodeNum(CROWN),900);
			FeeT.CreateFee(feeSchedNum,ProcedureCodes.GetCodeNum(FILLING),150.5);
			FeeT.CreateFee(feeSchedNum,ProcedureCodes.GetCodeNum(EXAM),45);
			long adjType=Defs.GetDefsForCategory(DefCat.AdjTypes,true).First(x => x.ItemValue=="-").DefNum;
			trialContext.Keys["discountplan"]=DiscountPlanT.CreateDiscountPlan("Example discount plan",defNum:adjType,feeSchedNum:feeSchedNum,annualMax:320).DiscountPlanNum;
			DiscountPlanSubT.CreateDiscountPlanSub(patient.PatNum,trialContext.Keys["discountplan"],caseYear.DateEffective,caseYear.DateTerm);
			trialContext.Keys["done"]=ProcedureT.CreateProcedure(patient,CROWN,ProcStat.C,"30",1210,procDate:caseYear.DateUsed,clinicNum:Rows.CLINIC).ProcNum;//the program makes such an adjustment with its procedure, always
			DataCore.NonQ("DELETE FROM adjustment WHERE PatNum="+POut.Long(patient.PatNum));//one that came with the completed procedure would count beside it
			AdjustmentT.MakeAdjustment(patient.PatNum,-310,caseYear.DateUsed,caseYear.DateUsed,procNum:trialContext.Keys["done"],provNum:patient.PriProv,adjType:adjType,clinicNum:Rows.CLINIC);
			trialContext.Keys["appointment"]=AppointmentT.CreateAppointment(patient.PatNum,caseYear.DateVisit.AddHours(16),Rows.GetOperatory().OperatoryNum,patient.PriProv,clinicNum:Rows.CLINIC).AptNum;
			Procedures.UpdateAptNums(new List<long> { trialContext.Keys["procedurelog"] },trialContext.Keys["appointment"],false);
			DataCore.NonQ("UPDATE procedurelog SET ProcDate="+POut.Date(caseYear.DateVisit)+" WHERE ProcNum="+POut.Long(trialContext.Keys["procedurelog"]));
			//What Edit Appointment adds with one click
			long feeSchedProv=Providers.GetProv(patient.PriProv).FeeSched;
			DataCore.NonQ("DELETE FROM fee WHERE FeeSched="+POut.Long(feeSchedProv)+" AND CodeNum="+POut.Long(ProcedureCodes.GetCodeNum(EXAM)));
			FeeT.CreateFee(feeSchedProv,ProcedureCodes.GetCodeNum(EXAM),60);
			trialContext.Keys["quick"]=Defs.Insert(new Def { Category=DefCat.ApptProcsQuickAdd,ItemOrder=-1,ItemName="Examination of the trial",ItemValue=EXAM });
			Defs.RefreshCache();
		}

		private static void SayWork(TrialContext trialContext) {
			foreach(DataRow row in DataCore.GetTable("SELECT ProcFee,ProcDate,DiscountPlanAmt FROM procedurelog WHERE PatNum="+POut.Long(trialContext.Keys["patient"])+" AND ProcStatus<>2 ORDER BY ProcFee DESC").Rows) {
				trialContext.Say("Work",PIn.Double(row["ProcFee"].ToString()).ToString("f2")+" on "+PIn.Date(row["ProcDate"].ToString()).ToShortDateString()+", discount "+PIn.Double(row["DiscountPlanAmt"].ToString()).ToString("f2"));
			}
		}
	}
}
