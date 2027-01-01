using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SuppliesArea;
using CodeBase;

namespace OpenPmsDental {
	public partial class FormSupplyEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public Supply SupplyCur;
		public List<Supplier> ListSuppliers;
		///<summary>RD-7: as they came with the list that opened the window. Null: they are read here.</summary>
		public SupplySetting SupplySettingLoaded;
		///<summary>Inventory tracking settings of the supply (the defaults when it has no row).</summary>
		private SupplySetting _supplySetting;
		///<summary>A save was refused: somebody else may have changed the supply, so the list that opened this window is to be read again before the next one.</summary>
		public bool IsSaveRefused { get; private set; }
		//private bool isHiddenInitialVal;
		//private long categoryInitialVal;
		//private Supply SuppOriginal;
		//private List<Def> _listSupplyCatDefs;

		///<summary>MA-ROUTE-ACCT: the supply that a new one comes before, 0 for last. The OpenPMS API places it with the save; the window that opened this one does so otherwise.</summary>
		public long SupplyNumBefore;

		public FormSupplyEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Supply>(textCatalogNumber,nameof(Supply.CatalogNumber));
			_textLimits.Set<Supply>(textDescript,nameof(Supply.Descript));
			_textLimits.Set<Supply>(textBarcode,nameof(Supply.BarCodeOrID));
			Lan.F(this);
		}

		private void FormSupplyEdit_Load(object sender,EventArgs e) {
			if(!TaskSideWindows.TryRead(this,FillWindow)) {//a box that was never filled is no choice: nothing is saved of it
				DialogResult=DialogResult.Cancel;
			}
		}

		private void FillWindow() {
			textSupplier.Text=Suppliers.GetName(ListSuppliers,SupplyCur.SupplierNum);
			comboCategory.Items.AddDefs(Defs.GetDefsForCategory(DefCat.SupplyCats,true));
			comboCategory.SetSelectedDefNum(SupplyCur.Category); 
			textCatalogNumber.Text=SupplyCur.CatalogNumber;
			textDescript.Text=SupplyCur.Descript;
			if(SupplyCur.LevelDesired!=0){
				textLevelDesired.Text=SupplyCur.LevelDesired.ToStringNetFx();
			}
			if(SupplyCur.OrderQty!=0){
				textOrderQty.Text=SupplyCur.OrderQty.ToString();
			}
			if(SupplyCur.Price!=0){
				textPrice.Text=SupplyCur.Price.ToStringNetFx("n");
			}
			if(SupplyCur.LevelOnHand!=0) {
				textOnHand.Text=InventoryTracking.FormatQty(SupplyCur.LevelOnHand);
			}
			checkIsHidden.Checked=SupplyCur.IsHidden;
			//Inventory tracking (docs/specs/inventory-tracking.md).
			textBarcode.Text=SupplyCur.BarCodeOrID;
			_supplySetting=SupplyCur.IsNew ? SupplySettings.CreateDefault(0) : SupplySettingLoaded??SupplySettings.GetForSupply(SupplyCur.SupplyNum);
			if(_supplySetting.ReorderLevel!=0) {
				textReorderLevel.Text=InventoryTracking.FormatQty(_supplySetting.ReorderLevel);
			}
			checkLotTracked.Checked=_supplySetting.IsLotTracked;
			checkImplant.Checked=_supplySetting.IsImplant;
			checkLotTracked.Enabled=!checkImplant.Checked;
			butStock.Enabled=!SupplyCur.IsNew;
			if(InventoryTracking.IsEnabled() && !SupplyCur.IsNew) {
				//While tracking is on, stock changes only through receiving, use, counts and adjustments.
				textOnHand.ReadOnly=true;
				labelOnHandNote.Visible=true;
			}
		}

		private void checkImplant_Click(object sender,EventArgs e) {
			if(checkImplant.Checked) {
				checkLotTracked.Checked=true;
			}
			checkLotTracked.Enabled=!checkImplant.Checked;
		}

		private void butStock_Click(object sender,EventArgs e) {
			using FormSupplyStock formSupplyStock=new FormSupplyStock();
			formSupplyStock.SupplyNum=SupplyCur.SupplyNum;
			formSupplyStock.ShowDialog();
			Supply supplyDb=null;
			TaskSideWindows.TryRead(this,() => supplyDb=Supplies.GetSupply(SupplyCur.SupplyNum));
			if(supplyDb!=null) {
				SupplyCur.LevelOnHand=supplyDb.LevelOnHand;
				textOnHand.Text=supplyDb.LevelOnHand==0 ? "" : InventoryTracking.FormatQty(supplyDb.LevelOnHand);
			}
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(SupplyCur.IsNew){
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete?")){
				return;
			}
			try{
				if(!SetupListsL.TrySave(() => Supplies.DeleteObject(SupplyCur))) {
					return;
				}
			}
			catch(ApplicationException ex){
				MessageBox.Show(ex.Message);
				return;
			}
			DialogResult=DialogResult.OK;
		}

		///<summary>MA-ROUTE-ACCT: the supply, its stock, its settings and its place in one save. Refused, the supply is as it was, and the window stays open.</summary>
		private bool TrySaveRouted(Supply supplyOld,float? levelOnHand) {
			SupplySetting supplySetting=new SupplySetting { ReorderLevel=PIn.Double(textReorderLevel.Text),IsLotTracked=checkLotTracked.Checked,IsImplant=checkImplant.Checked };
			bool isSaved=SetupListsL.TrySave(() => SupplySaves.Save(SupplyCur,SupplyCur.IsNew ? null : supplyOld,levelOnHand,supplySetting,SupplyCur.IsNew ? null : _supplySetting,SupplyNumBefore),
				SupplyCur,supplyOld);
			IsSaveRefused|=!isSaved;
			return isSaved;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(!textLevelDesired.IsValid()
				|| !textPrice.IsValid()
				|| !textOrderQty.IsValid()
				|| !textReorderLevel.IsValid())
			{
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			if(textDescript.Text==""){
				MsgBox.Show(this,"Please enter a description.");
				return;
			}
			Supply supplyOld=SupplyCur.Copy();
			SupplyCur.Category=comboCategory.GetSelectedDefNum();
			SupplyCur.CatalogNumber=textCatalogNumber.Text;
			SupplyCur.Descript=textDescript.Text;
			SupplyCur.LevelDesired=PIn.Float(textLevelDesired.Text);
			SupplyCur.OrderQty=PIn.Int(textOrderQty.Text);
			SupplyCur.Price=PIn.Double(textPrice.Text);
			SupplyCur.BarCodeOrID=textBarcode.Text.Trim();
			float levelOnHandTyped=PIn.Float(textOnHand.Text);
			bool isOnHandChanged=Math.Round(levelOnHandTyped,2)!=Math.Round(SupplyCur.LevelOnHand,2);
			if(SupplyCur.IsNew) {
				SupplyCur.LevelOnHand=levelOnHandTyped;//Insert writes it as an opening ledger row.
			}
			//the logic below handles some of the basics.  This is supplemented in some cases by the automatic order fixing.
			if(!SupplyCur.IsHidden && checkIsHidden.Checked){//hiding
				SupplyCur.ItemOrder=0;//not perfect.  Hidden get intermingled with the first item.
			}
			if(SupplyCur.IsHidden && !checkIsHidden.Checked){//unhiding
				SupplyCur.ItemOrder=0;//keeps it at top of list
			}
			SupplyCur.IsHidden=checkIsHidden.Checked;
			if(SupplyCalls.IsOn()) {
				if(TrySaveRouted(supplyOld,isOnHandChanged && (SupplyCur.IsNew || !InventoryTracking.IsEnabled()) ? levelOnHandTyped : (float?)null)) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			if(SupplyCur.IsNew){
				SupplyCur.SupplyNum=Supplies.Insert(SupplyCur);
			}
			else{
				Supplies.Update(SupplyCur);//Never writes LevelOnHand.
				if(isOnHandChanged && !InventoryTracking.IsEnabled()) {
					InventoryTracking.SetOnHand(SupplyCur.SupplyNum,levelOnHandTyped);//An Adjust row in the stock ledger.
				}
			}
			_supplySetting.SupplyNum=SupplyCur.SupplyNum;
			_supplySetting.ReorderLevel=PIn.Double(textReorderLevel.Text);
			_supplySetting.IsLotTracked=checkLotTracked.Checked;
			_supplySetting.IsImplant=checkImplant.Checked;
			if(_supplySetting.SupplySettingNum!=0 || _supplySetting.ReorderLevel!=0 || _supplySetting.IsLotTracked || _supplySetting.IsImplant) {
				SupplySettings.Upsert(_supplySetting);
			}
			//OS-ALERTS: the low-stock alert is the OpenPMS API's (InventoryAlerts, every 5 minutes); nothing to refresh here.
			DialogResult=DialogResult.OK;
		}

	}
}