// PARITY-WEB (docs/specs/parity-web.md, section 12): the made-up claim of the claim form editor. No database, no window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace M2CLAIMFORMTests {
	[TestClass]
	public class ClaimFormSampleTests {
		private static readonly DateTime _date=new DateTime(2027,1,4);

		[TestInitialize]
		public void TestInitialize() {
			ClaimFormDb.UseUsEnglish();
		}

		///<summary>A new field of a form has to get its value here, or to be empty on purpose.</summary>
		[TestMethod]
		public void EveryFieldOfTheBuiltInForms_IsKnown() {
			List<ClaimForm> listClaimForms=ClaimForms.GetInternalClaims();
			Assert.IsTrue(listClaimForms.Count>5);
			List<string> listUnknown=listClaimForms.SelectMany(x => x.Items).Where(x => x.FieldName!="" && x.FieldName!="FixedText" && ClaimFormSample.GetText(x.FieldName,x.FormatString,_date)==x.FieldName)
				.Select(x => x.FieldName).Distinct().ToList();
			Assert.AreEqual("",string.Join(" ",listUnknown));
		}

		[TestMethod]
		public void Texts_AreAClaimThatAddsUp() {
			string Get(string fieldName,string formatString="") => ClaimFormSample.GetText(fieldName,formatString,_date);
			Assert.AreEqual(decimal.Parse(Get("TotalFee")),Enumerable.Range(1,15).Select(x => Get("P"+x+"Fee")).Where(x => x!="").Sum(decimal.Parse));
			Assert.AreEqual("X||X|",string.Join("|",new[] { "PatientIsFemale","PatientIsMale","PlaceIsOffice","Miss1" }.Select(x => Get(x))));
			Assert.AreEqual("01 04 27|03041985|",Get("P1Date","MM dd yy")+"|"+Get("PatientDOB","MMddyyyy")+"|"+Get("AccidentDate","MMddyy"));
			Assert.AreEqual("",Get("P4Code"),"three procedures");
			Assert.AreEqual("My own words",Get("FixedText","My own words"));
			Assert.AreEqual("SomethingNew",Get("SomethingNew"),"not taken for an empty field");
		}
	}
}
