// API-READS, piece RD-8 (docs/port-notes/READS-REPORTS.md): what the report windows share when a report is read through the OpenPMS API: the progress with its Cancel, and what is said when it fails.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ReportsArea;

namespace OpenPmsDental {
	public static class ReportRunL {
		///<summary>Shows the progress until the report is there. Null when the user cancelled, or when it failed: the user was told why.</summary>
		public static ReportAnswer? Run(string report,ReportRunRequest reportRunRequest) {
			return Read(report,cancellationToken => new ReportRuns().Run(report,reportRunRequest,cancellationToken,ShowProgress));
		}

		///<summary>The same for a list with an operation of its own (ReportLists).</summary>
		public static T? Read<T>(string report,Func<CancellationToken,T> funcRead) where T:class {
			T? answer=null;
			ApiException? apiException=null;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=new ReportProgress { Step=ReportProgressStep.Reading }.GetText();
			progressWin.ActionMain=() => {
				try {
					answer=funcRead(progressWin.CancellationToken);
				}
				catch(ApiException ex) {//caught here: ProgressWin throws the inner exception in its place
					apiException=ex;
				}
			};
			progressWin.ShowDialog();
			if(progressWin.IsCancelled) {
				return null;
			}
			if(apiException!=null) {
				Tell(report,apiException);
				return null;
			}
			return answer;
		}

		///<summary>A report's own choices, by the names of its definition. One that is null is left out: the report has its default then.</summary>
		public static JsonElement ToOptions(params (string name,object? value)[] arrayOptions) {
			return JsonSerializer.SerializeToElement(arrayOptions.Where(x => x.value!=null).ToDictionary(x => x.name,x => x.value));
		}

		///<summary>For an answer that a window cannot use, too: what makes a page of it throws ApiException.</summary>
		public static void Tell(string report,ApiException apiException) {
			ApiLog.Write("The report "+report+" failed: "+apiException.ToLogLine());
			MsgBox.Show(apiException.Message);
		}

		///<summary>The line of the Audit Trail for a report that the menu opened. None for one that is read through the API: the service writes it with the run. The two that have an operation of their own
		///come here only when the service was not told with the window's first question (ReportOpenings).</summary>
		public static void LogOpened(string internalName,string logText) {
			if(!ReportRuns.IsByApi(internalName)) {
				ReportOpenings.Enter(EnumPermType.Reports,logText);
			}
		}

		private static void ShowProgress(ReportProgress reportProgress) {
			ProgressBarHelper progressBarHelper=new ProgressBarHelper(reportProgress.GetText());
			if(reportProgress.Total>0) {
				progressBarHelper.BlockValue=reportProgress.Done;
				progressBarHelper.BlockMax=reportProgress.Total;
				progressBarHelper.ProgressStyle=ProgBarStyle.Blocks;
			}
			ODEvent.Fire(ODEventType.ProgressBar,progressBarHelper);
		}
	}
}
