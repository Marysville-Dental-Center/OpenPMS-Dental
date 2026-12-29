// READS-L1 (docs/port-notes/READS-L1.md, "A postcard mailing"): one mailing that the server prices and orders, in parts of at most 50,000 patients. An order is a purchase: each part is ordered once,
// also when an answer is lost, and nothing goes on after one whose outcome isn't known.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.ProgramLinks {
	public enum PostcardOutcome {
		///<summary>Nothing was bought, or not yet.</summary>
		NotPlaced,
		///<summary>The vendor has it.</summary>
		Placed,
		///<summary>The server is still at it.</summary>
		Sending,
		///<summary>The vendor gave no clear answer. The server looks for it; a person can settle it (PostcardOrderQuestion).</summary>
		InDoubt,
		///<summary>The server gave no answer. The same order sent again finds out, and is never a second one.</summary>
		NoAnswer,
	}

	///<summary>What Order came to.</summary>
	public enum PostcardOrdered {
		///<summary>Every part is with the vendor.</summary>
		All,
		///<summary>It stopped at a part: PostcardMailing.Stopped.</summary>
		Stopped,
		///<summary>Another order of this clinic is in doubt, and may be the same mailing: the user is asked, and the same call goes again with isOtherInDoubt.</summary>
		AskOtherInDoubt,
	}

	///<summary>Patients who are priced and ordered together.</summary>
	public sealed class PostcardPart {
		public List<long> PatNums { get; }
		///<summary>Null until it is priced, and again when the price no longer holds.</summary>
		public PostcardEstimate? Estimate { get; internal set; }
		public PostcardOutcome Outcome { get; internal set; }
		///<summary>What became of the order; null until the server said it.</summary>
		public PostcardOrder? Order { get; internal set; }
		///<summary>What staff read when it stopped here.</summary>
		public string Message { get; internal set; }="";

		internal PostcardPart(List<long> listPatNums) {
			PatNums=listPatNums;
		}
	}

	public sealed class PostcardMailing {
		///<summary>The most patients of one request.</summary>
		public const int MaxPatients=50000;
		///<summary>A price is not used in its last minutes: the user still reads and confirms it.</summary>
		private static readonly TimeSpan _timeToConfirm=TimeSpan.FromMinutes(5);
		public long ClinicNum { get; }
		public long DesignID { get; }
		public string MailClass { get; }
		public DateTime MailDate { get; }
		public bool IsOneCardPerHousehold { get; }
		public IReadOnlyList<PostcardPart> Parts { get; }
		private bool _isOtherInDoubt;

		///<summary>listParts: of Split.</summary>
		public PostcardMailing(long clinicNum,long designID,string mailClass,DateTime mailDate,bool isOneCardPerHousehold,List<List<long>> listParts) {
			ClinicNum=clinicNum;
			DesignID=designID;
			MailClass=mailClass;
			MailDate=mailDate.Date;
			IsOneCardPerHousehold=isOneCardPerHousehold;
			Parts=listParts.Select(x => new PostcardPart(x)).ToList();
		}

		///<summary>The patients in parts that one request takes, each patient once. With one card for each household, a household is in one part: else it got a card of each.</summary>
		public static List<List<long>> Split(List<PatientInfo> listPatientInfos,bool isOneCardPerHousehold,int maxPatients=MaxPatients) {
			List<List<long>> listGroups=listPatientInfos.GroupBy(x => x.PatNum).Select(x => x.First())
				.GroupBy(x => isOneCardPerHousehold && AdvertisingPostcards.HasCompleteAddress(x) ? AdvertisingPostcards.GetHouseholdKey(x) : "\n"+x.PatNum.ToString(CultureInfo.InvariantCulture))
				.Select(x => x.Select(y => y.PatNum).ToList()).ToList();
			List<List<long>> listParts=new List<List<long>>();
			foreach(List<long> listGroup in listGroups) {
				if(listParts.Count==0 || listParts[listParts.Count-1].Count+listGroup.Count>maxPatients) {
					listParts.Add(new List<long>());
				}
				listParts[listParts.Count-1].AddRange(listGroup);
			}
			return listParts;
		}

		///<summary>Whether it is the same mailing, so that its price and what became of its orders still count.</summary>
		public bool IsSame(PostcardMailing postcardMailing) {
			return ClinicNum==postcardMailing.ClinicNum && DesignID==postcardMailing.DesignID && MailClass==postcardMailing.MailClass && MailDate==postcardMailing.MailDate
				&& IsOneCardPerHousehold==postcardMailing.IsOneCardPerHousehold && Parts.Count==postcardMailing.Parts.Count
				&& Parts.Zip(postcardMailing.Parts,(x,y) => x.PatNums.SequenceEqual(y.PatNums)).All(x => x);
		}

		#region The price
		///<summary>A part that may be with the vendor, or on its way, is not priced again: its order is asked for again, not another one.</summary>
		private static bool IsToOrder(PostcardPart postcardPart) {
			return postcardPart.Outcome==PostcardOutcome.NotPlaced;
		}

		///<summary>Whether every part that is still to be ordered has a price that will hold until the user has confirmed it.</summary>
		public bool HasEstimate(DateTimeOffset dateTimeNow) {
			return Parts.All(x => !IsToOrder(x) || IsPriced(x,dateTimeNow));
		}

		private static bool IsPriced(PostcardPart postcardPart,DateTimeOffset dateTimeNow) {
			return postcardPart.Estimate!=null && postcardPart.Estimate.ExpiresAt-_timeToConfirm>dateTimeNow;
		}

		///<summary>Gets the vendor's price for what is still to be ordered. Buys nothing. isAnew: also where there is one. Throws PostcardManiaException.</summary>
		public void GetEstimate(DateTimeOffset dateTimeNow,bool isAnew=false) {
			foreach(PostcardPart postcardPart in Parts.Where(x => IsToOrder(x) && (isAnew || !IsPriced(x,dateTimeNow)))) {
				ODCancellation.ThrowIfCancellationRequested();
				postcardPart.Estimate=PostcardCalls.InWords(() => SetupListCalls.Send<PostcardEstimate>(new ApiCall(ApiOperations.EstimatePostcards) { Timeout=PostcardCalls.TimeoutOrder,
					Body=new EstimatePostcardsRequest { ClinicNum=ClinicNum,DesignID=DesignID,MailClass=MailClass,MailDate=DateOnly.FromDateTime(MailDate),IsOneCardPerHousehold=IsOneCardPerHousehold,
						PatNums=postcardPart.PatNums } }).Value!);
			}
		}

		///<summary>The parts that are not with the vendor yet, for the question before they are ordered.</summary>
		public List<PostcardPart> GetPartsOpen() {
			return Parts.Where(x => x.Outcome!=PostcardOutcome.Placed).ToList();
		}

		public decimal GetTotal() {
			return GetPartsOpen().Sum(x => x.Estimate?.EstimatedTotal??0);
		}

		public int CountRecipients() {
			return GetPartsOpen().Sum(x => x.Estimate?.Recipients.Recipients??0);
		}

		public List<PostcardEstimateLineItemsItem> GetLineItems() {
			return GetPartsOpen().SelectMany(x => x.Estimate?.LineItems??new List<PostcardEstimateLineItemsItem>()).ToList();
		}

		///<summary>Nothing is printed or mailed, by what the estimates say; false as long as one of them is not of a test account.</summary>
		public bool IsSandbox() {
			return GetPartsOpen().All(x => x.Estimate?.Environment==PostcardMania.PostcardManiaProgram.EnvironmentSandbox);
		}
		#endregion The price

		#region The order
		///<summary>The part at which it stopped; null when it did not.</summary>
		public PostcardPart? Stopped { get; private set; }

		///<summary>Whether a part may have been ordered without the server's word for it: then only the same mailing sent again finds out.</summary>
		public bool IsNoAnswer() {
			return Parts.Any(x => x.Outcome==PostcardOutcome.NoAnswer);
		}

		///<summary>Buys what is not with the vendor yet, one part after the other. Each has a price (HasEstimate). A part that was sent before is the same request again: the server answers what became of
		///it. isOtherInDoubt: the user has said that this one is to be ordered though another one is in doubt. Shows nothing and throws nothing of the API's: for a thread beside the window's.</summary>
		public PostcardOrdered Order(bool isOtherInDoubt=false) {
			_isOtherInDoubt|=isOtherInDoubt;
			Stopped=null;
			foreach(PostcardPart postcardPart in GetPartsOpen()) {
				if(postcardPart.Estimate==null) {
					throw new InvalidOperationException("A part of a mailing has no price.");
				}
				try {
					OrderPostcardsRequest orderPostcardsRequest=new OrderPostcardsRequest { EstimateID=postcardPart.Estimate.EstimateID };
					if(_isOtherInDoubt) {
						orderPostcardsRequest.Confirm=new List<string> { PostcardCalls.ReasonOrderInDoubt };
					}
					Set(postcardPart,PostcardCalls.Area.Save<PostcardOrder>(postcardPart,ApiOperations.OrderPostcards,orderPostcardsRequest,timeout:PostcardCalls.TimeoutOrder).Value!);
				}
				catch(ApiException ex) when(ex.Code==SetupListCalls.CodeConfirmRequired && ex.ConfirmReason==PostcardCalls.ReasonOrderInDoubt && !_isOtherInDoubt) {
					return PostcardOrdered.AskOtherInDoubt;
				}
				catch(ApiException ex) {
					Set(postcardPart,ex);
				}
				if(postcardPart.Outcome!=PostcardOutcome.Placed) {
					Stopped=postcardPart;
					return PostcardOrdered.Stopped;
				}
			}
			return PostcardOrdered.All;
		}

		///<summary>What became of an order meanwhile, when it is one of this mailing's.</summary>
		public void Take(PostcardOrder postcardOrder) {
			PostcardPart? postcardPart=Parts.FirstOrDefault(x => x.Order?.PostcardOrderNum==postcardOrder.PostcardOrderNum);
			if(postcardPart!=null) {
				Set(postcardPart,postcardOrder);
			}
		}

		private static void Set(PostcardPart postcardPart,ApiException apiException) {
			if(PostcardCalls.IsMaybeDone(apiException)) {
				postcardPart.Outcome=PostcardOutcome.NoAnswer;
				postcardPart.Message=apiException.Message+"\r\n\r\n"+PostcardCalls.G("It is not known whether the order reached the vendor. Press Place order again: it is never ordered twice.");
				return;
			}
			postcardPart.Outcome=PostcardOutcome.NotPlaced;
			postcardPart.Message=PostcardCalls.GetText(apiException);
			if(apiException.Code==PostcardCalls.CodeEstimateEnded || apiException.Code==PostcardCalls.CodeMailingChanged) {
				postcardPart.Estimate=null;
			}
		}

		private static void Set(PostcardPart postcardPart,PostcardOrder postcardOrder) {
			postcardPart.Order=postcardOrder;
			postcardPart.Outcome=PostcardOrders.GetOutcome(postcardOrder.State);
			postcardPart.Message=PostcardOrders.GetText(postcardOrder);
			if(postcardPart.Outcome==PostcardOutcome.NotPlaced) {
				postcardPart.Estimate=null;//an estimate buys once
			}
		}
		#endregion The order
	}

	public static class PostcardOrders {
		///<summary>What a state means; one that is not known is treated as in doubt, never as not placed.</summary>
		public static PostcardOutcome GetOutcome(string state) {
			switch(state) {
				case PostcardCalls.StatePlaced:
					return PostcardOutcome.Placed;
				case PostcardCalls.StateRefused:
					return PostcardOutcome.NotPlaced;
				case PostcardCalls.StateSending:
					return PostcardOutcome.Sending;
				default:
					return PostcardOutcome.InDoubt;
			}
		}

		///<summary>The word for the grid's column Status.</summary>
		public static string GetStatus(PostcardOrder postcardOrder) {
			switch(GetOutcome(postcardOrder.State)) {
				case PostcardOutcome.Placed:
					return PostcardCalls.G("Placed");
				case PostcardOutcome.NotPlaced:
					return PostcardCalls.G("Not placed");
				case PostcardOutcome.Sending:
					return PostcardCalls.G("Being sent");
				default:
					return PostcardCalls.G("Not known");
			}
		}

		///<summary>What became of it, for staff.</summary>
		public static string GetText(PostcardOrder postcardOrder) {
			switch(GetOutcome(postcardOrder.State)) {
				case PostcardOutcome.Placed:
					string text=PostcardCalls.G("Placed")+": "+PostcardCalls.G("order")+" "+(postcardOrder.OrderID?.ToString(CultureInfo.CurrentCulture)??"?");
					if(postcardOrder.BatchID!=null) {
						text+=", "+PostcardCalls.G("batch")+" "+postcardOrder.BatchID.Value.ToString(CultureInfo.CurrentCulture);
					}
					return text+", "+postcardOrder.Recipients.ToString(CultureInfo.CurrentCulture)+" "+PostcardCalls.G("recipients");
				case PostcardOutcome.NotPlaced:
					string message=ApiTransport.CleanText(postcardOrder.Message,1000);
					return PostcardCalls.G("The postcard service did not take the order. Nothing was bought.")+(message=="" ? "" : "\r\n"+message);
				case PostcardOutcome.Sending:
					return PostcardCalls.G("Open PMS is still sending this order. Don't order this mailing again. Click Refresh under Recent Orders in a few minutes.");
				default:
					return PostcardCalls.G("The postcard service gave no clear answer: the order may have been placed. Don't order this mailing again. Open PMS goes on looking for it. "
						+"It is under Recent Orders until it is found or you settle it there.");
			}
		}
	}

	///<summary>"Does the vendor have this order?" The server has looked already and did not find it; a person looks in the vendor's portal and says.</summary>
	public sealed class PostcardOrderQuestion:Ledger.LedgerQuestion {
		private readonly PostcardOrder _postcardOrder;
		private readonly Action<Action> _actionRun;
		///<summary>What the server says after an answer; null until then.</summary>
		public PostcardOrder? Answered { get; private set; }

		///<summary>actionRun: runs a call beside the window's thread and throws what it throws.</summary>
		public PostcardOrderQuestion(PostcardOrder postcardOrder,Action<Action> actionRun) {
			_postcardOrder=postcardOrder;
			_actionRun=actionRun;
		}

		private static string G(string text) {
			return PostcardCalls.G(text);
		}

		public override string GetTitle() {
			return G("Postcard Order Not Known");
		}

		public override string GetQuestion() {
			return G("Does the vendor have this order?");
		}

		public override List<(string label,string text)> GetFacts() {
			return new List<(string label,string text)> {
				(G("Mailing"),_postcardOrder.Recipients.ToString(CultureInfo.CurrentCulture)+" "+G("recipients")+", "+G("design")+" "+_postcardOrder.DesignID.ToString(CultureInfo.CurrentCulture)+", "
					+_postcardOrder.EstimatedTotal.ToString("c",CultureInfo.CurrentCulture)),
				(G("Mail date"),_postcardOrder.MailDate.ToDateTime(TimeOnly.MinValue).ToShortDateString()),
				(G("Sent"),PracticeClock.FromApi(_postcardOrder.StartedAt).ToString("g",CultureInfo.CurrentCulture)+". "+G("No clear answer came.")),
				(G("Reference"),_postcardOrder.Reference),
				(G("Found there"),G("Open PMS looked just now and did not find it. Look in the vendor's portal yourself.")),
			};
		}

		public override Ledger.CardSettleAnswer GetAnswer1() {
			return new Ledger.CardSettleAnswer(G("It isn't there."),G("Nothing was bought. The mailing can be ordered anew."));
		}

		public override Ledger.CardSettleAnswer? GetAnswer2() {
			return new Ledger.CardSettleAnswer(G("Send it again."),G("Only if the vendor still doesn't have it, and under the same reference."));
		}

		public override string GetAskAgain() {
			return G("This places a paid order with the vendor.")+"\r\n\r\n"+G("Estimated total")+": "+_postcardOrder.EstimatedTotal.ToString("c",CultureInfo.CurrentCulture)+"\r\n\r\n"+G("Place the order?");
		}

		public override bool IsWindowFitted => true;

		public override string GetNotSure() {
			return G("It is there, or you aren't sure? Close this window: Open PMS goes on looking, which buys nothing.");
		}

		public override void SendAnswer1(string transactionID,decimal? amount,long payNum,Func<ApiQuestion,string?>? funcAsk) {
			Send(PostcardCalls.OutcomeNotPlaced);
		}

		public override void SendAnswer2() {
			Send(PostcardCalls.OutcomeSendAgain);
		}

		///<summary>A refusal is said, and the question stays.</summary>
		private void Send(string outcome) {
			Next=null;
			try {
				_actionRun(() => Answered=PostcardCalls.Resolve(this,_postcardOrder.PostcardOrderNum,outcome));
			}
			catch(PostcardMania.PostcardManiaException ex) {
				Said=ex.Message;
				Next=this;
				return;
			}
			if(Answered==null) {
				Said=G("This order is no longer in doubt. Look under Recent Orders.");
				return;
			}
			Said=outcome==PostcardCalls.OutcomeNotPlaced ? "" : PostcardOrders.GetText(Answered);
		}
	}
}
