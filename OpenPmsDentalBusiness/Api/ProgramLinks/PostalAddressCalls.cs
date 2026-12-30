// READS-SETUP (docs/port-notes/READS-SETUP.md, "Program links, and the last readers"): the postal service's address check by the OpenPMS API, which alone has the practice's Consumer Secret once the lists
// are read through it. This computer then asks the postal service nothing.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.ProgramLinks {
	///<summary>Each check may cost the practice something: a call is never sent again by itself. Refusals come as UspsApiException, as this computer's own calls gave them. Not on the window's thread.</summary>
	public static class PostalAddressCalls {
		///<summary>Longer than the server's own two calls of 15 seconds each.</summary>
		private static readonly TimeSpan _timeout=TimeSpan.FromSeconds(45);

		///<summary>Asks nothing.</summary>
		public static bool IsOn() {
			return ApiLists.IsOn();
		}

		///<summary>One address, as somebody saves it. What is too little to check is not sent.</summary>
		public static USPSAddressValidationResponse Check(Address address) {
			if(UspsAddressQuery.FromAddress(address,out string errorMessage)==null) {
				return new USPSAddressValidationResponse { ErrorMessage=errorMessage };
			}
			PostalAddressCheck postalAddressCheck=InWords(() => SetupListCalls.Send<PostalAddressCheck>(new ApiCall(ApiOperations.CheckPostalAddress) { Timeout=_timeout,
				Body=new CheckPostalAddressRequest { Address=address.Address1??"",Address2=address.Address2??"",City=address.City??"",State=address.State??"",Zip=address.Zip??"" } }).Value!);
			switch(postalAddressCheck.Result) {
				case "Found":
					break;
				case "NotFound":
				case "NotEnough":
					return new USPSAddressValidationResponse { ErrorMessage=postalAddressCheck.Message??"" };
				case "NotReadable":
					throw new UspsApiException(UspsErrorKind.BadRequest,0,postalAddressCheck.Message??"",postalAddressCheck.Message??"");
				default:
					throw ApiRowValues.MakeInvalidAnswer(ApiOperations.CheckPostalAddress.OperationId,nameof(postalAddressCheck.Result));
			}
			PostalAddress postalAddress=postalAddressCheck.Address??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.CheckPostalAddress.OperationId,nameof(postalAddressCheck.Address));
			string[] arrayZip=postalAddress.Zip.Split('-');
			return new USPSAddressValidationResponse {
				address=new USPSAddressValidationAddress { streetAddress=postalAddress.Address,secondaryAddress=postalAddress.Address2=="" ? null : postalAddress.Address2,city=postalAddress.City,
					state=postalAddress.State,ZIPCode=arrayZip[0],ZIPPlus4=arrayZip.Length>1 ? arrayZip[1] : null },
				additionalInfo=new USPSAddressValidationAdditionalInfo { DPVConfirmation=ToDpvConfirmation(postalAddressCheck.Confirmation).ToString() },
			};
		}

		private static EnumDPVConfirmation ToDpvConfirmation(string? confirmation) {
			switch(confirmation) {
				case "Confirmed": return EnumDPVConfirmation.Y;
				case "UnitMissing": return EnumDPVConfirmation.D;
				case "UnitNotConfirmed": return EnumDPVConfirmation.S;
				case "NotConfirmed": return EnumDPVConfirmation.N;
				default: return EnumDPVConfirmation.None;
			}
		}

		///<summary>The setup window's Test, with what is typed there; consumerSecret "" for the one that is stored. Returns when the account was accepted.</summary>
		public static void Test(string consumerKey,string consumerSecret,UspsEnvironment uspsEnvironment) {
			PostalAddressCheckTested postalAddressCheckTested=InWords(() => SetupListCalls.Send<PostalAddressCheckTested>(new ApiCall(ApiOperations.TestPostalAddressCheck) { Timeout=_timeout,
				Body=new TestPostalAddressCheckRequest { ConsumerKey=consumerKey,ConsumerSecret=consumerSecret=="" ? null : consumerSecret,Environment=uspsEnvironment.ToString() } }).Value!);
			if(!postalAddressCheckTested.IsAccepted) {
				throw new UspsApiException(UspsErrorKind.Credentials,0,"",postalAddressCheckTested.Reason??"");
			}
			UspsAddresses.ClearQuotaCooldown();
		}

		private static T InWords<T>(Func<T> func) {
			try {
				return func();
			}
			catch(ApiException ex) {
				UspsErrorKind uspsErrorKind=GetKind(ex.Code);
				if(uspsErrorKind==UspsErrorKind.Quota) {
					UspsAddresses.StartQuotaCooldown(DateTime.UtcNow);
				}
				ApiLog.Write("Postal address check: "+ex.ToLogLine());
				throw new UspsApiException(uspsErrorKind,ex.Status,"",SetupListRefusal.GetText(ex));//without the ApiException inside: ProgressWin throws the inner exception in its place
			}
		}

		private static UspsErrorKind GetKind(string code) {
			switch(code) {
				case "not_configured":
				case "address_check_off":
					return UspsErrorKind.NotConfigured;
				case "address_check_refused": return UspsErrorKind.Credentials;
				case "address_check_busy": return UspsErrorKind.Quota;
				default: return UspsErrorKind.Offline;
			}
		}
	}
}
