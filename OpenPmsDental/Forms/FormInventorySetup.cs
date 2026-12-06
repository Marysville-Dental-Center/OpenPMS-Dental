// Inventory tracking (docs/specs/inventory-tracking.md): turning tracking on or off, and the lead days of the expiring alert.
// UI-ORG-1 (docs/specs/ui-organization.md #20 and #21, U2; owner, 2026-12-02): opened from Setup > Manage > Inventory, its setup home, and from Supply
// Inventory's Inventory > Setup as the daily window's shortcut; Default Materials opens the procedure codes' default materials from here as well.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	///<summary>Setup > Manage > Inventory, and Supply Inventory's Inventory > Setup. Needs Setup.</summary>
	public partial class FormInventorySetup:FormODBase {
		public FormInventorySetup() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormInventorySetup_Load(object sender,EventArgs e) {
			checkEnabled.Checked=InventoryTracking.IsEnabled();
			textExpiryDays.Text=InventoryTracking.GetExpiryAlertDays().ToString();
		}

		///<summary>The default materials of procedure codes (Setup, as Supply Inventory's Inventory > Default Materials of Procedure Codes).</summary>
		private void butDefaultMaterials_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormSupplyProcCodes formSupplyProcCodes=new FormSupplyProcCodes();
			formSupplyProcCodes.ShowDialog();
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(!textExpiryDays.IsValid()) {
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			bool wasEnabled=InventoryTracking.IsEnabled();
			int countGroupsGranted;
			try {
				countGroupsGranted=InventoryTracking.SaveSettings(checkEnabled.Checked,PIn.Int(textExpiryDays.Text));
			}
			catch(Exception ex) {
				MessageBox.Show(this,ex.Message);
				return;
			}
			//The settings' security-log entry and preference signal are written by ForkSettings.Save; the grant and the alert links need these.
			Cache.Refresh(InvalidType.Prefs,InvalidType.Security,InvalidType.AlertCategoryLinks);
			DataValid.SetInvalid(InvalidType.Security,InvalidType.AlertCategoryLinks);
			if(countGroupsGranted>0) {
				MessageBox.Show(this,Lan.g(this,"Inventory Adjust (stock counts and adjustments) was granted to the user groups with Supplier Edit")+": "
					+countGroupsGranted);
			}
			if(wasEnabled && !checkEnabled.Checked) {
				InventoryTracking.DeleteAllAlerts();
			}
			else if(checkEnabled.Checked) {
				InventoryTracking.RefreshAllAlerts();
			}
			DialogResult=DialogResult.OK;
		}
	}
}
