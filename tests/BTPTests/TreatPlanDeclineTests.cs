// TP-DECLINE (docs/specs/declined-treatment-plans.md): the declined treatment plan options in the Treatment Plan module. The plan list's columns
// (Open Dental's unless the plans need more; each kind of data in its own column, owner 2026-12-11) and cells, Sign's refusal, and the decline lookup on the scratch database (rows written as
// the OpenPMS API writes them; the program never writes the table). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BTPTests {
	[TestClass]
	public class TreatPlanDeclineTests {
		private static readonly DateTime _dateDeclined=new DateTime(2026,12,10,14,5,0);

		private static List<TreatPlan> MakePlans() {
			return new List<TreatPlan> {
				new TreatPlan { TreatPlanNum=1,Heading="Option A: crown",TPStatus=TreatPlanStatus.Saved,DateTP=new DateTime(2026,12,9),Signature="" },
				new TreatPlan { TreatPlanNum=2,Heading="Option B: implant",TPStatus=TreatPlanStatus.Saved,DateTP=new DateTime(2026,12,9),Signature="sig",DateTSigned=new DateTime(2026,12,10,14,5,0) },
				new TreatPlan { TreatPlanNum=3,Heading="Option C: bridge",TPStatus=TreatPlanStatus.Saved,DateTP=new DateTime(2026,12,9),Signature="sig",DateTSigned=new DateTime(2026,12,1,9,0,0) },
			};
		}

		[TestMethod]
		public void Columns_OpenDentalsUnlessThePlansNeedMore() {
			List<TreatPlan> listPlans=MakePlans();
			Dictionary<long,TreatPlanDecline> dictNone=new Dictionary<long,TreatPlanDecline>();
			List<GridColumn> listColumns=TreatPlanListGrid.GetColumns(listPlans,dictNone);
			CollectionAssert.AreEqual(new[] { "Date","Status","Heading","Signed" },listColumns.Select(x => x.Heading).ToArray(),"No decline, no responsible party: Open Dental's list.");
			Assert.IsFalse(TreatPlanListGrid.NeedsHorizontalScroll(listColumns));
			Dictionary<long,TreatPlanDecline> dictDeclines=new Dictionary<long,TreatPlanDecline> { { 1,new TreatPlanDecline { TreatPlanNum=1,TreatPlanNumChosen=2,DateTDeclined=_dateDeclined } } };
			listPlans[2].ResponsParty=55;
			listColumns=TreatPlanListGrid.GetColumns(listPlans,dictDeclines);
			CollectionAssert.AreEqual(new[] { "Date","Status","Heading","Signed","Declined","Chose","Resp Party" },listColumns.Select(x => x.Heading).ToArray());
			Assert.IsTrue(TreatPlanListGrid.NeedsHorizontalScroll(listColumns),"More than Open Dental's columns: the list scrolls sideways.");
		}

		[TestMethod]
		public void Cells_EachKindInItsOwnColumn_TheHeadingAlone() {
			CultureInfo cultureInfo=Thread.CurrentThread.CurrentCulture;
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
			try {
				List<TreatPlan> listPlans=MakePlans();
				listPlans[2].ResponsParty=55;
				Dictionary<long,TreatPlanDecline> dictDeclines=new Dictionary<long,TreatPlanDecline> {
					{ 1,new TreatPlanDecline { TreatPlanNum=1,TreatPlanNumChosen=2,DateTDeclined=_dateDeclined } },
					{ 3,new TreatPlanDecline { TreatPlanNum=3,TreatPlanNumChosen=99,DateTDeclined=_dateDeclined } },
				};
				Func<long,string> funcName=x => x==55 ? "Example, Pat" : throw new AssertFailedException("Asked a name for "+x);
				CollectionAssert.AreEqual(new[] { "12/9/2026","Saved","Option A: crown","","12/10/2026","Option B: implant","" },
					TreatPlanListGrid.GetCells(listPlans[0],listPlans,dictDeclines,funcName).ToArray(),"An unsigned option declined; its heading alone.");
				CollectionAssert.AreEqual(new[] { "12/9/2026","Saved","Option B: implant","X","","","" },
					TreatPlanListGrid.GetCells(listPlans[1],listPlans,dictDeclines,funcName).ToArray(),"The chosen plan: signed, not declined.");
				CollectionAssert.AreEqual(new[] { "12/9/2026","Saved","Option C: bridge","X","12/10/2026","","Example, Pat" },
					TreatPlanListGrid.GetCells(listPlans[2],listPlans,dictDeclines,funcName).ToArray(),
					"Signed, later declined; the chosen plan is gone; the responsible party in its column, not under the heading.");
				Assert.AreEqual("The patient declined this plan on 12/10/2026 and chose Option B: implant. To offer it again, save the option again.",
					TreatPlanDeclines.GetSignRefusal(dictDeclines[1],listPlans));
				Assert.AreEqual("The patient declined this plan on 12/10/2026. To offer it again, save the option again.",
					TreatPlanDeclines.GetSignRefusal(dictDeclines[3],listPlans),"A chosen plan that is gone is left out.");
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
