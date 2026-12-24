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
using OpenPmsDentalBusiness.Api.PreferencesArea;

namespace OpenPmsDental {
	///<summary></summary>
	public partial class FrmSheetSetup:FrmODBase {
		///<summary>MA-ROUTE-PREFS: the settings as this window showed them.</summary>
		private readonly PrefsShown _prefsShown=new PrefsShown();

		private bool _isChanged;

		public FrmSheetSetup() {
			InitializeComponent();
			Load+=FrmSheetSetup_Load;
			PreviewKeyDown+=FrmSheetSetup_PreviewKeyDown;
		}

		private void FrmSheetSetup_Load(object sender,EventArgs e) {
			Lang.F(this);
			checkPatientFormsShowConsent.Checked=PrefC.GetBool(PrefName.PatientFormsShowConsent);
		}

		private void FrmSheetSetup_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
		}
		
		private void butSave_Click(object sender,EventArgs e) {
			if(!PrefsL.TrySave(_prefsShown,() => {//MA-ROUTE-PREFS
				if(Prefs.UpdateBool(PrefName.PatientFormsShowConsent,(bool)checkPatientFormsShowConsent.Checked)) {
					_isChanged=true;
				}
			})) {
				return;
			}
			if(_isChanged) {
				DataValid.SetInvalid(InvalidType.Prefs);
			}
			IsDialogOK=true;
		}

	}
}