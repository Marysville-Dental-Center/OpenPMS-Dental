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
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental {
	/// <summary></summary>
	public partial class FrmInsFilingCodeSubtypeEdit:FrmODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary>Null once it was deleted here.</summary>
		public InsFilingCodeSubtype InsFilingCodeSubtypeCur {
			get {
				return _insFilingCodeSubtype;
			}
			set {
				_insFilingCodeSubtype=value;
				_insFilingCodeSubtypeOld=value==null ? null : SetupListsL.Copy(value);
			}
		}
		private InsFilingCodeSubtype _insFilingCodeSubtype;
		///<summary>As the window got it, for its save.</summary>
		private InsFilingCodeSubtype _insFilingCodeSubtypeOld;

		///<summary></summary>
		public FrmInsFilingCodeSubtypeEdit()
		{
			InitializeComponent();
			_textLimits.Set<InsFilingCodeSubtype>(textDescription,nameof(InsFilingCodeSubtype.Descript));
			Load+=FrmInsFilingCodeSubtypeEdit_Load;
			PreviewKeyDown+=FrmInsFilingcodeSubtypeEdit_PreviewKeyDown;
		}

		private void FrmInsFilingCodeSubtypeEdit_Load(object sender,EventArgs e) {
			Lang.F(this);
			textDescription.Text=InsFilingCodeSubtypeCur.Descript;
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			if(InsFilingCodeSubtypeCur.IsNew){
				IsDialogOK=false;
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete?")) {
				return;
			}
			try{
				DeleteSubtype();
				IsDialogOK=true;
			}
			catch(Exception ex){
				MessageBox.Show(InsuranceCalls.GetUserText(ex));
			}
		}

		public void DeleteSubtype() {
			InsFilingCodeSubtypes.Delete(InsFilingCodeSubtypeCur.InsFilingCodeSubtypeNum);
			InsFilingCodeSubtypeCur=null;
		}

		///<summary>Stores what was changed in the window. There is nothing to store of a subtype that was deleted: the OpenPMS API answers that it is not found.</summary>
		public void UpdateSubtype() {
			if(InsFilingCodeSubtypeCur==null) {
				return;
			}
			InsFilingCodeSubtypes.Update(InsFilingCodeSubtypeCur,_insFilingCodeSubtypeOld);
		}

		private void FrmInsFilingcodeSubtypeEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(this.textDescription.Text==""){
				MessageBox.Show(Lans.g(this,"Please enter a description."));
				return;
			}
			InsFilingCodeSubtypeCur.Descript=textDescription.Text;
			if(!InsFilingCodeSubtypeCur.IsNew) {//a new one is stored by Edit Filing Code, which may have to store the code first
				try {
					if(!ChangedElsewhereL.TrySave(null,UpdateSubtype)) {
						return;
					}
				}
				catch(Exception ex) {
					MessageBox.Show(InsuranceCalls.GetUserText(ex));
					return;
				}
			}
			IsDialogOK=true;
		}

	}
}