// TP-DECLINE (docs/specs/declined-treatment-plans.md): the declined treatment plan options in the Treatment Plan module. The labels of an unsigned
// and a signed declined plan and of one whose chosen plan is gone, Sign's refusal, and the decline lookup on the scratch database (rows written as
// the OpenPMS API writes them; the program never writes the table). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BTPTests {
	[TestClass]
	public class TreatPlanDeclineTests {
		private static readonly DateTime _dateDeclined=new DateTime(2026,12,10,14,5,0);

		private static List<TreatPlan> MakePlans() {
			return new List<TreatPlan> {
				new TreatPlan { TreatPlanNum=1,Heading="Option A: crown",TPStatus=TreatPlanStatus.Saved,Signature="" },
				new TreatPlan { TreatPlanNum=2,Heading="Option B: implant",TPStatus=TreatPlanStatus.Saved,Signature="sig",DateTSigned=new DateTime(2026,12,10,14,5,0) },
				new TreatPlan { TreatPlanNum=3,Heading="Option C: bridge",TPStatus=TreatPlanStatus.Saved,Signature="sig",DateTSigned=new DateTime(2026,12,1,9,0,0) },
			};
		}

		[TestMethod]
		public void Label_UnsignedAndSigned_WithTheChosenPlan() {
			CultureInfo cultureInfo=Thread.CurrentThread.CurrentCulture;
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
			try {
				List<TreatPlan> listPlans=MakePlans();
				TreatPlanDecline treatPlanDecline=new TreatPlanDecline { TreatPlanNum=1,TreatPlanNumChosen=2,DateTDeclined=_dateDeclined };
				Assert.AreEqual("Declined 12/10/2026, chose Option B: implant",TreatPlanDeclines.GetLabel(listPlans[0],treatPlanDecline,listPlans));
				TreatPlanDecline treatPlanDeclineSigned=new TreatPlanDecline { TreatPlanNum=3,TreatPlanNumChosen=2,DateTDeclined=_dateDeclined };
				Assert.AreEqual("Signed 12/1/2026, later declined 12/10/2026, chose Option B: implant",
					TreatPlanDeclines.GetLabel(listPlans[2],treatPlanDeclineSigned,listPlans),"Chosen once, later changed.");
				TreatPlanDecline treatPlanDeclineGone=new TreatPlanDecline { TreatPlanNum=1,TreatPlanNumChosen=99,DateTDeclined=_dateDeclined };
				Assert.AreEqual("Declined 12/10/2026",TreatPlanDeclines.GetLabel(listPlans[0],treatPlanDeclineGone,listPlans),"A chosen plan that is gone is left out.");
				Assert.AreEqual("The patient declined this plan on 12/10/2026 and chose Option B: implant. To offer it again, save the option again.",
					TreatPlanDeclines.GetSignRefusal(treatPlanDecline,listPlans));
			}
			finally {
				Thread.CurrentThread.CurrentCulture=cultureInfo;
			}
		}

		[TestMethod]
		public void GetForPat_ReadsThePatientsDeclinesOnly() {
			TpDb.Begin();
			Patient patient=PatientT.CreatePatient("Decline",lName:"Btp",fName:"Synthetic");
			Patient patientOther=PatientT.CreatePatient("DeclineOther",lName:"Btp",fName:"Other");
			long treatPlanNumA=InsertSaved(patient.PatNum,"Option A");
			long treatPlanNumB=InsertSaved(patient.PatNum,"Option B");
			long treatPlanNumOther=InsertSaved(patientOther.PatNum,"Other option");
			long treatPlanNumOtherChosen=InsertSaved(patientOther.PatNum,"Other chosen");
			DataCore.NonQ("INSERT INTO treatplandecline (TreatPlanNum,TreatPlanNumChosen,DateTDeclined) VALUES ("+treatPlanNumA+","+treatPlanNumB
				+",'2026-12-10 14:05:00'),("+treatPlanNumOther+","+treatPlanNumOtherChosen+",'2026-12-10 15:00:00')");
			Dictionary<long,TreatPlanDecline> dictDeclines=TreatPlanDeclines.GetForPat(patient.PatNum);
			Assert.AreEqual(1,dictDeclines.Count,"Only the patient's own plans.");
			Assert.AreEqual(treatPlanNumB,dictDeclines[treatPlanNumA].TreatPlanNumChosen);
			Assert.AreEqual(_dateDeclined,dictDeclines[treatPlanNumA].DateTDeclined);
			Assert.IsFalse(dictDeclines.ContainsKey(treatPlanNumB),"The chosen plan is not declined.");
		}

		private static long InsertSaved(long patNum,string heading) {
			return TreatPlans.Insert(new TreatPlan { PatNum=patNum,Heading=heading,TPStatus=TreatPlanStatus.Saved,DateTP=new DateTime(2026,12,9),Note="",
				Signature="",SignaturePractice="" });
		}
	}
}
