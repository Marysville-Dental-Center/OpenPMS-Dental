// READS-PAYMENTS, piece P11 (docs/port-notes/READS-PAYMENTS.md): the patient's customer number at PaySimple, for a card or bank account that staff type: the one call of PaySimple's that this computer makes
// itself. It stands among the patient's links; PatientSaves keeps a new one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	public static class PaySimpleCustomers {
		//FALLBACK until PatientLink's rows (listPatientLinks) are in the generated client: the operation written by hand.
		public static ApiOperation ListPatientLinks { get; }=new ApiOperation("listPatientLinks","GET","/patientlinks","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
			permission:"FamilyModule",typeRequest:null,typeResponse:typeof(JsonObject));

		///<summary>0 for none. Throws ODException, in words for staff, when it cannot be read: without it PaySimple would get the patient a second time, so nothing is sent then.</summary>
		public static long Get(long patNum) {
			if(patNum<=0) {
				return 0;
			}
			try {
				JsonObject jsonObject=SetupListCalls.Send<JsonObject>(new ApiCall(ListPatientLinks) { Query=new List<KeyValuePair<string,string>> { KeyValuePair.Create(nameof(PatientLink.PatNumFrom),patNum.ToString()),
					KeyValuePair.Create(nameof(PatientLink.LinkType),nameof(PatientLinkType.PaySimple)) } }).Value!;
				JsonArray jsonArray=jsonObject["Items"] as JsonArray??throw ApiRowValues.MakeInvalidAnswer(ListPatientLinks.OperationId,"Items");
				return jsonArray.Select(x => SetupListsApi.GetLong((x as JsonObject)?[nameof(PatientLink.PatNumTo)])).FirstOrDefault();
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-PAYMENTS: PaySimple's customer number of patient "+patNum+": "+ex.ToLogLine());
				throw new ODException(Lans.g("PaySimple","The patient's customer number at PaySimple can't be read, so nothing was sent to PaySimple.")+" "
					+(ex is ApiForbiddenException { IsPermissionNamed: false } ? Lans.g("PaySimple","The permission is missing:")+" "+GroupPermissions.GetDesc(EnumPermType.FamilyModule)+"." : ex.Message));
			}
		}
	}
}
