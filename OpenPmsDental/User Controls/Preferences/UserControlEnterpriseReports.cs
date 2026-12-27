using System;
using System.Windows.Forms;

namespace OpenPmsDental {
	///<summary>SETTINGS-PLACES: the reporting server is set in Setup > Manage > Reports; this page has the line that opens it.</summary>
	public partial class UserControlEnterpriseReports:UserControl {
		///<summary>A window that other pages show settings of was opened from here (FormPreferences.FillSynced).</summary>
		public event EventHandler SyncChanged;

		public UserControlEnterpriseReports() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
		}

		private void butReports_Click(object sender,EventArgs e) {
			SettingsWindowL.ShowReportServer();
			SyncChanged?.Invoke(this,new EventArgs());
		}
	}
}
