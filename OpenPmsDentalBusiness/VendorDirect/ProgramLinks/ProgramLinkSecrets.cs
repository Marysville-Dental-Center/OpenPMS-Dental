// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, section 3.15, "Credentials in programproperty"): the program link credentials that are stored as they were
// typed. Every reader of one goes through here, so a value stored encrypted (osd1$) works as well as plain text, and they can be encrypted later.
// READS-SETUP (docs/port-notes/READS-SETUP.md, section 13): the list from the OpenPMS API tells none of them, marked or not. For a call that this computer makes, the service is asked for it each time.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using CodeBase;
using OpenPmsDentalBusiness.Api.SetupLists;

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
			return ReadOrBlank(ProgramName.CallFire,DescCallFireKey);
		}

		///<summary>For the file that the program on this computer takes over. Asks the OpenPMS API when it was not told, so not on the window's thread; throws ApiException then.</summary>
		public static string GetDemandForceLicenseKey() {
			return ReadOrAsk(ProgramName.DemandForce,DescDemandForceLicenseKey);
		}

		///<summary>False when it was not told: the OpenPMS API asks DentalTek then (PhoneCallCalls), and nobody asks for the token. "" for none.</summary>
		public static bool TryGetDentalTekApiToken(out string apiToken) {
			bool isTold=!IsNotTold(ProgramName.DentalTekSmartOfficePhone,DescDentalTekApiToken,out _);
			apiToken=isTold ? Read(ProgramName.DentalTekSmartOfficePhone,DescDentalTekApiToken) : "";
			return isTold;
		}

		public static string GetDivvyApiKey() {
			return ReadOrBlank(ProgramName.Divvy,DescDivvyApiKey);
		}

		public static string GetDivvyPassword() {
			return ReadOrBlank(ProgramName.Divvy,DescDivvyPassword);
		}

		///<summary>False when it was not told: the OpenPMS API signs in at Pearl then and answers a token (ProgramLinkCredentialCalls.AskForToken), and nobody asks for the secret.</summary>
		public static bool TryGetPearlClientSecret(out string clientSecret) {
			bool isTold=!IsNotTold(ProgramName.Pearl,Bridges.Pearl.PEARL_CLIENT_SECRET_PROPERTY,out _);
			clientSecret=isTold ? Read(ProgramName.Pearl,Bridges.Pearl.PEARL_CLIENT_SECRET_PROPERTY) : "";
			return isTold;
		}

		private static string Read(ProgramName programName,string desc) {
			return Secrets.TryDecrypt(ProgramProperties.GetPropVal(programName,desc));
		}

		private static bool IsNotTold(ProgramName programName,string desc,out long programNum) {
			programNum=Programs.GetCur(programName)?.ProgramNum??0;
			return programNum!=0 && ProgramLinkCredentialCalls.IsNotTold(programNum,desc,0);
		}

		///<summary>For a connection that is still to be rebuilt (O-10): it sends nothing yet and says so, whatever the key is.</summary>
		private static string ReadOrBlank(ProgramName programName,string desc) {
			return IsNotTold(programName,desc,out _) ? "" : Read(programName,desc);
		}

		private static string ReadOrAsk(ProgramName programName,string desc) {
			return IsNotTold(programName,desc,out long programNum) ? ProgramLinkCredentialCalls.Show(programNum,0).ApiKey??"" : Read(programName,desc);
		}
	}
}
