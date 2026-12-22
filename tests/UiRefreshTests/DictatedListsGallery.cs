// The gallery of SCRIBE-4b and SCRIBE-6 (docs/port-notes/SCRIBE-4b.md and SCRIBE-6.md): dictated treatment and orders in the Chart's Dictation tab, its menus, what the band says of a
// recording, and the windows an order fills, each before (as the program opens it) and after, at 100% and 150% and at the Chart's smallest size, on DocScreenshots' fictional
// practice in a scratch database. The drafts are the test's; no microphone and no API. The Dictation window is drawn by tests/OpenPmsApiTests/ListDictationWindowGallery.cs.
// Opt-in: OPMS_LISTS_GALLERY names the folder. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Charting;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class DictatedListsGallery {
		public const string VARIABLE_FOLDER="OPMS_LISTS_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private const string SAID="Completed the MO filling on nineteen, two carpules of lidocaine with epi, shade A2. Plan a crown on fifteen, zirconia. Deep cleaning upper right. "
			+"There is an old crown on thirty. Root canal on three completed. MB twenty one and a half, reference MB cusp, size twenty five. She tolerated it all very well.";
		private const string SAID_STEPS="Crown prep on fourteen in two weeks. Have the front desk call about the insurance before that. Refer to Doctor Placeholder for the implant. "
			+"Prescribe amoxicillin five hundred milligrams.";
		private const string SAID_LAB="Zirconia crown on fourteen, shade A2, light contacts, due in ten days.";
		private const string SAID_MEDICAL="She is allergic to penicillin. Started on lisinopril. I think she has a pacemaker.";
		private long _patNum;
		private long _priorityNum;

		[TestMethod]
		public void Gallery_DictatedLists_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			string? skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			//WPF draws nothing in a session without a display unless it is told to.
			AppContext.SetSwitch("Switch.System.Windows.Media.ShouldRenderEvenWhenNoDisplayDevicesAreAvailable",true);
			System.Windows.Media.RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;//as the program does
			string only=Environment.GetEnvironmentVariable(VARIABLE_FOLDER+"_ONLY")??"";
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			List<string> listProblems=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=(CultureInfo)new CultureInfo("en-US",false).Clone();
			cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";
			CultureInfo? cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture;
			CultureInfo.DefaultThreadCurrentCulture=cultureInfo;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=cultureInfo;
					Thread.CurrentThread.CurrentUICulture=cultureInfo;
					DocScreenshotDb.Create(dbName);
					_patNum=DocSampleData.Insert().PatNumSelected;
					FormOpenDental.PatNumCur=_patNum;
					SetPractice();
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach(float scale in new[] { 1f,1.5f }) {
							string suffix=scale==1f ? "-100" : "-150";
							foreach((string name,Action<ObservationStage> prepare,string field) in GetStates()) {
								Save(name+suffix,() => DrawTab(scale,prepare,x => listProblems.AddRange(ObservationsGallery.GetProblems(x,name+suffix)),DocScreenshots.SizeMain,field));
							}
							foreach(string name in new[] { "treatment","orders" }) {
								Save("small-"+name+suffix,() => DrawTab(scale,GetStates().First(x => x.Name==name).Prepare,x => listProblems.AddRange(ObservationsGallery.GetProblems(x,"small-"+name+suffix)),
									new Size(1024,700),""));
							}
							SaveWindows(suffix,scale,folder,Save);
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
						FB2aScreenshots.ClearMainWindowStandIn();
					}
				},TimeSpan.FromMinutes(40));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				FormOpenDental.PatNumCur=0;
				DocScreenshotDb.Drop(dbName);
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
			Assert.AreEqual("",string.Join("\n",listProblems));

			void Save(string name,Func<Bitmap> funcDraw) {
				if(only=="" || only.Split(',').Any(x => name.StartsWith(x,StringComparison.Ordinal))) {
					FB3Gallery.Save(folder!,name,listSaved,listFailed,funcDraw);
				}
			}
		}

		///<summary>What is planned for the patient (a filling on 19 is in the sample data, on an appointment of another day), a finding's code, a lab and a referral source.</summary>
		private void SetPractice() {
			long provNum=Patients.GetPat(_patNum).PriProv;
			foreach(Procedure procedure in Procedures.Refresh(_patNum).FindAll(x => x.ProcStatus==ProcStat.TP)) {
				Procedure procedureOld=procedure.Copy();
				procedure.AptNum=0;
				Procedures.Update(procedure,procedureOld);
			}
			foreach((string procCode,string toothNum,string surf,double fee) in new[] { ("D3330","3","",1120.0),("D2391","19","O",168.0) }) {
				Procedures.Insert(new Procedure { PatNum=_patNum,ProvNum=provNum,CodeNum=ProcedureCodes.GetCodeNum(procCode),ToothNum=toothNum,Surf=surf,ProcStatus=ProcStat.TP,ProcFee=fee,
					UnitQty=1,DateTP=new DateTime(2026,12,1),ProcDate=new DateTime(2026,12,1),ClinicNum=0 });
			}
			_priorityNum=Defs.GetDefsForCategory(DefCat.TxPriorities,true).Select(x => x.DefNum).FirstOrDefault();
			Referrals.Insert(new Referral { LName="Placeholder",FName="Morgan",Title="DDS",IsDoctor=true,BusinessName="",Address="22 Fixture Lane",Address2="",City="Exampleville",ST="WA",
				Zip="00000",Telephone="" });
			Cache.Refresh(InvalidType.Referral);
			Laboratories.Insert(new Laboratory { Description="Fictional Dental Lab",Phone="555-0170" });
			TaskLists.Insert(new TaskList { Descript="Front desk",ObjectType=TaskObjectType.Patient,DateTimeEntry=DateTime.Now });
		}

		#region The tab
		private static void AddTreatment(ObservationStage observationStage,long patNum,long priorityNum) {
			long provNum=Patients.GetPat(patNum).PriProv;
			observationStage.Add(DictatedDraftKit.Treatment(patNum,SAID,new[] {
				DictatedDraftKit.Item(SAID,"CompletedTreatment","Completed the MO filling on nineteen, two carpules of lidocaine with epi, shade A2","D2392","19","MO",
					note:"two carpules of lidocaine with epi, shade A2"),
				DictatedDraftKit.Item(SAID,"PlannedTreatment","Plan a crown on fifteen, zirconia","D2740","15",priorityNum:priorityNum),
				DictatedDraftKit.Item(SAID,"PlannedTreatment","Deep cleaning upper right","D4341",area:"UR",question:"Four or more teeth?"),
				DictatedDraftKit.Item(SAID,"ExistingWork","There is an old crown on thirty","D2740","30"),
				DictatedDraftKit.Item(SAID,"CompletedTreatment","Root canal on three completed","D3330","3") },new[] { "Is the crown to follow the deep cleaning?" },
				new[] { Sentence(SAID,"Tolerated all of it very well.","She tolerated it all very well") }),provNum);
		}

		private static System.Text.Json.Nodes.JsonObject Sentence(string said,string text,string quote) {
			return new System.Text.Json.Nodes.JsonObject { ["Text"]=text,["Quotes"]=new System.Text.Json.Nodes.JsonArray(DictatedDraftKit.Quote(said,quote)),["Verified"]=true };
		}

		private static void AddOrders(ObservationStage observationStage,long patNum) {
			observationStage.Add(DictatedDraftKit.Steps(patNum,SAID_STEPS,new[] {
				DictatedDraftKit.Step(SAID_STEPS,"Appointment","Crown prep #14","Crown prep on fourteen in two weeks","in two weeks","D2740"),
				DictatedDraftKit.Step(SAID_STEPS,"Task","Call the patient about the insurance before the crown prep.","Have the front desk call about the insurance before that"),
				DictatedDraftKit.Step(SAID_STEPS,"Referral","Implant consultation","Refer to Doctor Placeholder for the implant") }),0);
			observationStage.Add(DictatedDraftKit.Lab(patNum,SAID_LAB,"Crown","14","Zirconia","A2","in ten days","Light contacts."),0);
			observationStage.Add(DictatedDraftKit.Flags(patNum,SAID_MEDICAL,GetFlags()),0);
		}

		private static System.Text.Json.Nodes.JsonObject[] GetFlags() {
			return new[] { DictatedDraftKit.Flag(SAID_MEDICAL,"Allergy","Penicillin","She is allergic to penicillin"),
				DictatedDraftKit.Flag(SAID_MEDICAL,"Medication","Lisinopril, started recently","Started on lisinopril","Which dose?"),
				DictatedDraftKit.Flag(SAID_MEDICAL,"Condition","Pacemaker","I think she has a pacemaker","Is that certain?") };
		}

		private static void ShowRecorded(ObservationStage observationStage,DictationFlowState state,string text="",bool isPaused=false,bool isWriting=false,bool isProblem=false,
			DictationPlaceKind kind=DictationPlaceKind.Treatment)
		{
			DictationRecorded dictationRecorded=new DictationRecorded(kind,state,isPaused,isWriting,text,isProblem);
			observationStage.Tab.ShowSession(ObservationView.Create(observationStage.Session,false,"",dictationRecorded),observationStage.Session,isOn:false,canVoice:true,"",canUndo:false,dictationRecorded);
		}

		private static void Select(ObservationStage observationStage,string kindText,string placeText) {
			observationStage.Tab.SelectLine(observationStage.Lines.First(x => x.KindText==kindText && x.PlaceText==placeText).Key);
		}

		///<summary>field: the button whose menu is drawn open, "" for none.</summary>
		private List<(string Name,Action<ObservationStage> Prepare,string Field)> GetStates() {
			return new List<(string,Action<ObservationStage>,string)> {
				("menu-dictate",x => { },"butDictate"),
				("menu-dictate-procedure",x => x.Tab.FuncProcedureSelected=() => "#14 D2740","butDictate"),
				("band-recording",x => ShowRecorded(x,DictationFlowState.Recording),""),
				("band-paused",x => ShowRecorded(x,DictationFlowState.Recording,isPaused:true),""),
				("band-transcribing",x => ShowRecorded(x,DictationFlowState.Waiting,DictationTexts.Transcribing),""),
				("band-offline",x => ShowRecorded(x,DictationFlowState.Waiting,DictationTexts.Offline),""),
				("band-writing",x => ShowRecorded(x,DictationFlowState.Ready,DictationListKinds.Making,isWriting:true),""),
				("band-no-lines",x => ShowRecorded(x,DictationFlowState.Ready,DictationListKinds.DraftsOff,isProblem:true),""),
				("treatment",x => AddTreatment(x,_patNum,_priorityNum),""),
				("treatment-question",x => {
					AddTreatment(x,_patNum,_priorityNum);
					Select(x,"Plan","UR");
				},""),
				("treatment-more",x => {
					AddTreatment(x,_patNum,_priorityNum);
					Select(x,"Plan","15");
				},"butMore"),
				("treatment-which-planned",x => {
					const string said="Completed the filling on nineteen.";
					x.Add(DictatedDraftKit.Treatment(_patNum,said,new[] { DictatedDraftKit.Item(said,"CompletedTreatment","Completed the filling on nineteen","D2392","19","DO") }),
						Patients.GetPat(_patNum).PriProv);
					x.Tab.SelectLine(x.Lines[0].Key);
				},"butChoice1"),
				("treatment-not-planned",x => {
					const string said="Completed a crown on thirty, and a filling on nineteen.";
					x.Add(DictatedDraftKit.Treatment(_patNum,said,new[] { DictatedDraftKit.Item(said,"CompletedTreatment","Completed a crown on thirty","D2740","30"),
						DictatedDraftKit.Item(said,"CompletedTreatment","a filling on nineteen","D2391","19","O") }),Patients.GetPat(_patNum).PriProv);
					x.Tab.SelectLine(x.Lines[0].Key);
				},""),
				("treatment-other-tooth",x => {
					const string said="Completed the root canal on three. Plan a crown on fourteen.";
					x.Add(DictatedDraftKit.Treatment(_patNum,said,new[] { DictatedDraftKit.Item(said,"CompletedTreatment","Completed the root canal on three","D3330","3"),
						DictatedDraftKit.Item(said,"PlannedTreatment","Plan a crown on fourteen","D2740","15") }),Patients.GetPat(_patNum).PriProv);
				},""),
				("treatment-another-day",x => {//and what the draft left out
					const string said="Completed the root canal on three. Plan a crown on fifteen. She is allergic to latex. She tolerated it well.";
					x.Add(DictatedDraftKit.Treatment(_patNum,said,new[] { DictatedDraftKit.Item(said,"CompletedTreatment","Completed the root canal on three","D3330","3"),
						DictatedDraftKit.Item(said,"PlannedTreatment","Plan a crown on fifteen","D2740","15") },null,new[] { Sentence(said,"Tolerated well.","She tolerated it well") },
						dateDictated:DateTime.Today.AddDays(-1)),Patients.GetPat(_patNum).PriProv);
					x.Tick("3");
					Select(x,"Set complete","3");
				},""),
				("treatment-another-day-date",x => {
					const string said="Completed the root canal on three.";
					x.Add(DictatedDraftKit.Treatment(_patNum,said,new[] { DictatedDraftKit.Item(said,"CompletedTreatment","Completed the root canal on three","D3330","3") },
						dateDictated:DateTime.Today.AddDays(-1)),Patients.GetPat(_patNum).PriProv);
					Select(x,"Set complete","3");
				},"butMore"),
				("treatment-not-read",x => {
					const string said="Plan a crown on fifteen. She is allergic to latex.";
					x.Add(DictatedDraftKit.Treatment(_patNum,said,new[] { DictatedDraftKit.Item(said,"PlannedTreatment","Plan a crown on fifteen","D2740","15") }),Patients.GetPat(_patNum).PriProv);
					Select(x,"Not read","");
				},""),
				("treatment-words",x => {
					const string said="Root canal on three. Completed tooth nineteen.";
					x.Add(DictatedDraftKit.Treatment(_patNum,said,new[] { DictatedDraftKit.Item(said,"CompletedTreatment","Root canal on three","D3330","3"),
						DictatedDraftKit.Item(said,"CompletedTreatment","Completed tooth nineteen","D2392","19","MO") }),Patients.GetPat(_patNum).PriProv);
				},""),
				("measurements-live",x => {
					x.Start();
					x.Say("crown on fourteen","tooth thirty","MB twenty-one and a half, reference MB cusp, size 25");
				},""),
				("orders",x => {
					AddOrders(x,_patNum);
					Select(x,"Appointment","");
				},""),
			};
		}

		private Bitmap DrawTab(float scale,Action<ObservationStage> prepare,Action<ObservationStage> check,Size size,string field) {
			Bitmap? bitmapMenu=null;
			Point pointMenu=Point.Empty;
			Bitmap bitmap=ObservationsGallery.Draw(_patNum,scale,prepare,x => {
				check(x);
				if(field=="") {
					return;
				}
				Control button=field=="butChoice1" ? ((Control[])typeof(ChartDictationControl).GetField("_arrayButtonsChoice",FLAGS)!.GetValue(x.Tab)!)[0]
					: (Control)typeof(ChartDictationControl).GetField(field,FLAGS)!.GetValue(x.Tab)!;
				button.GetType().GetMethod("OnClick",FLAGS,null,new[] { typeof(EventArgs) },null)!.Invoke(button,new object[] { EventArgs.Empty });
				ContextMenuStrip contextMenuStrip=(ContextMenuStrip)typeof(ChartDictationControl).GetField("_contextMenuStrip",FLAGS)!.GetValue(x.Tab)!;
				contextMenuStrip.Show(button,new Point(0,button.Height));
				Application.DoEvents();
				bitmapMenu=new Bitmap(contextMenuStrip.Width,contextMenuStrip.Height,PixelFormat.Format24bppRgb);
				contextMenuStrip.DrawToBitmap(bitmapMenu,new Rectangle(Point.Empty,bitmapMenu.Size));
				contextMenuStrip.Close();
				Rectangle rectangleButton=DesignSheetWindows.GetBoundsIn(button,x.Chart.Parent);
				pointMenu=new Point(rectangleButton.Left,rectangleButton.Bottom);
			},size);
			if(bitmapMenu!=null) {
				using(bitmapMenu)
				using(Graphics g=Graphics.FromImage(bitmap)) {
					g.DrawImage(bitmapMenu,pointMenu.X,pointMenu.Y,bitmapMenu.Width,bitmapMenu.Height);
				}
			}
			return bitmap;
		}
		#endregion The tab

		#region The windows
		///<summary>Before: a practice without dictation, as the program opens the window. After: with it, and filled from a line.</summary>
		private void SaveWindows(string suffix,float scale,string folder,Action<string,Func<Bitmap>> actionSave) {
			int id=0;
			using PerioVoiceStage stage=new PerioVoiceStage();
			OrderItem Order(DictationListResult dictationListResult,int index=0) {
				return DictatedOrders.Create(dictationListResult,CultureInfo.CurrentCulture,ref id)[index];
			}
			DictationListResult steps=DictatedDraftKit.Steps(_patNum,SAID_STEPS,new[] { DictatedDraftKit.Step(SAID_STEPS,"Appointment","Crown prep #14","Crown prep on fourteen in two weeks","in two weeks","D2740"),
				DictatedDraftKit.Step(SAID_STEPS,"Task","Call the patient about the insurance before the crown prep.","Have the front desk call about the insurance before that") });
			foreach(bool isAfter in new[] { false,true }) {
				string side=isAfter ? "after" : "before";
				actionSave("medical-"+side+suffix,() => DrawMedical(isAfter ? stage.Host : null,scale,"tabAllergies",new List<OrderItem>()));
				actionSave("lab-case-"+side+suffix,() => DrawLabCase(isAfter ? stage.Host : null,scale,null));
			}
			actionSave("medical-dictated"+suffix,() => DrawMedical(stage.Host,scale,"tabMedications",DictatedOrders.Create(DictatedDraftKit.Flags(_patNum,SAID_MEDICAL,GetFlags()),CultureInfo.CurrentCulture,ref id)));
			actionSave("lab-case-dictated"+suffix,() => DrawLabCase(stage.Host,scale,Order(DictatedDraftKit.Lab(_patNum,SAID_LAB,"Crown","14","Zirconia","A2","in ten days","Light contacts."))));
			actionSave("lab-case-to-check"+suffix,() => DrawLabCase(stage.Host,scale,Order(DictatedDraftKit.Lab(_patNum,SAID_LAB,"Crown","14","Zirconia","A2","before her next visit","Light contacts.",
				"Is the shade A2 or A3?"))));
			actionSave("appointment-dictated"+suffix,() => DrawAppointment(scale,Order(steps)));
			actionSave("task-dictated"+suffix,() => DrawTask(scale,Order(steps,1)));
			actionSave("leave-question"+suffix,() => FB3Gallery.DrawDialogAt(new FormDictationLeave(ObservationTexts.GetLeaveQuestion("Alex Sampleton",7,3,isAnythingLost:false,"To plan: 1. To set complete: 1, $214.00.",isRecorded:true),
				"Stay with This Patient",canAdd:true),scale));
			string only=Environment.GetEnvironmentVariable(VARIABLE_FOLDER+"_ONLY")??"";
			if(only=="" || only.Contains("referral",StringComparison.Ordinal)) {
				DrawReferral(scale,Path.Combine(folder,"referral-dictated"+suffix+".png"));
			}
		}

		private Bitmap DrawMedical(DictationHost? dictationHost,float scale,string tabName,List<OrderItem> listOrderItems) {
			return FB3Gallery.DrawDialogAt(new FormMedical(PatientNotes.Refresh(_patNum,Patients.GetPat(_patNum).Guarantor),Patients.GetPat(_patNum),tabName) { FuncDictationHost=() => dictationHost,
				ListOrdersDictated=listOrderItems },scale);
		}

		private Bitmap DrawLabCase(DictationHost? dictationHost,float scale,OrderItem? orderItem) {
			LabCase labCase=new LabCase { PatNum=_patNum,ProvNum=Patients.GetPat(_patNum).PriProv,DateTimeCreated=new DateTime(2026,12,22,9,30,0) };
			LabCases.Insert(labCase);
			try {
				FormLabCaseEdit formLabCaseEdit=new FormLabCaseEdit { LabCaseCur=labCase,IsNew=true,FuncDictationHost=() => dictationHost };
				if(orderItem!=null) {
					formLabCaseEdit.FillDictated(orderItem,0);
				}
				return FB3Gallery.DrawDialogAt(formLabCaseEdit,scale);
			}
			finally {
				LabCases.Delete(labCase.LabCaseNum);
			}
		}

		private Bitmap DrawAppointment(float scale,OrderItem orderItem) {
			Appointment appointment=new Appointment { PatNum=_patNum,ProvNum=Patients.GetPat(_patNum).PriProv,AptStatus=ApptStatus.Planned,AptDateTime=DateTime.Today,Pattern="//XXXXXXXX//" };
			Appointments.Insert(appointment);
			List<long> listProcNums=Procedures.Refresh(_patNum).FindAll(x => x.ProcStatus==ProcStat.TP && orderItem.Draft.ListCodeNums.Contains(x.CodeNum)).ConvertAll(x => x.ProcNum);
			return FB3Gallery.DrawDialogAt(new FormApptEdit(appointment.AptNum,listProcNumsPreSelected:listProcNums) { IsNew=true,NoteDictated=orderItem.GetNote() },scale);
		}

		private Bitmap DrawTask(float scale,OrderItem orderItem) {
			Task task=new Task { TaskListNum=-1 };
			Tasks.Insert(task);
			Task taskOld=task.Copy();
			task.KeyNum=_patNum;
			task.ObjectType=TaskObjectType.Patient;
			task.TaskListNum=TaskLists.GetForObjectType(TaskObjectType.Patient,false)[0].TaskListNum;
			task.UserNum=Security.CurUser.UserNum;
			task.Descript=orderItem.GetNote();
			return FB3Gallery.DrawDialogAt(new FormTaskEdit(task,taskOld) { IsNew=true },scale);
		}

		private void DrawReferral(float scale,string path) {
			Referral referral=Referrals.GetDeepCopy(isShort:true).First(x => x.LName=="Placeholder");
			FrmRefAttachEdit frmRefAttachEdit=new FrmRefAttachEdit { IsNew=true,RefAttachCur=new RefAttach { PatNum=_patNum,ReferralNum=referral.ReferralNum,RefType=ReferralType.RefTo,
				RefDate=new DateTime(2026,12,22),IsTransitionOfCare=true,ProvNum=Patients.GetPat(_patNum).PriProv,Note="Implant consultation" } };
			((EventHandler?)typeof(FrmODBase).GetField("Load",FLAGS)!.GetValue(frmRefAttachEdit))?.Invoke(frmRefAttachEdit,EventArgs.Empty);
			PerfFixGallery.RenderWpf(frmRefAttachEdit,scale,path);
		}
		#endregion The windows
	}
}
