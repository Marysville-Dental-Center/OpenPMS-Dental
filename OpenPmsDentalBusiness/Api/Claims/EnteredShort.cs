// Finalized ERAs that pay more on a claim than stands there, with an OpenPMS API that lists them (feature EnteredShort on /etrans835s/List, docs/specs/era-typed-before.md): getEraList with EnteredShortOnly.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api.ClaimsArea {
	public static class EnteredShort {
		public const string Feature="EnteredShort";

		///<summary>Tests only: decides IsServed instead of the capabilities.</summary>
		public static Func<bool>? FuncIsServedOverride { get; set; }

		///<summary>An API without the feature refuses the question. Sends nothing, never throws.</summary>
		public static bool IsServed() {
			return FuncIsServedOverride?.Invoke()??(ApiConnection.GetCapabilities() is SystemCapabilities systemCapabilities && ApiRouting.IsFeatureServed(systemCapabilities,"/etrans835s/List",Feature));
		}

		///<summary>How it came about, as far as it can be known. "" for a kind that this build does not know.</summary>
		public static string GetTextKind(EraShortClaim eraShortClaim) {
			switch(eraShortClaim.Kind) {
				case "NotLinked":
					return Lans.g("TableEtrans835s","Typed by hand, not entered from the ERA");
				case "Linked":
					return Lans.g("TableEtrans835s","Entered from the ERA, and a payment was changed or a part is missing");
				case "SeveralEras":
					return string.Format(Lans.g("TableEtrans835s","{0} ERAs pay this claim; of which the money is missing isn't known"),eraShortClaim.EtransNums.Count);
				default:
					return "";
			}
		}
	}

	///<summary>A claim on which less stands than its ERAs pay, and the last of these ERAs.</summary>
	public sealed class EraShortRow {
		public OpenPmsDentalBusiness.Etrans Etrans { get; }
		public string CarrierName { get; }
		public EraShortClaim Claim { get; }

		public EraShortRow(OpenPmsDentalBusiness.Etrans etrans,string carrierName,EraShortClaim eraShortClaim) {
			Etrans=etrans;
			CarrierName=carrierName;
			Claim=eraShortClaim;
		}

		///<summary>Who said that the claim is right as it is. "": nobody.</summary>
		public string GetTextSettled() {
			return Claim.Settled==null ? "" : string.Format(Lans.g("TableEtrans835s","Right as it is: {0}, {1}"),Userods.GetName(Claim.Settled.UserNum),PracticeClock.FromApi(Claim.Settled.DateTime).ToShortDateString());
		}
	}

	///<summary>The sums over the claims of one answer, or of several: each claim is in one only.</summary>
	public sealed class EraShortSums {
		public int Claims { get; private set; }
		public decimal Missing { get; private set; }
		public int SettledClaims { get; private set; }
		public int TakenBackClaims { get; private set; }
		///<summary>One whose ERAs are in two answers is counted in both.</summary>
		public int UnreadableClaims { get; private set; }
		private int _countAnswers;

		public void Add(EraListDataEnteredShort eraListDataEnteredShort) {
			Claims+=eraListDataEnteredShort.Claims;
			Missing+=eraListDataEnteredShort.Missing;
			SettledClaims+=eraListDataEnteredShort.SettledClaims;
			TakenBackClaims+=eraListDataEnteredShort.TakenBackClaims;
			UnreadableClaims+=eraListDataEnteredShort.UnreadableClaims;
			_countAnswers++;
		}

		///<summary>What stands above the list, with what the list cannot know.</summary>
		public string GetText() {
			List<string> listTexts=new List<string>();
			listTexts.Add(Claims==0 && SettledClaims>0 ? Lans.g("FormEtrans835s","No claim is left to look at.")
				: Claims==0 ? Lans.g("FormEtrans835s","No claim in this list has less than its ERAs pay.")
				: Claims==1 ? string.Format(Lans.g("FormEtrans835s","1 claim has {0} less than its ERAs pay."),Missing.ToString("F"))
				: string.Format(Lans.g("FormEtrans835s","{0} claims have {1} less together than their ERAs pay."),Claims,Missing.ToString("F")));
			if(SettledClaims>0) {
				listTexts.Add(string.Format(Lans.g("FormEtrans835s","Not counted: {0} that somebody called right as it is."),SettledClaims));
			}
			if(TakenBackClaims>0) {
				listTexts.Add(string.Format(Lans.g("FormEtrans835s","Not listed: {0} with less only because staff typed a payment below 0."),TakenBackClaims));
			}
			if(UnreadableClaims>0) {
				listTexts.Add(string.Format(_countAnswers>1 ? Lans.g("FormEtrans835s","Of up to {0} more it isn't known, because an amount can't be read.") : Lans.g("FormEtrans835s","Of {0} more it isn't known, because an amount can't be read."),
					UnreadableClaims));
			}
			if(Claims+SettledClaims>0) {
				listTexts.Add(Lans.g("FormEtrans835s","Money that the payer took back on paper, or that was taken back by an adjustment, stands in no ERA: look at the claim before you enter anything."));
			}
			return string.Join(" ",listTexts);
		}
	}
}
