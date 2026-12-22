// Sends live phrases to be transcribed and gives their answers back in the order they were spoken (SCRIBE-5 and SCRIBE-2;
// docs/specs/scribe-structured-entry.md, section 1). One phrase is in flight at a time, because the transcription service works on one at a time; what is said
// meanwhile waits here, and waiting phrases are joined up to the length a phrase may have. Every phrase given is answered, with its text or as lost, unless the
// queue has ended: none disappears silently. The sending itself is a function given in, so this knows nothing of the API, the window or the microphone.
// The text is the patient's: it is passed on and never logged or put in an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OpenPmsDentalBusiness.Speech.Readers {
	using Task=System.Threading.Tasks.Task;//OpenPmsDentalBusiness has a Task of its own, the one staff do

	public enum PhraseAnswerKind {
		///<summary>Transcribed; Text may be empty.</summary>
		Text,
		///<summary>No text will come: the time ran out, or the request failed.</summary>
		Lost,
		///<summary>The transcription computer is off. Ends the queue.</summary>
		Offline,
		///<summary>The transcription computer is set aside for another program. Ends the queue.</summary>
		Paused,
	}

	///<summary>What the function that sends a phrase answers. It may also throw: that phrase is lost.</summary>
	public sealed class PhraseAnswer {
		public PhraseAnswerKind Kind { get; }
		public string? Text { get; }

		private PhraseAnswer(PhraseAnswerKind kind,string? text) {
			Kind=kind;
			Text=text;
		}

		public static PhraseAnswer FromText(string? text) {
			return new PhraseAnswer(PhraseAnswerKind.Text,text??"");
		}

		///<summary>From the code of the API's refusal: transcriber_offline, transcriber_paused; any other (phrase_timeout, transcriber_busy, phrase_unreadable) is
		///this phrase lost and no more.</summary>
		public static PhraseAnswer FromErrorCode(string? code) {
			switch(code) {
				case "transcriber_offline":
					return new PhraseAnswer(PhraseAnswerKind.Offline,null);
				case "transcriber_paused":
					return new PhraseAnswer(PhraseAnswerKind.Paused,null);
				default:
					return new PhraseAnswer(PhraseAnswerKind.Lost,null);
			}
		}
	}

	///<summary>A phrase with its answer.</summary>
	public sealed class PhraseHeard {
		public SpokenPhrase Phrase { get; }
		///<summary>Null when the phrase was lost.</summary>
		public string? Text { get; }
		///<summary>It was put together from phrases said one after another.</summary>
		public bool IsJoined { get; }

		public bool IsLost {
			get {
				return Text==null;
			}
		}

		public PhraseHeard(SpokenPhrase spokenPhrase,string? text,bool isJoined) {
			Phrase=spokenPhrase??throw new ArgumentNullException(nameof(spokenPhrase));
			Text=text;
			IsJoined=isJoined;
		}
	}

	public enum PhraseQueueEnd {
		///<summary>Not ended.</summary>
		None,
		///<summary>Stop was called.</summary>
		Stopped,
		///<summary>Finish was called and everything is answered.</summary>
		Finished,
		Offline,
		Paused,
		///<summary>Too many phrases in a row were lost.</summary>
		NotCaught,
		///<summary>The window's own handling of an answer failed (PhraseQueue.Exception).</summary>
		Failed,
	}

	public sealed class PhraseQueueOptions {
		///<summary>No answer after this long is a lost phrase. The API gives up sooner by its own setting, with phrase_timeout; this is for an answer that never
		///comes.</summary>
		public TimeSpan Timeout { get; set; }=TimeSpan.FromSeconds(10);
		///<summary>Waiting phrases are joined up to this length.</summary>
		public TimeSpan MaxJoined { get; set; }=TimeSpan.FromSeconds(4);
		///<summary>So many lost in a row end the queue.</summary>
		public int MaxLostInARow { get; set; }=3;
		///<summary>IsSlow when the oldest phrase without an answer is older than this.</summary>
		public TimeSpan Slow { get; set; }=TimeSpan.FromSeconds(3);
	}

	///<summary>Thread safe. The answers and the end come on the synchronization context the queue was made on (the window's), or on a pool thread when there was
	///none; one after another, in order, and nothing comes after Ended.</summary>
	public sealed class PhraseQueue:IDisposable {
		private readonly Func<SpokenPhrase,CancellationToken,Task<PhraseAnswer>> _funcSend;
		private readonly Action<PhraseHeard> _actionHeard;
		private readonly Action<PhraseQueueEnd> _actionEnded;
		private readonly PhraseQueueOptions _options;
		private readonly TimeProvider _timeProvider;
		private readonly SynchronizationContext? _synchronizationContext;
		private readonly CancellationTokenSource _cancellationTokenSource=new CancellationTokenSource();
		private readonly object _lock=new object();
		///<summary>In the order spoken.</summary>
		private readonly List<Waiting> _listWaiting=new List<Waiting>();
		private Waiting? _waitingInFlight;
		private bool _isRunning;
		private bool _isFinishing;
		private PhraseQueueEnd _phraseQueueEnd;
		private int _countLostInARow;
		private long _lastEnd;

		///<summary>funcSend transcribes one phrase and must stop when its token says so. actionHeard gets each answer, actionEnded the one end.</summary>
		public PhraseQueue(Func<SpokenPhrase,CancellationToken,Task<PhraseAnswer>> funcSend,Action<PhraseHeard> actionHeard,Action<PhraseQueueEnd> actionEnded,
			PhraseQueueOptions? options=null,TimeProvider? timeProvider=null)
		{
			_funcSend=funcSend??throw new ArgumentNullException(nameof(funcSend));
			_actionHeard=actionHeard??throw new ArgumentNullException(nameof(actionHeard));
			_actionEnded=actionEnded??throw new ArgumentNullException(nameof(actionEnded));
			_options=options??new PhraseQueueOptions();
			_timeProvider=timeProvider??TimeProvider.System;
			_synchronizationContext=SynchronizationContext.Current;
		}

		public PhraseQueueEnd End {
			get {
				lock(_lock) {
					return _phraseQueueEnd;
				}
			}
		}

		///<summary>What the handling of an answer threw, for the end Failed.</summary>
		public Exception? Exception { get; private set; }

		///<summary>How long the oldest phrase without an answer has waited; zero when none does.</summary>
		public TimeSpan Behind {
			get {
				lock(_lock) {
					Waiting? waiting=_waitingInFlight??(_listWaiting.Count>0 ? _listWaiting[0] : null);
					return waiting==null || _phraseQueueEnd!=PhraseQueueEnd.None ? TimeSpan.Zero : _timeProvider.GetElapsedTime(waiting.Timestamp);
				}
			}
		}

		public bool IsSlow {
			get {
				return Behind>_options.Slow;
			}
		}

		///<summary>Gives the next phrase. False when the queue has ended or is finishing: the phrase is not taken.</summary>
		public bool Add(SpokenPhrase spokenPhrase) {
			if(spokenPhrase==null) {
				throw new ArgumentNullException(nameof(spokenPhrase));
			}
			lock(_lock) {
				if(_phraseQueueEnd!=PhraseQueueEnd.None || _isFinishing) {
					return false;
				}
				if(spokenPhrase.First<_lastEnd) {
					throw new ArgumentException("The phrases are not in order.",nameof(spokenPhrase));
				}
				_lastEnd=spokenPhrase.End;
				_listWaiting.Add(new Waiting(spokenPhrase,_timeProvider.GetTimestamp()));
				Run();
			}
			return true;
		}

		///<summary>The operator set the position: what was spoken before is not joined with what comes after, so that PerioReader can tell them apart.</summary>
		public void Separate() {
			lock(_lock) {
				if(_listWaiting.Count>0) {
					_listWaiting[_listWaiting.Count-1].IsSeparate=true;
				}
			}
		}

		///<summary>No more phrases come: ends as Finished when all are answered.</summary>
		public void Finish() {
			lock(_lock) {
				_isFinishing=true;
				if(!_isRunning) {
					SetEnd(PhraseQueueEnd.Finished);
				}
			}
		}

		///<summary>Ends now. Phrases without an answer are dropped.</summary>
		public void Stop() {
			lock(_lock) {
				SetEnd(PhraseQueueEnd.Stopped);
			}
		}

		///<summary>As Stop, for a window that closes.</summary>
		public void Dispose() {
			Stop();
		}

		///<summary>Within the lock.</summary>
		private void Run() {
			if(_isRunning) {
				return;
			}
			_isRunning=true;
			Task.Run(RunAsync);//never on the caller's thread, which is the window's or the microphone's
		}

		private async Task RunAsync() {
			while(true) {
				Waiting waiting;
				lock(_lock) {
					_waitingInFlight=null;
					if(_phraseQueueEnd!=PhraseQueueEnd.None || _listWaiting.Count==0) {
						_isRunning=false;
						if(_isFinishing) {
							SetEnd(PhraseQueueEnd.Finished);
						}
						return;
					}
					waiting=TakeJoined();
					_waitingInFlight=waiting;
				}
				PhraseAnswer phraseAnswer=await SendAsync(waiting.Phrase).ConfigureAwait(false);
				lock(_lock) {
					if(_phraseQueueEnd!=PhraseQueueEnd.None) {
						_waitingInFlight=null;
						_isRunning=false;
						return;
					}
					_waitingInFlight=null;
					bool isText=phraseAnswer.Kind==PhraseAnswerKind.Text;
					_countLostInARow=isText ? 0 : _countLostInARow+1;
					PostHeard(new PhraseHeard(waiting.Phrase,isText ? phraseAnswer.Text??"" : null,waiting.IsJoined));
					if(phraseAnswer.Kind==PhraseAnswerKind.Offline) {
						SetEnd(PhraseQueueEnd.Offline);
					}
					else if(phraseAnswer.Kind==PhraseAnswerKind.Paused) {
						SetEnd(PhraseQueueEnd.Paused);
					}
					else if(_countLostInARow>=_options.MaxLostInARow) {
						SetEnd(PhraseQueueEnd.NotCaught);
					}
				}
			}
		}

		///<summary>The oldest waiting phrase, with those after it that still fit. Within the lock.</summary>
		private Waiting TakeJoined() {
			Waiting waiting=_listWaiting[0];
			_listWaiting.RemoveAt(0);
			while(_listWaiting.Count>0 && !waiting.IsSeparate) {
				Waiting waitingNext=_listWaiting[0];
				if(waiting.Phrase.Duration+waitingNext.Phrase.Duration>_options.MaxJoined) {
					break;
				}
				waiting=new Waiting(waiting.Phrase.Join(waitingNext.Phrase),waiting.Timestamp) { IsJoined=true,IsSeparate=waitingNext.IsSeparate };
				_listWaiting.RemoveAt(0);
			}
			return waiting;
		}

		private async Task<PhraseAnswer> SendAsync(SpokenPhrase spokenPhrase) {
			using CancellationTokenSource cancellationTokenSource=CancellationTokenSource.CreateLinkedTokenSource(_cancellationTokenSource.Token);
			Task<PhraseAnswer>? task=null;
			try {
				task=_funcSend(spokenPhrase,cancellationTokenSource.Token);
				PhraseAnswer phraseAnswer=await task.WaitAsync(_options.Timeout,_timeProvider,cancellationTokenSource.Token).ConfigureAwait(false);
				return phraseAnswer??PhraseAnswer.FromErrorCode(null);
			}
			catch(Exception) {
				//Whatever went wrong, no text comes for this phrase, and that is said as such; the function that sends logs its own failures. An answer that comes
				//later than Timeout is dropped: what was said after it may already be read.
				cancellationTokenSource.Cancel();
				_=task?.ContinueWith(x => x.Exception,CancellationToken.None,TaskContinuationOptions.OnlyOnFaulted|TaskContinuationOptions.ExecuteSynchronously,
					TaskScheduler.Default);//observed
				return PhraseAnswer.FromErrorCode(null);
			}
		}

		///<summary>Within the lock.</summary>
		private void SetEnd(PhraseQueueEnd phraseQueueEnd) {
			if(_phraseQueueEnd!=PhraseQueueEnd.None) {
				return;
			}
			_phraseQueueEnd=phraseQueueEnd;
			_listWaiting.Clear();
			PostEnded(phraseQueueEnd);
			Task.Run(() => _cancellationTokenSource.Cancel());//outside the lock: what it cancels may come back here
		}

		#region Posting
		private readonly Queue<Action> _queuePosts=new Queue<Action>();
		private bool _isPosting;
		///<summary>What came before the end is still given, unless the end was asked for.</summary>
		private bool _isEndGiven;

		private void PostHeard(PhraseHeard phraseHeard) {
			Post(() => {
				lock(_lock) {
					if(_isEndGiven || _phraseQueueEnd==PhraseQueueEnd.Stopped || _phraseQueueEnd==PhraseQueueEnd.Failed) {
						return;
					}
				}
				try {
					_actionHeard(phraseHeard);
				}
				catch(Exception ex) {
					//An answer that was not handled leaves the exam in an unknown state: nothing more may come, and the window is told.
					lock(_lock) {
						Exception=ex;
						SetEnd(PhraseQueueEnd.Failed);
					}
				}
			});
		}

		private void PostEnded(PhraseQueueEnd phraseQueueEnd) {
			Post(() => {
				lock(_lock) {
					_isEndGiven=true;
				}
				_actionEnded(phraseQueueEnd);
			});
		}

		private void Post(Action action) {
			if(_synchronizationContext!=null) {
				_synchronizationContext.Post(x => action(),null);
				return;
			}
			//Without a context: one after another on the pool.
			lock(_queuePosts) {
				_queuePosts.Enqueue(action);
				if(_isPosting) {
					return;
				}
				_isPosting=true;
			}
			Task.Run(() => {
				while(true) {
					Action actionNext;
					lock(_queuePosts) {
						if(_queuePosts.Count==0) {
							_isPosting=false;
							return;
						}
						actionNext=_queuePosts.Dequeue();
					}
					actionNext();
				}
			});
		}
		#endregion Posting

		private sealed class Waiting {
			public SpokenPhrase Phrase { get; }
			public long Timestamp { get; }
			public bool IsJoined;
			///<summary>Nothing after it is joined to it.</summary>
			public bool IsSeparate;

			public Waiting(SpokenPhrase spokenPhrase,long timestamp) {
				Phrase=spokenPhrase;
				Timestamp=timestamp;
			}
		}
	}
}
