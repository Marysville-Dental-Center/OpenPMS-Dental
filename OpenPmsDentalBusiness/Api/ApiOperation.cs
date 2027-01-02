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
		///<summary>How many other people than the signed-in user may sign with a request (x-signer): 1 for Openpms-Signer, 2 for Openpms-Signer2 too, 0 for an
		///operation that takes none (it answers 400 signer_not_taken).</summary>
		public int Signers { get; }
		///<summary>x-reads-only: a POST that only reads, so that names and numbers stand in the body and not in a URL. As a GET it may be sent again; it takes no Idempotency-Key.</summary>
		public bool IsReadsOnly { get; }
		///<summary>Its answer always says how new it is (Openpms-As-Of on 200 and 304): a GET with x-changed-by, and getReferenceData. One without it is a failed read.</summary>
		public bool IsAsOfAlways { get; }
		///<summary>Its answer holds a token or another secret (x-secret, and all of /auth): never asked for compressed, and refused when it is.</summary>
		public bool IsAnswerSecret { get; }
		///<summary>Never sent a second time by the transport, whatever the call says and although it takes an Idempotency-Key: every try asks somebody outside the practice anew (a state's
		///prescription monitoring service, which keeps each query on record, a vendor's editor or sign-in). Only a person asks again. The generator's NEVER_REPEATED.</summary>
		public bool IsNeverRepeated { get; }
		///<summary>It may be sent without its body, and is to a server that does not know the body yet.</summary>
		public bool IsBodyOptional { get; }
		///<summary>Whether it writes. A POST without an Idempotency-Key only reads or calculates.</summary>
		public bool IsSave => Method!="GET" && !IsReadsOnly && (Method!="POST" || TakesIdempotencyKey || RequiresIfMatch || Screens.Count>0);
		///<summary>x-screens: the operationIds of the reads that this save can answer with (ApiCall.Screen): GETs, and POSTs that only read.</summary>
		public IReadOnlyList<string> Screens { get; }
		///<summary>What makes the operation's answer out of date (x-changed-by), or null when the specification does not say: a row, a list of rows, a save.</summary>
		public ApiChangedBy? ChangedBy { get; }
		///<summary>x-personal: the parameters, or the members of the body, that hold something personal, such as what is searched for. None of them is ever sent in a header. Null when it is not
		///known.</summary>
		public IReadOnlyList<string>? Personal { get; }

		public ApiOperation(string operationId,string method,string pathTemplate,string since,bool needsToken,bool takesIdempotencyKey,
			bool requiresIfMatch,string permission,Type? typeRequest,Type? typeResponse,int signers=0,bool isReadsOnly=false,bool isAsOfAlways=false,bool isAnswerSecret=false,
			IReadOnlyList<string>? screens=null,ApiChangedBy? changedBy=null,IReadOnlyList<string>? personal=null,bool isNeverRepeated=false,bool isBodyOptional=false)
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
			Signers=signers;
			IsReadsOnly=isReadsOnly;
			IsAsOfAlways=isAsOfAlways;
			IsAnswerSecret=isAnswerSecret || pathTemplate.StartsWith("/auth/",StringComparison.Ordinal);
			Screens=screens??Array.Empty<string>();
			ChangedBy=changedBy;
			Personal=personal;
			IsNeverRepeated=isNeverRepeated;
			IsBodyOptional=isBodyOptional;
		}

		///<summary>The path relative to the base path (no leading '/'), with each {Name} of the template replaced by its value: a number (invariant digits),
		///or a text of dictPathTexts (a category, a group's name), escaped as one segment. Throws ArgumentException when a placeholder has no value, a
		///value has no placeholder, or a text would not be a segment of its own (empty, "." or "..").</summary>
		public string GetRelativePath(IReadOnlyDictionary<string,long>? dictPathValues=null,IReadOnlyDictionary<string,string>? dictPathTexts=null) {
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
				if(dictPathTexts!=null && dictPathTexts.TryGetValue(name,out string? text)) {
					if(text=="" || text=="." || text=="..") {
						throw new ArgumentException(OperationId+": "+name+" cannot be part of a path.",nameof(dictPathTexts));
					}
					stringBuilder.Append(Uri.EscapeDataString(text));
				}
				else if(dictPathValues!=null && dictPathValues.TryGetValue(name,out long value)) {
					stringBuilder.Append(value.ToString(CultureInfo.InvariantCulture));
				}
				else {
					throw new ArgumentException(OperationId+" needs the path value "+name+".",nameof(dictPathValues));
				}
				countUsed++;
				i=indexEnd+1;
			}
			if((dictPathValues?.Count??0)+(dictPathTexts?.Count??0)!=countUsed) {
				throw new ArgumentException(OperationId+" was given a path value its path does not have.",nameof(dictPathValues));
			}
			return stringBuilder.ToString().TrimStart('/');
		}

		public override string ToString() {
			return OperationId;
		}
	}
}
