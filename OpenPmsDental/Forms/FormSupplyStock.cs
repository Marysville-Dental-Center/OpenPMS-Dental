// Inventory tracking (docs/specs/inventory-tracking.md): the stock of one supply, its lots and its ledger, and manual adjustments.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SuppliesArea;

namespace OpenPmsDental {
	///<summary>Opened from the supply edit window. Lots with their stock and expiry, every ledger row of the supply, and Adjust (Inventory Adjust).
	///</summary>
	public partial class FormSupplyStock:FormODBase {
		///<summary>Set before showing.</summary>
		public long SupplyNum;
		private SupplyStockToShow _supplyStockToShow;

		public FormSupplyStock() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormSupplyStock_Load(object sender,EventArgs e) {
			FillAll();
			if(_supplyStockToShow==null) {
				DialogResult=DialogResult.Cancel;
			}
		}

		private void FillAll() {
			SupplyStockToShow supplyStockToShow=null;
			if(!TaskSideWindows.TryRead(this,() => supplyStockToShow=SupplyReads.GetStock(SupplyNum,hasMovements:true))) {
				return;//what is shown stays
			}
			if(supplyStockToShow==null) {
				TaskSideWindows.Tell(this,"The supply was deleted by another user.");
				DialogResult=DialogResult.Cancel;
				return;
			}
			_supplyStockToShow=supplyStockToShow;
			labelSupply.Text=_supplyStockToShow.Supply.Descript+"   "+Lan.g(this,"On hand")+": "+InventoryTracking.FormatQty(_supplyStockToShow.Supply.LevelOnHand)
				+"   ("+Lan.g(this,"without a lot")+": "+InventoryTracking.FormatQty(_supplyStockToShow.QtyWithoutLot)+")";
			FillGridLots();
			FillGridLedger();
		}

		private void FillGridLots() {
			gridLots.BeginUpdate();
			gridLots.Columns.Clear();
			gridLots.Columns.Add(new GridColumn(Lan.g(this,"Lot"),140));
			gridLots.Columns.Add(new GridColumn(Lan.g(this,"Expires"),80));
			gridLots.Columns.Add(new GridColumn(Lan.g(this,"On Hand"),60,HorizontalAlignment.Center));
			gridLots.ListGridRows.Clear();
			foreach(SupplyLot supplyLot in _supplyStockToShow.ListLots.FindAll(x => checkShowEmptyLots.Checked || Math.Round(x.QtyOnHand,2)>0)) {
				GridRow row=new GridRow();
				row.Cells.Add(supplyLot.LotNumber);
				row.Cells.Add(supplyLot.HasExpiry() ? supplyLot.DateExpiry.ToShortDateString() : "");
				row.Cells.Add(InventoryTracking.FormatQty(supplyLot.QtyOnHand));
				row.Tag=supplyLot;
				gridLots.ListGridRows.Add(row);
			}
			gridLots.EndUpdate();
		}

		private void FillGridLedger() {
			gridLedger.BeginUpdate();
			gridLedger.Columns.Clear();
			gridLedger.Columns.Add(new GridColumn(Lan.g(this,"Date"),120));
			gridLedger.Columns.Add(new GridColumn(Lan.g(this,"Type"),70));
			gridLedger.Columns.Add(new GridColumn(Lan.g(this,"Qty"),55,HorizontalAlignment.Right));
			gridLedger.Columns.Add(new GridColumn(Lan.g(this,"Lot"),100));
			gridLedger.Columns.Add(new GridColumn(Lan.g(this,"Patient / Order"),130));
			gridLedger.Columns.Add(new GridColumn(Lan.g(this,"User"),80));
			gridLedger.Columns.Add(new GridColumn(Lan.g(this,"Reason"),170));
			gridLedger.ListGridRows.Clear();
			foreach(SupplyMovement supplyMovement in _supplyStockToShow.ListMovements) {
				SupplyLedger supplyLedger=supplyMovement.SupplyLedger;
				GridRow row=new GridRow();
				row.Cells.Add(supplyLedger.DateTimeEntry.Year<1880 ? "" : supplyLedger.DateTimeEntry.ToString("g"));//Opening rows of the migration have none.
				row.Cells.Add(Lan.g("enumSupplyLedgerType",supplyLedger.LedgerType.GetDescription()));
				row.Cells.Add((supplyLedger.Quantity>0 ? "+" : "")+InventoryTracking.FormatQty(supplyLedger.Quantity));
				row.Cells.Add(_supplyStockToShow.ListLots.Find(x => x.SupplyLotNum==supplyLedger.SupplyLotNum)?.LotNumber??"");
				if(supplyLedger.PatNum!=0) {
					row.Cells.Add(supplyMovement.PatientName);
				}
				else if(supplyLedger.SupplyOrderItemNum!=0) {
					row.Cells.Add(GetOrderText(supplyMovement));//NAMES: the order by its date, not the item's number
				}
				else {
					row.Cells.Add("");
				}
				row.Cells.Add(supplyLedger.UserNum==0 ? "" : Userods.GetName(supplyLedger.UserNum));
				row.Cells.Add(supplyLedger.Reason);
				gridLedger.ListGridRows.Add(row);
			}
			gridLedger.EndUpdate();
			gridLedger.ScrollToEnd();
		}

