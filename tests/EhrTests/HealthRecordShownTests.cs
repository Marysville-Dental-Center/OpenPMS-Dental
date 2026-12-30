// PII-MASK (docs/specs/private-fields-on-screens.md, section 2b): a clinical document on the screen of a user who may not see birth dates or Social Security numbers: neither stands in the text or in the page
// made of it, and everything else is as it was. Synthetic documents only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace EhrTests {
	[TestClass]
	public class HealthRecordShownTests {
		private const string CDA="<?xml version=\"1.0\"?><ClinicalDocument xmlns=\"urn:hl7-org:v3\"><!-- born 19840317 --><recordTarget><patientRole><id extension=\"7\" root=\"2.16.840.1.113883.19\"/>"
			+"<id extension=\"000451234\" root=\"2.16.840.1.113883.4.1\"/><patient><name>Alex Sample</name><birthTime value=\"198403170000\"/></patient></patientRole></recordTarget>"
			+"<effectiveTime><low value=\"19840317\"/><high value=\"20261201\"/></effectiveTime><text>Alex Sample, 03/17/1984, 000-45-1234, seen 12/01/2026</text></ClinicalDocument>";
		private const string CCR="<ContinuityOfCareRecord xmlns=\"urn:astm-org:CCR\"><Actor><Person><DateOfBirth><ExactDateTime>1984-03-17</ExactDateTime></DateOfBirth></Person>"
			+"<IDs><Type><Text>SSN</Text></Type><ID>000-45-1234</ID></IDs><IDs><Type><Text>Chart</Text></Type><ID>000-45-9999</ID></IDs></Actor></ContinuityOfCareRecord>";

		[TestMethod]
		public void ACcd_HidesBoth_InTheirPlaces_AndWhereverTheyStand() {
			string shown=HealthRecordShown.GetShown(CDA,isBirthdateHidden:true,isSsnHidden:true);
			foreach(string value in new[] { "19840317","03/17/1984","000451234","000-45-1234" }) {
				Assert.IsFalse(shown.Contains(value),value);
			}
			StringAssert.Contains(shown,"<birthTime nullFlavor=\"MSK\"");
			Assert.AreEqual(3,Regex.Matches(shown,"nullFlavor=\"MSK\"").Count,"hidden, not missing");
			foreach(string value in new[] { "Alex Sample","seen 12/01/2026","extension=\"7\"","20261201" }) {
				StringAssert.Contains(shown,value);
			}
		}

		[TestMethod]
		public void EachRight_ShowsItsOwn_AndWithBothTheDocumentIsAsItWas() {
			string shown=HealthRecordShown.GetShown(CDA,isBirthdateHidden:true,isSsnHidden:false);
			Assert.IsTrue(shown.Contains("000451234") && shown.Contains("000-45-1234") && !shown.Contains("198403170000"));
			shown=HealthRecordShown.GetShown(CDA,isBirthdateHidden:false,isSsnHidden:true);
			Assert.IsTrue(shown.Contains("198403170000") && shown.Contains("03/17/1984") && !shown.Contains("000451234"));
			Assert.AreSame(CDA,HealthRecordShown.GetShown(CDA,isBirthdateHidden:false,isSsnHidden:false));
		}

		[TestMethod]
		public void ACcr_HidesBoth() {
			string shown=HealthRecordShown.GetShown(CCR,isBirthdateHidden:true,isSsnHidden:true);
			Assert.IsFalse(shown.Contains("1984-03-17") || shown.Contains("000-45-1234"),shown);
			StringAssert.Contains(shown,"xxxx-xx-xx");
			StringAssert.Contains(shown,"000-45-9999","another number is none of these");
		}

		///<summary>Not well-formed, or over the limits: by pattern.</summary>
		[TestMethod]
		public void ATextThatIsNoDocument_HidesThemByPattern() {
			foreach(string text in new[] { CDA.Replace("</ClinicalDocument>",""),CCR.Replace("</ContinuityOfCareRecord>","") }) {
				string shown=HealthRecordShown.GetTextShown(text,isBirthdateHidden:true,isSsnHidden:true);
				foreach(string value in new[] { "198403170000","1984-03-17","000451234" }) {
					Assert.IsFalse(shown.Contains(value),value+" in "+shown);
				}
			}
		}

		///<summary>Show XML in the three windows that make a document (it had both whole): the box goes by the same rule as the document's window, and none of them fills one itself.</summary>
		[TestMethod]
		public void ShowXml_HasNeither_InEveryWindowThatMakesADocument() {
			foreach(string text in new[] { CDA,CCR,CDA.Replace("</ClinicalDocument>","") }) {
				string shown=HealthRecordShown.GetXmlShown(text,isBirthdateHidden:true,isSsnHidden:true);
				foreach(string value in new[] { "198403170000","1984-03-17","000451234" }) {
					Assert.IsFalse(shown.Contains(value),value+" in "+shown);
				}
				Assert.AreSame(text,HealthRecordShown.GetXmlShown(text,isBirthdateHidden:false,isSsnHidden:false));
			}
			Assert.IsFalse(HealthRecordShown.GetXmlShown(CDA,isBirthdateHidden:true,isSsnHidden:true).Contains("19840317"),"Also where the date stands again: when the care began.");
			string folder=System.IO.Path.Combine(FindRepoRoot(),"OpenPmsDental","Forms");
			foreach(string file in new[] { "FormEhrClinicalSummary.cs","FormEhrElectronicCopy.cs","FormEhrSummaryOfCare.cs" }) {
				string source=System.IO.File.ReadAllText(System.IO.Path.Combine(folder,file));
				StringAssert.Contains(source,"FormEhrSummaryOfCare.MakeXmlBox(ccd)",file);
				Assert.IsFalse(source.Contains("new MsgBoxCopyPaste(ccd)"),file);
			}
		}

		private static string FindRepoRoot() {
			string folder=System.AppContext.BaseDirectory;
			while(!System.IO.File.Exists(System.IO.Path.Combine(folder,"CLAUDE.md"))) {
				folder=System.IO.Path.GetDirectoryName(folder)??throw new AssertFailedException("The repository was not found.");
			}
			return folder;
		}

		///<summary>The page that the program's stylesheet makes of the recorded example: the patient's own date and number are nowhere in it.</summary>
		[TestMethod]
		public void ThePageOfACcd_HasNeither() {
			string xml=CdaGolden.ReadFixture("CCD-full.modified.xml");
			string html=CdaGolden.Render(EhrRenderKind.Ccd,HealthRecordShown.GetShown(xml,isBirthdateHidden:true,isSsnHidden:true));
			Assert.IsFalse(html.Contains("444222222") || html.Contains("19750501") || Regex.IsMatch(html,@"May\s+1,?\s+1975|1975-05-01|05/01/1975"),"The page has the patient's birth date or number.");
			StringAssert.Contains(html,"Eve");
		}
	}
}
