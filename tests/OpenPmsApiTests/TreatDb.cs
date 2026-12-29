// READS-TP (docs/port-notes/READS-TP.md, part 1): patients in a scratch database that have something in every part of the Treatment Plan module, and the same as the answer of a stand-in for getTreatPlanModule.
// The amounts of the answer are those the program works out from the database today, told in the words of the specification: what the module makes of them must be the same again. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.TreatPlansArea;
using Crud=OpenPmsDentalBusiness.Crud;
using Appointment=OpenPmsDentalBusiness.Appointment;
using Carrier=OpenPmsDentalBusiness.Carrier;
using Claim=OpenPmsDentalBusiness.Claim;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using DiscountPlan=OpenPmsDentalBusiness.DiscountPlan;
using DiscountPlanSub=OpenPmsDentalBusiness.DiscountPlanSub;
using Fee=OpenPmsDentalBusiness.Fee;
using Patient=OpenPmsDentalBusiness.Patient;
using Procedure=OpenPmsDentalBusiness.Procedure;
using TreatPlan=OpenPmsDentalBusiness.TreatPlan;

namespace OpenPmsApi.Tests {
	internal sealed class TreatDb {
		public const string FILLING="D2392";
		public const string CROWN="D2740";
		public const string CLEANING="D1110";
		public const string SEALANT="D1351";
		///<summary>Two coverages, two current plans, saved ones, preauthorizations.</summary>
		public Patient Tina=null!;
		///<summary>A discount plan.</summary>
		public Patient Dave=null!;
		///<summary>Neither coverage nor plans.</summary>
		public Patient Nora=null!;
		///<summary>Deleted since it was chosen.</summary>
		public Patient Gone=null!;
		public long TreatPlanNumActive;
		public long TreatPlanNumInactive;
		public long TreatPlanNumSigned;
		public long TreatPlanNumDeclined;
		public long ProcNumTyped;
		public long ProcNumScheduled;
		public long ClaimNumPreAuth;
		private long _provNum;
		private long _feeSchedNum;
		private readonly Dictionary<string,long> _dictCodeNums=new Dictionary<string,long>();
		private readonly List<long> _listPriorities=new List<long>();

		///<summary>In the database that is connected now, whose lists are in memory.</summary>
		public static TreatDb Fill() {
			TreatDb treatDb=new TreatDb();
			treatDb.FillAll();
			return treatDb;
		}

		private Patient Add(string fName,Action<Patient>? action=null) {
			Patient patient=new Patient { LName="Sampleton",FName=fName,PatStatus=PatientStatus.Patient,PriProv=_provNum,Birthdate=DateTime.Today.AddYears(-41),
				BillingType=Defs.GetDefsForCategory(DefCat.BillingTypes,true)[0].DefNum };
			action?.Invoke(patient);
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			patient.Guarantor=patient.PatNum;
			Crud.PatientCrud.Update(patient);
			return patient;
		}

		private void AddCode(string code,string descript,TreatmentArea treatmentArea,double fee,string substitutionCode="") {
			ProcedureCode procedureCode=new ProcedureCode { ProcCode=code,Descript=descript,AbbrDesc=descript.Split(' ')[0],TreatArea=treatmentArea,ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true)[0].DefNum,
				SubstitutionCode=substitutionCode };
			_dictCodeNums[code]=Crud.ProcedureCodeCrud.Insert(procedureCode);
			Crud.FeeCrud.Insert(new Fee { FeeSched=_feeSchedNum,CodeNum=_dictCodeNums[code],Amount=fee });
		}

		private long AddPlan(string carrierName,double max) {
			long carrierNum=Crud.CarrierCrud.Insert(new Carrier { CarrierName=carrierName,Phone="(555)555-0143" });
			InsPlan insPlan=new InsPlan { CarrierNum=carrierNum,GroupName="Example Group",GroupNum="G1",PlanType="" };
			insPlan.PlanNum=Crud.InsPlanCrud.Insert(insPlan);
			void AddBenefit(InsBenefitType insBenefitType,Action<Benefit> action) {
				Benefit benefit=new Benefit { PlanNum=insPlan.PlanNum,BenefitType=insBenefitType,Percent=-1,MonetaryAmt=-1,TimePeriod=BenefitTimePeriod.CalendarYear };
				action(benefit);
				Crud.BenefitCrud.Insert(benefit);
			}
			AddBenefit(InsBenefitType.Limitations,x => { x.MonetaryAmt=max;x.CoverageLevel=BenefitCoverageLevel.Individual; });
			AddBenefit(InsBenefitType.Limitations,x => { x.MonetaryAmt=max*3;x.CoverageLevel=BenefitCoverageLevel.Family; });
			AddBenefit(InsBenefitType.Deductible,x => { x.MonetaryAmt=50;x.CoverageLevel=BenefitCoverageLevel.Individual; });
			AddBenefit(InsBenefitType.Deductible,x => { x.MonetaryAmt=150;x.CoverageLevel=BenefitCoverageLevel.Family; });
			foreach((string code,int percent) in new[] { (FILLING,80),(CROWN,50),(CLEANING,100),(SEALANT,60) }) {
				AddBenefit(InsBenefitType.CoInsurance,x => { x.CodeNum=_dictCodeNums[code];x.Percent=percent; });
			}
			AddBenefit(InsBenefitType.Limitations,x => { x.CodeNum=_dictCodeNums[CLEANING];x.QuantityQualifier=BenefitQuantity.Years;x.Quantity=5;x.TimePeriod=BenefitTimePeriod.None; });
			AddBenefit(InsBenefitType.Limitations,x => { x.CodeNum=_dictCodeNums[SEALANT];x.QuantityQualifier=BenefitQuantity.Years;x.Quantity=5;x.TimePeriod=BenefitTimePeriod.None; });
			return insPlan.PlanNum;
		}

