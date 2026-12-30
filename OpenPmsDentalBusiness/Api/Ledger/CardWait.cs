// The card windows (docs/specs/api-card-windows.md): a card transaction that the server runs and a window waits for: at a terminal, or on the card company's page. It is watched beside the window, also
// behind a message and while the computer is locked, because the server takes a window that is silent for one that is gone. The window leaves it before it closes, and goes by the answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using CodeBase;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.Ledger {
	///<summary>How a window stops waiting: LeaveCardTransactionRequest.How.</summary>
	public enum CardLeave {
		///<summary>A terminal, or any other call.</summary>
		StoppedWaiting,
		///<summary>The program's own window showed the page and closed it.</summary>
		Closed,
		///<summary>The page never appeared.</summary>
		NotShown,
		///<summary>The page is open in the computer's browser, which the program can't close.</summary>
		InBrowser,
	}

	public sealed class CardWait:IDisposable {
		public const string Feature="CardWaitsByServer";
		public const string CodeTerminalBusy="terminal_busy";
		public const string CodeTerminalClear="terminal_clear";
		public const string CodePageMayBePaid="page_may_be_paid";
		private static readonly string[] _arrayOperationIds={ ApiOperations.RunCardTransaction.OperationId,ApiOperations.GetCardTransaction.OperationId,ApiOperations.LeaveCardTransaction.OperationId };
		private static readonly TimeSpan _timeSpanBetween=TimeSpan.FromSeconds(2);
		///<summary>After the time that the terminal or the page has.</summary>
		private static readonly TimeSpan _timeSpanAfterEnd=TimeSpan.FromMinutes(2);
		///<summary>Where the answer has no such time: after the run. The server ends one within three minutes; writing the payment has no latest time.</summary>
		private static readonly TimeSpan _timeSpanWait=TimeSpan.FromMinutes(4);
		///<summary>Tests only: decides IsOffered instead of the capabilities.</summary>
		public static Func<bool>? FuncIsOfferedOverride { get; set; }

		private readonly TimeProvider _timeProvider;
		private readonly Func<TimeSpan,CancellationToken,System.Threading.Tasks.Task> _funcDelay;
		private readonly CancellationTokenSource _cancellationTokenSource=new CancellationTokenSource();
		private CancellationTokenSource? _cancellationTokenSourceWatch;
		private readonly object _lock=new object();
		private DateTimeOffset _dateTimeRun;
		private CardTransaction? _cardTransaction;
		private bool _isVoid;
		private bool _isAbandoned;

		public CardRun Run { get; }
		///<summary>The page of the answer of the run, null for none. Its address is neither kept nor logged.</summary>
		public CardTransactionPage? Page { get; private set; }
		///<summary>As the server had it last; null before the run.</summary>
		public CardTransaction? Current {
			get {
				lock(_lock) {
					return _cardTransaction;
				}
			}
		}
		///<summary>The window left it while it was not at its end: from then on it is the server's, and the window saves no payment for it.</summary>
		public bool IsLeft { get; private set; }

		///<summary>funcDelay: tests only, in place of waiting.</summary>
		public CardWait(CardRun cardRun,TimeProvider timeProvider,Func<TimeSpan,CancellationToken,System.Threading.Tasks.Task>? funcDelay=null) {
			Run=cardRun;
			_timeProvider=timeProvider;
			_funcDelay=funcDelay??((x,cancellationToken) => System.Threading.Tasks.Task.Delay(x,timeProvider,cancellationToken));
		}

		///<summary>Whether the server may run what a window waits for. Which transactions it does run is in RunBy of each start.</summary>
		public static bool IsOffered() {
			if(FuncIsOfferedOverride!=null) {
				return FuncIsOfferedOverride();
			}
			if(!CardServerCalls.IsOffered()) {
				return false;
			}
			SystemCapabilities? systemCapabilities=ApiConnection.GetCapabilities();
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,CardServerCalls.ResourcePath,Feature) && ApiRouting.IsServed(systemCapabilities,_arrayOperationIds);
		}

		#region Run and watch
		///<summary>Has the server run it. Blocks until the terminal has it or the page is made. funcAsk: the questions terminal_clear and page_may_be_paid. returnUrl: "" for the clinic's own. Throws
		///ApiException when it was refused: nothing was sent then (IsMaybeDone: nobody knows, and it is watched all the same).</summary>
		public CardTransaction Start(Func<ApiQuestion,string?>? funcAsk,string returnUrl="") {
			JsonObject body=new JsonObject();
			if(returnUrl!="") {
				body["ReturnUrl"]=returnUrl;
			}
			_dateTimeRun=_timeProvider.GetUtcNow();
			//The same call again answers what is on record, with the page while that is open: an answer that didn't come is asked for again.
			CardTransaction cardTransaction=LedgerCalls.Save<CardTransaction>(new object(),ApiOperations.RunCardTransaction,body,funcAsk,GetPath(),what:CardTransactionCalls.What).Value!;
			Page=cardTransaction.Page;
			Take(cardTransaction);
			return cardTransaction;
		}

		///<summary>As Start, for a window: false when nothing was run, and cardServerEnd is then why (its text is "" when staff said No). A transaction that was not run is ended, so that it holds nothing
		///back. True also without an answer: it may be run, and watching says so. cardLeave: how a window that has shown nothing leaves it.</summary>
		public bool TryStart(Func<ApiQuestion,string?>? funcAsk,string returnUrl,CardLeave cardLeave,out CardServerEnd? cardServerEnd) {
			cardServerEnd=null;
			try {
				Start(funcAsk,returnUrl);
				return true;
			}
			catch(ApiConfirmDeclinedException) {
				cardServerEnd=new CardServerEnd(CardServerResult.NotDone,"",null);
			}
			catch(ApiException ex) when(ex.IsMaybeDone || ex.IsRecordBusy || ex is ApiUnavailableException) {
				ApiLog.Write("Card transaction "+Run.CardTransactionNum+" is run: "+ex.ToLogLine());
				return true;
			}
			catch(ApiException ex) {
				cardServerEnd=new CardServerEnd(CardServerResult.NotDone,CardServerCalls.GetRefusedText(Run,ex),null);
			}
			TryLeave(cardLeave,isVoid:false,out _);
			return false;
		}

		///<summary>At its end: nothing is waited for.</summary>
		public bool IsAtEnd() {
			CardTransaction? cardTransaction=Current;
			return cardTransaction!=null && CardStates.Get(cardTransaction)!=CardStateKind.Waiting;
		}

		///<summary>Watches until it is at its end, its time is over, or it is left. actionChanged: each answer, and actionEnd once, both on a thread of their own. An answer that doesn't come is asked for
		///again.
		///<para>Called again, it goes on for another window in place of the one before.</para></summary>
		public System.Threading.Tasks.Task Watch(Action<CardTransaction>? actionChanged,Action actionEnd) {
			_cancellationTokenSourceWatch?.Cancel();
			_cancellationTokenSourceWatch=CancellationTokenSource.CreateLinkedTokenSource(_cancellationTokenSource.Token);
			CancellationToken cancellationToken=_cancellationTokenSourceWatch.Token;
			return System.Threading.Tasks.Task.Run(async () => {
				while(!cancellationToken.IsCancellationRequested && !IsOver()) {
					try {
						await _funcDelay(_timeSpanBetween,cancellationToken).ConfigureAwait(false);
						CardTransaction cardTransaction=Read(isWatching:true);
						if(cancellationToken.IsCancellationRequested) {
							return;
						}
						Take(cardTransaction);
						actionChanged?.Invoke(cardTransaction);
					}
					catch(OperationCanceledException) {
						return;
					}
					catch(ApiException ex) {
						ApiLog.Write("Card transaction "+Run.CardTransactionNum+" is watched: "+ex.ToLogLine());
					}
				}
				if(!cancellationToken.IsCancellationRequested) {
					actionEnd();
				}
			},cancellationToken);
		}

		private CardTransaction Read(bool isWatching) {
			return LedgerCalls.GetSession().Send<CardTransaction>(new ApiCall(ApiOperations.GetCardTransaction) { PathValues=GetPath(),IsBackground=true,
				Query=isWatching ? new[] { new KeyValuePair<string,string>("Watching","true") } : Array.Empty<KeyValuePair<string,string>>() }).Value!;
		}

		///<summary>An answer that was overtaken by a later one is not taken: an end stays the end.</summary>
		private void Take(CardTransaction cardTransaction) {
			lock(_lock) {
				if(_cardTransaction==null || CardStates.Get(_cardTransaction)==CardStateKind.Waiting || CardStates.Get(_cardTransaction)==CardStateKind.NotRun) {
					_cardTransaction=cardTransaction;
				}
			}
		}

		///<summary>At its end, or nobody waits any longer: Card Transactions says what became of it.</summary>
		private bool IsOver() {
			if(IsAtEnd()) {
				return true;
			}
			CardTransaction? cardTransaction=Current;
			DateTimeOffset dateTimeLast=cardTransaction?.DateTimeWaitEnds!=null ? cardTransaction.DateTimeWaitEnds.Value+_timeSpanAfterEnd : (cardTransaction?.DateTimeSent??_dateTimeRun)+_timeSpanWait;
			return _timeProvider.GetUtcNow()>=dateTimeLast;
		}
		#endregion Run and watch

		#region Leave
		///<summary>The window waits no longer. The answer decides (Current): an approval that was there before is taken in as if the window had waited. False when no answer came: the server notices by itself
		///that nobody asks any more, and keeps an approval; the window may try again. isVoid: an approval that still comes is voided instead of entered.</summary>
		public bool TryLeave(CardLeave cardLeave,bool isVoid,out ApiException? exception) {
			exception=null;
			JsonObject body=new JsonObject { ["How"]=cardLeave.ToString() };
			if(isVoid) {
				body["IfApproved"]="Void";
			}
			CardTransaction cardTransaction;
			try {
				cardTransaction=LedgerCalls.Save<CardTransaction>(new object(),ApiOperations.LeaveCardTransaction,body,null,GetPath(),what:CardTransactionCalls.What).Value!;
			}
			catch(ApiException ex) {
				ApiLog.Write("Card transaction "+Run.CardTransactionNum+" is left: "+ex.ToLogLine());
				exception=ex;
				return false;
			}
			_cancellationTokenSource.Cancel();
			Take(cardTransaction);
			IsLeft=cardTransaction.State==CardStates.Sent;
			_isVoid=isVoid;
			return true;
		}

		///<summary>The window closes although the server gave no answer to TryLeave. It notices by itself that nobody asks any more, and keeps an approval.</summary>
		public void Abandon() {
			_cancellationTokenSource.Cancel();
			IsLeft=!IsAtEnd();
			_isAbandoned=IsLeft;
		}

		///<summary>What became of it, for the window that waited, and what staff have to know of it.</summary>
		public CardServerEnd GetEnd() {
			CardTransaction? cardTransaction=Current;
			if(IsLeft) {
				return new CardServerEnd(CardServerResult.Unknown,GetLeftText(),cardTransaction) { IsLeft=true };
			}
			return CardStates.Get(cardTransaction)==CardStateKind.NotRun && cardTransaction!=null
				? new CardServerEnd(CardServerResult.NotDone,G("It was not run. You can start it again."),cardTransaction) : CardServerCalls.MakeEnd(Run,cardTransaction);
		}

		private string GetLeftText() {
			string text=_isAbandoned ? G("The server did not answer. It goes on with this transaction.") : G("The server goes on with this transaction.");
			if(_isVoid) {
				text+=" "+G("If it is still approved, the server voids it, and an alert says so.");
			}
			else if(Run.Start.Kind==CardKinds.SaveCard) {
				text+=" "+G("If the card is still stored, the server saves it with the patient.");
			}
			else if(Run.Start.ClaimPaymentCarrier!="") {
				text+=" "+G("If it is still approved, an alert says so. Enter the insurance payment then.");
			}
			else if(Run.Start.Kind==CardKinds.Authorize) {
				text+=" "+G("If it is still approved, an alert says so.");
			}
			else {
				text+=" "+G("If it is still approved, the server enters it on the account as it was on the screen, and an alert says so. Don't enter it yourself, and don't run the card again.");
			}
			return text+" "+G("Tools, Card Transactions, says what became of it.")+"\r\n\r\n"+G("Card transaction")+" "+Run.Reference;
		}

		private static string G(string text) {
			return Lans.g("CardWait",text);
		}

		///<summary>A void takes nothing back that was voided, and a card that is only saved has nothing to void.</summary>
		public bool CanChooseVoid => Run.Start.Kind!=CardKinds.Void && Run.Start.Kind!=CardKinds.SaveCard;
		#endregion Leave

		private Dictionary<string,long> GetPath() {
			return LedgerCalls.Path("CardTransactionNum",Run.CardTransactionNum);
		}

		///<summary>Stops watching. It says nothing to the server: TryLeave does.</summary>
		public void Dispose() {
			_cancellationTokenSource.Cancel();
		}
	}
}
