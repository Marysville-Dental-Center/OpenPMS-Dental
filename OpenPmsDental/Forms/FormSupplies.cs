using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SuppliesArea;
using System.Drawing.Printing;
using System.Linq;
using CodeBase;

namespace OpenPmsDental {
	public partial class FormSupplies:FormODBase {
		///<summary>A list of all suppliers obtained on window load.</summary>
		private List<Supplier> _listSuppliers;
		/// <summary>Supplies currently being displayed</summary>
		private List<Supply> _listSupplies;
		///<summary>What Create Orders saves, for as long as the window is open: pressed again after an answer that never came, it is the same save (MA-ROUTE-ACCT).</summary>
		private readonly object _savedOrders=new object();
		private int _pagesPrinted;
		private bool _isHeadingPrinted;
		private int _heightHeadingPrint;
		///<summary>What _listSupplies came with.</summary>
		private SuppliesToShow _suppliesToShow;
		public bool IsSelectMode;
		///<summary>If selecting supplies, this is used after this form closes.</summary>
		public List<Supply> ListSuppliesSelected;
		///<summary>If selecting supplies, this is passed in before.</summary>
		public long SupplierNumSelected;
		///<summary>OS-ALERTS: the supply a stock alert of the OpenPMS API opened the list on (its Resource /supplies/{n}), selected when the window opens;
		///0 for none.</summary>
		public long SupplyNumShown;

		public FormSupplies() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormSupplies_Load(object sender,EventArgs e) {
			this.Height=SystemInformation.WorkingArea.Height;//Resize height
			this.Location=new Point(Location.X,0);//Move window to compensate for changed height
			comboSuppliers.Items.Clear();
			comboSuppliers.IncludeAll=true;
			comboSuppliers.IsAllSelected=true;
			comboCategories.IncludeAll=true;
			comboCategories.Items.AddDefs(Defs.GetDefsForCategory(DefCat.SupplyCats,true));//not showing hidden categories
			comboCategories.IsAllSelected=true;
			if(!TaskSideWindows.TryRead(this,() => ReadSupplies(hasSuppliers:true))) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			_listSuppliers=_suppliesToShow.ListSuppliers;
			comboSuppliers.Items.AddList(_listSuppliers,x=>x.Name);
			if(IsSelectMode){
				butAdd.Visible=false;
				labelSuppliers.Visible=false;
				comboSuppliers.Visible=false;
				//comboSupplier.SetSelectedKey<Supply>(SelectedSupplierNum,x=>x.SupplierNum,x=>Suppliers.GetName(_listSuppliers,x)); 
				//comboSupplier.Enabled=false;
				checkEnterQty.Visible=false;
				butUp.Visible=false;
				butDown.Visible=false;
				groupCreateOrders.Visible=false;
				labelCreateOrder.Visible=false;
				butPrint.Visible=false;
				labelPrint.Visible=false;
			}
			else{
				butOK.Visible=false;
			}
			FillGrid(refresh:false);
			SelectSupplyShown();
		}

		///<summary>OS-ALERTS: selects the supply an alert opened the list on, showing hidden supplies when it is hidden (the filters start at All).</summary>
		private void SelectSupplyShown() {
			if(SupplyNumShown==0) {
				return;
			}
			int index=_listSupplies.FindIndex(x => x.SupplyNum==SupplyNumShown);
			if(index<0 && !checkShowHidden.Checked) {
				checkShowHidden.Checked=true;
				FillGrid();
				index=_listSupplies.FindIndex(x => x.SupplyNum==SupplyNumShown);
			}
			if(index<0 || index>=gridMain.ListGridRows.Count) {
				return;//Deleted since the alert was raised.
			}
			gridMain.SetSelected(index,true);
			gridMain.ScrollToIndex(index);
		}

