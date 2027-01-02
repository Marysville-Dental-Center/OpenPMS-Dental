// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, 3.7 and S10): the carriers' saves that are more than a row, through the OpenPMS API: the one with these
// details, found or made, and carriers combined into one. The API writes the logs and tells the other computers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	public static class CarrierCalls {
		///<summary>The nine fields a plan's window edits, by which a carrier is found.</summary>
		public static InsPlanEditCarrier ToDetails(Carrier carrier) {
			return new InsPlanEditCarrier { CarrierName=carrier.CarrierName??"",Address=carrier.Address??"",Address2=carrier.Address2??"",City=carrier.City??"",
				State=carrier.State??"",Zip=carrier.Zip??"",Phone=carrier.Phone??"",ElectID=carrier.ElectID??"",NoSendElect=carrier.NoSendElect.ToString() };
		}

		///<summary>Carriers.GetIdentical: the carrier with these details, or a new one that takes the other fields of carrierOld.</summary>
		public static Carrier FindOrCreate(Carrier carrier,Carrier? carrierOld) {
			JsonObject jsonObject=InsuranceCalls.ToBody(ToDetails(carrier));
			if(carrierOld!=null && carrierOld.CarrierNum!=0) {
				jsonObject[nameof(FindOrCreateCarrierRequest.FromCarrierNum)]=carrierOld.CarrierNum;
			}
			jsonObject[nameof(FindOrCreateCarrierRequest.Create)]=true;
			return InsuranceCalls.FromJson<Carrier>(InsuranceCalls.Post<JsonObject>(ApiOperations.FindOrCreateCarrier,jsonObject),ApiOperations.FindOrCreateCarrier);
		}

		///<summary>Carriers.Combine. Returns the API's reasons for the carriers that were kept, a line each.</summary>
		public static List<string> Combine(List<long> listCarrierNums,long carrierNumKept) {
			CarrierCombineResult carrierCombineResult=InsuranceCalls.SayingWhatIsGone("carriers",() => InsuranceCalls.Post<CarrierCombineResult>(ApiOperations.CombineCarriers,
				new CombineCarriersRequest { CarrierNums=listCarrierNums.Where(x => x!=carrierNumKept).Distinct().ToList(),
					ETags=Rows.ShownRecords.GetETags<Carrier>(ApiOperations.CombineCarriers,"carrier",listCarrierNums.Append(carrierNumKept)) },nameof(Carrier.CarrierNum),carrierNumKept,
				InsuranceCalls.TimeoutMany));
			return carrierCombineResult.Refused.Select(x => x.Reason).ToList();
		}
	}
}
