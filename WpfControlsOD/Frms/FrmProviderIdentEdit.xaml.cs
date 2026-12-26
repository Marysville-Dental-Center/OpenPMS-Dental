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
	public partial class FrmProviderIdentEdit : FrmODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary>Set this field externally before using this window.</summary>
		public ProviderIdent ProviderIdentCur;
		///<summary></summary>
		public bool IsNew;
		///<summary>MA-ROUTE-SECURITY: Save only puts the values into ProviderIdentCur; the caller saves it with the provider.</summary>
		public bool IsKeptByCaller;

		///<summary></summary>
		public FrmProviderIdentEdit()
		{
			InitializeComponent();
			_textLimits.Set<ProviderIdent>(textPayorID,nameof(ProviderIdent.PayorID));
			_textLimits.Set<ProviderIdent>(textIDNumber,nameof(ProviderIdent.IDNumber));
			Load+=FrmProviderIdentEdit_Load;
			PreviewKeyDown+=FrmProviderIdentEdit_PreviewKeyDown;
		}

		private void FrmProviderIdentEdit_Load(object sender,EventArgs e) {
			Lang.F(this);
			textPayorID.Text=ProviderIdentCur.PayorID;
			listType.Items.AddEnums<ProviderSupplementalID>();
			listType.SetSelectedEnum(ProviderIdentCur.SuppIDType);
			textIDNumber.Text=ProviderIdentCur.IDNumber;
		}

		private void FrmProviderIdentEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			ProviderIdentCur.PayorID=textPayorID.Text;
			ProviderIdentCur.SuppIDType=listType.GetSelected<ProviderSupplementalID>();
			ProviderIdentCur.IDNumber=textIDNumber.Text;
			if(IsKeptByCaller) {
				IsDialogOK=true;
				return;
			}
			if(IsNew){
				ProviderIdents.Insert(ProviderIdentCur);
			}
			else{
				ProviderIdents.Update(ProviderIdentCur);
			}
			IsDialogOK=true;
		}

	}
}