		///<summary>What the boxes say. Throws ApiException when the OpenPMS API gives no answer: the list is then as it was.</summary>
		private void ReadSupplies(bool hasSuppliers) {
			List<long> listSupplierNums=null;
			if(IsSelectMode && SupplierNumSelected!=0){//0: every supplier (inventory tracking picks any supply).
				listSupplierNums=new List<long>();
				listSupplierNums.Add(SupplierNumSelected);
			}
			else if(comboSuppliers.IsAllSelected){
				listSupplierNums=null;
			}
			else{
				listSupplierNums=comboSuppliers.GetListSelected<Supplier>().Select(x=>x.SupplierNum).ToList();
			}
			List<long> listCategories=null;
			if(!comboCategories.IsAllSelected){
				listCategories=comboCategories.GetListSelected<Def>().Select(x=>x.DefNum).ToList();
			}
			_suppliesToShow=SupplyReads.GetSupplies(listSupplierNums,checkShowHidden.Checked,textFind.Text,listCategories,hasSuppliers);
			_listSupplies=_suppliesToShow.ListSupplies;
		}

		private void FillGrid(bool refresh=true){
			if(refresh && !TaskSideWindows.TryRead(this,() => ReadSupplies(hasSuppliers:false))) {
				return;
			}
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g(this,"Category"),130);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Catalog #"),80);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Supplier"),100);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Description"),140);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Price"),60,HorizontalAlignment.Right);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Stock"),50,HorizontalAlignment.Center);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"On Hand"),60,HorizontalAlignment.Center);
			if(checkEnterQty.Checked && !InventoryTracking.IsEnabled()) {//While tracking is on, stock changes through counts and adjustments.
				col.IsEditable=true;
			}
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Order"),50,HorizontalAlignment.Center);
			if(checkEnterQty.Checked){
				col.IsEditable=true;
			}
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Hidden"),50,HorizontalAlignment.Center);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_listSupplies.Count;i++) {
				row=new GridRow();
				if(gridMain.ListGridRows.Count==0 || _listSupplies[i].Category != _listSupplies[i-1].Category) {
					row.Cells.Add(Defs.GetName(DefCat.SupplyCats,_listSupplies[i].Category));//Add the new category header in this row if it doesn't match the previous row's category.
				}
				else {
					row.Cells.Add("");
				}
				row.Cells.Add(_listSupplies[i].CatalogNumber);
				row.Cells.Add(Suppliers.GetName(_listSuppliers,_listSupplies[i].SupplierNum));
				row.Cells.Add(_listSupplies[i].Descript);//_listSupplies[i].ItemOrder.ToString()+"  "+_listSupplies[i].Descript);
				if(_listSupplies[i].Price==0) {
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(_listSupplies[i].Price.ToStringNetFx("n"));
				}
				//stock:
				if(_listSupplies[i].LevelDesired==0) {
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(_listSupplies[i].LevelDesired.ToStringNetFx());
				}
				row.Cells.Add(InventoryTracking.FormatQty(_listSupplies[i].LevelOnHand));
				//order:
				if(_listSupplies[i].OrderQty==0) {
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(_listSupplies[i].OrderQty.ToString());
				}
				//hidden:
				row.Cells.Add(_listSupplies[i].IsHidden?"X":"");
				row.Tag=_listSupplies[i];
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
			//for(int i=0;i<gridMain.ListGridRows.Count;i++) {
			//	if(_listSelectedSupplies.Contains(((Supply)gridMain.ListGridRows[i].Tag))) {
			//		gridMain.SetSelected(i,true);
			//	}
			//}
		}

		private void checkEnterQty_Click(object sender, EventArgs e){
			if(checkEnterQty.Checked){
				gridMain.SelectionMode=GridSelectionMode.OneCell;
			}
			else{
				gridMain.SelectionMode=GridSelectionMode.MultiExtended;
			}
			FillGrid();
		}

