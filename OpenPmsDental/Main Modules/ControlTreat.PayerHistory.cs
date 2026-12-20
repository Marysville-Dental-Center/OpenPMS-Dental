// PAYER-FREQ (docs/specs/payer-history-frequencies.md, section 1.5): the tooltip of a Treatment Plan row's description cell, each plan's whole
// frequency-limit note ("Primary: ...", "Secondary: ..."), when the row's insurance is $0 for a limit. TreatmentPlanModules puts the reason on the
// row's description and the notes in TpRow.DescriptionToolTip (TpFrequencyReason); ControlTreat.cs's FillMain notes the cell here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using OpenPmsDental.UI;

namespace OpenPmsDental {
	public partial class ControlTreat {
		///<summary>The main grid's rows with a frequency-limit note: the description cell's index and its tooltip.</summary>
		private readonly Dictionary<GridRow,(int IdxCell,string ToolTip)> _dictPayerFreqToolTips=new Dictionary<GridRow,(int,string)>();

		///<summary>Once, in the constructor: the main grid asks this for a cell's tooltip.</summary>
		private void PayerFreqInitialize() {
			gridMain.FuncGetCellToolTip=PayerFreqGetCellToolTip;
		}

		///<summary>FillMain, as it fills the grid again.</summary>
		private void PayerFreqClear() {
			_dictPayerFreqToolTips.Clear();
		}

		///<summary>FillMain, right after it adds the description cell of a row with a note.</summary>
		private void PayerFreqAddToolTip(GridRow gridRow,string toolTip) {
			if(string.IsNullOrEmpty(toolTip)) {
				return;
			}
			_dictPayerFreqToolTips[gridRow]=(gridRow.Cells.Count-1,toolTip);
		}

		private string PayerFreqGetCellToolTip(GridRow gridRow,int idxCell) {
			if(_dictPayerFreqToolTips.TryGetValue(gridRow,out (int IdxCell,string ToolTip) tip) && tip.IdxCell==idxCell) {
				return tip.ToolTip;
			}
			return "";
		}
	}
}
