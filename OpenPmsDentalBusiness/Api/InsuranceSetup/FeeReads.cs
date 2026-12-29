// READS-SETUP (docs/port-notes/READS-SETUP.md, section 3): the fees of one procedure code, as Edit Procedure Code and its More show them, through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	public static class FeeReads {
		///<summary>The fees in effect today, by clinic and provider; those of clinics that the user may not use are left out. A code that is not stored yet has none.</summary>
		public static List<Fee> GetInEffect(long codeNum) {
			if(codeNum==0) {
				return new List<Fee>();
			}
			ApiOperation apiOperation=ApiOperations.GetProcedureCodeWhole;
			JsonObject jsonObject=SetupListCalls.SendOfRecord<JsonObject>(new ApiCall(apiOperation) { PathValues=SetupListCalls.Path("CodeNum",codeNum) },"procedure code");
			return (jsonObject[nameof(ProcedureCodeWhole.Fees)] as JsonArray??throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,nameof(ProcedureCodeWhole.Fees)))
				.Select(x => (Fee)ApiRowValues.FromRead(ApiRowTables.Get<Fee>(),x!.AsObject(),apiOperation.OperationId)).ToList();
		}
	}
}