		private void butAdd_Click(object sender,EventArgs e) {
			if(Defs.GetDefsForCategory(DefCat.SupplyCats,true).Count==0) {
				MsgBox.Show(this,"No supply categories have been created.  Go to the supply inventory window, select categories, and enter at least one supply category first.");
				return;
			}
			if(_listSuppliers.Count==0) {
				MsgBox.Show(this,"No suppliers have been created.  Go to the suppliers window to add suppliers first.");
				return;
			}
			if(comboSuppliers.IsAllSelected || comboSuppliers.SelectedIndices.Count==0){
				MsgBox.Show(this,"Please select one supplier, first.");//because supplier can't ever change, so they need to be looking at just one supplier.
				//an enhancement would be to let them pick a supplier for a new supply, but then not edit.
				return;
			}
			using FormSupplyEdit formSupplyEdit=new FormSupplyEdit();
			formSupplyEdit.ListSuppliers=_listSuppliers;
			Supply supply=new Supply();
			//category:
			if(gridMain.SelectedIndices.Length>0){
				supply.Category=_listSupplies[gridMain.SelectedIndices[0]].Category;
			}
			else if(comboCategories.IsAllSelected || comboCategories.SelectedIndices.Count==0){
				supply.Category=((Def)comboCategories.Items.GetObjectAt(0)).DefNum;
			}
			else{
				supply.Category=((Def)comboCategories.Items.GetObjectAt(comboCategories.SelectedIndices[0])).DefNum;
			}
			//supplier:
			supply.SupplierNum=_listSuppliers[comboSuppliers.SelectedIndices[0]].SupplierNum;
			//itemOrder:
			if(gridMain.SelectedIndices.Length>0){
				supply.ItemOrder=_listSupplies[gridMain.SelectedIndices[0]].ItemOrder;
				//even if many items are hidden for various reasons, this works.  Query at bottom of this method blindly moves all the others down.
			}
			else{
				//nothing is selected, so we'll just add it to the end of whatever category we picked above, typically the first category.
				supply.ItemOrder=SupplyCalls.IsOn() ? 0 : Supplies.GetLastItemOrder(supply.Category)+1;//MA-ROUTE-ACCT: the API places it
				//The query below will then just do nothing because no ItemOrders below
			}
			supply.IsNew=true;
			formSupplyEdit.SupplyCur=supply;
			formSupplyEdit.SupplyNumBefore=gridMain.SelectedIndices.Length>0 ? _listSupplies[gridMain.SelectedIndices[0]].SupplyNum : 0;
			formSupplyEdit.ShowDialog();
			if(formSupplyEdit.DialogResult!=DialogResult.OK) {
				return;	
			}
			//The one selected and all below it move down.
			if(!SupplyCalls.IsOn()) {//MA-ROUTE-ACCT: else placed with the save
				Supplies.PlaceNew(formSupplyEdit.SupplyCur,gridMain.SelectedIndices.Length>0 ? _listSupplies[gridMain.SelectedIndices[0]].SupplyNum : 0);
			}
			int selected=-1;
			if(gridMain.SelectedIndices.Length>0){
				selected=gridMain.SelectedIndices[0];
			}
			FillGrid();
			if(selected!=-1){
				gridMain.SetSelected(selected,true);
				return;
			}
			//none was selected, but we want to select the new item.
			for(int i=0;i<_listSupplies.Count;i++){
				if(_listSupplies[i].SupplyNum==formSupplyEdit.SupplyCur.SupplyNum){
					gridMain.SetSelected(i,true);
					return;
				}
			}
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			if(IsSelectMode){
				ListSuppliesSelected=new List<Supply>();
				ListSuppliesSelected.Add(_listSupplies[e.Row]);
				DialogResult=DialogResult.OK;
				return;
			}
			using FormSupplyEdit formSupplyEdit=new FormSupplyEdit();
			formSupplyEdit.ListSuppliers=_listSuppliers;
			formSupplyEdit.SupplyCur=_listSupplies[e.Row];
			formSupplyEdit.SupplySettingLoaded=_suppliesToShow.GetSetting(_listSupplies[e.Row].SupplyNum);
			formSupplyEdit.ShowDialog();
			if(formSupplyEdit.DialogResult!=DialogResult.OK && !formSupplyEdit.IsSaveRefused) {//refused: the message said to open it again, which must then show what is stored
				return;	
			}
			FillGrid();
			for(int i=0;i<_listSupplies.Count;i++){
				if(_listSupplies[i].SupplyNum==formSupplyEdit.SupplyCur.SupplyNum){
					gridMain.SetSelected(i,true);
					return;
				}
			}
		}

