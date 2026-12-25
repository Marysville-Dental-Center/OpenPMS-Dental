// Database Maintenance's check that gives a summary of care its referral (docs/specs/api-chart-clinical.md, section 9, number 75), on the scratch database.
// Synthetic data only. Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BDBMTests {
	[TestClass]
	public class SummaryOfCareDbTests {
		[TestInitialize]
		public void Init() {
			BDbmDb.Begin();
		}

		private static long InsertReferral(long patNum,DateTime dateRef) {
			return RefAttaches.Insert(new RefAttach { PatNum=patNum,ReferralNum=1,RefType=ReferralType.RefTo,IsTransitionOfCare=true,RefDate=dateRef,Note="" });
		}

		private static long InsertEvent(long patNum,DateTime dateTime) {
			return EhrMeasureEvents.Insert(new EhrMeasureEvent { PatNum=patNum,EventType=EhrMeasureEventType.SummaryOfCareProvidedToDr,DateTEvent=dateTime,MoreInfo="" });
		}

		[TestMethod]
		public void Bug75_AReferralWithoutADate_GetsNoEvent_AndTheOthersAreRepaired() {
			DateTime date=new DateTime(2026,3,2);
			Patient patientNoDate=BDbmDb.CreatePatient("NoDate");
			InsertReferral(patientNoDate.PatNum,DateTime.MinValue);
			long eventNumNoDate=InsertEvent(patientNoDate.PatNum,date);
			Patient patient=BDbmDb.CreatePatient("Dated");
			long refAttachNum=InsertReferral(patient.PatNum,date);
			long eventNum=InsertEvent(patient.PatNum,date.AddHours(9));
			StringAssert.Contains(DatabaseMaintenances.SummaryOfCaresWithoutReferralsAttached(true,DbmMode.Check),"no referrals attached: 1");
			StringAssert.Contains(DatabaseMaintenances.SummaryOfCaresWithoutReferralsAttached(true,DbmMode.Fix),"had a referral attached: 1");
			Assert.AreEqual("0",BDbmDb.GetText("ehrmeasureevent","FKey","EhrMeasureEventNum",eventNumNoDate));
			Assert.AreEqual(refAttachNum.ToString(),BDbmDb.GetText("ehrmeasureevent","FKey","EhrMeasureEventNum",eventNum));
		}
	}
}
