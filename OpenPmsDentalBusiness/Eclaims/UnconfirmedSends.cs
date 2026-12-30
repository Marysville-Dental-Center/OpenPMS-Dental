// LEGACY-SEND, slice LS-0 (docs/specs/legacy-claims-sending.md, section 13): claims of which nobody knows whether they went out, because the program's
// own connection failed after it had handed them over. They are not marked sent, and they are not ordinary waiting claims either: each gets its
// transaction (etrans) with a note that starts with NoteStart, so a later acknowledgment, 277 or ERA still finds it, Send Claims warns on the claim,
// and a person is asked before it is sent again. The program never sends one again by itself. The next send, print or mailing of the claim is newer
// than the noted transaction and ends it. Only the program's own sending writes and asks this; the OpenPMS API's sending has its own rules.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace OpenPmsDentalBusiness.Eclaims {
	public static class UnconfirmedSends {
		///<summary>Stored: how the note of such a claim's transaction begins. Never translated, so it is found in every language.</summary>
		public const string NoteStart="May have been sent";
		///<summary>The transactions that say a claim went out, on whatever way.</summary>
		private static readonly EtransType[] _arrayEtransTypes=new[] { EtransType.ClaimSent,EtransType.ClaimPrinted,EtransType.Claim_CA,EtransType.Claim_Ren,
			EtransType.Predeterm_CA,EtransType.ClaimCOB_CA,EtransType.Claim_Ramq };

		///<summary>The note of the transaction.</summary>
		public static string GetNote(string whereToLook) {
			return NoteStart+", not confirmed. "+whereToLook;
		}

		///<summary>What staff read when a batch ends this way. That a claim is not listed proves nothing: it may be listed later (owner, 2026-12-24). batchText names the batch as the clearinghouse shows it.</summary>
		public static string GetMessage(int countClaims,string reason,string batchText) {
			string message=countClaims==1 ? Lans.g("Eclaims","It is not known whether this claim was sent.") : Lans.g("Eclaims","It is not known whether these claims were sent.");
			if(!string.IsNullOrWhiteSpace(reason)) {
				message+="\r\n"+reason.Trim();
			}
			return message+"\r\n\r\n"+Lans.g("Eclaims","Do not send again yet. First look with the clearinghouse, on its website or in its reports, for")+" "+batchText+".\r\n"
				+Lans.g("Eclaims","If it is there: open each claim and set Claim Status to Sent.")+"\r\n"
				+Lans.g("Eclaims","If it is not there: ask the clearinghouse before you send again. Send Claims marks these claims with a warning.");
		}

		///<summary>Records a batch that ended this way: the message text, and for each claim its transaction with the batch number and the note. The
		///claims themselves are not changed. Written before the hand-over as well, so that a program or computer that stops in the middle leaves the claims in doubt, not as if they had
		///never gone; Remove once it is known. Returns the transactions.</summary>
		public static List<Etrans> Record(long hqClearinghouseNum,List<ClaimSendQueueItem> listClaimSendQueueItems,EtransType etransType,int batchNum,string messageText,
			string whereToLook,long userNum)
		{
			Meth.NoCheckMiddleTierRole();
			EtransMessageText etransMessageText=new EtransMessageText();
			etransMessageText.MessageText=messageText;
			EtransMessageTexts.Insert(etransMessageText);
			List<Etrans> listEtrans=new List<Etrans>();
			foreach(ClaimSendQueueItem claimSendQueueItem in listClaimSendQueueItems) {
				Etrans etrans=Etranss.CreateEtransForClaim(claimSendQueueItem.ClaimNum,claimSendQueueItem.PatNum,hqClearinghouseNum,etransType,batchNum,userNum);
				etrans.EtransMessageTextNum=etransMessageText.EtransMessageTextNum;
				etrans.Note=GetNote(whereToLook);
				Etranss.Insert(etrans);
				listEtrans.Add(etrans);
			}
			return listEtrans;
		}

		///<summary>It is known what became of the batch: what was recorded before its hand-over goes. The claims have the transactions of the send, or it never went.</summary>
		public static void Remove(List<Etrans> listEtrans) {
			Meth.NoCheckMiddleTierRole();
			foreach(Etrans etrans in listEtrans) {
				Etranss.Delete(etrans.EtransNum);
			}
			if(listEtrans.Count>0) {
				EtransMessageTexts.Delete(listEtrans[0].EtransMessageTextNum);
			}
		}

		///<summary>Those of the claims whose newest transaction says nobody knows, with when it was tried.</summary>
		public static SerializableDictionary<long,DateTime> GetForClaims(List<long> listClaimNums) {
			if(listClaimNums.Count==0) {
				return new SerializableDictionary<long,DateTime>();
			}
			SerializableDictionary<long,DateTime> dictUnconfirmed=new SerializableDictionary<long,DateTime>();
			void Add(long claimNum,string? note,DateTime dateTimeTrans) {
				dictUnconfirmed.Remove(claimNum);//a newer transaction ends an older one's doubt
				if((note??"").StartsWith(NoteStart,StringComparison.Ordinal)) {
					dictUnconfirmed[claimNum]=dateTimeTrans;
				}
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Claims)) {//API-READS: throws when the API does not answer, since a claim is sent again by it
				foreach(Etrans etrans in Api.Rows.ApiRows.List(new Api.Rows.EtransFilter { ClaimNums=listClaimNums.Distinct().ToList() }).Where(x => _arrayEtransTypes.Contains(x.Etype)).OrderBy(x => x.DateTimeTrans).ThenBy(x => x.EtransNum)) {
					Add(etrans.ClaimNum,etrans.Note,etrans.DateTimeTrans);
				}
				return dictUnconfirmed;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<SerializableDictionary<long,DateTime>>(MethodBase.GetCurrentMethod()!,listClaimNums);
			}
			string command="SELECT EtransNum,ClaimNum,DateTimeTrans,Note FROM etrans WHERE ClaimNum IN ("+string.Join(",",listClaimNums.Select(x => POut.Long(x)))+") "
				+"AND Etype IN ("+string.Join(",",_arrayEtransTypes.Select(x => POut.Int((int)x)))+") ORDER BY DateTimeTrans,EtransNum";
			foreach(DataRow dataRow in Db.GetTable(command).Rows) {
				Add(PIn.Long(dataRow["ClaimNum"].ToString()),dataRow["Note"].ToString(),PIn.DateT(dataRow["DateTimeTrans"].ToString()));
			}
			return dictUnconfirmed;
		}

		private const string WarningEnd="Ask the clearinghouse before sending again even if it is not listed there.";

		///<summary>LEGACY-SEND, slice LS-6: the warnings without GetWarning's: Insurance Claims shows the OpenPMS API's own state of the claim instead, which says the same.</summary>
		public static string RemoveWarning(string? warnings) {
			string text=warnings??"";
			int index=text.IndexOf(Lans.g("Eclaims","May have been sent")+" ",StringComparison.Ordinal);
			string end=Lans.g("Eclaims",WarningEnd);
			int indexEnd=index<0 ? -1 : text.IndexOf(end,index,StringComparison.Ordinal);
			if(indexEnd<0) {
				return text;
			}
			string before=text.Substring(0,index);
			string after=text.Substring(indexEnd+end.Length);
			return before+(after.StartsWith(", ",StringComparison.Ordinal) ? after.Substring(2) : after);
		}

		///<summary>The warning Send Claims shows on the claim, short. Not listed yet is not "not arrived" (owner, 2026-12-24). No comma: some windows split the warnings at commas.</summary>
		public static string GetWarning(DateTime dateTimeTried) {
			return Lans.g("Eclaims","May have been sent")+" "+dateTimeTried.ToString("g",CultureInfo.CurrentCulture)+". "
				+Lans.g("Eclaims",WarningEnd);
		}

		///<summary>Puts the warning first on the waiting claims it concerns.</summary>
		public static void AddWarnings(IReadOnlyCollection<ClaimSendQueueItem> collectionClaimSendQueueItems) {
			SerializableDictionary<long,DateTime> dictUnconfirmed=GetForClaims(collectionClaimSendQueueItems.Where(x => IsWaiting(x.ClaimStatus)).Select(x => x.ClaimNum).ToList());
			foreach(ClaimSendQueueItem claimSendQueueItem in collectionClaimSendQueueItems) {
				if(!dictUnconfirmed.TryGetValue(claimSendQueueItem.ClaimNum,out DateTime dateTimeTried)) {
					continue;
				}
				string warning=GetWarning(dateTimeTried);
				if((claimSendQueueItem.Warnings??"").Contains(warning)) {
					continue;
				}
				claimSendQueueItem.Warnings=warning+(string.IsNullOrEmpty(claimSendQueueItem.Warnings) ? "" : ", "+claimSendQueueItem.Warnings);
			}
		}

		///<summary>Of the claims that wait to be sent.</summary>
		public static SerializableDictionary<long,DateTime> ReadUnconfirmed(List<ClaimSendQueueItem> listClaimSendQueueItems) {
			return GetForClaims(listClaimSendQueueItems.Where(x => IsWaiting(x.ClaimStatus)).Select(x => x.ClaimNum).ToList());
		}

		private static bool IsWaiting(string claimStatus) {
			return claimStatus=="W" || claimStatus=="P";
		}

		///<summary>What a person is asked before claims of this kind are sent again: which ones, and what to look at first. "" when none is. funcGetOpen (LEGACY-SEND, slice LS-4): those of
		///the claims whose doubt the OpenPMS API keeps itself: it refuses them until a person settled it, so they are not asked about. Asked only when a claim is in doubt.
		///dictUnconfirmed: what ReadUnconfirmed gave. Null: it is read here.</summary>
		public static string GetQuestion(List<ClaimSendQueueItem> listClaimSendQueueItems,Func<List<long>,HashSet<long>>? funcGetOpen=null,SerializableDictionary<long,DateTime>? dictUnconfirmed=null) {
			dictUnconfirmed??=ReadUnconfirmed(listClaimSendQueueItems);
			List<ClaimSendQueueItem> listUnconfirmed=listClaimSendQueueItems.FindAll(x => dictUnconfirmed.ContainsKey(x.ClaimNum));
			if(listUnconfirmed.Count>0 && funcGetOpen!=null) {
				HashSet<long> hashSetOpen=funcGetOpen(listUnconfirmed.Select(x => x.ClaimNum).ToList());
				listUnconfirmed.RemoveAll(x => hashSetOpen.Contains(x.ClaimNum));
			}
			if(listUnconfirmed.Count==0) {
				return "";
			}
			return Lans.g("Eclaims","It is not known whether these claims went out already:")+"\r\n"
				+string.Join("\r\n",listUnconfirmed.Select(x => x.PatName+", "+x.DateService.ToShortDateString()+(string.IsNullOrWhiteSpace(x.Carrier) ? "" : ", "+x.Carrier)
					+" ("+Lans.g("Eclaims","tried")+" "+dictUnconfirmed[x.ClaimNum].ToString("g",CultureInfo.CurrentCulture)+")"))+"\r\n\r\n"
				+Lans.g("Eclaims","If one did, the insurance gets it twice. A claim that is not listed yet may still have arrived.")+" "
				+Lans.g("Eclaims","Did the clearinghouse say that it does not have them? Yes sends them now.");
		}
	}
}
