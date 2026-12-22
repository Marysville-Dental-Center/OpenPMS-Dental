// The gallery of FB-4 (docs/specs/fb4-revisions.md, section 7), drawn at 100% and 150% on DocScreenshots' fictional practice in a scratch
// database (DocScreenshotDb), with FB3Gallery's helpers. Pictures: Progress Notes with a group note's procedures right above it; the group note
// open at a click, beside the same note closed (the two are compared pixel by pixel: opening a note must change nothing on screen, the counts
// go to fb4-gallery-compare.txt); the group note's bar clicked, its procedures selected with it; the Group Note window a new group note opens;
// the tooth chart at its largest. FB-4k: the note runs to the list's last column.
// Opt-in: OPMS_FB4_GALLERY names the folder; skipped otherwise (the no-database rule of this project). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class FB4Gallery {
		public const string VARIABLE_FOLDER="OPMS_FB4_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		[TestMethod]
		public void Gallery_FB4_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the FB-4 pictures.");
			}
			string skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			List<string> listCompare=new List<string>();
			List<string> listNoteSpan=new List<string>();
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
					List<Procedure> listProcedures=Procedures.Refresh(patNum);
					long procNumGroup=FB2aScreenshots.InsertGroupNote(listProcedures.FindAll(x => x.ProcStatus==ProcStat.C && x.ProcDate==new DateTime(2025,12,9)));
					//a note that wraps, with a blank line: the closed and the open note must still match line for line
					Procedure procedureGroupNote=Procedures.GetOneProc(procNumGroup,true);
					Procedure procedureGroupNoteOld=procedureGroupNote.Copy();
					procedureGroupNote.Note="Recall visit. Exam and adult prophy. Patient reports no sensitivity; home care reviewed with the patient, "
						+"flossing once a day recommended and a soft brush.\r\n\r\nBP 118/76. Next recall in six months.";
					Procedures.Update(procedureGroupNote,procedureGroupNoteOld);
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach(float scale in new[] { 1f,1.5f }) {
							string suffix="-"+(scale==1f ? "100" : "150");
							//FB-4a: the procedures above their group note; the note closed and open at a click, compared
							Bitmap bitmapClosed=null;
							Bitmap bitmapOpen=null;
							FB3Gallery.Save(folder,"fb4a-group-note-closed"+suffix,listSaved,listFailed,() => {
								bitmapClosed=FB3Gallery.DrawChart(patNum,scale,controlChart => listNoteSpan.Add(GetNoteSpanProblem(controlChart,suffix)));
								return new Bitmap(bitmapClosed);
							});
							FB3Gallery.Save(folder,"fb4a-group-note-open"+suffix,listSaved,listFailed,() => {
								bitmapOpen=FB3Gallery.DrawChart(patNum,scale,controlChart => OpenWithoutSelecting(controlChart,procNumGroup));
								return new Bitmap(bitmapOpen);
							});
							listCompare.Add("scale "+suffix.TrimStart('-')+": "+Compare(bitmapClosed,bitmapOpen));
							bitmapClosed?.Dispose();
							bitmapOpen?.Dispose();
							//and with the row selected
							using(Bitmap bitmapClosedSelected=FB3Gallery.DrawChart(patNum,scale,controlChart => SelectOnly(controlChart,procNumGroup)))
							using(Bitmap bitmapOpenSelected=FB3Gallery.DrawChart(patNum,scale,controlChart => {
								SelectOnly(controlChart,procNumGroup);
								OpenWithoutSelecting(controlChart,procNumGroup);
							}))
							{
								listCompare.Add("scale "+suffix.TrimStart('-')+", selected: "+Compare(bitmapClosedSelected,bitmapOpenSelected));
							}
							FB3Gallery.Save(folder,"fb4a-group-note-bar"+suffix,listSaved,listFailed,
								() => FB3Gallery.DrawChart(patNum,scale,controlChart => ClickBar(controlChart,procNumGroup)));
							FB3Gallery.Save(folder,"fb4a-new-group-note-window"+suffix,listSaved,listFailed,() => DrawNewGroupNoteWindow(patNum,procNumGroup,scale));
							//FB-4b: the tooth chart at its largest
							FB3Gallery.Save(folder,"fb4b-tooth-chart-largest"+suffix,listSaved,listFailed,
								() => FB3Gallery.DrawChart(patNum,scale,controlChart => FB3Gallery.SetToothChartSize(controlChart,3,false)));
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
				try {
					DocScreenshotDb.Drop(dbName);
				}
				catch(Exception) {
					//A failed drop leaves it on the local server: drop docs_screens_* by hand.
				}
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			File.WriteAllLines(Path.Combine(folder,"fb4-gallery-failed.txt"),listFailed);
			File.WriteAllLines(Path.Combine(folder,"fb4-gallery-compare.txt"),listCompare);
			Assert.IsTrue(listSaved.Count>0,"No picture made: "+string.Join("; ",listFailed));
			//FB-4k: the note spans to the last column
			Assert.IsTrue(listNoteSpan.Count==2 && listNoteSpan.All(x => x==null),string.Join("; ",listNoteSpan));
			//FB-4a 2.1: opening a group note changes nothing on screen
			Assert.IsTrue(listCompare.Count==4 && listCompare.All(x => x.EndsWith(": 0 pixels differ",StringComparison.Ordinal)),string.Join("; ",listCompare));
		}

		///<summary>FB-4k: null when Progress Notes lays a note out from its third column to its last, else what differs.</summary>
		private static string GetNoteSpanProblem(ControlChart controlChart,string suffix) {
			GridOld gridProg=FB3Gallery.GetGridProg(controlChart);
			int widthExpected=0;
			for(int i=2;i<gridProg.Columns.Count;i++) {
				widthExpected+=gridProg.Columns[i].State.Width;
			}
			if(gridProg.NoteSpanStart==2 && gridProg.NoteSpanStop==gridProg.Columns.Count-1 && gridProg.GetNoteLayoutWidth()==widthExpected) {
				return null;
			}
			return "scale "+suffix.TrimStart('-')+": note span "+gridProg.NoteSpanStart+" to "+gridProg.NoteSpanStop+" of "+gridProg.Columns.Count
				+" columns, width "+gridProg.GetNoteLayoutWidth()+" (expected "+widthExpected+")";
		}

		///<summary>The group note opened by a click a third of the way into its note, the selection left as it is (FB-4a 2.3).</summary>
		private static void OpenWithoutSelecting(ControlChart controlChart,long procNumGroup) {
			GridOld gridProg=FB3Gallery.GetGridProg(controlChart);
			int rowIndex=(int)typeof(ControlChart).GetMethod("NoteRow_FindRowIndex",FLAGS).Invoke(controlChart,new object[] { procNumGroup });
			Rectangle rectangleNote=gridProg.GetRowNoteBounds(rowIndex,gridProg.NoteSpanStart);
			Point pointClick=new Point(rectangleNote.Left+rectangleNote.Width/3,rectangleNote.Top+rectangleNote.Height/2);
			typeof(ControlChart).GetMethod("NoteRow_Open",FLAGS).Invoke(controlChart,new object[] { rowIndex,pointClick });
			DocScreenshots.Settle();
		}

		private static void SelectOnly(ControlChart controlChart,long procNum) {
			GridOld gridProg=FB3Gallery.GetGridProg(controlChart);
			int rowIndex=(int)typeof(ControlChart).GetMethod("NoteRow_FindRowIndex",FLAGS).Invoke(controlChart,new object[] { procNum });
			gridProg.SetAll(false);
			gridProg.SetSelected(rowIndex,true);
			DocScreenshots.Settle();
		}

		///<summary>The group note's bar clicked: the row selected, then its procedures with it (FB-4a 2.3).</summary>
		private static void ClickBar(ControlChart controlChart,long procNumGroup) {
			GridOld gridProg=FB3Gallery.GetGridProg(controlChart);
			int rowIndex=(int)typeof(ControlChart).GetMethod("NoteRow_FindRowIndex",FLAGS).Invoke(controlChart,new object[] { procNumGroup });
			gridProg.SetAll(false);
			gridProg.SetSelected(rowIndex,true);
			typeof(ControlChart).GetMethod("NoteRow_SelectGroupWithProcedures",FLAGS)?.Invoke(controlChart,new object[] { procNumGroup });
			DocScreenshots.Settle();
		}

		///<summary>The Group Note window as a new group note opens it (FB-4a 2.5): the group note of the visit, its procedures attached.</summary>
		private static Bitmap DrawNewGroupNoteWindow(long patNum,long procNumGroup,float scale) {
			Procedure procedureGroup=Procedures.GetOneProc(procNumGroup,true);
			procedureGroup.IsNew=true;
			List<ProcGroupItem> listProcGroupItems=ProcGroupItems.GetForGroup(procNumGroup);
			List<Procedure> listProcedures=listProcGroupItems.Select(x => Procedures.GetOneProc(x.ProcNum,false)).ToList();
			FormProcGroup formProcGroup=new FormProcGroup();
			formProcGroup.ProcedureGroup=procedureGroup;
			formProcGroup.ListProcGroupItems=listProcGroupItems;
			formProcGroup.ListProcedures=listProcedures;
			procedureGroup.IsNew=false;//drawn only: closing the drawing must not delete the sample group note
			return FB3Gallery.DrawDialogAt(formProcGroup,scale);
		}

		///<summary>How many pixels differ between the two pictures, and the box around them.</summary>
		private static string Compare(Bitmap bitmapA,Bitmap bitmapB) {
			if(bitmapA==null || bitmapB==null) {
				return "not drawn";
			}
			if(bitmapA.Size!=bitmapB.Size) {
				return "sizes differ: "+bitmapA.Size+" and "+bitmapB.Size;
			}
			int count=0;
			Rectangle rectangle=Rectangle.Empty;
			for(int y=0;y<bitmapA.Height;y++) {
				for(int x=0;x<bitmapA.Width;x++) {
					if(bitmapA.GetPixel(x,y).ToArgb()==bitmapB.GetPixel(x,y).ToArgb()) {
						continue;
					}
					count++;
					rectangle=rectangle.IsEmpty ? new Rectangle(x,y,1,1) : Rectangle.Union(rectangle,new Rectangle(x,y,1,1));
				}
			}
			return count+" pixels differ"+(count>0 ? ", within "+rectangle : "");
		}
	}
}
