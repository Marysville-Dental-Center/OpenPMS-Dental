// READS-PAYMENTS, piece P6 (docs/port-notes/READS-PAYMENTS.md, section 5): the window of one payment split shows what the window of its payment knows (Facts), and asks the OpenPMS API only for what the user
// chooses here. Without Facts the database is read, as in this build.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDental {
	public partial class FormPaySplitEdit {
		///<summary>Set by the window of the payment. Null: the database is read.</summary>
		public PaySplitEditFacts? Facts;

		///<summary>For the window of the payment, which shows its code.</summary>
		public Procedure? ProcedureAttached => _procedure;

		private List<Patient> GetPatientsNotMerged() {
			if(Facts!=null) {
				return _family.ListPats.Where(x => !Facts.IsMerged(x.PatNum)).ToList();
			}
			List<PatientLink> listPatientLinks=PatientLinks.GetMergeLinks(_family.ListPats.Select(x => x.PatNum).ToList());
			return _family.ListPats.Where(x => !PatientLinks.WasPatientMerged(x.PatNum,listPatientLinks)).ToList();
		}

		///<summary>Sets _procedure or _adjustment; 0 for none, which leaves it as it is. False when it cannot be read, which is said; then nothing is changed.</summary>
		private bool TryReadAttached(long procNum,long adjNum) {
			Procedure? procedure=_procedure;
			Adjustment? adjustment=_adjustment;
			void Read() {
				if(procNum!=0) {
					procedure=Facts==null ? Procedures.GetOneProc(procNum,false) : Facts.GetProcedure(procNum,PaySplitCur.PatNum);
				}
				if(adjNum!=0) {
					adjustment=Facts==null ? Adjustments.GetOne(adjNum) : Facts.GetAdjustment(adjNum,PaySplitCur.PatNum);
				}
			}
			if(Facts==null) {
				Read();
			}
			else if(!LedgerL.TrySave(this,Read)) {
				return false;
			}
			_procedure=procedure;
			_adjustment=adjustment;
			return true;
		}

		private Patient GetPatientLim(long patNum) {
			if(Facts==null) {
				return Patients.GetLim(patNum);
			}
			Patient? patient=null;
			LedgerL.TrySave(this,() => patient=ApiRows.Get<Patient>(patNum));
			return patient??new Patient { PatNum=patNum,LName="",FName="",MiddleI="",Preferred="" };
		}

		///<summary>payPlan: null when it is gone. False: it cannot be read, which is said.</summary>
		private bool TryGetPayPlan(long payPlanNum,out PayPlan? payPlan) {
			if(Facts==null) {
				payPlan=PayPlans.GetOne(payPlanNum);
				return true;
			}
			PayPlan? payPlanRead=null;
			bool isRead=LedgerL.TrySave(this,() => payPlanRead=Facts.GetPayPlan(payPlanNum));
			payPlan=payPlanRead;
			return isRead;
		}

		///<summary>Null when they cannot be read, which is said: that is not none.</summary>
		private List<PayPlan>? GetPayPlansForProduction() {
			List<PayPlan>? listPayPlans=null;
			LedgerL.TrySave(this,() => listPayPlans=Facts!.GetPayPlansForProduction(_procedure?.ProcNum??0,_adjustment?.AdjNum??0,_procedure?.PatNum??_adjustment?.PatNum??0));
			return listPayPlans;
		}

		///<summary>Null when they cannot be read, which is said: that is not none.</summary>
		private List<PayPlanCharge>? GetChargesDue(PayPlan payPlan) {
			if(Facts==null) {
				return PayPlanCharges.GetDueForPayPlan(payPlan,payPlan.Guarantor);
			}
			List<PayPlanCharge>? listPayPlanCharges=null;
			LedgerL.TrySave(this,() => listPayPlanCharges=Facts.GetChargesDue(payPlan));
			return listPayPlanCharges;
		}

		///<summary>Null when the plans cannot be read, which is said.</summary>
		private PaySplitPayPlanAttach.AttachOptions? GetAttachOptions(long patNum) {
			List<long> listPatNumsFamily=_family.ListPats.Select(x => x.PatNum).ToList();
			if(Facts==null) {
				return PaySplitPayPlanAttach.GetOptions(patNum,checkPatOtherFam.Checked,listPatNumsFamily,PaySplitCur.UnearnedType,_procedure,_adjustment?.AdjNum??0);
			}
			PaySplitPayPlanAttach.AttachContext attachContext=new PaySplitPayPlanAttach.AttachContext { PatNum=patNum,IsOtherFamily=checkPatOtherFam.Checked,ListFamilyPatNums=listPatNumsFamily,
				UnearnedType=PaySplitCur.UnearnedType,Procedure=_procedure,AdjNum=_adjustment?.AdjNum??0 };
			if(!LedgerL.TrySave(this,() => {
				attachContext.ListPayPlansForPat=patNum>0 ? Facts.GetPayPlansOfPatient(patNum) : new List<PayPlan>();
				attachContext.ListPayPlansForProduction=Facts.GetPayPlansForProduction(_procedure?.ProcNum??0,attachContext.AdjNum,_procedure?.PatNum??_adjustment?.PatNum??0);
			}))
			{
				return null;
			}
			return PaySplitPayPlanAttach.GetOptions(attachContext);
		}
	}
}
