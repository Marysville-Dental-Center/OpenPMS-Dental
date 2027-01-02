// MA-ROUTE-1 (docs/specs/api-setup-lists-1.md): what part 1 of the setup lists calls: every operation, for the check that the server serves them all.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	public static class SetupListOperations {
		///<summary>The adapter for a plain table, in the session every setup list uses.</summary>
		public static ApiRowAdapter<T> GetAdapter<T>(ApiRowTable apiRowTable) where T:TableBase {
			return new ApiRowAdapter<T>(apiRowTable,SetupListCalls.GetSession);
		}

		///<summary>What part 1 calls beside its plain tables (Rows.ApiSetupLists.TypesRouted).</summary>
		public static IReadOnlyList<string> OperationIds => new[] {
			//Records with their rows
			ApiOperations.GetLetterMergeWhole,ApiOperations.SaveLetterMerge,ApiOperations.DeleteLetterMerge,
			ApiOperations.GetPharmacyWhole,ApiOperations.SavePharmacy,ApiOperations.DeletePharmacy,
			ApiRowTables.Get(typeof(PharmClinic)).Create!,//a prescription's
			ApiOperations.GetAutomationWhole,ApiOperations.SaveAutomation,ApiOperations.DeleteAutomation,
			ApiOperations.GetChartViewWhole,ApiOperations.SaveChartView,ApiOperations.DeleteChartView,ApiOperations.SetChartViewOrder,
			ApiOperations.ImportAutoNotes,ApiOperations.ReorderCerts,ApiOperations.SetInsPlanPreferences,ApiOperations.GetHL7Msg,ApiOperations.SetHL7MsgNote,
			//Lists saved whole
			ApiOperations.GetAllQuickPasteNotes,ApiOperations.SetQuickPasteNotes,ApiOperations.GetAllFieldDefLinks,ApiOperations.ReplaceFieldDefLinks,
			ApiOperations.GetDisplayFieldsOfCategory,ApiOperations.SetDisplayFields,ApiOperations.GetAllDisplayReports,ApiOperations.SetDisplayReports,
			ApiOperations.GetDashboardGroup,ApiOperations.SetDashboardGroup,
			ApiOperations.AddRequiredFields,ApiOperations.RemoveRequiredFields,ApiOperations.GetRequiredFieldConditions,ApiOperations.SetRequiredFieldConditions,
			//Definitions
			ApiOperations.GetDefinition,ApiOperations.CreateDefinition,ApiOperations.UpdateDefinition,ApiOperations.DeleteDefinition,ApiOperations.HideDefinition,
			ApiOperations.SetDefinitionOrder,ApiOperations.MergeDefinitions,ApiOperations.SetDefLinks,
			//Appointment fields: the whole list is never saved, so the table's operations are named one by one
			ApiRowTables.Get<ApptFieldDef>().Get!,ApiRowTables.Get<ApptFieldDef>().Create!,ApiRowTables.Get<ApptFieldDef>().Update!,ApiRowTables.Get<ApptFieldDef>().Delete!,
			//Workstations and languages
			ApiOperations.GetComputer,ApiOperations.DeleteComputer,ApiOperations.RecordComputerHeartbeat,ApiOperations.ClearComputerHeartbeats,
			ApiOperations.SimplifyComputerGraphics,ApiOperations.ResetComputerZoom,ApiOperations.SetPrinter,ApiOperations.UseSimplePrinterSetup,
			ApiOperations.CreateLanguages,ApiOperations.DeleteLanguages,ApiOperations.SetLanguagePat,
		}.Concat(ApiRowTables.Get(typeof(AutoNote)).GetOperations()).Concat(ApiRowTables.Get(typeof(ComputerPref)).GetOperations()).Select(x => x.OperationId).ToArray();
	}
}
