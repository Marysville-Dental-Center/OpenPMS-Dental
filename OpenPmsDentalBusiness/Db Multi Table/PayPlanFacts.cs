// READS-PAYMENTS, piece P5 (docs/port-notes/READS-PAYMENTS.md, section 8): what the schedule of a dynamic payment plan is worked out from beside its terms, charges and links, when the plan was read whole
// through the OpenPMS API. Without it the calculation (PayPlanEdit, PayPlanProductionEntry) reads the same from the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public sealed class PayPlanFacts {
		private readonly DynamicPaymentPlanModuleData _dynamicPaymentPlanModuleData;
		public Family Family { get; }
		///<summary>Days of periods whose charge staff deleted or moved away.</summary>
		public List<DateTime> ListDatesSkipped { get; }
		///<summary>As PaySplits.GetForPayPlan: the plan's splits row by row, with CheckNum, PayAmt and PayType of their payments.</summary>
		public DataTable TablePaySplits { get; }
		///<summary>Row by row those of TablePaySplits.</summary>
		public List<PaySplit> ListPaySplits { get; }
		///<summary>The version of the plan that was read; "" for one that nothing has stored yet.</summary>
		public string ETag { get; }

		public PayPlanFacts(DynamicPaymentPlanModuleData dynamicPaymentPlanModuleData,Family family,List<DateTime> listDatesSkipped,DataTable tablePaySplits,List<PaySplit> listPaySplits,string eTag) {
			_dynamicPaymentPlanModuleData=dynamicPaymentPlanModuleData;
			Family=family;
			ListDatesSkipped=listDatesSkipped;
			TablePaySplits=tablePaySplits;
			ListPaySplits=listPaySplits;
			ETag=eTag;
		}

		///<summary>Something was charged already when the plan was read.</summary>
		public bool HasCharges => _dynamicPaymentPlanModuleData.ListPayPlanChargesDb.Count>0;

		///<summary>The window's production: also what it has added and not saved yet, at the amount that it shows.</summary>
		public List<PayPlanProductionEntry> GetProductionForLinks(List<PayPlanLink> listPayPlanLinks) {
			List<PayPlanProductionEntry> listPayPlanProductionEntries=new List<PayPlanProductionEntry>();
			foreach(PayPlanLink payPlanLink in listPayPlanLinks) {
				PayPlanProductionEntry? payPlanProductionEntry=_dynamicPaymentPlanModuleData.ListPayPlanProductionEntries.Find(x => x.LinkType==payPlanLink.LinkType && x.PriKey==payPlanLink.FKey);
				if(payPlanProductionEntry!=null) {//what is gone counts for nothing
					listPayPlanProductionEntries.Add(payPlanProductionEntry.CopyForSchedule(payPlanLink));
				}
			}
			return listPayPlanProductionEntries;
		}

		///<summary>The plan's own procedures. Null for another one.</summary>
		public Procedure? GetProcedure(long procNum) {
			return _dynamicPaymentPlanModuleData.ListPayPlanProductionEntries.Select(x => x.ProductionTag).OfType<Procedure>().FirstOrDefault(x => x.ProcNum==procNum);
		}

		public List<Procedure> GetProcedures(List<long> listProcNums) {
			return listProcNums.Distinct().Select(GetProcedure).OfType<Procedure>().ToList();
		}
	}
}
