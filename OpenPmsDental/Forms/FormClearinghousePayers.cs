// HELD-CLAIMS (docs/specs/held-claims.md, section 3): the payers the OpenPMS API reaches, each with "Send claims automatically" (the payer's
// ElectronicClaims, kept by the API). Opened from Setup > Family/Insurance > Clearinghouses. The API's calls run in a progress window, off the UI
// thread; the logic is in OpenPmsApiClaimsToSend. CH-PAYERS (docs/specs/clearinghouse-followups.md, section 5): Add and Edit (and a double-click)
// open Edit Payer, a payer's other settings and the payers the practice adds. API-EVENTS (section 7): while it is open and the OpenPMS API's event
// stream runs, the payers are read again quietly on clearinghouse.payer.updated, the selection kept; Refresh stays.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDental {
	///<summary>Clearinghouse Payers: click a payer's Send Claims Automatically cell to change it. Only payers whose claims the API enters on their
	///website use the setting; the others show nothing in that column.</summary>
	public partial class FormClearinghousePayers:FormODBase {
		private const int COLUMN_AUTOMATIC=4;
		private ClearinghouseApiClient? _clearinghouseApiClient;
		private List<ClearinghousePayerRow> _listRows=new List<ClearinghousePayerRow>();
		///<summary>API-EVENTS: the read again on an event while the window is open; null when the stream does not run.</summary>
		private ApiEventRefresh<int,List<ClearinghousePayerRow>>? _apiEventRefresh;
		private ApiEventSubscription? _apiEventSubscription;

		public FormClearinghousePayers() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			labelSetting.Text=Lan.g(this,OpenPmsApiClaimsToSend.MessageSettingLine);
		}

		private void FormClearinghousePayers_Load(object sender,EventArgs e) {
			RefreshRows();
			StartEvents();
		}

		///<summary>API-EVENTS: subscribes while the window is open, when the sign-in's event stream runs; nothing otherwise (Refresh stays).</summary>
		private void StartEvents() {
			ApiEventStream? apiEventStream=ApiConnection.GetEvents();
			if(apiEventStream==null) {
				return;
			}
			ClearinghouseApiClient clearinghouseApiClient=GetClient();
			_apiEventRefresh=new ApiEventRefresh<int,List<ClearinghousePayerRow>>("Clearinghouse Payers",
				x => OpenPmsApiClearinghouseEvents.ReadPayerRows(clearinghouseApiClient,Carriers.GetName),ApplyEventRead,x => BeginInvoke(x));
			_apiEventSubscription=apiEventStream.Subscribe(OpenPmsApiClearinghouseEvents.TypePayerUpdated,x => _apiEventRefresh?.Request(0),
				() => _apiEventRefresh?.Request(0),x => BeginInvoke(x));
			FormClosed+=(sender,e) => {
				_apiEventSubscription?.Dispose();
				_apiEventSubscription=null;
				_apiEventRefresh?.Dispose();
				_apiEventRefresh=null;
			};
		}

		///<summary>On the UI thread: the payers read, with the selection kept.</summary>
		private void ApplyEventRead(int state,List<ClearinghousePayerRow> listRows) {
			if(IsDisposed) {
				return;
			}
			int indexSelected=gridMain.GetSelectedIndex();
			HashSet<long> hashSetPayerNums=new HashSet<long>();
			if(indexSelected>-1 && gridMain.ListGridRows[indexSelected].Tag is ClearinghousePayerRow clearinghousePayerRowSelected) {
				hashSetPayerNums.Add(clearinghousePayerRowSelected.PayerNum);
			}
			FillGrid(listRows);
			foreach(int indexRow in OpenPmsApiClearinghouseEvents.GetIndicesToSelect(_listRows,hashSetPayerNums,x => x.PayerNum)) {
				gridMain.SetSelected(indexRow,true);
			}
		}

		private ClearinghouseApiClient GetClient() {
			_clearinghouseApiClient??=OpenPmsApiClaimsToSend.CreateClient();
			return _clearinghouseApiClient;
		}

		///<summary>Reads the payers from the API and fills the grid; a failure is shown and leaves the grid empty.</summary>
		private void RefreshRows() {
			List<ClearinghousePayer> listPayers=new List<ClearinghousePayer>();
			string error="";
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Reading the payers from the OpenPMS API...");
			progressWin.ActionMain=() => {
				try {
					listPayers=GetClient().ListPayers();
				}
				catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
					error=OpenPmsApiClearinghouse.GetFailureMessage(ex);
				}
			};
			progressWin.ShowDialog();
			if(progressWin.IsCancelled) {
				return;
			}
			if(error!="") {
				MessageBox.Show(this,Lan.g(this,error));
			}
			FillGrid(OpenPmsApiClaimsToSend.GetPayerRows(listPayers,Carriers.GetName));
		}

		///<summary>Fills the grid with rows (the gallery passes its fictional rows here).</summary>
		private void FillGrid(List<ClearinghousePayerRow> listRows) {
			_listRows=listRows;
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Payer"),180));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Payer IDs"),100));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Carriers"),150){ IsWidthDynamic=true });
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Channels"),200));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Send Claims Automatically"),160,HorizontalAlignment.Center));
			gridMain.ListGridRows.Clear();
			foreach(ClearinghousePayerRow clearinghousePayerRow in _listRows) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(clearinghousePayerRow.Name);
				gridRow.Cells.Add(clearinghousePayerRow.PayerIds);
				gridRow.Cells.Add(clearinghousePayerRow.Carriers);
				gridRow.Cells.Add(clearinghousePayerRow.Channels);
				gridRow.Cells.Add(clearinghousePayerRow.IsSettingUsed && clearinghousePayerRow.IsAutomatic ? "X" : "");
				gridRow.Tag=clearinghousePayerRow;
				gridMain.ListGridRows.Add(gridRow);
			}
			gridMain.EndUpdate();
		}

		private void gridMain_CellClick(object? sender,ODGridClickEventArgs e) {
			if(e.Col!=COLUMN_AUTOMATIC || e.Row<0 || e.Row>=gridMain.ListGridRows.Count) {
				return;
			}
			ClearinghousePayerRow clearinghousePayerRow=(ClearinghousePayerRow)gridMain.ListGridRows[e.Row].Tag;
			if(!clearinghousePayerRow.IsSettingUsed) {
				MsgBox.Show(this,OpenPmsApiClaimsToSend.MessageSettingNotUsed);
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.CarrierEdit)) {
				return;
			}
			bool isAutomatic=!clearinghousePayerRow.IsAutomatic;
			if(isAutomatic && !MsgBox.Show(this,MsgBoxButtons.YesNo,OpenPmsApiClaimsToSend.MessageConfirmAutomatic)) {
				return;
			}
			bool isSaved=false;
			ClearinghousePayer? clearinghousePayer=null;
			string message="";
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Saving the payer in the OpenPMS API...");
			progressWin.ActionMain=() => {
				isSaved=OpenPmsApiClaimsToSend.SetAutomatic(GetClient(),clearinghousePayerRow.PayerNum,isAutomatic,out clearinghousePayer,out message);
			};
			progressWin.ShowDialog();
			if(clearinghousePayer!=null) {
				List<ClearinghousePayerRow> listRows=new List<ClearinghousePayerRow>(_listRows);
				listRows[listRows.IndexOf(clearinghousePayerRow)]=OpenPmsApiClaimsToSend.GetPayerRow(clearinghousePayer,Carriers.GetName);
				FillGrid(listRows);
			}
			if(!isSaved && message!="") {
				MessageBox.Show(this,Lan.g(this,message));
			}
		}

		///<summary>CH-PAYERS: a double-click opens the payer, except on the setting's own column (a click there changes it).</summary>
		private void gridMain_CellDoubleClick(object? sender,ODGridClickEventArgs e) {
			if(e.Col==COLUMN_AUTOMATIC || e.Row<0 || e.Row>=gridMain.ListGridRows.Count) {
				return;
			}
			EditPayer(((ClearinghousePayerRow)gridMain.ListGridRows[e.Row].Tag).PayerNum);
		}

		private void butEdit_Click(object sender,EventArgs e) {
			int index=gridMain.GetSelectedIndex();
			if(index==-1) {
				MsgBox.Show(this,"Please select a payer first.");
				return;
			}
			EditPayer(((ClearinghousePayerRow)gridMain.ListGridRows[index].Tag).PayerNum);
		}

		private void butAdd_Click(object sender,EventArgs e) {
			EditPayer(0);
		}

		///<summary>CH-PAYERS: Edit Payer for the payer (0: Add Payer), Carrier Edit first; the list is read again after a save.</summary>
		private void EditPayer(long payerNum) {
			if(!Security.IsAuthorized(EnumPermType.CarrierEdit)) {
				return;
			}
			using FormClearinghousePayerEdit formClearinghousePayerEdit=new FormClearinghousePayerEdit();
			formClearinghousePayerEdit.PayerNum=payerNum;
			if(formClearinghousePayerEdit.ShowDialog()==DialogResult.OK) {
				RefreshRows();
			}
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			RefreshRows();
		}

		private void butClose_Click(object sender,EventArgs e) {
			Close();
		}
	}
}
