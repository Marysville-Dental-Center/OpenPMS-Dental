// RULES-A (docs/specs/inventory-answers.md, section 1; docs/port-notes/RULES-A.md) on the scratch database of M2ApptDbTests: planned appointments deleted
// in the Chart (A2), double booking against the whole day of the provider the appointment gets (A4), and a status set twice (A5; the group note is in
// FB2Tests). Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace M2APPTTests {
	public partial class M2ApptDbTests {
		#region A2: planned appointments
		private static long _userNumRules=910000;

		private static void LogInWith(params EnumPermType[] arrayPermTypes) {
			string key="rules"+(++_userNumRules);
			AddUser(key,_userNumRules,AddGroup("M2Appt "+key,arrayPermTypes));
			Security.CurUser=null;//The cache refresh would otherwise look for the made-up current user among the users.
			Cache.Refresh(InvalidType.Security);
			Security.CurUser=_dictUsers[key];
		}

		[TestMethod]
		public void PlannedAppointments_DeletedInTheChart_NeedAppointmentDelete_AndAreLogged() {
			Patient patient=AddPatient();
			Appointment appointmentOne=AddAppt(patient,ApptStatus.Planned,_date);
			Appointment appointmentTwo=AddAppt(patient,ApptStatus.Planned,_date);
			Appointment appointmentKept=AddAppt(patient,ApptStatus.Planned,_date);
			DataCore.NonQ("UPDATE appointment SET ProcDescript='Prophy' WHERE AptNum="+POut.Long(appointmentOne.AptNum));
			Procedure procedure=AddProc(patient,"D1110",plannedAptNum:appointmentOne.AptNum);
			List<long> listAptNums=new List<long> { appointmentOne.AptNum,appointmentTwo.AptNum };
			DataCore.NonQ("DELETE FROM securitylog");
			LogInWith(EnumPermType.AppointmentEdit,EnumPermType.ChartModule);
			Assert.IsFalse(Appointments.DeletePlanned(listAptNums));
			Assert.AreEqual(3,Appointments.GetRefreshedPlannedAppts(patient.PatNum).Count);
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM securitylog"));
			LogInWith(EnumPermType.AppointmentDelete);
			listAptNums.Add(987654321);//deleted on another computer meanwhile
			Assert.IsTrue(Appointments.DeletePlanned(listAptNums));
			CollectionAssert.AreEqual(new[] { appointmentKept.AptNum },Appointments.GetRefreshedPlannedAppts(patient.PatNum).Select(x => x.AptNum).ToArray());
			Assert.AreEqual(0L,Procedures.GetOneProc(procedure.ProcNum,false).PlannedAptNum);
			CollectionAssert.AreEqual(new[] { "Prophy, Planned appointment, Deleted","Planned appointment, Deleted" },
				DataCore.GetTable("SELECT LogText FROM securitylog WHERE PermType="+POut.Int((int)EnumPermType.AppointmentDelete)+" AND PatNum="+POut.Long(patient.PatNum)
					+" ORDER BY SecurityLogNum").Select().Select(x => x["LogText"].ToString()).ToArray());
		}
		#endregion A2: planned appointments

		#region A4: double booking
		private static void SetRule(string codeStart="D1110",string codeEnd="D1110",bool isEnabled=true) {
			DataCore.NonQ("DELETE FROM appointmentrule");
			AppointmentRules.Insert(new AppointmentRule { RuleDesc="Cleanings",CodeStart=codeStart,CodeEnd=codeEnd,IsEnabled=isEnabled });
			AppointmentRules.RefreshCache();
		}

		private static void ClearRules() {
			DataCore.NonQ("DELETE FROM appointmentrule");
			AppointmentRules.RefreshCache();
		}

		private static bool IsBlocked(Appointment appointment) {
			bool isBlocked=Appointments.IsDoubleBookingBlocked(appointment,out string ruleDesc);
			Assert.AreEqual(isBlocked ? "Cleanings" : "",ruleDesc);
			return isBlocked;
		}

		private static void SetStatus(Appointment appointment,ApptStatus apptStatus) {
			DataCore.NonQ("UPDATE appointment SET AptStatus="+POut.Int((int)apptStatus)+" WHERE AptNum="+POut.Long(appointment.AptNum));
		}

		[TestMethod]
		public void DoubleBooking_TheWholeDayOfTheProviderItGets() {
			try {
				SetRule();
				DateTime dateDay=_date.AddDays(20);
				Patient patient=AddPatient();
				long provNumNew=AddProv("New");
				//In operatory 0, which no view shows.
				Appointment appointmentThere=AddAppt(patient,ApptStatus.Scheduled,dateDay.AddHours(9));
				DataCore.NonQ("UPDATE appointment SET ProvNum="+POut.Long(provNumNew)+" WHERE AptNum="+POut.Long(appointmentThere.AptNum));
				AddProc(patient,"D0120",aptNum:appointmentThere.AptNum);
				Patient patientMoved=AddPatient();
				Appointment appointment=AddAppt(patientMoved,ApptStatus.Scheduled,dateDay.AddDays(1).AddHours(9),_opNumA);
				AddProc(patientMoved,"D1110",aptNum:appointment.AptNum);
				appointment.AptDateTime=dateDay.AddHours(9);
				Assert.IsFalse(IsBlocked(appointment),"the provider it had is free");
				appointment.ProvNum=provNumNew;
				Assert.IsTrue(IsBlocked(appointment),"the provider it gets is not; the code the rule takes is the moved appointment's own");
				appointment.AptDateTime=dateDay.AddHours(14);
				Assert.IsFalse(IsBlocked(appointment),"another time");
				appointment.AptDateTime=dateDay.AddDays(1).AddHours(9);
				Assert.IsFalse(IsBlocked(appointment),"another day");
				appointment.AptDateTime=dateDay.AddHours(9);
				SetStatus(appointmentThere,ApptStatus.UnschedList);
				Assert.IsFalse(IsBlocked(appointment),"on the unscheduled list, which keeps the day it was on");
				SetStatus(appointmentThere,ApptStatus.Planned);
				Assert.IsFalse(IsBlocked(appointment),"planned");
				SetStatus(appointmentThere,ApptStatus.Broken);
				Assert.IsFalse(IsBlocked(appointment),"broken");
				SetStatus(appointmentThere,ApptStatus.Complete);
				Assert.IsTrue(IsBlocked(appointment),"complete");
				SetRule("D7000","D7999");
				Assert.IsFalse(IsBlocked(appointment),"no rule for the codes");
				SetRule(isEnabled:false);
				Assert.IsFalse(IsBlocked(appointment),"the rule is off");
			}
			finally {
				ClearRules();
			}
		}

		[TestMethod]
		public void DoubleBooking_AHygieneAppointmentIsItsHygienists_AndAPlannedOneHasItsPlannedProcedures() {
			try {
				SetRule();
				DateTime dateDay=_date.AddDays(24);
				long provNumHyg=AddProv("Hyg");
				Patient patient=AddPatient();
				Appointment appointmentThere=AddAppt(patient,ApptStatus.Scheduled,dateDay.AddHours(9));
				AddProc(patient,"D0120",aptNum:appointmentThere.AptNum);
				DataCore.NonQ("UPDATE appointment SET IsHygiene=1,ProvHyg="+POut.Long(provNumHyg)+" WHERE AptNum="+POut.Long(appointmentThere.AptNum));
				Patient patientPlanned=AddPatient();
				Appointment appointment=AddAppt(patientPlanned,ApptStatus.Planned,dateDay.AddHours(9));
				AddProc(patientPlanned,"D1110",plannedAptNum:appointment.AptNum);
				appointment.IsHygiene=true;
				appointment.ProvHyg=provNumHyg;
				Assert.IsTrue(IsBlocked(appointment));
				appointment.IsHygiene=false;
				Assert.IsFalse(IsBlocked(appointment),"the dentist's time is free");
				DataCore.NonQ("UPDATE appointment SET ProvHyg=0 WHERE AptNum="+POut.Long(appointmentThere.AptNum));
				appointment.IsHygiene=true;
				appointment.ProvHyg=0;
				Assert.IsFalse(IsBlocked(appointment),"no hygienist on either: nobody is double booked");
			}
			finally {
				ClearRules();
			}
		}
		#endregion A4: double booking

		#region A5: a status set again
		[TestMethod]
		public void SetConfirmed_StampsEachTriggersTimeOnce_AndNoOtherStatus() {
			PrefName[] arrayPrefNames={ PrefName.AppointmentTimeArrivedTrigger,PrefName.AppointmentTimeSeatedTrigger,PrefName.AppointmentTimeDismissedTrigger };
			string[] arrayColumns={ "DateTimeArrived","DateTimeSeated","DateTimeDismissed" };
			string[] arrayExpected={ "100","110","111" };
			long[] arrayPrefsOld=arrayPrefNames.Select(x => PrefC.GetLong(x)).ToArray();
			try {
				for(int i=0;i<arrayPrefNames.Length;i++) {
					Prefs.UpdateLong(arrayPrefNames[i],880001+i);
				}
				Patient patient=AddPatient();
				Appointment appointment=AddAppt(patient,ApptStatus.Scheduled,DateTime.Today.AddHours(9));
				string where=" WHERE AptNum="+POut.Long(appointment.AptNum);
				DataCore.NonQ("UPDATE appointment SET DateTimeArrived=DATE(AptDateTime),DateTimeSeated=DATE(AptDateTime),DateTimeDismissed=DATE(AptDateTime)"+where);
				string times="SELECT CONCAT(TIME(DateTimeArrived)>0,TIME(DateTimeSeated)>0,TIME(DateTimeDismissed)>0) FROM appointment"+where;
				Appointments.SetConfirmed(Appointments.GetOneApt(appointment.AptNum),880009);
				Assert.AreEqual("000",DataCore.GetScalar(times),"a status that is none of them");
				for(int i=0;i<arrayColumns.Length;i++) {
					Appointments.SetConfirmed(Appointments.GetOneApt(appointment.AptNum),880001+i);
					Assert.AreEqual(arrayExpected[i],DataCore.GetScalar(times),arrayColumns[i]);
					Assert.AreEqual((880001+i).ToString(CultureInfo.InvariantCulture),DataCore.GetScalar("SELECT Confirmed FROM appointment"+where));
					DataCore.NonQ("UPDATE appointment SET "+arrayColumns[i]+"=ADDTIME(DATE(AptDateTime),'08:55:00')"+where);
					string history="SELECT COUNT(*) FROM histappointment"+where;
					string historyBefore=DataCore.GetScalar(history);
					Appointments.SetConfirmed(Appointments.GetOneApt(appointment.AptNum),880001+i);
					Assert.AreEqual("08:55",DataCore.GetScalar("SELECT DATE_FORMAT("+arrayColumns[i]+",'%H:%i') FROM appointment"+where),"set again: the time stays");
					Assert.AreEqual(historyBefore,DataCore.GetScalar(history),"and nothing is written");
				}
				//Set without its time, as the Confirmation List did before: set again, the time is stamped.
				DataCore.NonQ("UPDATE appointment SET Confirmed=880001,DateTimeArrived=DATE(AptDateTime)"+where);
				Appointments.SetConfirmed(Appointments.GetOneApt(appointment.AptNum),880001);
				Assert.AreEqual("111",DataCore.GetScalar(times));
			}
			finally {
				for(int i=0;i<arrayPrefNames.Length;i++) {
					Prefs.UpdateLong(arrayPrefNames[i],arrayPrefsOld[i]);
				}
			}
		}
		#endregion A5: a status set again
	}
}