		private void comboSupplier_SelectionChangeCommitted(object sender,EventArgs e) {
			FillGrid();
		}

		private void comboCategories_SelectionChangeCommitted(object sender, EventArgs e){
			FillGrid();
		}

		private void checkShowHidden_Click(object sender,EventArgs e) {
			FillGrid();
		}

		/*
		private void checkShowShoppingList_Click(object sender,EventArgs e) {
			_listSelectedSupplies.Clear();
			foreach(int index in gridMain.SelectedIndices) {
				_listSelectedSupplies.Add((Supply)gridMain.ListGridRows[index].Tag);
			}
			FillGrid();
		}*/

		private void butUp_Click(object sender,EventArgs e) {
			if(textFind.Text!=""){
				MsgBox.Show(this,"Not allowed unless search text is empty.");
				return;
			}
			if(!comboSuppliers.IsAllSelected){
				MsgBox.Show(this,"Not allowed unless All suppliers are selected.");
				return;
			}
			List<int> listSelected=gridMain.SelectedIndices.ToList<int>();
			if(listSelected.Count==0){
				MsgBox.Show(this,"Please select at least one supply, first.");
				return;
			}
			for(int i=1;i<listSelected.Count;i++) {
				if(_listSupplies[listSelected[0]].Category != _listSupplies[listSelected[i]].Category){
					MsgBox.Show(this,"All selected supplies must be in the same category.");
					return;
				}
				if(listSelected[i-1]+1 != listSelected[i]){
					MsgBox.Show(this,"Selection must not have gaps.");//makes my math too hard
					return;
				}
			}
			if(listSelected[0]==0){
				return;//already at top
			}
			if(_listSupplies[listSelected[0]].Category != _listSupplies[listSelected[0]-1].Category){
				MsgBox.Show(this,"Already at top of category.");
				return;
			}
			if(!SetupListsL.TrySave(() => Supplies.MoveGroup(_listSupplies,listSelected.ConvertAll(x => _listSupplies[x]),_listSupplies[listSelected[0]-1],isUp:true))) {
				return;
			}
			int previousSelectedColumn=gridMain.SelectedCell.X;
			FillGrid();
			int[] intArrayIndicesNew=new int[listSelected.Count];
			for(int i=0;i<listSelected.Count;i++){
				intArrayIndicesNew[i]=listSelected[i]-1;
			}
			if(gridMain.SelectionMode==GridSelectionMode.OneCell) {
				gridMain.SetSelected(new Point(previousSelectedColumn,intArrayIndicesNew[0]));
			}
			else {
				gridMain.SetSelected(intArrayIndicesNew,true);
			}
		}

		private void butDown_Click(object sender,EventArgs e) {
			if(textFind.Text!=""){
				MsgBox.Show(this,"Not allowed unless search text is empty.");
				return;
			}
			if(!comboSuppliers.IsAllSelected){
				MsgBox.Show(this,"Not allowed unless All suppliers are selected.");
				return;
			}
			List<int> listSelected=gridMain.SelectedIndices.ToList<int>();
			if(listSelected.Count==0){
				MsgBox.Show(this,"Please select at least one supply, first.");
				return;
			}
			for(int i=1;i<listSelected.Count;i++) {
				if(_listSupplies[listSelected[0]].Category != _listSupplies[listSelected[i]].Category){
					MsgBox.Show(this,"All selected supplies must be in the same category.");
					return;
				}
				if(listSelected[i-1]+1 != listSelected[i]){
					MsgBox.Show(this,"Selection must not have gaps.");//makes my math too hard
					return;
				}
			}
			if(listSelected[listSelected.Count-1]==_listSupplies.Count-1){
				return;//already at bottom
			}
			if(_listSupplies[listSelected[listSelected.Count-1]].Category 
				!= _listSupplies[listSelected[listSelected.Count-1]+1].Category){
				MsgBox.Show(this,"Already at bottom of category.");
				return;
			}
			if(!SetupListsL.TrySave(() => Supplies.MoveGroup(_listSupplies,listSelected.ConvertAll(x => _listSupplies[x]),_listSupplies[listSelected[listSelected.Count-1]+1],isUp:false))) {
				return;
			}
			int previousSelectedColumn=gridMain.SelectedCell.X;
			FillGrid();
			int[] intArrayIndicesNew=new int[listSelected.Count];
			for(int i=0;i<listSelected.Count;i++){
				intArrayIndicesNew[i]=listSelected[i]+1;
			}
			if(gridMain.SelectionMode==GridSelectionMode.OneCell) {
				gridMain.SetSelected(new Point(previousSelectedColumn,intArrayIndicesNew[0]));
			}
			else {
				gridMain.SetSelected(intArrayIndicesNew,true);
			}
		}

