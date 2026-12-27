using System;
using System.Windows.Forms;

namespace OpenPmsDental {
	///<summary>SETTINGS-PLACES: the enterprise features of the Family module are turned on in Setup > Advanced Setup > Show Features; this page has the line that opens it.</summary>
	public partial class UserControlEnterpriseFamily:UserControl {
		///<summary>A window that other pages show settings of was opened from here (FormPreferences.FillSynced).</summary>
		public event EventHandler SyncChanged;

		public UserControlEnterpriseFamily() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
		}

		private void butShowFeatures_Click(object sender,EventArgs e) {
			SettingsWindowL.ShowFeatures();
			SyncChanged?.Invoke(this,new EventArgs());
		}
	}
}
