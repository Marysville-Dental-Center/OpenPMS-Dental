// READS-CLINICAL, section 8 (docs/port-notes/READS-CLINICAL.md): which group notes of a patient take text from this user, through the OpenPMS API: for a dictation that looks for its note, or opens one again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Procs {
	///<summary>What the signed-in user may do with one group note, by the service's own rules.</summary>
	public sealed class GroupNoteRight {
		public long ProcNum { get; }
		///<summary>Its text can be typed in. A signed one too, by whoever may edit it: its window asks before a signature goes.</summary>
		public bool MayChange { get; }
		///<summary>It is locked, and the user may add to it.</summary>
		public bool MayAppend { get; }
		public bool TakesText => MayChange || MayAppend;

		public GroupNoteRight(long procNum,bool mayChange,bool mayAppend) {
			ProcNum=procNum;
			MayChange=mayChange;
			MayAppend=mayAppend;
		}
	}

	public static class GroupNoteRights {
		public static bool IsOn() {
			return ProcedureRows.IsOn();
		}

		///<summary>The patient's group notes, those of one day when date is given. One question. Throws ApiException.</summary>
		public static List<GroupNoteRight> Read(long patNum,DateTime? date=null) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> { KeyValuePair.Create("PatNum",patNum.ToString(CultureInfo.InvariantCulture)) };
			if(date!=null) {
				string day=date.Value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
				listQuery.Add(KeyValuePair.Create("ProcDateFrom",day));
				listQuery.Add(KeyValuePair.Create("ProcDateTo",day));
			}
			JsonObject jsonObject=ProcedureCalls.Send<JsonObject>(new ApiCall(ApiOperations.ListProcedureGroupNotes) { Query=listQuery }).Value!;
			JsonArray jsonArray=jsonObject["Items"] as JsonArray??throw MakeInvalid("Items");
			return jsonArray.Select(x => new GroupNoteRight(Get<long>(x,"ProcNum"),Get<bool>(x,nameof(ProcedureGroupNoteListItemsItem.MayChange)),Get<bool>(x,nameof(ProcedureGroupNoteListItemsItem.MayAppend)))).ToList();
		}

		private static T Get<T>(JsonNode? jsonNode,string name) where T:struct {
			return (jsonNode as JsonObject)?[name] is JsonValue jsonValue && jsonValue.TryGetValue(out T value) ? value : throw MakeInvalid(name);
		}

		private static ApiException MakeInvalid(string what) {
			return ApiRowValues.MakeInvalidAnswer(ApiOperations.ListProcedureGroupNotes.OperationId,what);
		}
	}
}