		private void timerFillGrid_Tick(object sender=null,EventArgs e=null) {
			timerFillGrid.Stop();//Stop the timer, otherwise the timer tick will just fire this again.
			if(gridMain.Controls.OfType<TextBoxBase>().Any()) {//the box of a cell is there while somebody types in it: what is typed would be lost
				timerFillGrid.Start();
				return;
			}
			FillGrid();
		}
		
		private void textFind_TextChanged(object sender,EventArgs e) {
			//Does not get hit when opening.
			timerFillGrid.Stop();//So that typing more letters resets with each letter.
			timerFillGrid.Start();
		}

		private void butSearch_Click(object sender, EventArgs e){
			FillGrid();
		}

		private void gridMain_CellLeave(object sender, ODGridClickEventArgs e){
			if(!checkEnterQty.Checked){
				return;
			}
			if(e.Col!=6 && e.Col!=7){
				return;
			}
			Supply supply=_listSupplies[e.Row];//the list is read again below, and another supply can stand in this row then
			string textOnHand=gridMain.ListGridRows[e.Row].Cells[6].Text;
			string textOrder=gridMain.ListGridRows[e.Row].Cells[7].Text;
			float onHandOld=supply.LevelOnHand;
			int qtyOld=supply.OrderQty;
			if(!TypedNumberL.TryFloat(textOnHand,out float onHandNew)) {
				FillGrid(false);//what is stored
				TypedNumberL.TellNotSaved(textOnHand,isWhole:false);
				return;
			}
			if(!TypedNumberL.TryInt(textOrder,out int qtyNew)) {
				FillGrid(false);
				TypedNumberL.TellNotSaved(textOrder,isWhole:true);
				return;
			}
			if(qtyOld==qtyNew){
				FillGrid(false);//no refresh
			}
			else{
				Supply supplyOld=supply.Copy();
				supply.OrderQty=qtyNew;
				if(SupplyCalls.IsOn()) {//MA-ROUTE-ACCT: refused, the list has the stored quantity again, also when it can't be read
					SetupListsL.TrySave(() => SupplyCalls.Area.SaveRow(supply,supplyOld,isNew:false),supply,supplyOld);
				}
				else {
					Supplies.Update(supply);
				}
				FillGrid();
			}
			if(Math.Round(onHandOld,2)==Math.Round(onHandNew,2) || InventoryTracking.IsEnabled()) {
				FillGrid(false);
			}
			else {
				//The stock ledger takes the difference as an adjustment; LevelOnHand is set from the ledger (inventory tracking).
				SetupListsL.TrySave(() => InventoryTracking.SetOnHand(supply.SupplyNum,onHandNew));
				FillGrid();
			}
		}

		private void butPrint_Click(object sender,EventArgs e) {
			if(gridMain.ListGridRows.Count<1) {
				MsgBox.Show(this,"Supply list is Empty.");
				return;
			}
			_pagesPrinted=0;
			_isHeadingPrinted=false;
			PrinterL.TryPrintOrDebugRpPreview(pd2_PrintPage,PrintedItem.Of(PrintedKind.SupplyList),margins:new Margins(50,50,40,30));
		}

