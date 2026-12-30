// PLAIN-READS (docs/port-notes/PLAIN-READS.md, "Sheets that show an image"): a patient's sheets of today through the OpenPMS API's plain rows, against the fake API's rows. No database exists in this suite.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SheetRowsTests {
		private PlainRowsKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new PlainRowsKit(ApiArea.Images);
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);//the session is not the sign-in's
		}

		[TestCleanup]
		public void TestCleanup() {
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_kit.Dispose();
		}

		///<summary>By the server's day, and without deleted ones.</summary>
		[TestMethod]
		public void SheetsOfToday_AreThePatientsOwn() {
			DateTime dateToday=PracticeClock.GetNow().Date;
			long Add(long patNum,DateTime dateTime,bool isDeleted=false) {
				return _kit.Add<B.Sheet>(new JsonObject { ["PatNum"]=patNum,["DateTimeSheet"]=PracticeClock.ToApiText(dateTime),["IsDeleted"]=isDeleted,["Description"]="Consent" });
			}
			long sheetNum=Add(21,dateToday);
			Add(21,dateToday.AddMinutes(-1));
			Add(21,dateToday,isDeleted:true);
			Add(22,dateToday);
			CollectionAssert.AreEqual(new[] { sheetNum },B.Sheets.GetForPatientForToday(21).Select(x => x.SheetNum).ToList());
			_kit.TakeRequests();
			Assert.AreEqual(0,B.Sheets.GetForPatientForToday(0).Count);
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}
	}
}
