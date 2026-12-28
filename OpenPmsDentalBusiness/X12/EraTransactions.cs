// Which payment (transaction set, ST to SE) of an 835 file an etrans row stands for (docs/port-notes/READS-DEPOSITS.md, part 4). The number in ST02 may repeat in a file, and does as soon as the
// file has more than one group (GS) or interchange (ISA), so a later one with the same number is told by its count, in etrans.TranSetId835: "0002", "0002 (2)". The OpenPMS API writes and reads the
// same text.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public static class EraTransactions {
		///<summary>The payments of all groups and interchanges, in the order of the file. Groups that are not 835 are left out.</summary>
		public static List<X12Transaction> GetAll(X12object x12object) {
			return (x12object.FunctGroups??new List<X12FunctionalGroup>()).Where(IsGroup835).SelectMany(x => x.Transactions??new List<X12Transaction>()).ToList();
		}

		///<summary>GS01 (guide page 279).</summary>
		public static bool IsGroup835(X12FunctionalGroup x12FunctionalGroup) {
			return x12FunctionalGroup.Header.Get(1)=="HP";
		}

		///<summary>What etrans.TranSetId835 holds for each of them, in the same order: ST02, and for a later one with the same number also which one it is.</summary>
		public static List<string> GetIds(List<X12Transaction> listX12Transactions) {
			List<string> listIds=new List<string>();
			foreach(X12Transaction x12Transaction in listX12Transactions) {
				string number=x12Transaction.Header.Get(2);
				string id=number;
				for(int i=2;listIds.Contains(id);i++) {
					id=number+" ("+i.ToString(CultureInfo.InvariantCulture)+")";
				}
				listIds.Add(id);
			}
			return listIds;
		}

		///<summary>The place of the row's payment in the file. The first one when the row does not say which: a row of 14.2 and older stands for the whole file.
		///countSameNumber: how many payments have the row's number when it can't be told which of them the row stands for, else 0.</summary>
		public static int GetIndex(List<X12Transaction> listX12Transactions,Etrans? etrans,string? tranSetId,out int countSameNumber) {
			countSameNumber=0;
			List<string> listIds=GetIds(listX12Transactions);
			int idx=listIds.IndexOf(tranSetId??"");
			if(idx<0) {
				return 0;
			}
			int count=listX12Transactions.Count(x => x.Header.Get(2)==tranSetId);
			if(count<2 || etrans==null || etrans.EtransNum==0 || etrans.EtransMessageTextNum==0 || etrans.TranSetId835!=tranSetId) {//The usual case. Or not stored yet, or picked from the list.
				return idx;
			}
			int nth=GetNth(tranSetId!,count,etrans.EtransNum,Etranss.GetErasOfMessage(etrans.EtransMessageTextNum),PrefC.RandomKeys);
			if(nth<0) {
				countSameNumber=count;
				return idx;
			}
			return listX12Transactions.Select((x,i) => (Number:x.Header.Get(2),Index:i)).Where(x => x.Number==tranSetId).ElementAt(nth).Index;
		}

		///<summary>For a row with a number that count payments of the file have: which of them it stands for, or -1 when that can't be told. Rows of before the count was stored all have the plain number;
		///they were made in the order of the file, which can be told as long as all of them are there and their keys count up.</summary>
		public static int GetNth(string number,int count,long etransNum,List<Etrans> listEtransOfMessage,bool isRandomKeys) {
			if(listEtransOfMessage.Any(x => x.TranSetId835.StartsWith(number+" (",System.StringComparison.Ordinal))) {
				return 0;//Stored with the count: the plain number is the first one.
			}
			List<long> listEtransNums=listEtransOfMessage.Where(x => x.TranSetId835==number).Select(x => x.EtransNum).OrderBy(x => x).ToList();
			if(isRandomKeys || listEtransNums.Count!=count) {
				return -1;
			}
			return listEtransNums.IndexOf(etransNum);
		}

		///<summary>Said at the ERA, and why automatic processing posts nothing of it.</summary>
		public static string GetTextCannotTell(int countSameNumber) {
			return string.Format(Lans.g("X835","This file has {0} payments with the same number, and it can't be told which of them this is. Compare the amount and the check number."),countSameNumber);
		}
	}
}
