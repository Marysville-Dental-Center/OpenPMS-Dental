// Workflow Setup's Settings with colours of the settings catalog (docs/specs/api-practice-settings.md, section 3.1), for SettingColorTests. Fictional data.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	public partial class WorkflowWindowGallery {
		///<summary>Workflow Setup on its Settings tab, the section that is drawn from the catalog.</summary>
		internal static FrameworkElement CreateColorsWindow(WorkflowHarness workflowHarness) {
			WorkflowWindowContext workflowWindowContext=CreateContext(workflowHarness,isSetup:true);
			workflowWindowContext.Part=WorkflowPart.Setup;
			workflowWindowContext.References=SeatDateCarriers();
			WorkflowLoader workflowLoader=workflowWindowContext.FuncCreateLoader();
			FrmWorkflow frmWorkflow=new FrmWorkflow(workflowWindowContext);
			WorkflowGalleryKit.RaiseLoad(frmWorkflow);
			frmWorkflow.SelectTab(WorkflowTab.Settings);
			WorkflowGalleryKit.LayOut(frmWorkflow);
			frmWorkflow.ShowSettings(workflowLoader.LoadSettings(null));
			frmWorkflow.ShowSection("Alert task");
			return frmWorkflow;
		}
	}
}
