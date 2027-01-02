// PARITY-WEB (docs/specs/parity-web.md, section 1): Copy to Today on the Chart's Ortho tab says how many pieces it enters, and of which day. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BPROCTests {
	[TestClass]
	public class OrthoHardwareCopyTests {
		[TestMethod]
		[DataRow(3,true,"Copy the 3 selected items for 12/1/2026 to today?")]
		[DataRow(1,true,"Copy the selected item for 12/1/2026 to today?")]
		[DataRow(12,false,"Copy the 12 items shown for 12/1/2026 to today?")]
		[DataRow(1,false,"Copy the one item shown for 12/1/2026 to today?")]
		public void Question_SaysHowMany_AndOfWhichDay(int count,bool isSelected,string expected) {
			CultureInfo cultureInfo=Thread.CurrentThread.CurrentCulture;
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");//Lans.g looks for no translation
			try {
				Assert.AreEqual(expected,OrthoHardwares.GetCopyQuestion(count,new DateTime(2026,12,1),isSelected));
			}
			finally {
				Thread.CurrentThread.CurrentCulture=cultureInfo;
			}
		}
	}
}
