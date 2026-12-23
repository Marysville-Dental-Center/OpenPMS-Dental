// MA-ROUTE-1 (docs/specs/api-setup-lists-1.md): what part 1 of the setup lists calls: every operation, for the check that the server serves them all, and
// the few that the generated client does not have yet, written here as the specification has them (940405e).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	public static class SetupListOperations {
		#region To be generated: tools/api-client/operations.txt and rows.txt do not name these yet
		public static ApiOperation SetInsPlanPreferences { get; }=new ApiOperation("setInsPlanPreferences","POST","/insplanpreferences/Set","1.0",needsToken:true,
			takesIdempotencyKey:true,requiresIfMatch:false,permission:"ProcCodeEdit,InsPlanEdit",typeRequest:typeof(JsonObject),typeResponse:null);
		public static ApiOperation GetComputer { get; }=new ApiOperation("getComputer","GET","/computers/{ComputerNum}","1.0",needsToken:true,
			takesIdempotencyKey:false,requiresIfMatch:false,permission:"",typeRequest:null,typeResponse:typeof(ApiComputer));

		///<summary>An auto note as a plain row. Its procedure codes (autonoteproccode) are not served: AutoNotes.SaveWithProcCodes.</summary>
		public static ApiRowTable TableAutoNote { get; }=new ApiRowTable(typeof(AutoNote),"autonote","/autonotes","AutoNoteNum",new[] {
				new ApiRowColumn("AutoNoteNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("AutoNoteName",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
				new ApiRowColumn("MainText",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
				new ApiRowColumn("Category",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			},
			get:new ApiOperation("getAutoNote","GET","/autonotes/{AutoNoteNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,permission:"",
				typeRequest:null,typeResponse:typeof(JsonObject)),
			create:ApiOperations.CreateAutoNote,update:ApiOperations.UpdateAutoNote,delete:ApiOperations.DeleteAutoNote);

		private static readonly ApiRowEnum _enumDrawingMode=new ApiRowEnum("DrawingMode",("DirectX",0),("Simple2D",1),("OpenGL",2));
		private static readonly ApiRowEnum _enumSearchMode=new ApiRowEnum("SearchMode",("Default",0),("UseSearchButton",1),("RefreshWhileTyping",2));
		private static readonly ApiRowEnum _enumPlatformOD=new ApiRowEnum("PlatformOD",("Undefined",-1),("Win32S",0),("Win32Windows",1),("Win32NT",2),("WinCE",3),("Unix",4),
			("MacOSX",6));
		private static readonly ApiRowEnum _enumYN=new ApiRowEnum("YN",("Unknown",0),("Yes",1),("No",2));
		private const ApiRowUse _usesBoth=ApiRowUse.Create|ApiRowUse.Update;

		///<summary>A workstation's settings as a plain row: an update sends the columns that changed, so two settings changed one after the other never undo
		///each other.</summary>
		public static ApiRowTable TableComputerPref { get; }=new ApiRowTable(typeof(ComputerPref),"computerpref","/computerprefs","ComputerPrefNum",new[] {
				new ApiRowColumn("ComputerPrefNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("ComputerName",ApiRowKind.Text,ApiRowUse.Create),
				new ApiRowColumn("GraphicsUseHardware",ApiRowKind.YesNo,_usesBoth),
				new ApiRowColumn("GraphicsSimple",ApiRowKind.Enum,_usesBoth,apiRowEnum:_enumDrawingMode),
				new ApiRowColumn("AtoZpath",ApiRowKind.Text,_usesBoth),
				new ApiRowColumn("TaskKeepListHidden",ApiRowKind.YesNo,_usesBoth),
				new ApiRowColumn("TaskDock",ApiRowKind.Whole,_usesBoth),
				new ApiRowColumn("TaskX",ApiRowKind.Whole,_usesBoth),
				new ApiRowColumn("TaskY",ApiRowKind.Whole,_usesBoth),
				new ApiRowColumn("DirectXFormat",ApiRowKind.Text,_usesBoth),
				new ApiRowColumn("ScanDocSelectSource",ApiRowKind.YesNo,_usesBoth),
				new ApiRowColumn("ScanDocShowOptions",ApiRowKind.YesNo,_usesBoth),
				new ApiRowColumn("ScanDocDuplex",ApiRowKind.YesNo,_usesBoth),
				new ApiRowColumn("ScanDocGrayscale",ApiRowKind.YesNo,_usesBoth),
				new ApiRowColumn("ScanDocResolution",ApiRowKind.Whole,_usesBoth),
				new ApiRowColumn("ScanDocQuality",ApiRowKind.Whole,_usesBoth),
				new ApiRowColumn("ClinicNum",ApiRowKind.Key,_usesBoth,isNullable:true),
				new ApiRowColumn("ApptViewNum",ApiRowKind.Key,_usesBoth,isNullable:true),
				new ApiRowColumn("PatSelectSearchMode",ApiRowKind.Enum,_usesBoth,apiRowEnum:_enumSearchMode),
				new ApiRowColumn("NoShowLanguage",ApiRowKind.YesNo,_usesBoth),
				new ApiRowColumn("NoShowDecimal",ApiRowKind.YesNo,_usesBoth),
				new ApiRowColumn("ComputerOS",ApiRowKind.Enum,_usesBoth,apiRowEnum:_enumPlatformOD),
				new ApiRowColumn("GraphicsUseDirectX11",ApiRowKind.Enum,_usesBoth,apiRowEnum:_enumYN),
				new ApiRowColumn("Zoom",ApiRowKind.Whole,_usesBoth),
				new ApiRowColumn("VideoRectangle",ApiRowKind.Text,_usesBoth),
				new ApiRowColumn("CreditCardTerminalId",ApiRowKind.Text,_usesBoth),
			},
			get:ApiOperations.GetComputerPref,create:ApiOperations.CreateComputerPref,update:ApiOperations.UpdateComputerPref);
		#endregion To be generated

		///<summary>The adapter for a table described above, in the session every setup list uses.</summary>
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
			ApiOperations.ImportAutoNotes,ApiOperations.ReorderCerts,SetInsPlanPreferences,
			//Lists saved whole
			ApiOperations.GetAllQuickPasteNotes,ApiOperations.SetQuickPasteNotes,ApiOperations.GetAllFieldDefLinks,ApiOperations.ReplaceFieldDefLinks,
			ApiOperations.GetDisplayFieldsOfCategory,ApiOperations.SetDisplayFields,ApiOperations.GetAllDisplayReports,ApiOperations.SetDisplayReports,
			ApiOperations.GetDashboardGroup,ApiOperations.SetDashboardGroup,
			ApiOperations.AddRequiredFields,ApiOperations.RemoveRequiredFields,ApiOperations.GetRequiredFieldConditions,ApiOperations.SetRequiredFieldConditions,
			//Definitions
			ApiOperations.GetDefinition,ApiOperations.CreateDefinition,ApiOperations.UpdateDefinition,ApiOperations.DeleteDefinition,ApiOperations.HideDefinition,
			ApiOperations.SetDefinitionOrder,ApiOperations.MergeDefinitions,ApiOperations.SetDefLinks,
			//Workstations and languages
			GetComputer,ApiOperations.DeleteComputer,ApiOperations.RecordComputerHeartbeat,ApiOperations.ClearComputerHeartbeats,
			ApiOperations.SimplifyComputerGraphics,ApiOperations.ResetComputerZoom,ApiOperations.SetPrinter,ApiOperations.UseSimplePrinterSetup,
			ApiOperations.CreateLanguages,ApiOperations.DeleteLanguages,ApiOperations.SetLanguagePat,
		}.Concat(TableAutoNote.GetOperations()).Concat(TableComputerPref.GetOperations()).Select(x => x.OperationId).ToArray();
	}
}