		///<summary>NAMES (record-names.md, section 6): a ledger row's order as staff know it, by the order's date ("Order of 12/02/2026"), a pending
		///order, or a deleted one.</summary>
		private string GetOrderText(SupplyMovement supplyMovement) {
			if(supplyMovement.IsOrderGone) {
				return Lan.g(this,"A deleted order");
			}
			if(supplyMovement.DateOrderPlaced.Year<1880) {
				return Lan.g(this,"Pending order");
			}
			return Lan.g(this,"Order of")+" "+supplyMovement.DateOrderPlaced.ToShortDateString();
		}

		private void checkShowEmptyLots_Click(object sender,EventArgs e) {
			FillGridLots();
		}

		private void gridLots_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			//Correct a lot number or expiry date typed wrong.
			if(!Security.IsAuthorized(EnumPermType.InventoryAdjust)) {
				return;
			}
			SupplyLot supplyLot=((SupplyLot)gridLots.ListGridRows[e.Row].Tag).Copy();
			InputBox inputBoxNumber=new InputBox(Lan.g(this,"Lot number"),supplyLot.LotNumber);
			inputBoxNumber.ShowDialog();
			if(inputBoxNumber.IsDialogCancel || inputBoxNumber.StringResult.Trim()=="") {
				return;
			}
			InputBox inputBoxExpiry=new InputBox(Lan.g(this,"Expiry date (blank for none)"),supplyLot.HasExpiry() ? supplyLot.DateExpiry.ToShortDateString() : "");
			inputBoxExpiry.ShowDialog();
			if(inputBoxExpiry.IsDialogCancel) {
				return;
			}
			DateTime dateExpiry=DateTime.MinValue;
			if(inputBoxExpiry.StringResult.Trim()!="" && !DateTime.TryParse(inputBoxExpiry.StringResult,CultureInfo.CurrentCulture,DateTimeStyles.None,out dateExpiry)) {
				MsgBox.Show(this,"Please enter a valid date.");
				return;
			}
			SupplyLot supplyLotOld=supplyLot.Copy();
			supplyLot.LotNumber=inputBoxNumber.StringResult.Trim();
			supplyLot.DateExpiry=dateExpiry.Date;
			if(SupplyCalls.IsOn()) {//MA-ROUTE-ACCT: with its line in the log
				SetupListsL.TrySave(() => SupplyCalls.Area.SaveRow(supplyLot,supplyLotOld,isNew:false));
				FillAll();
				return;
			}
			SupplyLots.UpdateNumberAndExpiry(supplyLot);
			SecurityLogs.MakeLogEntry(EnumPermType.InventoryAdjust,0,"Lot edited: "+_supplyStockToShow.Supply.Descript+", lot "+supplyLot.LotNumber+", expires "
				+(supplyLot.HasExpiry() ? supplyLot.DateExpiry.ToShortDateString() : "(none)"));
			FillAll();
		}

		private void butAdjust_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.InventoryAdjust)) {
				return;
			}
			using FormSupplyAdjust formSupplyAdjust=new FormSupplyAdjust();
			formSupplyAdjust.SupplyNum=SupplyNum;
			formSupplyAdjust.SupplyStockLoaded=_supplyStockToShow;
			formSupplyAdjust.SupplyLotNumSelected=gridLots.SelectedTag<SupplyLot>()?.SupplyLotNum??0;
			if(formSupplyAdjust.ShowDialog()==DialogResult.OK) {
				FillAll();
			}
		}

		private void butClose_Click(object sender,EventArgs e) {
			DialogResult=DialogResult.OK;
		}
	}
}
