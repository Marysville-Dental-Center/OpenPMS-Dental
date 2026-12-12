// CH-PAYERCARRIER (docs/specs/consistency-fixes.md, section 2): Edit Carrier's line under Send Electronically while the OpenPMS API is the dental
// clearinghouse: claims sent electronically go to the API, which sends each one as the payer's channel order says; Payer... opens Edit Payer for
// the payer that serves the carrier (listClearinghousePayers by CarrierNum), or the line says no payer serves it yet. Send Electronically and
// the payer's channels are linked, not merged. Kept out of the window so it is testable without one; the log gets operation names and numbers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>The payer that serves a carrier, as read from the API: IsRead false when it could not be read (Message says why); PayerNum 0 when
	///none serves it.</summary>
	public sealed class CarrierPayer {
		public bool IsRead;
		public long PayerNum;
		public string PayerName="";
		public string Message="";

		///<summary>A carrier not saved yet: no payer serves it, nothing is asked.</summary>
		public static CarrierPayer ForNewCarrier() {
			return new CarrierPayer { IsRead=true };
		}
	}

	public static class OpenPmsApiCarrierPayer {
		public const string MessageSendLine="Claims sent electronically go to the OpenPMS API, which sends each one electronically, by fax or by mail "
			+"as the payer's channel order says.";
		public const string MessageNoPayer="No payer serves this carrier yet: the OpenPMS API makes one when a claim with its electronic ID is sent; "
			+"a carrier without one is added in Clearinghouse Payers.";

		///<summary>The line shows while the API is the dental clearinghouse and this computer has an API address (U8).</summary>
		public static bool IsLineShown() {
			return OpenPmsApiPayerList.IsApiDentalClearinghouse();
		}

		public static bool IsLineShown(EclaimsCommBridge? commBridgeDefaultDental,bool hasApiAddress) {
			return OpenPmsApiPayerList.IsApiDentalClearinghouse(commBridgeDefaultDental,hasApiAddress);
		}

		///<summary>Reads the payer that serves the carrier (off the UI thread). Never throws: a refusal or no answer comes back unread, with the API's
		///words.</summary>
		public static CarrierPayer Find(ClearinghouseApiClient clearinghouseApiClient,long carrierNum) {
			if(carrierNum<=0) {
				return CarrierPayer.ForNewCarrier();
			}
			try {
				ClearinghousePayer? clearinghousePayer=clearinghouseApiClient.ListPayersForCarrier(carrierNum)
					.FirstOrDefault(x => (x.CarrierNums??new System.Collections.Generic.List<long>()).Contains(carrierNum));
				return new CarrierPayer { IsRead=true,PayerNum=clearinghousePayer?.PayerNum??0,PayerName=clearinghousePayer?.Name??"" };
			}
			catch(ApiException ex) {
				ApiLog.Write("CH-PAYERCARRIER: the payer of carrier "+carrierNum.ToString(CultureInfo.InvariantCulture)+" not read ("
					+ex.Status.ToString(CultureInfo.InvariantCulture)+").");
				return new CarrierPayer { Message=ex.Message };
			}
			catch(ClearinghouseApiNotServedException ex) {
				ApiLog.Write("CH-PAYERCARRIER: the payers are not served.");
				return new CarrierPayer { Message=ex.Message };
			}
		}

		///<summary>The line: no payer serves the carrier (read and none), else the API's way of sending (also while unread or not read).</summary>
		public static string GetLineText(CarrierPayer? carrierPayer,Func<string,string> funcTranslate) {
			if(carrierPayer!=null && carrierPayer.IsRead && carrierPayer.PayerNum==0) {
				return funcTranslate(MessageNoPayer);
			}
			return funcTranslate(MessageSendLine);
		}

		///<summary>Payer... shows unless the carrier is known to have no payer (pressed while unread, it reads again).</summary>
		public static bool IsPayerButtonShown(CarrierPayer? carrierPayer) {
			return carrierPayer==null || !carrierPayer.IsRead || carrierPayer.PayerNum!=0;
		}
	}
}
