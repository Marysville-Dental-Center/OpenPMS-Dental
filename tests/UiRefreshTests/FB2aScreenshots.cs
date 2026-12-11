// FB-2a's pictures in use (docs/port-notes/FB-2a.md, the gallery): the Chart module with a note typed in its row, Sign Note, and Edit Claim
// with a payment typed into its procedure grid, on DocScreenshots' fictional practice in a scratch database (DocScreenshotDb). The parts
// FB-2a added are reached by name (reflection), so this file also builds on main before FB-2a, where it draws the before pictures and skips
// what did not exist.
// Opt-in: OPMS_FB2A_SCREENSHOTS names the folder; skipped otherwise (the no-database rule of this project). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class FB2aScreenshots {
		public const string VARIABLE_FOLDER="OPMS_FB2A_SCREENSHOTS";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		[TestMethod]
		public void FB2aScreenshots_InUse_WithFictionalData() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for FB-2a's pictures.");
			}
			string skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=(CultureInfo)new CultureInfo("en-US",false).Clone();
			cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";
			CultureInfo cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture;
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
					List<Procedure> listProcedures=Procedures.Refresh(patNum).FindAll(x => x.ProcStatus==ProcStat.C)
						.OrderByDescending(x => x.ProcDate).ThenBy(x => x.ProcNum).ToList();
					List<Procedure> listProceduresLastVisit=listProcedures.FindAll(x => x.ProcDate==new DateTime(2026,6,16));
					//Notes of the last visit, unsigned, as an assistant leaves them for the dentist.
					InsertNote(listProceduresLastVisit[0],"Periodic exam. No new caries. Gingiva healthy. Reviewed home care.");
					InsertNote(listProceduresLastVisit[1],"Four bitewings taken. Incipient lesion on 30-O noted, to watch.");
					Claim claim=InsertClaim(patient,listProceduresLastVisit);
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						DrawChart(folder,listSaved,listFailed,patNum,listProceduresLastVisit[2].ProcNum);
						DrawSignNote(folder,listSaved,listFailed,listProceduresLastVisit.Take(2).Select(x => x.ProcNum).ToList());
						DocScreenshots.Save(folder,"fb2a-claim-edit",listSaved,listFailed,
							() => DocScreenshots.DrawDialog(new FormClaimEdit(Claims.GetClaim(claim.ClaimNum),patient,family)));
						if(typeof(FormClaimEdit).GetMethod("PayInPlace_StageReceiving",FLAGS)!=null) {
							DocScreenshots.Save(folder,"fb2a-claim-typing",listSaved,listFailed,
								() => DocScreenshots.DrawDialog(new FormClaimEdit(Claims.GetClaim(claim.ClaimNum),patient,family),TypePayment));
						}
						//A group note typed in its row (design 3.6), drawn last: the group note it adds would show in the pictures above.
						if(typeof(ControlChart).GetMethod("NoteRow_Open",FLAGS)!=null) {
							long procNumGroup=InsertGroupNote(listProcedures.FindAll(x => x.ProcDate==new DateTime(2025,12,9)));
							DrawGroupNote(folder,listSaved,listFailed,patNum,procNumGroup);
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
					}
				},TimeSpan.FromMinutes(15));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				FormOpenDental.PatNumCur=0;
				try {
					DocScreenshotDb.Drop(dbName);
				}
				catch(Exception) {
					//A failed drop leaves it on the local server: drop docs_screens_* by hand.
				}
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			File.WriteAllLines(Path.Combine(folder,"fb2a-screenshots-failed.txt"),listFailed);
			Assert.IsTrue(listSaved.Count>0,"No picture made: "+string.Join("; ",listFailed));
			//The how-to guides' pictures (docs/how-to: type notes in Progress Notes, enter a claim payment), under docs/screenshots' names.
			foreach((string from,string to) in new[] { ("fb2a-chart-note-in-row","howto-note-in-row"),("fb2a-group-note-in-row","howto-group-note-in-row"),
				("fb2a-sign-note","howto-sign-notes"),("fb2a-claim-typing","howto-claim-payment") })
			{
				string pathFrom=Path.Combine(folder,from+".png");
				if(File.Exists(pathFrom)) {
					File.Copy(pathFrom,Path.Combine(folder,to+".png"),overwrite:true);
				}
			}
		}

		private static void InsertNote(Procedure procedure,string note) {
			ProcNotes.Insert(new ProcNote { PatNum=procedure.PatNum,ProcNum=procedure.ProcNum,UserNum=Security.CurUser.UserNum,Note=note,
				EntryDateTime=new DateTime(2026,6,16,10,30,0) });
		}

		///<summary>A primary claim, sent, for the procedures, with the plan's estimates (80% of each fee, a 50.00 deductible on the first).</summary>
		private static Claim InsertClaim(Patient patient,List<Procedure> listProcedures) {
			List<PatPlan> listPatPlans=PatPlans.Refresh(patient.PatNum);
			InsSub insSub=InsSubs.GetOne(listPatPlans[0].InsSubNum);
			Claim claim=new Claim {
				PatNum=patient.PatNum,
				PlanNum=insSub.PlanNum,
				InsSubNum=insSub.InsSubNum,
				PatRelat=Relat.Self,
				ClaimType="P",
				ClaimStatus="S",
				DateService=listProcedures[0].ProcDate,
				DateSent=listProcedures[0].ProcDate.AddDays(1),
				ProvTreat=listProcedures[0].ProvNum,
				ProvBill=listProcedures[0].ProvNum,
				ClaimFee=listProcedures.Sum(x => x.ProcFee),
				ClaimForm=PrefC.GetLong(PrefName.DefaultClaimForm),
			};
			Claims.Insert(claim);
			for(int i=0;i<listProcedures.Count;i++) {
				double dedApplied=i==0 ? 50 : 0;
				ClaimProcs.Insert(new ClaimProc {
					ClaimNum=claim.ClaimNum,
					ProcNum=listProcedures[i].ProcNum,
					PatNum=patient.PatNum,
					PlanNum=insSub.PlanNum,
					InsSubNum=insSub.InsSubNum,
					ProvNum=listProcedures[i].ProvNum,
					Status=ClaimProcStatus.NotReceived,
					FeeBilled=listProcedures[i].ProcFee,
					DedApplied=dedApplied,
					InsPayEst=Math.Round((listProcedures[i].ProcFee-dedApplied)*0.8,2),
					AllowedOverride=-1,
					CopayAmt=-1,
					PaidOtherIns=-1,
					BaseEst=listProcedures[i].ProcFee*0.8,
					ProcDate=listProcedures[i].ProcDate,
					DateCP=listProcedures[i].ProcDate,
					CodeSent=ProcedureCodes.GetStringProcCode(listProcedures[i].CodeNum),
					LineNumber=(byte)(i+1),
				});
			}
			return claim;
		}

		///<summary>The Chart module with the last visit's progress notes; after FB-2a, the third procedure's note open in its row with a note typed.
		///Only the progress notes grid's part of the module is kept (the tooth chart is WPF, which a session without a desktop does not draw).
		///</summary>
		private static void DrawChart(string folder,List<string> listSaved,List<string> listFailed,long patNum,long procNumOpen) {
			MethodInfo methodInfoOpen=typeof(ControlChart).GetMethod("NoteRow_Open",FLAGS);
			try {
			DocScreenshots.Save(folder,"fb2a-chart-note-in-row",listSaved,listFailed,() => {
				Bitmap bitmapModule=DocScreenshots.DrawModule(EnumModuleType.Chart,new ControlChart(),control => {
					ControlChart controlChart=(ControlChart)control;
					//The main window gives the module its patient data (FormOpenDental: controlChart.Pd).
					controlChart.Pd=new PatientData();
					//The module asks the main window whether the dashboard shows (FormOpenDental.IsDashboardVisible): a stand-in without one.
					SetMainWindowStandIn();
					controlChart.InitializeOnStartup();
					//The main window handles the notes list's pages; without a handler the list paints a warning over itself.
					object gridProg=typeof(ControlChart).GetField("gridProg",FLAGS).GetValue(controlChart);
					EventInfo eventInfoPage=gridProg.GetType().GetEvent("PageChanged");
					if(eventInfoPage!=null) {
						eventInfoPage.AddEventHandler(gridProg,Delegate.CreateDelegate(eventInfoPage.EventHandlerType,typeof(FB2aScreenshots).GetMethod(nameof(OnPageChanged),BindingFlags.Static|BindingFlags.NonPublic)));
					}
					controlChart.ModuleSelected(patNum);
					MatchScreenColumns(controlChart);
					if(methodInfoOpen==null) {
						return;
					}
					int rowIndex=(int)typeof(ControlChart).GetMethod("NoteRow_FindRowIndex",FLAGS).Invoke(controlChart,new object[] { procNumOpen });
					InvokeOpen(methodInfoOpen,controlChart,rowIndex);
					DocScreenshots.Settle();
					if(typeof(ControlChart).GetField("_textNoteRow",FLAGS).GetValue(controlChart) is Control textNoteRow) {
						textNoteRow.Text="Adult prophy. Light plaque, no calculus. OHI given; patient to floss nightly.";
					}
				});
				return bitmapModule;
			});
			}
			finally {
				ClearMainWindowStandIn();
			}
		}

		///<summary>A FormOpenDental never constructed, with only the split container the dashboard check reads (its dashboard side collapsed),
		///set as the main window's singleton for the Chart module's picture; ClearMainWindowStandIn puts the singleton back.</summary>
		internal static void SetMainWindowStandIn() {//internal: ModuleWindowsGallery (FB-2c) draws the Chart too
			FormOpenDental formOpenDental=(FormOpenDental)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(FormOpenDental));
			OpenPmsDental.UI.SplitContainer splitContainer=new OpenPmsDental.UI.SplitContainer();
			splitContainer.Panel2Collapsed=true;
			typeof(FormOpenDental).GetField("splitContainer",FLAGS).SetValue(formOpenDental,splitContainer);
			typeof(FormOpenDental).GetField("_formOpenDentalSingleton",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public).SetValue(null,formOpenDental);
		}

		///<summary>NoteRow_Open(rowIndex), its other parameters left at their defaults (FB-3a added the click point).</summary>
		internal static void InvokeOpen(MethodInfo methodInfoOpen,ControlChart controlChart,int rowIndex) {
			object[] arrayArgs=new object[methodInfoOpen.GetParameters().Length];
			arrayArgs[0]=rowIndex;
			methodInfoOpen.Invoke(controlChart,arrayArgs);
		}

		internal static void OnPageChanged(object sender,OpenPmsDental.UI.ODGridPageEventArgs e) {
		}

		internal static void ClearMainWindowStandIn() {
			typeof(FormOpenDental).GetField("_formOpenDentalSingleton",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public).SetValue(null,null);
		}

		///<summary>A group note over the procedures, as the Chart's Group Note item makes it (EC, the group code, one item per procedure), with a
		///note an assistant typed. Returns its ProcNum.</summary>
		private static long InsertGroupNote(List<Procedure> listProcedures) {
			Procedure procedureGroup=new Procedure {
				PatNum=listProcedures[0].PatNum,
				ProcStatus=ProcStat.EC,
				DateEntryC=listProcedures[0].ProcDate,
				ProcDate=listProcedures[0].ProcDate,
				ProvNum=listProcedures[0].ProvNum,
				CodeNum=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode),
			};
			Procedures.Insert(procedureGroup);
			foreach(Procedure procedure in listProcedures) {
				ProcGroupItems.Insert(new ProcGroupItem { ProcNum=procedure.ProcNum,GroupNum=procedureGroup.ProcNum });
			}
			ProcNotes.Insert(new ProcNote { PatNum=procedureGroup.PatNum,ProcNum=procedureGroup.ProcNum,UserNum=Security.CurUser.UserNum,
				Note="Recall visit. Exam and adult prophy.",EntryDateTime=new DateTime(2025,12,9,11,0,0) });
			return procedureGroup.ProcNum;
		}

		///<summary>The Chart with the group note: as it is, then open for typing in its row (3.6) with a short and a long note (the row grows
		///to the full note; the list scrolls).</summary>
		private static void DrawGroupNote(string folder,List<string> listSaved,List<string> listFailed,long patNum,long procNumGroup) {
			foreach(int mode in new[] { 0,1,2 }) {
				try {
					string name=mode==0 ? "fb2a-group-note-today" : mode==1 ? "fb2a-group-note-in-row" : "fb2a-group-note-in-row-long";
					DocScreenshots.Save(folder,name,listSaved,listFailed,() => DocScreenshots.DrawModule(EnumModuleType.Chart,new ControlChart(),control => {
						ControlChart controlChart=(ControlChart)control;
						controlChart.Pd=new PatientData();
						SetMainWindowStandIn();
						controlChart.InitializeOnStartup();
						object gridProg=typeof(ControlChart).GetField("gridProg",FLAGS).GetValue(controlChart);
						EventInfo eventInfoPage=gridProg.GetType().GetEvent("PageChanged");
						eventInfoPage?.AddEventHandler(gridProg,Delegate.CreateDelegate(eventInfoPage.EventHandlerType,
							typeof(FB2aScreenshots).GetMethod(nameof(OnPageChanged),BindingFlags.Static|BindingFlags.NonPublic)));
						controlChart.ModuleSelected(patNum);
						if(mode==0) {
							MatchScreenColumns(controlChart);
							return;
						}
						int rowGroup=(int)typeof(ControlChart).GetMethod("NoteRow_FindRowIndex",FLAGS).Invoke(controlChart,new object[] { procNumGroup });
						OpenPmsDental.UI.GridOld grid=(OpenPmsDental.UI.GridOld)gridProg;
						grid.SetAll(false);
						grid.SetSelected(rowGroup,true);
						InvokeOpen(typeof(ControlChart).GetMethod("NoteRow_Open",FLAGS),controlChart,rowGroup);
						Control textNoteRow=(Control)typeof(ControlChart).GetField("_textNoteRow",FLAGS).GetValue(controlChart);
						textNoteRow.Text=mode==1 ? "Recall visit. Exam and adult prophy. BP 118/76. No changes to medical history; next recall in 6 months."
							: string.Join("\r\n",new[] { "Recall visit. Exam and adult prophy.","BP 118/76, pulse 72. No changes to medical history.",
								"Light plaque lower anteriors; no calculus. Gingiva pink and firm.","Bitewings not due. Fluoride varnish declined.",
								"OHI: floss nightly, soft brush. Patient asked about whitening; info given.","Medications reviewed: none new. Allergies: none.",
								"Perio: generalized 2-3 mm, bleeding on probing at #3 and #14 only.","Occlusion stable; no wear facets. TMJ: no clicking.",
								"Oral cancer screening: negative.","Existing restorations intact; #30-O incipient lesion unchanged.",
								"Discussed sealant on #31; patient will think about it.","Next recall in 6 months with bitewings." });
						typeof(ControlChart).GetMethod("NoteRow_Layout",FLAGS).Invoke(controlChart,null);
						MatchScreenColumns(controlChart);
					}));
				}
				finally {
					ClearMainWindowStandIn();
				}
			}
		}

		///<summary>On screen the Progress Notes list is as wide as its columns plus its scroll bar (FillDownFitColumns), and the grid leaves the
		///scroll bar's width out of its last column. In a window never shown the scroll bar reads as hidden (Control.Visible, as for the signal
		///buttons), so the last column takes that width too and its text, centred, slips under the scroll bar. Description gives up that width
		///here, so the last column's text sits where it does on screen.</summary>
		private static void MatchScreenColumns(UserControl control) {
			OpenPmsDental.UI.GridOld grid=(OpenPmsDental.UI.GridOld)typeof(ControlChart).GetField("gridProg",FLAGS).GetValue(control);
			for(int i=0;i<grid.Columns.Count-1;i++) {
				if(grid.Columns[i].Heading=="Description") {
					grid.Columns[i].ColWidth-=17;//the scroll bar at 96 dpi
					grid.Invalidate();
					return;
				}
			}
		}

		private static void DrawSignNote(string folder,List<string> listSaved,List<string> listFailed,List<long> listProcNums) {
			Type typeSignNotes=typeof(FormClaimEdit).Assembly.GetType("OpenPmsDental.FormSignNotes");
			if(typeSignNotes==null) {
				return;
			}
			DocScreenshots.Save(folder,"fb2a-sign-note",listSaved,listFailed,() => {
				Func<long,bool> funcHasDraft=x => false;
				FormODBase form=(FormODBase)Activator.CreateInstance(typeSignNotes,new object[] { listProcNums,funcHasDraft });
				return DocScreenshots.DrawDialog(form);
			});
		}

		///<summary>A payment being typed: the first edit stages the rows By Procedure takes; the exam paid 9.60 after the deductible with an
		///allowed fee of 60.00 and a 2.00 write-off, the bitewings as estimated, the cleaning 85.00, the remark on the bitewings.
		///The rows are shaded and the status box reads Received in italic until Save Payment (owner, 2026-12-03: both).</summary>
		private static void TypePayment(FormODBase form) {
			typeof(FormClaimEdit).GetMethod("PayInPlace_StageReceiving",FLAGS).Invoke(form,null);
			IDictionary dictStaged=(IDictionary)typeof(FormClaimEdit).GetField("_dictPayStaged",FLAGS).GetValue(form);
			List<long> listClaimProcNums=((List<ClaimProc>)typeof(FormClaimEdit).GetField("_listClaimProcsForClaim",FLAGS).GetValue(form))
				.Select(x => x.ClaimProcNum).ToList();
			ClaimProc claimProcExam=(ClaimProc)dictStaged[listClaimProcNums[0]];
			ClaimPayEntry.ApplyCell(claimProcExam,ClaimPayCell.Allowed,"60.00");
			ClaimPayEntry.ApplyCell(claimProcExam,ClaimPayCell.InsPay,"9.60");
			ClaimPayEntry.ApplyCell(claimProcExam,ClaimPayCell.WriteOff,"2.00");
			ClaimProc claimProcBitewings=(ClaimProc)dictStaged[listClaimProcNums[1]];
			ClaimPayEntry.ApplyCell(claimProcBitewings,ClaimPayCell.Remarks,"Paid at 80%");
			ClaimProc claimProcCleaning=(ClaimProc)dictStaged[listClaimProcNums[2]];
			ClaimPayEntry.ApplyCell(claimProcCleaning,ClaimPayCell.InsPay,"85.00");
			typeof(FormClaimEdit).GetMethod("FillGrids",FLAGS,null,new[] { typeof(bool) },null).Invoke(form,new object[] { false });
			typeof(FormClaimEdit).GetMethod("PayInPlace_RefreshRowTexts",FLAGS).Invoke(form,new object[] { -1,-1 });
		}
	}
}
