// READS-L1 (docs/port-notes/READS-L1.md, "Credentials of program links"): the credentials of a program link for one call that this computer makes itself. The list of the links' settings says that one is
// stored, never what it is. Asked for each call anew and kept nowhere, not in memory either: each answer has its own line in the audit trail.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	public static class ProgramLinkCredentialCalls {
		///<summary>The links with calls that only the server may make and has no operation for yet: this computer gets no credentials for them. While there is one, the lists with the program links'
		///settings (ApiArea.ReferenceData) are not read through the API, unless the owner decides otherwise (ProgramLinkCredentialTests holds it, and the table of READS-L1.md to this list).</summary>
		public static IReadOnlyList<string> NotServed { get; }=new[] {
			"X-Web",//a sale, saving and removing a card
			"EdgeExpress's web page",
			"PayConnect at the desk, its payment form and its terminals",
			"PaySimple at the desk",//a sale on a saved card or bank account, removing one
			"Global Payments V2 at the desk, and the test in its setup",//a sale, a refund at the terminal, saving and removing a card
		};

		///<summary>Why the program links can't be read through the API with these areas; "" when they can, or are not.</summary>
		public static string GetReasonNotToRead(IReadOnlyList<ApiArea> listAreasRead,IReadOnlyList<string> listNotServed) {
			return listAreasRead.Contains(ApiArea.ReferenceData) && listNotServed.Count>0 ? "The server has no operation yet for the calls of: "+string.Join("; ",listNotServed) : "";
		}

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
		///(cardTransactionNum), or X-Charge the saved card (creditCardNum); PreXion, Dental Studio and Clerri neither. The other links' calls are the server's own. Throws ApiException.</summary>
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
	}
}
