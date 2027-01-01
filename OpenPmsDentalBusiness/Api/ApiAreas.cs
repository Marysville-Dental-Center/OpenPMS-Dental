// The areas routed to the OpenPMS API: the unavailable refusal and fail-fast after an outage. Package MAINT-API-1 (docs/specs/maintenance-api.md,
// section 5; docs/specs/openpms-api-mode.md, sections 3.1 and 3.3). The office-wide switches and the start-up check of MAINT-API-1 were removed
// (owner, 2026-12-05): an area routes with its release on every computer, and the version guard stops a computer on an earlier release.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness.Api {
	///<summary>A routed area that cannot be used now (3.3): this computer has no API address, the server does not serve it, or the API does not
	///answer. Nothing was written; the area waits until the API can be used, and is never written straight to the database instead.</summary>
	public class ApiAreaUnavailableException:ApiException {
		public const string CODE_NOT_SERVED="area_not_served";
		public const string CODE_NOT_ANSWERING="api_not_answering";
		public const string CODE_NO_ADDRESS="api_no_address";
		public const string CODE_SETTING_NOT_READ="claims_setting_not_read";
		public ApiArea ApiArea { get; }

		///<summary>LEGACY-SEND: the same, when this computer or user cannot ask the API at all: its reason.</summary>
		public static ApiAreaUnavailableException MakeCannotAsk(ApiArea apiArea,ApiConfigurationException apiConfigurationException) {
			return new ApiAreaUnavailableException(apiArea,CODE_NOT_ANSWERING,apiConfigurationException.Message,apiConfigurationException);
		}

		private ApiAreaUnavailableException(ApiArea apiArea,string code,string message,Exception? inner)
			:base("",0,code,"",message,null,inner)
		{
			ApiArea=apiArea;
		}

		public static ApiAreaUnavailableException MakeNoAddress(ApiArea apiArea) {
			string areaText=ApiRouting.GetAreaText(apiArea);
			return new ApiAreaUnavailableException(apiArea,CODE_NO_ADDRESS,char.ToUpperInvariant(areaText[0])+areaText.Substring(1)
				+" works through the OpenPMS API, and no OpenPMS API address is set on this computer. Ask the administrator to set it in the connection"
				+" settings tool (OpenPMS API).",null);
		}

		public static ApiAreaUnavailableException MakeNotServed(ApiArea apiArea) {
			string areaText=ApiRouting.GetAreaText(apiArea);
			return new ApiAreaUnavailableException(apiArea,CODE_NOT_SERVED,"The OpenPMS API does not serve "+areaText+" in a version this program can use, so "
				+areaText+" cannot be used until it does. Ask the administrator to update the OpenPMS API.",null);
		}

		///<summary>LEGACY-SEND: the API keeps the claims area of this practice while the program sends, and this API is too old for that, or cannot be asked: nothing is written directly.
		///</summary>
		public static ApiAreaUnavailableException MakeClaimsNeedNewerApi(Exception? inner=null) {
			return new ApiAreaUnavailableException(ApiArea.Claims,CODE_NOT_SERVED,"This version of Open PMS needs a newer OpenPMS API for claims. Ask the administrator to update it.",inner);
		}

		///<summary>LEGACY-SEND: whether the program or the API keeps the claims could not be read from the practice's database, so neither may be assumed.</summary>
		public static ApiAreaUnavailableException MakeClaimsSettingNotRead() {
			return new ApiAreaUnavailableException(ApiArea.Claims,CODE_SETTING_NOT_READ,"Open PMS could not read the claims setting in the practice's database, so nothing was sent or changed. Try "
				+"again. If it stays so, restart Open PMS.",null);
		}

		///<summary>A locked user (inner) reads that and until when: the API does answer.</summary>
		public static ApiAreaUnavailableException MakeNotAnswering(ApiArea apiArea,string addressText,Exception? inner=null) {
			if(inner is ApiUserLockedException) {
				return new ApiAreaUnavailableException(apiArea,CODE_NOT_ANSWERING,inner.Message,inner);
			}
			string address=addressText=="" ? "" : " at "+addressText;
			return new ApiAreaUnavailableException(apiArea,CODE_NOT_ANSWERING,"The OpenPMS API"+address+" is not answering; "+ApiRouting.GetAreaText(apiArea)
				+" cannot be used until it is back.",inner);
		}
	}

	///<summary>Fail fast after an outage (docs/specs/maintenance-api.md, section 5; PERF-FIX, docs/specs/performance-fixes.md, 2.1): once a call
	///got no answer from the API (it could not connect, or the time ran out), the routed areas' calls fail at once instead of each waiting for the
	///time-out, until an answer comes: any HTTP answer, a refusal or a server error included, from any call or from the background recheck. The
	///transport notes both (ApiTransport). Thread-safe.</summary>
	public sealed class ApiFailFast {
		///<summary>How often the background recheck asks the API's health while it is failing. Not a setting (performance-fixes.md, 2.1): calls fail
		///at once whatever its value and the recheck runs in the background, so it only decides how soon the areas resume when nothing else has
		///talked to the API; staff have nothing to decide there.</summary>
		public static readonly TimeSpan RecheckInterval=TimeSpan.FromSeconds(30);
		private readonly Func<TimeSpan,System.Threading.Tasks.Task> _funcDelay;
		private readonly Action<Func<System.Threading.Tasks.Task>> _actionRunInBackground;
		private readonly object _lock=new object();
		private bool _isFailing;
		private bool _isRechecking;
		private Action? _actionRecheck;

		///<summary>timeProvider times the recheck's wait. funcDelay and actionRunInBackground are for the tests (default: a delay of timeProvider,
		///and Task.Run, a thread-pool thread).</summary>
		public ApiFailFast(TimeProvider timeProvider,Func<TimeSpan,System.Threading.Tasks.Task>? funcDelay=null,
			Action<Func<System.Threading.Tasks.Task>>? actionRunInBackground=null)
		{
			_funcDelay=funcDelay??(timeSpan => System.Threading.Tasks.Task.Delay(timeSpan,timeProvider));
			_actionRunInBackground=actionRunInBackground??(func => System.Threading.Tasks.Task.Run(func));
		}

		///<summary>True from a call that got no answer until the next answer.</summary>
		public bool IsFailing() {
			lock(_lock) {
				return _isFailing;
			}
		}

		///<summary>True while the background recheck runs (at most one).</summary>
		public bool IsRechecking() {
			lock(_lock) {
				return _isRechecking;
			}
		}

		///<summary>The health check the background recheck runs: one call that ends in an answer or none, noted by the transport. Set by
		///ApiConnection when it makes the transport; null stops the rechecks.</summary>
		public void SetRecheck(Action? actionRecheck) {
			lock(_lock) {
				_actionRecheck=actionRecheck;
			}
		}

		///<summary>A call got no answer. Starts the background recheck when none runs; never runs it on the caller's thread.</summary>
		public void NoteFailure() {
			bool isStarting;
			lock(_lock) {
				_isFailing=true;
				isStarting=_actionRecheck!=null && !_isRechecking;
				if(isStarting) {
					_isRechecking=true;
				}
			}
			if(isStarting) {
				_actionRunInBackground(RecheckLoopAsync);
			}
		}

		///<summary>No session could be opened. For a locked user that is the API's answer, and nothing else fails for it: the next call says so again, and goes through when the time is over.</summary>
		public void NoteFailure(ApiException apiException) {
			if(!(apiException is ApiUserLockedException)) {
				NoteFailure();
			}
		}

		///<summary>The API answered: calls go through again at once.</summary>
		public void NoteSuccess() {
			lock(_lock) {
				_isFailing=false;
			}
		}

		///<summary>While failing: waits RecheckInterval, then runs the health check, until an answer (its own or any other call's) ends the failure.
		///One at a time (_isRechecking); the decision to stop and NoteFailure's decision to start are taken under the same lock.</summary>
		private async System.Threading.Tasks.Task RecheckLoopAsync() {
			try {
				while(true) {
					await _funcDelay(RecheckInterval).ConfigureAwait(false);
					Action? actionRecheck;
					lock(_lock) {
						if(!_isFailing || _actionRecheck==null) {
							_isRechecking=false;
							return;
						}
						actionRecheck=_actionRecheck;
					}
					actionRecheck();
					lock(_lock) {
						if(!_isFailing) {
							_isRechecking=false;
							return;
						}
					}
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				lock(_lock) {
					_isRechecking=false;
				}
				ApiLog.Write("The OpenPMS API's background recheck stopped: "+ex.GetType().Name);
			}
		}

		///<summary>The background recheck's health check through apiTransport: one getHealth (no token; a 503 is the API's answer that it is not
		///ready), limited to the connect time-out and not retried. The transport notes the answer or its absence and logs a failure; never throws an
		///ApiException.</summary>
		public static Action MakeHealthCheck(ApiTransport apiTransport) {
			return () => {
				ApiCall apiCall=new ApiCall(ApiOperations.GetHealth) {
					Timeout=ApiHttp.ConnectTimeout,
					IsRetryAllowed=false,
					StatusesAsAnswer=new[] { 503 },
				};
				try {
					apiTransport.Send<SystemHealth>(apiCall);
				}
				catch(ApiException) {
					//Noted and logged by the transport: no answer keeps the areas failing, any answer ended it.
				}
			};
		}
	}
}
