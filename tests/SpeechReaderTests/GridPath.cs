// The reader's view of the program's own Perio Chart grid (ContrPerio), off screen and without a database, to compare the model of a mouth with
// (GridPathTests). The window's own (SCRIBE-5's second part) can be made from it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Speech.Readers;
using WpfControls.UI;

namespace SpeechReaderTests {
	public sealed class GridPath:IPerioPath {
		private readonly ContrPerio _contrPerio;
		private readonly HashSet<int> _hashSetSkipped;

		///<summary>A grid laid out as in the Perio Chart window. One is enough for many paths: making it looks for a database that is not there.</summary>
		public static ContrPerio CreateGrid() {
			ContrPerio contrPerio=new ContrPerio();
			contrPerio.LayoutManager.Is96dpi=true;
			contrPerio.Size=new Size(608,685);
			return contrPerio;
		}

		public GridPath(ContrPerio contrPerio,EnumAdvanceSequence enumAdvanceSequence,params int[] skipped) {
			_contrPerio=contrPerio;
			_hashSetSkipped=new HashSet<int>(skipped);
			//The grid reads the patient's procedures for its implant marks; there are none here, and no database to read them from.
			typeof(ContrPerio).GetField("_listProcedures",BindingFlags.NonPublic|BindingFlags.Static)!.SetValue(null,new List<Procedure>());
			_contrPerio.EnumAdvanceSequence_=enumAdvanceSequence;
			_contrPerio.ListPerioExams=new List<PerioExam> { new PerioExam { PerioExamNum=1,ExamDate=new DateTime(2026,1,5) } };
			_contrPerio.ListPerioMeasures=skipped.Select(x => new PerioMeasure { PerioExamNum=1,IntTooth=x,SequenceType=PerioSequenceType.SkipTooth,ToothValue=1 })
				.ToList();
			_contrPerio.IdxExamSelected=0;
			_contrPerio.AllowPerioEdit=true;
			_contrPerio.LoadData();
		}

		public PerioSite? Current {
			get {
				return _contrPerio.ListColRowsSelected.Count==1 ? GetSite(_contrPerio.ListColRowsSelected[0]) : (PerioSite?)null;
			}
		}

		public bool IsThreeAtATime {
			get {
				return _contrPerio.ThreeAtATime;
			}
		}

		private PerioSite GetSite(ColRow colRow) {
			PerioCell perioCell=_contrPerio.GetPerioCellFromColRow(colRow);
			int position=(colRow.Col-1)%3;//0 to 2, from the chart's left
			bool isRightHalf=perioCell.ToothNum<=8 || perioCell.ToothNum>=25;
			PerioSurf perioSurf=perioCell.IsFacial ? PerioSurf.B : PerioSurf.L;
			if(position!=1) {
				bool isDistal=isRightHalf==(position==0);
				perioSurf=perioCell.IsFacial ? (isDistal ? PerioSurf.DB : PerioSurf.MB) : (isDistal ? PerioSurf.DL : PerioSurf.ML);
			}
			return new PerioSite(perioCell.ToothNum,perioSurf,_contrPerio.GetSequenceForColRow(colRow));
		}

		private ColRow? GetColRow(PerioSite perioSite) {
			int row=_contrPerio.GetTableRowForSection(_contrPerio.GetSection(perioSite.Tooth,perioSite.IsFacial),perioSite.Row);
			if(row==-1) {
				return null;
			}
			int colFirst=perioSite.Tooth<=16 ? perioSite.Tooth*3-2 : (33-perioSite.Tooth)*3-2;
			for(int col=colFirst;col<colFirst+3;col++) {
				if(GetSite(new ColRow(col,row)).Surf==perioSite.Surf) {
					return new ColRow(col,row);
				}
			}
			return null;
		}

		private EnumCurrentDirection GetDirection(int tooth,bool isFacial) {
			return PerioDirectionRules.GetPathDirection(_contrPerio.EnumAdvanceSequence_,tooth,isFacial)!.Value;
		}

		public PerioSite? GetFirst(int tooth,bool isFacial,PerioSequenceType row) {
			int rowTable=_contrPerio.GetTableRowForSection(_contrPerio.GetSection(tooth,isFacial),row);
			if(rowTable==-1) {
				return null;
			}
			int colLeft=tooth<=16 ? tooth*3-2 : (33-tooth)*3-2;
			//"Left" is the patient's: the cursor then moves to the right on the screen. Not ContrPerio.GetAutoAdvanceColRow, which is Facials First's only.
			int col=GetDirection(tooth,isFacial)==EnumCurrentDirection.Left ? colLeft : colLeft+2;
			return GetSite(new ColRow(row==PerioSequenceType.Mobility ? colLeft+1 : col,rowTable));
		}

		private PerioSite? GetStep(PerioSite perioSite,bool isReverse) {
			ColRow? colRow=GetColRow(perioSite);
			if(colRow==null) {
				return null;
			}
			//The grid's search also looks at the selected cell and the direction, so both are lent to it.
			List<ColRow> listColRowsBefore=_contrPerio.ListColRowsSelected;
			EnumCurrentDirection enumCurrentDirectionBefore=_contrPerio.EnumCurrentDirection_;
			try {
				_contrPerio.ListColRowsSelected=new List<ColRow> { colRow };
				_contrPerio.EnumCurrentDirection_=GetDirection(perioSite.Tooth,perioSite.IsFacial);
				ColRow? colRowNext=_contrPerio.TryFindNextCell(colRow,isReverse,setDirection:true);
				return colRowNext==null ? (PerioSite?)null : GetSite(colRowNext);
			}
			finally {
				_contrPerio.ListColRowsSelected=listColRowsBefore;
				_contrPerio.EnumCurrentDirection_=enumCurrentDirectionBefore;
			}
		}

		public PerioSite? GetNext(PerioSite perioSite) {
			return GetStep(perioSite,isReverse:false);
		}

		public PerioSite? GetPrevious(PerioSite perioSite) {
			return GetStep(perioSite,isReverse:true);
		}

		public PerioSite? GetBeside(PerioSite perioSite,bool isRight) {
			bool isPathToRight=GetDirection(perioSite.Tooth,perioSite.IsFacial)==EnumCurrentDirection.Left;
			return GetStep(perioSite,isReverse:isPathToRight!=isRight);
		}

		public PerioSite? GetFirstEmpty() {
			throw new NotSupportedException();
		}

		public bool IsSkipped(int tooth) {
			return _hashSetSkipped.Contains(tooth);
		}

		public int? GetReading(PerioSite perioSite) {
			ColRow? colRow=GetColRow(perioSite);
			string text=colRow==null ? "" : _contrPerio.GetCellText(colRow.Col,colRow.Row);
			return string.IsNullOrEmpty(text) ? (int?)null : int.Parse(text);
		}

		public BleedingFlags GetFlags(PerioSite perioSite) {
			ColRow? colRow=GetColRow(perioSite);
			return colRow==null ? BleedingFlags.None : _contrPerio.GetPerioCellFromColRow(colRow).Bleeding;
		}
	}
}
