// PARITY-WEB (docs/specs/parity-web.md, section 6): Undo in the perio chart: what one Undo takes back, after a save, after a colleague's change, and after the exam is loaded again. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using WpfControls.UI;

namespace BPERIOTests {
	[TestClass]
	public class PerioUndoTests {
		private const long PAT_NUM=731;
		private long _perioExamNum;

		[TestInitialize]
		public void TestInitialize() {
			TestDb.ResetOrSkip();
			_perioExamNum=PerioExams.Insert(new PerioExam { PatNum=PAT_NUM,ExamDate=new DateTime(2026,1,5),DateTMeasureEdit=new DateTime(2026,1,5,8,30,0) });
		}

		private static ContrPerio LoadChart() {
			ContrPerio contrPerio=new ContrPerio { PatNum=PAT_NUM,AllowPerioEdit=true };
			contrPerio.LayoutManager.Is96dpi=true;
			contrPerio.Size=new Size(608,685);
			contrPerio.ListPerioExams=PerioExams.Refresh(PAT_NUM);
			contrPerio.ListPerioMeasures=PerioMeasures.GetForPatient(PAT_NUM);
			contrPerio.IdxExamSelected=contrPerio.ListPerioExams.Count-1;
			contrPerio.LoadData();
			return contrPerio;
		}

		private static void Press(ContrPerio contrPerio,Keys keys) => contrPerio.KeyPressed(new KeyEventArgs(keys));

		///<summary>The probing row of the upper facials and the cell selected: "3b 4 - -|4": b after a number that bleeds.</summary>
		private static string Show(ContrPerio contrPerio,int countCells=5) {
			int row=contrPerio.GetTableRowForSection(0,PerioSequenceType.Probing);
			return string.Join(" ",Enumerable.Range(1,countCells).Select(x => {
				PerioCell perioCell=contrPerio.GetPerioCellFromColRow(new ColRow(x,row));
				return (string.IsNullOrEmpty(perioCell.Text) ? "-" : perioCell.Text)+(perioCell.Bleeding==BleedingFlags.None ? "" : "b");
			}))+"|"+string.Join(",",contrPerio.ListColRowsSelected.Select(x => x.Col));
		}

		private string Stored(int intTooth) {
			PerioMeasure? perioMeasure=PerioMeasures.GetAllForExam(PerioExams.Refresh(PAT_NUM).Last().PerioExamNum).Find(x => x.SequenceType==PerioSequenceType.Probing && x.IntTooth==intTooth);
			return perioMeasure==null ? "none" : perioMeasure.DBvalue+","+perioMeasure.Bvalue+","+perioMeasure.MBvalue;
		}

		[TestMethod]
		public void Undo_TakesBackOneNumberOrMark_AndTheCellGoesBack() {
			using ContrPerio contrPerio=LoadChart();
			int countEvents=0;
			contrPerio.UndoChanged+=(sender,e) => countEvents++;
			Assert.IsFalse(contrPerio.CanUndo);
			Press(contrPerio,Keys.Control|Keys.Z);//nothing to undo, and no number either
			Assert.AreEqual("- - - - -|1",Show(contrPerio));
			foreach(Keys keys in new[] { Keys.D3,Keys.D4,Keys.B,Keys.Right,Keys.D5 }) {
				Press(contrPerio,keys);
			}
			string shownAll=Show(contrPerio);
			Assert.IsTrue(countEvents>0 && contrPerio.CanUndo);
			Press(contrPerio,Keys.Control|Keys.Z);//the 5; the arrow key before it is no step
			Assert.AreEqual("3 4b - - -",Show(contrPerio).Split('|')[0],shownAll);
			Press(contrPerio,Keys.Control|Keys.Z);
			Assert.AreEqual("3 4 - - -|3",Show(contrPerio));
			Press(contrPerio,Keys.Control|Keys.Z);
			Assert.AreEqual("3 - - - -|2",Show(contrPerio));
			Press(contrPerio,Keys.Control|Keys.Z);
			Assert.AreEqual("- - - - -|1",Show(contrPerio));
			Assert.IsFalse(contrPerio.CanUndo);
		}

