using System;
using System.Collections.Generic;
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
	///<summary></summary>
	public partial class FrmSupplyNeededEdit:FrmODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public SupplyNeeded SupplyNeededCur;
		///<summary>As the window read it, for its save.</summary>
		private SupplyNeeded _supplyNeededOld;

		public FrmSupplyNeededEdit() {
			InitializeComponent();
			_textLimits.Set<SupplyNeeded>(textDescription,nameof(SupplyNeeded.Description));
			KeyDown+=Frm_KeyDown;
			Load+=FrmSupplyNeededEdit_Load;
			PreviewKeyDown+=FrmSupplyNeededEdit_PreviewKeyDown;
		}

		private void FrmSupplyNeededEdit_Load(object sender,EventArgs e) {
			Lang.F(this);
			_supplyNeededOld=SetupListsL.Copy(SupplyNeededCur);
			textVDate.Text=SupplyNeededCur.DateAdded.ToShortDateString();
			textDescription.Text=SupplyNeededCur.Description;
		}

		private void Frm_KeyDown(object sender,KeyEventArgs e) {
			if(e.Key==Key.Enter) {
				butSave_Click(this,new EventArgs());
			}
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(SupplyNeededCur.IsNew){
				IsDialogOK=false;
				return;
			}
			if(!SetupListsL.TrySave(() => SupplyNeededs.DeleteObject(SupplyNeededCur))) {
				return;
			}
			IsDialogOK=true;
		}

		private void FrmSupplyNeededEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butsave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(!textVDate.IsValid()){
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			SupplyNeededCur.DateAdded=PIn.Date(textVDate.Text);
			SupplyNeededCur.Description=textDescription.Text;
			if(SupplyNeededCur.IsNew) {
				if(!SetupListsL.TrySave(() => SupplyNeededs.Insert(SupplyNeededCur))) {
					return;
				}
			}
			else {
				if(!SetupListsL.TrySave(() => ChangedElsewhereL.Save(null,() => SupplyNeededs.Update(SupplyNeededCur,_supplyNeededOld)),SupplyNeededCur,_supplyNeededOld)) {
					return;
				}
			}
			IsDialogOK=true;
		}

	}
}