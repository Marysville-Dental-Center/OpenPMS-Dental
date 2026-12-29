// READS-SETUP (docs/port-notes/READS-SETUP.md, section 3): a referral source with its clinics and commlog entries, as Edit Referral opens, through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	public sealed class ReferralRead {
		///<summary>Of a source that is a patient the SSN can be masked: PatientFieldShown.</summary>
		public Referral Referral { get; private set; }=new Referral();
		public List<long> ClinicNums { get; private set; }=new List<long>();
		///<summary>By date and time.</summary>
		public List<Commlog> Commlogs { get; private set; }=new List<Commlog>();

		public static ReferralRead Get(long referralNum) {
			ApiOperation apiOperation=ApiOperations.GetReferralWhole;
			JsonObject jsonObject=SetupListCalls.Send<JsonObject>(new ApiCall(apiOperation) { PathValues=SetupListCalls.Path("ReferralNum",referralNum) }).Value!;
			return new ReferralRead {
				Referral=(Referral)ApiRowValues.FromRead(ApiRowTables.Get<Referral>(),jsonObject[nameof(ReferralWhole.Referral)] as JsonObject
					??throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,nameof(ReferralWhole.Referral)),apiOperation.OperationId),
				ClinicNums=GetArray(jsonObject,nameof(ReferralWhole.ClinicNums)).Select(x => x!.GetValue<long>()).ToList(),
				Commlogs=GetArray(jsonObject,nameof(ReferralWhole.Commlogs)).Select(x => (Commlog)ApiRowValues.FromRead(ApiRowTables.Get<Commlog>(),x!.AsObject(),apiOperation.OperationId))
					.OrderBy(x => x.CommDateTime).ToList(),
			};
		}

		private static JsonArray GetArray(JsonObject jsonObject,string name) {
			return jsonObject[name] as JsonArray??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetReferralWhole.OperationId,name);
		}
	}
}
