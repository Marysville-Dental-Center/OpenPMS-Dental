// The check of X-Charge's saved cards in Database Maintenance (docs/port-notes/READS-L1.md): which cards X-Charge holds, the token of one, and whether X-Charge has the same card under it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.VendorDirect;

namespace OpenPmsDentalBusiness.Api.Ledger {
	///<summary>A saved card that X-Charge holds.</summary>
	public sealed class XChargeCheckCard {
		public long CreditCardNum { get; set; }
		public long PatNum { get; set; }
		public string LName { get; set; }="";
		public string FName { get; set; }="";
		public string CCNumberMasked { get; set; }="";
		public DateTime CCExpiration { get; set; }
		///<summary>Null when the list came through the OpenPMS API, which shows a token for one check at a time and not for the screen (GetToken).</summary>
		public string? Token { get; set; }
	}

	///<summary>What a check found out.</summary>
	public sealed class XChargeCheckResult {
		public int CountVerified { get; set; }
		///<summary>Only cards that were checked. One that was not reached, because the check stopped, is in neither.</summary>
		public List<XChargeCheckCard> ListInvalid { get; }=new List<XChargeCheckCard>();
	}

	public static class XChargeTokenCheck {
		private const int LIMIT=1000;

		///<summary>The numbers of the patient's saved cards now, to see which were deleted since the check. Not on the window's thread: throws ApiException.</summary>
		public static HashSet<long> GetNumsOfPatient(long patNum) {
			List<CreditCard> listCreditCards=ApiRouting.IsReadRouted(ApiArea.Ledger) ? SavedCards.ReadNow(patNum).ListCreditCards : CreditCards.Refresh(patNum);
			return listCreditCards.Select(x => x.CreditCardNum).ToHashSet();
		}

		///<summary>Every patient's cards, by their number. Not on the window's thread: throws ApiException.</summary>
		public static List<XChargeCheckCard> GetCards() {
			if(!ApiRouting.IsReadRouted(ApiArea.Ledger)) {
				List<CreditCard> listCreditCards=CreditCards.GetCardsWithTokenBySource(new List<CreditCardSource> { CreditCardSource.XServer,CreditCardSource.XServerPayConnect });
				Dictionary<long,Patient> dictPatients=Patients.GetLimForPats(listCreditCards.Select(x => x.PatNum).Distinct().ToList()).ToDictionary(x => x.PatNum);
				return listCreditCards.OrderBy(x => x.CreditCardNum).Select(x => {
					dictPatients.TryGetValue(x.PatNum,out Patient? patient);
					return new XChargeCheckCard { CreditCardNum=x.CreditCardNum,PatNum=x.PatNum,LName=patient?.LName??"",FName=patient?.FName??"",CCNumberMasked=CardNumberMask.Mask(x.CCNumberMasked),
						CCExpiration=x.CCExpiration,Token=x.XChargeToken };
				}).ToList();
			}
			List<XChargeCheckCard> listCards=new List<XChargeCheckCard>();
			while(true) {
				XChargeStoredCards xChargeStoredCards=SetupListCalls.Send<XChargeStoredCards>(new ApiCall(ApiOperations.ListCreditCardsStoredAtXCharge) { Query=new[] {
					new KeyValuePair<string,string>("Offset",listCards.Count.ToString(CultureInfo.InvariantCulture)),new KeyValuePair<string,string>("Limit",LIMIT.ToString(CultureInfo.InvariantCulture)) } }).Value!;
				listCards.AddRange(xChargeStoredCards.Items.Select(x => new XChargeCheckCard { CreditCardNum=x.CreditCardNum,PatNum=x.PatNum,LName=x.LName,FName=x.FName,CCNumberMasked=x.CCNumberMasked,
					CCExpiration=x.CCExpiration?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue }));
				if(xChargeStoredCards.Items.Count==0 || listCards.Count>=xChargeStoredCards.Count) {
					return listCards.GroupBy(x => x.CreditCardNum).Select(x => x.First()).ToList();//a card that was added or deleted meanwhile moves the pages
				}
			}
		}

		///<summary>The token under which X-Charge holds the card, for the question to X-Charge right after; "" when it holds it under none. Through the API each look has its line in the audit trail, and
		///nothing keeps it. Not on the window's thread: throws ApiException.</summary>
		public static string GetToken(XChargeCheckCard xChargeCheckCard) {
			if(xChargeCheckCard.Token!=null) {
				return xChargeCheckCard.Token;
			}
			try {
				return SetupListCalls.Send<XChargeToken>(new ApiCall(ApiOperations.ShowCreditCardXChargeToken) { PathValues=SetupListCalls.Path("CreditCardNum",xChargeCheckCard.CreditCardNum),
					IsAnswerSecret=true }).Value!.Token;
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code=="no_token") {
				return "";
			}
		}

		///<summary>Asks X-Charge for each card by its token. funcAsk: what X-Charge wrote about it, line by line; not called for a card without a token, which is invalid. actionProgress: how many are done.
		///Throws what funcAsk and the OpenPMS API throw; result has what was checked until then. Not on the window's thread.</summary>
		public static void Run(IReadOnlyList<XChargeCheckCard> listCards,Func<XChargeCheckCard,string,IEnumerable<string>> funcAsk,XChargeCheckResult result,CancellationToken cancellationToken=default,
			Action<int>? actionProgress=null)
		{
			for(int i=0;i<listCards.Count;i++) {
				cancellationToken.ThrowIfCancellationRequested();
				actionProgress?.Invoke(i);
				string token=GetToken(listCards[i]);
				if(token!="" && IsSameCard(listCards[i],funcAsk(listCards[i],token))) {
					result.CountVerified++;
				}
				else {
					result.ListInvalid.Add(listCards[i]);
				}
			}
		}

		///<summary>Whether what X-Charge wrote about the token is the card on file: the last four digits and the expiration.</summary>
		public static bool IsSameCard(XChargeCheckCard xChargeCheckCard,IEnumerable<string> enumerableLines) {
			string account="";
			string expiration="";
			foreach(string line in enumerableLines) {
				if(line.StartsWith("ACCOUNT=",StringComparison.Ordinal)) {
					account=line.Substring(8);
				}
				else if(line.StartsWith("EXPIRATION=",StringComparison.Ordinal)) {
					expiration=line.Substring(11);
				}
			}
			return xChargeCheckCard.CCNumberMasked.Length>4 && account.Length>4 && xChargeCheckCard.CCNumberMasked.Substring(xChargeCheckCard.CCNumberMasked.Length-4)==account.Substring(account.Length-4)
				&& xChargeCheckCard.CCExpiration.ToString("MMyy",CultureInfo.InvariantCulture)==expiration;
		}
	}
}
