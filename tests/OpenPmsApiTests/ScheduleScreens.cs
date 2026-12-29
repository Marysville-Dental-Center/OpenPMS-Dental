// READS-S2 (docs/specs/api-reads.md, sections 1.1 and 15.4): the schedule's screens for their budgets (ReadBudgets.tsv): a day, a week, and Edit Appointment over a day. The program's own open schedule asks and
// takes the answers, on a thread that stands for the window's; the drawing itself is the same both ways and is not measured. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Threading;
using CodeBase;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	internal static class ScheduleScreens {
		private const int APPOINTMENTS_A_DAY=40;
		private const int DAYS=14;
		private static readonly DateTime _date=new DateTime(2026,12,28);//a Monday
		private static readonly ConditionalWeakTable<ReadRig,Schedule> _conditionalWeakTable=new ConditionalWeakTable<ReadRig,Schedule>();

		public static IEnumerable<ReadScreen> GetAll() {
			yield return new ReadScreen("A day of the schedule",x => Of(x).Show(1,1),x => Of(x).ReadDirect(1,1)) { Prepare=x => Of(x).Show(0,1) };
			yield return new ReadScreen("A week of the schedule",x => Of(x).Show(7,7),x => Of(x).ReadDirect(7,7)) { Prepare=x => Of(x).Show(0,1) };
			yield return new ReadScreen("Edit Appointment, closed without saving",x => Of(x).Show(0,1),_ => { }) { Prepare=x => Of(x).Show(0,1),Settle=x => Of(x).Settle() };
			yield return new ReadScreen("Edit Appointment, OK, until the schedule is right",x => Of(x).Edit(isFromSchedule:true),x => {
				Of(x).Edit(isFromSchedule:false);
				Of(x).ReadDirect(0,1);
			}) { Prepare=x => { Of(x).Show(1,1); Of(x).Show(0,1); },Settle=x => Of(x).Settle(),IsSave=x => x.Method=="POST" && x.PathAndQuery.EndsWith("/appointments/SaveEdit",StringComparison.Ordinal) };
		}

		private static Schedule Of(ReadRig readRig) {
			return _conditionalWeakTable.GetValue(readRig,x => new Schedule(x));
		}

		///<summary>Two weeks of a practice, served by the rig's stand-in, and where times are taken also in a scratch database behind the rig's relay.</summary>
		private sealed class Schedule {
			private readonly BlockingCollection<Action> _blockingCollection=new BlockingCollection<Action>();
			private readonly AppointmentPeriodScreen _appointmentPeriodScreen;
			private readonly FakeSetupListsApi _fakeSetupListsApi=new FakeSetupListsApi();
			private readonly List<long> _listOpNums=new List<long>();
			private long _provNum=3;
			private int _countEdits;

			public Schedule(ReadRig readRig) {
				string dbName="";
				if(readRig.Database!="") {
					dbName=ScratchDb.NewName();
					readRig.ListAtEnd.Add(() => {
						ScratchDb.Drop(dbName);
						B.Prefs.ClearCache();//the other tests of this assembly have no database
					});
					if(!B.Prefs.DictIsNull()) {
						B.Prefs.ClearCache();
					}
					ScratchDb.Create(dbName);
					B.Cache.Refresh(B.InvalidType.AllLocal);
					_provNum=B.Crud.ProviderCrud.Insert(new B.Provider { Abbr="DocS",LName="Sample",FName="Dana" });
				}
				bool isPrefsFilled=B.Prefs.DictIsNull();
				if(isPrefsFilled) {
					B.Prefs.FillCacheFromTable(B.Crud.PrefCrud.ListToTable(Enum.GetNames(typeof(B.PrefName)).Select(x => new B.Pref { PrefName=x,ValueString="0" }).ToList()));
				}
				if(dbName=="") {
					B.Defs.FillCacheFromTable(B.Crud.DefCrud.ListToTable(new List<B.Def>(),"Def"));
					B.Providers.FillCacheFromTable(B.Crud.ProviderCrud.ListToTable(new List<B.Provider>()));
					B.Clinics.FillCacheFromTable(B.Crud.ClinicCrud.ListToTable(new List<B.Clinic>()));
				}
				B.Security.CurUser=new B.Userod { UserNum=7,UserName="Example" };
				for(int i=0;i<4;i++) {
					_listOpNums.Add(dbName=="" ? i+1 : B.Crud.OperatoryCrud.Insert(new B.Operatory { OpName="Room "+i,Abbrev="R"+i,ItemOrder=90+i }));
				}
				PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
				ApiRows.FuncGetSessionOverride=() => readRig.Session;
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Appointments || x==ApiArea.Procedures;
				readRig.Server.SetupLists=_fakeSetupListsApi;
				PeriodPractice periodPractice=new PeriodPractice(readRig.Server,_fakeSetupListsApi);
				foreach(string part in new[] { "Employees","Providers","WaitingRoom" }) {
					periodPractice.DictParts[part]=new JsonArray();
				}
				_fakeSetupListsApi.Serve(ApiOperations.SaveAppointmentEdit,call => {
					JsonObject stored=_fakeSetupListsApi.Documents[AppointmentsApiKit.PathOf((long)call.Body["AptNum"]!)];
					stored["Note"]=call.Body["Appointment"]!["Note"]!.DeepClone();
					periodPractice.Change();
					return new JsonObject { ["Appointment"]=stored.DeepClone(),["Placement"]="Kept",["DeletedAptNums"]=new JsonArray(),["ProcNumsCompleted"]=new JsonArray(),["ProcNumsScheduled"]=new JsonArray(),
						["ProcNumsElsewhere"]=new JsonArray(),["Warnings"]=new JsonArray() };
				},call => AppointmentsApiKit.PathOf((long)call.Body["AptNum"]!));
				List<B.Appointment> listAppointments=new List<B.Appointment>();
				for(int i=0;i<DAYS*APPOINTMENTS_A_DAY;i++) {
					long patNum=i%200+1;
					B.Appointment appointment=AppointmentsApiKit.MakeAppointment(i+1,x => {
						x.PatNum=patNum;
						x.ProvNum=_provNum;
						x.Op=_listOpNums[i%_listOpNums.Count];
						x.AptDateTime=_date.AddDays(i/APPOINTMENTS_A_DAY).AddHours(8).AddMinutes(i%APPOINTMENTS_A_DAY/_listOpNums.Count*50);
						x.Note="Sample note";
					});
					listAppointments.Add(appointment);
					_fakeSetupListsApi.Documents[AppointmentsApiKit.PathOf(appointment.AptNum)]=ApiRowValues.ToJson(ApiRowTables.Get<B.Appointment>(),appointment);
				}
				if(dbName!="") {
					for(int i=0;i<200;i++) {
						B.Patient patient=new B.Patient { LName="Sampleton",FName="Sam",PatStatus=B.PatientStatus.Patient,PriProv=_provNum,Birthdate=new DateTime(1980,3,4) };
						patient.PatNum=B.Crud.PatientCrud.Insert(patient);
						patient.Guarantor=patient.PatNum;
						B.Crud.PatientCrud.Update(patient);
						foreach(B.Appointment appointment in listAppointments.Where(x => x.PatNum==i+1).Select(x => x.Copy()).ToList()) {
							appointment.PatNum=patient.PatNum;
							B.Crud.AppointmentCrud.Insert(appointment);
						}
					}
					new DataConnection().SetDb(readRig.Database,ScratchDb.GetDatabase(dbName),"root","","","",DatabaseType.MySql,true,DevDbTls.GetSslCa("127.0.0.1"));
				}
				ApiEventStream apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
				apiEventStream.History.NotePosition(new ApiEventPosition("s1",periodPractice.Num,DateTimeOffset.Now),out _);
				_appointmentPeriodScreen=new AppointmentPeriodScreen(new ApiScreenSurroundings { FuncGetStream=_ => System.Threading.Tasks.Task.FromResult(apiEventStream),FuncGetSignIn=() => 1,
					FuncGetTimeZone=() => TimeZoneInfo.Local,ActionInvoke=_blockingCollection.Add },_ => { },(x,ex) => { });
				readRig.ListAtEnd.Add(() => {
					_appointmentPeriodScreen.Dispose();
					apiEventStream.Dispose();
					PracticeClock.FuncGetPracticeTimeOverride=null;
					ApiRows.FuncGetSessionOverride=null;
					ApiRouting.FuncIsRoutedOverride=null;
					B.Security.CurUser=null;
					if(isPrefsFilled) {
						B.Prefs.ClearCache();
					}
					B.Defs.ClearCache();
					B.Providers.ClearCache();
					B.Clinics.ClearCache();
				});
			}

			private void RunUntil(Func<bool> func,TimeSpan timeSpan) {
				System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
				while(!func()) {
					Assert.IsTrue(stopwatch.Elapsed<timeSpan,"The schedule was not shown.");
					if(_blockingCollection.TryTake(out Action? action,50)) {
						action();
					}
				}
			}

			public void Show(int day,int countDays) {
				_appointmentPeriodScreen.Ask(new AppointmentPeriodQuestion(_date.AddDays(day),_date.AddDays(day+countDays-1)) { OperatoryNums=_listOpNums,
					Parts=AppointmentPeriodParts.Appointments|AppointmentPeriodParts.Schedules|AppointmentPeriodParts.Employees|AppointmentPeriodParts.Providers|AppointmentPeriodParts.WaitingRoom });
				RunUntil(() => _appointmentPeriodScreen.State==ScreenLoadState.Shown,TimeSpan.FromSeconds(30));
			}

			///<summary>A call that comes late is a call too.</summary>
			public void Settle() {
				System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
				RunUntil(() => stopwatch.ElapsedMilliseconds>3000,TimeSpan.FromSeconds(10));
			}

			///<summary>The window's OK, until the schedule shows it. isFromSchedule: with the schedule's version and its scope, as the program does now.</summary>
			public void Edit(bool isFromSchedule) {
				B.Appointment appointmentStored=_appointmentPeriodScreen.Shown!.DictRows[1].Appointment.Copy();
				if(!isFromSchedule) {
					appointmentStored.ETagShown="";
				}
				B.Appointment appointment=appointmentStored.Copy();
				string note="Sample note "+(++_countEdits);
				appointment.Note=note;
				using(ApiSaveScope.For(isFromSchedule ? _appointmentPeriodScreen.Saved : null)) {
					AppointmentEdits.Save(new AppointmentEditSave(appointment,appointmentStored) { ProcNums=new List<long>() },null);
				}
				if(isFromSchedule) {
					RunUntil(() => _appointmentPeriodScreen.Shown!.DictRows[1].Appointment.Note==note,TimeSpan.FromSeconds(30));
				}
			}

			///<summary>What the module reads from the database for these days (RefreshModuleDataPeriod).</summary>
			public void ReadDirect(int day,int countDays) {
				DateTime dateStart=_date.AddDays(day);
				DateTime dateEnd=dateStart.AddDays(countDays-1);
				B.Schedules.GetPeriodEmployeeSchedTable(dateStart,dateEnd,0);
				B.Schedules.GetPeriodProviderSchedTable(dateStart,dateEnd,0);
				B.Schedules.GetPeriodSchedule(dateStart,dateEnd,_listOpNums,false);
				B.Appointments.GetPeriodWaitingRoomTable(DateTime.Now);
				DataTable table=B.Appointments.GetPeriodApptsTable(dateStart,dateEnd,0,false,null,_listOpNums,new List<long> { _provNum },allowRunQueryOnNoOps:false);
				B.Appointments.GetApptFields(table);
				B.Appointments.GetPatFields(table.Select().Select(x => B.PIn.Long(x["PatNum"].ToString())).ToList());
				Assert.AreEqual(countDays*APPOINTMENTS_A_DAY,table.Rows.Count);
			}
		}
	}

	///<summary>The faults of the program that the schedule's new reads leave behind (docs/port-notes/READS-S2.md, part D). The production and the bars themselves: AppointmentsModuleTests.</summary>
	[TestClass]
	public class ScheduleRulesTests {
		private static DataRow MakeRow(string aptDateTime,string insColor1,string insColor2) {
			DataTable table=new DataTable();
			foreach(string column in new[] { "AptDateTime","insColor1","insColor2" }) {
				table.Columns.Add(column);
			}
			table.Rows.Add(aptDateTime,insColor1,insColor2);
			return table.Rows[0];
		}

		[TestMethod]
		public void AnAppointmentOnThePinboard_IsOfTheDaysShown_OnlyWithItsDate() {
			DateTime dateStart=new DateTime(2026,12,28);
			DateTime dateEnd=new DateTime(2027,1,1);
			string ToText(DateTime dateTime) {
				return B.POut.DateT(dateTime,false);
			}
			Assert.IsTrue(OpenPmsDental.UI.ControlApptPanel.IsOnDays(MakeRow(ToText(dateStart),"",""),dateStart,dateEnd));
			Assert.IsTrue(OpenPmsDental.UI.ControlApptPanel.IsOnDays(MakeRow(ToText(dateEnd.AddHours(23)),"",""),dateStart,dateEnd));
			Assert.IsFalse(OpenPmsDental.UI.ControlApptPanel.IsOnDays(MakeRow(ToText(dateEnd.AddDays(1)),"",""),dateStart,dateEnd));
			Assert.IsFalse(OpenPmsDental.UI.ControlApptPanel.IsOnDays(MakeRow(ToText(dateStart.AddMinutes(-1)),"",""),dateStart,dateEnd));
			Assert.IsFalse(OpenPmsDental.UI.ControlApptPanel.IsOnDays(MakeRow(ToText(DateTime.MinValue),"",""),dateStart,dateEnd),"One without a time.");
		}

		///<summary>By the plan, not by the carrier's name: with a translated label, or with two carriers of one name, it was another one's color or none.</summary>
		[TestMethod]
		public void TheBubblesInsuranceColor_IsThatOfThePlansOwnCarrier() {
			System.Drawing.Color colorA=System.Drawing.Color.FromArgb(255,200,40,40);
			System.Drawing.Color colorB=System.Drawing.Color.FromArgb(255,40,40,200);
			string a=colorA.ToArgb().ToString();
			string b=colorB.ToArgb().ToString();
			Assert.AreEqual(colorA,OpenPmsDental.UI.ControlApptPanel.GetInsuranceColor(MakeRow("",a,b),2,0));
			Assert.AreEqual(colorB,OpenPmsDental.UI.ControlApptPanel.GetInsuranceColor(MakeRow("",a,b),2,1));
			Assert.AreEqual(colorB,OpenPmsDental.UI.ControlApptPanel.GetInsuranceColor(MakeRow("","",b),1,0),"The secondary insurance alone.");
			Assert.AreEqual(System.Drawing.Color.Empty,OpenPmsDental.UI.ControlApptPanel.GetInsuranceColor(MakeRow("","",""),1,0));
			Assert.AreEqual(System.Drawing.Color.Empty,OpenPmsDental.UI.ControlApptPanel.GetInsuranceColor(MakeRow("",System.Drawing.Color.Black.ToArgb().ToString(),""),1,0));
		}
	}
}
