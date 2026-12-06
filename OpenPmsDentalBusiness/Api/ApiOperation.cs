// One operation of the OpenPMS API, as the generated table (Generated/ApiModels.g.cs) describes it. Package API-0
// (docs/specs/openpms-api-mode.md, section 3.11).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace OpenPmsDentalBusiness.Api {
	///<summary>An operation of the specification: its operationId, method, path template (relative to /api/v1), the version that added it, whether it
	///needs a bearer token (or only the client certificate), whether it takes an Idempotency-Key or requires If-Match, and its JSON request and answer
	///types. Immutable.</summary>
	public sealed class ApiOperation {
		public string OperationId { get; }
		public string Method { get; }
		public string PathTemplate { get; }
		public string Since { get; }
		public bool NeedsToken { get; }
		public bool TakesIdempotencyKey { get; }
		public bool RequiresIfMatch { get; }
		public Type? TypeRequest { get; }
		public Type? TypeResponse { get; }
		///<summary>The x-permission of the operation (EnumPermType names, comma-separated), or "" when it names none.</summary>
		public string Permission { get; }

		public ApiOperation(string operationId,string method,string pathTemplate,string since,bool needsToken,bool takesIdempotencyKey,
			bool requiresIfMatch,string permission,Type? typeRequest,Type? typeResponse)
		{
			OperationId=operationId;
			Method=method;
			PathTemplate=pathTemplate;
			Since=since;
			NeedsToken=needsToken;
			TakesIdempotencyKey=takesIdempotencyKey;
			RequiresIfMatch=requiresIfMatch;
			TypeRequest=typeRequest;
			TypeResponse=typeResponse;
			Permission=permission;
		}

		///<summary>The path relative to the base path (no leading '/'), with each {Name} of the template replaced by its value (invariant digits). Throws
		///ArgumentException when a placeholder has no value or a value has no placeholder.</summary>
		public string GetRelativePath(IReadOnlyDictionary<string,long>? dictPathValues=null) {
			StringBuilder stringBuilder=new StringBuilder();
			int countUsed=0;
			int i=0;
			while(i<PathTemplate.Length) {
				char c=PathTemplate[i];
				if(c!='{') {
					stringBuilder.Append(c);
					i++;
					continue;
				}
				int indexEnd=PathTemplate.IndexOf('}',i);
				string name=PathTemplate.Substring(i+1,indexEnd-i-1);
				if(dictPathValues==null || !dictPathValues.TryGetValue(name,out long value)) {
					throw new ArgumentException(OperationId+" needs the path value "+name+".",nameof(dictPathValues));
				}
				stringBuilder.Append(value.ToString(CultureInfo.InvariantCulture));
				countUsed++;
				i=indexEnd+1;
			}
			if(dictPathValues!=null && dictPathValues.Count!=countUsed) {
				throw new ArgumentException(OperationId+" was given a path value its path does not have.",nameof(dictPathValues));
			}
			return stringBuilder.ToString().TrimStart('/');
		}

		public override string ToString() {
			return OperationId;
		}
	}
}
