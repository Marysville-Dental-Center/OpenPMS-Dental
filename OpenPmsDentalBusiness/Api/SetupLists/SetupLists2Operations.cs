// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, sections 4 and 5): the operations part 2 of the setup lists uses beside the plain rows' own.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	public static class SetupLists2Operations {
		///<summary>The server must list them all for the area to be served (Rows.ApiSetupLists.OperationIds).</summary>
		public static IReadOnlyList<string> OperationIds { get; }=new[] {
			ApiOperations.GetAutoCodeWhole,ApiOperations.SaveAutoCode,ApiOperations.DeleteAutoCode,ApiOperations.ResetAutoCodes,
			ApiOperations.GetProcButtonWhole,ApiOperations.SaveProcButton,ApiOperations.DeleteProcButton,ApiOperations.ReorderProcButtons,ApiOperations.ResetProcButtons,
			ApiOperations.GetRxDefWhole,ApiOperations.SaveRxDef,ApiOperations.DeleteRxDef,ApiOperations.MergeRxDefs,
			ApiOperations.GetMountDefWhole,ApiOperations.SaveMountDef,ApiOperations.DeleteMountDef,ApiOperations.ReorderMountDefs,
			ApiOperations.GetPatFieldDefWhole,ApiOperations.SavePatFieldDef,ApiOperations.DeletePatFieldDef,ApiOperations.ReorderPatFieldDefs,
			ApiOperations.MergePatFieldPickItems,
			ApiOperations.GetHL7DefWhole,ApiOperations.SaveHL7Def,ApiOperations.DeleteHL7Def,
			ApiOperations.SaveImagingDeviceSettings,ApiOperations.ReorderImagingDevices,
			ApiOperations.ReorderQuestionDefs,ApiOperations.ReorderSigButDefs,ApiOperations.ReorderSigElementDefs,ApiOperations.ReorderApptFieldDefs,
			ApiOperations.GetProgramWhole,ApiOperations.SaveProgramLink,ApiOperations.DeleteProgram,ApiOperations.EnsureProgramLinks,
			ApiOperations.SetProgramLinkHiddenClinics,ApiOperations.CopyProgramPropertiesToClinics,ApiOperations.RotateProgramLinkSecret,
			ApiOperations.SetProviderErxEnabled,ApiOperations.RunProgramLinksMaintenanceCheck,ApiOperations.RunSetupMaintenanceCheck,
			ApiOperations.UpdateProgramSettings,ApiOperations.UpdateUserProgramSetting,
			ApiOperations.GetScheduledProcess,ApiOperations.CreateScheduledProcess,ApiOperations.UpdateScheduledProcess,ApiOperations.DeleteScheduledProcess,
		}.Select(x => x.OperationId).ToArray();
	}
}
