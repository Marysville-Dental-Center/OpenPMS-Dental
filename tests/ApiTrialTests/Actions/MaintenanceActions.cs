// The checks of Database Maintenance that an area's service runs (docs/specs/api-procedures.md, api-patients.md, api-appointments.md): each check fixes the old rows of the start that it finds,
// and one it is given here. They come last in their area's list, because they put right what the other actions need wrong.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Reflection;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace ApiTrialTests.Actions {
	public static class MaintenanceActions {
		///<summary>A key that no table has.</summary>
		private const string GONE="6999999";

		public static readonly TrialAction[] Procedures=new[] {
			Make(nameof(DatabaseMaintenances.GroupNoteWithInvalidAptNum),"UPDATE procedurelog SET CodeNum=(SELECT CodeNum FROM procedurecode WHERE ProcCode='~GRP~'),ProcStatus=3 WHERE ProcNum={procedure}"),
			Make(nameof(DatabaseMaintenances.GroupNoteWithInvalidProcStatus),"UPDATE procedurelog SET CodeNum=(SELECT CodeNum FROM procedurecode WHERE ProcCode='~GRP~'),AptNum=0 WHERE ProcNum={procedure}"),
			Make(nameof(DatabaseMaintenances.ProcedurecodeCategoryNotSet),"UPDATE procedurecode SET ProcCat=0 WHERE CodeNum={code}"),
			Make(nameof(DatabaseMaintenances.ProcedurecodeFixDuplicateProcedureCodes),"INSERT INTO procedurecode (ProcCode,Descript,AbbrDesc,ProcTime) VALUES ('D9TRD','Example','Ex','/X/')",
				"INSERT INTO procedurecode (ProcCode,Descript,AbbrDesc,ProcTime) VALUES ('D9TRD ','Example twice','Ex2','/X/')"),
			Make(nameof(DatabaseMaintenances.ProcedurecodeInvalidPaintType),"UPDATE procedurecode SET PaintType=99 WHERE CodeNum={code}"),
			Make(nameof(DatabaseMaintenances.ProcedurecodeInvalidProvNum),"UPDATE procedurecode SET ProvNumDefault="+GONE+" WHERE CodeNum={code}"),
			Make(nameof(DatabaseMaintenances.ProcedurelogAttachedToApptWithProcStatusDeleted),"UPDATE procedurelog SET ProcStatus=6 WHERE ProcNum={procedure}"),
			Make(nameof(DatabaseMaintenances.ProcedurelogAttachedToWrongAppts),"UPDATE procedurelog SET PatNum={second} WHERE ProcNum={procedure}"),
			Make(nameof(DatabaseMaintenances.ProcedurelogAttachedToWrongApptDate),"UPDATE procedurelog SET ProcStatus=2,ProcDate=CURDATE() WHERE ProcNum={procedure}"),
			Make(nameof(DatabaseMaintenances.ProcedurelogBaseUnitsZero),"UPDATE procedurelog SET BaseUnits=2 WHERE ProcNum={procedure}"),
			Make(nameof(DatabaseMaintenances.ProcedurelogCodeNumInvalid),"UPDATE procedurelog SET CodeNum="+GONE+" WHERE ProcNum={procedure}"),
			Make(nameof(DatabaseMaintenances.ProcedurelogFixInvalidToothranges),"UPDATE procedurelog SET ToothNum='',ToothRange='1-3' WHERE ProcNum={procedure}"),
			Make(nameof(DatabaseMaintenances.ProcedurelogLabAttachedToDeletedProc),"UPDATE procedurelog SET ProcStatus=6,AptNum=0 WHERE ProcNum={procedure}",
				"UPDATE procedurelog SET ProcStatus=2,ProcNumLab={procedure} WHERE ProcNum={other}").Expect("the check runs on a computer of Canada only"),
			Make(nameof(DatabaseMaintenances.ProcedurelogToothNums),"UPDATE procedurelog SET ToothNum='c' WHERE ProcNum={procedure}","UPDATE procedurelog SET ToothNum='99' WHERE ProcNum={other}"),
			Make(nameof(DatabaseMaintenances.ProcedurelogUnitQtyZero),"UPDATE procedurelog SET UnitQty=0 WHERE ProcNum={procedure}"),
			Make(nameof(DatabaseMaintenances.ProcedurelogWithInvalidProvNum),"UPDATE procedurelog SET ProvNum="+GONE+" WHERE ProcNum={procedure}"),
			Make(nameof(DatabaseMaintenances.ProcedurelogWithInvalidAptNum),"UPDATE procedurelog SET AptNum="+GONE+" WHERE ProcNum={procedure}",
				"UPDATE procedurelog SET PlannedAptNum={appointment} WHERE ProcNum={other}"),
			Make(nameof(DatabaseMaintenances.ProcedurelogWithInvalidClinicNum),"UPDATE procedurelog SET ClinicNum="+GONE+" WHERE ProcNum={procedure}"),
		};

		public static readonly TrialAction[] Patients=new[] {
			Make(nameof(DatabaseMaintenances.BillingTypesInvalid),"UPDATE patient SET BillingType="+GONE+" WHERE PatNum={patient}"),
			Make(nameof(DatabaseMaintenances.InsSubInvalidSubscriber),"INSERT INTO inssub (PlanNum,Subscriber,SubscriberID) VALUES (0,{second},'TRIAL')","UPDATE patient SET PatStatus=4 WHERE PatNum={second}"),
			Make(nameof(DatabaseMaintenances.PatFieldsDeleteDuplicates),"INSERT INTO patfield (PatNum,FieldName,FieldValue) VALUES ({patient},'Example field','one'),({patient},'Example field','two')"),
			Make(nameof(DatabaseMaintenances.PatientBadGuarantor),"UPDATE patient SET Guarantor="+GONE+" WHERE PatNum={second}"),
			Make(nameof(DatabaseMaintenances.PatientBadGuarantorWithAnotherGuarantor),"UPDATE patient SET Guarantor={second} WHERE PatNum={third}"),
			Make(nameof(DatabaseMaintenances.PatientDeletedWithClinicNumSet),"UPDATE patient SET PatStatus=4 WHERE PatNum={second}"),
			Make(nameof(DatabaseMaintenances.PatientInvalidGradeLevel),"UPDATE patient SET GradeLevel=-1 WHERE PatNum={patient}"),
			Make(nameof(DatabaseMaintenances.PatientInvalidSuperFamilyHead),"UPDATE patient SET SuperFamily={patient} WHERE PatNum={second}"),
			Make(nameof(DatabaseMaintenances.PatientPriProvMissing),"UPDATE patient SET PriProv=0 WHERE PatNum={patient}"),
			Make(nameof(DatabaseMaintenances.PatientUnDeleteWithBalance),"UPDATE patient SET PatStatus=4,BalTotal=25 WHERE PatNum={second}"),
			Make(nameof(DatabaseMaintenances.PhoneNumbersWithEmptyDigits),"INSERT INTO phonenumber (PatNum,PhoneNumberVal,PhoneNumberDigits,PhoneType) VALUES ({patient},'(503)555-0101','',0)"),
			Make(nameof(DatabaseMaintenances.RefAttachDeleteWithInvalidReferral),"INSERT INTO refattach (ReferralNum,PatNum,ItemOrder) VALUES ("+GONE+",{patient},1)"),
			Make(nameof(DatabaseMaintenances.RefAttachesWithDuplicateOrder),"INSERT INTO referral (LName,FName) VALUES ('Example','Referral')",
				"INSERT INTO refattach (ReferralNum,PatNum,ItemOrder) SELECT MAX(ReferralNum),{patient},1 FROM referral UNION ALL SELECT MAX(ReferralNum),{patient},1 FROM referral"),
		};

		public static readonly TrialAction[] Appointments=new[] {
			Make(nameof(DatabaseMaintenances.AppointmentsEndingOnDifferentDay),"UPDATE appointment SET AptDateTime=DATE(AptDateTime)+INTERVAL 23 HOUR,Pattern=REPEAT('X',24) WHERE AptNum={appointment}"),
			Make(nameof(DatabaseMaintenances.AppointmentsNoPattern),"UPDATE appointment SET Pattern='' WHERE AptNum={appointment}"),
			Make(nameof(DatabaseMaintenances.AppointmentsNoDateOrProcs),"UPDATE procedurelog SET AptNum=0 WHERE ProcNum={procedure}","UPDATE appointment SET AptDateTime='0001-01-01' WHERE AptNum={appointment}"),
			Make(nameof(DatabaseMaintenances.AppointmentPlannedDuplicateItemOrderPlanned),"UPDATE appointment SET AptStatus=6,ItemOrderPlanned=1 WHERE AptNum={appointment}",
				"INSERT INTO appointment (PatNum,AptStatus,Pattern,ItemOrderPlanned,AptDateTime) VALUES ({patient},6,'//XX//',1,'0001-01-01')"),
			Make(nameof(DatabaseMaintenances.LabCaseWithInvalidLaboratory),"INSERT INTO labcase (PatNum,LaboratoryNum,AptNum,Instructions) VALUES ({patient},"+GONE+",{appointment},'Shade A2')"),
			Make(nameof(DatabaseMaintenances.LaboratoryWithInvalidSlip),"INSERT INTO laboratory (Description,Slip) VALUES ('Example Laboratory',"+GONE+")"),
			Make(nameof(DatabaseMaintenances.OperatoryInvalidReference),"UPDATE appointment SET Op="+GONE+" WHERE AptNum={appointment}"),
			Make(nameof(DatabaseMaintenances.ProviderHiddenOnAppointmentView),"INSERT INTO apptview (Description,ItemOrder,RowsPerIncr) VALUES ('With a hidden provider',210,1)",
				"INSERT INTO apptviewitem (ApptViewNum,ProvNum) SELECT MAX(ApptViewNum),{provider} FROM apptview","UPDATE provider SET IsHidden=1 WHERE ProvNum={provider}"),
			Make(nameof(DatabaseMaintenances.ScheduleOpsInvalidScheduleNum),"INSERT INTO scheduleop (ScheduleNum,OperatoryNum) SELECT "+GONE+",MIN(OperatoryNum) FROM operatory"),
			Make(nameof(DatabaseMaintenances.SchedulesBlockoutStopBeforeStart),MakeSchedule(2,0,"'10:00:00'","'09:00:00'")),
			Make(nameof(DatabaseMaintenances.SchedulesDeleteDuplicateBlockouts),MakeSchedule(2,0,"'10:00:00'","'11:00:00'"),MakeSchedule(2,0,"'10:00:00'","'11:00:00'"),
				"INSERT INTO scheduleop (ScheduleNum,OperatoryNum) SELECT ScheduleNum,(SELECT MIN(OperatoryNum) FROM operatory) FROM schedule WHERE Note='Trial'"),
			Make(nameof(DatabaseMaintenances.SchedulesDeleteHiddenProviders),MakeSchedule(1,0,"'10:00:00'","'11:00:00'"),"UPDATE provider SET IsHidden=1 WHERE ProvNum={provider}"),
			Make(nameof(DatabaseMaintenances.SchedulesDeleteShort),MakeSchedule(1,0,"'10:00:00'","'10:02:00'"),"UPDATE schedule SET Note='' WHERE Note='Trial'"),
			Make(nameof(DatabaseMaintenances.SchedulesDeleteProvClosed),MakeSchedule(1,1,"'10:00:00'","'11:00:00'")),
			Make(nameof(DatabaseMaintenances.UnscheduledApptsWithInvalidOpNum),"UPDATE appointment SET AptStatus=3 WHERE AptNum={appointment}"),
		};

		public static readonly TrialAction[] TimeClock=new[] {
			Make(nameof(DatabaseMaintenances.ClockEventInFuture),"INSERT INTO clockevent (EmployeeNum,TimeEntered1,TimeDisplayed1,TimeEntered2,TimeDisplayed2,ClockStatus,Note,OTimeHours,Rate2Hours,Rate3Hours) "
				+"SELECT MIN(EmployeeNum),NOW(),NOW()+INTERVAL 2 DAY,'0001-01-01','0001-01-01',0,'','-01:00:00','-01:00:00','-01:00:00' FROM employee"),
			Make(nameof(DatabaseMaintenances.TimeCardRuleEmployeeNumInvalid),"INSERT INTO timecardrule (EmployeeNum,OverHoursPerDay) VALUES ("+GONE+",'08:00:00')"),
			Make(nameof(DatabaseMaintenances.EmployeeMissingSupervisor),"INSERT INTO employee (LName,FName,ReportsTo) VALUES ('Trialclock','Kim',"+GONE+")"),
			Make(nameof(DatabaseMaintenances.PreferenceTimeCardOvertimeFirstDayOfWeek),"UPDATE preference SET ValueString='9' WHERE PrefName='TimeCardOvertimeFirstDayOfWeek'"),
		};

		///<summary>The one check that a supply's service has part in looks at every table: each area that is on fixes its own.</summary>
		public static readonly TrialAction[] Supplies=new[] {
			Make(nameof(DatabaseMaintenances.DatesNoZeros),"SET SESSION sql_mode=''","INSERT INTO supplyneeded (Description,DateAdded) VALUES ('Example gloves','0000-00-00')"),
		};

		private static string MakeSchedule(int type,int status,string start,string stop) {
			return "INSERT INTO schedule (SchedDate,StartTime,StopTime,SchedType,ProvNum,BlockoutType,Note,Status) SELECT CURDATE()+INTERVAL 40 DAY,"+start+","+stop+","+POut.Int(type)+","
				+(type==1 ? "{provider}" : "0")+","+(type==2 ? "MIN(DefNum)" : "0")+",'Trial',"+POut.Int(status)+" FROM definition WHERE Category="+POut.Int((int)DefCat.BlockoutTypes);
		}

		///<summary>arrayCommands: what makes the wrong row; {patient} is the key of that row.</summary>
		private static TrialAction Make(string check,params string[] arrayCommands) {
			return new TrialAction("Database Maintenance fixes "+check,x => {
				Arrange(x);
				foreach(string command in arrayCommands) {
					DataCore.NonQ(x.Keys.Aggregate(command,(y,key) => y.Replace("{"+key.Key+"}",POut.Long(key.Value))));
				}
				OpenPmsDentalBusiness.ProcedureCodes.RefreshCache();
				Providers.RefreshCache();
				Prefs.RefreshCache();
				ApptViews.RefreshCache();//a check names the view from it
			},x => Fix(x,check)) { User=TrialUser.Administrator,Permission=EnumPermType.Setup };
		}

		///<summary>The window's Fix with this check alone chosen.</summary>
		public static void Fix(TrialContext trialContext,string check) {
			MethodInfo methodInfo=typeof(DatabaseMaintenances).GetMethod(check)!;
			try {
				trialContext.Say("The window's text",methodInfo.Invoke(null,methodInfo.GetParameters().Length==2 ? new object[] { true,DbmMode.Fix } : new object[] { true,DbmMode.Fix,0L }));
				DatabaseMaintenances.UpdateDateLastRun(check);//as the window does
			}
			catch(TargetInvocationException ex) when(ex.InnerException!=null) {
				System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
			}
		}

		private static TrialAction Expect(this TrialAction trialAction,string changesNothing) {
			trialAction.ChangesNothing=changesNothing;
			return trialAction;
		}

		private static void Arrange(TrialContext trialContext) {
			Patient patient=Rows.NewPatient();
			trialContext.Keys["patient"]=patient.PatNum;
			trialContext.Keys["second"]=Rows.NewPatient(fName:"Kim",guarantor:patient.PatNum).PatNum;
			trialContext.Keys["third"]=Rows.NewPatient(fName:"Sam",guarantor:patient.PatNum).PatNum;
			trialContext.Keys["provider"]=ProviderT.CreateProvider("TRDM");
			trialContext.Keys["code"]=OpenPmsDentalBusiness.ProcedureCodes.GetCodeNum("D2740");
			trialContext.Keys["procedure"]=ProcedureT.CreateProcedure(patient,"D2740",ProcStat.TP,"3",1200).ProcNum;
			trialContext.Keys["other"]=ProcedureT.CreateProcedure(patient,"D2391",ProcStat.TP,"14",200).ProcNum;
			trialContext.Keys["appointment"]=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(35).AddHours(9),Rows.GetOperatory().OperatoryNum,patient.PriProv,clinicNum:Rows.CLINIC).AptNum;
			OpenPmsDentalBusiness.Procedures.UpdateAptNums(new System.Collections.Generic.List<long> { trialContext.Keys["procedure"] },trialContext.Keys["appointment"],false);
		}
	}
}
