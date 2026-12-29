using CodeBase;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Serialization;

namespace OpenPmsDentalBusiness {
	///<summary>Helper class for keeping track of information on payment plans, linked production </summary>
	public class PayPlanProductionEntry {
		public PayPlanLink LinkedCredit;
		public decimal AmountOriginal;
		public decimal AmountOverride;
		///<summary>Amount that still needs to be made into payplan charges (debited). If overrides are used, this will remain at the override value.</summary>
		public decimal AmountRemaining;
		[XmlIgnore]
		public object ProductionTag;
		//The following fields are accessors to fields within the ProductionTag object.
		public DateTime ProductionDate;
		///<summary>credit.SecDateTEntry.  Will be MinValue if this credit is new (not inserted into the db yet).</summary>
		public DateTime CreditDate;
		///<summary>Contains the primary key for the production entry (ProcNum,AdjNum...etc)</summary>
		public long PriKey;
		public long ProvNum;
		public long ClinicNum;
		public long PatNum;
		///<summary>A short description of the production entry.  Currently supports procedures and adjustments.
		///Procedures description will be the proc code followed by the layman term or full description.
		///Adjustments description will be 'Adjustment' followed by the textual representation of the adjustment type.</summary>
		public string Description;
		public PayPlanLinkType LinkType;
		public bool IsProcedureCompleted;

		[XmlIgnore]
		public long PayPlanNum {
			get {
				return LinkedCredit.PayPlanNum;
			}
		}

		[XmlElement(nameof(ProductionTag))]
		public DtoObject ProductionTagXml {
			get {
				if(ProductionTag==null) {
					return null;
				}
				return new DtoObject(ProductionTag,ProductionTag.GetType());
			}
			set {
				if(value==null) {
					ProductionTag=null;
					return;
				}
				ProductionTag=value.Obj;
			}
		}

		///<summary>Only used for web conversion.</summary>
		public PayPlanProductionEntry() {

		}

		///<summary>Construct a payplanproductionentry item for a procedure. Calculates pat portion.</summary>
		public PayPlanProductionEntry(Procedure proc,PayPlanLink credit,List<ClaimProc> listClaimProcs,List<Adjustment> listAdjustments
			,List<PaySplit> listPaySplits,decimal amountOriginal=decimal.MinValue) 
		{
			ProductionTag=proc;
			LinkedCredit=credit;
			ProductionDate=proc.ProcDate;
			PriKey=proc.ProcNum;
			ProvNum=proc.ProvNum;
			ClinicNum=proc.ClinicNum;
			PatNum=proc.PatNum;
			if(amountOriginal==decimal.MinValue) {
				decimal patPortion=ClaimProcs.GetPatPortion(proc,listClaimProcs,listAdjustments);
				if(proc.ProcStatus==ProcStat.TP) {
					//Completed procedures have adjustments that account for sales tax, but TP procs need it added here
					if(PrefC.GetBool(PrefName.SalesTaxDoAutomate)) {
						patPortion+=(decimal)ClaimProcs.ComputeSalesTax(proc,listClaimProcs,isEstimate:true);
					}
					patPortion-=(decimal)proc.DiscountPlanAmt;
					patPortion-=(decimal)proc.Discount;
				}
				//Get the amount that was paid to the procedure prior to the procedure being attached to a payment plan.
				decimal patPaid=(decimal)listPaySplits.FindAll(x => x.ProcNum==proc.ProcNum && x.PayPlanNum==0 && x.PayPlanChargeNum==0).Sum(x => x.SplitAmt);
				AmountOriginal=patPortion-patPaid;
			}
			else {
				AmountOriginal=amountOriginal;
			}
			AmountOverride=(decimal)credit.AmountOverride;
			AmountRemaining=(AmountOverride==0)?AmountOriginal:AmountOverride;
			CreditDate=credit.SecDateTEntry;
			Description=GetDescription(proc,Procedures.GetDescription(proc));
			IsProcedureCompleted=ProcStat.C==proc.ProcStatus;
			LinkType=PayPlanLinkType.Procedure;
		}

