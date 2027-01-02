// PLAN-RECKON (docs/specs/payment-plans-reckoning.md, section 3): Edit Payment and the payment plans, where the server works them out (PayPlanReckoning). What is left of a plan with the splits on the screen is asked when a split
// is done; until the answer is there the old figures stand greyed, and an answer for an earlier state is thrown away. One question when the payment puts more on a dynamic plan than it has charged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public partial class FormPayment {
		///<summary>The splits on plans that _loadData.ListPlanStandings are for; "" for none.</summary>
		private string _keyPlansShown="";
		///<summary>Those that were asked for last.</summary>
		private string _keyPlansAsked="";
		private bool _isPlansFailed;
		///<summary>What becomes of what this payment puts too much on each plan, for the save.</summary>
		private Dictionary<long,bool> _dictPlanOverpayments=new Dictionary<long,bool>();

		private bool Plans_IsServed() {
			return _apiDialog!=null && PayPlanReckoning.IsServed();
		}

		///<summary>The same for the same splits, whatever their order.</summary>
		private string Plans_GetKey() {
			return string.Join(";",_listPaySplits.Where(x => x.PayPlanNum>0).Select(x => string.Join(",",new[] { x.PayPlanNum,x.PatNum,x.ProvNum,x.ClinicNum,x.ProcNum,x.AdjNum,x.UnearnedType,x.SplitNum }
				.Select(y => y.ToString(CultureInfo.InvariantCulture)))+","+((decimal)x.SplitAmt).ToString("0.00",CultureInfo.InvariantCulture)).OrderBy(x => x,StringComparer.Ordinal));
		}

		///<summary>After the charges were filled: asks for what is left when the splits on plans are others than those that the figures are for.</summary>
		private void Plans_Ask() {
			if(!Plans_IsServed()) {
				return;
			}
			string key=Plans_GetKey();
			if(key==_keyPlansShown) {
				_keyPlansAsked=key;//an answer that is still on its way is for another state
				Plans_Show(isCurrent:true);
				return;
			}
			if(key=="") {//none is on a plan any more: the account's own figures are without this payment
				Plans_Take(key,null);
				return;
			}
			Plans_Show(isCurrent:false);
			if(key==_keyPlansAsked && !_isPlansFailed) {
				return;//on its way
			}
			_keyPlansAsked=key;
			_isPlansFailed=false;
			Plans_ReadAsync(key,Plans_MakeCopy());
		}

		private async void Plans_ReadAsync(string key,PaymentToSave paymentToSave) {
			try {
				(List<PayPlanStandingShown>? listStandings,string textFailed)=await LedgerL.TryReadAsync(() => PaymentSaves.PreviewPlans(paymentToSave));
				if(IsDisposed || DialogResult!=DialogResult.None || key!=_keyPlansAsked) {
					return;//closed, or changed since
				}
				if(listStandings==null) {
					_isPlansFailed=true;
					Plans_Show(isCurrent:false);
					return;
				}
				Plans_Take(key,listStandings);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//nobody waits for this one: without it the program would end
				OpenPmsDentalBusiness.Api.ApiLog.Write("PLAN-RECKON: the plans of a payment could not be shown: "+ex.GetType().Name);
			}
		}

		///<summary>The splits as they are now: the window goes on working with its own while the server works it out.</summary>
		private PaymentToSave Plans_MakeCopy() {
			PaymentToSave paymentToSave=MakePaymentToSave(-1);
			return new PaymentToSave(_payment.Clone(),paymentToSave.PaymentOld,_listPaySplits.ConvertAll(x => x.Copy()),paymentToSave.ListPaySplitsOld) { FuncIsEditAnyway=paymentToSave.FuncIsEditAnyway };
		}

		private void Plans_Take(string key,List<PayPlanStandingShown>? listStandings) {
			_keyPlansShown=key;
			_keyPlansAsked=key;
			_isPlansFailed=false;
			_loadData.ListPlanStandings=listStandings;
			Reads_Redraw();
		}

		///<summary>The plans' charges greyed while their figures are from before the last change. The list's title says when they could not be worked out.</summary>
		private void Plans_Show(bool isCurrent) {
			HashSet<long> hashSetPayPlanNums=isCurrent ? new HashSet<long>() : _listPaySplits.Where(x => x.PayPlanNum>0).Select(x => x.PayPlanNum)
				.Concat((_loadData.ListPlanStandings??new List<PayPlanStandingShown>()).Select(x => x.PayPlanNum)).ToHashSet();
			foreach(GridRow gridRow in gridCharges.ListGridRows) {
				List<AccountEntry> listAccountEntries=gridRow.Tag as List<AccountEntry>??(gridRow.Tag is AccountEntry accountEntry ? new List<AccountEntry> { accountEntry } : new List<AccountEntry>());
				if(listAccountEntries.Exists(x => x is FauxAccountEntry && hashSetPayPlanNums.Contains(x.PayPlanNum))) {
					gridRow.ColorText=UiTheme.TextSecondary;
				}
			}
			gridCharges.Title=Lan.g(this,"Outstanding Charges")+(!isCurrent && _isPlansFailed ? " - "+Lan.g(this,"payment plans not worked out again") : "");
			gridCharges.Invalidate();
		}

		///<summary>Before the window makes splits by itself: they go by what is left now. When that cannot be worked out, by what is shown, which is said.</summary>
		private void Plans_ReadNow() {
			if(!Plans_IsServed() || Plans_GetKey()==_keyPlansShown) {
				return;
			}
			List<PayPlanStandingShown>? listStandings=null;
			PaymentToSave paymentToSave=Plans_MakeCopy();
			try {
				listStandings=Plans_GetKey()=="" ? null : PaymentSaves.PreviewPlans(paymentToSave);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("PLAN-RECKON: the plans of a payment were not worked out: "+ex.ToLogLine());
				MsgBox.Show(this,PayPlanStandingWords.TextNotCurrent);
				return;
			}
			_keyPlansShown=Plans_GetKey();
			_keyPlansAsked=_keyPlansShown;
			_isPlansFailed=false;
			_loadData.ListPlanStandings=listStandings;
		}

		///<summary>Asks what should happen with what the payment puts on dynamic plans above what they have charged: once, for all of them, also without interest. False: back to the payment. When it can't be looked up the server
		///asks at the save.</summary>
		private bool Plans_AskAbove(PaymentToSave paymentToSave,out Dictionary<long,bool> dictAnswers) {
			dictAnswers=new Dictionary<long,bool>();
			if(!paymentToSave.ListPaySplits.Exists(x => x.PayPlanNum>0)) {
				return true;
			}
			List<PayPlanStandingShown> listAbove;
			try {
				Cursor=Cursors.WaitCursor;
				listAbove=PaymentSaves.PreviewPlans(paymentToSave).FindAll(x => x.AboveCharged>0);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("PLAN-RECKON: whether a payment is above its plans' charges was not looked up: "+ex.ToLogLine());
				return true;
			}
			finally {
				Cursor=Cursors.Default;
			}
			return listAbove.Count==0 || PayPlanL.TryAskAbove(this,listAbove,x => _loadData.ListValidPayPlans.Find(y => y.PayPlanNum==x)?.PayPlanDate??DateTime.MinValue,out dictAnswers);
		}
	}
}
