// PARITY-WEB (docs/specs/parity-web.md, section 12): the question before a message goes to several patients. No window, no database; fictional names.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace M2APPTTests {
	[TestClass]
	public class RecipientNamesTests {
		private const string ONE="Send a text message to this patient?";
		private const string SEVERAL="Send a text message to these {0} patients?";

		[TestMethod]
		public void Question_SaysWhoGetsIt_AndWhoIsLeftOut_EachPatientOnce() {
			Assert.AreEqual(ONE+"\r\n\r\nSample, Jane",RecipientNames.GetQuestion(ONE,SEVERAL,new[] { (1L,"Sample, Jane"),(1L,"Sample, Jane") }));
			Assert.AreEqual("Send a text message to these 2 patients?\r\n\r\nSample, Jane\r\nSample, Jane\r\n\r\nLeft out (1):\r\nExample, Sam",
				RecipientNames.GetQuestion(ONE,SEVERAL,new[] { (1L,"Sample, Jane"),(2L,"Sample, Jane") },"Left out ({0}):",new[] { (3L,"Example, Sam") }),"two people of the same name");
		}

		[TestMethod]
		public void Question_OfMany_StaysOnTheScreen() {
			string[] GetLines(int count) => RecipientNames.GetQuestion(ONE,SEVERAL,Enumerable.Range(1,count).Select(x => ((long)x,"Sample, "+x))).Split("\r\n");
			Assert.AreEqual("Sample, 20",GetLines(20).Last());
			string[] arrayLines=GetLines(45);
			Assert.AreEqual("Send a text message to these 45 patients?",arrayLines[0]);
			Assert.AreEqual("and 26 more",arrayLines.Last());
			Assert.HasCount(2+RecipientNames.NAMES_MAX,arrayLines);
		}
	}
}