		///<summary>Construct a payplanproductionentry for an UNATTACHED adjustment (attached adjustments get treated as procedures).</summary>
		public PayPlanProductionEntry(Adjustment adj,PayPlanLink credit,List<PaySplit> listPaySplits,decimal amountOriginal=decimal.MinValue) {
			ProductionTag=adj;
			LinkedCredit=credit;
			ProductionDate=adj.AdjDate;
			PriKey=adj.AdjNum;
			ProvNum=adj.ProvNum;
			ClinicNum=adj.ClinicNum;
			PatNum=adj.PatNum;
			if(amountOriginal==decimal.MinValue) {
				//Get the amount that was paid to the adjustment prior to the adjustment being attached to a payment plan.
				decimal patPaid=(decimal)listPaySplits.FindAll(x => x.DatePay<=credit.SecDateTEntry && x.AdjNum==adj.AdjNum && x.PayPlanNum==0 && x.PayPlanChargeNum==0)
					.Sum(x => x.SplitAmt);
				AmountOriginal=(decimal)adj.AdjAmt-patPaid;
			}
			else {
				AmountOriginal=amountOriginal;
			}
			AmountOverride=(decimal)credit.AmountOverride;
			AmountRemaining=(AmountOverride==0)?AmountOriginal:AmountOverride;//Gets set when calculating
			CreditDate=credit.SecDateTEntry;
			Description=$"Adjustment - {Defs.GetName(DefCat.AdjTypes,adj.AdjType)}";
			LinkType=PayPlanLinkType.Adjustment;
		}

		///<summary>For a calculation, which takes AmountRemaining down: with the override that the link has now.</summary>
		public PayPlanProductionEntry CopyForSchedule(PayPlanLink payPlanLink) {
			PayPlanProductionEntry payPlanProductionEntry=(PayPlanProductionEntry)MemberwiseClone();
			payPlanProductionEntry.LinkedCredit=payPlanLink;
			payPlanProductionEntry.AmountOverride=(decimal)payPlanLink.AmountOverride;
			payPlanProductionEntry.AmountRemaining=payPlanProductionEntry.AmountOverride==0 ? AmountOriginal : payPlanProductionEntry.AmountOverride;
			return payPlanProductionEntry;
		}

		public static string GetDescription(Procedure proc,string descript) {
			Meth.NoCheckMiddleTierRole();
			return $"{ProcedureCodes.GetStringProcCode(proc.CodeNum,doThrowIfMissing:false)}: {descript} - Procedure Status: {proc.ProcStatus}";
		}

		public decimal GetAmountAttached() {
			if(!CompareDecimal.IsEqual(this.AmountOverride,0)) {
				return this.AmountOverride;
			}
			return this.AmountOriginal;
		}

		///<summary>Used as a short way to grab the procNum from a procedure. Returns 0 if not a procedure.</summary>
		public long GetProcNum() {
			if(this.LinkType==PayPlanLinkType.Procedure) {
				return this.PriKey;//just as safeguard in case is called with this link type
			}
			return 0;
		}

		///<summary>Used as a short way to grab the AdjNum from an adjustment. Returns 0 if not an adjustment.</summary>
		public long GetAdjNum() {
			if(this.LinkType==PayPlanLinkType.Adjustment) {
				return ((Adjustment)this.ProductionTag).AdjNum;
			}
			return 0;
		}

