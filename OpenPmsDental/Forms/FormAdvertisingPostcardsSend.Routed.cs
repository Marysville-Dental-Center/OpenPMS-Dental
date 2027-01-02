// READS-L1 (docs/port-notes/READS-L1.md, "A postcard mailing"): the Postcards window when the OpenPMS API makes the calls to the vendor: the same window and buttons, no key on this computer, and the server
// counts the cards, prices and orders them. An order whose outcome isn't known stands under Recent Orders until it is found or settled.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ProgramLinks;
using OpenPmsDentalBusiness.PostcardMania;
using PostcardOrder=OpenPmsDentalBusiness.Api.PostcardOrder;
using PostcardRecipients=OpenPmsDentalBusiness.Api.PostcardRecipients;
using PostcardsState=OpenPmsDentalBusiness.Api.PostcardsState;

namespace OpenPmsDental {
	public partial class FormAdvertisingPostcardsSend {
		///<summary>The server makes the calls. Also when it could not be asked: this computer then asks nobody.</summary>
		private bool _isByServer;
		///<summary>As the server told it; null when it could not be asked.</summary>
		private PostcardsState? _postcardsState;
		///<summary>The patients of the mailing: those selected, without the ones taken out for their address.</summary>
		private List<PatientInfo> _listPatientInfosMailed=new List<PatientInfo>();
		///<summary>What the server counted of them; null when it could not be asked.</summary>
		private PostcardRecipients? _postcardRecipients;
		///<summary>The mailing last priced, with what became of its orders.</summary>
		private PostcardMailing? _postcardMailing;

		private bool IsConfigured() {
			return _isByServer ? _postcardsState?.IsConfigured==true : _account!=null && _account.IsConfigured;
		}

		private bool IsSandbox() {
			return _isByServer ? _postcardsState?.Environment!=PostcardManiaProgram.EnvironmentProduction : _account.IsSandbox;
		}

		private bool IsBaaOnFile() {
			return _isByServer ? _postcardsState?.IsAgreementOnFile==true : PostcardManiaProgram.IsBaaOnFile();
		}

		private int CountRecipients() {
			if(!_isByServer) {
				return _postcardRecipientList.ListRecipients.Count;
			}
			return _listPatientInfosMailed.Count==0 ? 0 : _postcardRecipients?.Recipients??0;
		}

		///<summary>Whether there may be somebody to mail to: also when the server could not count them.</summary>
		private bool HasRecipients() {
			return CountRecipients()>0 || (_isByServer && _postcardRecipients==null && _listPatientInfosMailed.Count>0);
		}

		///<summary>Reads the clinic's account, its designs and recent orders at the server. False when the server doesn't make these calls: the program asks the vendor itself.</summary>
		private bool LoadAccountByServer() {
			if(!PostcardCalls.IsOn()) {
				return false;
			}
			long clinicNum=_clinicNum;
			bool isAllOrders=checkAllOrders.Checked;
			PostcardsState? postcardsState=null;
			List<PcmDesign>? listDesigns=null;
			List<PcmOrder>? listOrders=null;
			bool isNotByServer=false;
			bool isOk=RunVendorCall(Lan.g(this,"Contacting the postcard service")+"...",() => {
				PostcardsState postcardsStateRead=PostcardCalls.GetState(clinicNum);
				if(postcardsStateRead.IsConfigured) {
					listDesigns=PostcardCalls.GetDesigns(clinicNum);
					if(listDesigns==null) {
						isNotByServer=true;
						return;
					}
				}
				postcardsState=postcardsStateRead;
				if(postcardsStateRead.IsConfigured) {
					listOrders=PostcardCalls.GetOrders(clinicNum,isAllOrders);
				}
			});
			if(isOk && isNotByServer) {
				return false;
			}
			_postcardsState=isOk ? postcardsState : ReadState();
			_listDesigns=(isOk ? listDesigns : null)??new List<PcmDesign>();
			_listOrders=(isOk ? listOrders : null)??new List<PcmOrder>();
			return true;
		}

		///<summary>What the server knows without the vendor; null when it doesn't answer.</summary>
		private PostcardsState? ReadState() {
			long clinicNum=_clinicNum;
			PostcardsState? postcardsState=null;
			try {
				ProgressWin progressWin=new ProgressWin { StartingMessage=Lan.g(this,"Contacting the postcard service")+"..." };
				progressWin.ActionMain=() => postcardsState=PostcardCalls.GetState(clinicNum);
				progressWin.ShowDialog();
				return progressWin.IsCancelled ? null : postcardsState;
			}
			catch(PostcardManiaException ex) {//the refusal before it was shown already
				ex.DoNothing();
				return null;
			}
		}

