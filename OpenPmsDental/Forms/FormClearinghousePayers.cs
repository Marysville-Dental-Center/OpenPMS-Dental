// HELD-CLAIMS (docs/specs/held-claims.md, section 3): the payers the OpenPMS API reaches, each with "Send claims automatically" (the payer's
// ElectronicClaims, kept by the API). Opened from Setup > Family / Insurance > Clearinghouses. The API's calls run in a progress window, off the UI
// thread; the logic is in OpenPmsApiClaimsToSend. CH-PAYERS (docs/specs/clearinghouse-followups.md, section 5): Add and Edit (and a double-click)
// open Edit Payer, a payer's other settings and the payers the practice adds. API-EVENTS (section 7): while it is open and the OpenPMS API's event
// stream runs, the payers are read again quietly on clearinghouse.payer.updated, the selection kept; Refresh stays.
// PAYERS-ONE (docs/specs/consistency-fixes.md, section 5): the one payer list while the API is the dental clearinghouse: Setup's Payer IDs opens
// it, the Medicaid column (the program's electid rows), a search (Q), Open Dental's Payer IDs for other clearinghouses, and the picker of
// Insurance Plan's Search IDs (IsSelectMode: OK picks the payer's ID; "Use the Payer IDs list" when the API's payers could not be read). The
// logic is in OpenPmsApiPayerList.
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
	///website use the setting; the others show nothing in that column. IsSelectMode: Insurance Plan's picker; PayerIdSelected after OK.</summary>
	public partial class FormClearinghousePayers:FormODBase {
		private const int COLUMN_AUTOMATIC=5;
		private ClearinghouseApiClient? _clearinghouseApiClient;
		private List<ClearinghousePayerRow> _listRows=new List<ClearinghousePayerRow>();
		///<summary>API-EVENTS: the read again on an event while the window is open; null when the stream does not run.</summary>
		private ApiEventRefresh<int,List<ClearinghousePayerRow>>? _apiEventRefresh;
		private ApiEventSubscription? _apiEventSubscription;
		///<summary>PAYERS-ONE: the electid rows from the program's cache, for the Medicaid column (the gallery replaces them).</summary>
		private Func<List<ElectID>> _funcElectIds=() => ElectIDs.GetDeepCopy();
		///<summary>PAYERS-ONE: the search of the last read (Q; null: every payer).</summary>
		private string? _search;
		///<summary>PAYERS-ONE: the last read of the payers failed (the picker then offers the Payer IDs list).</summary>
		private bool _isReadFailed;
		///<summary>PAYERS-ONE: a clearinghouse other than the API is a default (read on Load).</summary>
		private bool _isOtherClearinghouseUsed;

		///<summary>PAYERS-ONE: Insurance Plan's Search IDs picks a payer ID here.</summary>
		public bool IsSelectMode { get; set; }
		///<summary>PAYERS-ONE: the payer ID picked, after OK in select mode.</summary>
		public string PayerIdSelected { get; private set; }="";

		public FormClearinghousePayers() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			labelSetting.Text=Lan.g(this,OpenPmsApiClaimsToSend.MessageSettingLine);
		}

		private void FormClearinghousePayers_Load(object sender,EventArgs e) {
			_isOtherClearinghouseUsed=OpenPmsApiPayerList.IsOtherClearinghouseUsed();
			SetMode();
			RefreshRows();
			StartEvents();
		}

		///<summary>PAYERS-ONE: the buttons of the window's use: the picker (OK, Cancel, "Use the Payer IDs list") or the list (Close, "Other
		///clearinghouses' payer IDs...").</summary>
		private void SetMode() {
			butOK.Visible=IsSelectMode;
			butClose.Text=IsSelectMode ? Lan.g(this,"&Cancel") : Lan.g(this,"Close");
			butPayerIds.Text=IsSelectMode ? Lan.g(this,"Use the Payer IDs list") : Lan.g(this,"Other clearinghouses' payer IDs...");
			SetPayerIdsButton();
		}

		private void SetPayerIdsButton() {
			butPayerIds.Visible=OpenPmsApiPayerList.IsPayerIdsButtonShown(IsSelectMode,_isReadFailed,_isOtherClearinghouseUsed);
		}

		///<summary>API-EVENTS: subscribes while the window is open, when the sign-in's event stream runs; nothing otherwise (Refresh stays).</summary>
		private void StartEvents() {
			ApiEventStream? apiEventStream=ApiConnection.GetEvents();
			if(apiEventStream==null) {
				return;
			}
			ClearinghouseApiClient clearinghouseApiClient=GetClient();
			_apiEventRefresh=new ApiEventRefresh<int,List<ClearinghousePayerRow>>("Clearinghouse Payers",
				x => OpenPmsApiClearinghouseEvents.ReadPayerRows(clearinghouseApiClient,Carriers.GetName,_search),ApplyEventRead,x => BeginInvoke(x));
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

		///<summary>Reads the payers from the API (with the search) and the program's electid rows, and fills the grid; a failure is shown and leaves
		///the grid empty.</summary>
		private void RefreshRows() {
			List<ClearinghousePayer> listPayers=new List<ClearinghousePayer>();
			string error="";
			string? search=_search;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Reading the payers from the OpenPMS API...");
			progressWin.ActionMain=() => {
				ElectIDs.RefreshCache();//PAYERS-ONE: the Medicaid column as the database has it now
				try {
					listPayers=GetClient().ListPayers(search,null);
				}
				catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
					error=OpenPmsApiClearinghouse.GetFailureMessage(ex);
				}
			};
			progressWin.ShowDialog();
			if(progressWin.IsCancelled) {
				return;
			}
			_isReadFailed=error!="";
			SetPayerIdsButton();
			if(error!="") {
				MessageBox.Show(this,Lan.g(this,error));
			}
			FillGrid(OpenPmsApiClaimsToSend.GetPayerRows(listPayers,Carriers.GetName));
		}

		///<summary>Fills the grid with rows (the gallery passes its fictional rows here); the Medicaid column from the electid rows.</summary>
		private void FillGrid(List<ClearinghousePayerRow> listRows) {
			_listRows=listRows;
			OpenPmsApiPayerList.SetMedicaid(_listRows,_funcElectIds());
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Payer"),180));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Payer IDs"),100));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Medicaid"),70,HorizontalAlignment.Center));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Carriers"),150){ IsWidthDynamic=true });
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Channels"),200));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Send Claims Automatically"),160,HorizontalAlignment.Center));
			gridMain.ListGridRows.Clear();
			foreach(ClearinghousePayerRow clearinghousePayerRow in _listRows) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(clearinghousePayerRow.Name);
				gridRow.Cells.Add(clearinghousePayerRow.PayerIds);
				gridRow.Cells.Add(clearinghousePayerRow.IsMedicaid ? "X" : "");
				gridRow.Cells.Add(clearinghousePayerRow.Carriers);
				gridRow.Cells.Add(clearinghousePayerRow.Channels);
				gridRow.Cells.Add(clearinghousePayerRow.IsSettingUsed && clearinghousePayerRow.IsAutomatic ? "X" : "");
				gridRow.Tag=clearinghousePayerRow;
				gridMain.ListGridRows.Add(gridRow);
			}
			gridMain.EndUpdate();
		}

		private void gridMain_CellClick(object? sender,ODGridClickEventArgs e) {
			//PAYERS-ONE: the picker only picks; the setting is changed from the list.
			if(IsSelectMode || e.Col!=COLUMN_AUTOMATIC || e.Row<0 || e.Row>=gridMain.ListGridRows.Count) {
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

		///<summary>CH-PAYERS: a double-click opens the payer, except on the setting's own column (a click there changes it). PAYERS-ONE: in the
		///picker it picks the payer.</summary>
		private void gridMain_CellDoubleClick(object? sender,ODGridClickEventArgs e) {
			if(e.Row<0 || e.Row>=gridMain.ListGridRows.Count) {
				return;
			}
			ClearinghousePayerRow clearinghousePayerRow=(ClearinghousePayerRow)gridMain.ListGridRows[e.Row].Tag;
			if(IsSelectMode) {
				Pick(clearinghousePayerRow);
				return;
			}
			if(e.Col==COLUMN_AUTOMATIC) {
				return;
			}
			EditPayer(clearinghousePayerRow.PayerNum);
		}

		///<summary>PAYERS-ONE: the payer's ID for Insurance Plan; a payer with several asks which, one with none says so.</summary>
		private void Pick(ClearinghousePayerRow clearinghousePayerRow) {
			List<string> listPayerIds=OpenPmsApiPayerList.GetPickIds(clearinghousePayerRow);
			if(listPayerIds.Count==0) {
				MsgBox.Show(this,OpenPmsApiPayerList.MessagePickNoPayerId);
				return;
			}
			string payerId=listPayerIds[0];
			if(listPayerIds.Count>1) {
				InputBox inputBox=new InputBox(Lan.g(this,OpenPmsApiPayerList.MessagePickWhichId),listPayerIds,0);
				inputBox.ShowDialog();
				if(inputBox.IsDialogCancel || inputBox.SelectedIndex<0) {
					return;
				}
				payerId=listPayerIds[inputBox.SelectedIndex];
			}
			PayerIdSelected=payerId;
			DialogResult=DialogResult.OK;
		}

		private void butOK_Click(object sender,EventArgs e) {
			int index=gridMain.GetSelectedIndex();
			if(index==-1) {
				MsgBox.Show(this,OpenPmsApiPayerList.MessagePickFirst);
				return;
			}
			Pick((ClearinghousePayerRow)gridMain.ListGridRows[index].Tag);
		}

		///<summary>PAYERS-ONE: Open Dental's Payer IDs: for other clearinghouses, or in the picker when the API's payers could not be read (its pick is
		///the picker's).</summary>
		private void butPayerIds_Click(object sender,EventArgs e) {
			using FormElectIDs formElectIDs=new FormElectIDs();
			formElectIDs.IsSelectMode=IsSelectMode;
			formElectIDs.IsOpenedFromClearinghousePayers=true;
			formElectIDs.ShowDialog();
			if(!IsSelectMode || formElectIDs.DialogResult!=DialogResult.OK || formElectIDs.ElectIDSelected==null) {
				return;
			}
			PayerIdSelected=formElectIDs.ElectIDSelected.PayorID;
			DialogResult=DialogResult.OK;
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

		///<summary>PAYERS-ONE: Enter in the search reads the payers whose name holds it.</summary>
		private void textSearch_KeyDown(object? sender,KeyEventArgs e) {
			if(e.KeyCode!=Keys.Enter) {
				return;
			}
			e.SuppressKeyPress=true;
			_search=OpenPmsApiPayerList.GetSearch(textSearch.Text);
			RefreshRows();
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			_search=OpenPmsApiPayerList.GetSearch(textSearch.Text);
			RefreshRows();
		}

		private void butClose_Click(object sender,EventArgs e) {
			Close();
		}
	}
}
