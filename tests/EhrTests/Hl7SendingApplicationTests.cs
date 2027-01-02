// OS-VENDOR (docs/specs/od-service-jobs-api.md, section 5; owner 2026-12-12, "Open PMS's name; CDAnet as is"): the sending application the
// program's HL7 messages name is Open PMS's by default and a setting in HL7 Defs; a stored value that HL7 cannot carry falls back to the default.
// Every site that named Open Dental (the HL7 definitions' MSH-3 and the EHR messages' MSH-3 and PID-3.4) reads the setting; CDAnet's "OD1" stays.
// No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.HL7;

namespace EhrTests {
	[TestClass]
	public class Hl7SendingApplicationTests {
		[TestMethod]
		public void Name_DefaultsToOpenPms_AndUnusableValuesFallBack() {
			Assert.AreEqual("Open PMS",Hl7SendingApplication.DEFAULT_NAME);
			Assert.AreEqual("Open PMS",Hl7SendingApplication.GetFromValue(null),"Never set.");
			Assert.AreEqual("Open PMS",Hl7SendingApplication.GetFromValue("   "));
			Assert.AreEqual("OpenDentalHL7",Hl7SendingApplication.GetFromValue(" OpenDentalHL7 "),"An interface that expects the old name can have it.");
			Assert.AreEqual("Open PMS",Hl7SendingApplication.GetFromValue("Lab|Link"),"A delimiter would break the message: the default instead.");
			Assert.AreEqual("Open PMS",Hl7SendingApplication.GetFromValue(new string('A',21)));
		}

		[TestMethod]
		public void Problem_RefusesWhatHl7CannotCarry() {
			Assert.AreEqual("",Hl7SendingApplication.GetProblem("Open PMS"));
			Assert.AreEqual("",Hl7SendingApplication.GetProblem(new string('A',20)));
			Assert.AreNotEqual("",Hl7SendingApplication.GetProblem(""));
			Assert.AreNotEqual("",Hl7SendingApplication.GetProblem(new string('A',21)));
			foreach(string name in new[] { "A|B","A^B","A~B","A\\B","A&B","A\tB","A\rB" }) {
				Assert.AreNotEqual("",Hl7SendingApplication.GetProblem(name),name);
			}
			try {
				Hl7SendingApplication.Save("A|B");
				Assert.Fail("Refused before anything is saved.");
			}
			catch(ApplicationException ex) {
				StringAssert.Contains(ex.Message,"| ^ ~ \\ &");
			}
		}

		[TestMethod]
		public void EverySendingApplicationSite_ReadsTheSetting() {
			string fieldConstructor=TestPaths.ReadSource("OpenPmsDentalBusiness/HL7/FieldConstructor.cs");
			StringAssert.Contains(fieldConstructor,"return Hl7SendingApplication.Get();");
			Assert.IsFalse(Regex.IsMatch(StripComments(fieldConstructor),"\"OpenDentalHL7\""),"FieldConstructor still names Open Dental.");
			foreach(string file in new[] { "EhrADT_A01.cs","EhrORU.cs","EhrVXU.cs" }) {
				string code=StripComments(TestPaths.ReadSource("OpenPmsDentalBusiness/HL7old/"+file));
				StringAssert.Contains(code,"Hl7SendingApplication.Get()",file);
				Assert.IsFalse(code.Contains("\"Open Dental\""),file+" still names Open Dental.");
			}
			//CDAnet's messages have the number that the practice got from its network, no longer Open Dental's (owner, 2027-01-01).
			foreach(string file in new[] { "Canadian.cs","CanadianOutput.cs","CdaExchange.cs" }) {
				Assert.IsFalse(StripComments(TestPaths.ReadSource("OpenPmsDentalBusiness/Eclaims/"+file)).Contains("\"OD1\""),file+" still has Open Dental's software number.");
			}
			//HL7 Defs edits it, under the Setup permission.
			string formHl7Defs=TestPaths.ReadSource("OpenPmsDental/Forms/FormHL7Defs.cs");
			StringAssert.Contains(formHl7Defs,"Hl7SendingApplication.Save(textSendingApp.Text);");
			StringAssert.Contains(formHl7Defs,"butSaveSendingApp.Enabled=false;");
		}

		///<summary>The code without its // comments (a comment may say what the old name was).</summary>
		private static string StripComments(string code) {
			return Regex.Replace(code,@"//[^\r\n]*","");
		}
	}
}