		///<summary>Only returns payPlanProductionEntries that haven't been fully charged out ordered by CreditDate.</summary>
		public static List<PayPlanProductionEntry> GetWithAmountRemaining(List<PayPlanLink> listPayPlanLinks,List<PayPlanCharge> listChargesInDB,PayPlanFacts payPlanFacts=null) {
			//calculate remaining amounts for attached production
			List<PayPlanProductionEntry> listCreditsAndProduction=GetProductionForLinks(listPayPlanLinks,payPlanFacts);//will need to account for newly added
			foreach(PayPlanProductionEntry entry in listCreditsAndProduction) { 
			//find amount remaining for each credit/production object. This will be our basis for caculating estimated remaining charges. 
				if(CompareDecimal.IsEqual(entry.AmountRemaining,0)) {
					continue;
				}
				List<PayPlanCharge> listChargesInDbForEntry=listChargesInDB.FindAll(x => x.LinkType==entry.LinkType && x.FKey==entry.PriKey);
				foreach(PayPlanCharge chargeForEntry in listChargesInDbForEntry) {
					entry.AmountRemaining-=Math.Min((decimal)chargeForEntry.Principal,entry.AmountRemaining);
					if(CompareDecimal.IsEqual(entry.AmountRemaining,0)) {
						break;
					}
				}
			}
			listCreditsAndProduction.RemoveAll(x => CompareDecimal.IsEqual(x.AmountRemaining,0));//only keep the ones we still need to make charges for.
			listCreditsAndProduction.Sort(PayPlanEdit.OrderDynamicPayPlanProductionEntries);
			return listCreditsAndProduction;
		}

		///<param name="payPlanFacts">Of a plan that was read whole (the OpenPMS API's answer); null: the database is read.</param>
		public static List<PayPlanProductionEntry> GetProductionForLinks(List<PayPlanLink> listCredits,PayPlanFacts payPlanFacts=null) {
			Meth.NoCheckMiddleTierRole();
			if(payPlanFacts!=null) {
				return payPlanFacts.GetProductionForLinks(listCredits);
			}
			List<long> listProcNums=listCredits.FindAll(x => x.LinkType==PayPlanLinkType.Procedure).Select(x => x.FKey).ToList();
			List<long> listAdjNumsForCredits=listCredits.FindAll(x => x.LinkType==PayPlanLinkType.Adjustment).Select(x => x.FKey).ToList();
			List<PayPlanProductionEntry> listPayPlanProductionEntries=new List<PayPlanProductionEntry>(); 
			List<Procedure> listProcedures=Procedures.GetManyProc(listProcNums,false);
			List<Adjustment> listCreditAdjustments=Adjustments.GetMany(listAdjNumsForCredits);
			List<Adjustment> listProcAdjustments=Adjustments.GetForProcs(listProcNums);
			List<ClaimProc> listClaimProcs=ClaimProcs.GetForProcs(listProcNums);//used for calculating patient porition
			List<PaySplit> listAdjPaySplits=PaySplits.GetForAdjustments(listAdjNumsForCredits);
			List<PaySplit> listProcPaySplits=PaySplits.GetPaySplitsFromProcs(listProcNums);
			foreach(PayPlanLink credit in listCredits){
				if(credit.LinkType==PayPlanLinkType.Procedure) {
					Procedure proc=listProcedures.FirstOrDefault(x => x.ProcNum==credit.FKey);
					if(proc!=null) {
						List<Adjustment> listExplicitAdjs=listProcAdjustments.FindAll(x => x.ProcNum==proc.ProcNum
							&& x.PatNum==proc.PatNum
							&& x.ProvNum==proc.ProvNum
							&& x.ClinicNum==proc.ClinicNum);
						listPayPlanProductionEntries.Add(new PayPlanProductionEntry(proc,credit,listClaimProcs,listExplicitAdjs,listProcPaySplits));
					}
				}
				else if(credit.LinkType==PayPlanLinkType.Adjustment) {
					Adjustment adj=listCreditAdjustments.FirstOrDefault(x => x.AdjNum==credit.FKey);
					if(adj!=null) {
						listPayPlanProductionEntries.Add(new PayPlanProductionEntry(adj,credit,listAdjPaySplits));
					}
				}
			}
			return listPayPlanProductionEntries;
		}

