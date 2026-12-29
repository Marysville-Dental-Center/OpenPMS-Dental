// The drawing and window handles of the most used windows: opened and closed again and again, and the modules when the patient changes, the program must not hold more of them than
// before. Windows allows a process 10,000 of each; the next window then fails with "Parameter is not valid". On the scratch database (Fb2Db). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class WindowHandlesTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private const int COUNT_FIRST=4;
		private const int COUNT_ROUNDS=10;
		private const int COUNT_TRIES=3;
		///<summary>Less than one for each opening.</summary>
		private const int MAX_MORE=5;
		private bool _isUnitTestBefore;
		private static readonly List<string> _listAsked=new List<string>();

		[TestInitialize]
		public void Init() {
			Fb2Db.Begin();
			_isUnitTestBefore=ODBuild.IsUnitTest;
			ODBuild.IsUnitTest=true;
		}

		[TestCleanup]
		public void Cleanup() {
			ODBuild.IsUnitTest=_isUnitTestBefore;
			FormOpenDental.PatNumCur=0;
		}

		[TestMethod]
		public void TheMostUsedWindows_KeepNoHandles() {
			Userod userod=LogIn();
			StaRunner.Run(() => {
				Security.CurUser=userod;
				Sample sample=new Sample(userod);
				List<string> listProblems=new List<string>();
				foreach(KeyValuePair<string,Func<Form>> window in sample.GetWindows()) {
					listProblems.AddRange(Count(window.Key,() => OpenAndClose(window.Value)));
				}
				Assert.AreEqual("",string.Join("\n",listProblems));
			});
		}

		///<summary>Each window gets the signals of other computers from when it is shown: one that is gone without having been closed gets none, and is not kept in memory.</summary>
		[TestMethod]
		public void AWindowDisposedWithoutClosing_IsNotKept() {
			StaRunner.Run(() => {
				WeakReference weakReference=ShowAndDispose();
				Assert.IsFalse(FormODBase.ListODFormsSubscribed.Exists(x => x.IsDisposed));
				Collect();
				Assert.IsFalse(weakReference.IsAlive);
			});
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		private static WeakReference ShowAndDispose() {
			FormODBase formODBase=new FormPlain { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false };
			formODBase.Show();
			Application.DoEvents();//Shown
			Assert.IsTrue(FormODBase.ListODFormsSubscribed.Contains(formODBase));
			formODBase.Dispose();
			return new WeakReference(formODBase);
		}

		///<summary>A progress window has a thread of its own, which ends with it: a day has hundreds.</summary>
		[TestMethod]
		public void ProgressWindows_KeepNoHandles() {
			StaRunner.Run(() => {
				ODBuild.IsUnitTest=false;//no progress window in a unit test otherwise
				List<string> listProblems=Count("Progress",() => {
#pragma warning disable CS0618 //the older progress window, which many reports still have
					Action actionClose=ODProgress.Show();
#pragma warning restore CS0618
					actionClose();
					return null;
				});
				Assert.AreEqual("",string.Join("\n",listProblems));
			});
		}

		///<summary>As a window that stood open for a while: what it left is in the collector's oldest generation, which nothing makes it look at.</summary>
		[TestMethod]
		public void WhatClosedWindowsLeft_GoesInTime() {
			const int COUNT=600;
			const int ONCE=60;//what the first messages of a process make once, or a test before this one left
			StaRunner.Run(() => {
				Collect();
				int countBefore=CountHandles(0);
				using DrawingHandles drawingHandles=new DrawingHandles(countBefore+COUNT/2);
				Assert.IsFalse(drawingHandles.FreeIfMany(),"There are few.");
				LeaveObjects(COUNT);
				Assert.IsTrue(CountHandles(0)>=countBefore+COUNT-ONCE,"They are left behind.");
				Assert.IsTrue(drawingHandles.FreeIfMany());
				DateTime dateTimeEnd=DateTime.Now.AddSeconds(20);
				while(CountHandles(0)>countBefore+ONCE && DateTime.Now<dateTimeEnd) {
					Application.DoEvents();
					Thread.Sleep(20);
				}
				Assert.IsTrue(CountHandles(0)<=countBefore+ONCE,CountHandles(0)+" of "+countBefore);
				Assert.IsFalse(drawingHandles.FreeIfMany());
				List<LeftObject> listInUse=Enumerable.Range(0,COUNT).Select(x => new LeftObject()).ToList();
				Assert.IsTrue(drawingHandles.FreeIfMany());
				Assert.IsFalse(drawingHandles.FreeIfMany(),"Not again and again for objects that are in use.");
				GC.KeepAlive(listInUse);
			});
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		private static void LeaveObjects(int count) {
			List<LeftObject> listLeft=Enumerable.Range(0,count).Select(x => new LeftObject()).ToList();
			GC.Collect();
			GC.Collect();
			Assert.AreEqual(2,GC.GetGeneration(listLeft[0]));
		}

		///<summary>A drawing object that only the collector frees.</summary>
		private sealed class LeftObject {
			private readonly IntPtr _handle=CreateSolidBrush(0x00123456);

			~LeftObject() {
				DeleteObject(_handle);
			}
		}

		[DllImport("gdi32.dll")]
		private static extern IntPtr CreateSolidBrush(int color);

		[DllImport("gdi32.dll")]
		private static extern bool DeleteObject(IntPtr handle);

		[TestMethod]
		public void TheModules_KeepNoHandles_WhenThePatientChanges() {
			Userod userod=LogIn();
			StaRunner.Run(() => {
				Security.CurUser=userod;
				Patient patient=new Sample(userod).Patient;
				Patient patientOther=new Sample(userod).Patient;
				List<string> listProblems=new List<string>();
				using ControlAccount controlAccount=new ControlAccount();
				listProblems.AddRange(CountModule(controlAccount,() => controlAccount.InitializeOnStartup(),x => controlAccount.ModuleSelected(x),patient,patientOther));
				using ControlFamily controlFamily=new ControlFamily();
				listProblems.AddRange(CountModule(controlFamily,() => controlFamily.InitializeOnStartup(),x => controlFamily.ModuleSelected(x),patient,patientOther));
				using ControlTreat controlTreat=new ControlTreat();
				listProblems.AddRange(CountModule(controlTreat,() => controlTreat.InitializeOnStartup(),x => controlTreat.ModuleSelected(x),patient,patientOther));
				Assert.AreEqual("",string.Join("\n",listProblems));
			});
		}

		[TestMethod]
		public void TheChart_KeepsNoHandles_WhenThePatientChanges() {
			Userod userod=LogIn();
			StaRunner.Run(() => {
				Security.CurUser=userod;
				Patient patient=new Sample(userod).Patient;
				Patient patientOther=new Sample(userod).Patient;
				DictatedExamDbTests.RunChart(patient.PatNum,controlChart => {
					bool isOther=false;
					List<string> listProblems=Count(nameof(ControlChart),() => {
						isOther=!isOther;
						controlChart.ModuleSelected(isOther ? patientOther.PatNum : patient.PatNum);
						Application.DoEvents();
						return null;
					});
					Assert.AreEqual("",string.Join("\n",listProblems));
				});
			});
		}

		private static Userod LogIn() {
			return Fb2Db.LogInWith(Enum.GetValues<EnumPermType>().Where(x => x!=EnumPermType.None && x!=EnumPermType.SecurityAdmin && !GroupPermissions.IsReserved(x)).Distinct().ToArray());
		}

		private static List<string> CountModule(Control module,Action actionStart,Action<long> actionSelect,Patient patient,Patient patientOther) {
			using Form form=new Form { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false,ClientSize=new Size(1400,900) };
			module.Dock=DockStyle.Fill;
			form.Controls.Add(module);
			form.Show();
			actionStart();
			bool isOther=false;
			List<string> listProblems=Count(module.GetType().Name,() => {
				isOther=!isOther;
				actionSelect(isOther ? patientOther.PatNum : patient.PatNum);
				Draw(form);
				return null;
			});
			form.Controls.Remove(module);
			return listProblems;
		}

		///<summary>The first times make what is kept once for all.</summary>
		private static List<string> Count(string name,Func<WeakReference?> funcRound) {
			_listAsked.Clear();
			using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=50 };
			timer.Tick+=(sender,e) => CloseQuestions();
			timer.Start();
			List<string> listProblems=new List<string>();
			try {
				for(int i=0;i<COUNT_FIRST;i++) {
					funcRound();
				}
				string problem="";
				for(int i=0;i<COUNT_TRIES;i++) {//what is only kept for a while does not grow each time; what is lost does
					problem=CountOnce(name,funcRound);
					if(problem=="") {
						break;
					}
				}
				if(problem!="") {
					listProblems.Add(problem);
				}
			}
			catch(Exception ex) {
				listProblems.Add(name+": "+(ex is TargetInvocationException && ex.InnerException!=null ? ex.InnerException : ex));
			}
			if(_listAsked.Count>0) {
				Console.WriteLine(name+" asked: "+string.Join(" | ",_listAsked.Distinct()));
			}
			return listProblems;
		}

		private static string CountOnce(string name,Func<WeakReference?> funcRound) {
			FillFontCache();
			Collect();
			(int gdi,int user)=(CountHandles(0),CountHandles(1));
			List<WeakReference?> listClosed=new List<WeakReference?>();
			for(int i=0;i<COUNT_ROUNDS;i++) {
				listClosed.Add(funcRound());
			}
			FillFontCache();
			Collect();
			int gdiMore=CountHandles(0)-gdi;
			int userMore=CountHandles(1)-user;
			int countAlive=listClosed.Count(x => x!=null && x.IsAlive);
			string text=name+": "+gdiMore+" drawing handles and "+userMore+" window handles more after "+COUNT_ROUNDS+" times; "+countAlive+" closed windows are still in memory.";
			Console.WriteLine(text);
			return gdiMore>MAX_MORE || userMore>MAX_MORE || countAlive>MAX_MORE ? text : "";
		}

		///<summary>A question or a message is closed as its X does, and kept for the failure's text.</summary>
		private static void CloseQuestions() {
			foreach(Form form in Application.OpenForms.Cast<Form>().Where(x => x.Modal && x.Visible).ToList()) {
				if(_listAsked.Count>200) {
					return;
				}
				_listAsked.Add(form.GetType().Name+" "+string.Join(" ",form.Controls.Cast<Control>().Select(x => x.Text)));
				form.Close();
			}
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		private static WeakReference OpenAndClose(Func<Form> funcOpen) {
			Form form=funcOpen();
			form.StartPosition=FormStartPosition.Manual;
			form.Location=new Point(-6000,0);
			form.ShowInTaskbar=false;
			if(!form.Visible) {
				form.Show();
			}
			Draw(form);
			form.Close();
			Assert.IsTrue(form.IsDisposed,form.GetType().Name+" did not close: "+string.Join(" | ",_listAsked.Distinct()));
			Application.DoEvents();
			return new WeakReference(form);
		}

		private static void Draw(Form form) {
			Application.DoEvents();
			using(Bitmap bitmap=new Bitmap(Math.Max(1,form.Width),Math.Max(1,form.Height))) {
				form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.Size));
			}
			Application.DoEvents();
		}

		private static void Collect() {
			for(int i=0;i<4;i++) {
				GC.Collect();
				GC.WaitForPendingFinalizers();
				Application.DoEvents();
				Thread.Sleep(20);
			}
		}

		///<summary>Windows Forms keeps the native fonts it measured text with, 40 at most: filled before each count, they don't count.</summary>
		private static void FillFontCache() {
			List<Font> listFonts=new List<Font>();
			for(int i=0;i<60;i++) {
				Font font=new Font(FontFamily.GenericSansSerif,8+i/10f);
				listFonts.Add(font);
				TextRenderer.MeasureText("Sample",font);
			}
			listFonts.ForEach(x => x.Dispose());
		}

		[DllImport("user32.dll")]
		private static extern int GetGuiResources(IntPtr process,int kind);

		///<summary>0: drawing (GDI). 1: windows, menus, cursors, icons (USER).</summary>
		private static int CountHandles(int kind) {
			using System.Diagnostics.Process process=System.Diagnostics.Process.GetCurrentProcess();
			return GetGuiResources(process.Handle,kind);
		}

		///<summary>A window with nothing in it, made as every window of the program is.</summary>
		private class FormPlain:FormODBase {
			public FormPlain() {
				InitializeLayoutManager();
			}
		}

		///<summary>As Sign Image and a letter's Properties have it: a Windows Forms control inside a WPF window.</summary>
		private class FrmWithHost:FrmODBase {
			public FrmWithHost() {
				Width=400;
				Height=200;
				Content=new System.Windows.Controls.Grid { Children={ new System.Windows.Forms.Integration.WindowsFormsHost { Child=new TextBox() } } };
			}
		}

		///<summary>A patient with insurance, a claim, an appointment and a task.</summary>
		private class Sample {
			private readonly Claim _claim;
			private readonly Family _family;
			private readonly PatPlan _patPlan;
			private readonly InsSub _insSub;
			private readonly Procedure _procedure;
			private readonly Appointment _appointment;
			private readonly OpenPmsDentalBusiness.Task _task;
			private readonly Userod _userod;
			public Patient Patient { get; }

			public Sample(Userod userod) {
				_userod=userod;
				Patient=PatientT.CreatePatientWithInsurance(lName:"Sampleton",fName:"Handle"+Guid.NewGuid().ToString("N").Substring(0,5));
				_family=Patients.GetFamily(Patient.PatNum);
				_patPlan=PatPlans.Refresh(Patient.PatNum)[0];
				_insSub=InsSubs.GetOne(_patPlan.InsSubNum);
				Operatory operatory=OperatoryT.CreateOperatory("OpA","OpA",provDentist:PrefC.GetLong(PrefName.PracticeDefaultProv));
				_appointment=AppointmentT.CreateAppointment(Patient.PatNum,DateTime.Today.AddDays(1).AddHours(9),operatory.OperatoryNum,PrefC.GetLong(PrefName.PracticeDefaultProv));
				Procedure procedurePlanned=ProcedureT.CreateProcedure(Patient,"D1110",ProcStat.TP,"",112);
				Procedures.UpdateAptNum(procedurePlanned.ProcNum,_appointment.AptNum);
				_procedure=ProcedureT.CreateProcedure(Patient,"D0120",ProcStat.C,"",62,procDate:DateTime.Today.AddDays(-7));
				_claim=new Claim {
					PatNum=Patient.PatNum,PlanNum=_insSub.PlanNum,InsSubNum=_insSub.InsSubNum,PatRelat=Relat.Self,ClaimType="P",ClaimStatus="W",DateService=_procedure.ProcDate,
					ProvTreat=_procedure.ProvNum,ProvBill=_procedure.ProvNum,ClaimFee=62,ClaimForm=PrefC.GetLong(PrefName.DefaultClaimForm),
				};
				Claims.Insert(_claim);
				ClaimProcs.Insert(new ClaimProc {
					ClaimNum=_claim.ClaimNum,ProcNum=_procedure.ProcNum,PatNum=Patient.PatNum,PlanNum=_insSub.PlanNum,InsSubNum=_insSub.InsSubNum,ProvNum=_procedure.ProvNum,
					Status=ClaimProcStatus.NotReceived,FeeBilled=62,InsPayEst=49.6,AllowedOverride=-1,CopayAmt=-1,PaidOtherIns=-1,BaseEst=49.6,ProcDate=_procedure.ProcDate,DateCP=_procedure.ProcDate,
					CodeSent="D0120",LineNumber=1,
				});
				_task=new OpenPmsDentalBusiness.Task {
					TaskListNum=TaskLists.Insert(new TaskList { Descript="Lab",DateTimeEntry=DateTime.Now }),Descript="Synthetic: call the lab",DateTimeEntry=DateTime.Now,UserNum=userod.UserNum,
					ObjectType=TaskObjectType.Patient,KeyNum=Patient.PatNum,PriorityDefNum=Defs.GetDefsForCategory(DefCat.TaskPriorities,true).Last().DefNum,
				};
				Tasks.Insert(_task);
				FormOpenDental.PatNumCur=Patient.PatNum;
			}

			public Dictionary<string,Func<Form>> GetWindows() {
				return new Dictionary<string,Func<Form>> {
					["Edit Appointment"]=() => new FormApptEdit(_appointment.AptNum),
					["Edit Claim"]=() => {
						FormClaimEdit formClaimEdit=new FormClaimEdit(Claims.GetClaim(_claim.ClaimNum),Patient,_family) { IsNew=false };
						typeof(FormClaimEdit).GetField("_isClosingWithoutQuestion",FLAGS)!.SetValue(formClaimEdit,true);
						return formClaimEdit;
					},
					["Edit Insurance Plan"]=() => new FormInsPlan(InsPlans.GetPlan(_insSub.PlanNum,null),_patPlan.Copy(),_insSub.Copy()),
					["Edit Procedure"]=() => new FormProcEdit(Procedures.GetOneProc(_procedure.ProcNum,true),Patient,_family),
					["Edit Patient"]=() => new FormPatientEdit { Patient=Patients.GetPat(Patient.PatNum),Family=Patients.GetFamily(Patient.PatNum) },
					["Payment"]=() => new FormPayment(Patient,_family,new Payment { PatNum=Patient.PatNum,PayDate=DateTime.Today,DateEntry=DateTime.Today },false) { IsNew=true },
					["Edit Adjustment"]=() => new FormAdjust(Patient,new Adjustment { PatNum=Patient.PatNum,AdjDate=DateTime.Today,ProcDate=DateTime.Today,DateEntry=DateTime.Today }) { IsNew=true },
					["E-mail"]=() => new FormEmailMessageEdit(new EmailMessage {
						PatNum=Patient.PatNum,PatNumSubj=Patient.PatNum,ToAddress="sample@example.com",FromAddress="office@example.com",Subject="Synthetic",BodyText="Text",MsgDateTime=DateTime.Now,
					}) { IsNew=true },
					["Edit Task"]=() => new FormTaskEdit(Tasks.GetOne(_task.TaskNum)),
					["Tasks"]=() => new FormTasks(),
					["Select Patient"]=() => ShowFrm(new FrmPatientSelect()),
					["Window with a signature box"]=() => ShowFrm(new FrmWithHost()),
					["Commlog"]=() => ShowFrm(new FrmCommItem(new Commlog {
						PatNum=Patient.PatNum,CommDateTime=DateTime.Now,CommType=Commlogs.GetTypeAuto(CommItemTypeAuto.MISC),Note="",Mode_=CommItemMode.Phone,SentOrReceived=CommSentOrReceived.Received,
						UserNum=_userod.UserNum,IsNew=true,
					}) { IsPersistent=true }),
				};
			}

			///<summary>The form around a WPF window.</summary>
			private static Form ShowFrm(FrmODBase frmODBase) {
				frmODBase.Show();
				return (Form)typeof(FrmODBase).GetField("_formFrame",FLAGS)!.GetValue(frmODBase)!;
			}
		}
	}
}
