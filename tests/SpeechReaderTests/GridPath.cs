// The reader's view of the program's own Perio Chart grid (ContrPerio), off screen and without a database: the program's own, ContrPerio.VoiceChart, over a
// grid with one exam. It is compared with the tests' model of a mouth (GridPathTests), and charted by voice (PerioVoiceTests).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	///<summary>The real grid, whose mouse the tests use.</summary>
	public sealed class DrivenGrid:ContrPerio {
		private static readonly MethodInfo _methodInfoGetBounds=typeof(ContrPerio).GetMethod("GetBounds",BindingFlags.NonPublic|BindingFlags.Instance)!;
		private static readonly MethodInfo _methodInfoGetColRow=typeof(ContrPerio).GetMethod("GetColRowOfSite",BindingFlags.NonPublic|BindingFlags.Instance)!;

		///<summary>A click in the middle of the cell, wherever the grid has it now.</summary>
		public void Click(PerioSite perioSite) {
			WpfControls.UI.ColRow colRow=(WpfControls.UI.ColRow)_methodInfoGetColRow.Invoke(this,new object[] { perioSite })!;
			RectangleF rectangleF=(RectangleF)_methodInfoGetBounds.Invoke(this,new object[] { colRow.Col,colRow.Row })!;
			MouseEventArgs mouseEventArgs=new MouseEventArgs(MouseButtons.Left,1,(int)(rectangleF.X+rectangleF.Width/2),(int)(rectangleF.Y+rectangleF.Height/2),0);
			OnMouseDown(mouseEventArgs);
			OnMouseUp(mouseEventArgs);
		}
	}

	public static class GridPath {
		///<summary>A grid laid out as in the Perio Chart window. One is enough for many exams: making it looks for a database that is not there.</summary>
		public static DrivenGrid CreateGrid() {
			//The grid shows tooth numbers in the practice's numbering and the name of its recession row by preference.
			Prefs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.PrefCrud.ListToTable(new[] { PrefName.UseInternationalToothNumbers }
				.Select(x => new Pref { PrefNum=1,PrefName=x.ToString(),ValueString="0" }).ToList()));
			DrivenGrid drivenGrid=new DrivenGrid();
			drivenGrid.LayoutManager.Is96dpi=true;
			drivenGrid.Size=new Size(608,685);
			return drivenGrid;
		}

		///<summary>Loads one new exam with these teeth marked skipped, and gives the program's own view of it.</summary>
		public static ContrPerio.VoiceChart Load(ContrPerio contrPerio,EnumAdvanceSequence enumAdvanceSequence,params int[] skipped) {
			//The grid reads the patient's procedures for its implant marks; there are none here, and no database to read them from.
			typeof(ContrPerio).GetField("_listProcedures",BindingFlags.NonPublic|BindingFlags.Static)!.SetValue(null,new List<Procedure>());
			contrPerio.EnumAdvanceSequence_=enumAdvanceSequence;
			contrPerio.ThreeAtATime=false;
			contrPerio.GingMargPlus=false;
			contrPerio.ListPerioExams=new List<PerioExam> { new PerioExam { PerioExamNum=1,ExamDate=new DateTime(2026,1,5) },
				new PerioExam { PerioExamNum=2,ExamDate=new DateTime(2026,7,6) } };
			contrPerio.ListPerioMeasures=skipped.SelectMany(x => new[] { 1L,2L }.Select(y => new PerioMeasure { PerioExamNum=y,IntTooth=x,
				SequenceType=PerioSequenceType.SkipTooth,ToothValue=1 })).ToList();
			SelectExam(contrPerio,0);
			return new ContrPerio.VoiceChart(contrPerio) { ActionSaveSkipped=(x,y) => { } };
		}

		///<summary>As the window does when another exam is clicked, without saving.</summary>
		public static void SelectExam(ContrPerio contrPerio,int idx,bool canEdit=true) {
			contrPerio.IdxExamSelected=idx;
			contrPerio.AllowPerioEdit=canEdit;
			contrPerio.LoadData();
		}
	}
}
