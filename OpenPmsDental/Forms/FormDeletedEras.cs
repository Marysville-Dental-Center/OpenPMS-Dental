// ERA-AGAIN (docs/specs/deleted-era-again.md, section 2): the ERAs that were deleted and that the OpenPMS API can bring back. Opened from the ERAs window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDental {
	public partial class FormDeletedEras:FormODBase {
		private ClearinghouseApiClient? _clearinghouseApiClient;

		public FormDeletedEras() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormDeletedEras_Load(object sender,EventArgs e) {
			SetTexts(DeletedEras.IsProgramFetching());
		}

		private void FormDeletedEras_Shown(object sender,EventArgs e) {
			RefreshRows();
		}

		private void SetTexts(bool isProgramFetching) {
			labelList.Text=Lan.g(this,DeletedEras.TextList)+(isProgramFetching ? "\r\n"+Lan.g(this,DeletedEras.TextListFile) : "");
		}

		private ClearinghouseApiClient GetClient() {
			return _clearinghouseApiClient??=OpenPmsApiClaimsToSend.CreateClient();
		}

		///<summary>"" when it was done. Cancelled counts as done: nothing is said.</summary>
		private string RunAtServer(string message,Action action) {
			string error="";
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,message);
			progressWin.ActionMain=() => {
				try {
					action();
				}
				catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
					error=OpenPmsApiClearinghouse.GetFailureMessage(ex);
				}
			};
			progressWin.ShowDialog();
			return error;
		}

		private void RefreshRows() {
			DeletedEraList? deletedEraList=null;
			string error=RunAtServer("Reading the deleted ERAs...",() => deletedEraList=DeletedEras.Read(GetClient(),DateTimeOffset.Now,x => Security.IsAuthorized(x,true)));
			FillGrid(deletedEraList?.ListRows??new List<DeletedEraRow>());
			error=error=="" ? deletedEraList?.Problem??"" : error;
			labelNote.Text=GetNote(error=="" && deletedEraList?.ListRows.Count==0,deletedEraList?.NotListed??"");
			if(error!="") {
				MessageBox.Show(this,Lan.g(this,error));
			}
		}

		private string GetNote(bool isNone,string notListed) {
			return ((isNone ? Lan.g(this,DeletedEras.TextNone) : "")+" "+notListed).Trim();
		}

		private void FillGrid(List<DeletedEraRow> listRows) {
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Date"),80,GridSortingStrategy.DateParse));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Carrier"),200){ IsWidthDynamic=true });
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Check# or EFT Trace#"),160));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Amount"),90,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
			gridMain.ListGridRows.Clear();
			foreach(DeletedEraRow deletedEraRow in listRows) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(deletedEraRow.DateTimeReport.ToShortDateString());
				gridRow.Cells.Add(deletedEraRow.CarrierName);
				gridRow.Cells.Add(deletedEraRow.TraceNumber);
				gridRow.Cells.Add(deletedEraRow.Amount?.ToString("n")??"");
				gridRow.Tag=deletedEraRow;
				gridMain.ListGridRows.Add(gridRow);
			}
			gridMain.EndUpdate();
		}

		private void butImportAgain_Click(object sender,EventArgs e) {
			DeletedEraRow? deletedEraRow=gridMain.SelectedTag<DeletedEraRow>();
			if(deletedEraRow==null) {
				MsgBox.Show(this,"Please select an ERA first.");
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.InsPayCreate) || (!deletedEraRow.IsOfConnector && !Security.IsAuthorized(EnumPermType.ClaimSend))) {
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,DeletedEras.TextQuestion)) {
				return;
			}
			bool? isBrought=null;
			string error=RunAtServer("Bringing the ERA back...",() => isBrought=DeletedEras.ImportAgain(GetClient(),deletedEraRow));
			if(error!="") {
				MessageBox.Show(this,Lan.g(this,error));
				return;
			}
			if(isBrought==null) {//cancelled
				return;
			}
			MsgBox.Show(this,isBrought.Value ? DeletedEras.TextDone : DeletedEras.TextBackAlready);
			RefreshRows();
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			RefreshRows();
		}
	}
}