		private static InsSub AddCoverage(Patient patient,long planNum,int ordinal) {
			InsSub insSub=new InsSub { PlanNum=planNum,Subscriber=patient.PatNum,SubscriberID="SUB"+ordinal,DateEffective=new DateTime(DateTime.Today.Year-6,1,1) };
			insSub.InsSubNum=Crud.InsSubCrud.Insert(insSub);
			Crud.PatPlanCrud.Insert(new PatPlan { PatNum=patient.PatNum,Ordinal=(byte)ordinal,InsSubNum=insSub.InsSubNum,Relationship=Relat.Self });
			return insSub;
		}

		private long AddProc(Patient patient,string code,ProcStat procStat,double fee,Action<Procedure>? action=null) {
			Procedure procedure=new Procedure { PatNum=patient.PatNum,CodeNum=_dictCodeNums[code],ProcStatus=procStat,ProcDate=DateTime.Today,DateTP=new DateTime(2026,11,3),ProvNum=_provNum,ProcFee=fee,UnitQty=1,
				ToothNum="",ToothRange="",Surf="",MedicalCode="" };
			action?.Invoke(procedure);
			return Crud.ProcedureCrud.Insert(procedure);
		}

		private static void AddPaid(long patNum,long procNum,InsSub insSub,DateTime date,double amount) {
			Crud.ClaimProcCrud.Insert(new ClaimProc { PatNum=patNum,ProcNum=procNum,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,Status=ClaimProcStatus.Received,InsPayAmt=amount,ProcDate=date,DateCP=date,
				DedEst=-1,DedEstOverride=-1,InsEstTotalOverride=-1,PercentOverride=-1,Percentage=-1,CopayAmt=-1,CopayOverride=-1,AllowedOverride=-1,PaidOtherIns=-1,PaidOtherInsOverride=-1,WriteOffEst=-1,WriteOffEstOverride=-1 });
		}

		///<summary>Two coverages with limits by a number of services of every period, some used, some not; a family that has nearly met its deductible; amounts paid and expected.</summary>
		public Patient AddLena() {
			const string UNITS="D4341";
			const string HALF="D4342";
			AddCode(UNITS,"Scaling sample",TreatmentArea.Quad,150);
			AddCode(HALF,"Scaling part",TreatmentArea.Quad,80);
			foreach((string code,double units) in new[] { (UNITS,2d),(HALF,0.5d) }) {
				ProcedureCode procedureCode=Crud.ProcedureCodeCrud.SelectOne(_dictCodeNums[code]);
				procedureCode.CanadaTimeUnits=units;
				Crud.ProcedureCodeCrud.Update(procedureCode);
			}
			Patient lena=Add("Lena",x => { x.MiddleI="Q";x.Preferred="Leni"; });
			Patient lars=Add("Lars");
			lars.Guarantor=lena.PatNum;
			Crud.PatientCrud.Update(lars);
			long planNumPri=AddPlan("Example Life",max:800);
			long planNumSec=AddPlan("Unused Mutual",max:300);
			InsPlan insPlan=Crud.InsPlanCrud.SelectOne(planNumPri);
			insPlan.MonthRenew=(byte)DateTime.Today.AddMonths(-1).Month;
			Crud.InsPlanCrud.Update(insPlan);
			InsSub insSubPri=AddCoverage(lena,planNumPri,1);
			InsSub insSubSec=AddCoverage(lena,planNumSec,2);
			Crud.PatPlanCrud.Insert(new PatPlan { PatNum=lars.PatNum,Ordinal=1,InsSubNum=insSubPri.InsSubNum,Relationship=Relat.Child });
			PatPlan patPlanPri=PatPlans.Refresh(lena.PatNum).Single(x => x.InsSubNum==insSubPri.InsSubNum);
			void AddLimit(long planNum,long patPlanNum,string category,BenefitTimePeriod benefitTimePeriod,byte quantity,BenefitCoverageLevel benefitCoverageLevel=BenefitCoverageLevel.Individual) {
				Crud.BenefitCrud.Insert(new Benefit { PlanNum=planNum,PatPlanNum=patPlanNum,CovCatNum=CovCats.GetForDesc(category).CovCatNum,BenefitType=InsBenefitType.Limitations,Percent=-1,MonetaryAmt=-1,
					TimePeriod=benefitTimePeriod,QuantityQualifier=BenefitQuantity.NumberOfServices,Quantity=quantity,CoverageLevel=benefitCoverageLevel });
			}
			AddLimit(planNumPri,0,"Perio",BenefitTimePeriod.NumberInLast12Months,8);
			AddLimit(planNumPri,0,"Perio",BenefitTimePeriod.CalendarYear,6,BenefitCoverageLevel.Family);
			AddLimit(planNumPri,0,"Diagnostic",BenefitTimePeriod.CalendarYear,2);
			AddLimit(0,patPlanPri.PatPlanNum,"Perio",BenefitTimePeriod.ServiceYear,4);
			AddLimit(planNumSec,0,"Preventive",BenefitTimePeriod.CalendarYear,1);
			AddLimit(planNumSec,0,"Perio",BenefitTimePeriod.NumberInLast12Months,1);
			void AddDone(Patient patient,string code,DateTime date,InsSub insSub,double paid,double deductible) {
				long procNum=AddProc(patient,code,ProcStat.C,150,x => x.ProcDate=date);
				AddPaid(patient.PatNum,procNum,insSub,date,paid);
				ClaimProc claimProc=ClaimProcs.RefreshForProc(procNum).Single(x => x.InsSubNum==insSub.InsSubNum);
				claimProc.DedApplied=deductible;
				Crud.ClaimProcCrud.Update(claimProc);
			}
			AddDone(lena,UNITS,DateTime.Today,insSubPri,120.25,20);
			AddDone(lena,HALF,DateTime.Today,insSubPri,30,0);
			AddDone(lena,HALF,DateTime.Today.AddYears(-1).AddDays(1),insSubPri,30,0);
			AddDone(lena,UNITS,DateTime.Today,insSubSec,10,0);
			AddDone(lars,UNITS,DateTime.Today,insSubPri,100,110);//of the family's deductible of 150 there are 20 left, of Lena's own 50 there are 30
			Cache.Refresh(InvalidType.ProcCodes,InvalidType.Carriers);
			return lena;
		}