		/// <summary>Creates a new order with all the items currently highlighted as a new pending order.</summary>
		private void butCreateOrders_Click(object sender,EventArgs e) {
			//Not visible in IsSelectMode
			if(gridMain.SelectedIndices.Length==0){
				MsgBox.Show(this,"Please select supplies, first.");
				return;
			}
			if(SupplyCalls.IsOn()) {
				CreateOrdersRouted(gridMain.SelectedIndices.Select(x => _listSupplies[x].SupplyNum).ToList(),isFromOrderQty:false);
				return;
			}
			//they are not ordered by supplier, so we need to keep track of a local list of orders
			List<SupplyOrder> listSupplyOrders=new List<SupplyOrder>();
			SupplyOrder supplyOrder=null;
			for(int i=0;i<gridMain.SelectedIndices.Length;i++){
				supplyOrder=listSupplyOrders.FirstOrDefault(x=>x.SupplierNum==_listSupplies[gridMain.SelectedIndices[i]].SupplierNum);
				if(supplyOrder==null){
					supplyOrder=new SupplyOrder();
					supplyOrder.SupplierNum=_listSupplies[gridMain.SelectedIndices[i]].SupplierNum;
					supplyOrder.IsNew=true;
					supplyOrder.DatePlaced=new DateTime(2500,1,1); //date used for new 'pending' orders. 
					supplyOrder.Note="";
					supplyOrder.UserNum=Security.CurUser.UserNum;
					SecurityLogs.MakeLogEntry(EnumPermType.SupplyPurchases,patNum:0,"New Order Added.");
					supplyOrder.SupplyOrderNum=SupplyOrders.Insert(supplyOrder);
					listSupplyOrders.Add(supplyOrder);
				}
				SupplyOrderItem supplyOrderItem=new SupplyOrderItem();
				supplyOrderItem.SupplyNum=_listSupplies[gridMain.SelectedIndices[i]].SupplyNum;
				supplyOrderItem.Qty=_listSupplies[gridMain.SelectedIndices[i]].OrderQty;
				supplyOrderItem.Price=_listSupplies[gridMain.SelectedIndices[i]].Price;
				supplyOrderItem.SupplyOrderNum=supplyOrder.SupplyOrderNum;
				SupplyOrderItems.Insert(supplyOrderItem);
			}
			for(int i=0;i<listSupplyOrders.Count;i++){
				SupplyOrders.UpdateOrderPrice(listSupplyOrders[i].SupplyOrderNum);
			}
			MessageBox.Show(Lan.g(this,"Done. Added ")+listSupplyOrders.Count.ToString()+Lan.g(this," orders.  Manage orders from Orders window"));
			DialogResult=DialogResult.OK;
		}

