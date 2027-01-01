// The teeth of a tooth range in an electronic claim: rows of earlier versions and imports have more than plain lists ("1-4", "332"). Each tooth has its own TOO segment, and a range
// with an entry that names no tooth is reported before sending. The fixture claim's crown is made a procedure of a tooth range, and put back. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;

namespace GoldenOutputTests {
	[TestClass]
	public class X12ToothRangeTests {
		private long _procNum;
		private long _codeNum;

		[TestInitialize]
		public void TestInitialize() {
			GoldenDb.Begin();
			_procNum=GoldenData.ListProcNums1[2];
			_codeNum=Procedures.GetOneProc(_procNum,false).CodeNum;
			SetRange("",TreatmentArea.ToothRange,"");
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_procNum!=0) {
				SetRange("3",TreatmentArea.Tooth,"");
			}
		}

		private void SetRange(string toothNum,TreatmentArea treatmentArea,string toothRange,string surf="",bool isAlsoToothRange=false) {
			DataCore.NonQ("UPDATE procedurelog SET ToothNum='"+POut.String(toothNum)+"',ToothRange='"+POut.String(toothRange)+"',Surf='"+POut.String(surf)+"' WHERE ProcNum="+POut.Long(_procNum));
			DataCore.NonQ("UPDATE procedurecode SET TreatArea="+POut.Int((int)treatmentArea)+",AreaAlsoToothRange="+POut.Bool(isAlsoToothRange)+" WHERE CodeNum="+POut.Long(_codeNum));
			Cache.Refresh(InvalidType.ProcCodes);
		}

		private static Clearinghouse GetClearinghouse() {
			return Clearinghouses.OverrideFields(Clearinghouses.GetClearinghouse(GoldenData.ClearinghouseNum5010),0);
		}

		///<summary>The crown's segments of the claim: the teeth of its TOO segments.</summary>
		private static string GetTeeth() {
			string[] arraySegments=x837Controller.GenerateBatch(GetClearinghouse(),Claims.GetQueueList(GoldenData.ClaimNum,0,0).ToList(),7,EnumClaimMedType.Dental)
				.Split(new[] { "\r\n" },StringSplitOptions.RemoveEmptyEntries).SkipWhile(x => !x.StartsWith("SV3*AD:Z9103*",StringComparison.Ordinal)).ToArray();
			return string.Join(",",arraySegments.Where(x => x.StartsWith("TOO*JP*",StringComparison.Ordinal)).Select(x => x.Substring(7).TrimEnd('~')));
		}

		private static string GetMissing() {
			ClaimSendQueueItem queueItem=Claims.GetQueueList(GoldenData.ClaimNum,0,0).Single();
			X837_5010.Validate(GetClearinghouse(),queueItem);
			return queueItem.MissingData;
		}

		[TestMethod]
		public void OldRange_IsSentAsItsTeeth_AndNothingIsMissing() {
			foreach((string stored,string teeth) in new[] { ("3,4,5","3,4,5"),("1-4","1,2,3,4"),("332","3,32"),("3,4,3","3,4"),("20-18","18,19,20"),("A-C","A,B,C") }) {
				SetRange("",TreatmentArea.ToothRange,stored);
				Assert.AreEqual(teeth,GetTeeth(),stored);
				Assert.IsFalse(GetMissing().Contains("tooth range"),stored);
				CollectionAssert.AreEqual(teeth.Split(','),XConnectTooth.FromProc(Procedures.GetOneProc(_procNum,false)).Select(x => x.toothNumber).ToArray(),stored);
			}
		}

		///<summary>What DentalXChange's claim check gets of a procedure's place, as it is sent. It got nothing for a surface code, and no teeth of a quadrant with teeth.</summary>
		[TestMethod]
		public void XConnect_GetsTheToothTheSurfaceAndTheTeeth() {
			string GetSent() {
				return XConnect.SerializeRequest(XConnectTooth.FromProc(Procedures.GetOneProc(_procNum,false)));
			}
			SetRange("30",TreatmentArea.Surf,"",surf:"O");
			Assert.AreEqual("[{\"surface\":\"O\",\"toothNumber\":\"30\"}]",GetSent());
			SetRange("30",TreatmentArea.Surf,"",surf:"MOD");
			Assert.AreEqual("[{\"toothNumber\":\"30\"}]",GetSent(),"Several surfaces: none, not one of them.");
			SetRange("30",TreatmentArea.Tooth,"");
			Assert.AreEqual("[{\"toothNumber\":\"30\"}]",GetSent());
			SetRange("",TreatmentArea.Quad,"2,3",surf:"UR",isAlsoToothRange:true);
			Assert.AreEqual("[{\"toothNumber\":\"2\"},{\"toothNumber\":\"3\"}]",GetSent());
			SetRange("",TreatmentArea.Quad,"",surf:"UR");
			Assert.AreEqual("[]",GetSent());
		}

		[TestMethod]
		public void RangeWithAnEntryThatNamesNoTooth_IsReportedBeforeSending() {
			foreach((string stored,string missing) in new[] { ("","SynCrown tooth range"),("1,33","SynCrown tooth range names no tooth with \"33\""),
				("112","SynCrown tooth range names no tooth with \"112\""),("A-5,x","SynCrown tooth range names no tooth with \"A-5\" \"x\"") })
			{
				SetRange("",TreatmentArea.ToothRange,stored);
				CollectionAssert.Contains(GetMissing().Split(',').Select(x => x.Trim()).ToArray(),missing,stored);
			}
		}
	}
}
