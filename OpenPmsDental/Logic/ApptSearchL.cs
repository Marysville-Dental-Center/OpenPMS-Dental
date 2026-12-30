// READS-APPT (docs/port-notes/READS-APPT.md, part 7 e): the search for an opening through the OpenPMS API, for Advanced Appointment Search and the search beside the schedule.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;

namespace OpenPmsDental {
	internal static class ApptSearchL {
		///<summary>Searches in the background, under a window that says so and has Cancel. What was found until then is returned, also after Cancel, and also when there was no answer any more, which is said.</summary>
		public static List<ScheduleOpening> Search(Form? owner,AppointmentOpeningFinder appointmentOpeningFinder) {
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			CancellationToken cancellationToken=cancellationTokenSource.Token;
			string? error=null;
			ProgressWin progressWin=new ProgressWin { StartingMessage=Lan.g("FormApptSearchAdvanced","Searching for openings...") };
			progressWin.ActionCancel=cancellationTokenSource.Cancel;
			progressWin.ActionMain=() => {
				try {
					appointmentOpeningFinder.Run(cancellationToken);
				}
				catch(ApiException ex) {
					error=ex.Message;
				}
			};
			progressWin.ShowDialog();
			if(error!=null && !progressWin.IsCancelled) {
				MessageBox.Show(owner,error);
			}
			return appointmentOpeningFinder.GetFound();
		}
	}
}