		///<summary>Reads the designs or the recent orders anew, or both. False when the user stopped it or it failed, which was said: then the lists stay as they are.</summary>
		private bool RefreshByServer(bool isDesigns,bool isOrders) {
			long clinicNum=_clinicNum;
			bool isAllOrders=checkAllOrders.Checked;
			PostcardsState? postcardsState=null;
			List<PcmDesign>? listDesigns=null;
			List<PcmOrder>? listOrders=null;
			bool isOk=RunVendorCall(Lan.g(this,"Contacting the postcard service")+"...",() => {
				if(isDesigns) {
					listDesigns=PostcardCalls.GetDesigns(clinicNum)??throw new PostcardManiaException(PostcardManiaErrorKind.Other,PostcardCalls.TextNotByServer);
				}
				if(isOrders) {
					postcardsState=PostcardCalls.GetState(clinicNum);
					listOrders=PostcardCalls.GetOrders(clinicNum,isAllOrders);
				}
			});
			if(!isOk) {
				return false;
			}
			_postcardsState=postcardsState??_postcardsState;
			_listDesigns=listDesigns??_listDesigns;
			_listOrders=listOrders??_listOrders;
			return true;
		}

		///<summary>What stands in place of the test account's notice when there is no account.</summary>
		private string GetNoAccountText() {
			return _isByServer && _postcardsState==null ? Lan.g(this,"The OpenPMS API did not answer. Close this window and open it again.")
				: Lan.g(this,"No API key and secret are set up for this clinic or the default. Use Setup.");
		}

		#region Recipients by the server
		private void RebuildRecipientsByServer(bool isAll) {
			if(isAll) {
				_listPatientInfosMailed=_listPatientInfos;
			}
			_postcardRecipients=null;
			if(_listPatientInfosMailed.Count>0) {
				long clinicNum=_clinicNum;
				bool isOneCardPerHousehold=checkHousehold.Checked;
				List<List<long>> listParts=PostcardMailing.Split(_listPatientInfosMailed,isOneCardPerHousehold);
				PostcardRecipients? postcardRecipients=null;
				if(RunVendorCall(Lan.g(this,"Counting the cards")+"...",() => postcardRecipients=PostcardCalls.GetRecipients(clinicNum,listParts,isOneCardPerHousehold))) {
					_postcardRecipients=postcardRecipients;
				}
			}
			FillRecipientNotes(_postcardRecipients?.OutsideUS??0,_postcardRecipients?.IncompleteAddress??0,_postcardRecipients?.SharedCard??0);
			ClearEstimate();
			UpdateUi();
		}

		private void CheckAddressesByServer() {
			long clinicNum=_clinicNum;
			bool isOneCardPerHousehold=checkHousehold.Checked;
			List<List<long>> listParts=PostcardMailing.Split(_listPatientInfosMailed,isOneCardPerHousehold);
			PostcardVerifyResult? postcardVerifyResult=null;
			List<long> listPatNumsInvalid=new List<long>();
			string text=Lan.g(this,"Checking addresses")+"...";
			if(!RunVendorCall(text,() => postcardVerifyResult=PostcardCalls.CheckAddresses(clinicNum,listParts,isOneCardPerHousehold,out listPatNumsInvalid,
				(countChecked,countAll) => ODEvent.Fire(ODEventType.ProgressBar,text+" "+countChecked+" / "+countAll))))
			{
				return;
			}
			HashSet<long> hashSetInvalid=new HashSet<long>(listPatNumsInvalid);
			List<string> listNames=_listPatientInfosMailed.Where(x => hashSetInvalid.Contains(x.PatNum)).GroupBy(x => x.PatNum).Select(x => x.First().Name).OrderBy(x => x).ToList();
			if(!AskRemoveInvalid(postcardVerifyResult!,listNames)) {
				return;
			}
			_listPatientInfosMailed=_listPatientInfosMailed.Where(x => !hashSetInvalid.Contains(x.PatNum)).ToList();
			RebuildRecipientsByServer(isAll:false);
		}
		#endregion Recipients by the server

