// The office-wide switches of the areas routed to the OpenPMS API, the start-up check, the unavailable refusal and fail-fast after an outage.
// Package MAINT-API-1 (docs/specs/maintenance-api.md, section 5; docs/specs/openpms-api-mode.md, sections 3.1 and 3.3).
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	///<summary>Which areas the office turned on, as read when the workstation started: one setting per area in the program's settings table, key
	///SETTING_KEY_PREFIX plus the area's name, value "1" on, anything else (or no row) off. Immutable: a change takes effect when each workstation
	///restarts (3.1).</summary>
	public sealed class ApiAreaSwitches {
		public const string SETTING_KEY_PREFIX="ApiAreaRouted";
		public const string VALUE_ON="1";
		public const string VALUE_OFF="0";
		///<summary>Every area off: before the settings are read, and when they cannot be.</summary>
		public static ApiAreaSwitches AllOff { get; }=new ApiAreaSwitches(new List<ApiArea>(),new List<string>());

		private readonly HashSet<ApiArea> _hashSetAreasOn;

		///<summary>The names of areas turned on that this build does not have (a newer release's), in key order.</summary>
		public IReadOnlyList<string> ListAreaNamesUnknownOn { get; }

		private ApiAreaSwitches(List<ApiArea> listAreasOn,List<string> listAreaNamesUnknownOn) {
			_hashSetAreasOn=new HashSet<ApiArea>(listAreasOn);
			ListAreaNamesUnknownOn=listAreaNamesUnknownOn;
		}

		public static string GetSettingKey(ApiArea apiArea) {
			return SETTING_KEY_PREFIX+apiArea;
		}

		///<summary>Whether the office turned the area on.</summary>
		public bool IsOn(ApiArea apiArea) {
			return _hashSetAreasOn.Contains(apiArea);
		}

		///<summary>The switches from the program's settings (key, value): the keys that start with SETTING_KEY_PREFIX (without case, as the
		///settings table compares keys). An area's name is matched ordinally against this build's areas.</summary>
		public static ApiAreaSwitches FromSettings(IEnumerable<KeyValuePair<string,string>> settings) {
			List<ApiArea> listAreasOn=new List<ApiArea>();
			List<string> listAreaNamesUnknownOn=new List<string>();
			foreach(KeyValuePair<string,string> setting in settings.OrderBy(x => x.Key,StringComparer.Ordinal)) {
				if(!setting.Key.StartsWith(SETTING_KEY_PREFIX,StringComparison.OrdinalIgnoreCase) || setting.Value!=VALUE_ON) {
					continue;
				}
				string areaName=setting.Key.Substring(SETTING_KEY_PREFIX.Length);
				ApiArea? apiArea=ApiRouting.AreasInThisBuild.Select(x => (ApiArea?)x)
					.FirstOrDefault(x => string.Equals(x.ToString(),areaName,StringComparison.OrdinalIgnoreCase));
				if(apiArea==null) {
					listAreaNamesUnknownOn.Add(areaName);
					continue;
				}
				listAreasOn.Add(apiArea.Value);
			}
			return new ApiAreaSwitches(listAreasOn,listAreaNamesUnknownOn);
		}

		///<summary>The start-up check (3.1): why this build must not run on this database, or "" when it may. An area turned on that this build
		///does not have would be written straight to the database here while the other workstations write it through the API: two writers.</summary>
		public string GetStartupProblem() {
			if(ListAreaNamesUnknownOn.Count==0) {
				return "";
			}
			return "This office sends these parts of the program through the OpenPMS API: "+string.Join(", ",ListAreaNamesUnknownOn)
				+". This version of the program cannot. Install the current release on this computer.";
		}
	}

	///<summary>An area turned on that cannot be used now (3.3): the server does not serve it, or the API does not answer. Nothing was written; the
	///area waits until the API is back, and is never written straight to the database instead.</summary>
	public class ApiAreaUnavailableException:ApiException {
		public const string CODE_NOT_SERVED="area_not_served";
		public const string CODE_NOT_ANSWERING="api_not_answering";
		public ApiArea ApiArea { get; }

		private ApiAreaUnavailableException(ApiArea apiArea,string code,string message,Exception? inner)
			:base("",0,code,"",message,null,inner)
		{
			ApiArea=apiArea;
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
