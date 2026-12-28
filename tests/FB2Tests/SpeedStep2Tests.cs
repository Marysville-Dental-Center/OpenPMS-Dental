// SPEED step 2 (docs/specs/speed.md, section 3): fewer questions, the same answers. The new queries against the old ones, kept here, on data with ties, empty and double
// values; the amounts of an appointment against figures worked out by hand; the version checks at the start; and Edit Appointment closed without saving, with another computer's
// change arriving while it is open. On the scratch database; synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace FB2Tests {
	///<summary>The questions this thread asks the database while the object lives.</summary>
	internal sealed class QuestionRecorder:IDisposable {
		private readonly HashSet<DbQueryObj> _hashSetSeen=new HashSet<DbQueryObj>();
		public readonly List<string> ListCommands=new List<string>();

		public QuestionRecorder() {
			QueryMonitor queryMonitor=new QueryMonitor { IsMonitoring=true };
			queryMonitor.Fired+=e => {
				if(e.Tag is DbQueryObj dbQueryObj && _hashSetSeen.Add(dbQueryObj)) {//fires before and after
					ListCommands.Add(dbQueryObj.Command);
				}
			};
			QueryMonitor.Monitor=queryMonitor;
		}

		public int Count(string text) {
			return ListCommands.Count(x => x.IndexOf(text,StringComparison.OrdinalIgnoreCase)>=0);
		}

		public void Dispose() {
			QueryMonitor.Monitor=null;//this thread's own
		}
	}

	[TestClass]
	public class SpeedStep2QueryTests {
		[TestInitialize]
		public void TestInitialize() {
			Fb2Db.Begin();
		}

		private static string Suffix() {
			return Guid.NewGuid().ToString("N").Substring(0,5);
		}

		[TestMethod]
		public void ProgramWrites_CountsWhatChangesRows_NotTheProgramsOwnNotes() {
			Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Writes"+Suffix());
			long count=ProgramWrites.Count;
			SecurityLogs.MakeLogEntry(EnumPermType.AppointmentEdit,patient.PatNum,"looked");
			Signalods.SetInvalid(InvalidType.Appointment);
			Computers.UpdateHeartBeat(ODEnvironment.MachineName,true);
			DataCore.GetTable("SELECT * FROM patient WHERE PatNum="+patient.PatNum);
			DataCore.NonQ("UPDATE patient SET FName='x' WHERE PatNum=0");//no row
			Assert.AreEqual(count,ProgramWrites.Count,"looking is not writing");
			DataCore.NonQ("UPDATE patient SET FName='Written' WHERE PatNum="+patient.PatNum);
			Assert.IsTrue(ProgramWrites.Count>count);
			count=ProgramWrites.Count;
			DataCore.NonQ("DELETE FROM commlog WHERE PatNum="+patient.PatNum+" OR PatNum=-1");
			Assert.AreEqual(count,ProgramWrites.Count,"nothing deleted");
		}

		///<summary>Of each procedure the newest note. The old query, one for each procedure, did not say which of two notes of the same second; it is the later one, as in Edit
		///Procedure (FB-3g).</summary>
		[TestMethod]
		public void NotesOfProcedures_OneQuestion_TheNewestOfEach() {
			Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Notes"+Suffix());
			Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(4).AddHours(9),opNum:1,provNum:1);
			List<Procedure> listProcedures=new List<Procedure>();
			foreach(string code in new[] { "D0120","D0274","D1110","D0220" }) {
				listProcedures.Add(ProcedureT.CreateProcedure(patient,code,ProcStat.TP,"",50,aptNum:appointment.AptNum));
			}
			Fb2Db.Execute("DELETE FROM procnote WHERE PatNum="+patient.PatNum);
			void Note(int i,string time,string note,string signature="") {
				Fb2Db.Execute("INSERT INTO procnote (PatNum,ProcNum,EntryDateTime,UserNum,Note,SigIsTopaz,Signature) VALUES("+patient.PatNum+","+listProcedures[i].ProcNum+",'"+time
					+"',"+(i+1)+",'"+note+"',0,'"+signature+"')");
			}
			Note(0,"2026-01-02 10:00:00","newer","sig");
			Note(0,"2026-01-01 10:00:00","older, stored later");
			Note(1,"2026-01-03 10:00:00","first of the second");
			Note(1,"2026-01-03 10:00:00","last of the second");
			Note(2,"2026-01-04 10:00:00","not empty");
			Note(2,"2026-01-05 10:00:00","");//emptied: the newest is the empty one
			using QuestionRecorder questionRecorder=new QuestionRecorder();
			List<Procedure> listRead=Procedures.GetProcsForApptEdit(appointment);
			Assert.AreEqual(1,questionRecorder.Count("FROM procnote"));
			string[] arrayNotes=listProcedures.Select(x => listRead.Single(y => y.ProcNum==x.ProcNum).Note??"").ToArray();
			CollectionAssert.AreEqual(new[] { "newer","last of the second","","" },arrayNotes);
			Procedure procedureSigned=listRead.Single(x => x.ProcNum==listProcedures[0].ProcNum);
			Assert.AreEqual("sig",procedureSigned.Signature);
			Assert.AreEqual(1,procedureSigned.UserNum,"who wrote the note");
			foreach(Procedure procedure in listProcedures) {
				Assert.AreEqual(Procedures.GetOneProc(procedure.ProcNum,true).Note??"",listRead.Single(x => x.ProcNum==procedure.ProcNum).Note??"","as in Edit Procedure");
			}
			List<Procedure> listOfDay=Procedures.GetProcsForPatByDate(patient.PatNum,DateTime.Today);
			CollectionAssert.AreEquivalent(listRead.Select(x => x.ProcNum+x.Note).ToList(),listOfDay.Select(x => x.ProcNum+x.Note).ToList());
			Assert.AreEqual(0,Procedures.GetProcsForPatByDate(patient.PatNum,DateTime.Today.AddYears(-20)).Count,"none, no question about notes");
			Assert.AreEqual(1+4+1,questionRecorder.Count("FROM procnote"));
		}

		///<summary>The patient's portion of one appointment, asked for alone, is that of the schedule and that worked out by hand.</summary>
		[TestMethod]
		public void PatientPortion_AskedAlone_AsInTheSchedule_AndAsByHand() {
			Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Portion"+Suffix());
			DateTime dateTime=new DateTime(2031,3,DateTime.Today.Day%28+1,9,0,0);
			Operatory operatory=OperatoryT.CreateOperatory("P"+Suffix(),"Portion");
			Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,dateTime,opNum:operatory.OperatoryNum,provNum:1);
			Appointment appointmentPlanned=AppointmentT.CreateAppointment(patient.PatNum,DateTime.MinValue,opNum:0,provNum:1,aptStatus:ApptStatus.Planned);
			Appointment appointmentEmpty=AppointmentT.CreateAppointment(patient.PatNum,dateTime.AddDays(1),opNum:operatory.OperatoryNum,provNum:1);
			Procedure New(string code,ProcStat procStat,double fee) {
				Procedure procedure=ProcedureT.CreateProcedure(patient,code,procStat,"",fee,aptNum:appointment.AptNum,plannedAptNum:appointmentPlanned.AptNum);
				Fb2Db.Execute("DELETE FROM claimproc WHERE ProcNum="+procedure.ProcNum);
				return procedure;
			}
			void ClaimProc(Procedure procedure,ClaimProcStatus status,double insPayEst,double insPayAmt,double writeOffEst,double writeOffEstOverride,double writeOff,long claimNum) {
				Fb2Db.Execute(string.Format(CultureInfo.InvariantCulture,"INSERT INTO claimproc (ProcNum,PatNum,ClaimNum,Status,InsPayEst,InsPayAmt,WriteOffEst,WriteOffEstOverride,WriteOff) "
					+"VALUES({0},{1},{2},{3},{4},{5},{6},{7},{8})",procedure.ProcNum,patient.PatNum,claimNum,(int)status,insPayEst,insPayAmt,writeOffEst,writeOffEstOverride,writeOff));
			}
			Procedure procedure1=New("D0120",ProcStat.TP,100.10);
			Fb2Db.Execute("UPDATE procedurelog SET Discount=5 WHERE ProcNum="+procedure1.ProcNum);
			ClaimProc(procedure1,ClaimProcStatus.Estimate,40.25,0,10.05,-1,0,0);
			Procedure procedure2=New("D1110",ProcStat.C,200);
			Fb2Db.Execute("UPDATE procedurelog SET UnitQty=2,BaseUnits=0 WHERE ProcNum="+procedure2.ProcNum);
			ClaimProc(procedure2,ClaimProcStatus.Received,99,50,-1,-1,20,777);
			ClaimProc(procedure2,ClaimProcStatus.Preauth,99,99,99,-1,99,778);//never counts
			Procedure procedure3=New("D0274",ProcStat.TP,80);
			ClaimProc(procedure3,ClaimProcStatus.CapEstimate,0,0,30,-1,0,0);
			New("D0220",ProcStat.EO,1000);//existing: not part of the visit's production
			AdjustmentT.MakeAdjustment(patient.PatNum,-3,dateTime.AddDays(-30),procNum:procedure1.ProcNum);
			AdjustmentT.MakeAdjustment(patient.PatNum,7.5,dateTime.Date,procNum:procedure2.ProcNum);//of the day and of a procedure: counted once
			AdjustmentT.MakeAdjustment(patient.PatNum,-1,dateTime.Date);//of the day, on no procedure
			//Production 100.10+400+(80-30), write-offs 10.05+20, adjustments -3+7.50, insurance 40.25+50, discount 5
			decimal expected=100.10m+400m+50m-30.05m+4.5m-90.25m-5m;
			void Check(Appointment appointmentOne,decimal amount,string message) {
				DataTable table=Appointments.GetPeriodApptsTable(appointmentOne.AptDateTime.Date,appointmentOne.AptDateTime.Date.AddDays(1).AddMilliseconds(-1),appointmentOne.AptNum,
					appointmentOne.AptStatus==ApptStatus.Planned);
				Assert.AreEqual(amount,PIn.Decimal(table.Rows[0]["estPatientPortionRaw"].ToString()),message+", the schedule");
				Assert.AreEqual(amount,Appointments.GetEstPatientPortion(appointmentOne),message+", alone");
			}
			Check(appointment,expected,"no discount plan");
			Check(appointmentPlanned,expected,"planned");
			Check(appointmentEmpty,0,"no procedures");
			DiscountPlan discountPlan=DiscountPlanT.CreateDiscountPlan("Sample plan "+Suffix());
			DiscountPlanSubT.CreateDiscountPlanSub(patient.PatNum,discountPlan.DiscountPlanNum);
			Fb2Db.Execute("UPDATE procedurelog SET DiscountPlanAmt=12 WHERE ProcNum IN("+procedure1.ProcNum+","+procedure2.ProcNum+")");//of the complete one it is in the fee already
			Fb2Db.Execute("UPDATE procedurelog SET DiscountPlanAmt=-1 WHERE ProcNum="+procedure3.ProcNum);//none
			Check(appointment,expected-12m,"discount plan");
			using(QuestionRecorder questionRecorder=new QuestionRecorder()) {
				Appointments.GetEstPatientPortion(appointment);
				Assert.AreEqual(3,questionRecorder.ListCommands.Count,string.Join("\r\n",questionRecorder.ListCommands));
			}
			DataTable tableDay=Appointments.GetPeriodApptsTable(dateTime.Date,dateTime.Date,0,false,listOpNums:new List<long> { operatory.OperatoryNum });
			Assert.AreEqual(3.5m,PIn.Decimal(tableDay.Rows[0]["adjustmentTotal"].ToString()),"the day's adjustments and those of its procedures, each once");
			Appointments.Delete(appointmentEmpty.AptNum);
			Assert.AreEqual(0m,Appointments.GetEstPatientPortion(appointmentEmpty),"deleted meanwhile");
			appointmentEmpty.AptNum=0;
			Assert.AreEqual(0m,Appointments.GetEstPatientPortion(appointmentEmpty),"not stored yet");
		}

		///<summary>The family's coverage: the rows of the old query in its order, those of the same day by number.</summary>
		[TestMethod]
		public void CoverageOfAFamily_TheOldQuerysRowsAndOrder() {
			Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Cover"+Suffix());
			Patient patientChild=PatientT.CreatePatient(lName:"Sampleton",fName:"Child"+Suffix());
			Fb2Db.Execute("UPDATE patient SET Guarantor="+patient.PatNum+" WHERE PatNum="+patientChild.PatNum);
			Patient patientElsewhere=PatientT.CreatePatient(lName:"Fictional",fName:"Else"+Suffix());
			long planNum=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier("Sample "+Suffix()).CarrierNum).PlanNum;
			List<long> listInsSubNums=new List<long>();
			foreach((long subscriber,string date) in new[] { (patient.PatNum,"2024-05-01"),(patientChild.PatNum,"2023-01-01"),(patient.PatNum,"2024-05-01"),(patient.PatNum,"0001-01-01"),
				(patientElsewhere.PatNum,"2022-07-01"),(patientElsewhere.PatNum,"2021-07-01") })
			{
				InsSub insSub=InsSubT.CreateInsSub(subscriber,planNum);
				Fb2Db.Execute("UPDATE inssub SET DateEffective='"+date+"',BenefitNotes='Sample text' WHERE InsSubNum="+insSub.InsSubNum);
				listInsSubNums.Add(insSub.InsSubNum);
			}
			PatPlanT.CreatePatPlan(1,patient.PatNum,listInsSubNums[0]);//as subscriber too: once
			PatPlanT.CreatePatPlan(1,patientChild.PatNum,listInsSubNums[0]);
			PatPlanT.CreatePatPlan(2,patientChild.PatNum,listInsSubNums[4]);//covered by somebody of another family
			PatPlanT.CreatePatPlan(1,patientElsewhere.PatNum,listInsSubNums[5]);
			Family family=Patients.GetFamily(patient.PatNum);
			Assert.AreEqual(2,family.ListPats.Length);
			string patNums=string.Join(",",family.ListPats.Select(x => x.PatNum));
			DataTable tableOld=DataCore.GetTable("SELECT D.* FROM inssub D,((SELECT A.InsSubNum FROM inssub A WHERE A.Subscriber IN("+patNums+")) UNION (SELECT B.InsSubNum FROM inssub B,"
				+"patplan P WHERE B.InsSubNum=P.InsSubNum AND P.PatNum IN("+patNums+"))) C WHERE D.InsSubNum=C.InsSubNum ORDER BY DateEffective");
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
			CollectionAssert.AreEqual(new[] { listInsSubNums[3],listInsSubNums[4],listInsSubNums[1],listInsSubNums[0],listInsSubNums[2] },listInsSubs.Select(x => x.InsSubNum).ToArray());
			CollectionAssert.AreEquivalent(tableOld.Rows.OfType<DataRow>().Select(x => PIn.Long(x["InsSubNum"].ToString())).ToList(),listInsSubs.Select(x => x.InsSubNum).ToList());
			CollectionAssert.AreEqual(tableOld.Rows.OfType<DataRow>().Select(x => PIn.Date(x["DateEffective"].ToString())).ToList(),listInsSubs.Select(x => x.DateEffective).ToList());
			Assert.IsTrue(listInsSubs.All(x => x.BenefitNotes=="Sample text"),"whole rows");
		}

		///<summary>The schedule of a period: the rows and operatories of the old query, for all operatories and for some.</summary>
		[TestMethod]
		public void ScheduleOfAPeriod_TheOldQuerysRowsAndOperatories() {
			DateTime date=new DateTime(2032,2,3);
			Fb2Db.Execute("DELETE FROM schedule WHERE SchedDate BETWEEN '2032-02-01' AND '2032-02-28'");
			Schedule scheduleTwoOps=ScheduleT.CreateSchedule(date,TimeSpan.FromHours(9),TimeSpan.FromHours(10),ScheduleType.Provider,provNum:1,listOpNums:new List<long> { 901,902,903 });
			Schedule scheduleNoOp=ScheduleT.CreateSchedule(date,TimeSpan.FromHours(8),TimeSpan.FromHours(10),ScheduleType.Provider,provNum:1);
			Schedule scheduleOtherOp=ScheduleT.CreateSchedule(date.AddDays(1),TimeSpan.FromHours(9),TimeSpan.FromHours(10),ScheduleType.Blockout,listOpNums:new List<long> { 904 });
			Schedule scheduleSameTime=ScheduleT.CreateSchedule(date,TimeSpan.FromHours(9),TimeSpan.FromHours(11),ScheduleType.Blockout,listOpNums:new List<long> { 902 });
			ScheduleT.CreateSchedule(date.AddDays(9),TimeSpan.FromHours(9),TimeSpan.FromHours(10),ScheduleType.Blockout,listOpNums:new List<long> { 902 });//another period
			Fb2Db.Execute("UPDATE schedule SET Note='It''s a sample' WHERE ScheduleNum="+scheduleTwoOps.ScheduleNum);
			Fb2Db.Execute("INSERT INTO scheduleop (ScheduleNum,OperatoryNum) VALUES("+scheduleTwoOps.ScheduleNum+",902)");//a double one
			foreach(List<long>? listOpNums in new[] { null,new List<long> { 902,903 },new List<long> { 999 } }) {
				string filter=listOpNums==null ? "" : "AND (scheduleop.OperatoryNum IN ("+string.Join(",",listOpNums)+") OR scheduleop.OperatoryNum IS NULL) ";
				DataTable tableOld=DataCore.GetTable("SELECT schedule.ScheduleNum,SchedDate,StartTime,StopTime,SchedType,ProvNum,BlockoutType,Note,Status,GROUP_CONCAT(DISTINCT scheduleop.OperatoryNum "
					+"ORDER BY scheduleop.OperatoryNum SEPARATOR ',') ops,EmployeeNum,DateTStamp,schedule.ClinicNum FROM schedule LEFT JOIN scheduleop ON schedule.ScheduleNum=scheduleop.ScheduleNum "
					+"WHERE SchedDate BETWEEN '2032-02-03' AND '2032-02-04' "+filter+"GROUP BY ScheduleNum ORDER BY StartTime,schedule.ScheduleNum");
				DataTable table=Schedules.GetPeriodSchedule(date,date.AddDays(1),listOpNums);
				string Text(DataTable tableOne) {
					return string.Join("\r\n",tableOne.Rows.OfType<DataRow>().Select(x => string.Join("|",table.Columns.OfType<DataColumn>().Select(y => y.ColumnName=="ops"
						? string.Join(",",x["ops"].ToString()!.Split(',').OrderBy(z => z)) : x[y.ColumnName].ToString()))));
				}
				Assert.AreEqual(Text(tableOld),Text(table));
				Assert.AreEqual(listOpNums==null ? 4 : listOpNums.Contains(902) ? 3 : 1,table.Rows.Count);
			}
			List<Schedule> listSchedules=Schedules.ConvertTableToList(Schedules.GetPeriodSchedule(date,date.AddDays(1)));
			CollectionAssert.AreEqual(new[] { scheduleNoOp.ScheduleNum,scheduleTwoOps.ScheduleNum,scheduleOtherOp.ScheduleNum,scheduleSameTime.ScheduleNum },
				listSchedules.Select(x => x.ScheduleNum).ToArray());
			CollectionAssert.AreEquivalent(new long[] { 901,902,903 },listSchedules[1].Ops);
			Assert.AreEqual(0,listSchedules[0].Ops.Count);
		}

		///<summary>The version checks at the start read the version state twice, not five times, and again after anything could have changed it.</summary>
		[TestMethod]
		public void StartsVersionChecks_ReadTheStateOnceForAll() {
			//As after an adoption, for this test only. Without the markers ConvertDB runs Open Dental's old conversion, which ends the process when it fails.
			string[] arrayPrefNames=new[] { "DataBaseVersion","ProgramVersion",ForkVersions.PREF_FORK_SCHEMA_LEVEL,ForkVersions.PREF_OD_SCHEMA_COMPAT };
			string[] arrayValuesOld=arrayPrefNames.Select(ForkVersions.GetMarker).ToArray();
			string[] arrayValues=new[] { ForkVersions.SentinelVersion.ToString(),ForkVersions.SentinelVersion.ToString(),ForkMigrationHandOff.Runner.LatestLevel,"24.3.63" };
			for(int i=0;i<arrayPrefNames.Length;i++) {
				ForkVersions.SetMarker(arrayPrefNames[i],arrayValues[i]);
			}
			try {
				Assert.IsTrue(ForkVersions.ReadState().IsForkMarked);
				Assert.IsFalse(ForkVersionGuard.Evaluate(ForkVersions.ReadState()).HasPendingMigrations,"the scratch database has every step");
				CheckStartsVersionChecks();
			}
			finally {
				for(int i=0;i<arrayPrefNames.Length;i++) {
					if(arrayValuesOld[i]==null) {
						Fb2Db.Execute("DELETE FROM preference WHERE PrefName='"+arrayPrefNames[i]+"'");
					}
					else {
						ForkVersions.SetMarker(arrayPrefNames[i],arrayValuesOld[i]);
					}
				}
				Prefs.RefreshCache();
			}
		}

		private static void CheckStartsVersionChecks() {
			using QuestionRecorder questionRecorder=new QuestionRecorder();
			Assert.IsTrue(PrefL.ConvertDB(true,null,false,out ForkDbState forkDbState));
			Assert.IsNotNull(forkDbState,"nothing to convert");
			Assert.IsTrue(PrefL.CheckForkVersionGuard(null,true,forkDbState));
			Assert.IsTrue(PrefL.CheckProgramVersion(null,true,null,null,forkDbState));
			Assert.AreEqual(1,questionRecorder.Count(ForkVersions.PREF_FORK_SCHEMA_LEVEL),string.Join("\r\n",questionRecorder.ListCommands));
			Assert.IsTrue(PrefL.CheckForkVersionGuard(null,true));
			Assert.AreEqual(2,questionRecorder.Count(ForkVersions.PREF_FORK_SCHEMA_LEVEL),"nobody has just read it: read");
			//A database that a newer version has updated is refused, whoever read the state.
			forkDbState.ForkMigrationsApplied+=",9999123101";
			forkDbState.ForkSchemaLevel="9999123101";
			int exitCode=FormOpenDental.ExitCode;
			try {
				Assert.IsFalse(PrefL.CheckForkVersionGuard(null,true,forkDbState));
			}
			finally {
				FormOpenDental.ExitCode=exitCode;
			}
		}

		///<summary>The start asks for switched off indexes after the program shows, except before an update of the database and in a silent update.</summary>
		[TestMethod]
		public void IndexCheck_AfterTheStart_ExceptBeforeAnUpdate() {
			string source=File.ReadAllText(Fb2Db.FindRepoFile(Path.Combine("OpenPmsDental","Main Modules","FormOpenDental.cs")));
			StringAssert.Contains(source,"_isIndexCheckDue=isIndexCheckLater && !isSilentUpdate && (isGatePassed || (forkDbState.IsForkMarked && !ForkVersionGuard.Evaluate(forkDbState).HasPendingMigrations));");
			StringAssert.Contains(source,"bool isGatePassed=!isSilentUpdate && IsProgramGatePassed();","READS-L5: the OpenPMS API said that there is nothing to update.");
			Assert.IsTrue(source.IndexOf("if(!_isIndexCheckDue) {",StringComparison.Ordinal)<source.IndexOf("PrefL.ConvertDB(",StringComparison.Ordinal));
			Assert.IsTrue(source.IndexOf("_=CheckIndexesInBackground();",StringComparison.Ordinal)>source.IndexOf("isIndexCheckLater:true",StringComparison.Ordinal));
		}
	}

	///<summary>Edit Appointment beside or over the schedule, closed without saving (row 2).</summary>
	[TestClass]
	public class SpeedStep2ScheduleTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		[TestInitialize]
		public void TestInitialize() {
			Fb2Db.Begin();
		}

		///<summary>The Appointments module in a window, on a day with one appointment.</summary>
		private sealed class Schedule1 {
			public ControlAppt ControlAppt_=null!;
			public ControlApptPanel Panel=null!;
			public PatientWindows PatientWindows_=null!;
			public Patient Patient_=null!;
			public Appointment Appointment_=null!;

			public DateTime TimeShown => PIn.DateT(Panel.TableAppointments.Rows.OfType<DataRow>().Single(x => x["AptNum"].ToString()==Appointment_.AptNum.ToString())["AptDateTime"].ToString());

			public string PictureShown {
				get {
					using System.Drawing.Bitmap bitmap=new System.Drawing.Bitmap(Panel.Width,Panel.Height);
					Panel.DrawToBitmap(bitmap,new System.Drawing.Rectangle(0,0,Panel.Width,Panel.Height));
					using MemoryStream memoryStream=new MemoryStream();
					bitmap.Save(memoryStream,System.Drawing.Imaging.ImageFormat.Bmp);
					return Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(memoryStream.ToArray()));
				}
			}

			public void DoubleClick() {
				Panel.SelectedAptNum=Appointment_.AptNum;
				typeof(ControlAppt).GetMethod("contrApptPanel_ApptDoubleClicked",FLAGS)!.Invoke(ControlAppt_,new object[] { Panel,new ApptEventArgs { Appt=Appointment_ } });
				Settle();
			}

			///<summary>Another computer moves the appointment by an hour and tells the others. Its commands are not this program's.</summary>
			public void MoveElsewhere() {
				Fb2Db.Execute("UPDATE appointment SET AptDateTime=DATE_ADD(AptDateTime,INTERVAL 1 HOUR) WHERE AptNum="+Appointment_.AptNum);
				Fb2Db.Execute("INSERT INTO signalod (DateViewing,SigDateTime,FKey,FKeyType,IType) VALUES('"+Appointment_.AptDateTime.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)
					+"',DATE_SUB(NOW(),INTERVAL 1 SECOND),"+Appointment_.Op+",'Operatory',"+(int)InvalidType.Appointment+")");
			}

			///<summary>One tick of the main window's timer: FormOpenDental.SignalsTick's own GetAndProcessSignals, whose signals the main window hands to the module.</summary>
			public void Tick(Action<List<Signalod>>? actionProcess=null) {
				bool isDone=false;
				FormOpenDental.GetAndProcessSignals(x => Assert.Fail("shutdown"),(listForms,listSignals) => ControlAppt_.Invoke((Action)(() => {
					if(actionProcess!=null) {
						actionProcess(listSignals);
						return;
					}
					ControlAppt_.ProcessSignals(listSignals);
				})),() => isDone=true,isAllInvalidTypes:true);
				DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
				while(!isDone) {
					Assert.IsTrue(DateTime.Now<dateTimeEnd,"The signals were not processed.");
					Application.DoEvents();
				}
				Settle();
			}
		}

		private static void Settle() {
			for(int i=0;i<10;i++) {
				Application.DoEvents();
				Application.RaiseIdle(EventArgs.Empty);
			}
		}

		private static void Run(Action<Schedule1> action,bool isBeside=true,int daysAhead=2) {
			StaRunner.Run(() => {
				Fb2Db.Connect();
				Fb2Db.LogInWith(Enum.GetValues(typeof(EnumPermType)).Cast<EnumPermType>().Where(x => !GroupPermissions.IsReserved(x)).ToArray());
				bool isUnitTestBefore=ODBuild.IsUnitTest;
				ODBuild.IsUnitTest=true;
				PrefT.UpdateBool(PrefName.EasyNoClinics,true);//the view without a clinic shows no schedule while clinics are on
				PrefT.UpdateInt(PrefName.ApptAutoRefreshRange,4);//its default: computers tell each other of today and the next days
				Schedule1 schedule=new Schedule1();
				string suffix=Guid.NewGuid().ToString("N").Substring(0,5);
				schedule.Patient_=PatientT.CreatePatient(lName:"Sampleton",fName:"Speed"+suffix);
				Operatory operatory=OperatoryT.CreateOperatory("S"+suffix,"Speed "+suffix,provDentist:1);
				Operatories.RefreshCache();
				Fb2Db.Execute("INSERT INTO apptviewitem (ApptViewNum,OpNum) SELECT ApptViewNum,"+operatory.OperatoryNum+" FROM apptview");//signals count only for operatories in the view
				ApptViewItems.RefreshCache();
				schedule.Appointment_=AppointmentT.CreateAppointment(schedule.Patient_.PatNum,DateTime.Today.AddDays(daysAhead).AddHours(9),opNum:operatory.OperatoryNum,provNum:1);
				Procedure procedure=ProcedureT.CreateProcedure(schedule.Patient_,"D0120",ProcStat.TP,"",62);
				Fb2Db.Execute("UPDATE procedurelog SET AptNum="+schedule.Appointment_.AptNum+" WHERE ProcNum="+procedure.ProcNum);
				FormOpenDental.PatNumCur=schedule.Patient_.PatNum;
				schedule.PatientWindows_=new PatientWindows();
				using Form form=new Form { ClientSize=new System.Drawing.Size(1400,900),StartPosition=FormStartPosition.Manual,Location=new System.Drawing.Point(-4000,-4000),ShowInTaskbar=false };
				schedule.ControlAppt_=new ControlAppt { Dock=DockStyle.Fill };
				try {
					form.Controls.Add(schedule.ControlAppt_);
					form.Show();
					schedule.ControlAppt_.InitializeOnStartup();
					schedule.ControlAppt_.ModuleSelected(schedule.Patient_.PatNum);
					schedule.ControlAppt_.ModuleSelected(schedule.Appointment_.AptDateTime.Date);
					schedule.Panel=(ControlApptPanel)typeof(ControlAppt).GetField("contrApptPanel",FLAGS)!.GetValue(schedule.ControlAppt_)!;
					schedule.ControlAppt_.PatientWindowsOpen=isBeside ? schedule.PatientWindows_ : null;
					schedule.ControlAppt_.FuncAreSignalsFollowed=() => true;
					Signalods.DateTHighPrioritySignalLastRefreshed=MiscData.GetNowDateTime();
					Signalods.DateTRegularPrioritySignalLastRefreshed=MiscData.GetNowDateTime().AddSeconds(-2);
					Fb2Db.Execute("DELETE FROM signalod");
					Settle();
					Assert.AreEqual(schedule.Appointment_.AptDateTime,schedule.TimeShown);
					action(schedule);
				}
				finally {
					schedule.PatientWindows_.CloseAllWithoutSaving();
					FormOpenDental.PatNumCur=0;
					PrefT.RevertPrefChanges();
					Fb2Db.Execute("DELETE FROM apptviewitem WHERE OpNum="+operatory.OperatoryNum);
					ApptViewItems.RefreshCache();
					ODBuild.IsUnitTest=isUnitTestBefore;
				}
			});
		}

		private static void Close(Schedule1 schedule) {
			schedule.PatientWindows_.GetOpen().Single().CloseWithoutSaving();
			Settle();
		}

		private const string SCHEDULE_QUESTION="appointment.AptNum apptAptNum";

		[TestMethod]
		[Timeout(180000)]
		public void ClosedWithoutSaving_NothingWritten_TheScheduleIsNotReadAgain() {
			Run(schedule => {
				schedule.DoubleClick();
				using QuestionRecorder questionRecorder=new QuestionRecorder();
				Close(schedule);
				Assert.AreEqual(0,questionRecorder.Count(SCHEDULE_QUESTION),string.Join("\r\n",questionRecorder.ListCommands));
			});
		}

		///<summary>The other computer's change comes while the window is open: the timer applies it to the schedule behind the window, which is drawn anew, and it stands after the
		///window closed.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void SignalWhileTheWindowIsOpen_IsApplied_AndStandsAfterItCloses() {
			Run(schedule => {
				string picture=schedule.PictureShown;
				DateTime dateTimeMoved=schedule.Appointment_.AptDateTime.AddHours(1);
				schedule.DoubleClick();
				schedule.MoveElsewhere();
				schedule.Tick();
				Assert.AreEqual(1,schedule.PatientWindows_.GetOpen().Count,"still open");
				Assert.AreEqual(dateTimeMoved,schedule.TimeShown,"behind the open window");
				Close(schedule);
				Assert.AreEqual(dateTimeMoved,schedule.TimeShown);
				Assert.AreNotEqual(picture,schedule.PictureShown,"drawn anew");
			});
		}

		///<summary>The change comes while the window is open, but the timer ticks only after it closed.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void SignalWhileTheWindowIsOpen_TickAfterItClosed_IsApplied() {
			Run(schedule => {
				string picture=schedule.PictureShown;
				schedule.DoubleClick();
				schedule.MoveElsewhere();
				Close(schedule);
				schedule.Tick();
				Assert.AreEqual(schedule.Appointment_.AptDateTime.AddHours(1),schedule.TimeShown);
				Assert.AreNotEqual(picture,schedule.PictureShown,"drawn anew");
			});
		}

		///<summary>Over the schedule, blocking: the timer ticks in the window's own message loop too.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void SignalWhileABlockingWindowIsOpen_IsAppliedByTheTimer() {
			Run(schedule => {
				DateTime dateTimeMoved=schedule.Appointment_.AptDateTime.AddHours(1);
				DateTime dateTimeShownWhileOpen=DateTime.MinValue;
				using Timer timer=new Timer { Interval=200 };
				timer.Tick+=(sender,e) => {
					timer.Stop();
					Form formApptEdit=Application.OpenForms.OfType<FormApptEdit>().Single();
					Assert.IsTrue(formApptEdit.Modal);
					schedule.MoveElsewhere();
					schedule.Tick();
					dateTimeShownWhileOpen=schedule.TimeShown;
					formApptEdit.DialogResult=DialogResult.Cancel;
				};
				timer.Start();
				schedule.DoubleClick();
				Assert.AreEqual(dateTimeMoved,dateTimeShownWhileOpen);
				Assert.AreEqual(dateTimeMoved,schedule.TimeShown);
			},isBeside:false);
		}

		///<summary>Signals held back (idle, no interval set) or given up after an error: the schedule is read when the window closes, as before.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void SignalsNotFollowedOrGivenUp_TheScheduleIsReadWhenTheWindowCloses() {
			Run(schedule => {
				schedule.ControlAppt_.FuncAreSignalsFollowed=() => false;
				schedule.DoubleClick();
				schedule.MoveElsewhere();
				Close(schedule);
				Assert.AreEqual(schedule.Appointment_.AptDateTime.AddHours(1),schedule.TimeShown,"held back");
				schedule.ControlAppt_.FuncAreSignalsFollowed=() => true;
				schedule.DoubleClick();
				schedule.MoveElsewhere();
				schedule.Tick(x => throw new InvalidOperationException("Processing failed."));
				Assert.AreEqual(schedule.Appointment_.AptDateTime.AddHours(1),schedule.TimeShown,"the signals are gone");
				Close(schedule);
				Assert.AreEqual(schedule.Appointment_.AptDateTime.AddHours(2),schedule.TimeShown,"given up");
			});
		}

		///<summary>Computers tell each other only of appointments in the days of "Appointment auto refresh range". On another day no signal comes, so the schedule is read when the window
		///closes, as before.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ADayNoSignalComesFor_TheScheduleIsReadWhenTheWindowCloses() {
			Run(schedule => {
				schedule.DoubleClick();
				Fb2Db.Execute("UPDATE appointment SET AptDateTime=DATE_ADD(AptDateTime,INTERVAL 1 HOUR) WHERE AptNum="+schedule.Appointment_.AptNum);
				Close(schedule);
				Assert.AreEqual(schedule.Appointment_.AptDateTime.AddHours(1),schedule.TimeShown);
			},daysAhead:6);
		}

		///<summary>A procedure written while the window was open, then No: the schedule shows it, and the other computers hear of it. The blocking window's
		///HasProcsChangedAndCancel was to do this, but nothing had set it.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void SomethingWrittenThenNo_TheScheduleIsRead_AndTheOthersHear() {
			Run(schedule => {
				schedule.DoubleClick();
				Procedure procedure=ProcedureT.CreateProcedure(schedule.Patient_,"D1110",ProcStat.TP,"",100,aptNum:schedule.Appointment_.AptNum);
				Fb2Db.Execute("DELETE FROM signalod");
				Close(schedule);
				DataRow dataRow=schedule.Panel.TableAppointments.Rows.OfType<DataRow>().Single(x => x["AptNum"].ToString()==schedule.Appointment_.AptNum.ToString());
				Assert.AreEqual(162m,PIn.Decimal(dataRow["productionVal"].ToString()));
				Assert.AreNotEqual("0",Fb2Db.Scalar("SELECT COUNT(*) FROM signalod WHERE IType="+(int)InvalidType.Appointment));
			});
		}

		///<summary>In the week view a change on any of its days counts, not only one on the day selected.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WeekView_ASignalOfAnotherDayOfTheWeek_IsApplied() {
			Run(schedule => {
				typeof(ControlAppt).GetMethod("SetWeeklyView",FLAGS)!.Invoke(schedule.ControlAppt_,new object[] { true,false });
				DateTime dateOther=Enumerable.Range(0,7).Select(x => schedule.Panel.DateStart.AddDays(x)).First(x => x<=schedule.Panel.DateEnd && x!=schedule.ControlAppt_.GetDateSelected().Date);
				Appointment appointment=AppointmentT.CreateAppointment(schedule.Patient_.PatNum,dateOther.AddHours(14),opNum:schedule.Appointment_.Op,provNum:1);
				Fb2Db.Execute("DELETE FROM signalod");
				schedule.ControlAppt_.ProcessSignals(new List<Signalod> { new Signalod { IType=InvalidType.Appointment,DateViewing=dateOther,FKey=appointment.Op,FKeyType=KeyType.Operatory } });
				Assert.IsTrue(schedule.Panel.TableAppointments.Rows.OfType<DataRow>().Any(x => x["AptNum"].ToString()==appointment.AptNum.ToString()));
			});
		}
	}
}
