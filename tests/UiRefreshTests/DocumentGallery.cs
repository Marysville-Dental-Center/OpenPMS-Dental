// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2; docs/specs/ui-organization.md #81 to #83): where a document drafted from the chart
// starts, at 100% and 150%, each before (the practice has no drafts on, which looks as the program did before) and after: Edit Claim with Write
// Narrative..., Edit Appointment with Visit Summary..., the Chart with the Print button's menu, and Referrals with Write Letter...; and the letter in the
// program's own letter window. Drawn on DocScreenshots' fictional practice in a scratch database. The document's own window is drawn by
// tests/OpenPmsApiTests/DocumentDraftWindowGallery.cs. Opt-in: OPMS_DOCUMENTS_GALLERY names the folder. Nothing is shown. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class DocumentGallery {
		public const string VARIABLE_FOLDER="OPMS_DOCUMENTS_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		[TestMethod]
		public void Gallery_WhereADocumentStarts_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder.");
			}
			//Referrals is WPF: it draws without a display only when this is set before the process draws first.
			AppContext.SetSwitch("Switch.System.Windows.Media.ShouldRenderEvenWhenNoDisplayDevicesAreAvailable",true);
			string? skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			foreach(string side in new[] { "before","after" }) {
				Directory.CreateDirectory(Path.Combine(folder,side));
			}
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=(CultureInfo)new CultureInfo("en-US",false).Clone();
			cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";
			CultureInfo? cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture;
			CultureInfo.DefaultThreadCurrentCulture=cultureInfo;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=cultureInfo;
					Thread.CurrentThread.CurrentUICulture=cultureInfo;
					DocScreenshotDb.Create(dbName);
					DocSampleData docSampleData=DocSampleData.Insert();
					long patNum=docSampleData.PatNumSelected;
					FormOpenDental.PatNumCur=patNum;
					Patient patient=Patients.GetPat(patNum);
					Family family=Patients.GetFamily(patNum);
					Claim claim=InsertClaim(patient);
					RefAttach refAttach=InsertReferral(patient);
					using Form formMain=new Form();
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach(float scale in new[] { 1f,1.5f }) {
							string suffix="-"+(scale==1f ? "100" : "150");
							foreach(bool isAfter in new[] { false,true }) {
								string side=isAfter ? "after" : "before";
								using DocumentStage documentStage=new DocumentStage(formMain,areDraftsOn:isAfter);
								Func<DocumentWindows?> funcDocumentWindows=() => documentStage.Windows;
								FB3Gallery.Save(folder,side+"/edit-claim"+suffix,listSaved,listFailed,() => FB3Gallery.DrawDialogAt(
									new FormClaimEdit(Claims.GetClaim(claim.ClaimNum),patient,family) { FuncDocumentWindows=funcDocumentWindows },scale));
								FB3Gallery.Save(folder,side+"/edit-appointment"+suffix,listSaved,listFailed,() => FB3Gallery.DrawDialogAt(
									new FormApptEdit(docSampleData.AptNumSelected) { FuncDocumentWindows=funcDocumentWindows },scale));
								DrawReferrals(patNum,isAfter,scale,Path.Combine(folder,side,"referrals"+suffix+".png"));
								FB3Gallery.Save(folder,side+"/chart"+suffix,listSaved,listFailed,() => DrawChart(patNum,scale,documentStage.Windows));
							}
							using(DocumentStage documentStage=new DocumentStage(formMain,hasAftercare:false)) {//an OpenPMS API that cannot write a summary safely
								FB3Gallery.Save(folder,"after/edit-appointment-older-api"+suffix,listSaved,listFailed,() => FB3Gallery.DrawDialogAt(
									new FormApptEdit(docSampleData.AptNumSelected) { FuncDocumentWindows=() => documentStage.Windows },scale));
								FB3Gallery.Save(folder,"after/chart-older-api"+suffix,listSaved,listFailed,() => DrawChart(patNum,scale,documentStage.Windows));
							}
							FB3Gallery.Save(folder,"after/letter"+suffix,listSaved,listFailed,() => FB3Gallery.DrawDialogAt(new FormSheetFillEdit {
								SheetCur=DocumentWindows.MakeLetter(refAttach,"Thank you for seeing "+patient.GetNameFL()+" about tooth 30.\r\n\r\nThe tooth aches at night and to cold, "
									+"lingering for about a minute, and is tender to percussion. The X-ray shows deep distal decay close to the pulp.\r\n\r\nOnce the root canal treatment is done, "
									+"we plan a ceramic crown on it here. Please call us at 555-0100 with any question.") },scale));
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
					}
				},TimeSpan.FromMinutes(20));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				FormOpenDental.PatNumCur=0;
				DocScreenshotDb.Drop(dbName);
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
			Assert.AreEqual(18,listSaved.Count);
		}

		///<summary>The main window as Referrals finds it.</summary>
		private sealed class Desk:Form,IDocumentDesk {
			public bool AreDocumentsShown { get; set; }
			public void WriteLetter(RefAttach refAttach) { }
		}

		private static void DrawReferrals(long patNum,bool isAfter,float scale,string path) {
			using Desk desk=new Desk { AreDocumentsShown=isAfter,Opacity=0,ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new Point(-3000,-3000) };
			desk.Show();
			FrmReferralsPatient frmReferralsPatient=new FrmReferralsPatient { PatNum=patNum };
			((EventHandler?)typeof(FrmODBase).GetField("Load",FLAGS)!.GetValue(frmReferralsPatient))?.Invoke(frmReferralsPatient,EventArgs.Empty);
			PerfFixGallery.RenderWpf(frmReferralsPatient,scale,path);
			Assert.IsTrue(File.Exists(path),"WPF drew nothing in this session (disconnected or locked): "+path);
			Assert.AreEqual(isAfter,((WpfControls.UI.Button)frmReferralsPatient.FindName("butLetter")).Visible);
		}

		private static Claim InsertClaim(Patient patient) {
			InsSub insSub=InsSubs.GetOne(PatPlans.Refresh(patient.PatNum)[0].InsSubNum);
			Procedure procedure=Procedures.Refresh(patient.PatNum).Where(x => x.ProcStatus==ProcStat.C).OrderByDescending(x => x.ProcDate).ThenBy(x => x.ProcNum).First();
			Claim claim=new Claim { PatNum=patient.PatNum,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,PatRelat=Relat.Self,ClaimType="P",ClaimStatus="W",DateService=procedure.ProcDate,
				ProvTreat=procedure.ProvNum,ProvBill=procedure.ProvNum,ClaimFee=procedure.ProcFee,ClaimForm=PrefC.GetLong(PrefName.DefaultClaimForm) };
			Claims.Insert(claim);
			ClaimProcs.Insert(new ClaimProc { ClaimNum=claim.ClaimNum,ProcNum=procedure.ProcNum,PatNum=patient.PatNum,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,ProvNum=procedure.ProvNum,
				Status=ClaimProcStatus.NotReceived,FeeBilled=procedure.ProcFee,InsPayEst=Math.Round(procedure.ProcFee*0.8,2),AllowedOverride=-1,CopayAmt=-1,PaidOtherIns=-1,
				BaseEst=procedure.ProcFee*0.8,ProcDate=procedure.ProcDate,DateCP=procedure.ProcDate,CodeSent=ProcedureCodes.GetStringProcCode(procedure.CodeNum),LineNumber=1 });
			return claim;
		}

		private static RefAttach InsertReferral(Patient patient) {
			Referral referral=new Referral { LName="Placeholder",FName="Morgan",Title="DDS",IsDoctor=true,EMail="morgan.placeholder@example.com",Address="22 Fixture Lane",Address2="",
				City="Exampleville",ST="WA",Zip="00000",Telephone="" };
			Referrals.Insert(referral);
			Referrals.RefreshCache();
			RefAttach refAttach=new RefAttach { ReferralNum=referral.ReferralNum,PatNum=patient.PatNum,RefType=ReferralType.RefTo,RefDate=new DateTime(2026,12,8),
				Note="evaluate #30 for root canal treatment",ProvNum=patient.PriProv };
			RefAttaches.Insert(refAttach);
			return refAttach;
		}

		///<summary>The Chart; with documents there, the menu of its Print button under it.</summary>
		private static Bitmap DrawChart(long patNum,float scale,DocumentWindows documentWindows) {
			Bitmap? bitmapMenu=null;
			Point pointMenu=Point.Empty;
			Bitmap bitmapModule=FB3Gallery.DrawChart(patNum,scale,controlChart => {
				controlChart.StartVisitSummary(documentWindows);
				controlChart.LayoutToolBar();
				ToolBarOD toolBarOD=(ToolBarOD)typeof(ControlChart).GetField("ToolBarMain",FLAGS)!.GetValue(controlChart)!;
				ODToolBarButton toolBarButton=toolBarOD.Buttons["Print"];
				if(!documentWindows.IsShown) {
					Assert.AreNotEqual(ODToolBarButtonStyle.DropDownButton,toolBarButton.Style);
					return;
				}
				ContextMenuStrip contextMenuStrip=toolBarButton.ContextMenuStripDropDown;
				contextMenuStrip.Show(toolBarOD,new Point(0,toolBarOD.Height));
				Application.DoEvents();
				try {
					bitmapMenu=new Bitmap(contextMenuStrip.Width,contextMenuStrip.Height,PixelFormat.Format24bppRgb);
					contextMenuStrip.DrawToBitmap(bitmapMenu,new Rectangle(Point.Empty,bitmapMenu.Size));
				}
				finally {
					contextMenuStrip.Close();
				}
				Rectangle rectangle=DesignSheetWindows.GetBoundsIn(toolBarOD,controlChart.Parent);
				pointMenu=new Point(rectangle.Left+toolBarButton.Bounds.Left,rectangle.Bottom);
			});
			if(bitmapMenu!=null) {
				using(bitmapMenu)
				using(Graphics g=Graphics.FromImage(bitmapModule)) {
					g.DrawImage(bitmapMenu,pointMenu.X,pointMenu.Y,bitmapMenu.Width,bitmapMenu.Height);
				}
			}
			return bitmapModule;
		}
	}
}
