// BUGS-APPTS (docs/port-notes/BUGS-APPTS.md): what Edit Appointment asks for before it saves. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace M2APPTTests {
	[TestClass]
	public class ApptEditRulesTests {
		private static bool IsMissing(ApptStatus aptStatusOpened,ApptStatus aptStatusNew,bool isClosing,bool isNew=false,int countStart=0,int countSelected=0,
			bool isRequired=true)
		{
			return ApptEditRules.IsProcMissing(isRequired,isNew,countStart,countSelected,aptStatusOpened,aptStatusNew,isClosing);
		}

		[TestMethod]
		public void ProcMissing_AppointmentThatHadNone_IsRefusedBeforeTheSaveThatCloses() {
			Assert.IsTrue(IsMissing(ApptStatus.Scheduled,ApptStatus.Scheduled,isClosing:true),"it was refused only after the save");
			Assert.IsTrue(IsMissing(ApptStatus.Planned,ApptStatus.Planned,isClosing:true));
			Assert.IsFalse(IsMissing(ApptStatus.Scheduled,ApptStatus.Scheduled,isClosing:false));
			Assert.IsFalse(IsMissing(ApptStatus.Scheduled,ApptStatus.UnschedList,isClosing:true),"off the schedule it may stay without one");
			Assert.IsFalse(IsMissing(ApptStatus.Scheduled,ApptStatus.Broken,isClosing:true));
		}

		[TestMethod]
		public void ProcMissing_AsBefore() {
			Assert.IsTrue(IsMissing(ApptStatus.Scheduled,ApptStatus.UnschedList,isClosing:true,isNew:true));
			Assert.IsTrue(IsMissing(ApptStatus.Scheduled,ApptStatus.Scheduled,isClosing:false,countStart:1));
			Assert.IsFalse(IsMissing(ApptStatus.PtNote,ApptStatus.PtNote,isClosing:true,isNew:true));
			Assert.IsFalse(IsMissing(ApptStatus.PtNoteCompleted,ApptStatus.PtNoteCompleted,isClosing:true,isNew:true));
			Assert.IsFalse(IsMissing(ApptStatus.Scheduled,ApptStatus.Scheduled,isClosing:true,isNew:true,countSelected:1));
			Assert.IsFalse(IsMissing(ApptStatus.Scheduled,ApptStatus.Scheduled,isClosing:true,isNew:true,isRequired:false));
		}

		[TestMethod]
		public void Frequency_IsAskedByTheSaveThatClosesAScheduledAppointment() {
			Assert.IsTrue(ApptEditRules.IsFrequencyChecked(true,ApptStatus.Scheduled,true));
			Assert.IsFalse(ApptEditRules.IsFrequencyChecked(true,ApptStatus.Scheduled,false));
			Assert.IsFalse(ApptEditRules.IsFrequencyChecked(false,ApptStatus.Scheduled,true));
			Assert.IsFalse(ApptEditRules.IsFrequencyChecked(true,ApptStatus.UnschedList,true));
			Assert.IsFalse(ApptEditRules.IsFrequencyChecked(true,ApptStatus.Planned,true));
		}
	}
}
