// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, section 3.15, "Credentials in programproperty"): the program link credentials that are stored as they were
// typed. Every reader of one goes through here, so a value stored encrypted (osd1$) works as well as plain text, and they can be encrypted later.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using CodeBase;

namespace OpenPmsDentalBusiness.VendorDirect.ProgramLinks {
	///<summary>The credentials of program links that no setup window of their own encrypts. Each comes from the cache, plain, and is never logged. As
	///ProgramProperties.GetPropVal, a missing row is an exception.</summary>
	public static class ProgramLinkSecrets {
		public const string DescCallFireKey="Key From CallFire";
		public const string DescDemandForceLicenseKey="Enter your DemandForce license key (required)";
		public const string DescDentalTekApiToken="Enter your API Token";
		public const string DescDivvyApiKey="API Key";
		public const string DescDivvyPassword="Password";

		public static string GetCallFireKey() {
			return Read(ProgramName.CallFire,DescCallFireKey);
		}

		public static string GetDemandForceLicenseKey() {
			return Read(ProgramName.DemandForce,DescDemandForceLicenseKey);
		}

		///<summary>"" when none is set: DentalTek then knows the caller by the Windows user.</summary>
		public static string GetDentalTekApiToken() {
			return Read(ProgramName.DentalTekSmartOfficePhone,DescDentalTekApiToken);
		}

		public static string GetDivvyApiKey() {
			return Read(ProgramName.Divvy,DescDivvyApiKey);
		}

		public static string GetDivvyPassword() {
			return Read(ProgramName.Divvy,DescDivvyPassword);
		}

		public static string GetPearlClientSecret() {
			return Read(ProgramName.Pearl,Bridges.Pearl.PEARL_CLIENT_SECRET_PROPERTY);
		}

		private static string Read(ProgramName programName,string desc) {
			return Secrets.TryDecrypt(ProgramProperties.GetPropVal(programName,desc));
		}
	}
}