		///<summary>What the constructor adds to the planned procedures of each of these plans as sales tax, by PayPlanNum; a plan without any is not in it. For what sums GetAmountsQuery, which doesn't have
		///it. A procedure with an amount of its own on the plan has none.</summary>
		public static Dictionary<long,double> GetPlannedSalesTax(List<long> listPayPlanNums) {
			Meth.NoCheckMiddleTierRole();
			if(listPayPlanNums.Count==0 || !PrefC.GetBool(PrefName.SalesTaxDoAutomate)) {
				return new Dictionary<long,double>();
			}
			List<PayPlanLink> listPayPlanLinks=PayPlanLinks.GetForPayPlans(listPayPlanNums).FindAll(x => x.LinkType==PayPlanLinkType.Procedure && x.AmountOverride==0);
			Dictionary<long,Procedure> dictProcedures=Procedures.GetManyProc(listPayPlanLinks.Select(x => x.FKey).Distinct().ToList(),false).FindAll(x => x.ProcStatus==ProcStat.TP).ToDictionary(x => x.ProcNum);
			List<ClaimProc> listClaimProcs=ClaimProcs.GetForProcs(dictProcedures.Keys.ToList());
			return listPayPlanLinks.FindAll(x => dictProcedures.ContainsKey(x.FKey)).GroupBy(x => x.PayPlanNum)
				.ToDictionary(x => x.Key,x => x.Sum(y => ClaimProcs.ComputeSalesTax(dictProcedures[y.FKey],listClaimProcs,isEstimate:true)));
		}

		///<summary>The query of what each procedure and each adjustment on a dynamic payment plan is worth to the plan, one row for each link: what the plan charges for it (GetProductionForLinks, the
		///constructors above) is what the aging, the Account, statements and the reports take off the account for it, so a change of one is a change of the other. Fee is the amount without an override.
		///Columns: PayPlanLinkNum, PayPlanNum, LinkType, AmountOverride, SecDateTEntry, PatNum (the item's), Num (ProcNum or AdjNum), ProcNum (0 for an adjustment), ProdDate, ClinicNum, ProvNum,
		///ProcStatus (0 for an adjustment), DiscountPlanAmt, Discount and Fee. patNumsOfItems: only the items of these patients, a list with commas;
		///empty for all. The payments, adjustments and insurance are looked up for each item, whoever made them, so that no table is read as a whole. The one thing that the plan
		///has beyond this is the sales tax of planned work: GetPlannedSalesTax.</summary>
		public static string GetAmountsQuery(string patNumsOfItems="") {
			Meth.NoCheckMiddleTierRole();
			//paysplit.AdjNum>0: nearly every split has AdjNum 0, so the server expects many rows for each number and would read all splits for each adjustment.
			string insPaidStatuses=string.Join(",",ClaimProcs.GetInsPaidStatuses().Select(x => POut.Int((int)x)));
			string insEstStatuses=string.Join(",",ClaimProcs.GetEstimatedStatuses().Select(x => POut.Int((int)x)));
			string joinPlan="INNER JOIN payplan ON payplan.PayPlanNum=payplanlink.PayPlanNum";//A link whose plan is gone takes nothing off: nothing is charged for it.
			string GetAndPats(string tableName) {
				return string.IsNullOrWhiteSpace(patNumsOfItems) ? "" : $"AND {tableName}.PatNum IN ({patNumsOfItems})";
			}
			return $@"SELECT payplanlink.PayPlanLinkNum,payplanlink.PayPlanNum,payplanlink.LinkType,payplanlink.AmountOverride,payplanlink.SecDateTEntry,
					procedurelog.PatNum,procedurelog.ProcNum Num,procedurelog.ProcNum,procedurelog.ProcDate ProdDate,procedurelog.ClinicNum,procedurelog.ProvNum,procedurelog.ProcStatus,
					procedurelog.DiscountPlanAmt,procedurelog.Discount,
					ROUND(procedurelog.ProcFee*GREATEST(1,procedurelog.UnitQty+procedurelog.BaseUnits)
						+COALESCE((SELECT SUM(adjustment.AdjAmt) FROM adjustment WHERE adjustment.ProcNum=procedurelog.ProcNum AND adjustment.PatNum=procedurelog.PatNum
							AND adjustment.ProvNum=procedurelog.ProvNum AND adjustment.ClinicNum=procedurelog.ClinicNum),0)
						-COALESCE((SELECT SUM(CASE WHEN claimproc.Status IN ({insPaidStatuses}) THEN claimproc.InsPayAmt+claimproc.WriteOff
							WHEN claimproc.Status IN ({insEstStatuses}) THEN claimproc.InsPayEst+(CASE WHEN claimproc.WriteOffEstOverride!=-1 THEN claimproc.WriteOffEstOverride
								WHEN claimproc.WriteOffEst!=-1 THEN claimproc.WriteOffEst ELSE 0 END)
							ELSE 0 END) FROM claimproc WHERE claimproc.ProcNum=procedurelog.ProcNum),0)
						-(CASE WHEN procedurelog.ProcStatus={POut.Int((int)ProcStat.TP)} THEN procedurelog.DiscountPlanAmt+procedurelog.Discount ELSE 0 END)
						-COALESCE((SELECT SUM(paysplit.SplitAmt) FROM paysplit WHERE paysplit.ProcNum=procedurelog.ProcNum AND paysplit.PayPlanNum=0 AND paysplit.PayPlanChargeNum=0),0)
					,2) Fee
				FROM payplanlink
				{joinPlan}
				INNER JOIN procedurelog ON procedurelog.ProcNum=payplanlink.FKey {GetAndPats("procedurelog")}
				WHERE payplanlink.LinkType={POut.Int((int)PayPlanLinkType.Procedure)}
				UNION ALL
				SELECT payplanlink.PayPlanLinkNum,payplanlink.PayPlanNum,payplanlink.LinkType,payplanlink.AmountOverride,payplanlink.SecDateTEntry,
					adjustment.PatNum,adjustment.AdjNum Num,0 ProcNum,adjustment.AdjDate ProdDate,adjustment.ClinicNum,adjustment.ProvNum,0 ProcStatus,0 DiscountPlanAmt,0 Discount,
					ROUND(adjustment.AdjAmt
						-COALESCE((SELECT SUM(paysplit.SplitAmt) FROM paysplit WHERE paysplit.AdjNum=adjustment.AdjNum AND paysplit.AdjNum>0 AND paysplit.PayPlanNum=0 AND paysplit.PayPlanChargeNum=0
							AND paysplit.DatePay<=payplanlink.SecDateTEntry),0)
					,2) Fee
				FROM payplanlink
				{joinPlan}
				INNER JOIN adjustment ON adjustment.AdjNum=payplanlink.FKey {GetAndPats("adjustment")}
				WHERE payplanlink.LinkType={POut.Int((int)PayPlanLinkType.Adjustment)} ";
		}

