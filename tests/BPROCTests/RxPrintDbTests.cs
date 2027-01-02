// The prescriptions of a patient (FormRxManage, FormRxEdit), printed: those that lack what the practice asks for, and those whose print was cancelled, are not marked as printed. On a scratch database;
// nothing is printed.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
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

		private static void BeginWithPageView() {
			if(!ODBuild.IsDebug()) {
				Assert.Inconclusive("Only a debug build shows the page view in place of the printer.");
			}
			ProcDb.Begin();
			if(new ODprintout().SettingsErrorCode!=PrintoutErrorCode.Success) {
				Assert.Inconclusive("No printer on this computer.");
			}
		}

		///<summary>A new prescription is stored before it is printed. The print is cancelled, and the window closed: it is there, and whoever opened the window took it for not made, so that it was entered again. Closed
		///without anything stored, it is still a Cancel.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void ANewPrescription_WhosePrintIsCancelled_IsKnownToWhoOpenedTheWindow(bool isPrintPressed) {
			BeginWithPageView();
			Patient patient=PatientT.CreatePatient(suffix:"RxNew",lName:"Sample",fName:"Jane");
			long provNum=ProviderT.CreateProvider("ExRxN");
			int countPreviews=0;
			List<string> listShown=WindowRig.Run(() => {
				RxPat rxPat=new RxPat { PatNum=patient.PatNum,ProvNum=provNum,RxDate=DateTime.Today,Drug="Example drug",Sig="",Disp="",Refills="",Notes="",SendStatus=RxSendStatus.Unsent };
				using FormRxEdit formRxEdit=new FormRxEdit(patient,rxPat) { IsNew=true };
				Assert.AreNotEqual(IntPtr.Zero,formRxEdit.Handle);
				WindowRig.Call(formRxEdit,"FormRxEdit_Load");
				if(isPrintPressed) {
					WindowRig.Call(formRxEdit,"butPrint_Click");
					Assert.AreEqual(DialogResult.None,formRxEdit.DialogResult,"It stays open.");
				}
				formRxEdit.Close();
				Assert.AreEqual(isPrintPressed,formRxEdit.DialogResult==DialogResult.OK);
				Assert.AreEqual(isPrintPressed,WindowRig.Get<bool>(formRxEdit,"_isNewTriggered"),"Its automations.");
			},form => {
				countPreviews+=form is FormPrintPreview ? 1 : 0;
				return false;//closed
			});
			Assert.AreEqual(isPrintPressed ? 1 : 0,countPreviews,string.Join(" | ",listShown));
			CollectionAssert.AreEqual(isPrintPressed ? new[] { RxSendStatus.Unsent } : Array.Empty<RxSendStatus>(),RxPats.GetAllForPat(patient.PatNum).Select(x => x.SendStatus).ToArray());
		}

		///<summary>The page view (a debug build shows it in place of the printer) is closed without a print, as a user cancels the choice of the printer. The status and the Audit Trail said Printed all the same; Edit Rx
		///stored the status before it printed. Printed, both say so once.</summary>
		[TestMethod]
		[DataRow(1,false,false)]
		[DataRow(2,false,false)]
		[DataRow(1,true,false)]
		[DataRow(1,false,true)]
		[DataRow(2,false,true)]
		[DataRow(1,true,true)]
		public void APrescription_IsMarkedAsPrinted_OnlyWhenItWas(int count,bool isInEditRx,bool isPrinted) {
			BeginWithPageView();
			Patient patient=PatientT.CreatePatient(suffix:"RxTaken",lName:"Sample",fName:"Jane");
			long provNum=ProviderT.CreateProvider("ExRxT");
			for(int i=0;i<count;i++) {
				RxPats.Insert(new RxPat { PatNum=patient.PatNum,ProvNum=provNum,RxDate=new DateTime(2026,3,2),Drug="Example drug "+i,Sig="",Disp="",Refills="",Notes="",SendStatus=RxSendStatus.Unsent });
			}
			int countPreviews=0;
			DialogResult dialogResult=DialogResult.None;
			List<string> listShown;
			try {
				listShown=WindowRig.Run(() => {
					if(isPrinted) {
						PrinterL.PrintPreviewControlOverride=new PrintPreviewControl();//takes the pages, as a printer
					}
					if(isInEditRx) {
						using FormRxEdit formRxEdit=new FormRxEdit(patient,RxPats.GetAllForPat(patient.PatNum).Single());
						Assert.AreNotEqual(IntPtr.Zero,formRxEdit.Handle);
						WindowRig.Call(formRxEdit,"FormRxEdit_Load");
						WindowRig.Call(formRxEdit,"butPrint_Click");
						dialogResult=formRxEdit.DialogResult;
						return;
					}
					using FormRxManage formRxManage=new FormRxManage(patient);
					Assert.AreNotEqual(IntPtr.Zero,formRxManage.Handle);
					WindowRig.Call(formRxManage,"FormRxManage_Load");
					WindowRig.Get<GridOD>(formRxManage,"gridMain").SetSelected(Enumerable.Range(0,count).ToArray(),true);
					WindowRig.Call(formRxManage,"butPrintSelect_Click");
				},form => {
					countPreviews+=form is FormPrintPreview ? 1 : 0;
					return false;//closed
				});
			}
			finally {
				PrinterL.PrintPreviewControlOverride=null;
			}
			string shown=string.Join(" | ",listShown);
			Assert.AreEqual(isPrinted ? 0 : 1,countPreviews,shown);
			CollectionAssert.AreEqual(Enumerable.Repeat(isPrinted ? RxSendStatus.Printed : RxSendStatus.Unsent,count).ToArray(),RxPats.GetAllForPat(patient.PatNum).Select(x => x.SendStatus).ToArray(),shown);
			int CountLines(string text) => OpenPmsDentalBusiness.DataCore.GetTable("SELECT 1 FROM securitylog WHERE PatNum="+patient.PatNum+" AND LogText LIKE '"+text+"'").Rows.Count;
			Assert.AreEqual(isPrinted ? count : 0,CountLines("Printed as: %"));
			Assert.AreEqual(isPrinted ? count : 0,CountLines("Send Status of Rx % to Printed"));
			if(isInEditRx) {
				Assert.AreEqual(isPrinted ? DialogResult.OK : DialogResult.None,dialogResult,"Not printed, the window stays open.");
			}
		}

		///<summary>Directions that do not fit on the program's own prescription: refused with the field's name, and nothing says that it was printed: no status, no line in the Audit Trail. The printer is there, and
		///would have taken it.</summary>
		[TestMethod]
		[DataRow(1,false)]
		[DataRow(2,false)]
		[DataRow(1,true)]
		public void APrescription_WhoseDirectionsDoNotFit_IsNotPrinted_AndNothingSaysItWas(int count,bool isInEditRx) {
			BeginWithPageView();
			Patient patient=PatientT.CreatePatient(suffix:"RxLong",lName:"Sample",fName:"Jane");
			long provNum=ProviderT.CreateProvider("ExRxL");
			string sig="Morning: one tablet\r\nNoon: one tablet\r\nEvening: one tablet\r\nNight: none\r\nStop after five days";//it has room for four lines
			for(int i=0;i<count;i++) {
				RxPats.Insert(new RxPat { PatNum=patient.PatNum,ProvNum=provNum,RxDate=new DateTime(2026,3,2),Drug="Example drug "+i,Sig=sig,Disp="20",Refills="0",Notes="",SendStatus=RxSendStatus.Unsent });
			}
			DialogResult dialogResult=DialogResult.None;
			List<string> listShown;
			try {
				listShown=WindowRig.Run(() => {
					PrinterL.PrintPreviewControlOverride=new PrintPreviewControl();//takes the pages, as a printer
					if(isInEditRx) {
						using FormRxEdit formRxEdit=new FormRxEdit(patient,RxPats.GetAllForPat(patient.PatNum).Single());
						Assert.AreNotEqual(IntPtr.Zero,formRxEdit.Handle);
						WindowRig.Call(formRxEdit,"FormRxEdit_Load");
						WindowRig.Call(formRxEdit,"butPrint_Click");
						dialogResult=formRxEdit.DialogResult;
						return;
					}
					using FormRxManage formRxManage=new FormRxManage(patient);
					Assert.AreNotEqual(IntPtr.Zero,formRxManage.Handle);
					WindowRig.Call(formRxManage,"FormRxManage_Load");
					WindowRig.Get<GridOD>(formRxManage,"gridMain").SetSelected(Enumerable.Range(0,count).ToArray(),true);
					WindowRig.Call(formRxManage,"butPrintSelect_Click");
				});
			}
			finally {
				PrinterL.PrintPreviewControlOverride=null;
			}
			Assert.AreEqual(1,listShown.Count(x => x.Contains("The prescription is not printed") && x.Contains("the directions")),string.Join(" | ",listShown));
			Assert.IsTrue(RxPats.GetAllForPat(patient.PatNum).All(x => x.SendStatus==RxSendStatus.Unsent));
			Assert.AreEqual(0,OpenPmsDentalBusiness.DataCore.GetTable("SELECT 1 FROM securitylog WHERE PatNum="+patient.PatNum+" AND LogText LIKE '%print%'").Rows.Count);
			Assert.AreEqual(DialogResult.None,dialogResult,"The window stays open.");
		}
	}
}
