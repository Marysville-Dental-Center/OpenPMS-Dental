// A Social Security number typed or pasted as a mask in Edit Patient Information (bug 50 of docs/specs/api-patients.md): the save says so and stores nothing. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace BPAYTests {
	[TestClass]
	public class PatientSsnWindowTests {
		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			BPayDb.LogInWith(Enum.GetValues(typeof(EnumPermType)).Cast<EnumPermType>().Where(x => x!=EnumPermType.None && x!=EnumPermType.AdjustmentTypeDeny && !GroupPermissions.IsReserved(x)).ToArray());
		}

		///<summary>Every question is answered OK, also "SSN not valid. Continue anyway?", which let the mask through.</summary>
		private static (string Ssn,List<string> ListMessages) Save(string ssnTyped) {
			Patient patient=BPayDb.CreatePatient("Ssn"+Guid.NewGuid().ToString("N").Substring(0,6));
			DataCore.NonQ("UPDATE patient SET ChartNumber='',SSN='' WHERE PatNum="+POut.Long(patient.PatNum));
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPatientEdit formPatientEdit=new FormPatientEdit { Patient=Patients.GetPat(patient.PatNum),Family=Patients.GetFamily(patient.PatNum) };
				LedgerWindowRig.WithOpen(formPatientEdit,() => {
					LedgerWindowRig.Get<TextBox>(formPatientEdit,"textSSN").Text=ssnTyped;
					LedgerWindowRig.Call(formPatientEdit,"butSave_Click");
				});
			},x => x.Contains("&Yes") ? DialogResult.Yes : DialogResult.OK);
			return (Patients.GetPat(patient.PatNum).SSN,listMessages);
		}

		[TestMethod]
		public void EditPatient_AMaskedNumberIsRefused_AWholeOneIsSaved() {
			foreach(string ssn in new[] { "xxx-xx-1234","XXXXX1234","***-**-1234" }) {
				(string stored,List<string> listMessages)=Save(ssn);
				Assert.AreEqual("",stored,ssn);
				Assert.IsTrue(listMessages.Any(x => x.Contains("A masked one cannot be saved.")),string.Join(" | ",listMessages));
			}
			Assert.AreEqual("123456789",Save("123-45-6789").Ssn);
		}
	}
}
