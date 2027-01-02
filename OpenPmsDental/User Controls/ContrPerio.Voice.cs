// SCRIBE-5b (docs/specs/scribe-structured-entry.md, section 3; docs/port-notes/SCRIBE-5b.md): the Perio Chart's grid as voice charting uses it. VoiceChart
// answers the reader's questions (IPerioPath) from the grid's own advance code, in both sequences, past skipped teeth, and enters what it answered with the
// grid's own methods, each value in the one cell its site names, whatever cell is selected, scrolled to or shown. OperatorMoved, OperatorTyped and OptionChosen say
// what the operator did with the mouse and the keys. The marks of voice charting are drawn on the screen only, never on a printout or a saved picture.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Readers;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class ContrPerio {
		private List<ColRow> _listColRowsVoiceLast=new List<ColRow>();
		private List<ColRow> _listColRowsVoiceCheck=new List<ColRow>();

		private bool _isOperatorActing;
		private OperatorAct _operatorAct;

		///<summary>The operator clicked a cell, or a key or a button of the window moved the cell or took a value out: the cell selected is where they are. Not for a key that did
		///neither (Ctrl alone, a flag on the reading before), and not for what voice charting does itself.</summary>
		public event EventHandler? OperatorMoved;
		///<summary>A value was typed, and the grid went on by itself: true when that was to another tooth or side.</summary>
		public event Action<bool>? OperatorTyped;
		///<summary>The operator chose a direction, marked teeth skipped, clicked where there is no cell to enter in, or put a flag that made the grid go on (with Triplets, or at the
		///first cell): something changed, and no cell was chosen.</summary>
		public event EventHandler? OptionChosen;

		private enum OperatorAct {
			///<summary>The arrow keys, the letters of the rows, and what takes a value out.</summary>
			Move,
			Value,
			Flag,
		}

		#region What the operator does
		///<summary>Does what a key or a button asks for, and raises one of the events above, or none, by what came of it.</summary>
		private void DoForOperator(Action action,OperatorAct operatorAct) {
			_operatorAct=operatorAct;//of a key that presses a button, the button's
			Action actionStep=() => DoStep(action);
			if(_isOperatorActing || (OperatorMoved==null && OperatorTyped==null && OptionChosen==null)) {
				actionStep();//a key that presses a button, or a grid without voice charting
				return;
			}
			_isOperatorActing=true;
			List<ColRow> listColRowsBefore=(ListColRowsSelected??new List<ColRow>()).ToList();
			PerioSite? perioSiteBefore=GetSiteSelected();
			List<string> listTextsBefore=GetCellTexts();
			try {
				actionStep();
			}
			finally {
				_isOperatorActing=false;
			}
			if(IsSame(listColRowsBefore,ListColRowsSelected??new List<ColRow>()) && listTextsBefore.SequenceEqual(GetCellTexts(),StringComparer.Ordinal)) {
				return;
			}
			PerioSite? perioSite=GetSiteSelected();
			if(_operatorAct==OperatorAct.Flag) {
				OptionChosen?.Invoke(this,EventArgs.Empty);
				return;
			}
			if(_operatorAct==OperatorAct.Value && perioSite!=null && perioSiteBefore!=null) {
				OperatorTyped?.Invoke(!perioSite.Value.IsSameSide(perioSiteBefore.Value));
				return;
			}
			RaiseOperatorMoved();
		}

		///<summary>After the operator chose cells: OptionChosen when it is not one cell that takes a value.</summary>
		private void RaiseOperatorMoved() {
			(GetSiteSelected()==null ? OptionChosen : OperatorMoved)?.Invoke(this,EventArgs.Empty);
		}

		///<summary>The site of the one cell selected; null when it is none, several, or one that takes no value.</summary>
		private PerioSite? GetSiteSelected() {
			return _perioCellArray!=null && _idxExamSelected!=-1 && ListColRowsSelected!=null && ListColRowsSelected.Count==1 && IsEditableCell(ListColRowsSelected[0])
				? GetSiteOfColRow(ListColRowsSelected[0]) : (PerioSite?)null;
		}

		private List<string> GetCellTexts() {
			return _perioCellArray==null ? new List<string>() : _perioCellArray.Cast<PerioCell>().Select(x => x.Text??"").ToList();
		}
		#endregion What the operator does

		///<summary>Shows the exam at this index of ListPerioExams, with the cell selected and the direction as they were: the rows of the chart move when an exam is added before it.</summary>
		public void MoveToExam(int idxExam) {
			PerioSite? perioSite=GetSiteSelected();
			EnumCurrentDirection enumCurrentDirection=EnumCurrentDirection_;
			IdxExamSelected=idxExam;
			LoadData();
			ColRow? colRow=perioSite==null ? null : GetColRowOfSite(perioSite.Value);
			if(colRow!=null) {
				SetNewCell(colRow.Col,colRow.Row);
				SetDirectionIfChanged(enumCurrentDirection);
			}
		}

		#region Marks
		///<summary>Marks the cells the last phrase changed, and those the operator is to look at.</summary>
		public void SetVoiceMarks(IEnumerable<PerioSite> listSitesLast,IEnumerable<PerioSite> listSitesToCheck) {
			List<ColRow> listColRowsLast=GetColRows(listSitesLast);
			List<ColRow> listColRowsCheck=GetColRows(listSitesToCheck);
			if(IsSame(listColRowsLast,_listColRowsVoiceLast) && IsSame(listColRowsCheck,_listColRowsVoiceCheck)) {
				return;
			}
			_listColRowsVoiceLast=listColRowsLast;
			_listColRowsVoiceCheck=listColRowsCheck;
			Invalidate();
		}

		private static bool IsSame(List<ColRow> listColRows1,List<ColRow> listColRows2) {
			return listColRows1.Select(x => (x.Col,x.Row)).SequenceEqual(listColRows2.Select(x => (x.Col,x.Row)));
		}

		private List<ColRow> GetColRows(IEnumerable<PerioSite> listPerioSites) {
			List<ColRow> listColRows=new List<ColRow>();
			foreach(PerioSite perioSite in listPerioSites) {
				ColRow? colRow=GetColRowOfSite(perioSite);
				if(colRow!=null) {
					listColRows.Add(colRow);
				}
			}
			return listColRows;
		}

		///<summary>FitToSize is off while the chart is printed or saved as a picture.</summary>
		private bool IsVoiceMarkShown(ColRow colRow) {
			return _fitToSize && colRow.Col<_perioCellArray.GetLength(0) && colRow.Row<_perioCellArray.GetLength(1);
		}

		private void DrawVoiceMarks(PaintEventArgs e) {
			DrawVoiceMarks(e.Graphics,_listColRowsVoiceLast,EnumUiColor.AccentSubtle);
			DrawVoiceMarks(e.Graphics,_listColRowsVoiceCheck,EnumUiColor.WarningSubtle);
		}

		private void DrawVoiceMarks(Graphics g,List<ColRow> listColRows,EnumUiColor enumUiColor) {
			if(listColRows.Count==0) {
				return;
			}
			using SolidBrush solidBrush=new SolidBrush(UiTheme.GetColor(enumUiColor));
			foreach(ColRow colRow in listColRows.Where(IsVoiceMarkShown)) {
				g.FillRectangle(solidBrush,GetBounds(colRow.Col,colRow.Row));
			}
		}

		///<summary>Over the grid lines, so that a cell to check stands out also where its number is red.</summary>
		private void DrawVoiceMarkFrames(PaintEventArgs e) {
			//The fill of the last readings is nearly the color of the bands, so there they have a line around them, too.
			using(Pen penLast=new Pen(UiTheme.GetColor(EnumUiColor.Accent),Math.Max(1,LayoutManager.ScaleF(1)))) {
				foreach(ColRow colRow in _listColRowsVoiceLast.Where(x => IsVoiceMarkShown(x) && GetSequenceForColRow(x)!=PerioSequenceType.Probing)) {
					RectangleF rectangleF=GetBounds(colRow.Col,colRow.Row);
					e.Graphics.DrawRectangle(penLast,rectangleF.X,rectangleF.Y,rectangleF.Width-1,rectangleF.Height-1);
				}
			}
			if(_listColRowsVoiceCheck.Count==0) {
				return;
			}
			using Pen pen=new Pen(UiTheme.GetColor(EnumUiColor.Warning),Math.Max(2,LayoutManager.ScaleF(2)));
			foreach(ColRow colRow in _listColRowsVoiceCheck.Where(IsVoiceMarkShown)) {
				RectangleF rectangleF=GetBounds(colRow.Col,colRow.Row);
				e.Graphics.DrawRectangle(pen,rectangleF.X,rectangleF.Y,rectangleF.Width-1,rectangleF.Height-1);
			}
		}
		#endregion Marks

		#region Sites and cells
		private PerioSite GetSiteOfColRow(ColRow colRow) {
			PerioCell perioCell=GetPerioCell(colRow,setText:false);
			int position=(colRow.Col-1)%3;//0 to 2, from the chart's left
			PerioSurf perioSurf=perioCell.IsFacial ? PerioSurf.B : PerioSurf.L;
			if(position!=1) {
				bool isRightHalf=perioCell.ToothNum<=8 || perioCell.ToothNum>=25;//the patient's right, whose distal sites are on the outside
				bool isDistal=isRightHalf==(position==0);
				perioSurf=perioCell.IsFacial ? (isDistal ? PerioSurf.DB : PerioSurf.MB) : (isDistal ? PerioSurf.DL : PerioSurf.ML);
			}
			return new PerioSite(perioCell.ToothNum,perioSurf,GetSequenceForColRow(colRow));
		}

		///<summary>The one cell of the selected exam a site is; null when that side has no such row.</summary>
		private ColRow? GetColRowOfSite(PerioSite perioSite) {
			if(_perioCellArray==null || _idxExamSelected==-1 || perioSite.Tooth<1 || perioSite.Tooth>32) {
				return null;
			}
			int row=GetTableRowForSection(GetSection(perioSite.Tooth,perioSite.IsFacial),perioSite.Row);
			if(row==-1) {
				return null;
			}
			int colLeft=GetColLeft(perioSite.Tooth);
			for(int col=colLeft;col<colLeft+3;col++) {
				ColRow colRow=new ColRow(col,row);
				if(GetSiteOfColRow(colRow)==perioSite && IsEditableCell(colRow)) {
					return colRow;
				}
			}
			return null;
		}

		private static int GetColLeft(int tooth) {
			return tooth<=16 ? tooth*3-2 : (33-tooth)*3-2;
		}
		#endregion Sites and cells

		///<summary>The grid for one window's voice charting. The questions change nothing, and raise nothing.</summary>
		public sealed class VoiceChart:IPerioVoiceChart {
			public const string TextGingMargPlus="Ging Marg + is ticked. Untick it, or say \"plus\" before each number.";
			public const string TextReversed="The chart's direction is Reverse. Say the tooth and side.";
			private readonly ContrPerio _contrPerio;

			///<summary>Saves the exam's skipped teeth (ContrPerio.FuncSaveSkipped).</summary>
			public Func<long,List<int>,List<int>,List<int>> FuncSaveSkipped { get; set; }=PerioMeasures.ChangeSkipped;
			public Func<bool> FuncIsCovered { get; set; }=() => false;
			public Action<bool> ActionSetTriplets { get; set; }=x => { };
			public Action<bool> ActionCreateExam { get; set; }=x => { };

			public VoiceChart(ContrPerio contrPerio) {
				_contrPerio=contrPerio;
			}

			#region IPerioPath
			public PerioSite? Current {
				get {
					return ExamNum==0 ? (PerioSite?)null : _contrPerio.GetSiteSelected();
				}
			}

			public bool IsThreeAtATime {
				get {
					return _contrPerio.ThreeAtATime;
				}
			}

			private EnumCurrentDirection GetPathDirection(int tooth,bool isFacial) {
				return PerioDirectionRules.GetPathDirection(_contrPerio.EnumAdvanceSequence_,tooth,isFacial)??EnumCurrentDirection.Left;
			}

			public PerioSite? GetFirst(int tooth,bool isFacial,PerioSequenceType row) {
				if(ExamNum==0 || tooth<1 || tooth>32) {
					return null;
				}
				int rowTable=_contrPerio.GetTableRowForSection(_contrPerio.GetSection(tooth,isFacial),row);
				if(rowTable==-1) {
					return null;
				}
				int colLeft=GetColLeft(tooth);
				//"Left" is the patient's: the cursor then moves to the right on the screen.
				int col=GetPathDirection(tooth,isFacial)==EnumCurrentDirection.Left ? colLeft : colLeft+2;
				return _contrPerio.GetSiteOfColRow(new ColRow(row==PerioSequenceType.Mobility ? colLeft+1 : col,rowTable));
			}

			///<summary>The grid's own search, which also looks at the selected cell and the direction, and sets the direction and tells the window as it crosses to
			///another section: the cell and the path's direction are lent to it, and everything is put back.</summary>
			private PerioSite? GetStep(PerioSite perioSite,bool isReverse) {
				ColRow? colRow=_contrPerio.GetColRowOfSite(perioSite);
				if(colRow==null) {
					return null;
				}
				List<ColRow> listColRowsBefore=_contrPerio.ListColRowsSelected;
				EnumCurrentDirection enumCurrentDirectionBefore=_contrPerio.EnumCurrentDirection_;
				EventHandler eventHandlerLeft=_contrPerio.DirectionChangedLeft;
				EventHandler eventHandlerRight=_contrPerio.DirectionChangedRight;
				try {
					_contrPerio.DirectionChangedLeft=null;
					_contrPerio.DirectionChangedRight=null;
					_contrPerio.ListColRowsSelected=new List<ColRow> { colRow };
					_contrPerio.EnumCurrentDirection_=GetPathDirection(perioSite.Tooth,perioSite.IsFacial);
					ColRow? colRowNext=_contrPerio.TryFindNextCell(colRow,isReverse,setDirection:true);
					return colRowNext==null ? (PerioSite?)null : _contrPerio.GetSiteOfColRow(colRowNext);
				}
				finally {
					_contrPerio.ListColRowsSelected=listColRowsBefore;
					_contrPerio.EnumCurrentDirection_=enumCurrentDirectionBefore;
					_contrPerio.DirectionChangedLeft=eventHandlerLeft;
					_contrPerio.DirectionChangedRight=eventHandlerRight;
				}
			}

			public PerioSite? GetNext(PerioSite perioSite) {
				return GetStep(perioSite,isReverse:false);
			}

			public PerioSite? GetPrevious(PerioSite perioSite) {
				return GetStep(perioSite,isReverse:true);
			}

			public PerioSite? GetBeside(PerioSite perioSite,bool isRight) {
				bool isPathToRight=GetPathDirection(perioSite.Tooth,perioSite.IsFacial)==EnumCurrentDirection.Left;
				return GetStep(perioSite,isReverse:isPathToRight!=isRight);
			}

			public PerioSite? GetFirstEmpty() {
				foreach(PerioAdvancePos perioAdvancePos in PerioAdvancePos.GetPath(_contrPerio.EnumAdvanceSequence_)) {
					if(IsSkipped(perioAdvancePos.ToothNum)) {
						continue;
					}
					PerioSite? perioSite=GetFirst(perioAdvancePos.ToothNum,perioAdvancePos.IsFacial,PerioSequenceType.Probing);
					for(int i=0;i<3 && perioSite!=null && perioSite.Value.Tooth==perioAdvancePos.ToothNum && perioSite.Value.IsFacial==perioAdvancePos.IsFacial;i++) {
						if(GetReading(perioSite.Value)==null) {
							return perioSite;
						}
						perioSite=GetNext(perioSite.Value);
					}
				}
				return null;
			}

			public bool IsSkipped(int tooth) {
				return _contrPerio._listSkippedTeeth!=null && _contrPerio._listSkippedTeeth.Contains(tooth);
			}

			public int? GetReading(PerioSite perioSite) {
				ColRow? colRow=_contrPerio.GetColRowOfSite(perioSite);
				string text=colRow==null ? "" : _contrPerio.GetCellText(colRow.Col,colRow.Row);
				return int.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out int value) ? value : (int?)null;
			}

			public BleedingFlags GetFlags(PerioSite perioSite) {
				ColRow? colRow=_contrPerio.GetColRowOfSite(perioSite);
				return colRow==null ? BleedingFlags.None : _contrPerio._perioCellArray[colRow.Col,colRow.Row].Bleeding;
			}
			#endregion IPerioPath

			#region IPerioVoiceChart
			public long ExamNum {
				get {
					int idx=_contrPerio._idxExamSelected;
					return _contrPerio.ListPerioExams==null || _contrPerio._perioCellArray==null || idx<0 || idx>=_contrPerio.ListPerioExams.Count ? 0
						: _contrPerio.ListPerioExams[idx].PerioExamNum;
				}
			}

			public string ExamProblem {
				get {
					return ExamNum==0 ? PerioVoiceTexts.NoExam : _contrPerio.AllowPerioEdit ? "" : PerioVoiceTexts.ReadOnlyExam;
				}
			}

			public bool IsCovered {
				get {
					return FuncIsCovered();
				}
			}

			///<summary>Two of the chart's settings change what a number typed next does. A number that is said is entered as it is said, at the site the path
			///gives, so while one of them is on the operator may mean another: nothing is entered then.</summary>
			public string GetProblem(IReadOnlyList<PerioAction> listPerioActions) {
				int idxReading=listPerioActions.ToList().FindIndex(x => x.Kind==PerioActionKind.Reading);
				if(idxReading==-1 || listPerioActions.Any(x => x.Command==PerioCommand.Undo)) {
					return "";
				}
				if(_contrPerio.GingMargPlus && listPerioActions.Any(x => x.Kind==PerioActionKind.Reading && x.Site.Row==PerioSequenceType.GingMargin
					&& x.Value>0 && x.Value<100))
				{
					return TextGingMargPlus;
				}
				return IsReversed() && !listPerioActions.Take(idxReading).Any(x => x.Kind==PerioActionKind.Move) ? TextReversed : "";
			}

			///<summary>The operator chose the direction against the path (25.4) in the section the cell is in.</summary>
			private bool IsReversed() {
				PerioSite? perioSite=Current;
				return perioSite!=null && _contrPerio.IsDirectionManual(_contrPerio.GetSection(perioSite.Value.Tooth,perioSite.Value.IsFacial))
					&& _contrPerio.EnumCurrentDirection_!=GetPathDirection(perioSite.Value.Tooth,perioSite.Value.IsFacial);
			}

			public bool Do(PerioAction perioAction) {
				if(ExamProblem!="") {
					return false;
				}
				if(perioAction.Kind==PerioActionKind.Skip) {
					return DoSkip(perioAction.Tooth,perioAction.IsOn);
				}
				ColRow? colRow=_contrPerio.GetColRowOfSite(perioAction.Site);
				if(colRow==null) {
					return false;
				}
				switch(perioAction.Kind) {
					case PerioActionKind.Reading:
						bool isAboveCej=perioAction.Site.Row==PerioSequenceType.GingMargin && perioAction.Value>=101 && perioAction.Value<=109;
						if(!isAboveCej && (perioAction.Value<0 || perioAction.Value>19)) {
							return false;
						}
						_contrPerio.DoStep(() => {
							_contrPerio.SetNewCell(colRow.Col,colRow.Row);
							_contrPerio.EnterValueNumber(perioAction.Value);
						});
						return true;
					case PerioActionKind.Clear:
						_contrPerio.DoStep(() => {
							_contrPerio.SetNewCell(colRow.Col,colRow.Row);
							_contrPerio.ClearValue();
						});
						return true;
					case PerioActionKind.Flag:
						if(perioAction.Site.Row!=PerioSequenceType.Probing) {
							return false;
						}
						if(((GetFlags(perioAction.Site) & perioAction.Flag)!=0)!=perioAction.IsOn) {
							_contrPerio.DoStep(() => _contrPerio.SetBleedingFlagForColRow(colRow,perioAction.Flag));
						}
						return true;
					default:
						return false;
				}
			}

			private bool DoSkip(int tooth,bool isSkipped) {
				if(tooth<1 || tooth>32) {
					return false;
				}
				List<int> listTeeth=_contrPerio._listSkippedTeeth.FindAll(x => x!=tooth);
				if(isSkipped) {
					listTeeth.Add(tooth);
				}
				_contrPerio._listSkippedTeeth=FuncSaveSkipped(ExamNum,listTeeth,_contrPerio._listSkippedTeeth.ToList());//when it fails, the chart shows what the database has
				_contrPerio.Invalidate();
				return true;
			}

			public bool Select(PerioSite perioSite) {
				ColRow? colRow=_contrPerio.GetColRowOfSite(perioSite);
				if(colRow==null) {
					return false;
				}
				_contrPerio.SetNewCell(colRow.Col,colRow.Row);
				_contrPerio.SetDirectionIfChanged(GetPathDirection(perioSite.Tooth,perioSite.IsFacial));
				return true;
			}

			public void SetTriplets(bool isOn) {
				_contrPerio.ThreeAtATime=isOn;
				ActionSetTriplets(isOn);
			}

			public void CreateExam(bool isCopy) {
				ActionCreateExam(isCopy);
			}
			#endregion IPerioVoiceChart
		}
	}
}
