// API-ROWS (docs/specs/api-rows.md, section 3, "Retries"): the Idempotency-Key of a save whose answer never came, kept for the same save sent again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Rows {
	///<summary>A save as it was sent: its Idempotency-Key, what the program was saving (Signature), and the request, for a save that must be repeated
	///word for word. Immutable.</summary>
	public sealed class ApiKeptSave {
		public string IdempotencyKey { get; }=Guid.NewGuid().ToString("N");
		public string Signature { get; }
		public string ETag { get; }
		public JsonObject Body { get; }

		public ApiKeptSave(string signature,string eTag,JsonObject body) {
			Signature=signature;
			ETag=eTag;
			Body=body;
		}
	}

	///<summary>One session's saves that got no answer, by the row or list being saved (the object the window holds, not its content), and forgotten with
	///it. The API keeps a key 24 hours. Thread-safe.</summary>
	public sealed class ApiKeptSaves {
		private readonly ConditionalWeakTable<object,ApiKeptSave> _conditionalWeakTable=new ConditionalWeakTable<object,ApiKeptSave>();

		public ApiKeptSave? Get(object saved) {
			return _conditionalWeakTable.TryGetValue(saved,out ApiKeptSave? apiKeptSave) ? apiKeptSave : null;
		}

		public void Keep(object saved,ApiKeptSave apiKeptSave) {
			_conditionalWeakTable.AddOrUpdate(saved,apiKeptSave);
		}

		public void Forget(object saved) {
			_conditionalWeakTable.Remove(saved);
		}
	}
}
