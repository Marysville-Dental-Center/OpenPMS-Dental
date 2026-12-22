// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2, "Use This Next Time"): which of the visit's procedures a reviewed aftercare text is
// the practice's own for. Exams and X-rays are not ticked at first: the text is seldom about them, and with them it would be used at fewer visits.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using CodeBase;
using OpenPmsDentalBusiness.Api.Speech;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmAftercareKeep:FrmODBase {
		private readonly IReadOnlyList<DocumentCode> _listCodes;
		private readonly HashSet<long> _hashSetTicked;

		///<summary>The codes ticked.</summary>
		public List<long> ListCodeNums {
			get {
				return _listCodes.Select(x => x.CodeNum).Where(_hashSetTicked.Contains).ToList();
			}
		}

		public FrmAftercareKeep(IReadOnlyList<DocumentCode> listCodes) {
			_listCodes=listCodes;
			_hashSetTicked=(listCodes.All(x => x.IsDiagnostic) ? listCodes : listCodes.Where(x => !x.IsDiagnostic)).Select(x => x.CodeNum).ToHashSet();
			InitializeComponent();
			Load+=FrmAftercareKeep_Load;
			gridCodes.CellClick+=(sender,e) => Toggle(e.Row);
		}

		///<summary>Asks over formOwner; null when the user went back.</summary>
		public static List<long>? Pick(IReadOnlyList<DocumentCode> listCodes,System.Windows.Forms.Form? formOwner) {
			FrmAftercareKeep frmAftercareKeep=new FrmAftercareKeep(listCodes);
			frmAftercareKeep.ShowDialog();
			return frmAftercareKeep.IsDialogOK ? frmAftercareKeep.ListCodeNums : null;
		}

		private void FrmAftercareKeep_Load(object? sender,EventArgs e) {
			Lang.F(this);
			labelProblem.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			gridCodes.BeginUpdate();
			gridCodes.Columns.Add(new GridColumn("Use",34,HorizontalAlignment.Center));
			gridCodes.Columns.Add(new GridColumn("Code",60));
			gridCodes.Columns.Add(new GridColumn("Procedure",200) { IsWidthDynamic=true });
			gridCodes.EndUpdate();
			Fill();
		}

		private void Fill() {
			gridCodes.BeginUpdate();
			gridCodes.ListGridRows.Clear();
			foreach(DocumentCode documentCode in _listCodes) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(_hashSetTicked.Contains(documentCode.CodeNum) ? "X" : "");
				gridRow.Cells.Add(documentCode.ProcCode);
				gridRow.Cells.Add(documentCode.Descript);
				gridCodes.ListGridRows.Add(gridRow);
			}
			gridCodes.EndUpdate();
			labelProblem.Visible=_hashSetTicked.Count==0;
			butSave.IsEnabled=_hashSetTicked.Count>0;
		}

		private void Toggle(int index) {
			if(index<0 || index>=_listCodes.Count) {
				return;
			}
			if(!_hashSetTicked.Remove(_listCodes[index].CodeNum)) {
				_hashSetTicked.Add(_listCodes[index].CodeNum);
			}
			Fill();
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			IsDialogOK=false;
		}

		private void butSave_Click(object? sender,EventArgs e) {
			IsDialogOK=true;
		}
	}
}
