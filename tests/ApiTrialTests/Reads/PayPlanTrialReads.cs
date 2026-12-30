// READS-G10: the reads of the payment plan windows (READS-PAYMENTS, docs/port-notes/READS-PAYMENTS.md): an older plan of a patient or an insurance, a dynamic one, a new one, the credits of
// an older one, and what can be put on a dynamic one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;
using AccountEntry=OpenPmsDentalBusiness.AccountEntry;
using DbPayPlan=OpenPmsDentalBusiness.PayPlan;
using DbPayPlanCharge=OpenPmsDentalBusiness.PayPlanCharge;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace ApiTrialTests.Reads {
	public static class PayPlanTrialReads {
		public const string PLAN="Edit Payment Plan";
		public const string PLAN_NEW="New Payment Plan";
		public const string CREDITS="Payment Plan Credits";
		public const string DYNAMIC="Dynamic Payment Plan";
		public const string UNATTACHED="Dynamic Payment Plan, what can be put on it";
		private const string TABLE=ReadResult.NAME+".";
		///<summary>A plan whose patient is gone is on no account, so no window opens it.</summary>
		private const string OF_PATIENT="AND payplan.PatNum IN (SELECT PatNum FROM patient) ";
		private static readonly EnumPermType[] _arrayRightsPlan={ EnumPermType.AccountModule };
		private static readonly EnumPermType[] _arrayRightsCharges={ EnumPermType.AccountModule,EnumPermType.ChartModule,EnumPermType.TPModule,EnumPermType.AppointmentsModule,EnumPermType.PaymentCreate,EnumPermType.PaymentEdit,
			EnumPermType.SplitCreatePastLockDate,EnumPermType.AdjustmentCreate,EnumPermType.PayPlanEdit };

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial(PLAN) { Operations=new[] { ApiOperations.GetPayPlanEdit },Rights=_arrayRightsPlan,Cases=x => GetPlans(x).Select(y => MakeCase(y,0)) };
			yield return new ReadTrial(PLAN_NEW) { Operations=new[] { ApiOperations.GetNewPayPlanEdit },Rights=_arrayRightsPlan,Cases=x => GetPatients(x).Select(y => MakeCase(0,y)) };
			yield return new ReadTrial(CREDITS) { Operations=new[] { ApiOperations.GetAccountCharges },Rights=_arrayRightsCharges,Cases=x => GetPlans(x,"PlanNum=0 AND ").SelectMany(MakeCreditsCases) };
			foreach(ReadTrial readTrial in GetDynamic()) {
				yield return readTrial;
			}
		}

		private static IEnumerable<ReadTrial> GetDynamic() {
			yield return new ReadTrial(DYNAMIC) { Operations=new[] { ApiOperations.GetPayPlanEdit,ApiRowTables.Get<DbProcedure>().List! },Rights=_arrayRightsPlan,Cases=x => GetDynamicPlans(x).Select(MakeDynamicCase) };
			yield return new ReadTrial(UNATTACHED) { Operations=new[] { ApiOperations.GetAccountCharges },Rights=_arrayRightsCharges,Cases=x => GetDynamicPlans(x).Select(MakeUnattachedCase) };
		}

		///<summary>Those with the most charges, with the most payments, with the most insurance payments, a closed one, and one of a guarantor of another family.</summary>
		private static List<long> GetPlans(ReadData readData,string where="") {
			where+="IsDynamic=0 "+OF_PATIENT;
			return new[] { "SELECT payplan.PayPlanNum FROM payplan INNER JOIN payplancharge USING (PayPlanNum) WHERE "+where+"GROUP BY payplan.PayPlanNum ORDER BY COUNT(*) DESC,payplan.PayPlanNum LIMIT 4",
					"SELECT payplan.PayPlanNum FROM payplan INNER JOIN paysplit USING (PayPlanNum) WHERE "+where+"GROUP BY payplan.PayPlanNum ORDER BY COUNT(*) DESC,payplan.PayPlanNum LIMIT 3",
					"SELECT payplan.PayPlanNum FROM payplan INNER JOIN claimproc USING (PayPlanNum) WHERE "+where.Replace("PlanNum=0","payplan.PlanNum=0")+"GROUP BY payplan.PayPlanNum ORDER BY COUNT(*) DESC,payplan.PayPlanNum LIMIT 3",
					"SELECT PayPlanNum FROM payplan WHERE "+where+"AND IsClosed=1 ORDER BY PayPlanNum LIMIT 2",
					"SELECT PayPlanNum FROM payplan INNER JOIN patient ON patient.PatNum=payplan.PatNum WHERE "+where+"AND payplan.Guarantor NOT IN (0,patient.PatNum,patient.Guarantor) ORDER BY PayPlanNum LIMIT 2" }
				.SelectMany(readData.GetNums).Distinct().ToList();
		}

		private static List<long> GetPatients(ReadData readData) {
			return readData.GetNums("SELECT PatNum FROM payplan WHERE PayPlanNum>0 "+OF_PATIENT+"ORDER BY PayPlanNum LIMIT 2").Distinct().ToList();
		}

		#region The plan
		private static ReadCase MakeCase(long payPlanNum,long patNum) {
			PayPlanEditQuestion payPlanEditQuestion=PayPlanEditQuestion.For(new DbPayPlan { PayPlanNum=payPlanNum,PatNum=patNum });
			return new ReadCase(payPlanNum==0 ? "PatNum "+patNum : "PayPlanNum "+payPlanNum,() => ShowDirect(payPlanNum,patNum),
				() => Show(PayPlanEditData.Read(payPlanEditQuestion)))
				{ Rules=new ReadRules { Keys={ [TABLE+"Plan"]="PayPlanNum",[TABLE+"Charges"]="PayPlanChargeNum",[TABLE+"Payments"]="SplitNum",[TABLE+"InsurancePayments"]="Payment",[TABLE+"Facts"]="Fact" } } };
		}

		///<summary>As the window reads it (FormPayPlan).</summary>
		private static DataSet ShowDirect(long payPlanNum,long patNum) {
			DbPayPlan? payPlan=payPlanNum==0 ? null : PayPlans.GetOne(payPlanNum);
			Patient patient=Patients.GetPat(payPlan?.PatNum??patNum);
			Family family=Patients.GetFamily(patient.PatNum);
			string insuranceText="";
			if(payPlan?.PlanNum>0) {
				List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
				insuranceText=InsPlans.GetDescript(payPlan.PlanNum,family,InsPlans.RefreshForSubList(listInsSubs),payPlan.InsSubNum,listInsSubs);
			}
			DataTable tablePayments=PaySplits.GetForPayPlan(payPlanNum);
			return Show(payPlan,payPlan==null ? new List<DbPayPlanCharge>() : PayPlanCharges.GetForPayPlan(payPlanNum),tablePayments,PaySplits.GetFromBundled(tablePayments),ClaimProcs.GetBundlesForPayPlan(payPlanNum),
				payPlan==null ? 0 : PayPlans.GetAmtPaid(payPlan),insuranceText,patient,payPlan==null ? "" : Patients.GetLim(payPlan.Guarantor).GetNameLF(),family);
		}

		private static DataSet Show(PayPlanEditData payPlanEditData) {
			return Show(payPlanEditData.Stored?.PayPlanCur,payPlanEditData.Stored?.ListCharges??new List<DbPayPlanCharge>(),payPlanEditData.TablePaySplits,payPlanEditData.ListPaySplits,payPlanEditData.TableInsurancePayments,
				payPlanEditData.AmtPaid,payPlanEditData.GetInsuranceText(),payPlanEditData.Patient,
				payPlanEditData.Stored==null ? "" : (payPlanEditData.GetPatient(payPlanEditData.Stored.PayPlanCur.Guarantor)??new Patient()).GetNameLF(),payPlanEditData.Family);
		}

		private static DataSet Show(DbPayPlan? payPlan,List<DbPayPlanCharge> listCharges,DataTable tablePayments,IReadOnlyList<PaySplit> listPaySplits,DataTable tableInsurancePayments,double amountPaid,string insuranceText,
			Patient patient,string nameGuarantor,Family family)
		{
			if(payPlan!=null) {
				payPlan.SheetDefNum=Math.Max(0,payPlan.SheetDefNum);
			}
			listCharges.ForEach(x => x.ClinicNum=Math.Max(0,x.ClinicNum));//a row of an earlier version can have a number below 0 for no clinic
			DataSet dataSet=new DataSet();
			dataSet.Tables.Add(FamilyReads.MakeRows("Plan",new[] { payPlan }));
			dataSet.Tables.Add(FamilyReads.MakeRows("Charges",listCharges.Select(x => (DbPayPlanCharge?)x)));
			DataTable table=new DataTable("Payments") { Columns={ "SplitNum","PayNum","DatePay","ProvNum","SplitAmt","PayType","CheckNum","PayAmt" } };
			for(int i=0;i<listPaySplits.Count;i++) {
				DataRow dataRow=tablePayments.Rows[i];
				table.Rows.Add(listPaySplits[i].SplitNum,listPaySplits[i].PayNum,ReadResult.ToText(listPaySplits[i].DatePay),listPaySplits[i].ProvNum,ReadResult.ToText((decimal)listPaySplits[i].SplitAmt),
					PIn.Long(dataRow["PayType"].ToString()),PIn.String(dataRow["CheckNum"].ToString()),ReadResult.ToText((decimal)PIn.Double(dataRow["PayAmt"].ToString())));
			}
			dataSet.Tables.Add(table);
			table=new DataTable("InsurancePayments") { Columns={ "Payment","CheckNum","CheckAmt","PayType","InsPayAmt" } };
			foreach(DataRow dataRow in tableInsurancePayments.Rows) {
				table.Rows.Add(string.Join("/",dataRow["ClaimNum"],PIn.Date(dataRow["DateCP"].ToString()).ToString("yyyy-MM-dd"),dataRow["ClaimPaymentNum"],dataRow["ProvNum"]),PIn.String(dataRow["CheckNum"].ToString()),
					ReadResult.ToText((decimal)PIn.Double(dataRow["CheckAmt"].ToString())),PIn.Long(dataRow["PayType"].ToString()),ReadResult.ToText((decimal)PIn.Double(dataRow["InsPayAmt"].ToString())));
			}
			dataSet.Tables.Add(table);
			table=new DataTable("Facts") { Columns={ "Fact","Value" } };
			table.Rows.Add("AmountPaid",ReadResult.ToText((decimal)amountPaid));
			table.Rows.Add("Insurance",insuranceText);
			table.Rows.Add("Patient",patient.GetNameLF());
			table.Rows.Add("PriProv",patient.PriProv);
			table.Rows.Add("ClinicNum",Math.Max(0,patient.ClinicNum));
			table.Rows.Add("Guarantor",nameGuarantor);
			table.Rows.Add("FamilyGuarantor",family.ListPats[0].PatNum);
			table.Rows.Add("Family",string.Join(",",family.ListPats.Select(x => x.PatNum).OrderBy(x => x)));
			dataSet.Tables.Add(table);
			return dataSet;
		}
		#endregion The plan

		#region The credits
		///<summary>With everything counted, and with only what is attached.</summary>
		private static IEnumerable<ReadCase> MakeCreditsCases(long payPlanNum) {
			DbPayPlan payPlan=PayPlans.GetOne(payPlanNum);
			foreach(bool isAttachedOnly in new[] { false,true }) {
				yield return new ReadCase("PayPlanNum "+payPlanNum+(isAttachedOnly ? ", only what is attached" : ""),
					() => ShowCredits(payPlan,PaymentEdit.ConstructAndLinkChargeCredits(payPlan.PatNum,isIncomeTxfr:isAttachedOnly,doIncludeTreatmentPlanned:true).ListAccountEntries),
					() => ShowCredits(payPlan,GetEntries(payPlan.PatNum,isAttachedOnly)))
					{ Rules=new ReadRules { Keys={ [ReadResult.NAME]="ProcNum" } } };
			}
		}

		///<summary>As the window makes them: with an entry of each plan that a procedure is on.</summary>
		private static List<AccountEntry> GetEntries(long patNum,bool isAttachedOnly) {
			List<AccountEntry> listAccountEntries=AccountChargeRows.Read(AccountChargeRows.AskFamily(patNum)).GetRows(isAll:!isAttachedOnly).ConvertAll(x => x.Entry);
			foreach(AccountEntry accountEntry in listAccountEntries.FindAll(x => x.Tag is DbProcedure)) {
				listAccountEntries.AddRange(accountEntry.ListPayPlanPrincipalApplieds.Select(x => new FauxAccountEntry(new DbPayPlanCharge { PayPlanNum=x.PayPlanNum,ProcNum=accountEntry.ProcNum,ChargeType=PayPlanChargeType.Credit,
					Principal=(double)x.PrincipalApplied },isPrincipal:true) { AccountEntryProc=accountEntry,AmountEnd=0 }));
			}
			return listAccountEntries;
		}

		private static DataTable ShowCredits(DbPayPlan payPlan,List<AccountEntry> listAccountEntries) {
			DataTable table=new DataTable("Credits") { Columns={ "ProcNum","Date","Provider","Status","Code","Fee","RemainingBefore","Description" } };
			foreach(PayPlanEdit.PayPlanEntry payPlanEntry in PayPlanEdit.CreatePayPlanEntriesForAccountCharges(listAccountEntries,new Patient { PatNum=payPlan.PatNum,FName="" },payPlan).OrderBy(x => x.ProcNumOrd)) {
				table.Rows.Add(payPlanEntry.ProcNumOrd,payPlanEntry.DateStr,payPlanEntry.ProvAbbr,payPlanEntry.StatStr,payPlanEntry.ProcStr,payPlanEntry.FeeStr,payPlanEntry.RemBefStr,Procedures.GetDescription(payPlanEntry.Proc));
			}
			return table;
		}
		#endregion The credits

		#region Dynamic plans
		///<summary>Those with the most charges, the most production, the most payments, interest, planned procedures that wait, and a closed one.</summary>
		private static List<long> GetDynamicPlans(ReadData readData) {
			return new[] { "SELECT payplan.PayPlanNum FROM payplan INNER JOIN payplancharge USING (PayPlanNum) WHERE IsDynamic=1 "+OF_PATIENT+"GROUP BY payplan.PayPlanNum ORDER BY COUNT(*) DESC,payplan.PayPlanNum LIMIT 3",
					"SELECT payplan.PayPlanNum FROM payplan INNER JOIN payplanlink USING (PayPlanNum) WHERE IsDynamic=1 "+OF_PATIENT+"GROUP BY payplan.PayPlanNum ORDER BY COUNT(*) DESC,payplan.PayPlanNum LIMIT 3",
					"SELECT payplan.PayPlanNum FROM payplan INNER JOIN paysplit USING (PayPlanNum) WHERE IsDynamic=1 "+OF_PATIENT+"GROUP BY payplan.PayPlanNum ORDER BY COUNT(*) DESC,payplan.PayPlanNum LIMIT 2",
					"SELECT PayPlanNum FROM payplan WHERE IsDynamic=1 AND APR>0 "+OF_PATIENT+"ORDER BY PayPlanNum LIMIT 2",
					"SELECT payplan.PayPlanNum FROM payplan INNER JOIN payplanlink USING (PayPlanNum) INNER JOIN procedurelog ON ProcNum=FKey WHERE IsDynamic=1 AND LinkType="+(int)PayPlanLinkType.Procedure
						+" AND ProcStatus="+(int)ProcStat.TP+" "+OF_PATIENT+"ORDER BY payplan.PayPlanNum LIMIT 2",
					"SELECT PayPlanNum FROM payplan WHERE IsDynamic=1 AND IsClosed=1 "+OF_PATIENT+"ORDER BY PayPlanNum LIMIT 1" }.SelectMany(readData.GetNums).Distinct().ToList();
		}

		private static ReadCase MakeDynamicCase(long payPlanNum) {
			return new ReadCase("PayPlanNum "+payPlanNum,() => {
					DynamicPaymentPlanModuleData dynamicPaymentPlanModuleData=PayPlanEdit.GetDynamicPaymentPlanModuleData(PayPlans.GetOne(payPlanNum));
					return ShowDynamic(dynamicPaymentPlanModuleData,PayPlans.GetOverChargedPayPlans(new List<long> { payPlanNum }).Count>0,OrthoPlanLinks.GetOrthoPlanLinkOfType(OrthoPlanLinkType.PatPayPlan,payPlanNum)!=null);
				},() => {
					PayPlanEditData payPlanEditData=PayPlanEditData.Read(PayPlanEditQuestion.For(new DbPayPlan { PayPlanNum=payPlanNum }));
					DynamicPaymentPlanModuleData dynamicPaymentPlanModuleData=payPlanEditData.ToModuleData(payPlanEditData.Stored!.PayPlanCur);
					dynamicPaymentPlanModuleData.ListPayPlanChargesExpected=PayPlanEdit.GetPayPlanChargesForDynamicPaymentPlanSchedule(dynamicPaymentPlanModuleData.PayPlan,
						PayPlanEdit.GetPayPlanTerms(dynamicPaymentPlanModuleData.PayPlan,dynamicPaymentPlanModuleData.ListPayPlanLinks,dynamicPaymentPlanModuleData.Facts),dynamicPaymentPlanModuleData.ListPayPlanChargesDb,
						dynamicPaymentPlanModuleData.ListPayPlanLinks,dynamicPaymentPlanModuleData.ListPaySplits,dynamicPaymentPlanModuleData.Facts);
					dynamicPaymentPlanModuleData.TotalInterest=dynamicPaymentPlanModuleData.ListPayPlanChargesExpected.Sum(x => x.Interest);
					return ShowDynamic(dynamicPaymentPlanModuleData,payPlanEditData.Answer.Figures?.IsOvercharged==true,payPlanEditData.Answer.OrthoCaseNum!=null);
				}) { Rules=new ReadRules { Keys={ [TABLE+"Plan"]="PayPlanNum",[TABLE+"Charges"]="PayPlanChargeNum",[TABLE+"Links"]="PayPlanLinkNum",[TABLE+"Production"]="Production",[TABLE+"Expected"]="Place",[TABLE+"Splits"]="SplitNum",
					[TABLE+"Facts"]="Fact" } } };
		}

		///<summary>What the window has of it; the charges to come are those that the program works out from it, as for terms that are not saved. Those of the API have their own comparison.</summary>
		private static DataSet ShowDynamic(DynamicPaymentPlanModuleData dynamicPaymentPlanModuleData,bool isOvercharged,bool isOfOrthoCase) {
			DbPayPlan payPlan=dynamicPaymentPlanModuleData.PayPlan;
			payPlan.SheetDefNum=Math.Max(0,payPlan.SheetDefNum);
			dynamicPaymentPlanModuleData.ListPayPlanChargesDb.ForEach(x => x.ClinicNum=Math.Max(0,x.ClinicNum));
			DataSet dataSet=new DataSet();
			dataSet.Tables.Add(FamilyReads.MakeRows("Plan",new DbPayPlan?[] { payPlan }));
			dataSet.Tables.Add(FamilyReads.MakeRows("Charges",dynamicPaymentPlanModuleData.ListPayPlanChargesDb.Select(x => (DbPayPlanCharge?)x)));
			dataSet.Tables.Add(FamilyReads.MakeRows("Links",dynamicPaymentPlanModuleData.ListPayPlanLinks.Select(x => (PayPlanLink?)x)));
			DataTable table=new DataTable("Production") { Columns={ "Production","Place","Date","ProvNum","ClinicNum","PatNum","Description","Amount","Override","IsCompleted" } };
			for(int i=0;i<dynamicPaymentPlanModuleData.ListPayPlanProductionEntries.Count;i++) {
				PayPlanProductionEntry payPlanProductionEntry=dynamicPaymentPlanModuleData.ListPayPlanProductionEntries[i];
				table.Rows.Add(payPlanProductionEntry.LinkType+" "+payPlanProductionEntry.PriKey,payPlanProductionEntry.IsProcedureCompleted||payPlanProductionEntry.LinkType==PayPlanLinkType.Adjustment ? "first" : "last",
					ReadResult.ToText(payPlanProductionEntry.ProductionDate),payPlanProductionEntry.ProvNum,Math.Max(0,payPlanProductionEntry.ClinicNum),payPlanProductionEntry.PatNum,payPlanProductionEntry.Description,
					ReadResult.ToText(Math.Round(payPlanProductionEntry.AmountOriginal,2)),ReadResult.ToText(payPlanProductionEntry.AmountOverride),payPlanProductionEntry.IsProcedureCompleted);
			}
			dataSet.Tables.Add(table);
			table=new DataTable("Expected") { Columns={ "Place","Date","Principal","Interest","Of" } };
			for(int i=0;i<dynamicPaymentPlanModuleData.ListPayPlanChargesExpected.Count;i++) {
				DbPayPlanCharge payPlanCharge=dynamicPaymentPlanModuleData.ListPayPlanChargesExpected[i];
				table.Rows.Add(i,ReadResult.ToText(payPlanCharge.ChargeDate),ReadResult.ToText((decimal)payPlanCharge.Principal),ReadResult.ToText((decimal)payPlanCharge.Interest),payPlanCharge.LinkType+" "+payPlanCharge.FKey);
			}
			dataSet.Tables.Add(table);
			dataSet.Tables.Add(FamilyReads.MakeRows("Splits",dynamicPaymentPlanModuleData.ListPaySplits.Select(x => (PaySplit?)x),nameof(PaySplit.SplitNum),nameof(PaySplit.PayNum),nameof(PaySplit.PayPlanChargeNum),nameof(PaySplit.SplitAmt),
				nameof(PaySplit.DatePay),nameof(PaySplit.PayPlanDebitType)));
			table=new DataTable("Facts") { Columns={ "Fact","Value" } };
			table.Rows.Add("AmountPaid",ReadResult.ToText((decimal)dynamicPaymentPlanModuleData.AmountPaid));
			table.Rows.Add("TotalInterest",ReadResult.ToText((decimal)dynamicPaymentPlanModuleData.TotalInterest));
			table.Rows.Add("IsOvercharged",isOvercharged);
			table.Rows.Add("IsOfOrthoCase",isOfOrthoCase);
			table.Rows.Add("Patient",dynamicPaymentPlanModuleData.Patient.GetNameLF());
			dataSet.Tables.Add(table);
			return dataSet;
		}

		private static ReadCase MakeUnattachedCase(long payPlanNum) {
			return new ReadCase("PayPlanNum "+payPlanNum,() => ShowUnattached(PayPlanEdit.GetAccountEntriesUnattachedToDynamicPaymentPlan(MakePlanOnly(payPlanNum))),() => {
					DynamicPaymentPlanModuleData dynamicPaymentPlanModuleData=MakePlanOnly(payPlanNum);
					return ShowUnattached(AccountChargeRows.Read(AccountChargeRows.AskForPlan(dynamicPaymentPlanModuleData.PayPlan.PatNum)).GetEntriesForPlan(dynamicPaymentPlanModuleData.ListPayPlanLinks));
				})
				{ Rules=new ReadRules { Keys={ [ReadResult.NAME]="Production" } } };
		}

		private static DynamicPaymentPlanModuleData MakePlanOnly(long payPlanNum) {
			DbPayPlan payPlan=PayPlans.GetOne(payPlanNum);
			Patient patient=Patients.GetPat(payPlan.PatNum);
			return new DynamicPaymentPlanModuleData { PayPlan=payPlan,Patient=patient,Family=Patients.GetFamily(patient.PatNum),ListPayPlanLinks=PayPlanLinks.GetListForPayplan(payPlanNum) };
		}

		private static DataTable ShowUnattached(List<AccountEntry> listAccountEntries) {
			DataTable table=new DataTable("Unattached") { Columns={ "Production","Date","ProvNum","ClinicNum","What","AmountOriginal","AmountUnpaid" } };
			foreach(AccountEntry accountEntry in listAccountEntries.OrderBy(x => x.GetType()==typeof(DbProcedure)).ThenBy(x => x.PriKey)) {
				DbProcedure? procedure=accountEntry.Tag as DbProcedure;
				table.Rows.Add((procedure==null ? "Adjustment " : "Procedure ")+accountEntry.PriKey,ReadResult.ToText(accountEntry.Date),accountEntry.ProvNum,Math.Max(0,accountEntry.ClinicNum),
					procedure==null ? "AdjType "+((OpenPmsDentalBusiness.Adjustment)accountEntry.Tag).AdjType : procedure.ProcStatus+" "+Procedures.GetDescription(procedure),ReadResult.ToText(accountEntry.AmountOriginal),
					ReadResult.ToText(Math.Round(accountEntry.AmountEnd,2)));
			}
			return table;
		}
		#endregion Dynamic plans
	}
}
