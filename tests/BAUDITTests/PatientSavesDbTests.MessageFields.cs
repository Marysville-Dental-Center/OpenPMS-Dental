// The fields of e-mail templates and program links about the referring doctor, the guarantor and the family: without such a record nothing stands in their places. The fields' own names went out to patients.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BAUDITTests {
	public partial class PatientSavesDbTests {
		private static readonly string[] _arrayReferralFields=new[] { "Initial","MostRecent" }
			.SelectMany(x => new[] { "ReferralNum","NameF","NameL","Phone","Address","Address2","City","State","Zip" }.Select(y => "[ReferredFromProv"+x+y+"]")).ToArray();
		private static readonly string[] _arrayGuarantorFields=new[] { "PatNum","Title","NameF","NameL","MiddleInitial","HmPhone","WkPhone","Address","Address2","City","State","Zip" }.Select(x => "[Guarantor"+x+"]").ToArray();

		private static long AddReferralFrom(long patNum,string fName,bool isDoctor,int itemOrder) {
			long referralNum=Referrals.Insert(new Referral { LName="Sample",FName=fName,IsDoctor=isDoctor,Telephone="5035550111" });
			Cache.Refresh(InvalidType.Referral);
			RefAttaches.Insert(new RefAttach { PatNum=patNum,ReferralNum=referralNum,RefType=ReferralType.RefFrom,RefDate=new DateTime(2031,1,1+itemOrder),ItemOrder=itemOrder });
			return referralNum;
		}

		[TestMethod]
		public void MessageFields_OfTheReferringDoctor_AreFilledOrEmpty_NeverTheirNames() {
			Patient patient=AddPatient();
			string text="Seen by "+string.Join("|",_arrayReferralFields)+".";
			Assert.AreEqual("Seen by "+new string('|',17)+".",Referrals.ReplaceRefProvider(text,patient),"Nobody referred the patient.");
			AddReferralFrom(patient.PatNum,"Friend",isDoctor:false,itemOrder:0);
			Assert.AreEqual("Seen by "+new string('|',17)+".",Referrals.ReplaceRefProvider(text,patient),"Only somebody who is no doctor.");
			long referralNumFirst=AddReferralFrom(patient.PatNum,"Ann",isDoctor:true,itemOrder:1);
			AddReferralFrom(patient.PatNum,"Ben",isDoctor:true,itemOrder:2);
			Assert.AreEqual(referralNumFirst+" Ann, then Ben",
				Referrals.ReplaceRefProvider("[ReferredFromProvInitialReferralNum] [ReferredFromProvInitialNameF], then [ReferredFromProvMostRecentNameF]",patient));
			Assert.AreEqual(text,Referrals.ReplaceRefProvider(text,null),"A program link without a patient stays as it is.");
		}

		[TestMethod]
		public void MessageFields_OfAGuarantorWhoIsGone_AreEmpty() {
			Patient patient=AddPatient();
			string text="To "+string.Join("|",_arrayGuarantorFields)+".";
			StringAssert.Contains(Patients.ReplaceGuarantor(text,patient),"|Synthetic|"+patient.LName+"|");
			StringAssert.Contains(Family.ReplaceFamily("[FamilyList]",patient),"Synthetic");
			patient.Guarantor=999999999;
			Assert.AreEqual("To "+new string('|',11)+".",Patients.ReplaceGuarantor(text,patient));
			Assert.AreEqual("",Family.ReplaceFamily("[FamilyList]",new Patient { PatNum=999999999 }));
		}
	}
}
