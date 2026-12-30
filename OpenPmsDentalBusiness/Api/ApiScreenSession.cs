// API-READS (docs/specs/api-reads.md, section 15): what every screen that loads in the background needs before it can ask: the signed-in session with its event stream, opened off the window's thread and
// tried again until it is there; and one question to the API as ApiScreenRefresh asks it. From READS-S2, shared since READS-S3.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api {
	///<summary>What a screen needs of the program around it; a test gives its own.</summary>
	public sealed class ApiScreenSurroundings {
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

	///<summary>The session of one screen. All methods are called on the window's thread, and it calls the screen there.</summary>
	public sealed class ApiScreenSession:IDisposable {
		///<summary>With nothing to show and no session: how long until it is tried again.</summary>
		private static readonly TimeSpan _timeSpanOpenAgain=TimeSpan.FromSeconds(5);
		private readonly ApiScreenSurroundings _surroundings;
		private readonly string _name;
		private readonly Action _actionOpened;
		private readonly Action<Exception?> _actionFailed;
		private readonly Func<bool> _funcIsWanted;
		private CancellationTokenSource? _cancellationTokenSource;
		private ITimer? _timer;
		private long _signIn;
		private bool _isDisposed;

		///<param name="name">For the log: the screen's name, never data.</param>
		///<param name="actionOpened">The stream is there (Stream). Also from inside Open, when it was there already.</param>
		///<param name="actionFailed">It could not be opened, and why; it is tried again by itself.</param>
		///<param name="funcIsWanted">Whether anybody still waits for it, when the time to try again has come.</param>
		public ApiScreenSession(ApiScreenSurroundings apiScreenSurroundings,string name,Action actionOpened,Action<Exception?> actionFailed,Func<bool> funcIsWanted) {
			_surroundings=apiScreenSurroundings;
			_name=name;
			_actionOpened=actionOpened;
			_actionFailed=actionFailed;
			_funcIsWanted=funcIsWanted;
			_signIn=apiScreenSurroundings.FuncGetSignIn();
		}

		///<summary>Null before it is open, and after End.</summary>
		public ApiEventStream? Stream { get; private set; }

		///<summary>Somebody else signed in since: what the window still shows is not for them.</summary>
		public bool IsOfAnotherSignIn => _signIn!=_surroundings.FuncGetSignIn();

		public void Open() {
			if(Stream!=null) {
				_actionOpened();
				return;
			}
			if(_isDisposed || _cancellationTokenSource!=null) {
				return;//on its way; the screen then asks for what was chosen last
			}
			StopTimer();
			CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			_cancellationTokenSource=cancellationTokenSource;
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
			if(_cancellationTokenSource!=cancellationTokenSource) {//given up
				return;
			}
			_cancellationTokenSource=null;
			cancellationTokenSource.Dispose();
			if(apiEventStream!=null) {
				Stream=apiEventStream;
				_actionOpened();
				return;
			}
			ApiLog.Write(_name+": no session: "+(exception is ApiException apiException ? apiException.ToLogLine() : exception?.GetType().Name));
			_timer=_surroundings.TimeProvider_.CreateTimer(x => Invoke(OpenAgain),null,_timeSpanOpenAgain,Timeout.InfiniteTimeSpan);
			_actionFailed(exception);
		}

		private void OpenAgain() {
			if(_timer==null) {
				return;
			}
			StopTimer();
			if(_funcIsWanted()) {
				Open();//the reason stays in the window until there is an answer
			}
		}

		private void StopTimer() {
			_timer?.Dispose();
			_timer=null;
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
				ApiLog.Write(_name+" was closed before its session was open.");
			}
		}

		///<summary>The sign-in is over, and its stream with it.</summary>
		public void End() {
			StopTimer();
			_cancellationTokenSource?.Cancel();
			_cancellationTokenSource=null;
			Stream=null;
			_signIn=_surroundings.FuncGetSignIn();
		}

		public void Dispose() {
			_isDisposed=true;
			End();
		}
	}

	///<summary>One question of a screen, and what a save brought of it, as ApiScreenRefresh takes them.</summary>
	public static class ApiScreenReads {
		private const string NAME_ITEMS="Items";
		private const string NAME_NEXT="Next";
		///<summary>Of a list that says how many rows there are, in place of Next.</summary>
		private const string NAME_TOTAL="TotalCount";
		///<summary>More rows than this are no list that somebody works through.</summary>
		private const int PAGES_MAX=100;

		///<summary>Off the window's thread. An answer without a body: what is shown is still right (304). funcRead makes of the answer what the screen shows, on the same thread; it throws ApiException for one
		///that cannot be used. funcMakeCall: for a list in pages, the call again for each further one; the pages are put together before funcRead gets them. Throws ApiException.</summary>
		public static async Task<ApiScreenAnswer<TData>> ReadAsync<TData>(ApiCall apiCall,ApiScreenQuestion apiScreenQuestion,Func<JsonObject,TData> funcRead,CancellationToken cancellationToken,
			Func<ApiCall>? funcMakeCall=null) where TData:class
		{
			apiCall.CancellationToken=cancellationToken;
			if(apiScreenQuestion.ETag!="") {
				apiCall.IfNoneMatch=apiScreenQuestion.ETag;
			}
			ApiSession apiSession=ApiRows.FuncGetSessionOverride!=null ? ApiRows.FuncGetSessionOverride() : await ApiConnection.GetSessionAsync().ConfigureAwait(false);
			ApiResponse<JsonObject> apiResponse=await apiSession.SendAsync<JsonObject>(apiCall).ConfigureAwait(false);
			if(apiResponse.AsOf==null) {
				throw ApiRowValues.MakeInvalidAnswer(apiCall.Operation.OperationId,"its number (Openpms-As-Of)");
			}
			if(apiResponse.IsUnchanged) {
				return new ApiScreenAnswer<TData>(apiResponse.AsOf.Value,null);
			}
			JsonObject jsonObject=apiResponse.Value!;
			string eTag=apiResponse.ETag;
			if(funcMakeCall!=null && HasNext(jsonObject,0,GetCountRows(jsonObject))) {
				await ReadPagesAsync(apiSession,jsonObject,funcMakeCall,cancellationToken).ConfigureAwait(false);
				eTag="";//that of the first page says nothing of the others
			}
			return MakeAnswer(apiCall.Operation,jsonObject,apiResponse.AsOf.Value,eTag,funcRead);//the number of the first page: what changed since is told
		}

		///<param name="offset">The rows of the pages before this one.</param>
		///<param name="countRows">This page's.</param>
		private static bool HasNext(JsonObject jsonObject,int offset,int countRows) {
			//With a TotalCount an empty page is the end too: rows can have gone since the first page.
			return jsonObject[NAME_NEXT]!=null || (jsonObject[NAME_TOTAL] is JsonValue jsonValue && jsonValue.TryGetValue(out int countTotal) && countTotal>offset+countRows && countRows>0);
		}

		private static int GetCountRows(JsonObject jsonObject) {
			return (jsonObject[NAME_ITEMS] as JsonArray)?.Count??0;
		}

		///<summary>Adds the lists of the further pages (rows, patients, covered patients) to those of the first. A row that moved between two pages meanwhile can be there twice.</summary>
		private static async System.Threading.Tasks.Task ReadPagesAsync(ApiSession apiSession,JsonObject jsonObject,Func<ApiCall> funcMakeCall,CancellationToken cancellationToken) {
			JsonObject jsonObjectPage=jsonObject;
			int countRows=GetCountRows(funcMakeCall,jsonObject);
			int offset=0;
			for(int page=2;HasNext(jsonObjectPage,offset,countRows);page++) {
				ApiCall apiCall=funcMakeCall();
				if(countRows==0 || page>PAGES_MAX) {
					throw ApiRowValues.MakeInvalidAnswer(apiCall.Operation.OperationId,NAME_NEXT);
				}
				offset+=countRows;
				apiCall.Query=(apiCall.Query??Array.Empty<KeyValuePair<string,string>>()).Append(KeyValuePair.Create("Offset",offset.ToString(CultureInfo.InvariantCulture))).ToArray();
				apiCall.IsBackground=true;//the opening was the first
				apiCall.CancellationToken=cancellationToken;
				jsonObjectPage=(await apiSession.SendAsync<JsonObject>(apiCall).ConfigureAwait(false)).Value??throw ApiRowValues.MakeInvalidAnswer(apiCall.Operation.OperationId,"a page");
				countRows=GetCountRows(funcMakeCall,jsonObjectPage);//before its rows are taken out of it
				AddLists(jsonObject,jsonObjectPage);
			}
			jsonObject[NAME_NEXT]=null;
		}

		private static int GetCountRows(Func<ApiCall> funcMakeCall,JsonObject jsonObject) {
			return (jsonObject[NAME_ITEMS] as JsonArray)?.Count??throw ApiRowValues.MakeInvalidAnswer(funcMakeCall().Operation.OperationId,NAME_ITEMS);
		}

		private static void AddLists(JsonObject jsonObject,JsonObject jsonObjectPage) {
			foreach((string name,JsonNode? jsonNode) in jsonObjectPage.ToList()) {
				if(jsonNode is JsonArray jsonArrayPage && jsonObject[name] is JsonArray jsonArray) {
					List<JsonNode?> listNodes=jsonArrayPage.ToList();
					jsonArrayPage.Clear();//a node has one parent
					listNodes.ForEach(x => jsonArray.Add(x));
				}
				else if(jsonNode is JsonObject jsonObjectInPage && jsonObject[name] is JsonObject jsonObjectIn) {//Covers
					AddLists(jsonObjectIn,jsonObjectInPage);
				}
			}
		}

		///<summary>Null: not to be used.</summary>
		public static ApiScreenAnswer<TData>? ReadSaved<TData>(ApiNamedScreenAnswer apiNamedScreenAnswer,Func<JsonObject,TData> funcRead) where TData:class {
			JsonObject jsonObject=apiNamedScreenAnswer.GetValue<JsonObject>();
			return apiNamedScreenAnswer.AsOf==null || (jsonObject[NAME_ITEMS] is JsonArray && HasNext(jsonObject,0,GetCountRows(jsonObject))) ? null//only the first page of a list
				: MakeAnswer(apiNamedScreenAnswer.Screen.Operation,jsonObject,apiNamedScreenAnswer.AsOf.Value,apiNamedScreenAnswer.ETag,funcRead);
		}

		private static ApiScreenAnswer<TData> MakeAnswer<TData>(ApiOperation apiOperation,JsonObject jsonObject,ApiAsOf apiAsOf,string eTag,Func<JsonObject,TData> funcRead) where TData:class {
			//Without an event that is compared by patient the answer has no Covers, and none are needed. Nor has one that is about the patient in its path alone: the question's patient stays.
			bool isByPatient=apiOperation.ChangedBy!.ListEvents.Any(x => x.By==ApiChangedByMember.PatNum) && !ApiCovers.IsOfPatientInPath(apiOperation);
			return new ApiScreenAnswer<TData>(apiAsOf,funcRead(jsonObject),isByPatient ? ApiCovers.Read(apiOperation,jsonObject) : null,eTag:eTag,parts:ApiCovers.ReadParts(apiOperation,jsonObject));
		}
	}
}