		#region Estimate and order by the server
		///<summary>The mailing as the window has it: the one that was priced, when it is still the same, else a new one. Null (after telling the user) if something is missing.</summary>
		private PostcardMailing? GetMailing() {
			if(!IsMailingComplete(HasRecipients())) {
				return null;
			}
			PostcardMailing postcardMailing=new PostcardMailing(_clinicNum,GetSelectedDesign().DesignID,comboMailClass.GetSelected<string>()??PcmMailClass.FirstClass,PIn.Date(textMailDate.Text),
				checkHousehold.Checked,PostcardMailing.Split(_listPatientInfosMailed,checkHousehold.Checked));
			return _postcardMailing!=null && _postcardMailing.IsSame(postcardMailing) ? _postcardMailing : postcardMailing;
		}

		private bool EstimateByServer(PostcardMailing postcardMailing,bool isAnew) {
			if(!IsMailingLeft(postcardMailing) || !RunVendorCall(Lan.g(this,"Getting an estimate")+"...",() => postcardMailing.GetEstimate(DateTimeOffset.Now,isAnew))) {
				return false;
			}
			_postcardMailing=postcardMailing;
			FillEstimate(postcardMailing.GetTotal(),postcardMailing.GetLineItems().Take(3).Select(x => (x.Name,x.Quantity,x.Price,x.LineTotal)));
			return true;
		}

		///<summary>An order without an answer is known to the mailing it was for alone, so the user says whether another one is to take its place.</summary>
		private bool IsMailingLeft(PostcardMailing postcardMailing) {
			if(_postcardMailing==null || _postcardMailing==postcardMailing || !_postcardMailing.IsNoAnswer()) {
				return true;
			}
			return MsgBox.ShowDefaultNo(this,MsgBoxButtons.YesNo,"It is not known whether the last order reached the vendor. Check Recent orders before mailing it again. Go on with another mailing?");
		}

		private void OrderByServer() {
			PostcardMailing? postcardMailing=GetMailing();
			if(postcardMailing==null) {
				return;
			}
			if(!postcardMailing.HasEstimate(DateTimeOffset.Now) && !EstimateByServer(postcardMailing,isAnew:false)) {
				return;
			}
			if(postcardMailing.GetPartsOpen().Any(x => x.Outcome==PostcardOutcome.NotPlaced) && !ConfirmOrder(postcardMailing)) {
				return;//what was sent before was confirmed then
			}
			PostcardOrdered postcardOrdered=PostcardOrdered.AskOtherInDoubt;
			for(bool isOtherInDoubt=false;postcardOrdered==PostcardOrdered.AskOtherInDoubt;isOtherInDoubt=true) {
				if(isOtherInDoubt && !MsgBox.Show(this,MsgBoxButtons.YesNo,"Another postcard order of this clinic may have been placed: the postcard service gave no clear answer to it. It is under Recent Orders. "
					+"This may be the same mailing. Place this order too?"))
				{
					FillGridOrdersFromVendor();
					return;
				}
				if(!RunVendorCall(Lan.g(this,"Placing the order")+"...",() => postcardOrdered=postcardMailing.Order(isOtherInDoubt),isCancelable:false)) {
					_isOutcomeUnknown=postcardMailing.IsNoAnswer();
					return;
				}
			}
			ShowOrdered(postcardMailing,postcardOrdered);
			FillGridOrdersFromVendor();
		}

		private bool ConfirmOrder(PostcardMailing postcardMailing) {
			int countParts=postcardMailing.GetPartsOpen().Count;
			string recipients=postcardMailing.CountRecipients()+(countParts>1 ? " ("+countParts+" "+Lan.g(this,"orders")+")" : "");
			List<string> listNotes=new List<string>();
			if(postcardMailing.Parts.Any(x => x.Outcome==PostcardOutcome.Placed)) {
				listNotes.Add(Lan.g(this,"Part of this mailing was placed before. This is the rest."));
			}
			return AskPlaceOrder(recipients,postcardMailing.GetTotal(),postcardMailing.IsSandbox(),string.Join("\r\n",listNotes));
		}

		private void ShowOrdered(PostcardMailing postcardMailing,PostcardOrdered postcardOrdered) {
			StringBuilder stringBuilder=new StringBuilder();
			foreach(PostcardPart postcardPart in postcardMailing.Parts.Where(x => x.Outcome==PostcardOutcome.Placed)) {
				stringBuilder.AppendLine(postcardPart.Message);
			}
			_isOutcomeUnknown=postcardMailing.IsNoAnswer();
			if(postcardOrdered==PostcardOrdered.All) {
				_postcardMailing=null;//the same one ordered again is another purchase
				stringBuilder.AppendLine();
				stringBuilder.Append(Lan.g(this,"Payment problems, if any, are resolved in the vendor portal."));
				MessageBox.Show(this,stringBuilder.ToString(),Lan.g(this,"Order Placed"));
			}
			else {
				if(stringBuilder.Length>0) {
					stringBuilder.AppendLine();
				}
				stringBuilder.Append(postcardMailing.Stopped?.Message);
				MessageBox.Show(this,stringBuilder.ToString(),Lan.g(this,"Order Not Complete"));
			}
			ClearEstimate();
		}
		#endregion Estimate and order by the server

