// READS-APPT (docs/port-notes/READS-APPT.md, part 4): what a list window asks: one operation and its filters. Shared by the lists beside the schedule and Lab Cases.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api {
	///<summary>Two are equal when they ask the same.</summary>
	public class ApiListQuestion:IApiListAsked,IEquatable<ApiListQuestion> {
		private readonly ApiOperation _apiOperation;
		private readonly KeyValuePair<string,string>[] _arrayParameters;
		private readonly DateTime? _dateFrom;
		private readonly DateTime? _dateTo;

		///<param name="parameters">By the names of the specification; one that is null or empty is left out.</param>
		///<param name="dateFrom">With dateTo, for an operation whose events are compared by day: the days asked for.</param>
		public ApiListQuestion(ApiOperation apiOperation,IEnumerable<(string name,string? value)> parameters,DateTime? dateFrom=null,DateTime? dateTo=null) {
			_apiOperation=apiOperation;
			_arrayParameters=parameters.Where(x => !string.IsNullOrEmpty(x.value)).Select(x => KeyValuePair.Create(x.name,x.value!)).ToArray();
			_dateFrom=dateFrom;
			_dateTo=dateTo;
		}

		public ApiCall MakeCall() {
			return new ApiCall(_apiOperation) { Query=_arrayParameters };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return new ApiScreenScope(dateFirst:_dateFrom,dateLast:_dateTo).WithRequest(_arrayParameters.Select(x => x.Key),funcIsPreferenceOn:x => PrefC.GetBool(Enum.Parse<PrefName>(x)));
		}

		///<summary>Whether a parameter is sent: the others are what the specification says for one that is left out.</summary>
		public bool Has(string name) {
			return _arrayParameters.Any(x => x.Key==name);
		}

		///<summary>What is asked, for the comparison and the tests: "ProvNum=3&amp;Order=Name".</summary>
		public override string ToString() {
			return string.Join("&",_arrayParameters.Select(x => x.Key+"="+x.Value));
		}

		public bool Equals(ApiListQuestion? other) {
			return other!=null && _apiOperation==other._apiOperation && _arrayParameters.SequenceEqual(other._arrayParameters);
		}

		public override bool Equals(object? obj) {
			return Equals(obj as ApiListQuestion);
		}

		public override int GetHashCode() {
			return StringComparer.Ordinal.GetHashCode(ToString());
		}
	}
}
