// READS-L1 (docs/port-notes/READS-L1.md, "Credentials of program links"): the credentials of a program link for one call that this computer makes itself. The list of the links' settings says that one is
// stored, never what it is. Asked for each call anew and kept nowhere, not in memory either: each answer has its own line in the audit trail.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	public static class ProgramLinkCredentialCalls {
		///<summary>Whether the setting of exactly this clinic (0 for the practice) came without its value, so that whoever needs it asks for it with Show. False for one that is known here, also when it is
		///empty, and for one that is not there.</summary>
		public static bool IsNotTold(long programNum,string propertyDesc,long clinicNum) {
			ProgramProperty? programProperty=ProgramProperties.GetWhere(x => x.ProgramNum==programNum && x.PropertyDesc==propertyDesc && x.ClinicNum==clinicNum).FirstOrDefault();
			return programProperty!=null && !programProperty.IsValueTold();
		}

		///<summary>X-Charge doesn't hold the saved card that was named: under no token, or it is another company's.</summary>
		public static bool IsCardNotHeld(ApiException apiException) {
			return apiException.Status==409 && (apiException.Code=="no_token" || apiException.Code=="other_source");
		}

		///<summary>The credentials, for the call that is made with them right after. Not on the window's thread. X-Charge, EdgeExpress and PaySimple need the card transaction that was started
		///(cardTransactionNum), or X-Charge the saved card (creditCardNum); PreXion, Dental Studio, Clerri and DemandForce neither. The other links' calls are the server's own. Throws ApiException.</summary>
		public static ProgramLinkCredentials Show(long programNum,long clinicNum,long cardTransactionNum=0,long creditCardNum=0) {
			ShowProgramLinkCredentialsRequest showProgramLinkCredentialsRequest=new ShowProgramLinkCredentialsRequest { ClinicNum=clinicNum };
			if(cardTransactionNum!=0) {
				showProgramLinkCredentialsRequest.CardTransactionNum=cardTransactionNum;
			}
			if(creditCardNum!=0) {
				showProgramLinkCredentialsRequest.CreditCardNum=creditCardNum;
			}
			return SetupListCalls.Send<ProgramLinkCredentials>(new ApiCall(ApiOperations.ShowProgramLinkCredentials) { PathValues=SetupListCalls.Path("ProgramNum",programNum),
				Body=showProgramLinkCredentialsRequest,IsAnswerSecret=true }).Value!;
		}

		///<summary>XVWeb: the server signs in there and answers the token for the address that is opened right after. Not on the window's thread. Throws ApiException.</summary>
		public static string GetToken(long programNum) {
			return AskForToken(programNum,wasRefused:false).Token;
		}

		///<summary>Pearl: a token for some days, with its type and its end. The caller keeps it in memory alone, until an hour before its end. wasRefused: Pearl didn't take the one that was answered before.
		///As GetToken else.</summary>
		public static ProgramLinkToken AskForToken(long programNum,bool wasRefused) {
			return SetupListCalls.Send<ProgramLinkToken>(new ApiCall(ApiOperations.GetProgramLinkToken) { PathValues=SetupListCalls.Path("ProgramNum",programNum),IsAnswerSecret=true,
				Body=new GetProgramLinkTokenRequest { WasRefused=wasRefused ? true : (bool?)null } }).Value!;
		}

		///<summary>For the user: a server from before this link got its credentials there says that it has none; else the server's own words.</summary>
		public static string GetText(ApiException apiException) {
			return apiException.Status==404 || (apiException.Status==409 && (apiException.Code=="by_server" || apiException.Code=="no_token"))
				? Lans.g("ProgramLinks","The OpenPMS API server doesn't know this program link's credentials yet. It has to be updated first.") : SetupListRefusal.GetText(apiException);
		}
	}
}