		#region Orders in doubt
		///<summary>The orders that the server is still sending or looking for, above the vendor's.</summary>
		private void AddRowsOpenOrders() {
			if(!_isByServer || _postcardsState==null) {
				return;
			}
			foreach(PostcardOrder postcardOrder in _postcardsState.OpenOrders) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(postcardOrder.OrderID?.ToString()??"");
				gridRow.Cells.Add(postcardOrder.StartedAt.LocalDateTime.ToShortDateString());
				gridRow.Cells.Add(PostcardOrders.GetStatus(postcardOrder));
				gridRow.Cells.Add(postcardOrder.DesignID.ToString());
				gridRow.Cells.Add(postcardOrder.BatchID?.ToString()??"");
				gridRow.Cells.Add(postcardOrder.Reference);
				gridRow.Tag=postcardOrder;
				gridOrders.ListGridRows.Add(gridRow);
			}
		}

		///<summary>The selected order when a person can settle it; null for any other.</summary>
		private PostcardOrder? GetOrderInDoubt() {
			PostcardOrder? postcardOrder=gridOrders.SelectedTag<PostcardOrder>();
			return postcardOrder!=null && PostcardOrders.GetOutcome(postcardOrder.State)==PostcardOutcome.InDoubt ? postcardOrder : null;
		}

		///<summary>The server looks for it first. Only when the vendor still doesn't show it is a person asked.</summary>
		private void SettleOrder(PostcardOrder postcardOrder) {
			PostcardOrder? postcardOrderNow=null;
			if(!RunVendorCall(Lan.g(this,"Looking for the order")+"...",() => postcardOrderNow=PostcardCalls.Resolve(new object(),postcardOrder.PostcardOrderNum,PostcardCalls.OutcomeLook))) {
				return;
			}
			if(postcardOrderNow!=null && PostcardOrders.GetOutcome(postcardOrderNow.State)==PostcardOutcome.InDoubt) {
				PostcardOrderQuestion postcardOrderQuestion=new PostcardOrderQuestion(postcardOrderNow,RunBesideWindow);
				using FormCardTransactionSettle formCardTransactionSettle=new FormCardTransactionSettle(postcardOrderQuestion);
				formCardTransactionSettle.ShowDialog(this);
				postcardOrderNow=postcardOrderQuestion.Answered??postcardOrderNow;
			}
			else {
				MessageBox.Show(this,postcardOrderNow==null ? Lan.g(this,"This order is no longer in doubt. Look under Recent Orders.") : PostcardOrders.GetText(postcardOrderNow));
			}
			if(postcardOrderNow!=null) {
				_postcardMailing?.Take(postcardOrderNow);
			}
			FillGridOrdersFromVendor();
		}

		///<summary>Throws what the action throws. It can't be cancelled: what is sent would go on.</summary>
		private void RunBesideWindow(Action action) {
			ProgressWin progressWin=new ProgressWin { ShowCancelButton=false,StartingMessage=Lan.g(this,"Contacting the postcard service")+"...",ActionMain=action,
				StopNotAllowedMessage=Lan.g(this,"This can't be stopped: the server goes on with it. Please wait for its answer.") };
			progressWin.ShowDialog();
		}

		private bool CancelOrderByServer(PcmOrder pcmOrder) {
			long clinicNum=_clinicNum;
			PcmOrder? pcmOrderNow=null;
			if(!RunVendorCall(Lan.g(this,"Canceling the order")+"...",() => pcmOrderNow=PostcardCalls.CancelOrder(clinicNum,pcmOrder),isCancelable:false)) {
				return false;
			}
			if(!string.Equals(pcmOrderNow!.Status,"Canceled",StringComparison.OrdinalIgnoreCase)) {
				MessageBox.Show(this,Lan.g(this,"The order is not canceled. The postcard service says:")+" "+(pcmOrderNow.Status??"?"));
			}
			return true;
		}
		#endregion Orders in doubt
	}
}
