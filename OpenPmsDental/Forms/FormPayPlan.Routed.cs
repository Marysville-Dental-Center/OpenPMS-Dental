// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.15 and 4.19): the window of insurance payment plans and older patient plans through the OpenPMS API: one save of the plan with every charge it has, its new
// adjustments and, for Close Plan, its closing. Print and Sign & Print save first, as before; a new plan that is then cancelled is deleted again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public partial class FormPayPlan {
		///<summary>The family is with the collection agency, and staff agreed that the plan suspends that.</summary>
		public bool IsSuspendConfirmed;
		///<summary>The plan's number once it is stored, 0 until then.</summary>
		public long PayPlanNumSaved => _payPlan.PayPlanNum;
		///<summary>The plan's charges as they are stored.</summary>
		private List<PayPlanCharge> _listPayPlanChargesStored=new List<PayPlanCharge>();
		///<summary>The schedule was made anew, recalculated or cleared since the last save: charges with payments may go.</summary>
		private bool _isNewSchedule;
		private readonly List<string> _listAnswered=new List<string>();

		private bool SaveRouted(bool isClosing) {
			_isCancelUnanswered=false;
			bool isNew=_payPlan.PayPlanNum==0;
			PayPlanToSave payPlanToSave=new PayPlanToSave(_payPlan,isNew ? null : _payPlanOld) {
				ListCharges=_listPayPlanCharges,
				ListChargesOld=_listPayPlanChargesStored,
				ProvNum=comboProv.GetSelectedProvNum(),
				ClinicNum=comboClinic.GetClinicNumToStore(0),//one clinic for every charge: with nothing selected, none
				ListAdjustments=_listAdjustments,
				IsNewSchedule=_isNewSchedule,
				IsClosing=isClosing,
				ETagShown=_eTagShown
			};
			payPlanToSave.ListAnswered.AddRange(_listAnswered);
			_listAnswered.Clear();
			if(isNew && IsSuspendConfirmed) {
				payPlanToSave.ListAnswered.Add(PayPlanSaves.CodeCollectionsSuspended);
			}
			PayPlanStored? payPlanStored=null;
			if(!LedgerL.TrySave(this,() => payPlanStored=PayPlanSaves.SaveStatic(payPlanToSave,LedgerL.Ask)) || payPlanStored==null) {
				return false;
			}
			_payPlanOld=_payPlan.Copy();
			_listPayPlanCharges=payPlanStored.ListCharges;
			_listPayPlanChargesStored=_listPayPlanCharges.Select(x => x.Copy()).ToList();
			_listAdjustments.Clear();
			_listLogs.Clear();
			_isNewSchedule=false;
			_eTagShown="";//the version after this save is read when the next one needs it
			ShowChargesOfSave();
			return true;
		}

		///<summary>When the window stays open (Print, Sign and Print), its rows are the charges that the next save sends, not those of before: a change to one of those would be lost.</summary>
		private void ShowChargesOfSave() {
			string amount=textAmount.Text;
			string dateFirstPay=textDateFirstPay.Text;
			FillCharges();
			textAmount.Text=amount;
			textDateFirstPay.Text=dateFirstPay;
		}

		///<summary>The window closes without a save. A new plan that was stored to be printed or signed goes, with its adjustments. False to stay open.</summary>
		private bool CloseRouted() {
			bool isUnfinished=LedgerCalls.IsUnfinished(_payPlan);
			//After a delete without an answer the question about the last save would say to press Save, which stores the plan that is to go.
			if((!_isCancelUnanswered || PatientNoteL.IsLogOffForced) && !LedgerL.IsCloseConfirmed(this,isUnfinished,_patient?.GetNameLF()??"")) {
				return false;
			}
			if(isUnfinished && PatientNoteL.IsLogOffForced) {
				return true;//nobody was asked: what may be there stays, and its user is told
			}
			return !IsNew || _payPlan.PayPlanNum==0 || DeleteCancelled();
		}

		///<summary>The delete of a new plan that is cancelled got no answer, and nothing was saved since.</summary>
		private bool _isCancelUnanswered;

		///<summary>The new plan that Sign and Print has stored. Without an answer, or refused, it stays on the account, and the user says whether the window closes: before, nobody could leave it while the server
		///was away.</summary>
		private bool DeleteCancelled() {
			try {
				PayPlanSaves.Delete(_payPlan,_payPlanOld,isCanceled:true);
				return true;
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				_isCancelUnanswered=ex.IsMaybeDone;
				string stays=ex.IsMaybeDone ? Lan.g(this,"It may still be on the account. Look there before you enter it again.") : Lan.g(this,"It stays on the account until somebody deletes it there.");
				string text=(ex.IsMaybeDone ? Lan.g(this,"This new payment plan was stored when it was printed, and it is not known whether it was deleted now:")
					: Lan.g(this,"This new payment plan was stored when it was printed, and it was not deleted now:"))+"\r\n"+LedgerCalls.GetUserText(ex)+"\r\n\r\n"+stays;
				return LedgerL.AskClose(this,text+" "+Lan.g(this,"Close the window all the same?"),_patient?.GetNameLF()??"",text);
			}
		}
	}
}
