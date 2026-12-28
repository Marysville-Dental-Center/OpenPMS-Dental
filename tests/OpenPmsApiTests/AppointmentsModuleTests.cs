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
				Assert.AreEqual("",Compare(listBitmaps[0],listBitmaps[1]));
				listBitmaps.ForEach(x => x.Dispose());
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