		///<summary>Iterates through all passed in PayPlanProductionEntries, and sums up the amounts. 
		///If the PayPlan has Await Complete set, skips over TP procs.</summary>
		public static double GetDynamicPayPlanCompletedAmount(PayPlan payPlan,List<PayPlanProductionEntry> listPayPlanProductionEntries) {
			double completedAmt=0;
			for(int i = 0;i<listPayPlanProductionEntries.Count;i++) {
				PayPlanProductionEntry entry=listPayPlanProductionEntries[i];
				if(entry.LinkType==PayPlanLinkType.Procedure) {
					Procedure procAssociated=(Procedure)entry.ProductionTag;
					if(procAssociated==null) {
						completedAmt+=0;
						continue;
					}
					if((payPlan.DynamicPayPlanTPOption.In(DynamicPayPlanTPOptions.AwaitComplete,DynamicPayPlanTPOptions.None)
						&& procAssociated.ProcStatus==ProcStat.C) 
						|| payPlan.DynamicPayPlanTPOption==DynamicPayPlanTPOptions.TreatAsComplete) 
					{
						completedAmt+=(double)entry.GetAmountAttached();
					}
				}
				else { //Adjustments or OrthoCase
					completedAmt+=(double)entry.GetAmountAttached();
				} 
			}
			return completedAmt;
		}
	}
}
