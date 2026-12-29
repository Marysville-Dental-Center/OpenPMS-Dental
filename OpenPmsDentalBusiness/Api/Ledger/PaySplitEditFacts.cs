// READS-PAYMENTS, piece P6 (docs/port-notes/READS-PAYMENTS.md, section 5): what the window of a payment split shows beside the split itself, from the answer of the payment's window and, for somebody who is not
// in it, from the OpenPMS API: the procedure or adjustment that the split is on, with what else was paid on it, and the payment plans it can go to.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Ledger {
	using ClaimProc=OpenPmsDentalBusiness.ClaimProc;//the API has classes of its own by these names
	using PayPlan=OpenPmsDentalBusiness.PayPlan;
	using PayPlanCharge=OpenPmsDentalBusiness.PayPlanCharge;

	///<summary>For one payment window: what was asked for one split is there for the next, until the window has newer charges. Every method that can ask throws ApiException.</summary>
	public sealed class PaySplitEditFacts {
		private readonly long _payNum;
		private readonly HashSet<long> _hashSetMerged;
		///<summary>Of the payment's window; null while they are being read.</summary>
		private readonly AccountChargeRows? _accountChargeRowsGroup;
		private readonly Dictionary<long,AccountChargeRows> _dictRowsOfPatient=new Dictionary<long,AccountChargeRows>();
		private readonly Dictionary<long,Procedure> _dictProcedures=new Dictionary<long,Procedure>();
		private readonly Dictionary<long,Adjustment> _dictAdjustments=new Dictionary<long,Adjustment>();
		private readonly Dictionary<long,AccountChargeRow> _dictChargesOfProcedures=new Dictionary<long,AccountChargeRow>();

		public PaySplitEditFacts(long payNum,IEnumerable<long> listPatNumsMerged,AccountChargeRows? accountChargeRowsGroup) {
			_payNum=payNum;
			_hashSetMerged=listPatNumsMerged.ToHashSet();
			_accountChargeRowsGroup=accountChargeRowsGroup;
		}

		public bool IsMerged(long patNum) {
			return _hashSetMerged.Contains(patNum);
		}

		#region What the split is on
		///<summary>patNum: whose split it is. Asked for once; afterwards the other methods have it. An empty one when it is gone, as Procedures.GetOneProc.</summary>
		public Procedure GetProcedure(long procNum,long patNum) {
			if(_dictProcedures.TryGetValue(procNum,out Procedure? procedure)) {
				return procedure;
			}
			AccountChargeRow? accountChargeRow=FindCharge(PayPlanLinkType.Procedure,procNum,patNum);
			if(accountChargeRow==null) {//somebody else's, or neither planned nor completed: then no money is on it but this
				procedure=ApiRows.GetMany<Procedure>(new[] { procNum }).FirstOrDefault();
				if(procedure==null) {
					return new Procedure();
				}
				accountChargeRow=procedure.PatNum==patNum ? null : FindCharge(PayPlanLinkType.Procedure,procNum,procedure.PatNum);
			}
			if(accountChargeRow!=null) {
				_dictChargesOfProcedures[procNum]=accountChargeRow;
				procedure=((Procedure)accountChargeRow.Entry.Tag).Copy();
			}
			return _dictProcedures[procNum]=procedure!;
		}

		public Adjustment? GetAdjustment(long adjNum,long patNum) {
			if(_dictAdjustments.TryGetValue(adjNum,out Adjustment? adjustment)) {
				return adjustment;
			}
			adjustment=FindCharge(PayPlanLinkType.Adjustment,adjNum,patNum)?.Entry.Tag as Adjustment;
			if(adjustment==null) {
				adjustment=ApiRows.GetMany<Adjustment>(new[] { adjNum }).FirstOrDefault();
				if(adjustment==null) {
					return null;
				}
				GetRows(adjustment.PatNum);
			}
			return _dictAdjustments[adjNum]=adjustment.Clone();
		}

		private AccountChargeRow? FindCharge(PayPlanLinkType payPlanLinkType,long fKey,long patNum) {
			AccountChargeRow? accountChargeRow=_accountChargeRowsGroup?.Find(payPlanLinkType,fKey);
			if(accountChargeRow!=null && !_accountChargeRowsGroup!.Answer.IsTransfer) {//in a transfer the splits are charges themselves
				return accountChargeRow;
			}
			return GetRows(accountChargeRow?.Charge.PatNum??patNum).Find(payPlanLinkType,fKey);
		}

		///<summary>All of one patient's, with planned procedures, without the splits of this payment.</summary>
		private AccountChargeRows GetRows(long patNum) {
			if(!_dictRowsOfPatient.TryGetValue(patNum,out AccountChargeRows? accountChargeRows)) {
				accountChargeRows=AccountChargeRows.Read(AccountChargeRows.AskPatient(patNum,isPlanned:true,isInsuranceOverpaid:false,exceptPayNum:_payNum));
				_dictRowsOfPatient[patNum]=accountChargeRows;
			}
			return accountChargeRows;
		}

		///<summary>After GetProcedure: what insurance paid or is to pay.</summary>
		public List<ClaimProc> GetClaimProcs(long procNum) {
			return _dictChargesOfProcedures.TryGetValue(procNum,out AccountChargeRow? accountChargeRow) ? AccountChargeRows.MakeClaimProcs(accountChargeRow.Charge) : new List<ClaimProc>();
		}

		///<summary>After GetProcedure: its adjustments, as one.</summary>
		public Adjustment[] GetAdjustmentsOn(long procNum) {
			decimal adjusted=_dictChargesOfProcedures.TryGetValue(procNum,out AccountChargeRow? accountChargeRow) ? accountChargeRow.Charge.Procedure!.Adjusted : 0;
			return adjusted==0 ? new Adjustment[0] : new[] { new Adjustment { ProcNum=procNum,AdjAmt=(double)adjusted } };
		}

		///<summary>After GetProcedure: what other payments have on it, as one split.</summary>
		public List<PaySplit> GetSplitsOnProcedure(long procNum) {
			decimal paid=_dictChargesOfProcedures.TryGetValue(procNum,out AccountChargeRow? accountChargeRow) ? accountChargeRow.Charge.Procedure!.PatientPaid : 0;
			return paid==0 ? new List<PaySplit>() : new List<PaySplit> { new PaySplit { SplitNum=-1,PayNum=-1,ProcNum=procNum,SplitAmt=(double)paid } };
		}

		///<summary>After GetAdjustment: what other payments have on it.</summary>
		public double GetPaidOnAdjustment(long adjNum) {
			if(_accountChargeRowsGroup!=null && !_accountChargeRowsGroup.Answer.IsTransfer && _accountChargeRowsGroup.Find(PayPlanLinkType.Adjustment,adjNum)!=null) {
				return _accountChargeRowsGroup.GetPaidOnAdjustment(adjNum);
			}
			return _dictRowsOfPatient.Values.FirstOrDefault(x => x.Find(PayPlanLinkType.Adjustment,adjNum)!=null)?.GetPaidOnAdjustment(adjNum)??0;
		}

		///<summary>For Select Adjustment: the adjustments of the patient, and what other payments have on each, as one split.</summary>
		public (List<Adjustment> listAdjustments,List<PaySplit> listPaySplits) GetAdjustmentsToSelect(long patNum) {
			AccountChargeRows accountChargeRows=GetRows(patNum);
			List<Adjustment> listAdjustments=accountChargeRows.ListRows.Where(x => x.Charge.PatNum==patNum).Select(x => x.Entry.Tag).OfType<Adjustment>().Select(x => x.Clone()).ToList();
			return (listAdjustments,listAdjustments.ConvertAll(x => new PaySplit { SplitNum=-1,PayNum=-1,AdjNum=x.AdjNum,SplitAmt=accountChargeRows.GetPaidOnAdjustment(x.AdjNum) }));
		}
		#endregion What the split is on

		#region Payment plans
		public PayPlan? GetPayPlan(long payPlanNum) {
			return payPlanNum==0 ? null : ApiRows.GetMany<PayPlan>(new[] { payPlanNum }).FirstOrDefault();
		}

		///<summary>As PayPlans.GetForPatNum.</summary>
		public List<PayPlan> GetPayPlansOfPatient(long patNum) {
			return ApiRows.List(new PayPlanFilter { ConcernsPatNums=new List<long> { patNum } });
		}

		///<summary>As PaySplitPayPlanAttach.GetPayPlansForProduction. patNum: whose procedure or adjustment it is.</summary>
		public List<PayPlan> GetPayPlansForProduction(long procNum,long adjNum,long patNum) {
			if(procNum==0 && adjNum==0) {
				return new List<PayPlan>();
			}
			HashSet<long> hashSetPayPlanNums=GetRows(patNum).GetPayPlanNums(procNum,adjNum);
			return hashSetPayPlanNums.Count==0 ? new List<PayPlan>() : ApiRows.GetMany<PayPlan>(hashSetPayPlanNums).FindAll(x => x.PlanNum==0);
		}

		///<summary>As PayPlanCharges.GetDueForPayPlan, for whoever pays the plan.</summary>
		public List<PayPlanCharge> GetChargesDue(PayPlan payPlan) {
			return payPlan.PlanNum!=0 ? new List<PayPlanCharge>() : PayPlanSaves.Read(payPlan.PayPlanNum).payPlanStored.ListCharges.FindAll(x => x.ChargeDate.Date<=DateTime.Today);
		}
		#endregion Payment plans
	}
}
