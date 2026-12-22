// BUGS-APPTS (docs/specs/api-appointments.md, section 9, bug 1): what Edit Appointment asks for before it saves anything.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
namespace OpenPmsDentalBusiness {
	///<summary>Pure rules of Edit Appointment's save, no database.</summary>
	public static class ApptEditRules {
		///<summary>True if the appointment may not be saved without a procedure (preference ApptsRequireProc). isClosing: the save that closes the
		///window; the saves of a new appointment that keep it open (a button that needs its key) ask less.</summary>
		public static bool IsProcMissing(bool isProcRequired,bool isNew,int countAttachedAtStart,int countSelected,ApptStatus aptStatusOpened,
			ApptStatus aptStatusNew,bool isClosing)
		{
			if(!isProcRequired || countSelected>0) {
				return false;
			}
			if(aptStatusOpened==ApptStatus.PtNote || aptStatusOpened==ApptStatus.PtNoteCompleted) {
				return false;
			}
			if(isNew || countAttachedAtStart>0) {
				return true;
			}
			return isClosing && (aptStatusNew==ApptStatus.Scheduled || aptStatusNew==ApptStatus.Planned);
		}

		///<summary>True if the frequency question belongs to this save: the one that closes the window, for an appointment that will be on the
		///schedule.</summary>
		public static bool IsFrequencyChecked(bool isCheckingFrequencies,ApptStatus aptStatusNew,bool isClosing) {
			return isCheckingFrequencies && isClosing && aptStatusNew==ApptStatus.Scheduled;
		}
	}
}
