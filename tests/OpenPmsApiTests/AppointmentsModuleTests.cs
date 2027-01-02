// READS-S2 (docs/specs/api-reads.md, section 15; docs/port-notes/READS-S2.md): the Appointments module itself, with a scratch database and the stand-in of the API: a day looks the same, to the pixel, read
// from either; while a day is on its way nothing can be done with the one before; a move, a drop on the pinboard and a filled pinboard cost what the budget says. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AppointmentsModuleTests {
		///<summary>Opt-in: a folder for the pictures of the module while a day is on its way.</summary>
		private const string VARIABLE_FOLDER="OPMS_SCHEDULE_GALLERY";
		private static readonly string _dbName=ScratchDb.NewName();
		private static readonly DateTime _date=DateTime.Today.AddDays(20);
		private static string? _skipReason;
		private static string _folderTemp="";
		private static long _apptViewNum;
		private static long _opNumA;
		private static long _opNumB;
		private static long _provNum;
		private static readonly Dictionary<string,Appointment> _dictAppointments=new Dictionary<string,Appointment>();
		private static readonly Dictionary<long,Patient> _dictPatients=new Dictionary<long,Patient>();

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsSchedule").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,true);
			Cache.Refresh(InvalidType.AllLocal);
			_provNum=OpenPmsDentalBusiness.Crud.ProviderCrud.Insert(new Provider { Abbr="DocS",LName="Sample",FName="Dana",ProvColor=Color.FromArgb(255,190,220,240),OutlineColor=Color.FromArgb(255,20,60,120),
				DateTerm=DateTime.MinValue });
			_opNumA=OpenPmsDentalBusiness.Crud.OperatoryCrud.Insert(new Operatory { OpName="Room A",Abbrev="A",ItemOrder=90 });
			_opNumB=OpenPmsDentalBusiness.Crud.OperatoryCrud.Insert(new Operatory { OpName="Room B",Abbrev="B",ItemOrder=91 });
			_apptViewNum=OpenPmsDentalBusiness.Crud.ApptViewCrud.Insert(new ApptView { Description="Example",RowsPerIncr=2,ApptTimeScrollStart=TimeSpan.FromHours(8) });
			foreach(long opNum in new[] { _opNumA,_opNumB }) {
				OpenPmsDentalBusiness.Crud.ApptViewItemCrud.Insert(new ApptViewItem { ApptViewNum=_apptViewNum,OpNum=opNum });
			}
			OpenPmsDentalBusiness.Crud.ApptViewItemCrud.Insert(new ApptViewItem { ApptViewNum=_apptViewNum,ProvNum=_provNum });
			byte order=0;
			foreach(string element in new[] { "PatientName","Procs","Note","Production" }) {
				OpenPmsDentalBusiness.Crud.ApptViewItemCrud.Insert(new ApptViewItem { ApptViewNum=_apptViewNum,ElementDesc=element,ElementOrder=order++,ElementColor=Color.Black });
			}
			Cache.Refresh(InvalidType.AllLocal);
			foreach((string name,double hour,int days,long opNum) in new[] { ("Anna",9,0,_opNumA),("Ben",10.5,0,_opNumB),("Cleo",9,1,_opNumA),("Dora",14,30,_opNumB) }) {
				Patient patient=new Patient { LName="Sampleton",FName=name,PatStatus=PatientStatus.Patient,PriProv=_provNum,Birthdate=new DateTime(1980,3,4) };
				patient.PatNum=OpenPmsDentalBusiness.Crud.PatientCrud.Insert(patient);
				patient.Guarantor=patient.PatNum;
				OpenPmsDentalBusiness.Crud.PatientCrud.Update(patient);
				_dictPatients[patient.PatNum]=Patients.GetPat(patient.PatNum);
				Appointment appointment=new Appointment { PatNum=patient.PatNum,AptStatus=ApptStatus.Scheduled,AptDateTime=_date.AddDays(days).AddHours(hour),Op=opNum,ProvNum=_provNum,Pattern="//XXXXXX//",
					PatternSecondary="",ProcDescript="Exam",ProcsColored="",Note="Sample note",ProvBarText="",Confirmed=Defs.GetDefsForCategory(DefCat.ApptConfirmed,true)[0].DefNum };
				appointment.AptNum=OpenPmsDentalBusiness.Crud.AppointmentCrud.Insert(appointment);
				_dictAppointments[name]=OpenPmsDentalBusiness.Crud.AppointmentCrud.SelectOne(appointment.AptNum);
			}
			ComputerPrefs.LocalComputer.ApptViewNum=_apptViewNum;
			ComputerPrefs.Update(ComputerPrefs.LocalComputer);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
		}
		#endregion The practice

		#region The rig
		///<summary>The module in a window far off the screen, with both ways to read.</summary>
		private sealed class ModuleRig:IDisposable {
			private readonly Form _form=new Form { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false,ClientSize=new Size(1500,900) };
			public readonly ControlAppt Module=new ControlAppt { Dock=DockStyle.Fill };
			public readonly AppointmentsApiKit? Kit;
			public readonly PeriodPractice? Practice;
			public readonly ControlApptPanel Panel;
			public readonly PinBoard PinBoard_;
			///<summary>What the module asked for until today was shown.</summary>
			public readonly List<string> ListCallsAtStart=new List<string>();

			public ModuleRig(bool isApi) {
				ScratchDb.Connect(_dbName);
				if(isApi) {
					Kit=new AppointmentsApiKit();
					Practice=new PeriodPractice(Kit.Server,Kit.Api);
					ApiEventStream apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
					apiEventStream.History.NotePosition(new ApiEventPosition("s1",Practice.Num,DateTimeOffset.Now),out _);
					ApiScreenSurroundings.FuncGetStreamOverride=_ => System.Threading.Tasks.Task.FromResult(apiEventStream);
					PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Appointments;
					foreach(Appointment appointment in _dictAppointments.Values) {
						Kit.Api.Documents[AppointmentsApiKit.PathOf(appointment.AptNum)]=ApiRowValues.ToJson(ApiRowTables.Get<Appointment>(),appointment);
					}
					foreach(string part in new[] { "Employees","Providers","LabCases","WaitingRoom" }) {
						Practice.DictParts[part]=new System.Text.Json.Nodes.JsonArray();
					}
					Kit.Api.Documents["/userodapptviews"]=new System.Text.Json.Nodes.JsonObject { ["Items"]=new System.Text.Json.Nodes.JsonArray(),["Next"]=null,
						["ServerDateTime"]="2026-12-28T09:00:00Z" };//none, as in the scratch database: this computer's view is shown
					Practice.DictParts["ProductionGoal"]=System.Text.Json.Nodes.JsonValue.Create(0m);
					Practice.FuncGetPatient=patNum => new AppointmentPeriodPatient { PatNum=patNum,Guarantor=patNum,LName=_dictPatients[patNum].LName,FName=_dictPatients[patNum].FName,
						Birthdate=new DateOnly(1980,3,4),AgeYears=46,AgeMonths=0 };
				}
				Security.CurUser=Userods.GetFirstOrDefault(x => !x.IsHidden);
				_form.Controls.Add(Module);
				Panel=WindowRig.Get<ControlApptPanel>(Module,"contrApptPanel");
				PinBoard_=WindowRig.Get<PinBoard>(Module,"pinBoard");
				_form.Show();
				Module.InitializeOnStartup();
				Module.ModuleSelected(0L);//as the program opens it: today, with the view's own start time
				WaitUntil(() => !Panel.IsContentOld,"today");
				Pump(100);
				if(isApi) {
					ListCallsAtStart=GetCalls();
				}
				Kit?.Server.ClearRequests();
			}

			public void WaitUntil(Func<bool> func,string what) {
				DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
				while(!func()) {
					Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what);
					Application.DoEvents();
					Thread.Sleep(5);
				}
			}

			public void Pump(int ms) {
				DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(ms);
				while(DateTime.Now<dateTimeEnd) {
					Application.DoEvents();
					Thread.Sleep(5);
				}
			}

			public void ShowDay(DateTime date,bool isWaiting=true) {
				Module.ModuleSelected(date);
				if(isWaiting) {
					WaitUntil(() => !Panel.IsContentOld,"the day");
					Pump(100);
				}
			}

			public List<string> GetCalls() {
				return Kit!.Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Split('?')[0].Substring("/api/v1".Length)).ToList();
			}

			public Bitmap Draw(Control control) {
				Bitmap bitmap=new Bitmap(control.Width,control.Height);
				typeof(ControlApptPanel).GetField("_penTimeLine",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(Panel,new Pen(Color.Transparent));//the line of the time moves between two pictures
				control.DrawToBitmap(bitmap,new Rectangle(Point.Empty,control.Size));
				return bitmap;
			}

			public string[] GetNames() {
				return Panel.TableAppointments.Rows.Cast<DataRow>().Select(x => x["patientName"].ToString()!.Trim()).OrderBy(x => x,StringComparer.Ordinal).ToArray();
			}

			public void Dispose() {
				_form.Dispose();
				ApiScreenSurroundings.FuncGetStreamOverride=null;
				PracticeClock.FuncGetPracticeTimeOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				Kit?.Dispose();
			}
		}

		private static string Compare(Bitmap bitmapA,Bitmap bitmapB) {
			if(bitmapA.Size!=bitmapB.Size) {
				return "sizes "+bitmapA.Size+" and "+bitmapB.Size;
			}
			int count=0;
			Rectangle rectangle=Rectangle.Empty;
			for(int y=0;y<bitmapA.Height;y++) {
				for(int x=0;x<bitmapA.Width;x++) {
					if(bitmapA.GetPixel(x,y)!=bitmapB.GetPixel(x,y)) {
						count++;
						rectangle=count==1 ? new Rectangle(x,y,1,1) : Rectangle.Union(rectangle,new Rectangle(x,y,1,1));
					}
				}
			}
			return count==0 ? "" : count+" pixels differ, within "+rectangle;
		}
		#endregion The rig

		///<summary>The day, its labels and its grids: the same picture from the database and from the answer.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ADay_LooksTheSame_FromTheDatabase_AndFromTheApi() {
			WindowRig.Run(() => {
				using(ModuleRig moduleRigFirst=new ModuleRig(isApi:false)) {//the first picture of a process differs from its own second one in ten pixels above the operatories' names
					moduleRigFirst.ShowDay(_date);
					moduleRigFirst.Draw(moduleRigFirst.Module).Dispose();
				}
				string difference="";
				for(int i=0;i<3;i++) {//the red line of the present time moves with the clock, by a row of pixels about twice a minute: between the two pictures too. Any other difference is there each time
					List<Bitmap> listBitmaps=new List<Bitmap>();
					foreach(bool isApi in new[] { false,true }) {
						using ModuleRig moduleRig=new ModuleRig(isApi);
						moduleRig.ShowDay(_date);
						CollectionAssert.AreEqual(new[] { "Sampleton, Anna","Sampleton, Ben" },moduleRig.GetNames());
						listBitmaps.Add(moduleRig.Draw(moduleRig.Module));
						SavePicture(moduleRig,isApi ? "schedule-from-the-api" : "schedule-from-the-database");
						if(isApi) {
							CollectionAssert.AreEqual(new[] { "GET /appointments/Period" },moduleRig.GetCalls());
						}
					}
					difference=Compare(listBitmaps[0],listBitmaps[1]);
					listBitmaps.ForEach(x => x.Dispose());
					if(difference=="") {
						break;
					}
				}
				Assert.AreEqual("",difference);
			});
		}

		///<summary>Another day is chosen while the API is slow: the program goes on at once, the old day takes no click, then the text stands there, and then the day.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhileADayIsOnItsWay_TheOldOneTakesNoClick_AndTheWindowDoesNotWait() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.ShowDay(_date);
				moduleRig.Panel.SelectedAptNum=_dictAppointments["Anna"].AptNum;
				using ManualResetEventSlim holdReads=new ManualResetEventSlim();
				moduleRig.Practice!.HoldReads=holdReads;
				System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
				moduleRig.ShowDay(_date.AddDays(1),isWaiting:false);
				Assert.IsTrue(stopwatch.ElapsedMilliseconds<5000,"It does not wait for the answer: "+stopwatch.ElapsedMilliseconds);
				Assert.IsTrue(moduleRig.Panel.IsContentOld);
				int countClicked=0;
				moduleRig.Panel.ApptDoubleClicked+=(sender,e) => countClicked++;
				typeof(ControlApptPanel).GetMethod("OnDoubleClick",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(moduleRig.Panel,new object[] { EventArgs.Empty });
				Assert.AreEqual(0,countClicked);
				moduleRig.Pump(1500);
				Assert.AreEqual("Loading...",WindowRig.Get<string>(moduleRig.Panel,"_textNotice"));
				SavePicture(moduleRig,"schedule-loading");
				holdReads.Set();
				moduleRig.WaitUntil(() => !moduleRig.Panel.IsContentOld,"the day");
				CollectionAssert.AreEqual(new[] { "Sampleton, Cleo" },moduleRig.GetNames());
				//No answer at all
				moduleRig.Practice.HoldReads=null;
				moduleRig.Practice.IsDown=true;
				moduleRig.ShowDay(_date.AddDays(2),isWaiting:false);
				moduleRig.WaitUntil(() => WindowRig.Get<string>(moduleRig.Panel,"_textNotice").StartsWith("The schedule cannot be shown now.",StringComparison.Ordinal),"the reason");
				SavePicture(moduleRig,"schedule-no-answer");
				moduleRig.Practice.IsDown=false;
				moduleRig.WaitUntil(() => !moduleRig.Panel.IsContentOld,"the day, by itself");
				Assert.AreEqual(0,moduleRig.GetNames().Length);
			});
		}

		///<summary>No answer about the patient who was just chosen: nobody is left in the module. The one before would get the appointment that is made next.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void APatientWhoIsNotRead_LeavesNobody_AndNotTheOneBefore() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Module.RefreshModuleDataPatient(_dictAppointments["Anna"].PatNum);
				Assert.AreEqual("Anna",WindowRig.Get<Patient>(moduleRig.Module,"_patient").FName);
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Appointments || x==ApiArea.Patients;
				moduleRig.ShowDay(_date);
				Func<ApiSession>? funcGetSession=ApiRows.FuncGetSessionOverride;
				ApiRows.FuncGetSessionOverride=() => throw new ApiException("getPatient",0,"","","No answer.");
				try {
					Assert.ThrowsExactly<ApiException>(() => moduleRig.Module.RefreshModuleDataPatient(_dictAppointments["Ben"].PatNum));
					Assert.IsNull(WindowRig.Get<Patient?>(moduleRig.Module,"_patient"));
					//The second click, with nobody in the module: the panel has selected the appointment already.
					moduleRig.Panel.SelectedAptNum=_dictAppointments["Ben"].AptNum;
					Assert.Throws<Exception>(() => WindowRig.CallWith(moduleRig.Module,"contrApptPanel_SelectedApptChanged",
						new ApptSelectedChangedEventArgs { PatNumNew=_dictAppointments["Ben"].PatNum,AptNumOld=-1,AptNumNew=_dictAppointments["Ben"].AptNum }));
					Assert.AreEqual(-1L,moduleRig.Panel.SelectedAptNum);
					Assert.IsFalse(WindowRig.Get<ToolBarOD>(moduleRig.Module,"toolBarMain").Buttons["Delete"].Enabled,"Nothing to delete.");
				}
				finally {
					ApiRows.FuncGetSessionOverride=funcGetSession;
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Appointments;
				}
				Assert.IsNull(WindowRig.Get<Patient?>(moduleRig.Module,"_patient"));
			});
		}

		///<summary>The program then shows every operatory; the question must say so, because the API has no appointments for a question without a view or operatories.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void APracticeWithoutAnyView_SeesEveryOperatory() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				DataTable table=ApptViews.GetTableFromCache(false);
				ApptViews.FillCacheFromTable(table.Clone());
				try {
					foreach(bool isApi in new[] { false,true }) {
						using ModuleRig moduleRig=new ModuleRig(isApi);
						moduleRig.ShowDay(_date);
						Assert.IsTrue(ApptViews.IsNoneView(moduleRig.Panel.ApptViewCur));
						CollectionAssert.AreEqual(new[] { "Sampleton, Anna","Sampleton, Ben" },moduleRig.GetNames(),"api: "+isApi);
						CollectionAssert.IsSubsetOf(new[] { _opNumA,_opNumB },moduleRig.Panel.ListOpsVisible.Select(x => x.OperatoryNum).ToArray());
						if(isApi) {
							Dictionary<string,string> dictQuery=ScreenPractice.ReadQuery(moduleRig.Kit!.Server.GetRequests().Single(x => x.PathAndQuery.Contains("/appointments/Period",StringComparison.Ordinal)).PathAndQuery.Split('?')[1]);
							Assert.AreEqual("0",dictQuery["ApptViewNum"]);
							Assert.IsFalse(dictQuery.ContainsKey("OperatoryNums"),"The API knows them, so the question stays short however many there are.");
						}
					}
				}
				finally {
					ApptViews.FillCacheFromTable(table);
				}
			});
		}

		///<summary>The handler of a drop, as the panel calls it: one save, no read of an appointment or of the day.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void MovingAnAppointment_IsOneCall_AndTheScheduleIsRight() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				PeriodRig.ServeSaves(moduleRig.Kit!,moduleRig.Practice!);
				moduleRig.ShowDay(_date);
				long aptNum=_dictAppointments["Anna"].AptNum;
				moduleRig.Panel.SelectedAptNum=aptNum;
				Appointment appointmentOld=moduleRig.Panel.FuncGetAppointment!(aptNum)!;
				Appointment appointment=appointmentOld.Copy();
				appointment.AptDateTime=_date.AddHours(13);
				appointment.Op=_opNumB;
				moduleRig.Kit!.Server.ClearRequests();
				WindowRig.CallWith(moduleRig.Module,"contrApptPanel_ApptMoved",new ApptMovedEventArgs { Appt=appointment,ApptOld=appointmentOld });
				moduleRig.Pump(500);
				Assert.AreEqual(1,moduleRig.GetCalls().Count,string.Join(", ",moduleRig.GetCalls()));
				Assert.AreEqual(_date.AddHours(13),PIn.DateT(moduleRig.Panel.TableAppointments.Select("AptNum='"+aptNum+"'")[0]["AptDateTime"].ToString()));
			});
		}

		///<summary>CLICKS: also when patients are read through the API. The patient on the screen is not read again, before or after; only a Yes to the question whether their status follows the operatory changes them.
		///</summary>
		[TestMethod]
		[Timeout(180000)]
		public void MovingAnAppointment_ReadsNoPatient_WhenTheyAreOnTheScreen() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				PeriodRig.ServeSaves(moduleRig.Kit!,moduleRig.Practice!);
				moduleRig.ShowDay(_date);
				Func<ApiArea,bool>? funcBefore=ApiRouting.FuncIsReadRoutedOverride;
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients || funcBefore!(x);
				try {
					long aptNum=_dictAppointments["Anna"].AptNum;
					Appointment appointmentOld=moduleRig.Panel.FuncGetAppointment!(aptNum)!;
					moduleRig.Module.RefreshModuleDataPatient(appointmentOld.PatNum);
					moduleRig.Panel.SelectedAptNum=aptNum;
					Appointment appointment=appointmentOld.Copy();
					appointment.AptDateTime=_date.AddHours(13);
					appointment.Op=_opNumB;
					moduleRig.Kit!.Server.ClearRequests();
					WindowRig.CallWith(moduleRig.Module,"contrApptPanel_ApptMoved",new ApptMovedEventArgs { Appt=appointment,ApptOld=appointmentOld });
					moduleRig.Pump(500);
					Assert.AreEqual("POST /appointments/"+aptNum+"/Move",string.Join(", ",moduleRig.GetCalls()));
				}
				finally {
					ApiRouting.FuncIsReadRoutedOverride=funcBefore;
				}
			});
		}

		///<summary>CLICKS: at the program's start the user's last view counts only for a user who is limited to clinics, in another clinic than this computer's: for the others it is not asked for.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AtTheStart_TheUsersLastView_IsNotAskedFor_WhereItDoesNotCount() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				Assert.IsFalse(Security.CurUser.ClinicIsRestricted);
				Assert.IsTrue(WindowRig.Get<bool>(moduleRig.Module,"_hasInitializedOnStartup"));
				Assert.IsTrue(moduleRig.ListCallsAtStart.Count>0);
				CollectionAssert.DoesNotContain(moduleRig.ListCallsAtStart,"GET /userodapptviews");
			});
		}

		///<summary>CLICKS: after Edit Appointment's save the patient on the screen is read again, and the window does not wait for it. The answer is held back until that is seen: this thread has no message loop, so
		///an answer comes back on another one, and could be there before the look. In the program it waits for the window's thread.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AfterASave_ThePatientOnTheScreen_IsReadBehind() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.ShowDay(_date);
				Func<ApiArea,bool>? funcBefore=ApiRouting.FuncIsReadRoutedOverride;
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients || funcBefore!(x);
				using ManualResetEventSlim holdPatient=new ManualResetEventSlim();
				try {
					long patNum=_dictAppointments["Anna"].PatNum;
					moduleRig.Module.RefreshModuleDataPatient(patNum);
					Patient patientShown=WindowRig.Get<Patient>(moduleRig.Module,"_patient");
					moduleRig.Kit!.Server.ClearRequests();
					moduleRig.Kit.Server.FuncRaw=x => {
						if(x.PathAndQuery.Split('?')[0]=="/api/v1/patients/"+patNum) {
							holdPatient.Wait(TimeSpan.FromSeconds(20));
						}
						return null;//the usual answer
					};
					moduleRig.Module.ModuleSelected(patNum,isPatientBehind:true);
					Assert.AreSame(patientShown,WindowRig.Get<Patient>(moduleRig.Module,"_patient"),"the window did not wait");
					holdPatient.Set();
					moduleRig.WaitUntil(() => !ReferenceEquals(patientShown,WindowRig.Get<Patient>(moduleRig.Module,"_patient")),"the patient");
					Assert.AreEqual(patNum,WindowRig.Get<Patient>(moduleRig.Module,"_patient").PatNum);
					Assert.AreEqual(1,moduleRig.GetCalls().Count(x => x=="GET /patients/"+patNum));
				}
				finally {
					holdPatient.Set();
					ApiRouting.FuncIsReadRoutedOverride=funcBefore;
				}
			});
		}

		///<summary>From a list, for an appointment of another day: it comes with the day, once, and the production of the day stays that of the day (port note, part D, 1).</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AnAppointmentOfAnotherDay_OnThePinboard_IsNoPartOfTheDay() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Practice!.FuncGetFacts=_ => new AppointmentInPeriod { Production=100m,NetProduction=100m };
				moduleRig.ShowDay(_date);
				string production=WindowRig.Get<Control>(moduleRig.Module,"textProduction").Text;
				Assert.AreNotEqual("",production);
				moduleRig.Kit!.Server.ClearRequests();
				typeof(ControlAppt).GetMethod("SendToPinBoardAptNums",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
					.Invoke(moduleRig.Module,new object[] { new List<long> { _dictAppointments["Dora"].AptNum } });
				moduleRig.WaitUntil(() => moduleRig.PinBoard_.ListPinBoardItems.Count==1,"the pinboard");
				moduleRig.Pump(300);
				CollectionAssert.AreEqual(new[] { "GET /appointments/Period" },moduleRig.GetCalls());
				Assert.AreEqual(3,moduleRig.Panel.TableAppointments.Rows.Count);
				Assert.AreEqual(production,WindowRig.Get<Control>(moduleRig.Module,"textProduction").Text);
				//It stays when another day is chosen, and that costs one call too
				moduleRig.Kit.Server.ClearRequests();
				moduleRig.ShowDay(_date.AddDays(1));
				Assert.AreEqual(1,moduleRig.PinBoard_.ListPinBoardItems.Count);
				CollectionAssert.AreEqual(new[] { "GET /appointments/Period" },moduleRig.GetCalls());
				CollectionAssert.AreEqual(new[] { "Sampleton, Cleo","Sampleton, Dora" },moduleRig.GetNames());
			});
		}

		///<summary>Ben's appointment in Room B, from 10:30, is made longer, to 14:30. Dora's in the same room is at 14:00 of a day a month later, and on the pinboard: it is not in the way, though its row is among
		///those of the day. Once it is of this day, it is.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ALongerAppointment_IsStoppedByThoseOfItsDay_NotByOneOnThePinboard() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Kit!.ServeOne(ApiOperations.ResizeAppointment,(call,stored) => moduleRig.Practice!.Change(),hasETag:true);
				Prefs.UpdateBoolNoCache(PrefName.ApptsAllowOverlap,false);
				Cache.Refresh(InvalidType.Prefs);
				try {
					moduleRig.ShowDay(_date);
					Appointment appointmentDora=_dictAppointments["Dora"].Copy();
					WindowRig.CallThis(moduleRig.Module,"SendToPinBoardAptNums",new List<long> { appointmentDora.AptNum });
					moduleRig.WaitUntil(() => moduleRig.PinBoard_.ListPinBoardItems.Count==1,"the pinboard");
					moduleRig.Pump(300);
					int GetLengthSaved() {
						DataRow dataRow=moduleRig.Panel.TableAppointments.Select("AptNum='"+appointmentDora.AptNum+"'").Single();
						Assert.AreEqual(appointmentDora.AptDateTime,PIn.DateT(dataRow["AptDateTime"].ToString()));
						moduleRig.Panel.SetScrollByTime(TimeSpan.FromHours(9));
						moduleRig.Kit!.Server.ClearRequests();
						ResizeOnSchedule(moduleRig.Panel,_dictAppointments["Ben"].AptNum,_opNumB,TimeSpan.FromHours(14.5));
						return moduleRig.Kit.GetBody()["Pattern"]!.ToString().Length;
					}
					Assert.AreEqual(48,GetLengthSaved(),"four hours, of five minutes each");
					moduleRig.Pump(300);
					appointmentDora.AptDateTime=_date.AddHours(14);
					moduleRig.Kit!.Api.Documents[AppointmentsApiKit.PathOf(appointmentDora.AptNum)]=ApiRowValues.ToJson(ApiRowTables.Get<Appointment>(),appointmentDora);
					moduleRig.Practice!.Change();
					moduleRig.Module.RefreshPeriodAnew();
					moduleRig.Pump(500);
					Assert.AreEqual(42,GetLengthSaved(),"until Dora's");
				}
				finally {
					Prefs.UpdateBoolNoCache(PrefName.ApptsAllowOverlap,true);
					Cache.Refresh(InvalidType.Prefs);
				}
			});
		}

		///<summary>Patients and procedures are read through the API as well. Returns how often each path was asked for, but for the schedule and what the pinboard shows.</summary>
		private static string GetCallsOf(ModuleRig moduleRig,Action action) {
			Func<ApiArea,bool>? funcBefore=ApiRouting.FuncIsReadRoutedOverride;
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients || x==ApiArea.Procedures || funcBefore!(x);
			try {
				action();
				moduleRig.Pump(1000);//what the window does not wait for
				return string.Join(" | ",moduleRig.GetCalls().Where(x => System.Text.RegularExpressions.Regex.IsMatch(x,"^POST |^GET /(patients|procedurelogs|appointments)(/[0-9]+(/Family)?)?$"))
					.Select(x => System.Text.RegularExpressions.Regex.Replace(x,"[0-9]+","N")).OrderBy(x => x,StringComparer.Ordinal));
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=funcBefore;
			}
		}

		///<summary>CLICKS: Set Complete asks for the procedures, which others can have changed, and saves; the patient follows in the background. It read the patient twice, the appointment before and after the save, and
		///the family. An appointment that was changed since it was drawn is read, and one that was moved, or has other procedures now, is not completed.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void SetComplete_AsksForTheProceduresAlone() {
			PrefName[] arrayPrefNames=new[] { PrefName.ApptAllowFutureComplete,PrefName.FutureTransDatesAllowed,PrefName.ApptAllowEmptyComplete };
			bool[] arrayBefore=arrayPrefNames.Select(x => PrefC.GetBool(x)).ToArray();
			foreach(PrefName prefName in arrayPrefNames) {
				Prefs.UpdateBoolNoCache(prefName,true);
			}
			Cache.Refresh(InvalidType.Prefs);
			try {
				List<string> listMessages=WindowRig.Run(() => {
					foreach((string changed,string calls,string status) in new[] {
						("","GET /patients/N | GET /procedurelogs | POST /appointments/N/Complete","Complete"),
						("Note","GET /appointments/N | GET /patients/N | GET /procedurelogs | POST /appointments/N/Complete | POST /appointments/N/Complete","Complete"),
						("Op","GET /appointments/N | GET /patients/N | GET /procedurelogs | POST /appointments/N/Complete | POST /appointments/N/Complete","Complete"),
						("AptDateTime","GET /appointments/N | GET /procedurelogs | POST /appointments/N/Complete","Scheduled"),
						("ProcDescript","GET /appointments/N | GET /procedurelogs | POST /appointments/N/Complete","Scheduled"),
					}) {
						using ModuleRig moduleRig=new ModuleRig(isApi:true);
						string path=AppointmentsApiKit.PathOf(_dictAppointments["Anna"].AptNum);
						moduleRig.Kit!.Api.Serve(ApiOperations.CompleteAppointment,call => {
							moduleRig.Kit.Api.Documents[path]["AptStatus"]="Complete";
							moduleRig.Practice!.Change();
							return new System.Text.Json.Nodes.JsonObject { ["Appointment"]=moduleRig.Kit.Api.Documents[path].DeepClone(),["Procedures"]=new System.Text.Json.Nodes.JsonArray(),
								["ProcNumsCompleted"]=AppointmentsApiKit.Nums(),["GroupNoteProcNums"]=new System.Text.Json.Nodes.JsonArray(),["Warnings"]=new System.Text.Json.Nodes.JsonArray() };
						},call => path);
						moduleRig.ShowDay(_date);
						moduleRig.Module.RefreshModuleDataPatient(_dictAppointments["Anna"].PatNum);
						moduleRig.Panel.SelectedAptNum=_dictAppointments["Anna"].AptNum;
						if(changed!="") {//elsewhere, and no event told it yet
							Appointment appointment=_dictAppointments["Anna"].Copy();
							appointment.Note=changed=="Note" ? "Called" : appointment.Note;
							appointment.Op=changed=="Op" ? _opNumB : appointment.Op;
							appointment.ProcDescript=changed=="ProcDescript" ? "Another crown" : appointment.ProcDescript;
							appointment.AptDateTime=changed=="AptDateTime" ? appointment.AptDateTime.AddHours(2) : appointment.AptDateTime;
							moduleRig.Kit.Api.Documents[path]=ApiRowValues.ToJson(ApiRowTables.Get<Appointment>(),appointment);
						}
						moduleRig.Kit.Server.ClearRequests();
						Assert.AreEqual(calls,GetCallsOf(moduleRig,() => WindowRig.Call(moduleRig.Module,"butComplete_Click")),"changed elsewhere: "+changed);
						Assert.AreEqual(status,(string?)moduleRig.Kit.Api.Documents[path]["AptStatus"],changed);
					}
				});
				Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
				StringAssert.Contains(listMessages[0],"was changed on another computer");
				StringAssert.Contains(listMessages[1],"The appointment has now: Another crown");
			}
			finally {
				for(int i=0;i<arrayPrefNames.Length;i++) {
					Prefs.UpdateBoolNoCache(arrayPrefNames[i],arrayBefore[i]);
				}
				Cache.Refresh(InvalidType.Prefs);
			}
		}

		///<summary>CLICKS: neither a drop from the pinboard nor another length reads the patient, who is on the screen. The procedures are read when the practice has an automation for scheduled ones.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ADropFromThePinboard_AndAnotherLength_ReadNothingButWhatTheyNeed() {
			WindowRig.Run(() => {
				foreach(bool hasAutomation in new[] { false,true }) {
					long automationNum=!hasAutomation ? 0 : OpenPmsDentalBusiness.Crud.AutomationCrud.Insert(new Automation { Description="Example",Autotrigger=EnumAutomationTrigger.ProcSchedule,ProcCodes="D9999",
						AutoAction=AutomationAction.PopUp,MessageContent="Example" });
					Cache.Refresh(InvalidType.Automation);
					try {
						using ModuleRig moduleRig=new ModuleRig(isApi:true);
						PeriodRig.ServeSaves(moduleRig.Kit!,moduleRig.Practice!);
						moduleRig.Kit!.ServeOne(ApiOperations.ResizeAppointment,(call,stored) => moduleRig.Practice!.Change(),hasETag:true);
						Appointment appointment=_dictAppointments["Dora"].Copy();
						appointment.AptStatus=ApptStatus.UnschedList;
						appointment.AptDateTime=DateTime.MinValue;
						appointment.Op=0;
						moduleRig.Kit.Api.Documents[AppointmentsApiKit.PathOf(appointment.AptNum)]=ApiRowValues.ToJson(ApiRowTables.Get<Appointment>(),appointment);
						moduleRig.Practice!.Change();
						moduleRig.ShowDay(_date);
						moduleRig.Panel.SetScrollByTime(TimeSpan.FromHours(9));
						WindowRig.CallThis(moduleRig.Module,"SendToPinBoardAptNums",new List<long> { appointment.AptNum });
						moduleRig.WaitUntil(() => moduleRig.PinBoard_.ListPinBoardItems.Count==1,"the pinboard");
						moduleRig.PinBoard_.SelectedIndex=0;
						moduleRig.Module.RefreshModuleDataPatient(appointment.PatNum);//as the mouse goes down on it
						moduleRig.Pump(300);
						moduleRig.Kit.Server.ClearRequests();
						Point pointDrop=GetPointOnSchedule(moduleRig.Panel,_opNumA,TimeSpan.FromHours(12));
						using(Bitmap bitmap=new Bitmap(20,20)) {
							moduleRig.PinBoard_.SetBitmapTempPinAppt(bitmap);//what the mouse drags
							Assert.AreEqual((hasAutomation ? "GET /procedurelogs | " : "")+"POST /appointments/N/Move",GetCallsOf(moduleRig,() => WindowRig.CallWith(moduleRig.Module,"pinBoard_ApptMovedFromPinboard",
								new ApptFromPinboardEventArgs { DataRowAppt=moduleRig.PinBoard_.ListPinBoardItems[0].DataRowAppt,BitmapAppt=bitmap,Location=pointDrop })),"automation: "+hasAutomation);
						}
						Assert.AreEqual(0,moduleRig.PinBoard_.ListPinBoardItems.Count);
						Assert.AreEqual(appointment.PatNum,WindowRig.Get<Patient>(moduleRig.Module,"_patient").PatNum);
						//Another length
						moduleRig.Module.RefreshModuleDataPatient(_dictAppointments["Ben"].PatNum);
						moduleRig.Kit.Server.ClearRequests();
						Assert.AreEqual("POST /appointments/N/Resize",GetCallsOf(moduleRig,() => ResizeOnSchedule(moduleRig.Panel,_dictAppointments["Ben"].AptNum,_opNumB,TimeSpan.FromHours(12))));
					}
					finally {
						if(automationNum!=0) {
							OpenPmsDentalBusiness.Crud.AutomationCrud.Delete(automationNum);
							Cache.Refresh(InvalidType.Automation);
						}
					}
				}
			});
		}

		///<summary>Print: the routing slips are those of the day that is shown, not of an appointment of another day on the pinboard. Print Card: the appointment is gone from the schedule, and the card has the address of
		///the patient's clinic.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhatIsPrinted_IsOfTheDay_AndNeedsNoAppointmentThatIsGone() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.ShowDay(_date);
				WindowRig.CallThis(moduleRig.Module,"SendToPinBoardAptNums",new List<long> { _dictAppointments["Dora"].AptNum });
				moduleRig.WaitUntil(() => moduleRig.PinBoard_.ListPinBoardItems.Count==1,"the pinboard");
				moduleRig.Pump(300);
				T Get<T>(string method) => (T)typeof(ControlAppt).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(moduleRig.Module,null)!;
				Assert.AreEqual(3,moduleRig.Panel.TableAppointments.Rows.Count);
				CollectionAssert.AreEqual(new[] { _dictAppointments["Anna"].AptNum,_dictAppointments["Ben"].AptNum },Get<List<long>>("GetAptNumsInView"));
				Patient patient=_dictPatients[_dictAppointments["Anna"].PatNum].Copy();
				patient.ClinicNum=7;
				WindowRig.Set(moduleRig.Module,"_patient",patient);
				moduleRig.Panel.SelectedAptNum=_dictAppointments["Anna"].AptNum;
				Assert.AreEqual(_dictAppointments["Anna"].ClinicNum,Get<long>("GetClinicNumOfCard"));
				moduleRig.Panel.SelectedAptNum=999999;
				Assert.AreEqual(7L,Get<long>("GetClinicNumOfCard"));
			});
		}

		///<summary>Where none is chosen nothing is taken off: the view "None" of Headquarters asks for that with each refresh, and the program closed.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ThePinboard_WithNoneChosen_KeepsWhatIsOnIt() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.ShowDay(_date);
				WindowRig.CallThis(moduleRig.Module,"SendToPinBoardAptNums",new List<long> { _dictAppointments["Dora"].AptNum });
				moduleRig.WaitUntil(() => moduleRig.PinBoard_.ListPinBoardItems.Count==1,"the pinboard");
				moduleRig.PinBoard_.SelectedIndex=-1;
				moduleRig.PinBoard_.ClearAt(moduleRig.PinBoard_.SelectedIndex);
				Assert.AreEqual(1,moduleRig.PinBoard_.ListPinBoardItems.Count);
			});
		}

		///<summary>What was dropped is taken off, not what is chosen by then; and a changed provider brings the module also when no patient is chosen.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ThePinboard_LosesTheOneThatWasDropped_AndNeedsNoPatient() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.ShowDay(_date);
				long aptNumCleo=_dictAppointments["Cleo"].AptNum;
				long aptNumDora=_dictAppointments["Dora"].AptNum;
				WindowRig.CallThis(moduleRig.Module,"SendToPinBoardAptNums",new List<long> { aptNumCleo,aptNumDora });
				moduleRig.WaitUntil(() => moduleRig.PinBoard_.ListPinBoardItems.Count==2,"the pinboard");
				Assert.AreEqual(1,moduleRig.PinBoard_.SelectedIndex,"Dora's is chosen.");
				moduleRig.PinBoard_.ClearApt(aptNumCleo);
				Assert.AreEqual(aptNumDora,moduleRig.PinBoard_.ListPinBoardItems.Single().AptNum);
				moduleRig.PinBoard_.ClearApt(aptNumCleo);
				Assert.AreEqual(1,moduleRig.PinBoard_.ListPinBoardItems.Count,"It is not there any more.");
				moduleRig.PinBoard_.SelectedIndex=0;
				moduleRig.Module.RefreshModuleDataPatient(0);
				WindowRig.Call(moduleRig.Module,"pinBoard_ModuleNeedsRefresh");
				moduleRig.Pump(500);
				Assert.AreEqual(aptNumDora,moduleRig.PinBoard_.ListPinBoardItems.Single().AptNum);
			});
		}

		///<summary>Clear on a new appointment without a day deletes it. Refused, it stays on the pinboard, where staff see it: else it was stored and in no place they look.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ClearOnThePinboard_ThatIsRefused_LeavesTheAppointmentThere() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				Appointment appointment=_dictAppointments["Dora"].Copy();
				appointment.AptStatus=ApptStatus.UnschedList;
				appointment.AptDateTime=DateTime.MinValue;
				appointment.Op=0;
				moduleRig.Kit!.Api.Documents[AppointmentsApiKit.PathOf(appointment.AptNum)]=ApiRowValues.ToJson(ApiRowTables.Get<Appointment>(),appointment);
				moduleRig.Practice!.Change();
				moduleRig.ShowDay(_date);
				WindowRig.CallThis(moduleRig.Module,"SendToPinBoardAptNums",new List<long> { appointment.AptNum });
				moduleRig.WaitUntil(() => moduleRig.PinBoard_.ListPinBoardItems.Count==1,"the pinboard");
				moduleRig.Pump(300);
				WindowRig.Call(moduleRig.Module,"butClearPin_Click");//the stand-in does not serve the delete
				Assert.AreEqual(1,moduleRig.PinBoard_.ListPinBoardItems.Count);
				//Served, it is deleted
				moduleRig.Kit.Api.Serve(ApiOperations.DeleteAppointments,call => new System.Text.Json.Nodes.JsonObject { ["AptNums"]=AppointmentsApiKit.Nums(appointment.AptNum),
					["ProcNumsCompleted"]=AppointmentsApiKit.Nums() });
				WindowRig.Call(moduleRig.Module,"butClearPin_Click");
				Assert.AreEqual(0,moduleRig.PinBoard_.ListPinBoardItems.Count);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
		}

		///<summary>The columns change while "Move Appointment?" is open, as when a provider's hours were changed elsewhere: it goes to the operatory it was dropped on.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AMove_GoesToTheOperatoryItWasDroppedOn_ThoughTheColumnsChangeMeanwhile() {
			ControlApptPanel? controlApptPanel=null;
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				PeriodRig.ServeSaves(moduleRig.Kit!,moduleRig.Practice!);
				moduleRig.ShowDay(_date);
				controlApptPanel=moduleRig.Panel;
				moduleRig.Kit!.Server.ClearRequests();
				DragOnSchedule(moduleRig.Panel,_dictAppointments["Anna"].AptNum,_opNumA,TimeSpan.FromHours(11));
				System.Text.Json.Nodes.JsonObject body=System.Text.Json.Nodes.JsonNode.Parse(moduleRig.Kit.Server.GetRequests().Single(x => x.Method=="POST").Body)!.AsObject();
				Assert.AreEqual(_opNumA,(long)body["Op"]!);
			},form => {
				if(!form.Controls.Cast<Control>().Any(x => x.Text.StartsWith("Move Appointment?",StringComparison.Ordinal))) {
					return false;
				}
				controlApptPanel!.ListOpsVisible=controlApptPanel.ListOpsVisible.AsEnumerable().Reverse().ToList();
				form.Controls.OfType<IButtonControl>().Single(x => ((Control)x).Text.Replace("&","")=="Yes").PerformClick();
				return true;
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
		}

		#region The copy of the schedule
		///<summary>What an await comes back to, as inside the program's own message loop, also for a handler that the test calls.</summary>
		private static void KeepWindowContext() {
			WindowsFormsSynchronizationContext.AutoInstall=false;
			SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
		}

		///<summary>What the tests of the copy share: a folder of their own, and a copy for a user.</summary>
		private static void WithCopy(Action<ScheduleCopyStore> action) {
			ScheduleCopyFiles.FolderOverride=Path.Combine(_folderTemp,Guid.NewGuid().ToString("N"));
			try {
				action(ScheduleCopies.GetStore());
			}
			finally {
				ScheduleCopyFiles.FolderOverride=null;
			}
		}

		internal static ScheduleCopy MakeCopy(long userNum,DateTime dateToday,bool isForWindowsUser=true) {
			ScheduleCopyEntry make(double hour,string operatory,int order,string name,string medUrgNote="",ScheduleCopyAlerts? scheduleCopyAlerts=null,int days=0) {
				return new ScheduleCopyEntry { Time=dateToday.AddDays(days).AddHours(hour),Minutes=50,Operatory=operatory,OperatoryOrder=order,Provider="DocS",Status="Scheduled",Confirmation="Confirmed",
					PatNum=100+order,PatientName=name,Birthdate=new DateTime(1980,3,4),WirelessPhone="(555) 555-0102",HmPhone="(555) 555-0101",Procedures="Exam, 2BW",Note="Sample note",MedUrgNote=medUrgNote,
					HasMedicalAlert=medUrgNote!="",Alerts=scheduleCopyAlerts };
			}
			return new ScheduleCopy { CopiedAt=dateToday.AddMinutes(1),SignedInAt=dateToday,UserNum=userNum,IsForWindowsUser=isForWindowsUser,Days=new List<ScheduleCopyDay> {
				new ScheduleCopyDay { Date=dateToday,Entries=new List<ScheduleCopyEntry> { make(8,"B",2,"Sampleton, Ben"),make(9,"A",1,"Sampleton, Anna","Heart valve") } },
				new ScheduleCopyDay { Date=dateToday.AddDays(3),Entries=new List<ScheduleCopyEntry> { make(10,"A",1,"Sampleton, Cleo",days:3) } } } };
		}

		///<summary>The button stands under the reason, opens the list, and the list says when the schedule is back.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ASchedule_WithoutAnAnswer_OffersTheCopy_ToItsUserOnly() {
			WithCopy(scheduleCopyStore => WindowRig.Run(() => {
				KeepWindowContext();
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				long userNum=Security.CurUser.UserNum;
				Control? GetButton() {
					return WindowRig.Get<object>(moduleRig.Module,"_butScheduleCopy") as Control;
				}
				void ShowFailed(int days) {
					moduleRig.ShowDay(_date.AddDays(days),isWaiting:false);
					moduleRig.WaitUntil(() => WindowRig.Get<string>(moduleRig.Panel,"_textNotice").StartsWith("The schedule cannot be shown now.",StringComparison.Ordinal),"the reason");
					moduleRig.Pump(500);
				}
				//Somebody else's, and a refusal
				moduleRig.Practice!.IsDown=true;
				scheduleCopyStore.Write(MakeCopy(userNum+1,DateTime.Today),DateTime.Today);
				ShowFailed(1);
				Assert.IsTrue(GetButton()==null || !GetButton()!.Visible,"Another user's copy is not spoken of.");
				scheduleCopyStore.Delete();
				scheduleCopyStore.Write(MakeCopy(userNum,DateTime.Today),DateTime.Today);
				//Birth dates masked since the copy was made
				Prefs.UpdateBool(PrefName.PatientDOBMasked,true);
				try {
					Assert.IsTrue(ScheduleCopies.GetForUser(userNum)!.Days.All(x => x.Entries.All(y => y.Birthdate==null)));
				}
				finally {
					Prefs.UpdateBool(PrefName.PatientDOBMasked,false);
				}
				Assert.AreEqual(new DateTime(1980,3,4),ScheduleCopies.GetForUser(userNum)!.Days[0].Entries[0].Birthdate);
				moduleRig.Practice.IsDown=false;
				moduleRig.Practice.CodeRefusal="forbidden";
				ShowFailed(2);
				Assert.IsTrue(GetButton()==null || !GetButton()!.Visible,"Who may not see the schedule gets no copy of it.");
				//No answer
				moduleRig.Practice.CodeRefusal="";
				moduleRig.Practice.IsDown=true;
				ShowFailed(3);
				moduleRig.WaitUntil(() => GetButton()!=null && GetButton()!.Visible,"the button");
				StringAssert.StartsWith(GetButton()!.Text,"Show the Copy of ");
				Rectangle rectangle=GetButton()!.Bounds;
				Assert.IsTrue(moduleRig.Panel.Bounds.Contains(rectangle),"in the schedule: "+rectangle);
				Assert.IsTrue(rectangle.Top>moduleRig.Panel.Top+60,"under the text: "+rectangle);
				WindowRig.CallWith(moduleRig.Module,"butScheduleCopy_Click",EventArgs.Empty);
				moduleRig.WaitUntil(() => Application.OpenForms.OfType<FormScheduleCopy>().Any(),"the copy");
				using FormScheduleCopy formScheduleCopy=Application.OpenForms.OfType<FormScheduleCopy>().Single();
				Assert.IsFalse(formScheduleCopy.Modal,"The program can be worked in beside it.");
				GridOD gridOD=WindowRig.Get<GridOD>(formScheduleCopy,"gridMain");
				string GetTimes() {
					return string.Join(" ",gridOD.ListGridRows.Select(x => ((ScheduleCopyEntry)x.Tag).Time.Hour));
				}
				Assert.AreEqual("9 8",GetTimes(),"by operatory");
				WindowRig.Get<OpenPmsDental.UI.ComboBox>(formScheduleCopy,"comboSort").SelectedIndex=1;
				WindowRig.CallWith(formScheduleCopy,"comboSort_SelectionChangeCommitted",EventArgs.Empty);
				Assert.AreEqual("8 9",GetTimes(),"by time");
				Label labelWarning=WindowRig.Get<Label>(formScheduleCopy,"labelWarning");
				StringAssert.StartsWith(labelWarning.Text,"Copy of ");
				StringAssert.Contains(WindowRig.Get<Label>(formScheduleCopy,"labelAlerts").Text,"does not mean that there are none");
				WindowRig.Get<OpenPmsDental.UI.ComboBox>(formScheduleCopy,"comboDay").SelectedIndex=1;
				WindowRig.CallWith(formScheduleCopy,"comboDay_SelectionChangeCommitted",EventArgs.Empty);
				Assert.AreEqual("10",GetTimes());
				moduleRig.WaitUntil(() => ScheduleCopies.GetUses().GetAll().Count==2,"a use for each day");
				CollectionAssert.AreEquivalent(new[] { DateTime.Today,DateTime.Today.AddDays(3) },ScheduleCopies.GetUses().GetAll().Select(x => x.Date).ToArray());
				Control butSchedule=WindowRig.Get<Control>(formScheduleCopy,"butSchedule");
				Assert.IsFalse(butSchedule.Visible);
				//The API is back
				moduleRig.Practice.IsDown=false;
				moduleRig.WaitUntil(() => labelWarning.Text.StartsWith("The schedule is back.",StringComparison.Ordinal),"that it is back");
				Assert.IsTrue(butSchedule.Visible);
				Assert.IsTrue(formScheduleCopy.Visible,"It does not close by itself.");
				Assert.IsFalse(GetButton()!.Visible);
				WindowRig.CallWith(formScheduleCopy,"butSchedule_Click",EventArgs.Empty);
				Assert.IsFalse(Application.OpenForms.OfType<FormScheduleCopy>().Any());
			}));
		}

		///<summary>Nothing is said unless the copy can be opened: neither for somebody else nor while signing in works.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheLogOnWindow_OffersTheCopy_OnlyWhenTheApiIsAway_AndToTheLinkedUser() {
			WithCopy(scheduleCopyStore => WindowRig.Run(() => {
				KeepWindowContext();
				ScratchDb.Connect(_dbName);
				using AppointmentsApiKit appointmentsApiKit=new AppointmentsApiKit();
				List<string> listLog=new List<string>();
				using ApiTransport apiTransport=ApiTestKit.CreateTransport(appointmentsApiKit.Server.Address,listLog);
				bool isAway=false;
				appointmentsApiKit.Server.FuncRaw=x => isAway && x.PathAndQuery.EndsWith("/health",StringComparison.Ordinal) ? new FakeRawAnswer { Status=503 } : null;
				ApiConnection.TransportOverride=apiTransport;
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Appointments;
				Security.CurUser=null;
				try {
					foreach((bool isAwayNow,bool isForWindowsUser,bool isSimpleSwitch,bool isOffered) in new[] { (true,true,false,true),(false,true,false,false),(true,false,false,false),(true,true,true,false) }) {
						isAway=isAwayNow;
						appointmentsApiKit.Server.ClearRequests();
						scheduleCopyStore.Delete();
						scheduleCopyStore.Write(MakeCopy(1,DateTime.Today,isForWindowsUser),DateTime.Today);
						using FormLogOn formLogOn=new FormLogOn(isSimpleSwitch:isSimpleSwitch) { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false };
						formLogOn.Show();
						Control butScheduleCopy=WindowRig.Get<Control>(formLogOn,"butScheduleCopy");
						DateTime dateTimeEnd=DateTime.Now.AddSeconds(isOffered ? 30 : 2);
						while(DateTime.Now<dateTimeEnd && !butScheduleCopy.Visible) {
							Application.DoEvents();
							Thread.Sleep(5);
						}
						string what=isAwayNow+" "+isForWindowsUser+" "+isSimpleSwitch;
						Assert.AreEqual(isOffered,butScheduleCopy.Visible,what);
						Assert.AreEqual(isOffered,WindowRig.Get<Control>(formLogOn,"labelScheduleCopy").Visible,what);
						Assert.AreEqual(isForWindowsUser && !isSimpleSwitch,appointmentsApiKit.Server.GetRequests().Any(x => x.PathAndQuery.EndsWith("/health",StringComparison.Ordinal)),"The API is asked only for a copy that can be offered: "+what);
						formLogOn.Close();
					}
				}
				finally {
					ApiConnection.TransportOverride=null;
					ApiRouting.FuncIsReadRoutedOverride=null;
				}
			}));
		}

		///<summary>The practice's directory, which is away or answers.</summary>
		private sealed class DirectoryStandIn:IDomainDirectory {
			public volatile bool IsAway;

			public string GetDomainObjectGuid(string ldapPath) => IsAway ? throw new InvalidOperationException("The server is not operational.") : "5f0c2a7e-2222-4c3b-9d2e-000000000003";
			public string GetDistinguishedName(string ldapPath) => IsAway ? throw new InvalidOperationException("The server is not operational.") : "DC=example,DC=local";
			public string GetDefaultNamingContext() => IsAway ? throw new InvalidOperationException("The server is not operational.") : "DC=example,DC=local";
			public DirectoryReply CheckPassword(string ldapPath,string accountName,string password) => throw new InvalidOperationException("Nobody signs in here.");
			public DirectoryAccountState GetAccountState(string ldapPath,string accountName) => DirectoryAccountState.NoAnswer;
			public List<DirectoryAccount> GetAccounts(string ldapPath) => new List<DirectoryAccount>();
		}

		///<summary>api-reads.md, section 6: also when the OpenPMS API answers and the practice's directory does not, as nobody can sign in with Windows then.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheLogOnWindow_OffersTheCopy_WhenTheDirectoryIsAway() {
			WithCopy(scheduleCopyStore => WindowRig.Run(() => {
				KeepWindowContext();
				ScratchDb.Connect(_dbName);
				using AppointmentsApiKit appointmentsApiKit=new AppointmentsApiKit();
				using ApiTransport apiTransport=ApiTestKit.CreateTransport(appointmentsApiKit.Server.Address,new List<string>());
				DirectoryStandIn directoryStandIn=new DirectoryStandIn();
				string pathWas=PrefC.GetString(PrefName.DomainLoginPath);
				bool isEnabledWas=PrefC.GetBool(PrefName.DomainLoginEnabled);
				ApiConnection.TransportOverride=apiTransport;
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Appointments;
				DomainLogin.Directory=directoryStandIn;
				Prefs.UpdateBool(PrefName.DomainLoginEnabled,true);
				Prefs.UpdateString(PrefName.DomainLoginPath,"LDAP://DC=example,DC=local");
				Security.CurUser=null;
				try {
					scheduleCopyStore.Write(MakeCopy(1,DateTime.Today),DateTime.Today);
					foreach(bool isAway in new[] { true,false }) {
						directoryStandIn.IsAway=isAway;
						using FormLogOn formLogOn=new FormLogOn() { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false };
						formLogOn.Show();
						Control butScheduleCopy=WindowRig.Get<Control>(formLogOn,"butScheduleCopy");
						DateTime dateTimeEnd=DateTime.Now.AddSeconds(isAway ? 30 : 2);
						while(DateTime.Now<dateTimeEnd && !butScheduleCopy.Visible) {
							Application.DoEvents();
							Thread.Sleep(5);
						}
						Assert.AreEqual(isAway,butScheduleCopy.Visible,"The directory is "+(isAway ? "away." : "there."));
						formLogOn.Close();
					}
				}
				finally {
					Prefs.UpdateBool(PrefName.DomainLoginEnabled,isEnabledWas);
					Prefs.UpdateString(PrefName.DomainLoginPath,pathWas);
					DomainLogin.Directory=null;
					ApiConnection.TransportOverride=null;
					ApiRouting.FuncIsReadRoutedOverride=null;
				}
			}));
		}
		#endregion The copy of the schedule

		///<summary>An operatory of the view that was moved to a clinic the user may not see: its column is not empty, it says that it is not shown, and nothing goes into it.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AnOperatoryOfAnotherClinic_SaysThatItIsNotShown_AndTakesNothing() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				PeriodRig.ServeSaves(moduleRig.Kit!,moduleRig.Practice!);
				moduleRig.Practice!.HashSetOpNumsNotShown.Add(_opNumB);
				moduleRig.ShowDay(_date);
				CollectionAssert.AreEqual(new[] { "Sampleton, Anna" },moduleRig.GetNames());
				Assert.IsFalse(moduleRig.Panel.IsOpShown(_opNumB));
				CollectionAssert.AreEqual(new[] { _opNumA },moduleRig.Panel.GetListOpsBookable().Select(x => x.OperatoryNum).ToArray());
				SavePicture(moduleRig,"schedule-operatory-not-shown");
				//A drop from the schedule and one from the pinboard, a double click
				moduleRig.Kit!.Server.ClearRequests();
				DragOnSchedule(moduleRig.Panel,_dictAppointments["Anna"].AptNum,_opNumA,TimeSpan.FromHours(11));//asks "Move Appointment?", which the rig closes
				DragOnSchedule(moduleRig.Panel,_dictAppointments["Anna"].AptNum,_opNumB,TimeSpan.FromHours(10));
				DoubleClickSchedule(moduleRig.Panel,_opNumB,TimeSpan.FromHours(10));
				typeof(ControlAppt).GetMethod("SendToPinBoardAptNums",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
					.Invoke(moduleRig.Module,new object[] { new List<long> { _dictAppointments["Dora"].AptNum } });
				moduleRig.WaitUntil(() => moduleRig.PinBoard_.ListPinBoardItems.Count==1,"the pinboard");
				Point pointDrop=GetPointOnSchedule(moduleRig.Panel,_opNumB,TimeSpan.FromHours(10));
				using(Bitmap bitmap=new Bitmap(20,20)) {
					moduleRig.PinBoard_.SetBitmapTempPinAppt(bitmap);//what the mouse drags
					WindowRig.CallWith(moduleRig.Module,"pinBoard_ApptMovedFromPinboard",new ApptFromPinboardEventArgs { DataRowAppt=moduleRig.PinBoard_.ListPinBoardItems[0].DataRowAppt,BitmapAppt=bitmap,Location=pointDrop });
				}
				moduleRig.Pump(300);
				Assert.AreEqual(1,moduleRig.PinBoard_.ListPinBoardItems.Count,"It stays on the pinboard.");
				Assert.IsFalse(moduleRig.Kit.Server.GetRequests().Any(x => x.Method!="GET"),"Nothing is saved.");
				Assert.AreEqual(_date.AddHours(9),PIn.DateT(moduleRig.Panel.TableAppointments.Select("AptNum='"+_dictAppointments["Anna"].AptNum+"'")[0]["AptDateTime"].ToString()));
				//The menu of the blockouts
				WindowRig.CallWith(moduleRig.Module,"ContrApptPanel_ApptMainAreaRightClicked",new ApptMainClickEventArgs { DateT=_date.AddHours(10),OpNum=_opNumB });
				ContextMenuStrip menuBlockout=WindowRig.Get<ContextMenuStrip>(moduleRig.Module,"menuBlockout");
				foreach(string text in new[] { "Add Blockout","Paste Blockout","Edit Blockout","Clear All Blockouts for Day, Op only" }) {
					Assert.IsFalse(menuBlockout.Items.Cast<ToolStripItem>().Single(x => x.Text==text).Enabled,text);
				}
				menuBlockout.Close();
				//It is shown again
				moduleRig.Practice.HashSetOpNumsNotShown.Clear();
				moduleRig.Practice.Change();
				moduleRig.ShowDay(_date.AddDays(1));
				moduleRig.ShowDay(_date);
				Assert.IsTrue(moduleRig.Panel.IsOpShown(_opNumB));
				CollectionAssert.AreEqual(new[] { "Sampleton, Anna","Sampleton, Ben","Sampleton, Dora" },moduleRig.GetNames(),"Dora is of another day, and still on the pinboard.");
			},form => {
				if(!form.Controls.Cast<Control>().Any(x => x.Text.StartsWith("Move Appointment?",StringComparison.Ordinal))) {
					return false;
				}
				form.Controls.OfType<IButtonControl>().Single(x => ((Control)x).Text.Replace("&","")=="No").PerformClick();//a question with Yes and No has no X
				return true;
			});
			Assert.AreEqual(1,listMessages.Count(x => x.Contains("Move Appointment?",StringComparison.Ordinal)),string.Join(" | ",listMessages));
			Assert.AreEqual(3,listMessages.Count(x => x.Contains("What is in this operatory is not shown to you. Nothing can be put into it.",StringComparison.Ordinal)),string.Join(" | ",listMessages));
		}

		#region What is drawn is not read again
		///<summary>A blockout as the days bring it, stored for its save too.</summary>
		private static Schedule AddBlockout(ModuleRig moduleRig,long scheduleNum,double hour,long opNum,long blockoutType) {
			Schedule schedule=new Schedule { ScheduleNum=scheduleNum,SchedDate=_date,StartTime=TimeSpan.FromHours(hour),StopTime=TimeSpan.FromHours(hour+1),SchedType=ScheduleType.Blockout,BlockoutType=blockoutType,Note="",
				Ops=new List<long> { opNum } };
			System.Text.Json.Nodes.JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<Schedule>(),schedule);
			jsonObject["OperatoryNums"]=AppointmentCalls.ToArray(schedule.Ops);
			moduleRig.Kit!.Api.Documents["/schedules/"+scheduleNum+"/Block"]=jsonObject;
			System.Text.Json.Nodes.JsonObject jsonObjectDrawn=jsonObject.DeepClone().AsObject();
			jsonObjectDrawn["ETag"]=FakeSetupListsApi.ETagOf(jsonObject);
			moduleRig.Practice!.DictParts["Schedules"].AsArray().Add((System.Text.Json.Nodes.JsonNode)jsonObjectDrawn);
			return schedule;
		}

		private static string[] GetReadsOf(List<string> listCommands,string tables) {
			return listCommands.Where(x => System.Text.RegularExpressions.Regex.IsMatch(x,@"(FROM|JOIN) ("+tables+@")\b",System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToArray();
		}

		///<summary>READS-APPT, 8: a blockout is pasted and dragged by what is drawn; what the schedule doesn't show the save looks for, and asks. "Do Not Schedule" is known at the double click.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Blockouts_ArePastedAndDragged_ByWhatIsDrawn() {
			long defNum=0;
			List<string> listMessages=new List<string>();
			List<string> listCommands=new List<string>();
			List<string> listBodies=new List<string>();
			try {
				ScratchDb.Connect(_dbName);
				defNum=OpenPmsDentalBusiness.Crud.DefCrud.Insert(new Def { Category=DefCat.BlockoutTypes,ItemName="Example lunch",ItemValue="NS",ItemOrder=80,ItemColor=Color.LightGray });
				Defs.RefreshCache();
				listMessages=WindowRig.Run(() => {
					using ModuleRig moduleRig=new ModuleRig(isApi:true);
					Schedule scheduleLunch=AddBlockout(moduleRig,25,12,_opNumA,defNum);
					AddBlockout(moduleRig,26,15,_opNumB,defNum);
					moduleRig.Kit!.Api.Serve(ApiOperations.CreateBlockout,call => {
						listBodies.Add((string?)call.Body["StartTime"]+" "+call.Body["OperatoryNums"]!.ToJsonString());
						return new System.Text.Json.Nodes.JsonObject { ["ScheduleNum"]=27 };
					});
					moduleRig.Kit.Api.Serve(ApiOperations.MoveBlockout,call => {
						listBodies.Add((string?)call.Body["Kind"]+" "+(string?)call.Body["StartTime"]);
						return new System.Text.Json.Nodes.JsonObject { ["ScheduleNum"]=25 };
					},call => "/schedules/25/Block");
					moduleRig.ShowDay(_date);
					WindowRig.Set(moduleRig.Module,"_scheduleBlockoutClipboard",scheduleLunch.Copy());
					void Paste(double hour,long opNum) {
						WindowRig.Set(moduleRig.Module,"_opNumClickedBlockout",opNum);
						WindowRig.Set(moduleRig.Module,"_dateTimeClickedBlockout",_date.AddHours(hour));
						WindowRig.Call(moduleRig.Module,"menuBlockPaste_Click");
					}
					Schedule scheduleDrawn=moduleRig.Panel.ListSchedules.Single(x => x.ScheduleNum==25);
					listCommands=ClaimWindowRig.Listen(() => {
						Paste(16,_opNumA);
						Paste(14.5,_opNumB);//over the other one
						WindowRig.CallWith(moduleRig.Module,"contrApptPanel_BlockoutDropped",new BlockoutDroppedEventArgs(scheduleDrawn,_opNumA,_date,TimeSpan.FromHours(13),_opNumA,BlockoutDragKind.Move));
						DoubleClickSchedule(moduleRig.Panel,_opNumA,TimeSpan.FromHours(12));
					});
				});
			}
			finally {
				DataCore.NonQ("DELETE FROM definition WHERE DefNum="+defNum);
				Defs.RefreshCache();
			}
			Assert.AreEqual("16:00:00 ["+_opNumA+"]|Move 13:00:00",string.Join("|",listBodies),string.Join(" | ",listMessages));
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"Blockouts not allowed to overlap.");
			StringAssert.Contains(listMessages[1],"Appointment cannot be created on a blockout");
			CollectionAssert.AreEqual(new string[0],GetReadsOf(listCommands,"schedule|scheduleop|appointment"));
		}

		///<summary>READS-APPT, 8: the picture in the bubble by the number that came with the day, in the background; the amount for CareCredit and whether it is a recall as the day says them.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheBubblesPicture_AndTheAmount_ComeWithoutTheDatabase() {
			byte[] bytesPicture;
			using(Bitmap bitmap=new Bitmap(100,100))
			using(MemoryStream memoryStream=new MemoryStream()) {
				using(Graphics graphics=Graphics.FromImage(bitmap)) {
					graphics.Clear(Color.SeaGreen);
				}
				bitmap.Save(memoryStream,ImageFormat.Png);
				bytesPicture=memoryStream.ToArray();
			}
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				Func<long,AppointmentPeriodPatient> funcGetPatient=moduleRig.Practice!.FuncGetPatient;
				moduleRig.Practice.FuncGetPatient=patNum => {
					AppointmentPeriodPatient appointmentPeriodPatient=funcGetPatient(patNum);
					appointmentPeriodPatient.PictureDocNum=77;
					return appointmentPeriodPatient;
				};
				moduleRig.Practice.FuncGetFacts=_ => new AppointmentInPeriod { PatientPortion=61.5m };
				Func<RecordedRequest,FakeRawAnswer?>? funcRaw=moduleRig.Kit!.Server.FuncRaw;
				moduleRig.Kit.Server.FuncRaw=x => x.PathAndQuery.EndsWith("/documents/77/Thumbnail",StringComparison.Ordinal) ? new FakeRawAnswer { Status=200,ContentType="image/png",Body=bytesPicture } : funcRaw?.Invoke(x);
				moduleRig.ShowDay(_date);
				Appointment appointment=_dictAppointments["Anna"];
				MethodInfo methodInfoPicture=typeof(ControlApptPanel).GetMethod("GetBubblePicture",BindingFlags.Instance|BindingFlags.NonPublic)!;
				Bitmap? GetPicture() => (Bitmap?)methodInfoPicture.Invoke(moduleRig.Panel,new object[] { appointment.AptNum,appointment.PatNum });
				List<string> listCommands=ClaimWindowRig.Listen(() => {
					Assert.IsNull(GetPicture(),"It is on its way, and the window does not wait.");
					Bitmap? bitmapShown=null;
					moduleRig.WaitUntil(() => (bitmapShown=GetPicture())!=null,"the picture");
					Assert.AreEqual(Color.SeaGreen.ToArgb(),bitmapShown!.GetPixel(50,50).ToArgb());
					bitmapShown.Dispose();
					Assert.AreEqual(61.5m,typeof(ControlAppt).GetMethod("GetPatientPortionShown",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(moduleRig.Module,new object[] { appointment }));
				});
				Assert.AreEqual(1,moduleRig.GetCalls().Count(x => x=="GET /documents/77/Thumbnail"));
				CollectionAssert.AreEqual(new string[0],GetReadsOf(listCommands,"document|procedurelog|appointment"));
			});
		}
		#endregion What is drawn is not read again

		///<summary>In the coordinates of the module.</summary>
		private static Point GetPointOnSchedule(ControlApptPanel controlApptPanel,long opNum,TimeSpan time) {
			float Get(string method,float value) => (float)typeof(ControlApptPanel).GetMethod(method,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,new[] { typeof(float) })!.Invoke(controlApptPanel,new object[] { value })!;
			int idxOp=controlApptPanel.ListOpsVisible.FindIndex(x => x.OperatoryNum==opNum);
			float x=Get("TranslateXMainToContr",(idxOp+0.1f)*WindowRig.Get<float>(controlApptPanel,"_widthOpCol"));
			float y=Get("TranslateYMainToContr",(float)time.TotalHours*WindowRig.Get<float>(controlApptPanel,"_heightLine")*WindowRig.Get<float>(controlApptPanel,"_rowsPerHr"));
			return new Point(controlApptPanel.Left+(int)x,controlApptPanel.Top+(int)y);
		}

		///<summary>The end of a drag: the appointment that hangs on the mouse is dropped there.</summary>
		private static void DragOnSchedule(ControlApptPanel controlApptPanel,long aptNum,long opNum,TimeSpan time) {
			int idxAppt=controlApptPanel.TableAppointments.Rows.Cast<DataRow>().ToList().FindIndex(x => x["AptNum"].ToString()==aptNum.ToString());
			controlApptPanel.SelectedAptNum=aptNum;
			typeof(ControlApptPanel).GetMethod("ShowDraggableApptSingle",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(controlApptPanel,new object[] { idxAppt });
			WindowRig.Set(controlApptPanel,"_isLeftMouseDown",true);
			WindowRig.Set(controlApptPanel,"_isResizingAppt",false);
			WindowRig.Set(controlApptPanel,"_boolApptMoved",true);
			WindowRig.Set(controlApptPanel,"_pointMouseOrigin",Point.Empty);
			Control contrTempAppt=WindowRig.Get<Control>(controlApptPanel,"contrTempAppt");
			contrTempAppt.Location=GetPointOnSchedule(controlApptPanel,opNum,time);
			typeof(ControlApptPanel).GetMethod("OnMouseUp",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(controlApptPanel,
				new object[] { new MouseEventArgs(MouseButtons.Left,1,300,300,0) });
			Assert.IsFalse(contrTempAppt.Visible,"Nothing hangs on the mouse any more.");
		}

		///<summary>The end of a drag of an appointment's bottom edge.</summary>
		private static void ResizeOnSchedule(ControlApptPanel controlApptPanel,long aptNum,long opNum,TimeSpan timeEnd) {
			int idxAppt=controlApptPanel.TableAppointments.Rows.Cast<DataRow>().ToList().FindIndex(x => x["AptNum"].ToString()==aptNum.ToString());
			controlApptPanel.SelectedAptNum=aptNum;
			WindowRig.Set(controlApptPanel,"_isResizingAppt",true);
			WindowRig.CallThis(controlApptPanel,"ShowDraggableApptSingle",idxAppt);
			WindowRig.Set(controlApptPanel,"_isLeftMouseDown",true);
			Control contrTempAppt=WindowRig.Get<Control>(controlApptPanel,"contrTempAppt");
			contrTempAppt.Height=GetPointOnSchedule(controlApptPanel,opNum,timeEnd).Y-contrTempAppt.Top;
			WindowRig.CallThis(controlApptPanel,"OnMouseUp",new MouseEventArgs(MouseButtons.Left,1,300,300,0));
		}

		private static void DoubleClickSchedule(ControlApptPanel controlApptPanel,long opNum,TimeSpan time) {
			controlApptPanel.SelectedAptNum=-1;
			WindowRig.Set(controlApptPanel,"_opNumClicked",opNum);
			WindowRig.Set(controlApptPanel,"_timeClicked",time);
			typeof(ControlApptPanel).GetMethod("OnDoubleClick",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(controlApptPanel,new object[] { EventArgs.Empty });
		}

		///<summary>The API says no: the reason is shown, and the appointment is where it was.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AMoveThatIsRefused_PutsTheAppointmentBack() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				Func<RecordedRequest,FakeRawAnswer?> funcRaw=moduleRig.Kit!.Server.FuncRaw!;
				moduleRig.Kit.Server.FuncRaw=x => x.Method=="GET" ? funcRaw(x) : new FakeRawAnswer { Status=403,ContentType="application/problem+json",
					Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"This belongs to another clinic.\",\"status\":403,\"code\":\"clinic_not_allowed\"}") };
				moduleRig.ShowDay(_date);
				long aptNum=_dictAppointments["Anna"].AptNum;
				moduleRig.Panel.SelectedAptNum=aptNum;
				Appointment appointmentOld=moduleRig.Panel.FuncGetAppointment!(aptNum)!;
				Appointment appointment=appointmentOld.Copy();
				appointment.AptDateTime=_date.AddHours(13);
				appointment.Op=_opNumB;
				WindowRig.CallWith(moduleRig.Module,"contrApptPanel_ApptMoved",new ApptMovedEventArgs { Appt=appointment,ApptOld=appointmentOld });
				moduleRig.WaitUntil(() => !moduleRig.Panel.IsContentOld,"the day");
				moduleRig.Pump(300);
				DataRow dataRow=moduleRig.Panel.TableAppointments.Select("AptNum='"+aptNum+"'")[0];
				Assert.AreEqual(_date.AddHours(9),PIn.DateT(dataRow["AptDateTime"].ToString()));
				Assert.AreEqual(_opNumA,PIn.Long(dataRow["Op"].ToString()));
			});
			Assert.IsTrue(listMessages.Count>0,"The user is told.");
		}

		///<summary>The text is once in the column, in the middle, and never on an appointment.</summary>
		[TestMethod]
		public void TheTextOfAColumnNotShown_StandsBesideTheAppointments() {
			List<RectangleF> MakeAppts(params (float top,float bottom)[] arrayAppts) => arrayAppts.Select(x => RectangleF.FromLTRB(0,x.top,100,x.bottom)).ToList();
			Assert.AreEqual(45f,ControlApptPanel.GetTopNotShown(0,100,10,MakeAppts()));
			Assert.AreEqual(30f,ControlApptPanel.GetTopNotShown(0,100,10,MakeAppts((40,70))));
			Assert.AreEqual(60f,ControlApptPanel.GetTopNotShown(0,100,10,MakeAppts((35,60),(5,35))));
			Assert.IsTrue(float.IsNaN(ControlApptPanel.GetTopNotShown(0,100,10,MakeAppts((5,95)))));
		}

		private static void SavePicture(ModuleRig moduleRig,string name) {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				return;
			}
			Directory.CreateDirectory(folder);
			using Bitmap bitmap=moduleRig.Draw(moduleRig.Module);
			bitmap.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
		}
	}
}