		/// <summary>Creates a new order with all the items that have a Qty entered as a new pending order.</summary>
		private void butCreateOrdersQty_Click(object sender, EventArgs e){
			//Not visible in IsSelectMode
			if(SupplyCalls.IsOn()) {
				if(_listSupplies.All(x => x.OrderQty==0)) {
					MsgBox.Show("Please enter quantities for supplies first.");
					return;
				}
				CreateOrdersRouted(_listSupplies.FindAll(x => x.OrderQty!=0).ConvertAll(x => x.SupplyNum),isFromOrderQty:true);
				return;
			}
			List<SupplyOrder> listSupplyOrders=new List<SupplyOrder>();
			SupplyOrder supplyOrder=null;
			for(int i=0;i<_listSupplies.Count;i++){
				if(_listSupplies[i].OrderQty==0){
					continue;
				}
				supplyOrder=listSupplyOrders.FirstOrDefault(x=>x.SupplierNum==_listSupplies[i].SupplierNum);
				if(supplyOrder==null){
					supplyOrder=new SupplyOrder();
					supplyOrder.SupplierNum=_listSupplies[i].SupplierNum;
					supplyOrder.IsNew=true;
					supplyOrder.DatePlaced=new DateTime(2500,1,1); //date used for new 'pending' orders. 
					supplyOrder.Note="";
					supplyOrder.UserNum=Security.CurUser.UserNum;
					SecurityLogs.MakeLogEntry(EnumPermType.SupplyPurchases,patNum:0,"New Order Added.");
					supplyOrder.SupplyOrderNum=SupplyOrders.Insert(supplyOrder);
					listSupplyOrders.Add(supplyOrder);
				}
				SupplyOrderItem supplyOrderItem=new SupplyOrderItem();
				supplyOrderItem.SupplyNum=_listSupplies[i].SupplyNum;
				supplyOrderItem.Qty=_listSupplies[i].OrderQty;
				supplyOrderItem.Price=_listSupplies[i].Price;
				supplyOrderItem.SupplyOrderNum=supplyOrder.SupplyOrderNum;
				SupplyOrderItems.Insert(supplyOrderItem);
				//Supply has been added to order.  Now, zero out qty on supply.
				_listSupplies[i].OrderQty=0;
				Supplies.Update(_listSupplies[i]);
			}
			if(listSupplyOrders.Count==0){
				MsgBox.Show("Please enter quantities for supplies first.");
				return;
			}
			for(int i=0;i<listSupplyOrders.Count;i++){
				SupplyOrders.UpdateOrderPrice(listSupplyOrders[i].SupplyOrderNum);
			}
			MessageBox.Show(Lan.g(this,"Done. Added ")+listSupplyOrders.Count.ToString()+Lan.g(this," orders.  Manage orders from Orders window"));
			DialogResult=DialogResult.OK;
		}

		///<summary>MA-ROUTE-ACCT: an order for each supplier, with its items, its total and its line in the log, in one save.</summary>
		private void CreateOrdersRouted(List<long> listSupplyNums,bool isFromOrderQty) {
			int count=0;
			if(!SetupListsL.TrySave(() => count=SupplySaves.CreateOrders(_savedOrders,listSupplyNums,isFromOrderQty))) {
				return;
			}
			MessageBox.Show(Lan.g(this,"Done. Added ")+count.ToString()+Lan.g(this," orders.  Manage orders from Orders window"));
			DialogResult=DialogResult.OK;
		}

		private void pd2_PrintPage(object sender,System.Drawing.Printing.PrintPageEventArgs e) {
			Rectangle bounds=e.MarginBounds;
			using Graphics g=e.Graphics;
			string text;
			Font fontHeading=new Font("Arial",13,FontStyle.Bold);
			Font fontSubHeading=new Font("Arial",10,FontStyle.Bold);
			Font fontMain=new Font("Arial",9);
			int yPos=bounds.Top;
			#region printHeading
			if(!_isHeadingPrinted) {
				text=Lan.g(this,"Supply List");
				g.DrawString(text,fontHeading,Brushes.Black,425-g.MeasureString(text,fontHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,fontHeading).Height;
				text=Lan.g(this,"Date")+": "+DateTime.Today.ToShortDateString();
				g.DrawString(text,fontSubHeading,Brushes.Black,425-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,fontHeading).Height;
				yPos+=5;
				_isHeadingPrinted=true;
				_heightHeadingPrint=yPos;
			}
			#endregion
			yPos=gridMain.PrintPage(g,_pagesPrinted,bounds,_heightHeadingPrint);
			_pagesPrinted++;
			if(yPos==-1) {
				e.HasMorePages=true;
			}
			else {
				e.HasMorePages=false;
			}
		}

		private void butOK_Click(object sender,EventArgs e) {
			//only visible in select mode
			if(gridMain.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select a supply from the list first.");
				return;
			}
			ListSuppliesSelected=new List<Supply>();
			for(int i=0;i<gridMain.SelectedIndices.Length;i++) {
				ListSuppliesSelected.Add(_listSupplies[gridMain.SelectedIndices[i]]);
			}
			DialogResult=DialogResult.OK;
		}


		private void FormSupplies_FormClosing(object sender,FormClosingEventArgs e) {
			timerFillGrid?.Dispose();//Dispose of the timer if it is not null.
		}

	}
}