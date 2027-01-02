// PARITY-WEB (docs/specs/parity-web.md, section 7): whose signature box it is, and the word as a layout is saved whose boxes are all the patient's. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace EFormTests {
	[TestClass]
	public class EFormSignatureRulesTests {
		[TestMethod]
		[DataRow("extraction_dentist_signature",true)]
		[DataRow("Consent_WITNESS_Signature ",true)]
		[DataRow("x_staff_signature",true)]
		[DataRow("dentist_signature",false)]
		[DataRow("x_staff_signature_2",false)]
		[DataRow("",false)]
		[DataRow(null,false)]
		public void IsPractices_GoesByTheEnding(string? reportableName,bool isPractices) {
			Assert.AreEqual(isPractices,EFormSignatureRules.IsPractices(reportableName));
		}

		private static List<EFormField> MakeBoxes(params string[] arrayNames) {
			List<EFormField> listEFormFields=arrayNames.Select((x,i) => new EFormField { EFormFieldDefNum=i+1,FieldType=EnumEFormFieldType.SigBox,ReportableName=x }).ToList();
			listEFormFields.Add(new EFormField { EFormFieldDefNum=99,FieldType=EnumEFormFieldType.TextField,ReportableName="x_staff_signature" });
			return listEFormFields;
		}

		[TestMethod]
		public void Warning_ComesOnce_ForTwoBoxesThatAreAllThePatients() {
			string warning=EFormSignatureRules.GetWarning(MakeBoxes("",""),"");
			StringAssert.StartsWith(warning,"Two or more signature boxes, and none is the practice's: the patient will be asked to sign all of them.");
			StringAssert.Contains(warning,"_dentist_signature, _witness_signature or _staff_signature.");
			Assert.AreEqual("",EFormSignatureRules.GetWarning(MakeBoxes("",""),EFormSignatureRules.GetBoxes(MakeBoxes("",""))),"Nothing about the boxes changed.");
			Assert.AreNotEqual("",EFormSignatureRules.GetWarning(MakeBoxes("",""),EFormSignatureRules.GetBoxes(MakeBoxes("","x_staff_signature"))),"The practice's box lost its name.");
			Assert.AreNotEqual("",EFormSignatureRules.GetWarning(MakeBoxes("","",""),EFormSignatureRules.GetBoxes(MakeBoxes("",""))),"A third box.");
			Assert.AreEqual("",EFormSignatureRules.GetWarning(MakeBoxes("","x_dentist_signature"),""));
			Assert.AreEqual("",EFormSignatureRules.GetWarning(MakeBoxes(""),""));
		}
	}
}
