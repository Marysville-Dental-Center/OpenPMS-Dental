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
	public partial class FormSupplyOrderItemEdit:FormODBase {
		private Supply _supply;
		public SupplyOrderItem SupplyOrderItemCur;
		public List<Supplier> ListSuppliersAll;

		public FormSupplyOrderItemEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormSupplyOrderItemEdit_Load(object sender,EventArgs e) {
			if(!TaskSideWindows.TryRead(this,() => _supply=Supplies.GetSupply(SupplyOrderItemCur.SupplyNum))) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(_supply==null) {
				TaskSideWindows.Tell(this,"The supply was deleted by another user.");
				DialogResult=DialogResult.Cancel;
				return;
			}
			textSupplier.Text=Suppliers.GetName(ListSuppliersAll,_supply.SupplierNum);
			textCategory.Text=Defs.GetName(DefCat.SupplyCats,_supply.Category);
			textCatalogNumber.Text=_supply.CatalogNumber;
			textDescript.Text=_supply.Descript;
			textQty.Text=SupplyOrderItemCur.Qty.ToString();
			textPrice.Text=SupplyOrderItemCur.Price.ToStringNetFx("n");
			textQty.Select();
			if(SupplyOrderItemCur.DateReceived.Year>1880) {
				textDateReceived.Text=SupplyOrderItemCur.DateReceived.ToShortDateString();
			}
		}

		private void butToday_Click(object sender,EventArgs e) {
			textDateReceived.Text=DateTime.Today.ToShortDateString();
		}

		private void butDelete_Click(object sender,EventArgs e) {
			//don't ask
			if(!SetupListsL.TrySave(() => SupplyOrderItems.DeleteObject(SupplyOrderItemCur))) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void textPrice_TextChanged(object sender,EventArgs e) {
			FillSubtotal();
		}

		private void textQty_TextChanged(object sender,EventArgs e) {
			FillSubtotal();
		}

		private void FillSubtotal() {
			ValidateChildren();//allows errorProvider1 to populate error message text.
			if(!textQty.IsValid() || !textPrice.IsValid()) {	
				return;
			}
			if(textQty.Text=="" || textPrice.Text==""){
				return;
			}
			int qty=PIn.Int(textQty.Text);
			double price=PIn.Double(textPrice.Text);
			double subtotal=qty*price;
			textSubtotal.Text=subtotal.ToStringNetFx("n");
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(!textQty.IsValid() || !textPrice.IsValid()) {
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			SupplyOrderItem supplyOrderItemOld=new SupplyOrderItem { SupplyOrderItemNum=SupplyOrderItemCur.SupplyOrderItemNum,SupplyOrderNum=SupplyOrderItemCur.SupplyOrderNum,
				SupplyNum=SupplyOrderItemCur.SupplyNum,Qty=SupplyOrderItemCur.Qty,Price=SupplyOrderItemCur.Price,DateReceived=SupplyOrderItemCur.DateReceived };
			SupplyOrderItemCur.Qty=PIn.Int(textQty.Text);
			SupplyOrderItemCur.Price=PIn.Double(textPrice.Text);
			SupplyOrderItemCur.DateReceived=PIn.Date(textDateReceived.Text);
			if(SupplyCalls.IsOn()) {//MA-ROUTE-ACCT: with the order's total
				if(SetupListsL.TrySave(() => SupplyCalls.Area.SaveRow(SupplyOrderItemCur,supplyOrderItemOld,isNew:false),SupplyOrderItemCur,supplyOrderItemOld)) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			SupplyOrderItems.Update(SupplyOrderItemCur);//never new
			DialogResult=DialogResult.OK;
		}

	}
}