		[TestMethod]
		public void Undo_TripletsAndTakingOut_AreOneStepEach() {
			using ContrPerio contrPerio=LoadChart();
			contrPerio.ThreeAtATime=true;
			contrPerio.ButtonPressedNumber(3);
			contrPerio.ButtonPressedNumber(4);
			Press(contrPerio,Keys.Back);
			Assert.AreEqual("3 3 3 - - -|4",Show(contrPerio,6));
			contrPerio.Undo();
			Assert.AreEqual("3 3 3 4 4 4|7",Show(contrPerio,6));
			contrPerio.Undo();
			Assert.AreEqual("3 3 3 - - -|4",Show(contrPerio,6));
			contrPerio.Undo();
			Assert.AreEqual("- - - - - -|1",Show(contrPerio,6));
			Assert.IsFalse(contrPerio.CanUndo,"Taking back is no step of its own.");
		}

		///<summary>What is taken back after a save is an unsaved change, and the next save stores it.</summary>
		[TestMethod]
		public void Undo_AfterASave_IsSavedByTheNextOne() {
			using ContrPerio contrPerio=LoadChart();
			Press(contrPerio,Keys.D3);
			Press(contrPerio,Keys.D4);
			PerioExam perioExam=contrPerio.ListPerioExams[contrPerio.IdxExamSelected];
			Assert.AreEqual(PerioAutoSaveResult.Saved,contrPerio.AutoSaveCurExam(perioExam,isNewExamAllowed:true));
			Assert.AreEqual("3,4,-1",Stored(1));
			contrPerio.Undo();
			Assert.IsTrue(contrPerio.HasUnsavedReadings);
			Assert.AreEqual(PerioAutoSaveResult.Saved,contrPerio.AutoSaveCurExam(perioExam,isNewExamAllowed:true));
			Assert.AreEqual("3,-1,-1",Stored(1));
		}

		///<summary>A colleague changed the exam: what is shown went into a new exam. Undo acts on that one, and the colleague's stays as it is.</summary>
		[TestMethod]
		public void Undo_AfterAColleaguesChange_LeavesTheirExam() {
			using ContrPerio contrPerio=LoadChart();
			Press(contrPerio,Keys.D3);
			PerioExam perioExam=contrPerio.ListPerioExams[contrPerio.IdxExamSelected];
			PerioMeasures.Insert(new PerioMeasure { PerioExamNum=_perioExamNum,SequenceType=PerioSequenceType.Probing,IntTooth=1,ToothValue=-1,MBvalue=-1,Bvalue=-1,DBvalue=7,MLvalue=-1,Lvalue=-1,DLvalue=-1 });
			PerioExam perioExamTheirs=PerioExams.GetOnePerioExam(_perioExamNum);
			PerioExam perioExamTheirsNew=perioExamTheirs.Copy();
			perioExamTheirsNew.DateTMeasureEdit=perioExamTheirs.DateTMeasureEdit.AddMinutes(5);
			PerioExams.Update(perioExamTheirsNew,perioExamTheirs);
			Assert.AreEqual(PerioAutoSaveResult.SavedAsNew,contrPerio.AutoSaveCurExam(perioExam,isNewExamAllowed:true));
			Assert.AreNotEqual(_perioExamNum,perioExam.PerioExamNum);
			contrPerio.Undo();
			Assert.AreEqual(PerioAutoSaveResult.Saved,contrPerio.AutoSaveCurExam(perioExam,isNewExamAllowed:true));
			List<PerioMeasure> Probing(long perioExamNum) => PerioMeasures.GetAllForExam(perioExamNum).FindAll(x => x.SequenceType==PerioSequenceType.Probing && x.IntTooth==1);
			Assert.AreEqual(7,Probing(_perioExamNum).Single().DBvalue);
			Assert.IsTrue(Probing(perioExam.PerioExamNum).All(x => x.DBvalue==-1));
		}

		[TestMethod]
		public void Undo_EndsWhereTheExamWasLoaded_AndNeedsThePermission() {
			using ContrPerio contrPerio=LoadChart();
			Press(contrPerio,Keys.D3);
			contrPerio.AllowPerioEdit=false;
			Assert.IsFalse(contrPerio.CanUndo);
			contrPerio.Undo();
			Assert.AreEqual("3 - - - -",Show(contrPerio).Split('|')[0]);
			contrPerio.AllowPerioEdit=true;
			Assert.IsTrue(contrPerio.CanUndo);
			contrPerio.LoadData();//another exam, or this one read again
			Assert.IsFalse(contrPerio.CanUndo);
		}
	}
}
