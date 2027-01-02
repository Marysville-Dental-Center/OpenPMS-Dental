// The claims that a 277's answers are about, and the status each gets (Etranss.ProcessIncomingReport). Several answers of a file may have one claim identifier: two claims, one claim told of twice, or
// the parts of a claim that the payer split.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>One answer of a 277 about a claim.</summary>
	public sealed class ClaimStatus277 {
		public X12ClaimMatch X12ClaimMatch { get; }
		///<summary>A=Accepted, R=Rejected, "": pending, or not known.</summary>
		public string AckCode { get; }
		///<summary>REF*1K.</summary>
		public string PayerClaimNumber { get; }
		///<summary>0: no claim, or more than one, fits.</summary>
		public long ClaimNum { get; private set; }

		private ClaimStatus277(X277 x277,int idx,string claimIdentifier,long etransNum) {
			string[] arrayClaimInfo=x277.GetClaimInfo(idx);
			x277.GetClaimDates(idx,out DateTime dateStart,out DateTime dateEnd);
			//GetClaimInfo gives NM103 (last name) first and NM104 (first name) second; they were stored the other way round, so a 277 whose TRN02 is not the claim's identifier never matched by name
			//and member number.
			X12ClaimMatch=new X12ClaimMatch { ClaimIdentifier=claimIdentifier,PatLname=arrayClaimInfo[0],PatFname=arrayClaimInfo[1],DateServiceStart=dateStart,DateServiceEnd=dateEnd,
				ClaimFee=(double)x277.GetClaimAmount(idx),SubscriberId=arrayClaimInfo[10],EtransNum=etransNum };
			AckCode=arrayClaimInfo[3];
			PayerClaimNumber=arrayClaimInfo[4];
		}

		///<summary>All answers of the file, in its order, each with its claim. funcGetClaims is Claims.GetClaimFromX12.</summary>
		public static List<ClaimStatus277> GetAll(X277 x277,long etransNum,Func<List<X12ClaimMatch>,List<long>?> funcGetClaims) {
			List<ClaimStatus277> listClaimStatuses=x277.GetClaimTrackingNumbers().Select((x,i) => new ClaimStatus277(x277,i,x,etransNum)).ToList();
			//Claims.GetClaimFromX12 takes those with one identifier for parts of one claim and adds their amounts. So each answer is asked about by itself: the first of every identifier together, then
			//the second of every identifier, and so on.
			foreach(IGrouping<int,ClaimStatus277> grouping in listClaimStatuses.GroupBy(x => x.X12ClaimMatch.ClaimIdentifier).SelectMany(x => x.Select((y,i) => (ClaimStatus:y,Place:i))).GroupBy(x => x.Place,x => x.ClaimStatus)) {
				Match(grouping.ToList(),funcGetClaims);
			}
			//Parts of one claim: none has a claim of its own, all are about one patient and day, and all say the same.
			foreach(List<ClaimStatus277> listParts in listClaimStatuses.GroupBy(x => x.X12ClaimMatch.ClaimIdentifier).Where(x => x.Key!="" && x.Key!="0").Select(x => x.ToList())) {
				if(listParts.Count>1 && listParts.All(x => x.ClaimNum==0) && listParts.Select(x => (x.AckCode,x.X12ClaimMatch.PatLname,x.X12ClaimMatch.PatFname,x.X12ClaimMatch.SubscriberId,
					x.X12ClaimMatch.DateServiceStart,x.X12ClaimMatch.DateServiceEnd)).Distinct().Count()==1)
				{
					Match(listParts,funcGetClaims);
				}
			}
			return listClaimStatuses;
		}

		private static void Match(List<ClaimStatus277> listClaimStatuses,Func<List<X12ClaimMatch>,List<long>?> funcGetClaims) {
			List<long>? listClaimNums=funcGetClaims(listClaimStatuses.Select(x => x.X12ClaimMatch).ToList());//lines up with what was asked; null: no day to look for
			for(int i=0;i<(listClaimNums?.Count??0);i++) {
				listClaimStatuses[i].ClaimNum=listClaimNums![i];
			}
		}

		///<summary>The claims by the status they get. Of several answers about one claim the last that says accepted or rejected counts, as of several files. "": only pending, or not known.</summary>
		public static Dictionary<string,List<long>> GetClaimNumsByAckCode(List<ClaimStatus277> listClaimStatuses) {
			return listClaimStatuses.Where(x => x.ClaimNum!=0).GroupBy(x => x.ClaimNum).GroupBy(x => x.LastOrDefault(y => y.AckCode!="")?.AckCode??"",x => x.Key).ToDictionary(x => x.Key,x => x.ToList());
		}
	}
}
