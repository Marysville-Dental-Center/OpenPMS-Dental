// API-READS, piece RD-8 (docs/port-notes/READS-REPORTS.md, "The lines of the Audit Trail"): the two reports that have an operation of their own, and so no line from runReport. The API enters their opening
// with the window's first question, when it has the feature; else the program writes its line, while it has a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness.Api.ClaimsArea;

namespace OpenPmsDentalBusiness.Api.ReportsArea {
	///<summary>Referred Procedure Tracking (listProceduresReferred) and ERAs Automatically Processed (getEraAutoProcessedReport).</summary>
	public static class ReportOpenings {
		///<summary>The parameter of the first question. An API without the feature answers it with 400.</summary>
		public const string Parameter="Opened";
		public const string ResourcePath="/procedurelogs";
		///<summary>Stands for both operations.</summary>
		public const string Feature="OpenedReports";

		///<summary>Tests only: decides IsServed instead of the capabilities.</summary>
		public static Func<bool>? FuncIsServedOverride { get; set; }
		///<summary>Tests only.</summary>
		public static Func<bool>? FuncHasDatabaseOverride { get; set; }

		///<summary>Whether the API is told with the window's first question: the list is read through it here, and it has the feature. The window then writes no line. Asks nothing and does not throw.</summary>
		public static bool IsTold(ApiOperation apiOperation) {
			bool isReadByApi;
			if(apiOperation==ApiOperations.ListProceduresReferred) {
				isReadByApi=ReportLists.IsByApi("ReferredProcTracking");
			}
			else if(apiOperation==ApiOperations.GetEraAutoProcessedReport) {
				isReadByApi=InsurancePaymentReads.IsOn();
			}
			else {
				throw new ArgumentException(apiOperation.OperationId+" is neither of the two.",nameof(apiOperation));
			}
			return isReadByApi && (FuncIsServedOverride?.Invoke()??IsServed(ApiConnection.GetCapabilities()));
		}

		public static bool IsServed(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,Feature);
		}

		///<summary>The program's own line, when the API was not told. Without a database there is no way to write it: this computer's log says so, and the report goes on.</summary>
		public static void Enter(EnumPermType permType,string logText) {
			if(FuncHasDatabaseOverride?.Invoke()??(DataConnectionBase.DataConnection.HasDatabaseConnection || RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT)) {
				SecurityLogs.MakeLogEntry(permType,0,logText);
				return;
			}
			//Not the text: the last lines of this log go into the copy of a crash report, and the text may name what a user made.
			ApiLog.Write("Audit Trail: no line for "+permType+": this OpenPMS API does not enter it ("+Feature+"), and there is no database.");
		}
	}
}
