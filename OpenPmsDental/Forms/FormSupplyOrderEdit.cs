using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SuppliesArea;
using System.Linq;

namespace OpenPmsDental {
	public partial class FormSupplyOrderEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		private SupplyOrder _supplyOrderOld;
		public SupplyOrder SupplyOrderCur;
		public List<Supplier> ListSuppliersAll;

		///<Summary>This form is only used to edit existing supplyOrders, not to add new ones.</Summary>
		public FormSupplyOrderEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<SupplyOrder>(textNote,nameof(SupplyOrder.Note));
			Lan.F(this);
		}

		private void FormSupplyOrderEdit_Load(object sender,EventArgs e) {
			_supplyOrderOld=SupplyOrderCur.Copy();
			SupplyOrderCur=SupplyOrderCur.Copy();//Cancel, and a save that is refused, leave the list's own object as it is stored
			textSupplier.Text=Suppliers.GetName(ListSuppliersAll,SupplyOrderCur.SupplierNum);
			if(SupplyOrderCur.DatePlaced.Year>2200){
				textDatePlaced.Text=DateTime.Today.ToShortDateString();
				SupplyOrderCur.UserNum=Security.CurUser.UserNum;
			}
			else{
				textDatePlaced.Text=SupplyOrderCur.DatePlaced.ToShortDateString();
			}
			textAmountTotal.Text=SupplyOrderCur.AmountTotal.ToStringNetFx("n");
			textShippingCharge.Text=SupplyOrderCur.ShippingCharge.ToStringNetFx("n");
			if(SupplyOrderCur.DateReceived.Year > 1880) {
				textDateReceived.Text=SupplyOrderCur.DateReceived.ToShortDateString();
			}
			textNote.Text=SupplyOrderCur.Note;
			comboUser.Items.AddNone<Userod>();
			comboUser.Items.AddList(Userods.GetUsers().FindAll(x => !x.IsHidden),x=>x.UserName);//the abbr parameter is usually skipped. <T> is inferred.
			comboUser.SetSelectedKey<Userod>(SupplyOrderCur.UserNum,x=>x.UserNum,x=>Userods.GetName(x)); 
		}
				
		private void butToday_Click(object sender,EventArgs e) {
			textDateReceived.Text=DateTime.Today.ToShortDateString();
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete entire order?")){
				return;
			}
			if(SupplyCalls.IsOn()) {//MA-ROUTE-ACCT: with its items and its line in the log
				if(SetupListsL.TrySave(() => SupplyOrders.DeleteObject(SupplyOrderCur))) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			String supplierName=Suppliers.GetName(ListSuppliersAll,SupplyOrderCur.SupplierNum);
			SecurityLogs.MakeLogEntry(EnumPermType.SupplyPurchases,patNum:0,"Order Deleted - Supplier: "+supplierName);
			SupplyOrders.DeleteObject(SupplyOrderCur);
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(!textDatePlaced.IsValid()
				|| !textAmountTotal.IsValid()
				|| !textShippingCharge.IsValid()
				|| !textDateReceived.IsValid())
			{
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			if(textDatePlaced.Text==""){
				SupplyOrderCur.DatePlaced=new DateTime(2300,1,1);
				SupplyOrderCur.UserNum=0;//even if they had set a user, set it back because the order hasn't been placed. 
			}
			else{
				SupplyOrderCur.DatePlaced=PIn.Date(textDatePlaced.Text);
				SupplyOrderCur.UserNum=comboUser.GetSelectedKey<Userod>(x=>x.UserNum);
			}
			SupplyOrderCur.AmountTotal=PIn.Double(textAmountTotal.Text);
			SupplyOrderCur.Note=textNote.Text;
			SupplyOrderCur.ShippingCharge=PIn.Double(textShippingCharge.Text);
			SupplyOrderCur.DateReceived=PIn.Date(textDateReceived.Text);
			if(!SupplyCalls.IsOn() && _supplyOrderOld.IsPending() && !SupplyOrderCur.IsPending()) {//the API logs it with the save
				String supplierName=Suppliers.GetName(ListSuppliersAll,SupplyOrderCur.SupplierNum);
				SecurityLogs.MakeLogEntry(
					EnumPermType.SupplyPurchases,
					patNum:0,
					"Order Placed - Date Placed: "+SupplyOrderCur.DatePlaced.ToShortDateString()+", Amount: $"+SupplyOrderCur.AmountTotal.ToStringNetFx()+", Shipping: $"+SupplyOrderCur.ShippingCharge.ToStringNetFx()+", Supplier: "+supplierName
				);
			}
			bool isMarkingItems=false;
			if(_supplyOrderOld.DateReceived.Year<1880 && !textDateReceived.Text.IsNullOrEmpty()) {
				//check to see if any supply order items need to be marked received
				List<SupplyOrderItem> listSupplyOrderItems=null;
				if(!TaskSideWindows.TryRead(this,() => listSupplyOrderItems=SupplyOrderItems.GetSupplyItemsForOrder(SupplyOrderCur.SupplyOrderNum))) {
					return;
				}
				if(listSupplyOrderItems.Exists(x => x.DateReceived.Year<1880)) {
					if(MsgBox.Show(this,MsgBoxButtons.YesNo,"There are some items not marked as received with this order. Mark them received?")){
						isMarkingItems=true;
						for(int i=0;i<listSupplyOrderItems.Count && !SupplyCalls.IsOn();i++) {//MA-ROUTE-ACCT: else with the order
							if(listSupplyOrderItems[i].DateReceived.Year<1880) {
								listSupplyOrderItems[i].DateReceived=PIn.Date(textDateReceived.Text);
								SupplyOrderItems.Update(listSupplyOrderItems[i]);
							}
						}
					}
				}
			}
			if(SupplyCalls.IsOn()) {//MA-ROUTE-ACCT
				if(SetupListsL.TrySave(() => SupplySaves.UpdateOrder(SupplyOrderCur,_supplyOrderOld,isMarkingItems))) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			SupplyOrders.Update(SupplyOrderCur);//never new
			DialogResult=DialogResult.OK;
		}

	}
}