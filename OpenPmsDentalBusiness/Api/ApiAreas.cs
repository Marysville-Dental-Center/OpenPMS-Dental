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
		public ApiArea ApiArea { get; }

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

		public static ApiAreaUnavailableException MakeNotAnswering(ApiArea apiArea,string addressText,Exception? inner=null) {
			string address=addressText=="" ? "" : " at "+addressText;
			return new ApiAreaUnavailableException(apiArea,CODE_NOT_ANSWERING,"The OpenPMS API"+address+" is not answering; "+ApiRouting.GetAreaText(apiArea)
				+" cannot be used until it is back.",inner);
		}
	}

	///<summary>Fail fast after an outage (docs/specs/maintenance-api.md, section 5): once a call found the API not answering, the routed areas'
	///calls fail at once for Window instead of each waiting for the connect time-out; the first call after it tries again. Thread-safe.</summary>
	public sealed class ApiFailFast {
		public static readonly TimeSpan Window=TimeSpan.FromSeconds(30);
		private readonly TimeProvider _timeProvider;
		private readonly object _lock=new object();
		private DateTimeOffset? _dateTimeFailed;

		public ApiFailFast(TimeProvider timeProvider) {
			_timeProvider=timeProvider;
		}

		///<summary>True within Window of the last failure.</summary>
		public bool IsFailing() {
			lock(_lock) {
				return _dateTimeFailed!=null && _timeProvider.GetUtcNow()-_dateTimeFailed.Value<Window;
			}
		}

		public void NoteFailure() {
			lock(_lock) {
				_dateTimeFailed=_timeProvider.GetUtcNow();
			}
		}

		///<summary>The API answered: calls go through again at once (Retry on the board).</summary>
		public void NoteSuccess() {
			lock(_lock) {
				_dateTimeFailed=null;
			}
		}
	}
}
