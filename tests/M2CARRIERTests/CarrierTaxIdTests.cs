// CH-PAYERCARRIER (docs/specs/consistency-fixes.md, section 2; docs/port-notes/CH-PAYERCARRIER.md): Edit Carrier's Tax ID (carrier.TIN). Nine
// digits, shown 00-0000000 and stored as the digits an 834 import finds the carrier by; refused when not nine digits; a value Edit Carrier did not
// change (an older import's) kept as stored; logged like the carrier's other fields. The scratch-database part: saved, found by name and tax ID,
// and its security log line. Synthetic names and numbers only; the database part is skipped (inconclusive) when the local MariaDB does not answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace M2CARRIERTests {
	[TestClass]
	public class CarrierTaxIdTests {
		[TestMethod]
		public void TryParseTin_NineDigits_HyphenAndSpacesDropped_OtherwiseRefused() {
			Assert.IsTrue(Carriers.TryParseTin("12-3456789",out string tin));
			Assert.AreEqual("123456789",tin);
			Assert.IsTrue(Carriers.TryParseTin(" 123456789 ",out tin));
			Assert.AreEqual("123456789",tin);
			Assert.IsTrue(Carriers.TryParseTin("12 345 6789",out tin));
			Assert.AreEqual("123456789",tin);
			Assert.IsTrue(Carriers.TryParseTin("  ",out tin),"Blank: none.");
			Assert.AreEqual("",tin);
			Assert.IsFalse(Carriers.TryParseTin("12-345678",out _),"Eight digits.");
			Assert.IsFalse(Carriers.TryParseTin("1234567890",out _),"Ten digits.");
			Assert.IsFalse(Carriers.TryParseTin("123-456789",out _),"A hyphen elsewhere.");
			Assert.IsFalse(Carriers.TryParseTin("12345678A",out _));
		}

		[TestMethod]
		public void FormatTin_AndUnchanged_ComparedOnDigits() {
			Assert.AreEqual("12-3456789",Carriers.FormatTin("123456789"));
			Assert.AreEqual("AB1234",Carriers.FormatTin("AB1234"),"An older import's value is shown as it is.");
			Assert.AreEqual("",Carriers.FormatTin(null));
			Assert.IsTrue(Carriers.IsSameTin("12-3456789","123456789"),"As shown: unchanged.");
			Assert.IsTrue(Carriers.IsSameTin("AB1234","AB1234"),"An older value left alone is kept, not refused.");
			Assert.IsFalse(Carriers.IsSameTin("12-3456780","123456789"));
			Assert.IsFalse(Carriers.IsSameTin("1234","AB1234"),"Letters removed: changed.");
			Assert.IsTrue(Carriers.IsSameTin("",""));
		}

		[TestMethod]
		public void GetTinLogLine_AsTheCarriersOtherFields() {
			Assert.AreEqual("Carrier tax ID changed from '' to '123456789'\r\n",Carriers.GetTinLogLine("123456789","",false));
			Assert.AreEqual("",Carriers.GetTinLogLine("123456789","123456789",false),"Unchanged: nothing logged.");
			Assert.AreEqual("tax ID initialized with value '123456789'\r\n",Carriers.GetTinLogLine("123456789","",true));
		}
	}

	[TestClass]
	public class CarrierTaxIdDbTests {
		private static readonly string DB_NAME=ScratchDb.NewName();
		private static string _skipReason;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			try {
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				ScratchDb.Create(DB_NAME);
			}
			catch(Exception ex) {
				_skipReason="Could not build the scratch database: "+ex.GetBaseException().Message;
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason!=null || Environment.GetEnvironmentVariable("M2CARRIER_TEST_KEEP_DB")=="1") {
				return;
			}
			try {
				ScratchDb.Drop(DB_NAME);
			}
			catch(Exception) {
				//Harmless to leave behind; the name is unique to this run.
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ScratchDb.Connect(DB_NAME);
			Security.CurUser=new Userod { UserNum=1,UserName="payercarrier" };
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
		}

		[TestMethod]
		public void TaxId_Saved_FoundAsAn834FindsIt_Logged() {
			Carrier carrier=new Carrier { CarrierName="Example Tax Plan",Address="PO Box 0100",City="Springfield",State="ST",Zip="00010",TIN="" };
			Carriers.Insert(carrier);
			Carrier carrierOld=carrier.Copy();
			Assert.IsTrue(Carriers.TryParseTin("00-0000123",out string tin));
			carrier.TIN=tin;
			Carriers.Update(carrier,carrierOld);
			SecurityLogs.MakeLogEntry(EnumPermType.CarrierEdit,0,Carriers.GetTinLogLine(carrier.TIN,carrierOld.TIN,false));
			Assert.AreEqual("000000123",Carriers.GetCarrierDB(carrier.CarrierNum).TIN,"Stored as nine digits.");
			Carriers.RefreshCache();
			Assert.AreEqual(carrier.CarrierNum,Carriers.GetByNameAndTin("Example Tax Plan","000000123").Single().CarrierNum,
				"An 834 import's tax ID (N104, digits) finds the carrier.");
			string logText=DataCore.GetScalar("SELECT LogText FROM securitylog WHERE PermType="+((int)EnumPermType.CarrierEdit).ToString(CultureInfo.InvariantCulture)
				+" ORDER BY SecurityLogNum DESC LIMIT 1");
			StringAssert.Contains(logText,"Carrier tax ID changed from '' to '000000123'");
		}
	}
}
