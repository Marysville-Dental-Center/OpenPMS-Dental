using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenPmsDentalBusiness;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>The earlier texts of a commlog, the newest first: when each was changed, and whose entry it was until then.</summary>
	public partial class FrmCommItemHistory:FrmODBase {
		private List<CommlogHist> _listCommlogHists;

		public FrmCommItemHistory(List<CommlogHist> listCommlogHists) {
			InitializeComponent();
			_listCommlogHists=listCommlogHists;
			Load+=FrmCommItemHistory_Load;
			gridCommlogHist.CellDoubleClick+=gridCommlogHist_CellDoubleClick;
			gridCommlogHist.SelectionCommitted+=gridCommlogHist_SelectionCommitted;
		}

		private void FrmCommItemHistory_Load(object sender,EventArgs e) {
			Lang.F(this);
			FillGrid();
			if(_listCommlogHists.Count>0) {
				gridCommlogHist.SetSelected(0);
				gridCommlogHist_SelectionCommitted(this,EventArgs.Empty);
			}
		}

		private void FillGrid() {
			gridCommlogHist.BeginUpdate();
			gridCommlogHist.Columns.Clear();
			gridCommlogHist.Columns.Add(new GridColumn(Lang.g("TableCommlogHist","Changed"),150));
			gridCommlogHist.Columns.Add(new GridColumn(Lang.g("TableCommlogHist","Entry By"),100));
			gridCommlogHist.ListGridRows.Clear();
			for(int i=0;i<_listCommlogHists.Count;i++) {
				GridRow row=new GridRow();
				DateTime dateTimeChanged=CommlogHists.GetChanged(_listCommlogHists[i]);
				row.Cells.Add(dateTimeChanged.ToShortDateString()+"  "+dateTimeChanged.ToShortTimeString());
				row.Cells.Add(Userods.GetName(_listCommlogHists[i].UserNum));
				row.Tag=_listCommlogHists[i];
				gridCommlogHist.ListGridRows.Add(row);
			}
			gridCommlogHist.EndUpdate();
		}

		private void gridCommlogHist_CellDoubleClick(object sender,GridClickEventArgs e) {
			if(gridCommlogHist.SelectedTag<CommlogHist>()==null) {
				return;
			}
			Commlog commlog=CommlogHist.ConvertToCommlog(gridCommlogHist.SelectedTag<CommlogHist>());
			FrmCommItem frmCommItem=new FrmCommItem(commlog);
			frmCommItem.IsHistoric=true;
			frmCommItem.ShowDialog();
		}

		private void gridCommlogHist_SelectionCommitted(object sender,EventArgs e) {
			textNote.textBox.Clear();
			CommlogHist commlogHist=gridCommlogHist.SelectedTag<CommlogHist>();
			if(commlogHist!=null) {
				textNote.Text=commlogHist.Note;
			}
		}

	}
}