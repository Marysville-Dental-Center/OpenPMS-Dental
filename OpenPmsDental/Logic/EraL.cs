// READS-DEPOSITS, part 2 (docs/port-notes/READS-DEPOSITS.md, sections 6 and 8): what the ERA's windows ask of the OpenPMS API while somebody waits for it. Off in this build, where the database is read
// and the payer's message is taken apart on this computer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using Etrans=OpenPmsDentalBusiness.Etrans;

namespace OpenPmsDental {
	public static class EraL {
		public static bool IsReadThroughApi => InsurancePaymentReads.IsOn();

		///<summary>Runs func beside a progress window. Null: the user stopped it, or it failed, which was said.</summary>
		public static T? Wait<T>(string text,Func<T?> func) where T:class {
			T? answer=null;
			try {
				if(!ClaimL.RunWaiting(text,true,null,() => answer=func())) {
					return null;
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-DEPOSITS: an ERA was not read: "+ex.ToLogLine());
				MessageBox.Show(ex.Message);
				return null;
			}
			return answer;
		}

		///<summary>The ERA for paper, which has the numbers of its persons whole; what the windows have is masked. Null: it could not be read, which was said: nothing is printed.</summary>
		public static X835? GetForPaper(X835 x835) {
			if(x835.QuestionOfApi==null) {
				return x835;
			}
			EraQuestion eraQuestion=new EraQuestion(x835.QuestionOfApi.EtransNum,x835.QuestionOfApi.TransactionSet,isForPrint:true);
			EraRead? eraRead=Wait(Lan.g("X835","Reading the ERA..."),() => EraReads.Read(eraQuestion)??throw EraReads.MakeGone());
			return eraRead?.X835;
		}

		///<summary>The same claim of the ERA for paper, with its ERA. Null as GetForPaper.</summary>
		public static Hx835_Claim? GetForPaper(Hx835_Claim hx835_Claim) {
			return GetForPaper(hx835_Claim.Era)?.ListClaimsPaid.Find(x => x.ClpSegmentIndex==hx835_Claim.ClpSegmentIndex);
		}

		///<summary>The message as the payer sent it. Null: it could not be read, which was said.</summary>
		public static string? GetMessageText(Etrans etrans) {
			return Wait(Lan.g("X835","Reading the ERA..."),() => EraReads.ReadMessageText(etrans.EtransMessageTextNum));
		}

		///<summary>The ERAs of the claims, each once, for the windows that open or list them. isMatchedOnly: without those that only name a claim. Null: they could not be read, which was said.</summary>
		public static List<Etrans>? GetErasOfClaims(List<long> listClaimNums,bool isMatchedOnly) {
			List<ErasOfClaimsItemsItem>? listItems=Wait(Lan.g("X835","Looking for the ERAs..."),() => EraReads.ReadErasOfClaims(listClaimNums));
			return listItems?.Where(x => x.IsMatched || !isMatchedOnly).GroupBy(x => x.EtransNum).Select(x => x.First())
				.Select(x => new Etrans { EtransNum=x.EtransNum,Etype=EtransType.ERA_835,CarrierNameRaw=x.PayerName,DateTimeTrans=PracticeClock.FromApi(x.DateTimeTrans),Note=x.Note }).ToList();
		}
	}
}
