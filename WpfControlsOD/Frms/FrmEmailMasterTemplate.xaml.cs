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
	public partial class FrmEmailMasterTemplate:FrmODBase {
		///<summary>MA-ROUTE-PREFS: the settings as this window showed them.</summary>
		private readonly PrefsShown _prefsShown=new PrefsShown();

		public FrmEmailMasterTemplate() {
			InitializeComponent();
			Load+=FrmEmailMasterTemplate_Load;
			PreviewKeyDown+=FrmEmailMasterTemplate_PreviewKeyDown;
		}

		private void FrmEmailMasterTemplate_Load(object sender,EventArgs e) {
			Lang.F(this);
			textMaster.Text=PrefC.GetString(PrefName.EmailMasterTemplate);
		}

		private void FrmEmailMasterTemplate_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(!PrefsL.TrySave(_prefsShown,() => {//MA-ROUTE-PREFS
				if(Prefs.UpdateString(PrefName.EmailMasterTemplate,textMaster.Text)) {
					DataValid.SetInvalid(InvalidType.Prefs);
				}
			})) {
				return;
			}
			IsDialogOK=true;
		}

	}
}