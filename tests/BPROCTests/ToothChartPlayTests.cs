// PARITY-WEB (docs/specs/parity-web.md, section 5): the teeth through time, played: where Play begins and how long each day shows. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;

namespace BPROCTests {
	[TestClass]
	public class ToothChartPlayTests {
		[TestMethod]
		public void Start_IsTheDayShown_OrTheFirstOneFromToday() {
			Assert.AreEqual(2,ToothChartPlayRules.GetStart(2,7));
			Assert.AreEqual(0,ToothChartPlayRules.GetStart(7,7));
			Assert.AreEqual(0,ToothChartPlayRules.GetStart(9,7),"a planned day after today");
			Assert.AreEqual(-1,ToothChartPlayRules.GetStart(0,0),"today is the only day so far");
		}

		[TestMethod]
		[DataRow(2,1000)]
		[DataRow(24,500)]
		[DataRow(400,250)]
		public void Interval_AllInAboutTwelveSeconds(int countDays,int ms) {
			Assert.AreEqual(ms,ToothChartPlayRules.GetInterval(countDays));
		}
	}
}
