// The Treatment Plan module at a change of patient (docs/port-notes/READS-TP.md, Deviations): the plans that the next patient declined are read for them, and nothing of the patient before stays when there is none.
// On the scratch database, in a window far off the screen. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using Crud=OpenPmsDentalBusiness.Crud;

namespace BPROCTests {
	[TestClass]
	public class TreatPlanPatientDbTests {
		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		[TestMethod]
		public void TheNextPatient_HasTheirOwnDeclinedPlans_AndNobodyHasNoNote() {
			Patient patientFirst=PatientT.CreatePatient("PlanFirst");
			AddSaved(patientFirst,"Only plan");
			Patient patientNext=PatientT.CreatePatient("PlanNext");
			long treatPlanNumChosen=AddSaved(patientNext,"Option A");
			long treatPlanNumDeclined=AddSaved(patientNext,"Option B");
			DataCore.NonQ("INSERT INTO treatplandecline (TreatPlanNum,TreatPlanNumChosen,DateTDeclined) VALUES("+POut.Long(treatPlanNumDeclined)+","+POut.Long(treatPlanNumChosen)+",'2026-11-20 10:00:00')");
			string headingsFirst="";
			string headingsNext="";
			string rowDeclined="";
			string noteNext="";
			string noteNobody="?";
			try {
				WindowRig.Run(() => {
					ProcDb.Begin();//the connection is the thread's own
					using Form form=new Form { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false,ClientSize=new Size(1500,900) };
					ControlTreat controlTreat=new ControlTreat { Dock=DockStyle.Fill };
					form.Controls.Add(controlTreat);
					form.Show();
					controlTreat.InitializeOnStartup();
					GridOD gridPlans=WindowRig.Get<GridOD>(controlTreat,"gridPlans");
					string GetHeadings() => string.Join("|",gridPlans.Columns.Select(x => x.Heading));
					Control textNote=WindowRig.Get<Control>(controlTreat,"textNote");
					controlTreat.ModuleSelected(patientFirst.PatNum);
					headingsFirst=GetHeadings();
					controlTreat.ModuleSelected(patientNext.PatNum);
					headingsNext=GetHeadings();
					rowDeclined=string.Join("|",gridPlans.ListGridRows.Single(x => x.Cells[2].Text=="Option B").Cells.Select(x => x.Text));
					int row=gridPlans.ListGridRows.FindIndex(x => x.Cells[2].Text=="Option B");
					gridPlans.SetAll(false);
					gridPlans.SetSelected(row,true);
					WindowRig.CallWith(controlTreat,"gridPlans_CellClick",new ODGridClickEventArgs(0,row,MouseButtons.Left));
					noteNext=textNote.Text;
					controlTreat.ModuleSelected(0);
					noteNobody=textNote.Text;
				});
			}
			finally {
				ProcDb.Begin();
				DataCore.NonQ("DELETE FROM treatplandecline WHERE TreatPlanNum="+POut.Long(treatPlanNumDeclined));
			}
			Assert.AreEqual("Date|Status|Heading|Signed",headingsFirst);
			Assert.AreEqual("Date|Status|Heading|Signed|Declined|Chose",headingsNext);
			StringAssert.EndsWith(rowDeclined,"|"+new DateTime(2026,11,20).ToShortDateString()+"|Option A");
			Assert.AreEqual("Note of Option B",noteNext);
			Assert.AreEqual("",noteNobody);
		}

		private static long AddSaved(Patient patient,string heading) {
			return Crud.TreatPlanCrud.Insert(new TreatPlan { PatNum=patient.PatNum,Heading=heading,Note="Note of "+heading,TPStatus=TreatPlanStatus.Saved,TPType=TreatPlanType.Insurance,DateTP=new DateTime(2026,11,20),
				Signature="",SignaturePractice="",SignatureText="",SignaturePracticeText="" });
		}
	}
}
