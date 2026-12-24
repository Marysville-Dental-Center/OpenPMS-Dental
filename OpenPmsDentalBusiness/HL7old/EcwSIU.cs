using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace OpenPmsDentalBusiness.HL7 {
	public class EcwSIU {
		public static void ProcessMessage(MessageHL7 message,bool isVerboseLogging) {
			Api.Hl7InterfaceGuard.CheckMayWrite(Api.Hl7Exchange.EcwOlder);//HL7-GUARD: never beside the OpenPMS API (docs/specs/api-hl7.md, section 5)
			SegmentHL7 seg=message.GetSegment(SegmentNameHL7.PID,true);
			long patNum=PIn.Long(seg.GetFieldFullText(2));
			Patient pat=HL7PatientFinder.GetPat(patNum,out HL7ChartProblem problem);
			if(problem!=HL7ChartProblem.None) {
				EcwSegmentPID.SaveRefused(message,new HL7RefusedException(HL7PatientFinder.GetReasonProblem("patient","PatNum "+patNum.ToString(),problem)));
				return;
			}
			Patient patOld=null;
			bool isNewPat = pat==null;
			if(isNewPat) {
				pat=new Patient();
				pat.PatNum=patNum;
				pat.Guarantor=patNum;
				pat.PriProv=PrefC.GetLong(PrefName.PracticeDefaultProv);
				pat.BillingType=PIn.Long(ClinicPrefs.GetPrefValue(PrefName.PracticeDefaultBillType,Clinics.ClinicNum));
			}
			else {
				patOld=pat.Copy();
			}
			List<PatientRace> listPatRaces=new List<PatientRace>();
			EcwSegmentPID.ProcessPID(pat,seg,false,listPatRaces);//IsStandalone=false because should never make it this far.
			//PV1-patient visit---------------------------
			//seg=message.GetSegment(SegmentName.PV1,false);
			//if(seg!=null) {
			//	SegmentPID.ProcessPV1(pat,seg);
			//}
			//SCH- Schedule Activity Information
			seg=message.GetSegment(SegmentNameHL7.SCH,true);
			//The documentation is wrong.  SCH.01 is not the appointment ID, but is instead a sequence# (always 1)
			long aptNum=PIn.Long(seg.GetFieldFullText(2));
			Appointment apt=Appointments.GetOneApt(aptNum);
			Appointment aptOld=null;
			bool isNewApt = apt==null;
			if(isNewApt) {
				apt=new Appointment();
				apt.AptNum=aptNum;
				apt.PatNum=pat.PatNum;
				apt.AptStatus=ApptStatus.Scheduled;
			}
			else{
				aptOld=apt.Copy();
			}
			if(apt.PatNum != pat.PatNum) {
				EventLog.WriteEntry(CodeBase.ProgramNames.EventLogSourceHL7,"Appointment does not match patient: "+pat.FName+" "+pat.LName
					+", apt.PatNum:"+apt.PatNum.ToString()+", pat.PatNum:"+pat.PatNum.ToString()
					,EventLogEntryType.Error);
				return;//we can't process this message because wrong patnum.
			}
			apt.Note=seg.GetFieldFullText(7);
			//apt.Pattern=ProcessDuration(seg.GetFieldFullText(9));
			//9 and 10 are not actually available, in spite of the documentation.
			//11-We need start time and stop time
			bool hasTime;
			try {
				FieldParser.AppointmentTimeParse(seg,11,out hasTime,out DateTime dateTimeStart,out string pattern);
				if(hasTime) {//else an appointment that is there keeps its own
					apt.AptDateTime=dateTimeStart;
					apt.Pattern=pattern;
				}
			}
			catch(ApplicationException ex) {
				EventLog.WriteEntry(CodeBase.ProgramNames.EventLogSourceHL7,"Appointment not processed. "+ex.Message+" AptNum:"+aptNum.ToString(),EventLogEntryType.Error);
				return;//Nothing was written yet: the message is refused as a whole.
			}
			if(!hasTime && isNewApt) {
				EventLog.WriteEntry(CodeBase.ProgramNames.EventLogSourceHL7,"Appointment not processed. The message has no time for a new appointment. AptNum:"+aptNum.ToString()
					,EventLogEntryType.Error);
				return;
			}
			apt.ProvNum=pat.PriProv;//just in case there's not AIG segment.
			//AIG is optional, but looks like the only way to get provider for the appt-----------
			//PV1 seems to frequently be sent instead of AIG.
			SegmentHL7 segAIG=message.GetSegment(SegmentNameHL7.AIG,false);
			SegmentHL7 segPV=message.GetSegment(SegmentNameHL7.PV1,false);
			if(segAIG!=null) {
				long provNum=EcwSegmentPID.ProvProcess(segAIG.GetField(3));
				if(provNum!=0) {
					apt.ProvNum=provNum;
					pat.PriProv=provNum;
				}
			}
			else if(segPV!=null) {
				long provNum=EcwSegmentPID.ProvProcess(segPV.GetField(7));
				if(provNum!=0) {
					apt.ProvNum=provNum;
					pat.PriProv=provNum;
				}
			}
			//AIL,AIP seem to be optional, and I'm going to ignore them for now.
			if(pat.FName=="" || pat.LName=="") {
				EventLog.WriteEntry(CodeBase.ProgramNames.EventLogSourceHL7,"Appointment not processed due to missing patient first or last name. PatNum:"+pat.PatNum.ToString()
					,EventLogEntryType.Information);
				return;//this will also skip the appt insert.
			}
			if(isNewPat) {
				if(isVerboseLogging) {
					EventLog.WriteEntry(CodeBase.ProgramNames.EventLogSourceHL7,"Inserted patient: "+pat.FName+" "+pat.LName+", PatNum:"+pat.PatNum.ToString()
						,EventLogEntryType.Information);
				}
				Patients.Insert(pat,true);
				SecurityLogs.MakeLogEntry(EnumPermType.PatientCreate,pat.PatNum,"Created from HL7 for eCW.",LogSources.HL7);
			}
			else {
				if(isVerboseLogging) {
					EventLog.WriteEntry(CodeBase.ProgramNames.EventLogSourceHL7,"Updated patient: "+pat.FName+" "+pat.LName,EventLogEntryType.Information);
				}
				Patients.Update(pat,patOld);
			}
			//had to move this reconcile here since we might not have a PatNum for new patients until after the insert
			PatientRaces.Reconcile(pat.PatNum,listPatRaces);
			if(isNewApt) {
				if(isVerboseLogging) {
					EventLog.WriteEntry(CodeBase.ProgramNames.EventLogSourceHL7,"Inserted appointment for: "+pat.FName+" "+pat.LName,EventLogEntryType.Information);
				}
				Appointments.InsertIncludeAptNum(apt,true);
				Appointments.TryAddPerVisitProcCodesToAppt(apt,ApptStatus.None);
			}
			else {
				if(isVerboseLogging) {
					EventLog.WriteEntry(CodeBase.ProgramNames.EventLogSourceHL7,"Updated appointment for: "+pat.FName+" "+pat.LName,EventLogEntryType.Information);
				}
				Appointments.Update(apt,aptOld);
				Appointments.TryAddPerVisitProcCodesToAppt(apt,aptOld.AptStatus);
			}
			
		}



	}
}