		private void FillAll() {
			Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,true);
			Prefs.UpdateBoolNoCache(PrefName.InsChecksFrequency,true);
			Prefs.UpdateBoolNoCache(PrefName.TreatPlanSortByTooth,false);
			_feeSchedNum=Crud.FeeSchedCrud.Insert(new FeeSched { Description="Example fees",FeeSchedType=FeeScheduleType.Normal });
			_provNum=Crud.ProviderCrud.Insert(new Provider { Abbr="DocS",LName="Sample",FName="Dana",FeeSched=_feeSchedNum });
			foreach(string priority in new[] { "First","Later" }) {
				_listPriorities.Add(Crud.DefCrud.Insert(new Def { Category=DefCat.TxPriorities,ItemName=priority,ItemValue="",ItemColor=System.Drawing.Color.FromArgb(120,30,_listPriorities.Count*90),ItemOrder=50+_listPriorities.Count }));
			}
			long defNumPrognosis=Crud.DefCrud.Insert(new Def { Category=DefCat.Prognosis,ItemName="Fair prognosis",ItemValue="" });
			long defNumDx=Crud.DefCrud.Insert(new Def { Category=DefCat.Diagnosis,ItemName="Sample caries",ItemValue="SC" });
			long defNumDiscount=Crud.DefCrud.Insert(new Def { Category=DefCat.AdjTypes,ItemName="Plan discount",ItemValue="dp" });
			AddCode(FILLING,"Filling two surfaces",TreatmentArea.Surf,210,substitutionCode:"D2150");
			_dictCodeNums["D2150"]=Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode="D2150",Descript="Amalgam two surfaces",AbbrDesc="Am2",TreatArea=TreatmentArea.Surf,ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true)[0].DefNum });
			AddCode(CROWN,"Crown sample",TreatmentArea.Tooth,1100);
			AddCode(CLEANING,"Cleaning sample",TreatmentArea.Mouth,95);
			AddCode(SEALANT,"Sealant sample",TreatmentArea.Tooth,60);
			Cache.Refresh(InvalidType.AllLocal);
			//Every column but those that belong to a kind of plan is told by the fields; a practice shows some more than the default
			List<DisplayField> listDisplayFields=DisplayFields.GetDefaultList(DisplayFieldCategory.TreatmentPlanModule);
			foreach(DisplayField displayField in DisplayFields.GetAllAvailableList(DisplayFieldCategory.TreatmentPlanModule).Where(x => x.InternalName!="" && !listDisplayFields.Exists(y => y.InternalName==x.InternalName)).ToList()) {
				displayField.ColumnWidth=Math.Max(50,displayField.ColumnWidth);
				listDisplayFields.Add(displayField);
			}
			for(int i=0;i<listDisplayFields.Count;i++) {
				listDisplayFields[i].ItemOrder=i;
				Crud.DisplayFieldCrud.Insert(listDisplayFields[i]);
			}
			Tina=Add("Tina");
			Dave=Add("Dave");
			Nora=Add("Nora");
			Gone=Add("Gale",x => x.PatStatus=PatientStatus.Deleted);
			InsSub insSubPri=AddCoverage(Tina,AddPlan("Fictional Dental",max:1500),1);
			InsSub insSubSec=AddCoverage(Tina,AddPlan("Sample Mutual",max:1000),2);
			FillTina(insSubPri,insSubSec,defNumPrognosis,defNumDx);
			FillDave(defNumDiscount);
			PatientNotes.Refresh(Tina.PatNum,Tina.PatNum);
			Cache.Refresh(InvalidType.AllLocal);
			//The first readings make the plans and store the estimates; then somebody types one over the limit.
			foreach(Patient patient in new[] { Tina,Dave,Nora }) {
				Load(patient.PatNum,DateTime.Today);
			}
			TypeEstimate(ProcNumTyped,insSubPri.PlanNum,40);
			TypeEstimate(ProcNumTyped,insSubSec.PlanNum,20);
			Load(Tina.PatNum,DateTime.Today);
			FillPlansOfTina(insSubPri);
		}

		private static void TypeEstimate(long procNum,long planNum,double amount) {
			ClaimProc claimProc=ClaimProcs.RefreshForProc(procNum).Single(x => x.PlanNum==planNum);
			ClaimProc claimProcOld=claimProc.Copy();
			claimProc.InsEstTotalOverride=amount;
			ClaimProcs.Update(claimProc,claimProcOld);
		}

		private void FillTina(InsSub insSubPri,InsSub insSubSec,long defNumPrognosis,long defNumDx) {
			//Done before: it uses some of the maximum, and the limits
			long procNumDone=AddProc(Tina,CLEANING,ProcStat.C,95,x => x.ProcDate=DateTime.Today.AddYears(-1));
			AddPaid(Tina.PatNum,procNumDone,insSubPri,DateTime.Today.AddYears(-1),95);
			AddPaid(Tina.PatNum,procNumDone,insSubSec,DateTime.Today.AddYears(-1),0);
			long procNumSealant=AddProc(Tina,SEALANT,ProcStat.C,60,x => { x.ProcDate=DateTime.Today.AddYears(-1);x.ToothNum="3"; });
			AddPaid(Tina.PatNum,procNumSealant,insSubPri,DateTime.Today.AddYears(-1),36);
			AddPaid(Tina.PatNum,procNumSealant,insSubSec,DateTime.Today.AddYears(-1),10);
			AddPaid(Tina.PatNum,0,insSubPri,DateTime.Today,312.5);
			AddProc(Tina,FILLING,ProcStat.TP,210,x => { x.ToothNum="19";x.Surf="MO";x.Priority=_listPriorities[0];x.Prognosis=defNumPrognosis;x.Dx=defNumDx; });
			AddProc(Tina,CROWN,ProcStat.TP,1100.55,x => { x.ToothNum="30";x.Priority=_listPriorities[1];x.TaxAmt=12.35;x.Discount=25.1; });
			ProcNumTyped=AddProc(Tina,CLEANING,ProcStat.TP,95,x => x.Priority=_listPriorities[0]);
			AddProc(Tina,SEALANT,ProcStat.TP,60,x => x.ToothNum="3");
			AddProc(Tina,FILLING,ProcStat.TP,210,x => { x.ToothNum="4";x.Surf="V5";x.NoBillIns=true; });
			long aptNum=Crud.AppointmentCrud.Insert(new Appointment { PatNum=Tina.PatNum,AptStatus=ApptStatus.Scheduled,AptDateTime=DateTime.Today.AddDays(40).AddHours(9),ProvNum=_provNum,Pattern="XXXX",Op=1 });
			ProcNumScheduled=AddProc(Tina,CROWN,ProcStat.TP,1080,x => { x.ToothNum="8";x.AptNum=aptNum; });
		}

		private void FillDave(long defNumDiscount) {
			long feeSchedNum=Crud.FeeSchedCrud.Insert(new FeeSched { Description="Member fees",FeeSchedType=FeeScheduleType.Normal });
			foreach((string code,double fee) in new[] { (FILLING,160d),(CROWN,900d),(CLEANING,70d) }) {
				Crud.FeeCrud.Insert(new Fee { FeeSched=feeSchedNum,CodeNum=_dictCodeNums[code],Amount=fee });
			}
			DiscountPlan discountPlan=new DiscountPlan { Description="Example members",FeeSchedNum=feeSchedNum,DefNum=defNumDiscount,PlanNote="",AnnualMax=180 };
			discountPlan.DiscountPlanNum=Crud.DiscountPlanCrud.Insert(discountPlan);
			Crud.DiscountPlanSubCrud.Insert(new DiscountPlanSub { DiscountPlanNum=discountPlan.DiscountPlanNum,PatNum=Dave.PatNum,DateEffective=new DateTime(DateTime.Today.Year-1,1,1),SubNote="" });
			AddProc(Dave,FILLING,ProcStat.TP,210,x => { x.ToothNum="19";x.Surf="MO";x.Priority=_listPriorities[0]; });
			AddProc(Dave,CROWN,ProcStat.TP,1100,x => { x.ToothNum="30";x.Priority=_listPriorities[1]; });
			AddProc(Dave,CLEANING,ProcStat.TP,95);
			Crud.AdjustmentCrud.Insert(new OpenPmsDentalBusiness.Adjustment { PatNum=Dave.PatNum,AdjType=defNumDiscount,AdjAmt=-20,AdjDate=DateTime.Today,ProcDate=DateTime.Today });
		}

		private void FillPlansOfTina(InsSub insSubPri) {
			TreatPlan treatPlanActive=TreatPlans.GetActiveForPat(Tina.PatNum);
			TreatPlanNumActive=treatPlanActive.TreatPlanNum;
			List<TreatPlanAttach> listTreatPlanAttaches=TreatPlanAttaches.GetAllForTreatPlan(TreatPlanNumActive);
			TreatPlanNumInactive=Crud.TreatPlanCrud.Insert(new TreatPlan { PatNum=Tina.PatNum,TPStatus=TreatPlanStatus.Inactive,Heading="Option B",Note="Only the first two",Signature="",SignaturePractice="",
				SignatureText="",SignaturePracticeText="",TPType=TreatPlanType.Insurance });
			foreach(TreatPlanAttach treatPlanAttach in listTreatPlanAttaches.Take(2)) {//with other priorities than on the active one
				Crud.TreatPlanAttachCrud.Insert(new TreatPlanAttach { TreatPlanNum=TreatPlanNumInactive,ProcNum=treatPlanAttach.ProcNum,Priority=_listPriorities[1] });
			}
			TreatPlanNumSigned=AddSaved("Signed plan",new DateTime(2026,11,20),x => { x.Signature="c2FtcGxl";x.SignatureText="Tina Sampleton";x.DateTSigned=new DateTime(2026,11,20,10,0,0);x.ResponsParty=Dave.PatNum; });
			Crud.PopupCrud.Insert(new Popup { PatNum=Dave.PatNum,Description="Sample pop-up",PopupLevel=EnumPopupLevel.Patient,DateTimeEntry=new DateTime(2026,1,2) });
			TreatPlanNumDeclined=AddSaved("Declined plan",new DateTime(2026,11,20),_ => { });
			OpenPmsDentalBusiness.DataCore.NonQ("INSERT INTO treatplandecline (TreatPlanNum,TreatPlanNumChosen,DateTDeclined) VALUES("+TreatPlanNumDeclined+","+TreatPlanNumSigned+",'2026-11-20 10:00:00')");
			Claim claim=new Claim { PatNum=Tina.PatNum,ClaimType="PreAuth",ClaimStatus="S",DateSent=new DateTime(2026,11,21),PlanNum=insSubPri.PlanNum,InsSubNum=insSubPri.InsSubNum,ProvTreat=_provNum,ProvBill=_provNum };
			ClaimNumPreAuth=Crud.ClaimCrud.Insert(claim);
			Crud.ClaimProcCrud.Insert(new ClaimProc { PatNum=Tina.PatNum,ProcNum=ProcNumTyped,ClaimNum=ClaimNumPreAuth,PlanNum=insSubPri.PlanNum,InsSubNum=insSubPri.InsSubNum,Status=ClaimProcStatus.Preauth,
				ProcDate=DateTime.Today,DateCP=DateTime.Today });
			Crud.ClaimCrud.Insert(new Claim { PatNum=Tina.PatNum,ClaimType="PreAuth",ClaimStatus="W",PlanNum=insSubPri.PlanNum,InsSubNum=insSubPri.InsSubNum });
		}

		private long AddSaved(string heading,DateTime date,Action<TreatPlan> action) {
			TreatPlan treatPlan=new TreatPlan { PatNum=Tina.PatNum,TPStatus=TreatPlanStatus.Saved,Heading=heading,Note="Sample note",DateTP=date,Signature="",SignaturePractice="",SignatureText="",SignaturePracticeText="",
				TPType=TreatPlanType.Insurance };
			action(treatPlan);
			long treatPlanNum=Crud.TreatPlanCrud.Insert(treatPlan);
			int itemOrder=0;
			foreach(Procedure procedure in Procedures.Refresh(Tina.PatNum).FindAll(x => x.ProcStatus==ProcStat.TP).Take(3)) {
				ProcedureCode procedureCode=ProcedureCodes.GetProcCode(procedure.CodeNum);
				Crud.ProcTPCrud.Insert(new ProcTP { TreatPlanNum=treatPlanNum,PatNum=Tina.PatNum,ProcNumOrig=procedure.ProcNum,ItemOrder=itemOrder++,Priority=procedure.Priority,ToothNumTP=procedure.ToothNum,Surf=procedure.Surf,
					ProcCode=procedureCode.ProcCode,Descript=procedureCode.Descript+(heading=="Signed plan" ? "" : " again"),FeeAmt=procedure.ProcFee,PriInsAmt=80.25,SecInsAmt=11,PatAmt=procedure.ProcFee-91.25,Discount=0,
					Prognosis="Fair prognosis",Dx="SC",ProcAbbr=procedureCode.AbbrDesc,FeeAllowed=itemOrder==2 ? -1 : 90,TaxAmt=1.5,ProvNum=_provNum,DateTP=date,CatPercUCR=100 });
			}
			return treatPlanNum;
		}

		#region The answer
		///<summary>What the module read of the patient, as GetModuleData gives it.</summary>
		private static TPModuleData Load(long patNum,DateTime dateAsOf) {
			TPModuleData tpModuleData=TreatmentPlanModules.GetModuleData(patNum,doMakeSecLog:false);
			foreach(TreatPlan treatPlan in tpModuleData.ListTreatPlans.FindAll(x => x.TPStatus==TreatPlanStatus.Active)) {
				GetRows(tpModuleData,treatPlan,dateAsOf);//stores the estimates
			}
			return tpModuleData;
		}

		private static (List<TpRowFacts> listFacts,List<TpRow> listRowsMax,List<TpRow> listRows,List<ClaimProc> listClaimProcs) GetRows(TPModuleData tpModuleData,TreatPlan treatPlan,DateTime dateAsOf) {
			LoadActiveTPData loadActiveTPData=TreatmentPlanModules.GetLoadActiveTpData(tpModuleData.Pat,treatPlan.TreatPlanNum,tpModuleData.BenefitList,tpModuleData.PatPlanList,tpModuleData.InsPlanList,dateAsOf,
				tpModuleData.SubList,true,PrefC.IsTreatPlanSortByTooth,tpModuleData.ListSubstLinks);
			List<ClaimProc> listClaimProcs=loadActiveTPData.ClaimProcList;
			List<TpRowFacts> listFacts=TreatmentPlanModules.GetCurrentRowFacts(treatPlan,tpModuleData.Pat,dateAsOf,loadActiveTPData,tpModuleData.InsPlanList,tpModuleData.BenefitList,tpModuleData.PatPlanList,
				tpModuleData.ListSubstLinks,tpModuleData.SubList,tpModuleData.DiscountPlanSub,tpModuleData.DiscountPlan,tpModuleData.ListProcedures,ref listClaimProcs,loadActiveTPData.HistList);
			bool isCategoryPercentage=tpModuleData.PatPlanList.Count>0;
			return (listFacts,TreatmentPlanModules.MakeCurrentRows(listFacts,true,false,false,isCategoryPercentage),TreatmentPlanModules.MakeCurrentRows(listFacts,false,false,false,isCategoryPercentage),listClaimProcs);
		}

		private static JsonNode? ToDate(DateTime date) {
			return date.Year<1880 ? null : JsonValue.Create(date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
		}

		private static JsonNode? ToKey(long key) {
			return key==0 ? null : JsonValue.Create(key);
		}

		private static JsonObject ToJson<T>(T row) where T:TableBase {
			return ApiRowValues.ToJson(ApiRowTables.Get<T>(),row);
		}

		///<summary>getTreatPlanModule with every part, as the database has it now; null for a patient that does not exist. While the program still reads the database.</summary>
		public static JsonObject? GetAnswer(long patNum,DateTime dateAsOf) {
			if(Patients.GetPat(patNum)==null) {
				return null;
			}
			TPModuleData tpModuleData=TreatmentPlanModules.GetModuleData(patNum,doMakeSecLog:false);
			List<InsPlan> listInsPlans=tpModuleData.PatPlanList.Select(x => InsPlans.GetPlan(InsSubs.GetSub(x.InsSubNum,tpModuleData.SubList).PlanNum,tpModuleData.InsPlanList)).ToList();
			Dictionary<long,TreatPlanDecline> dictDeclines=TreatPlanDeclines.GetForPat(patNum);
			List<Appointment> listAppointments=Appointments.GetAppointmentsForProcs(tpModuleData.ListProcedures);
			List<ClaimProc> listClaimProcsPreAuth=Crud.ClaimProcCrud.SelectMany("SELECT * FROM claimproc WHERE PatNum="+patNum+" AND Status="+(int)ClaimProcStatus.Preauth);
			bool HasSubst(ProcedureCode procedureCode,string tooth) => SubstitutionLinks.HasSubstCodeForProcCode(procedureCode,tooth,tpModuleData.ListSubstLinks,listInsPlans);
			JsonArray arrayPlans=new JsonArray();
			foreach(TreatPlan treatPlan in tpModuleData.ListTreatPlans) {
				Patient? patientRespons=treatPlan.ResponsParty==0 ? null : Patients.GetLim(treatPlan.ResponsParty);
				TreatPlanDecline? treatPlanDecline=dictDeclines.GetValueOrDefault(treatPlan.TreatPlanNum);
				JsonObject jsonObjectPlan=new JsonObject {
					["TreatPlanNum"]=treatPlan.TreatPlanNum,["TPStatus"]=treatPlan.TPStatus.ToString(),["TPType"]=treatPlan.TPType.ToString(),["Heading"]=treatPlan.Heading,["Note"]=treatPlan.Note,["DateTP"]=ToDate(treatPlan.DateTP),
					["ResponsParty"]=ToKey(treatPlan.ResponsParty),["DocNum"]=ToKey(treatPlan.DocNum),["UserNumPresenter"]=ToKey(treatPlan.UserNumPresenter),["IsUnassigned"]=false,["IsFileThere"]=null,
					["IsSignedByPatient"]=treatPlan.Signature!="",["IsSignedByPractice"]=treatPlan.SignaturePractice!="",["IsRowsLeftOut"]=false,
					["ResponsPartyName"]=patientRespons==null ? null : ScreenPractice.ToNode(new PatientNames { PatNum=patientRespons.PatNum,LName=patientRespons.LName,FName=patientRespons.FName,MiddleI=patientRespons.MiddleI,
						Preferred=patientRespons.Preferred }),
					["DateTDeclined"]=treatPlanDecline==null ? null : JsonValue.Create(PracticeClock.ToApi(treatPlanDecline.DateTDeclined)),["TreatPlanNumChosen"]=ToKey(treatPlanDecline?.TreatPlanNumChosen??0),
				};
				jsonObjectPlan["Signatures"]=ScreenPractice.ToNode(new TreatPlanModulePlanSignatures { Signature=treatPlan.Signature,SigIsTopaz=treatPlan.SigIsTopaz,SignatureText=treatPlan.SignatureText,
					DateTSigned=PracticeClock.ToApi(treatPlan.DateTSigned),SignaturePractice=treatPlan.SignaturePractice,SignaturePracticeText=treatPlan.SignaturePracticeText,DateTPracticeSigned=PracticeClock.ToApi(treatPlan.DateTPracticeSigned) });
				arrayPlans.Add(jsonObjectPlan);
				if(treatPlan.TPStatus==TreatPlanStatus.Saved) {
					JsonObject ToSavedRow(ProcTP x) {
						JsonObject jsonObject=ToJson(x);
						Procedure? procedure=tpModuleData.ListProcedures.Find(y => y.ProcNum==x.ProcNumOrig);
						jsonObject["AptNum"]=ToKey(procedure?.AptNum??0);
						jsonObject["PlannedAptNum"]=ToKey(procedure?.PlannedAptNum??0);
						jsonObject["ProcNumLab"]=ToKey(procedure?.ProcNumLab??0);
						jsonObject["AptStatus"]=listAppointments.Find(y => y.AptNum==(procedure?.AptNum??0))?.AptStatus.ToString();
						jsonObject["IsDone"]=procedure?.ProcStatus==ProcStat.C;
						jsonObject["IsLingualClassV"]=false;
						jsonObject["HasSubstCode"]=HasSubst(ProcedureCodes.GetProcCode(x.ProcCode),x.ToothNumTP);
						return jsonObject;
					}
					jsonObjectPlan["SavedRows"]=ScreenPractice.ToArray(tpModuleData.ListProcTPs.FindAll(x => x.TreatPlanNum==treatPlan.TreatPlanNum).Select(ToSavedRow));
					jsonObjectPlan[TreatPractice.ALL_ROWS]=ScreenPractice.ToArray(ProcTPs.RefreshForTP(treatPlan.TreatPlanNum).Select(ToSavedRow));
					continue;
				}
				jsonObjectPlan["Rows"]=GetRowsAnswer(tpModuleData,treatPlan,dateAsOf,HasSubst);
			}
			List<CoverageLeft> listCoverages=BenefitsLeft.GetCoverages(tpModuleData.Pat,tpModuleData.PatPlanList,tpModuleData.SubList,tpModuleData.InsPlanList,tpModuleData.BenefitList,tpModuleData.HistList,dateAsOf);
			return new JsonObject {
				["PatNum"]=patNum,["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(JsonValue.Create(patNum)) },["ETags"]=new JsonArray(),["AsOf"]=ToDate(dateAsOf),["IsInStep"]=true,["IsSortedByTooth"]=PrefC.GetBool(PrefName.TreatPlanSortByTooth),
				["Patient"]=ToJson(tpModuleData.Pat),["HasInvalidPatPlans"]=false,["InvalidPatPlans"]=new JsonArray(),
				["PatPlans"]=ScreenPractice.ToArray(tpModuleData.PatPlanList.Select((x,i) => new JsonObject { ["PatPlanNum"]=x.PatPlanNum,["Ordinal"]=x.Ordinal,["InsSubNum"]=x.InsSubNum,["PlanNum"]=listInsPlans[i].PlanNum,
					["CarrierNum"]=listInsPlans[i].CarrierNum,["PlanType"]=listInsPlans[i].PlanType })),
				["DiscountPlanSub"]=tpModuleData.DiscountPlanSub==null ? null : ToJson(tpModuleData.DiscountPlanSub),["DiscountPlan"]=tpModuleData.DiscountPlan==null ? null : ToJson(tpModuleData.DiscountPlan),
				["TreatPlans"]=arrayPlans,["ToothChart"]=GetToothChartAnswer(patNum),["PopUps"]=ScreenPractice.ToArray(Popups.GetForPatient(tpModuleData.Pat).Select(x => ToJson(x))),
				["Summary"]=ScreenPractice.ToNode(new TreatPlanModuleSummary { DiscountPlanUsed=(decimal?)BenefitsLeft.GetDiscountPlanUsed(tpModuleData.DiscountPlanSub,tpModuleData.DiscountPlan,dateAsOf),
					Coverages=listCoverages.Select(x => new PatPlanBenefitsLeft { PatPlanNum=x.PatPlanNum,FamilyAnnualMax=(decimal?)x.FamilyAnnualMax,FamilyDeductible=(decimal?)x.FamilyDeductible,AnnualMax=(decimal?)x.AnnualMax,
						Deductible=(decimal?)x.Deductible,DeductibleRemaining=(decimal?)x.DeductibleRemaining,Remaining=(decimal?)x.Remaining,PendingInsEst=(decimal)x.Pending,InsUsed=(decimal)x.Used }).ToList() }),
				["PreAuths"]=ScreenPractice.ToArray(tpModuleData.ClaimList.FindAll(x => x.ClaimType=="PreAuth").Select(x => new JsonObject { ["ClaimNum"]=x.ClaimNum,["ClaimStatus"]=x.ClaimStatus,["DateSent"]=ToDate(x.DateSent),["ClinicNum"]=ToKey(x.ClinicNum),["MedType"]=x.MedType.ToString(),
					["PlanNum"]=ToKey(x.PlanNum),["CarrierNum"]=ToKey(InsPlans.GetPlan(x.PlanNum,tpModuleData.InsPlanList)?.CarrierNum??0),
					["ProcNums"]=new JsonArray(listClaimProcsPreAuth.FindAll(y => y.ClaimNum==x.ClaimNum).Select(y => (JsonNode)JsonValue.Create(y.ProcNum)).ToArray()) })),
			};
		}

		private static JsonObject GetToothChartAnswer(long patNum) {
			HashSet<long> hashSetLingualClassV=ProcLingualClassVs.GetForPat(patNum);
			return new JsonObject {
				["Procedures"]=ScreenPractice.ToArray(Procedures.Refresh(patNum).Select(x => ScreenPractice.ToNode(new ToothChartDrawnProceduresItem { ProcNum=x.ProcNum,ProcDate=DateOnly.FromDateTime(x.ProcDate),
					CodeNum=x.CodeNum,ProcStatus=x.ProcStatus.ToString(),ToothNum=x.ToothNum,ToothRange=x.ToothRange,Surf=x.Surf,IsLingualClassV=hashSetLingualClassV.Contains(x.ProcNum),ProvNum=x.ProvNum,HideGraphics=x.HideGraphics }))),
				["ToothInitials"]=ScreenPractice.ToArray(ToothInitials.GetPatientData(patNum).Select(x => ToJson(x))),["OrthoHardwares"]=ScreenPractice.ToArray(OrthoHardwares.GetPatientData(patNum).Select(x => ToJson(x))),
			};
		}

		private static JsonArray GetRowsAnswer(TPModuleData tpModuleData,TreatPlan treatPlan,DateTime dateAsOf,Func<ProcedureCode,string,bool> funcHasSubst) {
			(List<TpRowFacts> listFacts,List<TpRow> listRowsMax,List<TpRow> listRows,List<ClaimProc> listClaimProcs)=GetRows(tpModuleData,treatPlan,dateAsOf);
			List<Appointment> listAppointments=Appointments.GetAppointmentsForProcs(tpModuleData.ListProcedures);
			return ScreenPractice.ToArray(listFacts.Select((facts,i) => {
				Procedure procedure=facts.Proc;
				ProcedureCode procedureCode=ProcedureCodes.GetProcCode(procedure.CodeNum);
				Appointment? appointment=listAppointments.Find(x => x.AptNum==procedure.AptNum && procedure.AptNum!=0);
				bool isByAppointment=appointment?.AptStatus==ApptStatus.Scheduled;
				return ScreenPractice.ToNode(new TreatPlanModuleRow {
					ProcNum=procedure.ProcNum,ProcStatus=procedure.ProcStatus.ToString(),Priority=facts.Priority==0 ? (long?)null : facts.Priority,CodeNum=procedure.CodeNum,MedicalCode=procedure.MedicalCode,
					ToothNum=procedure.ToothNum,ToothRange=procedure.ToothRange,Surf=procedure.Surf,Dx=procedure.Dx==0 ? (long?)null : procedure.Dx,Prognosis=procedure.Prognosis==0 ? (long?)null : procedure.Prognosis,
					ProvNum=procedure.ProvNum,ClinicNum=null,DateTP=DateOnly.FromDateTime(procedure.DateTP),ProcDate=DateOnly.FromDateTime(procedure.ProcDate),NoBillIns=procedure.NoBillIns,AptNum=appointment?.AptNum,AptStatus=appointment?.AptStatus.ToString(),
					FeeAmt=facts.Fee,CatPercUCR=facts.CatPercUCR,TaxAmt=facts.Tax,ProcDiscount=facts.ProcDiscount,WriteOff=facts.WriteOff,FeeAllowed=facts.Allowed==-1 ? (decimal?)null : facts.Allowed,
					DiscountPlanAmt=facts.DiscountPlanAmt,IsOverFrequency=facts.IsOverFrequency,IsOverAnnualMax=facts.IsOverAnnualMax,EstimateNotes=facts.EstimateNotes,
					EstimateDate=DateOnly.FromDateTime(isByAppointment ? appointment!.AptDateTime : dateAsOf),IsByAppointment=isByAppointment,
					PatAmt=listRowsMax[i].Pat,PatAmtWithoutMax=listRows[i].Pat,HasSubstCode=funcHasSubst(procedureCode,Tooth.Display(procedure.ToothNum)),
					Coverages=tpModuleData.PatPlanList.Take(2).Select((x,j) => MakeCoverage(listClaimProcs.Find(y => y.ProcNum==procedure.ProcNum && y.InsSubNum==x.InsSubNum && y.Status==ClaimProcStatus.Estimate),x,
						InsSubs.GetSub(x.InsSubNum,tpModuleData.SubList).PlanNum)).ToList(),
				});
			}));
		}

		///<summary>By the words of the specification, not by the program: BaseEst has what was typed over a limit; a limit that nobody typed over makes everything 0.</summary>
		private static TreatPlanModuleCoverage MakeCoverage(ClaimProc? claimProc,PatPlan patPlan,long planNum) {
			TreatPlanModuleCoverage coverage=new TreatPlanModuleCoverage { InsSubNum=patPlan.InsSubNum,PlanNum=planNum,HasEstimate=claimProc!=null };
			if(claimProc==null) {
				return coverage;
			}
			bool isOverLimit=claimProc.EstimateNote.Contains("Frequency Limitation",StringComparison.Ordinal);
			bool isTyped=claimProc.InsEstTotalOverride!=-1;
			coverage.NoBillIns=claimProc.NoBillIns;
			coverage.IsZeroForFrequency=isOverLimit && (!isTyped || claimProc.InsEstTotalOverride==0);
			coverage.FrequencyNote=isOverLimit ? claimProc.EstimateNote : "";
			coverage.InsEst=coverage.IsZeroForFrequency ? 0 : (decimal)(isTyped ? claimProc.InsEstTotalOverride : claimProc.InsEstTotal);
			coverage.BaseEst=isOverLimit ? coverage.InsEst : (decimal)claimProc.BaseEst;
			double deductible=claimProc.DedEstOverride!=-1 ? claimProc.DedEstOverride : claimProc.DedEst;
			coverage.DeductibleApplied=isOverLimit ? 0 : (decimal)Math.Max(0,deductible);
			return coverage;
		}

		///<summary>What the module asks the database for one patient; the drawing itself is the same both ways.</summary>
		public static void ReadDirect(long patNum) {
			Load(patNum,DateTime.Today);
			TreatPlanDeclines.GetForPat(patNum);
			Popups.GetForPatient(Patients.GetPat(patNum));
		}
		#endregion The answer
	}

	///<summary>getTreatPlanModule from FuncGetAnswer (the patient, as of a day): null for a patient that does not exist. Leaves out what was not asked for.</summary>
	internal sealed class TreatPractice:ScreenPractice {
		public const string PATH="/api/v1/treatplanmodules/";
		public const string PATH_EDIT="/TreatPlanEdit";
		///<summary>No member of the answer: every row of a saved plan, also those of another patient. They come as its SavedRows when it is asked for by itself with Signatures or ToothChart.</summary>
		public const string ALL_ROWS="AllRows";
		public Func<long,DateTime,JsonObject?> FuncGetAnswer;
		///<summary>getTreatPlanEdit: the patient, and the plan or 0. Null: the plan does not exist.</summary>
		public Func<long,long,JsonObject?>? FuncGetEdit;
		///<summary>Whose rows come only when they are asked for by themselves.</summary>
		public readonly HashSet<long> HashSetLeftOut=new HashSet<long>();
		///<summary>Left out of the answer though it was asked for.</summary>
		public string PartMissing="";

		public TreatPractice(FakeApiServer fakeApiServer,Func<long,DateTime,JsonObject?> funcGetAnswer):base(fakeApiServer) {
			FuncGetAnswer=funcGetAnswer;
		}

		protected override bool IsOfScreen(string path) {
			return path.StartsWith(PATH,StringComparison.Ordinal) || path.EndsWith(PATH_EDIT,StringComparison.Ordinal);
		}

		protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
			if(path.EndsWith(PATH_EDIT,StringComparison.Ordinal)) {
				return FuncGetEdit?.Invoke(long.Parse(path.Split('/')[^2],CultureInfo.InvariantCulture),dictQuery.TryGetValue("TreatPlanNum",out string? treatPlanNumEdit) ? long.Parse(treatPlanNumEdit,CultureInfo.InvariantCulture) : 0);
			}
			DateTime dateAsOf=dictQuery.TryGetValue("AsOf",out string? asOf) ? DateTime.ParseExact(asOf,"yyyy-MM-dd",CultureInfo.InvariantCulture) : DateTime.Today;
			JsonObject? jsonObject=FuncGetAnswer(long.Parse(path=="" ? dictQuery["PatNum"] : path.Substring(PATH.Length),CultureInfo.InvariantCulture),dateAsOf)?.DeepClone().AsObject();
			if(jsonObject==null) {
				return null;
			}
			long treatPlanNumAsked=dictQuery.TryGetValue("TreatPlanNum",out string? text) ? long.Parse(text,CultureInfo.InvariantCulture) : 0;
			JsonArray arrayPlans=jsonObject["TreatPlans"]!.AsArray();
			if(treatPlanNumAsked!=0 && !arrayPlans.Any(x => (long)x!["TreatPlanNum"]! ==treatPlanNumAsked)) {
				return null;
			}
			string[] arrayParts=dictQuery["Parts"].Split(',');
			foreach(JsonNode? jsonNodePlan in arrayPlans) {
				long treatPlanNum=(long)jsonNodePlan!["TreatPlanNum"]!;
				if(treatPlanNumAsked==0 ? HashSetLeftOut.Contains(treatPlanNum) : treatPlanNum!=treatPlanNumAsked) {
					jsonNodePlan["IsRowsLeftOut"]=true;
					jsonNodePlan.AsObject().Remove("Rows");
					jsonNodePlan.AsObject().Remove("SavedRows");
				}
				if(!arrayParts.Contains("Signatures") || treatPlanNum!=treatPlanNumAsked) {
					jsonNodePlan.AsObject().Remove("Signatures");
				}
				if(jsonNodePlan.AsObject().Remove(ALL_ROWS,out JsonNode? jsonNodeAllRows) && treatPlanNum==treatPlanNumAsked && (arrayParts.Contains("Signatures") || arrayParts.Contains("ToothChart"))) {
					jsonNodePlan["SavedRows"]=jsonNodeAllRows;
				}
				if(!arrayParts.Contains("SavedRows")) {
					jsonNodePlan.AsObject().Remove("SavedRows");
				}
			}
			foreach(string part in new[] { "Summary","PreAuths","PopUps","ToothChart" }) {
				if(!arrayParts.Contains(part) || PartMissing==part) {
					jsonObject.Remove(part);
				}
			}
			return jsonObject;
		}
	}
}
