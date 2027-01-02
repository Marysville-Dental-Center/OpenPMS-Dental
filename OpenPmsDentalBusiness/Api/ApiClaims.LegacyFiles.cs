// LEGACY-SEND with the claims read through the OpenPMS API (docs/port-notes/READS-RD6.md, section 18): the feature ClaimsLegacyFiles on /claims. The API checks the claims for the program's own
// connections as well (validateClaims) and makes the files that these hand over (beginLegacyClaimSend and beginLegacyRequest, WithFiles), so the program reads no claim for either.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness.Api {
	public static partial class ApiClaims {
		public const string FeatureLegacyFiles="ClaimsLegacyFiles";
		///<summary>beginLegacyClaimSend and beginLegacyRequest, 422: the API does not make this connection's format. Nothing was written.</summary>
		public const string CodeFormatNotMade="format_not_made";

		///<summary>Tests only: whether the API has the feature.</summary>
		public static Func<bool>? FuncIsLegacyFilesServedOverride { get; set; }

		///<summary>False for null (the capabilities could not be read).</summary>
		public static bool IsLegacyFilesServed(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion) && ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,FeatureLegacyFiles);
		}

		///<summary>The API knows Canada's rules for claims, and takes what the program sends to Canada's claim networks (docs/specs/canada-claims-program.md).</summary>
		public const string FeatureCanada="ClaimsCanada";

		///<summary>Tests only: whether the API has the feature.</summary>
		public static Func<bool>? FuncIsCanadaServedOverride { get; set; }

		///<summary>Throws ApiException when the API cannot be asked.</summary>
		public static bool IsCanadaServed() {
			if(FuncIsCanadaServedOverride!=null) {
				return FuncIsCanadaServedOverride();
			}
			SystemCapabilities? systemCapabilities=ApiConnection.GetCapabilitiesOpening();
			return systemCapabilities!=null && ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion) && ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,FeatureCanada);
		}

		///<summary>The program sends claims that the API keeps, this build reads the claims through the API, and the API makes the files. Otherwise the program reads, checks and writes them itself.
		///Throws ApiException when the API cannot be asked: the program does not read the claims from the database then.</summary>
		public static bool IsMakingTheFiles() {
			return ClaimsArea.ClaimReads.IsOn() && IsProgramSendingForApi() && (FuncIsLegacyFilesServedOverride?.Invoke()??IsLegacyFilesServed(ApiConnection.GetCapabilitiesOpening()));
		}

		///<summary>A save can answer with the claim's row of getClaimsToSend and what validateClaims finds on it. A server without it knows the header and not Parts, and refuses the save.</summary>
		public const string FeatureToSendValidation="ClaimsToSendValidation";

		///<summary>Tests only: whether the API has the feature.</summary>
		public static Func<bool>? FuncIsToSendValidationServedOverride { get; set; }

		///<summary>Throws ApiException when the API cannot be asked.</summary>
		public static bool IsToSendValidationServed() {
			if(FuncIsToSendValidationServedOverride!=null) {
				return FuncIsToSendValidationServedOverride();
			}
			SystemCapabilities? systemCapabilities=ApiConnection.GetCapabilitiesOpening();
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,FeatureToSendValidation);
		}

		///<summary>Whether validateClaims checks the claims that go out here, whoever sends them, in place of the program's own checks. Throws ApiException.</summary>
		public static bool IsCheckingTheClaims() {
			return ClaimsArea.ClaimReads.IsOn() && (IsSendingTheApis() || IsMakingTheFiles());
		}
	}
}
