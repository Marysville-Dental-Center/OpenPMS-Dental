using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SetupLists;
using CodeBase;

namespace OpenPmsDental {
	public partial class FormEquipmentEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public Equipment EquipmentCur;
		public bool IsNew;
		///<summary>As loaded.</summary>
		private Equipment _equipmentOld;

		public FormEquipmentEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Equipment>(textDescription,nameof(Equipment.Description));
			_textLimits.Set<Equipment>(textSerialNumber,nameof(Equipment.SerialNumber));
			_textLimits.Set<Equipment>(textModelYear,nameof(Equipment.ModelYear));
			_textLimits.Set<Equipment>(textLocation,nameof(Equipment.Location));
			_textLimits.Set<Equipment>(textStatus,nameof(Equipment.Status));
			Lan.F(this);
		}

		private void FormEquipmentEdit_Load(object sender,EventArgs e) {
			_equipmentOld=SetupListRefusal.CopyOf(EquipmentCur);
			EquipmentCur=SetupListRefusal.CopyOf(EquipmentCur);//Cancel, and a serial number that is refused, leave the list's own object as it is stored
			textDateEntry.Text=EquipmentCur.DateEntry.ToShortDateString();
			textDescription.Text=EquipmentCur.Description;
			textSerialNumber.Text=EquipmentCur.SerialNumber;
			textModelYear.Text=EquipmentCur.ModelYear;
			if(EquipmentCur.DatePurchased.Year>1880) {
				textDatePurchased.Text=EquipmentCur.DatePurchased.ToShortDateString();
			}
			if(EquipmentCur.DateSold.Year>1880) {
				textDateSold.Text=EquipmentCur.DateSold.ToShortDateString();
			}
			if(EquipmentCur.PurchaseCost>0) {
				textPurchaseCost.Text=EquipmentCur.PurchaseCost.ToStringNetFx("f");
			}
			if(EquipmentCur.MarketValue>0) {
				textMarketValue.Text=EquipmentCur.MarketValue.ToStringNetFx("f");
			}
			textLocation.Text=EquipmentCur.Location;
			textStatus.Text=EquipmentCur.Status;
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(IsNew){
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.EquipmentDelete,EquipmentCur.DateEntry)) {
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete?")){
				return;
			}
			try{
				if(!SetupSaveL.TrySave(() => Equipments.Delete(EquipmentCur))) {
					return;
				}
			}
			catch(ApplicationException ex){
				MessageBox.Show(ex.Message);
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void butGenerate_Click(object sender,EventArgs e) {
			if(!TaskSideWindows.TryRead(this,() => EquipmentCur.SerialNumber=Equipments.GenerateSerialNum())) {
				return;
			}
			textSerialNumber.Text=EquipmentCur.SerialNumber;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(!textDatePurchased.IsValid()
				|| !textDateSold.IsValid()
				|| !textPurchaseCost.IsValid()
				|| !textMarketValue.IsValid())
			{
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			if(textDescription.Text==""){
				MsgBox.Show(this,"Please enter a description.");
				return;
			}
			if(textDatePurchased.Text=="") {
				MsgBox.Show(this,"Please enter date purchased.");
				return;
			}
			if(PIn.Date(textDatePurchased.Text) > DateTime.Today) {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Date is in the future.  Continue anyway?")) {
					return;
				}
			}
			EquipmentCur.Description=textDescription.Text;
			EquipmentCur.SerialNumber=textSerialNumber.Text;
			EquipmentCur.ModelYear=textModelYear.Text;
			EquipmentCur.DatePurchased=PIn.Date(textDatePurchased.Text);
			EquipmentCur.DateSold=PIn.Date(textDateSold.Text);
			EquipmentCur.PurchaseCost=PIn.Double(textPurchaseCost.Text);
			EquipmentCur.MarketValue=PIn.Double(textMarketValue.Text);
			EquipmentCur.Location=textLocation.Text;
			EquipmentCur.Status=textStatus.Text;
			bool isExisting=false;
			if(!string.IsNullOrEmpty(textSerialNumber.Text) && !TaskSideWindows.TryRead(this,() => isExisting=Equipments.HasExisting(EquipmentCur))) {
				return;
			}
			if(isExisting) {
				MsgBox.Show(this,"Serial number already in use.  Please enter another.");
				return;
			}
			bool isSaved=SetupSaveL.TrySave(() => {
				if(IsNew) {
					Equipments.Insert(EquipmentCur);
				}
				else {
					Equipments.Update(EquipmentCur,_equipmentOld);
				}
			},EquipmentCur,_equipmentOld);
			if(!isSaved) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}