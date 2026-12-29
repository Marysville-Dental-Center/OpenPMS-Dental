// The one place that enters under Printing in the audit trail that something was printed (docs/port-notes/PRINT-LOG.md): in the database, or through the OpenPMS API
// (logPrinting) when the audit trail goes through it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SecurityArea;

namespace OpenPmsDentalBusiness {
	public static class PrintLog {
		///<summary>Once for each print, as soon as the printer is chosen; several copies are one print. Null: nothing is entered. Through the API the line is sent in the
		///background, so that printing waits for nothing.</summary>
		public static void Write(PrintedItem? printedItem) {
			if(printedItem==null) {
				return;
			}
			if(!AuditTrails.IsOpeningRecordedByApi()) {
				SecurityLogs.MakeLogEntry(EnumPermType.Printing,printedItem.PatNum,printedItem.GetWords());
				return;
			}
			JsonObject? jsonObjectBody;
			try {
				jsonObjectBody=printedItem.ToBody();
			}
			catch(InvalidOperationException ex) {//a caller's fault: the pages are printed all the same
				ApiLog.Write("PRINT-LOG: a print could not be entered in the audit trail: "+ex.Message);
				return;
			}
			if(jsonObjectBody!=null) {
				ApiConnection.PrintLogs.Enqueue(jsonObjectBody);
			}
		}
	}
}
