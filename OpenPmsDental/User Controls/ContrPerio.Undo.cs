// PARITY-WEB (docs/specs/parity-web.md, section 6): Undo in the perio chart. A step is what one key, one button or one spoken value changed in the cells of the exam shown, with the cell and the direction from before.
// Undo puts that back as an unsaved change, which the next save stores like any other. The steps belong to the chart as it was loaded: another exam, or the exam read again, begins without any.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class ContrPerio {
		///<summary>As many as anybody takes back; the oldest are forgotten.</summary>
		public const int COUNT_UNDO_MAX=500;
		private readonly LinkedList<PerioStep> _listSteps=new LinkedList<PerioStep>();
		private bool _isStepRunning;

		///<summary>Whether there is something to undo may be another answer now (CanUndo).</summary>
		public event EventHandler? UndoChanged;

		///<summary>What one act of the operator changed.</summary>
		private sealed class PerioStep {
			public readonly List<(int col,int row,PerioCell perioCell)> ListCellsBefore=new List<(int,int,PerioCell)>();
			public List<ColRow> ListColRowsSelected=new List<ColRow>();
			public EnumCurrentDirection Direction;
		}

		///<summary>False without the permission for the exam's date, and while nothing was entered since the exam was loaded.</summary>
		public bool CanUndo => AllowPerioEdit && _idxExamSelected!=-1 && _listSteps.Count>0;

		///<summary>Does it, and keeps what it changed as one step. An act within another belongs to that one; one that only moves the cell is none.</summary>
		private void DoStep(Action action) {
			if(_isStepRunning || _perioCellArray==null) {
				action();
				return;
			}
			PerioCell[,] perioCellArrayLoaded=_perioCellArray;
			PerioCell[,] perioCellArrayBefore=(PerioCell[,])_perioCellArray.Clone();
			PerioStep perioStep=new PerioStep { ListColRowsSelected=(ListColRowsSelected??new List<ColRow>()).ToList(),Direction=EnumCurrentDirection_ };
			_isStepRunning=true;
			try {
				action();
			}
			finally {
				_isStepRunning=false;
			}
			if(!ReferenceEquals(perioCellArrayLoaded,_perioCellArray)) {
				return;//the chart was loaded meanwhile
			}
			for(int col=0;col<perioCellArrayBefore.GetLength(0);col++) {
				for(int row=0;row<perioCellArrayBefore.GetLength(1);row++) {
					PerioCell perioCell=perioCellArrayBefore[col,row];
					if((perioCell.Text??"")!=(_perioCellArray[col,row].Text??"") || perioCell.Bleeding!=_perioCellArray[col,row].Bleeding) {
						perioStep.ListCellsBefore.Add((col,row,perioCell));
					}
				}
			}
			if(perioStep.ListCellsBefore.Count==0) {
				return;
			}
			_listSteps.AddLast(perioStep);
			if(_listSteps.Count>COUNT_UNDO_MAX) {
				_listSteps.RemoveFirst();
			}
			UndoChanged?.Invoke(this,EventArgs.Empty);
		}

		///<summary>Takes back the last step that was not taken back yet. Nothing when there is none.</summary>
		public void Undo() {
			if(!CanUndo) {
				return;
			}
			_isStepRunning=true;//taking back is no step of its own
			try {
				DoForOperator(UndoLast,OperatorAct.Move);
			}
			finally {
				_isStepRunning=false;
			}
			UndoChanged?.Invoke(this,EventArgs.Empty);
		}

		private void UndoLast() {
			PerioStep perioStep=_listSteps.Last!.Value;
			_listSteps.RemoveLast();
			foreach((int col,int row,PerioCell perioCell) in perioStep.ListCellsBefore) {
				_perioCellArray[col,row]=perioCell;
				if(IsEditableCell(new ColRow(col,row))) {//else a row that is calculated, which is never saved
					SetHasChanged(col,row);
				}
			}
			RefreshGingMarginLabels(doInvalidate:false);
			ListColRowsSelected=perioStep.ListColRowsSelected.ToList();
			SetDirectionIfChanged(perioStep.Direction);
			Invalidate();
		}

		private void ForgetSteps() {
			if(_listSteps.Count>0) {
				_listSteps.Clear();
			}
			UndoChanged?.Invoke(this,EventArgs.Empty);
		}
	}
}
