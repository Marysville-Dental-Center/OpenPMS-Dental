// READS-S2 (docs/port-notes/READS-S2.md): the open schedule, without its window: which days it shows, when it asks for them again, what waits until they are shown. The window tells it the days and draws
// what it gets; nothing here waits for an answer. The whole chain of the background reads is in it: ApiScreenRefresh (events, saves, the version) and ApiSaveScope through Saved.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	///<summary>What the schedule needs of the program around it; a test gives its own.</summary>
	public sealed class AppointmentPeriodSurroundings {
		///<summary>The sign-in's event stream; opens the session first when it is not open. Off the window's thread. Throws ApiException.</summary>
		public Func<CancellationToken,Task<ApiEventStream>> FuncGetStream { get; set; }=GetStreamAsync;
		///<summary>Which sign-in it is: what was shown to one user is not kept for the next.</summary>
		public Func<long> FuncGetSignIn { get; set; }=ApiConnection.GetGenerationSignIn;
		///<summary>The practice's; known once the session is open.</summary>
		public Func<TimeZoneInfo> FuncGetTimeZone { get; set; }=PracticeClock.GetTimeZone;
		public TimeProvider TimeProvider_ { get; set; }=TimeProvider.System;
		///<summary>Control.BeginInvoke. What it is given runs later on the window's thread, never at once.</summary>
		public Action<Action> ActionInvoke { get; set; }=x => x();

		///<summary>Tests only: in place of the program's own session and stream.</summary>
		public static Func<CancellationToken,Task<ApiEventStream>>? FuncGetStreamOverride { get; set; }

		private static async Task<ApiEventStream> GetStreamAsync(CancellationToken cancellationToken) {
			if(FuncGetStreamOverride!=null) {
				return await FuncGetStreamOverride(cancellationToken).ConfigureAwait(false);
			}
			await ApiConnection.GetSessionAsync(cancellationToken).ConfigureAwait(false);
			return ApiConnection.GetEvents()??throw ApiRowValues.MakeInvalidAnswer(ApiEventStream.OperationId,"the event stream");
		}
	}

	///<summary>All methods are called on the window's thread, and it calls the window there.</summary>
	public sealed class AppointmentPeriodScreen:IDisposable {
		///<summary>With nothing to show and no session: how long until it is tried again.</summary>
		private static readonly TimeSpan _timeSpanOpenAgain=TimeSpan.FromSeconds(5);
		private readonly AppointmentPeriodSurroundings _surroundings;
		private readonly Action<AppointmentPeriodData> _actionDraw;
		private readonly Action<ScreenLoadState,Exception?> _actionState;
		///<summary>In their order: one that waits for an appointment keeps those after it waiting.</summary>
		private readonly List<Follower> _listFollowers=new List<Follower>();
		///<summary>Read by the calls too, on their threads.</summary>
		private volatile AppointmentPeriodQuestion? _question;
		///<summary>The question whose answer is shown. The version of an answer is sent only with the same question.</summary>
		private volatile AppointmentPeriodQuestion? _questionShown;
		private ApiEventStream? _apiEventStream;
		private ApiScreenRefresh<AppointmentPeriodData>? _apiScreenRefresh;
		private CancellationTokenSource? _cancellationTokenSourceOpen;
		private ITimer? _timerOpen;
		private long _signIn;
		private bool _isPaused;
		private bool _isDisposed;

		///<summary>What happens after the drawing. AptNums: the appointments that must be here for it, asked for when they are not; empty: it belongs to the days alone.</summary>
		private sealed class Follower {
			public readonly IReadOnlyList<long> AptNums;
			public readonly Action Action_;
			///<summary>What is not here after that does not exist, or is more than one question takes.</summary>
			public bool IsAskedFor;

			public Follower(IReadOnlyList<long> aptNums,Action action) {
				AptNums=aptNums;
				Action_=action;
			}
		}

		///<param name="actionDraw">Draws an answer. It must not save or wait for a thread: what comes after the drawing goes through WhenShown.</param>
		///<param name="actionState">Gets each new state after the drawing, and for Failed why. Failed only when nothing of these days is shown; what is shown stays.</param>
		public AppointmentPeriodScreen(AppointmentPeriodSurroundings appointmentPeriodSurroundings,Action<AppointmentPeriodData> actionDraw,Action<ScreenLoadState,Exception?> actionState) {
			_surroundings=appointmentPeriodSurroundings;
			_actionDraw=actionDraw;
			_actionState=actionState;
			_signIn=appointmentPeriodSurroundings.FuncGetSignIn();
		}

		public ScreenLoadState State { get; private set; }

		///<summary>The answer that is drawn; null while it is that of other days, or of another user.</summary>
		public AppointmentPeriodData? Shown { get; private set; }

		public AppointmentPeriodQuestion? Question => _question;

		///<summary>For ApiSaveScope.For: the saves made from the schedule bring it with their answer. Null before the session is open.</summary>
		public IApiSavedScreen? Saved => _apiScreenRefresh;

		///<summary>Somebody else signed in since: what the window still shows is not for them.</summary>
		public bool IsOfAnotherSignIn => _signIn!=_surroundings.FuncGetSignIn();

		///<summary>Shows what the question asks. The same question as before costs no call unless something changed meanwhile; isAnew (Refresh) asks in any case. Other days give up what was asked for the
		///days before. Other appointments on the pinboard leave the day as it is while they are asked for, and cost nothing when their rows are here already. What waits for an appointment (WhenHere)
		///goes on waiting for it on other days.</summary>
		public void Ask(AppointmentPeriodQuestion appointmentPeriodQuestion,bool isAnew=false) {
			if(_isDisposed) {
				return;
			}
			if(IsOfAnotherSignIn) {
				End();
				_question=null;
				_listFollowers.Clear();
			}
			_isPaused=false;
			AppointmentPeriodQuestion? questionBefore=_question;
			if(questionBefore==null || !IsSameButForPinned(questionBefore,appointmentPeriodQuestion)) {
				if(questionBefore==null || questionBefore.DateFrom!=appointmentPeriodQuestion.DateFrom || questionBefore.DateTo!=appointmentPeriodQuestion.DateTo) {
					_listFollowers.RemoveAll(x => x.AptNums.Count==0);//they waited for another day
				}
				EndRefresh();
				_question=WithAwaited(appointmentPeriodQuestion,x => true);
				SetState(ScreenLoadState.Loading,null);
				Begin();
				return;
			}
			HashSet<long> hashSetPinnedHere=questionBefore.PinnedAptNums.ToHashSet();
			if(Shown!=null) {
				hashSetPinnedHere.UnionWith(Shown.DictRows.Keys);
			}
			appointmentPeriodQuestion=WithAwaited(appointmentPeriodQuestion,questionBefore.PinnedAptNums.Contains);
			_question=appointmentPeriodQuestion;
			if(_apiScreenRefresh==null) {//the session is being opened, or could not be
				if(isAnew && State==ScreenLoadState.Failed) {
					SetState(ScreenLoadState.Loading,null);
					Begin();
				}
				return;
			}
			_apiScreenRefresh.IsPaused=false;
			if(!isAnew && appointmentPeriodQuestion.PinnedAptNums.All(hashSetPinnedHere.Contains)) {
				_apiScreenRefresh.Check();
				if(State==ScreenLoadState.Shown && _listFollowers.Count>0) {//added while nobody saw it
					_surroundings.ActionInvoke(RunFollowers);
				}
				return;
			}
			if(isAnew && State==ScreenLoadState.Failed) {
				SetState(ScreenLoadState.Loading,null);
			}
			_apiScreenRefresh.Refresh();
		}

		///<summary>Does it once what was asked for is shown, never before this returns. Dropped when other days are chosen meanwhile.</summary>
		public void WhenShown(Action action) {
			AddFollower(new Follower(Array.Empty<long>(),action));
		}

		///<summary>Does it once these appointments are in what is shown (Shown.DictRows), whatever their day: at once when they are and nothing waits before it, else after they were asked for or the
		///answer of the save that made them is drawn. One that does not exist is not there then either.</summary>
		public void WhenHere(IReadOnlyList<long> aptNums,Action action) {
			if(_listFollowers.Count==0 && State==ScreenLoadState.Shown && aptNums.All(Shown!.DictRows.ContainsKey)) {
				action();
				return;
			}
			AddFollower(new Follower(aptNums,action));
		}

		private void AddFollower(Follower follower) {
			if(_isDisposed || _question==null) {
				return;
			}
			_listFollowers.Add(follower);
			if(State==ScreenLoadState.Shown) {
				_surroundings.ActionInvoke(RunFollowers);//after what a save brought, which is on its way to the window already
			}
		}

		///<summary>With the appointments that something waits for, as many as the API takes.</summary>
		private AppointmentPeriodQuestion WithAwaited(AppointmentPeriodQuestion question,Func<long,bool> funcIsTaken) {
			long[] arrayAptNums=_listFollowers.SelectMany(x => x.AptNums).Where(funcIsTaken).Concat(question.PinnedAptNums).Where(x => x>0).Distinct().Take(AppointmentPeriodQuestion.PINNED_MAX).ToArray();
			return question.WithPinned(arrayAptNums);
		}

		///<summary>Nobody sees the schedule now: it hears what happens and asks nothing until the next Ask.</summary>
		public void Pause() {
			_isPaused=true;
			if(_apiScreenRefresh!=null) {
				_apiScreenRefresh.IsPaused=true;
			}
		}

		private static bool IsSameButForPinned(AppointmentPeriodQuestion question,AppointmentPeriodQuestion questionOther) {
			return question.WithPinned(Array.Empty<long>()).Equals(questionOther.WithPinned(Array.Empty<long>()));
		}

		#region The session
		private void Begin() {
			if(_apiEventStream!=null) {
				BeginRefresh();
				return;
			}
			if(_cancellationTokenSourceOpen!=null) {
				return;//on its way; it then asks for the days chosen last
			}
			StopTimer();
			CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			_cancellationTokenSourceOpen=cancellationTokenSource;
			CancellationToken cancellationToken=cancellationTokenSource.Token;
			System.Threading.Tasks.Task.Run(async () => {
				ApiEventStream? apiEventStream=null;
				Exception? exception=null;
				try {
					apiEventStream=await _surroundings.FuncGetStream(cancellationToken).ConfigureAwait(false);
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {//the window is told
					exception=ex;
				}
				Invoke(() => Opened(cancellationTokenSource,apiEventStream,exception));
			});
		}

		private void Opened(CancellationTokenSource cancellationTokenSource,ApiEventStream? apiEventStream,Exception? exception) {
			if(_cancellationTokenSourceOpen!=cancellationTokenSource) {//given up
				return;
			}
			_cancellationTokenSourceOpen=null;
			cancellationTokenSource.Dispose();
			if(apiEventStream!=null) {
				_apiEventStream=apiEventStream;
				BeginRefresh();
				return;
			}
			ApiLog.Write("The schedule: no session: "+(exception is ApiException apiException ? apiException.ToLogLine() : exception?.GetType().Name));
			SetState(ScreenLoadState.Failed,exception);
			_timerOpen=_surroundings.TimeProvider_.CreateTimer(x => Invoke(OpenAgain),null,_timeSpanOpenAgain,Timeout.InfiniteTimeSpan);
		}

		private void OpenAgain() {
			if(_timerOpen==null || _isDisposed) {
				return;
			}
			StopTimer();
			if(!_isPaused && _apiScreenRefresh==null) {
				Begin();//the reason stays in the window until there is an answer
			}
		}

		private void StopTimer() {
			_timerOpen?.Dispose();
			_timerOpen=null;
		}
		#endregion The session

		private void BeginRefresh() {
			AppointmentPeriodQuestion question=_question!;
			ApiEventStream apiEventStream=_apiEventStream!;
			TimeZoneInfo timeZoneInfo=_surroundings.FuncGetTimeZone();
			ApiScreenRefresh<AppointmentPeriodData>? apiScreenRefresh=null;
			apiScreenRefresh=new ApiScreenRefresh<AppointmentPeriodData>(
				new ApiScreenDescription("the schedule",ApiOperations.GetAppointmentPeriod.ChangedBy!,
					question.ToScope(() => TimeZoneInfo.ConvertTime(apiEventStream.GetNow(),timeZoneInfo).Date),timeZoneInfo),
				ReadAsync,
				x => Draw(apiScreenRefresh!,x),
				_surroundings.ActionInvoke,apiEventStream,_surroundings.TimeProvider_,
				apiScreenInSaves:new ApiScreenInSaves<AppointmentPeriodData>(GetNamed,x => _question is AppointmentPeriodQuestion questionNow ? AppointmentPeriodReads.ReadSaved(questionNow,x) : null),
				actionFailed:x => Failed(apiScreenRefresh!,x));
			_apiScreenRefresh=apiScreenRefresh;
			apiScreenRefresh.Start();
		}

		///<summary>The pinboard may have changed since the last answer: the version of an answer to another question says nothing.</summary>
		private async Task<ApiScreenAnswer<AppointmentPeriodData>?> ReadAsync(ApiScreenQuestion apiScreenQuestion,CancellationToken cancellationToken) {
			AppointmentPeriodQuestion question=_question!;
			if(apiScreenQuestion.ETag!="" && !question.Equals(_questionShown)) {
				apiScreenQuestion=new ApiScreenQuestion(false,apiScreenQuestion.Why);
			}
			return await AppointmentPeriodReads.ReadAsync(question,apiScreenQuestion,cancellationToken).ConfigureAwait(false);
		}

		///<summary>An appointment that a save makes is for the pinboard when it has no place on these days, and comes with the days.</summary>
		private ApiNamedScreen? GetNamed(ApiOperation apiOperationSave) {
			bool isMaking=apiOperationSave.OperationId==ApiOperations.CreateAppointment.OperationId || apiOperationSave.OperationId==ApiOperations.CreateRecallAppointment.OperationId;
			return _question?.ToNamed(isWithSaved:isMaking);
		}

		private void Draw(ApiScreenRefresh<AppointmentPeriodData> apiScreenRefresh,AppointmentPeriodData appointmentPeriodData) {
			if(apiScreenRefresh!=_apiScreenRefresh || IsOfAnotherSignIn) {
				return;
			}
			_questionShown=null;//should the drawing fail
			Shown=appointmentPeriodData;
			_actionDraw(appointmentPeriodData);
			_questionShown=appointmentPeriodData.Question;
			SetState(ScreenLoadState.Shown,null);
			if(_listFollowers.Count>0) {
				_surroundings.ActionInvoke(RunFollowers);
			}
		}

		private void Failed(ApiScreenRefresh<AppointmentPeriodData> apiScreenRefresh,Exception? exception) {
			if(apiScreenRefresh==_apiScreenRefresh && State!=ScreenLoadState.Shown) {
				SetState(ScreenLoadState.Failed,exception);
			}
		}

		private void RunFollowers() {
			while(!_isDisposed && !_isPaused && State==ScreenLoadState.Shown && _listFollowers.Count>0) {//what one does may bring other days
				Follower follower=_listFollowers[0];
				long[] arrayMissing=follower.AptNums.Where(x => x>0 && !Shown!.DictRows.ContainsKey(x) && !Shown.Question.PinnedAptNums.Contains(x)).ToArray();
				if(arrayMissing.Length>0 && !follower.IsAskedFor) {
					follower.IsAskedFor=true;
					if(!arrayMissing.All(_question!.PinnedAptNums.Contains)) {
						Ask(_question.WithPinned(arrayMissing.Concat(_question.PinnedAptNums).Distinct().Take(AppointmentPeriodQuestion.PINNED_MAX).ToArray()));
					}
				}
				if(arrayMissing.Any(_question!.PinnedAptNums.Contains)) {
					return;//they are on their way: the next drawing goes on here
				}
				_listFollowers.RemoveAt(0);
				follower.Action_();
			}
		}

		private void SetState(ScreenLoadState screenLoadState,Exception? exception) {
			if(screenLoadState!=ScreenLoadState.Shown) {
				Shown=null;
			}
			State=screenLoadState;
			_actionState(screenLoadState,exception);
		}

		///<summary>From any thread.</summary>
		private void Invoke(Action action) {
			try {
				_surroundings.ActionInvoke(() => {
					if(!_isDisposed) {
						action();
					}
				});
			}
			catch(Exception ex) when(ex is InvalidOperationException) {//ObjectDisposedException too
				ApiLog.Write("The schedule was closed before its session was open.");
			}
		}

		private void EndRefresh() {
			_apiScreenRefresh?.Dispose();
			_apiScreenRefresh=null;
			_questionShown=null;
		}

		///<summary>The sign-in is over, and its stream with it.</summary>
		private void End() {
			EndRefresh();
			StopTimer();
			_cancellationTokenSourceOpen?.Cancel();
			_cancellationTokenSourceOpen=null;
			_apiEventStream=null;
			Shown=null;
			_signIn=_surroundings.FuncGetSignIn();
		}

		public void Dispose() {
			_isDisposed=true;
			End();
			_listFollowers.Clear();
		}
	}
}
