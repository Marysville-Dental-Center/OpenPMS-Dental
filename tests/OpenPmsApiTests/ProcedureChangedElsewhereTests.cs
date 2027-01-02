// What a colleague changed of a procedure that stays on the appointment (docs/port-notes/LOST-CHANGES.md): what counts as another one, and the Chart's Set Complete on an appointment with other procedures than it showed.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AppointmentsArea;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ProcedureChangedElsewhereTests {
		[TestMethod]
		public void OnlyWhatTheUserGoesBy_IsNews() {
			using PrefsFilled prefsFilled=new PrefsFilled();//a new Procedure asks for a preference
			foreach((string expected,Action<Procedure> action) in new (string,Action<Procedure>)[] {
				("",x => { }),
				("",x => { x.Note="Typed";x.DateTStamp=DateTime.Today;x.Surf=null;x.ProcFee=100.001;x.AptNum=9; }),
				("Work",x => x.CodeNum=8),
				("Work",x => x.ToothNum="4"),
				("Work",x => x.Surf="MO"),
				("Work",x => x.ToothRange="1,2"),
				("Status",x => x.ProcStatus=ProcStat.C),
				("Fee",x => x.ProcFee=110),
				("Fee",x => x.UnitQty=2),
				("Discount",x => x.Discount=5),
				("Provider",x => x.ProvNum=6),
				("Status Fee Provider",x => { x.ProcStatus=ProcStat.C;x.ProcFee=110;x.ProvNum=6; }),
			}) {
				Procedure procedureBefore=new Procedure { ProcNum=1,CodeNum=7,ToothNum="3",Surf="",ToothRange="",ProcStatus=ProcStat.TP,ProcFee=100,UnitQty=1,ProvNum=5 };
				Procedure procedureNow=procedureBefore.Copy();
				action(procedureNow);
				ProcedureChangedElsewhere? change=ProcedureChangedElsewhere.Compare(procedureBefore,procedureNow);
				Assert.AreEqual(expected,change==null ? "" : string.Join(" ",new[] { (change.IsWorkChanged,"Work"),(change.IsStatusChanged,"Status"),(change.IsFeeChanged,"Fee"),(change.IsDiscountChanged,"Discount"),
					(change.IsProviderChanged,"Provider") }.Where(x => x.Item1).Select(x => x.Item2)));
			}
		}
	}

	public partial class ChartModuleTests {
		///<summary>The Chart asked, and completed whatever was on the appointment by then.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void SetComplete_OnAnAppointmentWithOtherProceduresThanTheChartShowed_IsNotDone() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_chartDb.Anna);
				moduleRig.TakeCalls();
				Appointment appointmentShown=new Appointment { AptNum=1,PatNum=_chartDb.Anna.PatNum,AptStatus=ApptStatus.Scheduled,ProcDescript="#3-MO" };
				Appointment appointment=appointmentShown.Copy();
				appointment.ProcDescript="#3-MO, #4-Cr";
				moduleRig.Call("CompleteAppointmentRouted",appointment,appointmentShown);
				moduleRig.Pump(500);
				List<string> listCalls=moduleRig.TakeCalls();
				Assert.IsFalse(listCalls.Exists(x => x.StartsWith("POST",StringComparison.Ordinal)));
				Assert.IsTrue(listCalls.Exists(x => x.Contains("/chartmodules/"+_chartDb.Anna.PatNum,StringComparison.Ordinal)),"The Chart is read anew, or it is refused again: "+string.Join(" | ",listCalls));
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"This screen showed: #3-MO");
			StringAssert.Contains(listMessages[0],"The appointment has now: #3-MO, #4-Cr");
		}
	}
}
