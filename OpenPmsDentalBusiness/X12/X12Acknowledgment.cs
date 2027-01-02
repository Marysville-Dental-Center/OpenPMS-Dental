// What a 997 or a 999 says of one batch (functional group) that was sent. A file may hold several transaction sets, each about one batch (AK1), and also several about the same batch.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public sealed class X12Acknowledgment {
		///<summary>AK102, the group's control number. 0 when it can't be read: then nobody knows which batch is meant.</summary>
		public int BatchNumber { get; }
		///<summary>AK901: A=Accepted, R=Rejected, P=Partially accepted, or "" when it isn't said.</summary>
		public string BatchAckCode { get; }
		///<summary>By the transaction's control number (AK202): A=Accepted, R=Rejected, or "" when it isn't said, or said in two ways. Only those whose number can be read.</summary>
		public IReadOnlyDictionary<int,string> DictAckCodes { get; }

		private X12Acknowledgment(int batchNumber,string batchAckCode,Dictionary<int,string> dictAckCodes) {
			BatchNumber=batchNumber;
			BatchAckCode=batchAckCode;
			DictAckCodes=dictAckCodes;
		}

		///<summary>One of each batch, in the order of the file. segmentIdResult: of a transaction, AK5 in a 997 and IK5 in a 999. Several transaction sets about one batch each speak of their own
		///transactions: the batch as a whole has a code only when all have the same.</summary>
		public static List<X12Acknowledgment> GetAll(X12object x12object,string transactionId,string segmentIdResult) {
			List<X12Acknowledgment> listAcknowledgments=x12object.FunctGroups.Where(x => x.Transactions!=null).SelectMany(x => x.Transactions).Where(x => x.Header.Get(1)==transactionId)
				.Select(x => Read(x.Segments??new List<X12Segment>(),segmentIdResult)).ToList();
			return listAcknowledgments.Where(x => x.BatchNumber==0).Concat(listAcknowledgments.Where(x => x.BatchNumber!=0).GroupBy(x => x.BatchNumber).Select(Join)).ToList();
		}

		private static X12Acknowledgment Join(IGrouping<int,X12Acknowledgment> grouping) {
			return new X12Acknowledgment(grouping.Key,GetCommon(grouping.Select(x => x.BatchAckCode)),MakeDictionary(grouping.SelectMany(x => x.DictAckCodes)));
		}

		private static X12Acknowledgment Read(List<X12Segment> listSegments,string segmentIdResult) {
			List<KeyValuePair<int,string>> listAckCodes=new List<KeyValuePair<int,string>>();
			int transNum=0;
			string ackCode="";
			void Add() {
				if(transNum!=0) {
					listAckCodes.Add(new KeyValuePair<int,string>(transNum,ackCode));
				}
			}
			foreach(X12Segment segment in listSegments) {
				if(segment.SegmentID=="AK2") {
					Add();
					transNum=GetNumber(segment.Get(2));
					ackCode="";
				}
				else if(segment.SegmentID==segmentIdResult) {
					ackCode=GetAckCode(segment.Get(1));
				}
			}
			Add();
			string code=listSegments.Find(x => x.SegmentID=="AK9")?.Get(1)??"";
			return new X12Acknowledgment(GetNumber(listSegments.Find(x => x.SegmentID=="AK1")?.Get(2)??""),code=="P" ? "P" : GetAckCode(code),MakeDictionary(listAckCodes));
		}

		private static Dictionary<int,string> MakeDictionary(IEnumerable<KeyValuePair<int,string>> enumerableAckCodes) {
			return enumerableAckCodes.GroupBy(x => x.Key).ToDictionary(x => x.Key,x => GetCommon(x.Select(y => y.Value)));
		}

		///<summary>"" unless all are the same.</summary>
		private static string GetCommon(IEnumerable<string> enumerableAckCodes) {
			List<string> listAckCodes=enumerableAckCodes.Distinct().ToList();
			return listAckCodes.Count==1 ? listAckCodes[0] : "";
		}

		///<summary>A code that the standard does not have is no rejection.</summary>
		private static string GetAckCode(string code) {
			switch(code) {
				case "A":
				case "E"://Accepted, with errors.
					return "A";
				case "M":
				case "R":
				case "W":
				case "X":
					return "R";
				default:
					return "";
			}
		}

		private static int GetNumber(string number) {
			return int.TryParse(number,NumberStyles.None,CultureInfo.InvariantCulture,out int value) ? value : 0;
		}
	}
}
