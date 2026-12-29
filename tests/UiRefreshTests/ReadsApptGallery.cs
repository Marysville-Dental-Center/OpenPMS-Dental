// READS-APPT (docs/port-notes/READS-APPT.md, parts 4 to 6): pictures of Edit Appointment, of the lists beside the schedule, and of Schedule with Edit Day on DocScreenshots' fictional practice, at 100% and 150%: as they are (before), while the
// answer of the OpenPMS API is on its way, when none comes, and a list whose rows changed elsewhere. Opt-in: OPMS_READS_APPT_GALLERY names the folder. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ReadsApptGallery {
		public const string VARIABLE_FOLDER="OPMS_READS_APPT_GALLERY";

		[TestMethod]
		public void ReadsApptGallery_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			string? skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			Directory.CreateDirectory(folder);
			List<string> listSaved=new List<string>();
			List<string> listFailed=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US",false);
					DocScreenshotDb.Create(dbName);
					DocSampleData docSampleData=DocSampleData.Insert();
					FormOpenDental.PatNumCur=docSampleData.PatNumSelected;
					AddRows();
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach(float scale in new[] { 1f,1.5f }) {
							foreach((string name,Func<FormODBase> funcMake) in new (string,Func<FormODBase>)[] { ("edit-appointment",() => new FormApptEdit(docSampleData.AptNumSelected)),
								("confirmation-list",() => new FormConfirmList()),("unscheduled-list",() => new FormUnsched()),("planned-tracker",() => new FormTrackNext()),("asap-list",() => new FormASAP()),
								("lab-cases",() => new FormLabCases()),
								("schedule",() => new FormSchedule()),("edit-day",() => new FormScheduleDayEdit(GetWorkday())) })
							{
								string Name(string state) => name+"-"+state+"-"+(int)Math.Round(scale*100);
								DocScreenshots.Save(folder,Name("before"),listSaved,listFailed,() => FB3Gallery.DrawDialogAt(funcMake(),scale));
								if(name=="unscheduled-list") {
									DocScreenshots.Save(folder,Name("changed"),listSaved,listFailed,() => FB3Gallery.DrawDialogAt(funcMake(),scale,form => {
										GridOD grid=(GridOD)typeof(FormUnsched).GetField("grid",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(form)!;
										grid.Title+=" - something changed at 10:42 AM; Refresh shows it";//as ApiListWindow says it (AppointmentListsTests)
										DocScreenshots.Settle();
									}));
								}
								DocScreenshots.Save(folder,Name("loading"),listSaved,listFailed,() => DrawFromApi(funcMake,scale,isWaiting:true));
								DocScreenshots.Save(folder,Name("no-answer"),listSaved,listFailed,() => DrawFromApi(funcMake,scale,isWaiting:false));
							}
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
					}
				},TimeSpan.FromMinutes(20));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				FormOpenDental.PatNumCur=0;
				DocScreenshotDb.Drop(dbName);
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
		}

		///<summary>Rows for each list, of the practice's own patients.</summary>
		private static void AddRows() {
			List<Appointment> listAppointments=OpenPmsDentalBusiness.Crud.AppointmentCrud.SelectMany("SELECT * FROM appointment WHERE ProcDescript!='' ORDER BY AptNum");
			long defNumStatus=Defs.GetDefsForCategory(DefCat.RecallUnschedStatus,true)[0].DefNum;
			int idx=0;
			long Add(ApptStatus apptStatus,DateTime dateTime,string note,ApptPriority apptPriority=ApptPriority.Normal) {
				Appointment appointment=listAppointments[idx++%listAppointments.Count];
				appointment.AptStatus=apptStatus;
				appointment.AptDateTime=dateTime;
				appointment.Note=note;
				appointment.Priority=apptPriority;
				appointment.UnschedStatus=apptStatus.In(ApptStatus.UnschedList,ApptStatus.Planned) ? defNumStatus : 0;
				return OpenPmsDentalBusiness.Crud.AppointmentCrud.Insert(appointment);
			}
			DateTime dateToday=DateTime.Today;
			Add(ApptStatus.UnschedList,dateToday.AddDays(-20).AddHours(9),"Will call back after the holidays.");
			Add(ApptStatus.UnschedList,dateToday.AddDays(-12).AddHours(14),"");
			Add(ApptStatus.Planned,dateToday.AddDays(-8),"Ask for a morning.");
			Add(ApptStatus.Planned,dateToday.AddDays(-5),"");
			Add(ApptStatus.Scheduled,dateToday.AddDays(9).AddHours(10),"Any time before noon.",ApptPriority.ASAP);
			Add(ApptStatus.Scheduled,dateToday.AddDays(11).AddHours(15),"",ApptPriority.ASAP);
			long aptNumLab=Add(ApptStatus.Scheduled,dateToday.AddDays(1).AddHours(8),"");
			Add(ApptStatus.Scheduled,dateToday.AddDays(1).AddHours(10),"Needs an interpreter.");
			Add(ApptStatus.Scheduled,dateToday.AddDays(1).AddHours(13),"");
			long laboratoryNum=OpenPmsDentalBusiness.Crud.LaboratoryCrud.Insert(new Laboratory { Description="Sample Lab",Phone="555-0150" });
			OpenPmsDentalBusiness.Crud.LabCaseCrud.Insert(new LabCase { PatNum=OpenPmsDentalBusiness.Crud.AppointmentCrud.SelectOne(aptNumLab).PatNum,AptNum=aptNumLab,LaboratoryNum=laboratoryNum,
				ProvNum=Providers.GetProv(1).ProvNum,DateTimeSent=dateToday.AddDays(-3).AddHours(16),Instructions="Shade A2",InvoiceNum="" });
			//The month's hours: two employees with the same first name, and a note
			long employeeNumFirst=OpenPmsDentalBusiness.Crud.EmployeeCrud.Insert(new Employee { FName="Robin",LName="Example" });
			long employeeNumSecond=OpenPmsDentalBusiness.Crud.EmployeeCrud.Insert(new Employee { FName="Robin",LName="Sampleton" });
			Employees.RefreshCache();
			List<Provider> listProviders=Providers.GetDeepCopy(true);
			void AddHours(DateTime date,ScheduleType scheduleType,double start,double stop,long provNum=0,long employeeNum=0,string note="") {
				OpenPmsDentalBusiness.Crud.ScheduleCrud.Insert(new Schedule { SchedDate=date,SchedType=scheduleType,StartTime=TimeSpan.FromHours(start),StopTime=TimeSpan.FromHours(stop),ProvNum=provNum,
					EmployeeNum=employeeNum,Note=note });
			}
			for(DateTime date=dateToday.AddDays(1-dateToday.Day);date.Month==dateToday.Month;date=date.AddDays(1)) {
				if(date.DayOfWeek==DayOfWeek.Saturday || date.DayOfWeek==DayOfWeek.Sunday) {
					continue;
				}
				AddHours(date,ScheduleType.Provider,8,12,listProviders[0].ProvNum);
				AddHours(date,ScheduleType.Provider,13,17,listProviders[0].ProvNum);
				AddHours(date,ScheduleType.Employee,8,12,employeeNum:employeeNumFirst);
				AddHours(date,ScheduleType.Employee,13,17,employeeNum:employeeNumFirst);
				AddHours(date,ScheduleType.Employee,9,14.5,employeeNum:employeeNumSecond);
			}
			AddHours(GetWorkday(),ScheduleType.Practice,0,0,note:"Staff meeting at noon");
		}

		///<summary>The first Monday of the month.</summary>
		private static DateTime GetWorkday() {
			DateTime date=DateTime.Today.AddDays(1-DateTime.Today.Day);
			return date.AddDays((8-(int)date.DayOfWeek)%7);
		}

		///<summary>The window itself asks, and the API has not answered yet, or does not answer at all.</summary>
		private static Bitmap DrawFromApi(Func<FormODBase> funcMake,float scale,bool isWaiting) {
			ApiScreenSurroundings.FuncGetStreamOverride=async cancellationToken => {
				if(isWaiting) {
					await System.Threading.Tasks.Task.Delay(Timeout.Infinite,cancellationToken);
				}
				throw new ApiUnavailableException("","The OpenPMS API does not answer.");
			};
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim(!isWaiting);
			ApiRows.FuncGetSessionOverride=() => {//Edit Day asks without the stream
				manualResetEventSlim.Wait();
				throw new ApiUnavailableException("","The OpenPMS API does not answer.");
			};
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Appointments;
			try {
				return FB3Gallery.DrawDialogAt(funcMake(),scale,form => {
					DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(700);//the notice waits a moment before it shows
					while(DateTime.Now<dateTimeEnd) {
						DocScreenshots.Settle();
						Thread.Sleep(20);
					}
				});
			}
			finally {
				manualResetEventSlim.Set();
				ApiRouting.FuncIsReadRoutedOverride=null;
				ApiScreenSurroundings.FuncGetStreamOverride=null;
				ApiRows.FuncGetSessionOverride=null;
			}
		}
	}
}
