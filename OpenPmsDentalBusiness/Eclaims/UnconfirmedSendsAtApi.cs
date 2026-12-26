// LEGACY-SEND, slice LS-5 (docs/specs/legacy-claims-sending.md, section 8.4): claims of which nobody knows whether they went out (UnconfirmedSends), when they went to the OpenPMS API as the
// connection. It is the clearinghouse staff would have to ask, and it can say by the batch's number whether it has the batch, so it is asked instead of them where it answers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>What the OpenPMS API says of the claims in doubt that went to it. Claims of other connections are in none of the lists.</summary>
	public sealed class UnconfirmedSendsAtApi {
		///<summary>A try this young may still be on its way: that the API does not have the batch yet proves nothing.</summary>
		private static readonly TimeSpan _timeSpanTry=TimeSpan.FromMinutes(5);
		///<summary>The API has the batch and did not reject it: they went, and are not sent again.</summary>
		public List<long> ListClaimNumsTaken { get; }=new List<long>();
		///<summary>The API does not have the batch, or rejected it as a whole: nothing of it went, so there is no question.</summary>
		public List<long> ListClaimNumsNotTaken { get; }=new List<long>();
		///<summary>The API could not say: staff are asked, once.</summary>
		public List<long> ListClaimNumsNotKnown { get; }=new List<long>();
		public const string MessageTaken="The OpenPMS API has these claims already, so they are not sent again:";
		public const string MessageTakenThen="Open each claim and set Claim Status to Sent.";

		///<summary>Those of the claims whose newest transaction is a doubt about a batch to the OpenPMS API.</summary>
		public static List<Etrans> GetDoubts(List<Etrans> listHistory,Func<long,EclaimsCommBridge?> funcCommBridge) {
			return listHistory.Where(x => x.ClaimNum>0).GroupBy(x => x.ClaimNum).Select(x => x.OrderBy(y => y.DateTimeTrans).ThenBy(y => y.EtransNum).Last())
				.Where(x => (x.Note??"").StartsWith(UnconfirmedSends.NoteStart,StringComparison.Ordinal) && funcCommBridge(x.ClearingHouseNum)==EclaimsCommBridge.OpenPmsApi).ToList();
		}

		///<summary>Asks for each batch once. Not on the window's thread. Never throws for the API's failures. dateTimeNow: the database's time, as the transactions'.</summary>
		public static UnconfirmedSendsAtApi Read(ClearinghouseApiClient clearinghouseApiClient,List<Etrans> listEtransDoubts,DateTime dateTimeNow) {
			UnconfirmedSendsAtApi unconfirmedSendsAtApi=new UnconfirmedSendsAtApi();
			bool isAnswering=true;
			foreach(IGrouping<(long,int),Etrans> grouping in listEtransDoubts.GroupBy(x => (x.ClearingHouseNum,x.BatchNumber))) {
				Etrans etransFirst=grouping.OrderBy(x => x.DateTimeTrans).First();
				List<long> listClaimNums=grouping.Select(x => x.ClaimNum).ToList();
				bool isNumbered=etransFirst.BatchNumber!=0 && etransFirst.DateTimeTrans.Year>1880;
				ClearinghouseBatch? clearinghouseBatch=null;
				try {
					if(isAnswering && isNumbered) {
						clearinghouseBatch=clearinghouseApiClient.GetBatchTaken(etransFirst.BatchNumber,etransFirst.ClaimNum,PracticeClock.ToApiOrByThisComputer(etransFirst.DateTimeTrans)!.Value-_timeSpanTry);
					}
				}
				catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
					ApiLog.Write("LEGACY-SEND: whether the OpenPMS API has a batch in doubt was not read: "+ex.GetType().Name);
					isAnswering=false;
				}
				if(!isAnswering || !isNumbered || (clearinghouseBatch==null && dateTimeNow-grouping.Max(x => x.DateTimeTrans)<_timeSpanTry)) {
					unconfirmedSendsAtApi.ListClaimNumsNotKnown.AddRange(listClaimNums);
				}
				else if(clearinghouseBatch==null || clearinghouseBatch.AckCode=="Rejected") {
					unconfirmedSendsAtApi.ListClaimNumsNotTaken.AddRange(listClaimNums);
				}
				else {
					unconfirmedSendsAtApi.ListClaimNumsTaken.AddRange(listClaimNums);
				}
			}
			return unconfirmedSendsAtApi;
		}
	}
}
