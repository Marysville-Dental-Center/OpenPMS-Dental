// READS-FORMS (docs/port-notes/READS-FORMS.md): several forms or labels in a row, of which some could not be filled: one message at the end. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class FormsLeftOutTests {
		[TestMethod]
		public void OneMessage_NamesWhoseTheyAre_AndEachReasonOnce() {
			FormsLeftOut formsLeftOut=new FormsLeftOut();
			Assert.AreEqual("",formsLeftOut.GetText(),"None: no message.");
			formsLeftOut.Add("Sample, Alex","No answer.");
			formsLeftOut.Add("Sample, Kim","No answer.");
			formsLeftOut.Add("","");//cancelled, a label without a name
			Assert.AreEqual("Could not be filled now, and left out: 3\r\nSample, Alex\r\nSample, Kim\r\nNo answer.",formsLeftOut.GetText());
		}

		[TestMethod]
		public void Many_AreCounted_AndTenAreNamed() {
			FormsLeftOut formsLeftOut=new FormsLeftOut();
			Enumerable.Range(1,12).ToList().ForEach(x => formsLeftOut.Add("Sample "+x,"No answer."));
			string[] arrayLines=formsLeftOut.GetText().Split("\r\n");
			Assert.AreEqual(13,arrayLines.Length);
			Assert.AreEqual("Sample 10",arrayLines[10]);
			Assert.AreEqual("... and others: 2",arrayLines[11]);
		}
	}
}
