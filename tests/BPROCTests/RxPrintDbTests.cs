// The prescriptions of a patient (FormRxManage), printed: those that lack what the practice asks for are not printed, and are not marked as printed. On a scratch database; no window is shown and nothing is printed.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class RxPrintDbTests {
		///<summary>Print said that information is missing, printed nothing, and marked the prescriptions as printed all the same, in the Audit Trail too.</summary>
		[TestMethod]
		public void PrescriptionsThatAreNotPrinted_AreNotMarkedAsPrinted() {
			ProcDb.Begin();
			bool isWithProc=PrefC.GetBool(PrefName.RxHasProc);
			Prefs.UpdateBool(PrefName.RxHasProc,true);
			Prefs.RefreshCache();
			try {
				foreach(int count in new[] { 1,2 }) {
					Patient patient=PatientT.CreatePatient(suffix:"RxPrint"+count,lName:"Sample",fName:"Jane");
					long provNum=ProviderT.CreateProvider("ExRx"+count);
					for(int i=0;i<count;i++) {
						RxPats.Insert(new RxPat { PatNum=patient.PatNum,ProvNum=provNum,RxDate=new DateTime(2026,3,2),Drug="Example drug "+i,Sig="",Disp="",Refills="",Notes="",IsProcRequired=true,SendStatus=RxSendStatus.Unsent });
					}
					List<string> listShown=WindowRig.Run(() => {
						using FormRxManage formRxManage=new FormRxManage(patient);
						Assert.AreNotEqual(IntPtr.Zero,formRxManage.Handle);
						WindowRig.Call(formRxManage,"FormRxManage_Load");
						GridOD grid=WindowRig.Get<GridOD>(formRxManage,"gridMain");
						Assert.AreEqual(count,grid.ListGridRows.Count);
						grid.SetAll(true);
						if(grid.SelectedIndices.Length!=count) {
							grid.SetSelected(Enumerable.Range(0,count).ToArray(),true);
						}
						WindowRig.Call(formRxManage,"butPrintSelect_Click");
					});
					Assert.AreEqual(1,listShown.Count,string.Join(" | ",listShown));
					StringAssert.Contains(listShown[0],"missing info");
					CollectionAssert.AreEqual(Enumerable.Repeat(RxSendStatus.Unsent,count).ToArray(),RxPats.GetAllForPat(patient.PatNum).Select(x => x.SendStatus).ToArray(),count+" prescriptions");
					Assert.AreEqual(0,OpenPmsDentalBusiness.DataCore.GetTable("SELECT 1 FROM securitylog WHERE PatNum="+patient.PatNum+" AND LogText LIKE '%Printed%'").Rows.Count,"Nothing in the Audit Trail says so.");
				}
			}
			finally {
				Prefs.UpdateBool(PrefName.RxHasProc,isWithProc);
				Prefs.RefreshCache();
			}
		}
	}
}
